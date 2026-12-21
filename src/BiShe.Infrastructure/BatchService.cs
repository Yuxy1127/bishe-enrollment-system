using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

// 批次时间既控制报名与审核，也是“补报名”的补救入口；
// 当前修改批次会临时对所有学生开放，并且没有单独的补报名审批、原因记录和单人白名单。
// 当前校验只保证时间先后顺序，没有禁止同时存在多个开放批次；
// 发布结果只检查审核期是否结束，不强制检查是否仍有待审核报名，依赖管理员确认审核已完成。
public sealed class BatchService(AppDbContext db) : IBatchService
{
    public async Task<BatchDto?> GetCurrentAsync(CancellationToken ct = default)
    {
        return await db.Batches.AsNoTracking()
            .Where(x => x.IsOpen)
            .OrderByDescending(x => x.AcademicYear)
            .Select(x => ToDto(x))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<BatchDto>> GetAllAsync(CancellationToken ct = default)
    {
        return await db.Batches.AsNoTracking()
            .OrderByDescending(x => x.AcademicYear)
            .Select(x => ToDto(x))
            .ToListAsync(ct);
    }

    public async Task<BatchDto?> GetAsync(Guid id, CancellationToken ct = default)
    {
        return await db.Batches.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => ToDto(x))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<ServiceResult> SaveAsync(SaveBatchRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.AcademicYear) || string.IsNullOrWhiteSpace(request.Name))
        {
            return ServiceResult.Fail("学年和批次名称不能为空。");
        }
        if (request.RegistrationStart >= request.RegistrationEnd)
        {
            return ServiceResult.Fail("报名开始时间必须早于结束时间。");
        }
        if (request.ReviewStart >= request.ReviewEnd)
        {
            return ServiceResult.Fail("审核开始时间必须早于结束时间。");
        }
        if (request.ReviewEnd < request.RegistrationEnd)
        {
            return ServiceResult.Fail("审核结束时间不能早于报名结束时间。");
        }
        if (request.StudentApplicationLimit is < 1 or > 10)
        {
            return ServiceResult.Fail("学生可报志愿数应在 1 至 10 之间。");
        }

        Batch batch;
        if (request.Id.HasValue)
        {
            var existing = await db.Batches.SingleOrDefaultAsync(x => x.Id == request.Id.Value, ct);
            if (existing is null)
            {
                return ServiceResult.Fail("批次不存在。");
            }
            batch = existing;
        }
        else
        {
            var year = request.AcademicYear.Trim();
            if (await db.Batches.AnyAsync(x => x.AcademicYear == year, ct))
            {
                return ServiceResult.Fail("该学年的批次已存在。");
            }
            batch = new Batch();
            db.Batches.Add(batch);
        }

        batch.AcademicYear = request.AcademicYear.Trim();
        batch.Name = request.Name.Trim();
        batch.RegistrationStart = request.RegistrationStart;
        batch.RegistrationEnd = request.RegistrationEnd;
        batch.ReviewStart = request.ReviewStart;
        batch.ReviewEnd = request.ReviewEnd;
        batch.StudentApplicationLimit = request.StudentApplicationLimit;
        batch.IsOpen = request.IsOpen;
        db.AuditLogs.Add(new AuditLog
        {
            Action = request.Id.HasValue ? "编辑批次" : "新增批次",
            EntityType = "Batch",
            EntityId = batch.Id.ToString(),
            Detail = $"保存批次 {batch.Name}，学生可报 {batch.StudentApplicationLimit} 个志愿。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("批次已保存。");
    }

    public async Task<ServiceResult> SetResultsPublishedAsync(Guid batchId, bool published, CancellationToken ct = default)
    {
        var batch = await db.Batches.SingleOrDefaultAsync(x => x.Id == batchId, ct);
        if (batch is null)
        {
            return ServiceResult.Fail("批次不存在。");
        }
        if (published && batch.ReviewEnd > DateTimeOffset.Now)
        {
            return ServiceResult.Fail("审核期尚未结束，不能发布最终结果。");
        }
        batch.ResultsPublished = published;
        db.AuditLogs.Add(new AuditLog
        {
            Action = published ? "发布结果" : "撤回结果发布",
            EntityType = "Batch",
            EntityId = batch.Id.ToString(),
            Detail = $"{(published ? "发布" : "撤回发布")}批次 {batch.Name} 的最终结果。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok(published ? "最终结果已发布。" : "已撤回结果发布。");
    }

    private static BatchDto ToDto(Batch x) => new(
        x.Id, x.AcademicYear, x.Name, x.RegistrationStart, x.RegistrationEnd,
        x.ReviewStart, x.ReviewEnd, x.StudentApplicationLimit, x.IsOpen, x.ResultsPublished);
}
