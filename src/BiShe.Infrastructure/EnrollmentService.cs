using System.Data;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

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
            if (!IsMajorEligible(student.Major, topic.Major))
            {
                return ServiceResult.Fail(
                    $"该课题面向“{topic.Major}”专业，您的专业为“{student.Major ?? "未填写"}”，不能报名。");
            }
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

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var application = await LockApplicationAsync(applicationId, ct);
            if (application is null)
            {
                return ServiceResult.Fail("报名记录不存在。");
            }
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

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var application = await LockApplicationAsync(applicationId, ct);
        if (application is null)
        {
            return ServiceResult.Fail("报名记录不存在。");
        }
        if (application.Status != ApplicationStatus.Approved)
        {
            return ServiceResult.Fail("只有已录取的报名可以办理退出。");
        }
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

    private static bool IsMajorEligible(string? studentMajor, string topicMajor)
    {
        if (string.IsNullOrWhiteSpace(studentMajor))
        {
            return false;
        }

        var targetMajor = topicMajor.Trim();
        return targetMajor is "不限" or "不限专业" ||
               string.Equals(studentMajor.Trim(), targetMajor, StringComparison.OrdinalIgnoreCase);
    }
}
