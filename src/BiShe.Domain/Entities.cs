// 领域实体只描述业务状态及实体关系，不直接依赖 EF Core、控制器或页面。
// 类图视角：这些 C# 类、属性和导航属性描述代码中的对象模型。
// 数据库视角：AppDbContext 将实体映射为数据表和外键；E-R 图还会展示主键、唯一索引和过滤唯一索引等约束。
// 因此类图与 E-R 图是同一业务模型在“代码结构”和“数据库结构”下的两种视图，不是两套独立模型。

namespace BiShe.Domain;

public sealed class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Account { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Major { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<UserRole> UserRoles { get; set; } = [];
}

public sealed class Role
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsSystem { get; set; }
    public ICollection<UserRole> UserRoles { get; set; } = [];
    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed class Permission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public sealed class UserRole
{
    // 显式关联类，AppDbContext 会把它映射为 UserRoles 关联表，并以 (UserId, RoleId) 作为复合主键。
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
}

public sealed class RolePermission
{
    // 显式关联类，AppDbContext 会把它映射为 RolePermissions 关联表，并以 (RoleId, PermissionId) 作为复合主键。
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public Guid PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
}

public sealed class Batch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AcademicYear { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset RegistrationStart { get; set; }
    public DateTimeOffset RegistrationEnd { get; set; }
    public DateTimeOffset ReviewStart { get; set; }
    public DateTimeOffset ReviewEnd { get; set; }
    public int StudentApplicationLimit { get; set; } = 3;
    public bool IsOpen { get; set; } = true;
    public bool ResultsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<Topic> Topics { get; set; } = [];
}

public sealed class Topic
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public Batch Batch { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Requirements { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string Major { get; set; } = string.Empty;
    public TopicStatus Status { get; set; } = TopicStatus.Published;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }
    public ICollection<TopicTeacher> Teachers { get; set; } = [];
    public ICollection<Application> Applications { get; set; } = [];
    public ICollection<TopicInvitation> Invitations { get; set; } = [];
}

public sealed class TopicTeacher
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public Guid TeacherId { get; set; }
    public AppUser Teacher { get; set; } = null!;
    // 保留字段用于兼容原数据结构；当前业务只承认 Primary + Accepted 的有效指导关系。
    public TeacherAssignmentRole AssignmentRole { get; set; }
    public InvitationStatus InvitationStatus { get; set; } = InvitationStatus.Accepted;
    public DateTimeOffset InvitedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RespondedAt { get; set; }
}

public sealed class Application
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public string Statement { get; set; } = string.Empty;
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public string? ReviewComment { get; set; }
    // Reviewer / ExitOperator 是对象导航属性；在数据库中分别落为 ReviewedBy / ExitedBy 两个可空外键列。
    public Guid? ReviewedBy { get; set; }
    public AppUser? Reviewer { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? StatusReason { get; set; }
    // 退出由本课题指导教师办理，以下字段记录经办人、时间和线下确认后的退出理由。
    public Guid? ExitedBy { get; set; }
    public AppUser? ExitOperator { get; set; }
    public DateTimeOffset? ExitedAt { get; set; }
    public string? ExitReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

// 教师向学生发送的课题邀请。教师不能直接把学生加入课题组，必须由学生接受后才生成 Approved 报名。
// 被拒绝或取消后不占用名额，也不阻止教师再次发送新邀请；同一课题和学生在 Pending 状态下只能有一条邀请。
public sealed class TopicInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public Guid StudentId { get; set; }
    public AppUser Student { get; set; } = null!;
    public Guid InvitedBy { get; set; }
    public AppUser Inviter { get; set; } = null!;
    public TopicInvitationStatus Status { get; set; } = TopicInvitationStatus.Pending;
    public string? Message { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ResolvedAt { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public AppUser? User { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
