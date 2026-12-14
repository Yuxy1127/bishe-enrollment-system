using System.Text;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

public sealed class StatisticsService(AppDbContext db) : IStatisticsService
{
    public async Task<StatisticsDto> GetAsync(CancellationToken ct = default)
    {
        var topicCount = await db.Topics.CountAsync(x => x.Status != TopicStatus.Withdrawn, ct);
        var applicationCount = await db.Applications.CountAsync(ct);
        var approvedCount = await db.Applications.CountAsync(x => x.Status == ApplicationStatus.Approved, ct);
        var pendingCount = await db.Applications.CountAsync(x => x.Status == ApplicationStatus.Pending, ct);

        var students = await db.Users.AsNoTracking()
            .Where(x => x.IsActive && x.UserRoles.Any(role =>
                role.Role.RolePermissions.Any(rp => rp.Permission.Code == PermissionCodes.StudentResultView)))
            .Select(x => new
            {
                x.Name,
                x.Account,
                x.Major,
                Matched = db.Applications.Any(a => a.StudentId == x.Id && a.Status == ApplicationStatus.Approved)
            })
            .ToListAsync(ct);
        var unmatched = students.Where(x => !x.Matched)
            .Select(x => new StudentMatchDto(x.Name, x.Account, x.Major, "未匹配"))
            .ToList();

        var topicEntities = await db.Topics.AsNoTracking()
            .Where(x => x.Status != TopicStatus.Withdrawn)
            .Include(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Applications)
            .ToListAsync(ct);
        var topicRows = topicEntities.OrderByDescending(x => x.UpdatedAt).Select(x => new TopicSummaryDto(
            x.Id,
            x.Title,
            x.Description,
            x.Requirements,
            x.Major,
            x.Capacity,
            x.Applications.Count(a => a.Status == ApplicationStatus.Pending),
            x.Applications.Count(a => a.Status == ApplicationStatus.Approved),
            x.Status,
            x.Teachers.FirstOrDefault(t => t.AssignmentRole == TeacherAssignmentRole.Primary)?.Teacher.Name ?? "—",
            x.Teachers.FirstOrDefault(t => t.AssignmentRole == TeacherAssignmentRole.Primary)?.Teacher.Name ?? "—",
            x.UpdatedAt,
            false)).ToList();

        var matchRate = students.Count == 0 ? 0 : Math.Round(approvedCount * 100m / students.Count, 1);
        return new StatisticsDto(
            topicCount,
            applicationCount,
            approvedCount,
            pendingCount,
            Math.Min(100, matchRate),
            unmatched,
            topicRows);
    }

    public async Task<byte[]> ExportApplicationsCsvAsync(CancellationToken ct = default)
    {
        var rows = await db.Applications.AsNoTracking()
            .Include(x => x.Student)
            .Include(x => x.Topic)
            .Include(x => x.Reviewer)
            .Include(x => x.ExitOperator)
            .OrderBy(x => x.Topic.Title)
            .ThenBy(x => x.Student.Account)
            .ToListAsync(ct);

        static string Escape(string? value)
        {
            value ??= string.Empty;
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        var builder = new StringBuilder();
        builder.AppendLine("课题,学生姓名,学生账号,专业,报名状态,报名时间,审核人,审核时间,审核意见,退出办理人,退出时间,退出理由");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",",
                Escape(row.Topic.Title),
                Escape(row.Student.Name),
                Escape(row.Student.Account),
                Escape(row.Student.Major),
                Escape(row.Status.ToString()),
                Escape(row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                Escape(row.Reviewer?.Name),
                Escape(row.ReviewedAt?.ToString("yyyy-MM-dd HH:mm:ss")),
                Escape(row.ReviewComment),
                Escape(row.ExitOperator?.Name),
                Escape(row.ExitedAt?.ToString("yyyy-MM-dd HH:mm:ss")),
                Escape(row.ExitReason)));
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var content = Encoding.UTF8.GetBytes(builder.ToString());
        return [.. preamble, .. content];
    }
}
