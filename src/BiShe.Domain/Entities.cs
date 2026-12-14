//定义AppUser,Role,Permission,UserRole,RolePermission核心类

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
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
}

public sealed class RolePermission
{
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
}

public sealed class TopicTeacher
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;
    public Guid TeacherId { get; set; }
    public AppUser Teacher { get; set; } = null!;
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
    public Guid? ReviewedBy { get; set; }
    public AppUser? Reviewer { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? StatusReason { get; set; }
    public Guid? ExitedBy { get; set; }
    public AppUser? ExitOperator { get; set; }
    public DateTimeOffset? ExitedAt { get; set; }
    public string? ExitReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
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
