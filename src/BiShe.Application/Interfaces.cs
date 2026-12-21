namespace BiShe.Application;

public interface IAccountService
{
    Task<CurrentUserDto?> ValidateLoginAsync(string account, string password, CancellationToken ct = default);
    Task<CurrentUserDto?> GetUserAsync(Guid userId, CancellationToken ct = default);
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct = default);
    Task<IReadOnlySet<string>> GetPermissionsAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserSummaryDto>> GetUsersAsync(string? keyword, CancellationToken ct = default);
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PermissionDto>> GetPermissionsCatalogAsync(CancellationToken ct = default);
    Task<ServiceResult> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default);
    Task<ServiceResult> SetUserActiveAsync(Guid userId, bool isActive, CancellationToken ct = default);
    Task<ServiceResult<string>> ResetPasswordAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult> CreateRoleAsync(string code, string name, string? description, CancellationToken ct = default);
    Task<ServiceResult> DeleteRoleAsync(Guid roleId, CancellationToken ct = default);
    Task<IReadOnlySet<string>> GetRolePermissionsAsync(Guid roleId, CancellationToken ct = default);
    Task<ServiceResult> UpdateRolePermissionsAsync(Guid roleId, IReadOnlyCollection<string> permissionCodes, CancellationToken ct = default);
    Task<IReadOnlySet<Guid>> GetUserRoleIdsAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult> UpdateUserRolesAsync(Guid userId, IReadOnlyCollection<Guid> roleIds, CancellationToken ct = default);
}

public interface IBatchService
{
    Task<BatchDto?> GetCurrentAsync(CancellationToken ct = default);
    Task<IReadOnlyList<BatchDto>> GetAllAsync(CancellationToken ct = default);
    Task<BatchDto?> GetAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult> SaveAsync(SaveBatchRequest request, CancellationToken ct = default);
    Task<ServiceResult> SetResultsPublishedAsync(Guid batchId, bool published, CancellationToken ct = default);
}

public interface ITopicService
{
    Task<PagedResult<TopicSummaryDto>> SearchAsync(TopicSearchRequest request, Guid currentUserId, CancellationToken ct = default);
    Task<TopicDetailsDto?> GetDetailsAsync(Guid id, Guid currentUserId, CancellationToken ct = default);
    Task<ServiceResult<Guid>> CreateAsync(SaveTopicRequest request, Guid teacherId, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(Guid topicId, SaveTopicRequest request, Guid teacherId, CancellationToken ct = default);
    Task<ServiceResult> WithdrawAsync(Guid topicId, Guid teacherId, CancellationToken ct = default);
    Task<ServiceResult> CloseAsync(Guid topicId, Guid teacherId, CancellationToken ct = default);
    Task<IReadOnlyList<TopicSummaryDto>> GetManagedTopicsAsync(Guid teacherId, CancellationToken ct = default);
}

public interface IEnrollmentService
{
    Task<ServiceResult> SubmitAsync(Guid topicId, Guid studentId, string statement, CancellationToken ct = default);
    Task<ServiceResult> WithdrawAsync(Guid applicationId, Guid studentId, CancellationToken ct = default);
    Task<IReadOnlyList<MyApplicationDto>> GetMyApplicationsAsync(Guid studentId, CancellationToken ct = default);
    Task<IReadOnlyList<ReviewApplicationDto>> GetReviewQueueAsync(Guid teacherId, string? status, string? keyword, CancellationToken ct = default);
    Task<ServiceResult> ReviewAsync(Guid applicationId, Guid reviewerId, bool approve, string? comment, CancellationToken ct = default);
    Task<MyApplicationDto?> GetMyFinalAsync(Guid studentId, CancellationToken ct = default);
    Task<IReadOnlyList<MyStudentDto>> GetMyStudentsAsync(Guid teacherId, CancellationToken ct = default);
    Task<ServiceResult> ExitAsync(Guid applicationId, Guid teacherId, string reason, CancellationToken ct = default);
    Task<IReadOnlyList<ReviewApplicationDto>> GetExitRecordsAsync(CancellationToken ct = default);
}

public interface ITopicInvitationService
{
    Task<IReadOnlyList<TopicInvitationDto>> GetMyInvitationsAsync(Guid studentId, CancellationToken ct = default);
    Task<IReadOnlyList<TopicInvitationDto>> GetTeacherInvitationsAsync(Guid teacherId, Guid? topicId, CancellationToken ct = default);
    Task<IReadOnlyList<InvitationCandidateDto>> SearchEligibleStudentsAsync(Guid topicId, Guid teacherId, string? keyword, CancellationToken ct = default);
    Task<ServiceResult> SendAsync(Guid topicId, Guid studentId, Guid teacherId, string? message, CancellationToken ct = default);
    Task<ServiceResult> AcceptAsync(Guid invitationId, Guid studentId, CancellationToken ct = default);
    Task<ServiceResult> RejectAsync(Guid invitationId, Guid studentId, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(Guid invitationId, Guid teacherId, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(Guid userId, CancellationToken ct = default);
}

public interface IStatisticsService
{
    Task<StatisticsDto> GetAsync(CancellationToken ct = default);
    Task<byte[]> ExportApplicationsCsvAsync(CancellationToken ct = default);
}

public interface IAuditService
{
    Task<IReadOnlyList<AuditLogDto>> GetRecentAsync(string? keyword, CancellationToken ct = default);
    Task WriteAsync(Guid? userId, string action, string entityType, string? entityId, string detail, string? ipAddress, CancellationToken ct = default);
}
