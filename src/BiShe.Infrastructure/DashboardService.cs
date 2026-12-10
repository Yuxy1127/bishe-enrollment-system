using BiShe.Application;
using BiShe.Domain;
using Microsoft.EntityFrameworkCore;

namespace BiShe.Infrastructure;

public sealed class DashboardService(
    AppDbContext db,
    IAccountService accounts,
    IBatchService batches,
    ITopicService topics,
    IEnrollmentService enrollments) : IDashboardService
{
    public async Task<DashboardDto> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await accounts.GetUserAsync(userId, ct)
            ?? throw new InvalidOperationException("用户不存在。");
        var permissions = await accounts.GetPermissionsAsync(userId, ct);
        var currentBatch = await batches.GetCurrentAsync(ct);
        var metrics = new List<DashboardMetricDto>();
        var recentTopics = new List<TopicSummaryDto>();
        var recentApplications = new List<MyApplicationDto>();
        var pendingReviews = new List<ReviewApplicationDto>();
        var pendingInvitations = new List<InvitationDto>();

        if (permissions.Contains(PermissionCodes.ApplicationsViewOwn))
        {
            var mine = await enrollments.GetMyApplicationsAsync(userId, ct);
            recentApplications = mine.Take(5).ToList();
            metrics.Add(new DashboardMetricDto(
                "我的有效报名",
                mine.Count(x => x.Status is ApplicationStatus.Pending or ApplicationStatus.Approved).ToString(),
                currentBatch is null ? "批次未开放" : $"志愿上限 {currentBatch.StudentApplicationLimit}",
                "file-text",
                "teal"));
            metrics.Add(new DashboardMetricDto(
                "已获录取",
                mine.Count(x => x.Status == ApplicationStatus.Approved).ToString(),
                mine.Any(x => x.Status == ApplicationStatus.Approved) ? "已完成导师匹配" : "等待审核结果",
                "badge-check",
                "green"));
        }

        if (permissions.Contains(PermissionCodes.ApplicationsReview))
        {
            var reviewQueue = await enrollments.GetReviewQueueAsync(userId, null, null, ct);
            pendingReviews = reviewQueue.Where(x => x.Status == ApplicationStatus.Pending).Take(6).ToList();
            var managed = await topics.GetManagedTopicsAsync(userId, ct);
            metrics.Add(new DashboardMetricDto(
                "待审核报名",
                pendingReviews.Count.ToString(),
                pendingReviews.Count == 0 ? "当前没有待处理事项" : "建议在审核期内处理",
                "clipboard-check",
                "amber"));
            metrics.Add(new DashboardMetricDto(
                "我参与的课题",
                managed.Count.ToString(),
                $"其中 {managed.Count(x => x.ApprovedCount >= x.Capacity)} 个已满额",
                "book-open",
                "navy"));
        }

        if (permissions.Contains(PermissionCodes.JointRespond))
        {
            pendingInvitations = (await topics.GetPendingInvitationsAsync(userId, ct)).Take(5).ToList();
        }

        if (permissions.Contains(PermissionCodes.StatisticsView))
        {
            var topicCount = await db.Topics.CountAsync(x => x.Status != TopicStatus.Withdrawn, ct);
            var applicationCount = await db.Applications.CountAsync(ct);
            var approvedCount = await db.Applications.CountAsync(x => x.Status == ApplicationStatus.Approved, ct);
            metrics.Add(new DashboardMetricDto(
                "有效课题",
                topicCount.ToString(),
                $"本批次报名 {applicationCount} 份",
                "layers",
                "teal"));
            metrics.Add(new DashboardMetricDto(
                "已录取人数",
                approvedCount.ToString(),
                $"审核通过率 {(applicationCount == 0 ? 0 : Math.Round(approvedCount * 100m / applicationCount, 1))}%",
                "trending-up",
                "green"));
        }

        if (permissions.Contains(PermissionCodes.TopicsView))
        {
            recentTopics = (await topics.SearchAsync(new TopicSearchRequest(null, null, null, null, 1, 4), userId, ct)).Items.ToList();
        }

        return new DashboardDto(
            user.Name,
            currentBatch,
            metrics.Take(4).ToList(),
            recentTopics,
            recentApplications,
            pendingReviews,
            pendingInvitations);
    }
}
