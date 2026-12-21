using BiShe.Domain;

namespace BiShe.Application;

public sealed record ServiceResult(bool Success, string Message)
{
    public static ServiceResult Ok(string message = "操作成功") => new(true, message);
    public static ServiceResult Fail(string message) => new(false, message);
}

public sealed record ServiceResult<T>(bool Success, string Message, T? Data)
{
    public static ServiceResult<T> Ok(T data, string message = "操作成功") => new(true, message, data);
    public static ServiceResult<T> Fail(string message) => new(false, message, default);
}

public sealed record CurrentUserDto(Guid Id, string Account, string Name, string? Major);

public sealed record UserProfileDto(
    Guid Id,
    string Account,
    string Name,
    string? Email,
    string? Major,
    IReadOnlyList<string> Roles);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

public sealed record BatchDto(
    Guid Id,
    string AcademicYear,
    string Name,
    DateTimeOffset RegistrationStart,
    DateTimeOffset RegistrationEnd,
    DateTimeOffset ReviewStart,
    DateTimeOffset ReviewEnd,
    int StudentApplicationLimit,
    bool IsOpen,
    bool ResultsPublished)
{
    public bool RegistrationOpen =>
        IsOpen && DateTimeOffset.Now >= RegistrationStart && DateTimeOffset.Now <= RegistrationEnd;

    public bool ReviewOpen =>
        IsOpen && DateTimeOffset.Now >= ReviewStart && DateTimeOffset.Now <= ReviewEnd;
}

public sealed record SaveBatchRequest(
    Guid? Id,
    string AcademicYear,
    string Name,
    DateTimeOffset RegistrationStart,
    DateTimeOffset RegistrationEnd,
    DateTimeOffset ReviewStart,
    DateTimeOffset ReviewEnd,
    int StudentApplicationLimit,
    bool IsOpen);

public sealed record InstructorDto(
    Guid TeacherId,
    string Name,
    string Account);

public sealed record TopicSummaryDto(
    Guid Id,
    string Title,
    string Description,
    string Requirements,
    string Major,
    int Capacity,
    int PendingCount,
    int ApprovedCount,
    TopicStatus Status,
    string PrimaryTeacher,
    string Instructors,
    DateTimeOffset UpdatedAt,
    bool CanManage);

public sealed record TopicDetailsDto(
    Guid Id,
    Guid BatchId,
    string Title,
    string Description,
    string Requirements,
    string Major,
    int Capacity,
    int PendingCount,
    int ApprovedCount,
    int Remaining,
    TopicStatus Status,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ClosedAt,
    bool CanManage,
    IReadOnlyList<InstructorDto> Instructors,
    IReadOnlyList<ReviewApplicationDto> Applications);

public sealed record TopicSearchRequest(
    string? Keyword,
    string? Major,
    string? Teacher,
    string? Status,
    int Page = 1,
    int PageSize = 8);

public sealed record SaveTopicRequest(
    string Title,
    string Description,
    string Requirements,
    int Capacity,
    string Major);

public sealed record ReviewApplicationDto(
    Guid Id,
    Guid TopicId,
    string TopicTitle,
    string StudentName,
    string StudentAccount,
    string? StudentMajor,
    string Statement,
    ApplicationStatus Status,
    string? ReviewComment,
    string? StatusReason,
    string? ReviewerName,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset CreatedAt,
    string Instructors,
    string? ExitReason,
    string? ExitOperatorName,
    DateTimeOffset? ExitedAt);

public sealed record MyApplicationDto(
    Guid Id,
    Guid TopicId,
    string TopicTitle,
    string Instructors,
    ApplicationStatus Status,
    string Statement,
    string? ReviewComment,
    string? StatusReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record MyStudentDto(
    Guid ApplicationId,
    Guid StudentId,
    string StudentName,
    string StudentAccount,
    string? Major,
    string TopicTitle,
    ApplicationStatus Status,
    DateTimeOffset ApprovedAt);

public sealed record TopicInvitationDto(
    Guid Id,
    Guid TopicId,
    string TopicTitle,
    string TopicMajor,
    Guid StudentId,
    string StudentName,
    string StudentAccount,
    string? StudentMajor,
    string InvitedByName,
    TopicInvitationStatus Status,
    string? Message,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record InvitationCandidateDto(
    Guid StudentId,
    string StudentName,
    string StudentAccount,
    string? Major,
    bool IsEligible,
    string? IneligibleReason);

public sealed record DashboardDto(
    string GreetingName,
    BatchDto? CurrentBatch,
    IReadOnlyList<DashboardMetricDto> Metrics,
    IReadOnlyList<TopicSummaryDto> RecentTopics,
    IReadOnlyList<MyApplicationDto> RecentApplications,
    IReadOnlyList<ReviewApplicationDto> PendingReviews);

public sealed record DashboardMetricDto(string Label, string Value, string Hint, string Icon, string Tone);

public sealed record UserSummaryDto(
    Guid Id,
    string Account,
    string Name,
    string? Email,
    string? Major,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> Roles);

public sealed record CreateUserRequest(
    string Account,
    string Name,
    string Password,
    string? Email,
    string? Major,
    IReadOnlyList<Guid> RoleIds);

public sealed record RoleDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsSystem,
    int UserCount,
    int PermissionCount);

public sealed record PermissionDto(Guid Id, string Code, string Name, string Group);

public sealed record AuditLogDto(
    Guid Id,
    string UserName,
    string Action,
    string EntityType,
    string? EntityId,
    string Detail,
    string? IpAddress,
    DateTimeOffset CreatedAt);

public sealed record StudentMatchDto(string StudentName, string StudentAccount, string? Major, string Status);

public sealed record StatisticsDto(
    int TopicCount,
    int ApplicationCount,
    int ApprovedCount,
    int PendingCount,
    decimal MatchRate,
    IReadOnlyList<StudentMatchDto> UnmatchedStudents,
    IReadOnlyList<TopicSummaryDto> TopicRows);
