using System.Data;
using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

public sealed class TopicInvitationService(AppDbContext db) : ITopicInvitationService
{
    public async Task<IReadOnlyList<TopicInvitationDto>> GetMyInvitationsAsync(
        Guid studentId,
        CancellationToken ct = default)
    {
        var rows = await db.TopicInvitations.AsNoTracking()
            .Where(x => x.StudentId == studentId)
            .Include(x => x.Topic)
            .Include(x => x.Student)
            .Include(x => x.Inviter)
            .ToListAsync(ct);

        return rows
            .OrderBy(x => x.Status == TopicInvitationStatus.Pending ? 0 : 1)
            .ThenByDescending(x => x.CreatedAt)
            .Select(Map)
            .ToList();
    }

    public async Task<IReadOnlyList<TopicInvitationDto>> GetTeacherInvitationsAsync(
        Guid teacherId,
        Guid? topicId,
        CancellationToken ct = default)
    {
        var query = db.TopicInvitations.AsNoTracking()
            .Where(x =>
                x.InvitedBy == teacherId &&
                x.Topic.Teachers.Any(t =>
                    t.TeacherId == teacherId &&
                    t.AssignmentRole == TeacherAssignmentRole.Primary &&
                    t.InvitationStatus == InvitationStatus.Accepted));

        if (topicId.HasValue)
        {
            query = query.Where(x => x.TopicId == topicId.Value);
        }

        var rows = await query
            .Include(x => x.Topic)
            .Include(x => x.Student)
            .Include(x => x.Inviter)
            .ToListAsync(ct);

        return rows
            .OrderBy(x => x.Status == TopicInvitationStatus.Pending ? 0 : 1)
            .ThenByDescending(x => x.CreatedAt)
            .Select(Map)
            .ToList();
    }

