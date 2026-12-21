using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class ApplicationsController(IEnrollmentService enrollments) : AppController
{
    [RequirePermission(PermissionCodes.ApplicationsViewOwn)]
    public async Task<IActionResult> My(
        string? keyword,
        string? status,
        int page = 1,
        CancellationToken ct = default)
    {
        var applications = await enrollments.GetMyApplicationsAsync(CurrentUserId, ct);
        ViewBag.ActiveCount = applications.Count(x =>
            x.Status is ApplicationStatus.Pending or ApplicationStatus.Approved);
        ViewBag.Keyword = keyword;
        ViewBag.Status = status;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            applications = applications.Where(x =>
                x.TopicTitle.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.Instructors.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.Statement.Contains(value, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<ApplicationStatus>(status, true, out var parsed))
        {
            applications = applications.Where(x => x.Status == parsed).ToList();
        }
        return View(PageOf(applications, page, 8));
    }

    [RequirePermission(PermissionCodes.ApplicationsSubmit)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid topicId, string statement, CancellationToken ct)
    {
        var result = await enrollments.SubmitAsync(topicId, CurrentUserId, statement, ct);
        Flash(result);
        return RedirectToAction("Details", "Topics", new { id = topicId });
    }

    [RequirePermission(PermissionCodes.ApplicationsWithdrawOwn)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var result = await enrollments.WithdrawAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(My));
    }

    // [RequirePermission] 在 Action 执行前由 ASP.NET Core 授权中间件检查。
    // 这里只声明功能权限 Applications.Review；进入服务层后还要校验该报名是否属于当前教师负责的课题。
    [RequirePermission(PermissionCodes.ApplicationsReview)]
    public async Task<IActionResult> ReviewQueue(
        string? status,
        string? keyword,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewBag.Status = status;
        ViewBag.Keyword = keyword;
        var applications = await enrollments.GetReviewQueueAsync(CurrentUserId, status, keyword, ct);
        return View(PageOf(applications, page, 8));
    }

    [RequirePermission(PermissionCodes.ApplicationsReview)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, bool approve, string? comment, CancellationToken ct)
    {
        var result = await enrollments.ReviewAsync(id, CurrentUserId, approve, comment, ct);
        Flash(result);
        return RedirectToAction(nameof(ReviewQueue));
    }

    [RequirePermission(PermissionCodes.ApplicationsExit)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Exit(
        Guid id,
        string reason,
        Guid? topicId,
        CancellationToken ct)
    {
        var result = await enrollments.ExitAsync(id, CurrentUserId, reason, ct);
        Flash(result);
        if (topicId.HasValue)
        {
            return RedirectToAction("Details", "Topics", new { id = topicId.Value });
        }
        return RedirectToAction(nameof(ReviewQueue), new { status = "Approved" });
    }

    [RequirePermission(PermissionCodes.StudentResultView)]
    public async Task<IActionResult> Final(CancellationToken ct)
    {
        return View(await enrollments.GetMyFinalAsync(CurrentUserId, ct));
    }

    [RequirePermission(PermissionCodes.ExitRecordsView)]
    public async Task<IActionResult> ExitRecords(
        string? keyword,
        int page = 1,
        CancellationToken ct = default)
    {
        var records = await enrollments.GetExitRecordsAsync(ct);
        ViewBag.Keyword = keyword;
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            records = records.Where(x =>
                x.StudentName.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.StudentAccount.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.TopicTitle.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                (x.ExitOperatorName?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.ExitReason?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        return View(PageOf(records, page, 8));
    }
}
