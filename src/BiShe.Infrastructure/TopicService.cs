using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;
using DomainApplication = BiShe.Domain.Application;

namespace BiShe.Infrastructure;

// 当前限制：每个课题只保留一名 Primary + Accepted 指导教师，不提供课题重开、教师移交或更换入口；
// 已有 Approved 学生的课题禁止编辑和撤回，避免改变已录取学生的依据；关闭后的课题如需继续报名，只能新建课题。
public sealed class TopicService(AppDbContext db) : ITopicService
{
    public async Task<PagedResult<TopicSummaryDto>> SearchAsync(
        TopicSearchRequest request,
        Guid currentUserId,
        CancellationToken ct = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);
        var query = db.Topics.AsNoTracking()
            .Include(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Applications)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x =>
                x.Title.Contains(keyword) ||
                x.Description.Contains(keyword) ||
                x.Requirements.Contains(keyword));
        }
        if (!string.IsNullOrWhiteSpace(request.Major))
        {
            var major = request.Major.Trim();
            query = query.Where(x => x.Major == major);
        }
        if (!string.IsNullOrWhiteSpace(request.Teacher))
        {
            var teacher = request.Teacher.Trim();
            query = query.Where(x => x.Teachers.Any(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted &&
                t.Teacher.Name.Contains(teacher)));
        }
        query = request.Status?.ToLowerInvariant() switch
        {
            "published" => query.Where(x => x.Status == TopicStatus.Published),
            "closed" => query.Where(x => x.Status == TopicStatus.Closed),
            "withdrawn" => query.Where(x => x.Status == TopicStatus.Withdrawn),
            "full" => query.Where(x =>
                x.Status == TopicStatus.Published &&
                x.Applications.Count(a => a.Status == ApplicationStatus.Approved) >= x.Capacity),
            _ => query
        };

        var filtered = await query.ToListAsync(ct);
        var total = filtered.Count;
        var topics = filtered
            .OrderBy(x => x.Status == TopicStatus.Published ? 0 : 1)
            .ThenByDescending(x => x.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var items = topics.Select(x => MapSummary(x, currentUserId)).ToList();
        return new PagedResult<TopicSummaryDto>(items, page, pageSize, total);
    }

    public async Task<TopicDetailsDto?> GetDetailsAsync(Guid id, Guid currentUserId, CancellationToken ct = default)
    {
        var topic = await db.Topics.AsNoTracking()
            .Include(x => x.Teachers)
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Applications)
            .ThenInclude(x => x.Student)
            .Include(x => x.Applications)
            .ThenInclude(x => x.Reviewer)
            .Include(x => x.Applications)
            .ThenInclude(x => x.ExitOperator)
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (topic is null)
        {
            return null;
        }

        // 有效指导关系统一为 Primary + Accepted；只有本课题教师可以查看报名明细。
        var assignments = topic.Teachers
            .Where(x =>
                x.AssignmentRole == TeacherAssignmentRole.Primary &&
                x.InvitationStatus == InvitationStatus.Accepted)
            .OrderBy(x => x.Teacher.Name)
            .ToList();
        var mine = assignments.FirstOrDefault(x => x.TeacherId == currentUserId);
        var canManage = mine is not null;
        var approved = topic.Applications.Count(x => x.Status == ApplicationStatus.Approved);
        var pending = topic.Applications.Count(x => x.Status == ApplicationStatus.Pending);
        var instructors = assignments.Select(x => new InstructorDto(
            x.TeacherId, x.Teacher.Name, x.Teacher.Account)).ToList();
        var applications = canManage
            ? topic.Applications
                .OrderBy(x => StatusOrder(x.Status))
                .ThenByDescending(x => x.CreatedAt)
                .Select(x => MapApplication(x, topic.Title, instructors))
                .ToList()
            : [];

        return new TopicDetailsDto(
            topic.Id, topic.BatchId, topic.Title, topic.Description, topic.Requirements, topic.Major,
            topic.Capacity, pending, approved, Math.Max(0, topic.Capacity - approved), topic.Status,
            topic.UpdatedAt, topic.ClosedAt, canManage, instructors, applications);
    }

    public async Task<ServiceResult<Guid>> CreateAsync(
        SaveTopicRequest request,
        Guid teacherId,
        CancellationToken ct = default)
    {
        var validation = ValidateTopic(request);
        if (!validation.Success)
        {
            return ServiceResult<Guid>.Fail(validation.Message);
        }

        var batch = await db.Batches.Where(x => x.IsOpen)
            .OrderByDescending(x => x.AcademicYear)
            .FirstOrDefaultAsync(ct);
        if (batch is null)
        {
            return ServiceResult<Guid>.Fail("当前没有开放批次，无法发布课题。");
        }
        var teacher = await db.Users.SingleOrDefaultAsync(x => x.Id == teacherId && x.IsActive, ct);
        if (teacher is null)
        {
            return ServiceResult<Guid>.Fail("教师账号不可用。");
        }

        var topic = new Topic
        {
            BatchId = batch.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Requirements = request.Requirements.Trim(),
            Capacity = request.Capacity,
            Major = request.Major.Trim(),
            Status = TopicStatus.Published
        };
        db.Topics.Add(topic);
        db.TopicTeachers.Add(new TopicTeacher
        {
            Topic = topic,
            TeacherId = teacherId,
            AssignmentRole = TeacherAssignmentRole.Primary,
            InvitationStatus = InvitationStatus.Accepted,
            RespondedAt = DateTimeOffset.Now
        });
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId,
            Action = "发布课题",
            EntityType = "Topic",
            EntityId = topic.Id.ToString(),
            Detail = $"{teacher.Name} 发布课题“{topic.Title}”，名额 {topic.Capacity}。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult<Guid>.Ok(topic.Id, "课题已发布。");
    }

    public async Task<ServiceResult> UpdateAsync(
        Guid topicId,
        SaveTopicRequest request,
        Guid teacherId,
        CancellationToken ct = default)
    {
        var validation = ValidateTopic(request);
        if (!validation.Success)
        {
            return validation;
        }

        var topic = await db.Topics.Include(x => x.Teachers).Include(x => x.Applications)
            .SingleOrDefaultAsync(x => x.Id == topicId, ct);
        if (topic is null)
        {
            return ServiceResult.Fail("课题不存在。");
        }
        var primary = GetPrimary(topic, teacherId);
        if (primary is null)
        {
            return ServiceResult.Fail("只有本课题的指导教师可以编辑课题。");
        }
        if (topic.Status == TopicStatus.Withdrawn)
        {
            return ServiceResult.Fail("已撤回课题不能编辑。");
        }
        if (topic.Applications.Any(x => x.Status == ApplicationStatus.Approved))
        {
            return ServiceResult.Fail("已有学生被录取，不能编辑课题。");
        }

        topic.Title = request.Title.Trim();
        topic.Description = request.Description.Trim();
        topic.Requirements = request.Requirements.Trim();
        topic.Capacity = request.Capacity;
        topic.Major = request.Major.Trim();
        topic.UpdatedAt = DateTimeOffset.Now;
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId,
            Action = "编辑课题",
            EntityType = "Topic",
            EntityId = topic.Id.ToString(),
            Detail = $"编辑课题“{topic.Title}”，名额调整为 {topic.Capacity}。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("课题已更新。");
    }

    public async Task<ServiceResult> WithdrawAsync(Guid topicId, Guid teacherId, CancellationToken ct = default)
    {
        var topic = await db.Topics.Include(x => x.Teachers).Include(x => x.Applications)
            .SingleOrDefaultAsync(x => x.Id == topicId, ct);
        if (topic is null || GetPrimary(topic, teacherId) is null)
        {
            return ServiceResult.Fail("课题不存在或您不是本课题的指导教师。");
        }
        if (topic.Applications.Any(x => x.Status == ApplicationStatus.Approved))
        {
            return ServiceResult.Fail("已有学生被录取，不能撤回课题。");
        }
        if (topic.Status == TopicStatus.Withdrawn)
        {
            return ServiceResult.Fail("课题已经撤回。");
        }

        topic.Status = TopicStatus.Withdrawn;
        topic.UpdatedAt = DateTimeOffset.Now;
        foreach (var pending in topic.Applications.Where(x => x.Status == ApplicationStatus.Pending))
        {
            pending.Status = ApplicationStatus.Invalidated;
            pending.StatusReason = "课题已撤回";
        }
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId,
            Action = "撤回课题",
            EntityType = "Topic",
            EntityId = topic.Id.ToString(),
            Detail = $"撤回课题“{topic.Title}”，同步失效 {topic.Applications.Count(x => x.Status == ApplicationStatus.Invalidated)} 条待审核报名。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("课题已撤回，相关待审核报名已失效。");
    }

    public async Task<ServiceResult> CloseAsync(Guid topicId, Guid teacherId, CancellationToken ct = default)
    {
        var topic = await db.Topics.Include(x => x.Teachers).SingleOrDefaultAsync(x => x.Id == topicId, ct);
        if (topic is null || GetPrimary(topic, teacherId) is null)
        {
            return ServiceResult.Fail("课题不存在或您不是本课题的指导教师。");
        }
        if (topic.Status == TopicStatus.Withdrawn)
        {
            return ServiceResult.Fail("已撤回课题不能关闭报名。");
        }
        topic.Status = TopicStatus.Closed;
        topic.ClosedAt = DateTimeOffset.Now;
        topic.UpdatedAt = DateTimeOffset.Now;
        db.AuditLogs.Add(new AuditLog
        {
            UserId = teacherId,
            Action = "手动关闭报名",
            EntityType = "Topic",
            EntityId = topic.Id.ToString(),
            Detail = $"提前关闭课题“{topic.Title}”的报名。"
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult.Ok("课题报名已提前关闭。");
    }

    public async Task<IReadOnlyList<TopicSummaryDto>> GetManagedTopicsAsync(Guid teacherId, CancellationToken ct = default)
    {
        // 服务层按当前教师 ID 与有效指导关系过滤，不能仅凭传入的课题 ID 访问或管理他人课题。
        var topics = await db.Topics.AsNoTracking()
            .Where(x => x.Teachers.Any(t =>
                t.TeacherId == teacherId &&
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .Include(x => x.Teachers.Where(t =>
                t.AssignmentRole == TeacherAssignmentRole.Primary &&
                t.InvitationStatus == InvitationStatus.Accepted))
            .ThenInclude(x => x.Teacher)
            .Include(x => x.Applications)
            .ToListAsync(ct);
        return topics.OrderByDescending(x => x.UpdatedAt).Select(x => MapSummary(x, teacherId)).ToList();
    }

    private static ServiceResult ValidateTopic(SaveTopicRequest request)
    {
        if (request.Title.Trim().Length < 4)
        {
            return ServiceResult.Fail("题目名称至少需要 4 个字符。");
        }
        if (request.Description.Trim().Length < 10)
        {
            return ServiceResult.Fail("课题简介至少需要 10 个字符。");
        }
        if (request.Requirements.Trim().Length < 5)
        {
            return ServiceResult.Fail("学生要求至少需要 5 个字符。");
        }
        if (request.Capacity < 1)
        {
            return ServiceResult.Fail("名额必须是大于 0 的整数。");
        }
        if (string.IsNullOrWhiteSpace(request.Major))
        {
            return ServiceResult.Fail("请填写面向专业。");
        }
        return ServiceResult.Ok();
    }

    // 当前版本每门课题只保留一名指导教师，因此数据范围判断必须同时满足 Primary 与 Accepted。
    private static TopicTeacher? GetPrimary(Topic topic, Guid teacherId) =>
        topic.Teachers.SingleOrDefault(x =>
            x.TeacherId == teacherId &&
            x.AssignmentRole == TeacherAssignmentRole.Primary &&
            x.InvitationStatus == InvitationStatus.Accepted);

    private static TopicSummaryDto MapSummary(Topic topic, Guid currentUserId)
    {
        var primary = topic.Teachers.FirstOrDefault(x =>
            x.AssignmentRole == TeacherAssignmentRole.Primary &&
            x.InvitationStatus == InvitationStatus.Accepted);
        return new TopicSummaryDto(
            topic.Id,
            topic.Title,
            topic.Description,
            topic.Requirements,
            topic.Major,
            topic.Capacity,
            topic.Applications.Count(x => x.Status == ApplicationStatus.Pending),
            topic.Applications.Count(x => x.Status == ApplicationStatus.Approved),
            topic.Status,
            primary?.Teacher.Name ?? "—",
            primary?.Teacher.Name ?? "—",
            topic.UpdatedAt,
            primary?.TeacherId == currentUserId);
    }

    private static ReviewApplicationDto MapApplication(
        DomainApplication application,
        string topicTitle,
        IReadOnlyList<InstructorDto> instructors)
    {
        return new ReviewApplicationDto(
            application.Id,
            application.TopicId,
            topicTitle,
            application.Student.Name,
            application.Student.Account,
            application.Student.Major,
            application.Statement,
            application.Status,
            application.ReviewComment,
            application.StatusReason,
            application.Reviewer?.Name,
            application.ReviewedAt,
            application.CreatedAt,
            string.Join("、", instructors.Select(x => x.Name)),
            application.ExitReason,
            application.ExitOperator?.Name,
            application.ExitedAt);
    }

    private static int StatusOrder(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => 0,
        ApplicationStatus.Approved => 1,
        ApplicationStatus.Rejected => 2,
        ApplicationStatus.Invalidated => 3,
        ApplicationStatus.Withdrawn => 4,
        ApplicationStatus.Exited => 5,
        _ => 9
    };
}