    public async Task<IReadOnlyList<InvitationCandidateDto>> SearchStudentsAsync(
        Guid topicId,
        Guid teacherId,
        string? keyword,
        CancellationToken ct = default)
    {
        var topic = await db.Topics.AsNoTracking()
            .Where(x =>
                x.Id == topicId &&
                x.Teachers.Any(t =>
                    t.TeacherId == teacherId &&
                    t.AssignmentRole == TeacherAssignmentRole.Primary &&
                    t.InvitationStatus == InvitationStatus.Accepted))
            .Select(x => new
            {
                x.Id,
                x.Major,
                x.Status,
                x.Capacity,
                BatchIsOpen = x.Batch.IsOpen,
                BatchResultsPublished = x.Batch.ResultsPublished
            })
            .SingleOrDefaultAsync(ct);
        if (topic is null)
        {
            return [];
        }

        var usersQuery = db.Users.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                x.UserRoles.Any(ur =>
                    ur.Role.RolePermissions.Any(rp =>
                        rp.Permission.Code == PermissionCodes.ApplicationsSubmit)));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            usersQuery = usersQuery.Where(x =>
                x.Name.Contains(value) ||
                x.Account.Contains(value) ||
                (x.Major != null && x.Major.Contains(value)));
        }

        var candidates = await usersQuery
            .OrderBy(x => x.Name)
            .Take(100)
            .Select(x => new { x.Id, x.Name, x.Account, x.Major })
            .ToListAsync(ct);
        if (candidates.Count == 0)
        {
            return [];
        }

        var studentIds = candidates.Select(x => x.Id).ToList();
        var applicationRows = await db.Applications.AsNoTracking()
            .Where(x =>
                studentIds.Contains(x.StudentId) &&
                (x.TopicId == topicId ||
                 x.Status == ApplicationStatus.Approved ||
                 x.Status == ApplicationStatus.Exited))
            .Select(x => new { x.StudentId, x.TopicId, x.Status })
            .ToListAsync(ct);
        var pendingInvitationStudents = await db.TopicInvitations.AsNoTracking()
            .Where(x =>
                x.TopicId == topicId &&
                x.Status == TopicInvitationStatus.Pending &&
                studentIds.Contains(x.StudentId))
            .Select(x => x.StudentId)
            .Distinct()
            .ToListAsync(ct);
        var pendingInvitationSet = pendingInvitationStudents.ToHashSet();
        var approvedCount = await db.Applications.CountAsync(x =>
            x.TopicId == topicId && x.Status == ApplicationStatus.Approved, ct);

        var rows = new List<InvitationCandidateDto>();
        foreach (var candidate in candidates)
        {
            var studentApplications = applicationRows
                .Where(x => x.StudentId == candidate.Id)
                .ToList();
            string? reason = null;
            if (topic.Status != TopicStatus.Published)
            {
                reason = "课题当前不可邀请";
            }
            else if (!topic.BatchIsOpen)
            {
                reason = "批次已关闭";
            }
            else if (topic.BatchResultsPublished)
            {
                reason = "结果已发布";
            }
            else if (studentApplications.Any(x => x.Status == ApplicationStatus.Approved))
            {
                reason = "已有录取记录";
            }
            else if (studentApplications.Any(x => x.Status == ApplicationStatus.Exited))
            {
                reason = "已有退出记录";
            }
            else if (approvedCount >= topic.Capacity)
            {
                reason = "课题名额已满";
            }
            else if (!EnrollmentService.IsMajorEligible(candidate.Major, topic.Major))
            {
                reason = "专业不匹配";
            }
            else if (studentApplications.Any(x => x.TopicId == topicId))
            {
                reason = "已有本课题报名记录";
            }
            else if (pendingInvitationSet.Contains(candidate.Id))
            {
                reason = "已有待处理邀请";
            }

            rows.Add(new InvitationCandidateDto(
                candidate.Id,
                candidate.Name,
                candidate.Account,
                candidate.Major,
                reason is null,
                reason));
        }

        return rows.Take(50).ToList();
    }

    public async Task<ServiceResult> SendAsync(
        Guid topicId,
        Guid studentId,
        Guid teacherId,
        string? message,
        CancellationToken ct = default)
    {
        if (message?.Trim().Length > 500)
        {
            return ServiceResult.Fail("邀请说明不能超过 500 个字符。");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var topic = await LockTopicAsync(topicId, ct);
            if (topic is null)
            {
                return ServiceResult.Fail("课题不存在。");
            }

            var isAssignedTeacher = await db.TopicTeachers.AsNoTracking()
                .AnyAsync(x =>
                    x.TopicId == topicId &&
                    x.TeacherId == teacherId &&
                    x.AssignmentRole == TeacherAssignmentRole.Primary &&
                    x.InvitationStatus == InvitationStatus.Accepted, ct);
            if (!isAssignedTeacher)
            {
                return ServiceResult.Fail("只有本课题的指导教师可以发送邀请。");
            }
            if (topic.Status != TopicStatus.Published)
            {
                return ServiceResult.Fail("该课题当前不能邀请学生。");
            }

            var batch = await db.Batches.AsNoTracking().SingleAsync(x => x.Id == topic.BatchId, ct);
            if (!batch.IsOpen || batch.ResultsPublished)
            {
                return ServiceResult.Fail("当前批次已关闭或结果已发布，不能发送邀请。");
            }

            var student = await db.Users.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == studentId && x.IsActive, ct);
            if (student is null)
            {
                return ServiceResult.Fail("学生账号不可用。");
            }

            var isStudent = await db.UserRoles.AsNoTracking()
                .AnyAsync(x =>
                    x.UserId == studentId &&
                    x.Role.RolePermissions.Any(rp =>
                        rp.Permission.Code == PermissionCodes.ApplicationsSubmit), ct);
            if (!isStudent)
            {
                return ServiceResult.Fail("只能邀请学生账号。");
            }
            if (!EnrollmentService.IsMajorEligible(student.Major, topic.Major))
            {
                return ServiceResult.Fail(
                    $"学生专业“{student.Major ?? "未填写"}”与课题面向专业“{topic.Major}”不匹配，不能邀请。");
            }
            if (await db.Applications.AnyAsync(x =>
                    x.StudentId == studentId &&
                    (x.Status == ApplicationStatus.Approved || x.Status == ApplicationStatus.Exited), ct))
            {
                return ServiceResult.Fail("该学生已有录取或退出记录，不能再发送邀请。");
            }
            if (await db.Applications.AnyAsync(x =>
                    x.TopicId == topicId && x.StudentId == studentId, ct))
            {
                return ServiceResult.Fail("该学生已有此课题的报名记录，不能重复邀请。");
            }

            var approvedCount = await db.Applications.CountAsync(x =>
                x.TopicId == topicId && x.Status == ApplicationStatus.Approved, ct);
            if (approvedCount >= topic.Capacity)
            {
                return ServiceResult.Fail("该课题名额已满，不能发送邀请。");
            }
            if (await db.TopicInvitations.AnyAsync(x =>
                    x.TopicId == topicId &&
                    x.StudentId == studentId &&
                    x.Status == TopicInvitationStatus.Pending, ct))
            {
                return ServiceResult.Fail("已向该学生发送待处理邀请，请勿重复发送。");
            }

            var invitation = new TopicInvitation
            {
                TopicId = topicId,
                StudentId = studentId,
                InvitedBy = teacherId,
                Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim()
            };
            db.TopicInvitations.Add(invitation);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = teacherId,
                Action = "发送邀请",
                EntityType = "TopicInvitation",
                EntityId = invitation.Id.ToString(),
                Detail = $"向学生 {student.Name}（{student.Account}）发送课题“{topic.Title}”的邀请。"
            });

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok("邀请已发送，等待学生确认。");
        }
        catch (DbUpdateException)
        {
            return ServiceResult.Fail("邀请发生并发冲突或重复邀请，请刷新后重试。");
        }
    }

    public async Task<ServiceResult> AcceptAsync(
        Guid invitationId,
        Guid studentId,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invitation = await LockInvitationAsync(invitationId, ct);
            if (invitation is null || invitation.StudentId != studentId)
            {
                return ServiceResult.Fail("邀请不存在或不属于当前账号。");
            }
            if (invitation.Status != TopicInvitationStatus.Pending)
            {
                return ServiceResult.Fail("该邀请已处理，请刷新页面。");
            }

            var topic = await LockTopicAsync(invitation.TopicId, ct);
            if (topic is null)
            {
                return ServiceResult.Fail("课题不存在。");
            }
            var inviterIsTeacher = await db.TopicTeachers.AsNoTracking()
                .AnyAsync(x =>
                    x.TopicId == topic.Id &&
                    x.TeacherId == invitation.InvitedBy &&
                    x.AssignmentRole == TeacherAssignmentRole.Primary &&
                    x.InvitationStatus == InvitationStatus.Accepted, ct);
            if (!inviterIsTeacher)
            {
                return ServiceResult.Fail("邀请教师已不是该课题的有效指导教师。");
            }
            if (topic.Status != TopicStatus.Published)
            {
                return ServiceResult.Fail("该课题当前不能接受邀请。");
            }

            // 业务规则：接受邀请不受报名截止时间限制，但批次仍必须开放且最终结果未发布。
            var batch = await db.Batches.AsNoTracking().SingleAsync(x => x.Id == topic.BatchId, ct);
            if (!batch.IsOpen || batch.ResultsPublished)
            {
                return ServiceResult.Fail("当前批次已关闭或结果已发布，不能接受邀请。");
            }

            var student = await db.Users.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == studentId && x.IsActive, ct);
            if (student is null)
            {
                return ServiceResult.Fail("学生账号不可用。");
            }
            if (!EnrollmentService.IsMajorEligible(student.Major, topic.Major))
            {
                return ServiceResult.Fail(
                    $"学生专业“{student.Major ?? "未填写"}”与课题面向专业“{topic.Major}”不匹配，不能接受邀请。");
            }
            if (await db.Applications.AnyAsync(x =>
                    x.StudentId == studentId &&
                    (x.Status == ApplicationStatus.Approved || x.Status == ApplicationStatus.Exited), ct))
            {
                return ServiceResult.Fail("当前学生已有录取或退出记录，不能重复录取。");
            }
            if (await db.Applications.AnyAsync(x =>
                    x.TopicId == topic.Id && x.StudentId == studentId, ct))
            {
                return ServiceResult.Fail("当前学生已有该课题的报名记录，不能通过邀请重复录取。");
            }

            var approvedCount = await db.Applications.CountAsync(x =>
                x.TopicId == topic.Id && x.Status == ApplicationStatus.Approved, ct);
            if (approvedCount >= topic.Capacity)
            {
                return ServiceResult.Fail("该课题名额已满，无法接受邀请。");
            }

            var now = DateTimeOffset.Now;
            invitation.Status = TopicInvitationStatus.Accepted;
            invitation.ResolvedAt = now;

            var statement = string.IsNullOrWhiteSpace(invitation.Message)
                ? "学生已接受教师邀请加入本课题。"
                : $"教师邀请：{invitation.Message.Trim()}";
            var application = new DomainApplication
            {
                TopicId = topic.Id,
                StudentId = studentId,
                Statement = statement,
                Status = ApplicationStatus.Approved,
                ReviewComment = "教师邀请，学生已接受。",
                ReviewedBy = invitation.InvitedBy,
                ReviewedAt = now,
                CreatedAt = now
            };
            db.Applications.Add(application);

            var otherPending = await db.Applications
                .Where(x =>
                    x.StudentId == studentId &&
                    x.Status == ApplicationStatus.Pending)
                .ToListAsync(ct);
            foreach (var other in otherPending)
            {
                other.Status = ApplicationStatus.Invalidated;
                other.StatusReason = "已被其他课题录取";
            }

            db.AuditLogs.AddRange(
                new AuditLog
                {
                    UserId = studentId,
                    Action = "接受邀请",
                    EntityType = "TopicInvitation",
                    EntityId = invitation.Id.ToString(),
                    Detail = $"{student.Name} 接受了课题“{topic.Title}”的邀请。"
                },
                new AuditLog
                {
                    UserId = invitation.InvitedBy,
                    Action = "审核通过",
                    EntityType = "Application",
                    EntityId = application.Id.ToString(),
                    Detail = $"学生接受教师邀请，系统自动录取并联动失效 {otherPending.Count} 条其他待审核报名。"
                });

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok("已接受邀请并完成录取，其他待审核报名已失效。");
        }
        catch (DbUpdateException)
        {
            return ServiceResult.Fail("接受邀请发生并发冲突，系统已阻止重复录取，请刷新后重试。");
        }
    }

    public async Task<ServiceResult> RejectAsync(
        Guid invitationId,
        Guid studentId,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invitation = await LockInvitationAsync(invitationId, ct);
            if (invitation is null || invitation.StudentId != studentId)
            {
                return ServiceResult.Fail("邀请不存在或不属于当前账号。");
            }
            if (invitation.Status != TopicInvitationStatus.Pending)
            {
                return ServiceResult.Fail("该邀请已处理，请刷新页面。");
            }

            var topic = await db.Topics.AsNoTracking().SingleAsync(x => x.Id == invitation.TopicId, ct);
            invitation.Status = TopicInvitationStatus.Rejected;
            invitation.ResolvedAt = DateTimeOffset.Now;
            db.AuditLogs.Add(new AuditLog
            {
                UserId = studentId,
                Action = "拒绝邀请",
                EntityType = "TopicInvitation",
                EntityId = invitation.Id.ToString(),
                Detail = $"学生拒绝了课题“{topic.Title}”的邀请。"
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok("已拒绝邀请。");
        }
        catch (DbUpdateException)
        {
            return ServiceResult.Fail("处理邀请时发生并发冲突，请刷新后重试。");
        }
    }

    public async Task<ServiceResult> CancelAsync(
        Guid invitationId,
        Guid teacherId,
        CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invitation = await LockInvitationAsync(invitationId, ct);
            if (invitation is null || invitation.InvitedBy != teacherId)
            {
                return ServiceResult.Fail("邀请不存在或无权取消。");
            }
            if (invitation.Status != TopicInvitationStatus.Pending)
            {
                return ServiceResult.Fail("该邀请已处理，不能取消。");
            }

            var topic = await db.Topics.AsNoTracking()
                .Where(x =>
                    x.Id == invitation.TopicId &&
                    x.Teachers.Any(t =>
                        t.TeacherId == teacherId &&
                        t.AssignmentRole == TeacherAssignmentRole.Primary &&
                        t.InvitationStatus == InvitationStatus.Accepted))
                .SingleOrDefaultAsync(ct);
            if (topic is null)
            {
                return ServiceResult.Fail("只有本课题的指导教师可以取消邀请。");
            }

            invitation.Status = TopicInvitationStatus.Cancelled;
            invitation.ResolvedAt = DateTimeOffset.Now;
            db.AuditLogs.Add(new AuditLog
            {
                UserId = teacherId,
                Action = "取消邀请",
                EntityType = "TopicInvitation",
                EntityId = invitation.Id.ToString(),
                Detail = $"取消课题“{topic.Title}”的一份待处理邀请。"
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ServiceResult.Ok("邀请已取消，可重新发送新的邀请。");
        }
        catch (DbUpdateException)
        {
            return ServiceResult.Fail("取消邀请时发生并发冲突，请刷新后重试。");
        }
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

    private async Task<TopicInvitation?> LockInvitationAsync(Guid invitationId, CancellationToken ct)
    {
        if (db.Database.IsSqlServer())
        {
            return await db.TopicInvitations
                .FromSqlInterpolated($"SELECT * FROM [TopicInvitations] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {invitationId}")
                .SingleOrDefaultAsync(ct);
        }
        return await db.TopicInvitations.SingleOrDefaultAsync(x => x.Id == invitationId, ct);
    }

    private static TopicInvitationDto Map(TopicInvitation invitation) =>
        new(
            invitation.Id,
            invitation.TopicId,
            invitation.Topic.Title,
            invitation.Topic.Major,
            invitation.StudentId,
            invitation.Student.Name,
            invitation.Student.Account,
            invitation.Student.Major,
            invitation.Inviter.Name,
            invitation.Status,
            invitation.Message,
            invitation.CreatedAt,
            invitation.ResolvedAt);
}
