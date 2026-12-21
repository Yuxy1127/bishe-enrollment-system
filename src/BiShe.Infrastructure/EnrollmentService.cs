using System.Data;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

// 业务流程中的已知边界与设计取舍：
// - 报名、审核、退出都涉及多表状态，使用 Serializable 事务；SQL Server 下配合 UPDLOCK/ROWLOCK 行锁，
//   数据库过滤唯一索引是防止重复录取的最后防线；SQLite 仅用于演示，不具备等价行锁能力。
// - 学生审核通过后不能自行退出，必须由指导教师办理；退出后当前实现不允许该学生再报名其他课题，
//   如需重新分配，需要通过线下审批或后续扩展补录流程。
// - 错过报名截止时间时没有单人补报名入口，只能由管理员延长或重新开放批次时间，临时对所有学生生效。
// 扩展设计评估（当前未实现）：教师邀请学生进入自己的课题组。
// - 如果“课题组”就是现有 Topic，推荐流程为“教师发送邀请 -> 学生接受或拒绝 -> 学生接受后生成录取记录”，
//   复用事务、名额、专业限制、R5 唯一归属和审计日志，属于中等改造。
// - 如果“课题组”是独立于 Topic 的研究团队，需要新增课题组实体、成员关系和独立邀请状态，属于较大改造。
// - 无论采用哪种方式，邀请接受都必须放在事务中重新检查批次、课题状态、名额、专业、已有录取和重复邀请，
//   不能只在前端判断，也不能直接绕过 R5/R7 校验写入 Approved。
public sealed class EnrollmentService(AppDbContext db) : IEnrollmentService
{
    public async Task<ServiceResult> SubmitAsync(
        Guid topicId,
        Guid studentId,
        string statement,
        CancellationToken ct = default)
    {
        if (statement.Trim().Length < 10)
        {
            return ServiceResult.Fail("个人陈述至少需要 10 个字符。");
        }

        // 报名要同时检查课题名额、志愿上限和重复报名；Serializable 事务与课题行锁用于减少并发冲突，
        // 数据库唯一索引仍作为防止重复数据的最后防线。
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var topic = await LockTopicAsync(topicId, ct);
            if (topic is null)
            {
                return ServiceResult.Fail("课题不存在。");
            }
            if (topic.Status != TopicStatus.Published)
            {
                return ServiceResult.Fail("该课题当前不接受报名。");
            }

            var batch = await db.Batches.AsNoTracking().SingleAsync(x => x.Id == topic.BatchId, ct);
            var now = DateTimeOffset.Now;
            if (!batch.IsOpen || now < batch.RegistrationStart || now > batch.RegistrationEnd)
            {
                return ServiceResult.Fail("当前不在报名开放期内。");
            }

            var student = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == studentId && x.IsActive, ct);
            if (student is null)
            {
                return ServiceResult.Fail("学生账号不可用。");
            }
            // 页面隐藏报名按钮只改善体验，专业资格必须在服务端重新校验，防止直接构造请求绕过页面。
            if (!IsMajorEligible(student.Major, topic.Major))
            {
                return ServiceResult.Fail(
                    $"该课题面向“{topic.Major}”专业，您的专业为“{student.Major ?? "未填写"}”，不能报名。");
            }
            // 已录取或已办理退出的学生不能再次报名；审核通过后的退出只能由指导教师线下确认后办理。
            if (await db.Applications.AnyAsync(x =>
                    x.StudentId == studentId &&
                    (x.Status == ApplicationStatus.Approved || x.Status == ApplicationStatus.Exited), ct))
            {
                return ServiceResult.Fail("您已有录取记录，不能再报名其他课题。");
            }
            if (await db.Applications.AnyAsync(x => x.TopicId == topicId && x.StudentId == studentId, ct))
            {
                return ServiceResult.Fail("您已报名该课题，不能重复提交。");
            }

            var activeCount = await db.Applications.CountAsync(x =>
                x.StudentId == studentId &&
                (x.Status == ApplicationStatus.Pending || x.Status == ApplicationStatus.Approved), ct);
            if (activeCount >= batch.StudentApplicationLimit)
            {
                return ServiceResult.Fail($"最多同时保留 {batch.StudentApplicationLimit} 个有效志愿。");
            }

