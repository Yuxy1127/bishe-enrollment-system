using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class ApplicationsController(IEnrollmentService enrollments) : AppController
{
    [RequirePermission(PermissionCodes.ApplicationsViewOwn)]
    public async Task<IActionResult> My(CancellationToken ct)
    {
        return View(await enrollments.GetMyApplicationsAsync(CurrentUserId, ct));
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

    [RequirePermission(PermissionCodes.ApplicationsReview)]
    public async Task<IActionResult> ReviewQueue(string? status, string? keyword, CancellationToken ct)
    {
        ViewBag.Status = status;
        ViewBag.Keyword = keyword;
        return View(await enrollments.GetReviewQueueAsync(CurrentUserId, status, keyword, ct));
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
    public async Task<IActionResult> ExitRecords(CancellationToken ct)
    {
        return View(await enrollments.GetExitRecordsAsync(ct));
    }
}