            // 名额按 Approved 报名数实时计算，待审核报名可以暂时超过名额，审核通过时还会再次检查上限。
            var approvedCount = await db.Applications.CountAsync(x =>
                x.TopicId == topicId && x.Status == ApplicationStatus.Approved, ct);
            if (approvedCount >= topic.Capacity)
            {
                return ServiceResult.Fail("该课题名额已满，不能继续报名。");
            }

            db.Applications.Add(new DomainApplication
            {
                TopicId = topicId,
                StudentId = studentId,
                Statement = statement.Trim(),
                Status = ApplicationStatus.Pending
            });
            db.AuditLogs.Add(new AuditLog
            {
                UserId = studentId,
                Action = "提交报名",
                EntityType = "Application",
                EntityId = topicId.ToString(),
                Detail = $"{student.Name} 提交课题“{topic.Title}”的报名。"
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok("报名已提交，请等待指导教师审核。");
        }
        catch (DbUpdateException)
        {
            // 例如同题唯一索引或并发写入冲突；事务随 using 结束回滚，返回可重试提示。
            return ServiceResult.Fail("报名发生并发冲突，请刷新后重试。");
        }
    }

    public async Task<ServiceResult> WithdrawAsync(Guid applicationId, Guid studentId, CancellationToken ct = default)
    {
        var application = await db.Applications.Include(x => x.Topic)
            .SingleOrDefaultAsync(x => x.Id == applicationId && x.StudentId == studentId, ct);
        if (application is null)
        {
            return ServiceResult.Fail("报名不存在或不属于当前账号。");
        }
        // R6：学生只能撤回尚未审核的报名；审核通过后的退出必须由指导教师办理。
        if (application.Status != ApplicationStatus.Pending)
        {
            return ServiceResult.Fail("只有待审核报名可以主动撤回。");
        }

        application.Status = ApplicationStatus.Withdrawn;
        application.StatusReason = "学生主动撤回";
        db.AuditLogs.Add(new AuditLog
        {
            UserId = studentId,
            Action = "撤回报名",
            EntityType = "Application",
            EntityId = application.Id.ToString(),
            Detail = $"学生主动撤回课题“{application.Topic.Title}”的报名。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("报名已撤回。");
    }

    public async Task<IReadOnlyList<MyApplicationDto>> GetMyApplicationsAsync(Guid studentId, CancellationToken ct = default)
    {
        var applications = await db.Applications.AsNoTracking()
            .Where(x => x.StudentId == studentId)
            .Include(x => x.Topic).ThenInclude(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .ToListAsync(ct);

        return applications.OrderByDescending(x => x.CreatedAt).Select(x => new MyApplicationDto(
            x.Id,
            x.TopicId,
            x.Topic.Title,
            string.Join("、", x.Topic.Teachers
                .Select(t => t.Teacher.Name)),
            x.Status,
            x.Statement,
            x.ReviewComment,
            x.StatusReason,
            x.CreatedAt,
            x.ReviewedAt)).ToList();
    }

    public async Task<IReadOnlyList<ReviewApplicationDto>> GetReviewQueueAsync(
        Guid teacherId,
        string? status,
        string? keyword,
        CancellationToken ct = default)
    {
        var query = db.Applications.AsNoTracking()
            .Where(x => x.Topic.Teachers.Any(t =>
                t.TeacherId == teacherId &&
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            query = query.Where(x =>
                x.Topic.Title.Contains(value) ||
                x.Student.Name.Contains(value) ||
                x.Student.Account.Contains(value));
        }
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ApplicationStatus>(status, true, out var parsed))
        {
            query = query.Where(x => x.Status == parsed);
        }

        var rows = await query
            .Include(x => x.Topic).ThenInclude(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Student)
            .Include(x => x.Reviewer)
            .Include(x => x.ExitOperator)
            .ToListAsync(ct);

        return rows.OrderBy(x => x.Status == ApplicationStatus.Pending ? 0 : 1)
            .ThenByDescending(x => x.CreatedAt)
            .Select(x =>
        {
            return new ReviewApplicationDto(
                x.Id,
                x.TopicId,
                x.Topic.Title,
                x.Student.Name,
                x.Student.Account,
                x.Student.Major,
                x.Statement,
                x.Status,
                x.ReviewComment,
                x.StatusReason,
                x.Reviewer?.Name,
                x.ReviewedAt,
                x.CreatedAt,
                string.Join("、", x.Topic.Teachers.Select(t => t.Teacher.Name)),
                x.ExitReason,
                x.ExitOperator?.Name,
                x.ExitedAt);
        }).ToList();
    }

    public async Task<ServiceResult> ReviewAsync(
        Guid applicationId,
        Guid reviewerId,
        bool approve,
        string? comment,
        CancellationToken ct = default)
    {
        if (!approve && string.IsNullOrWhiteSpace(comment))
        {
            return ServiceResult.Fail("审核不通过时请填写审核意见。");
        }

        // 审核通过会同时修改当前报名和其他待审核报名，必须放在同一事务中保持一致。
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var application = await LockApplicationAsync(applicationId, ct);
            if (application is null)
            {
                return ServiceResult.Fail("报名记录不存在。");
            }
            // RBAC 只决定教师能否调用审核接口，这里继续校验数据范围：
            // 只有当前课题的 Primary + Accepted 指导教师才能处理该报名。
            var assignment = await db.TopicTeachers.AsNoTracking()
                .Include(x => x.Teacher)
                .SingleOrDefaultAsync(x =>
                    x.TopicId == application.TopicId &&
                    x.TeacherId == reviewerId &&
                    x.AssignmentRole == TeacherAssignmentRole.Primary &&
                    x.InvitationStatus == InvitationStatus.Accepted, ct);
            if (assignment is null)
            {
                return ServiceResult.Fail("您无权审核该课题的报名。");
            }
            if (application.Status != ApplicationStatus.Pending)
            {
                return ServiceResult.Fail("该报名已处理，请刷新列表。");
            }

            var topic = await db.Topics.AsNoTracking().SingleAsync(x => x.Id == application.TopicId, ct);
            var batch = await db.Batches.AsNoTracking().SingleAsync(x => x.Id == topic.BatchId, ct);
            var now = DateTimeOffset.Now;
            if (!batch.IsOpen || now < batch.ReviewStart || now > batch.ReviewEnd)
            {
                return ServiceResult.Fail("当前不在审核开放期内。");
            }

            if (approve)
            {
                // 最终通过前重查专业、名额和重复录取，避免过期页面或并发请求绕过限制。
                var lockedTopic = await LockTopicAsync(topic.Id, ct);
                if (lockedTopic is null)
                {
                    return ServiceResult.Fail("课题不存在。");
                }
                var student = await db.Users.AsNoTracking()
                    .SingleOrDefaultAsync(x => x.Id == application.StudentId && x.IsActive, ct);
                if (student is null || !IsMajorEligible(student.Major, topic.Major))
                {
                    return ServiceResult.Fail(
                        $"学生专业“{student?.Major ?? "未填写"}”与课题面向专业“{topic.Major}”不匹配，不能审核通过。");
                }
                var approvedCount = await db.Applications.CountAsync(x =>
                    x.TopicId == application.TopicId && x.Status == ApplicationStatus.Approved, ct);
                if (approvedCount >= topic.Capacity)
                {
                    return ServiceResult.Fail("该课题名额已满，不能继续通过。");
                }
                if (await db.Applications.AnyAsync(x =>
                        x.StudentId == application.StudentId &&
                        x.Id != application.Id &&
                        x.Status == ApplicationStatus.Approved, ct))
                {
                    return ServiceResult.Fail("该学生已被其他课题录取，不能重复通过。");
                }

                application.Status = ApplicationStatus.Approved;
                application.ReviewedBy = reviewerId;
                application.ReviewedAt = now;
                application.ReviewComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

                // R5 唯一归属联动：录取后使同一学生的其他待审核报名失效。
                // 若两名教师并发录取同一学生，过滤唯一索引会阻止第二条 Approved 写入。
                var otherPending = await db.Applications
                    .Where(x =>
                        x.StudentId == application.StudentId &&
                        x.Id != application.Id &&
                        x.Status == ApplicationStatus.Pending)
                    .ToListAsync(ct);
                foreach (var other in otherPending)
                {
                    other.Status = ApplicationStatus.Invalidated;
                    other.StatusReason = "已被其他课题录取";
                }

                db.AuditLogs.Add(new AuditLog
                {
                    UserId = reviewerId,
                    Action = "审核通过",
                    EntityType = "Application",
                    EntityId = application.Id.ToString(),
                    Detail = $"{assignment.Teacher.Name} 审核通过课题“{topic.Title}”的一份报名，并联动失效 {otherPending.Count} 条其他待审核报名。"
                });
            }
            else
            {
                application.Status = ApplicationStatus.Rejected;
                application.ReviewedBy = reviewerId;
                application.ReviewedAt = now;
                application.ReviewComment = comment?.Trim();
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = reviewerId,
                    Action = "审核不通过",
                    EntityType = "Application",
                    EntityId = application.Id.ToString(),
                    Detail = $"{assignment.Teacher.Name} 审核不通过课题“{topic.Title}”的一份报名，意见：{comment?.Trim()}"
                });
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok(approve ? "已审核通过，学生其他待审核报名已失效。" : "已记录不通过意见。");
        }
        catch (DbUpdateException)
        {
            // 唯一索引冲突、并发更新等数据库异常统一转为业务失败，未提交事务会自动回滚。
            return ServiceResult.Fail("审核发生并发冲突，系统已阻止重复录取，请刷新后重试。");
        }
    }

    public async Task<MyApplicationDto?> GetMyFinalAsync(Guid studentId, CancellationToken ct = default)
    {
        var application = await db.Applications.AsNoTracking()
            .Where(x => x.StudentId == studentId &&
                (x.Status == ApplicationStatus.Approved || x.Status == ApplicationStatus.Exited))
            .Include(x => x.Topic).ThenInclude(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .OrderByDescending(x => x.Status == ApplicationStatus.Approved)
            .FirstOrDefaultAsync(ct);
        if (application is null)
        {
            return null;
        }

        return new MyApplicationDto(
            application.Id,
            application.TopicId,
            application.Topic.Title,
            string.Join("、", application.Topic.Teachers.Select(t => t.Teacher.Name)),
            application.Status,
            application.Statement,
            application.ReviewComment,
            application.StatusReason,
            application.CreatedAt,
            application.ReviewedAt);
    }

    public async Task<IReadOnlyList<MyStudentDto>> GetMyStudentsAsync(Guid teacherId, CancellationToken ct = default)
    {
        var rows = await db.Applications.AsNoTracking()
            .Where(x =>
                x.Status == ApplicationStatus.Approved &&
                x.Topic.Teachers.Any(t =>
                    t.TeacherId == teacherId &&
                    t.AssignmentRole == TeacherAssignmentRole.Primary &&
                    t.InvitationStatus == InvitationStatus.Accepted))
            .Include(x => x.Student)
            .Include(x => x.Topic).ThenInclude(x => x.Teachers)
            .ToListAsync(ct);

        return rows.OrderByDescending(x => x.ReviewedAt ?? x.CreatedAt).Select(x =>
            new MyStudentDto(
                x.Id,
                x.StudentId,
                x.Student.Name,
                x.Student.Account,
                x.Student.Major,
                x.Topic.Title,
                x.Status,
                x.ReviewedAt ?? x.CreatedAt)).ToList();
    }

    public async Task<ServiceResult> ExitAsync(Guid applicationId, Guid teacherId, string reason, CancellationToken ct = default)
    {
        if (reason.Trim().Length < 5)
        {
            return ServiceResult.Fail("退出理由至少需要 5 个字符。");
        }

        // 退出办理需要锁定报名，并把状态、办理人、时间、理由和审计日志放在同一事务中保存。
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var application = await LockApplicationAsync(applicationId, ct);
        if (application is null)
        {
            return ServiceResult.Fail("报名记录不存在。");
        }
        // R6：只有已录取报名可以退出，且学生端不提供退出入口，必须由指导教师确认后办理。
        if (application.Status != ApplicationStatus.Approved)
        {
            return ServiceResult.Fail("只有已录取的报名可以办理退出。");
        }
        // 除 Applications.Exit 接口权限外，还要确认当前教师确实负责该课题。
        var assignment = await db.TopicTeachers.AsNoTracking()
            .Include(x => x.Teacher)
            .SingleOrDefaultAsync(x =>
                x.TopicId == application.TopicId &&
                x.TeacherId == teacherId &&
                x.AssignmentRole == TeacherAssignmentRole.Primary &&
                x.InvitationStatus == InvitationStatus.Accepted, ct);
        if (assignment is null)
        {
            return ServiceResult.Fail("您无权办理该课题的退出。");
        }

        // 名额不单独存储，而是按 Approved 数量实时计算；状态改为 Exited 后会自动释放名额。
        application.Status = ApplicationStatus.Exited;
        application.ExitedBy = teacherId;
        application.ExitedAt = DateTimeOffset.Now;
        application.ExitReason = reason.Trim();
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId,
            Action = "办理退出",
            EntityType = "Application",
            EntityId = application.Id.ToString(),
            Detail = $"{assignment.Teacher.Name} 为一份已录取报名办理退出，理由：{reason.Trim()}。"
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult.Ok("退出已办理，课题名额已释放。");
    }

    public async Task<IReadOnlyList<ReviewApplicationDto>> GetExitRecordsAsync(CancellationToken ct = default)
    {
        var rows = await db.Applications.AsNoTracking()
            .Where(x => x.Status == ApplicationStatus.Exited)
            .Include(x => x.Topic).ThenInclude(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Student)
            .Include(x => x.Reviewer)
            .Include(x => x.ExitOperator)
            .ToListAsync(ct);
        return rows.OrderByDescending(x => x.ExitedAt).Select(x => new ReviewApplicationDto(
            x.Id,
            x.TopicId,
            x.Topic.Title,
            x.Student.Name,
            x.Student.Account,
            x.Student.Major,
            x.Statement,
            x.Status,
            x.ReviewComment,
            x.StatusReason,
            x.Reviewer?.Name,
            x.ReviewedAt,
            x.CreatedAt,
            string.Join("、", x.Topic.Teachers.Select(t => t.Teacher.Name)),
            x.ExitReason,
            x.ExitOperator?.Name,
            x.ExitedAt)).ToList();
    }

    private async Task<Topic?> LockTopicAsync(Guid topicId, CancellationToken ct)
    {
        // SQL Server 下通过 UPDLOCK + ROWLOCK 配合 Serializable 事务锁定关键行，
        // 防止并发报名或审核同时通过校验；SQLite 演示模式退化为普通查询，不具备等价行锁。
        if (db.Database.IsSqlServer())
        {
            return await db.Topics
                .FromSqlInterpolated($"SELECT * FROM [Topics] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {topicId}")
                .SingleOrDefaultAsync(ct);
        }
        return await db.Topics.SingleOrDefaultAsync(x => x.Id == topicId, ct);
    }

    private async Task<DomainApplication?> LockApplicationAsync(Guid applicationId, CancellationToken ct)
    {
        if (db.Database.IsSqlServer())
        {
            return await db.Applications
                .FromSqlInterpolated($"SELECT * FROM [Applications] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {applicationId}")
                .SingleOrDefaultAsync(ct);
        }
        return await db.Applications.SingleOrDefaultAsync(x => x.Id == applicationId, ct);
    }

    internal static bool IsMajorEligible(string? studentMajor, string topicMajor)
    {
        // “不限/不限专业”对所有已填写专业开放；其他课题要求专业精确匹配，空专业不能报名。
        if (string.IsNullOrWhiteSpace(studentMajor))
        {
            return false;
        }

        var targetMajor = topicMajor.Trim();
        return targetMajor is "不限" or "不限专业" ||
               string.Equals(studentMajor.Trim(), targetMajor, StringComparison.OrdinalIgnoreCase);
    }
}
