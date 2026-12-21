using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using BiShe.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class InvitationsController(
    ITopicInvitationService invitations,
    ITopicService topics) : AppController
{
    [RequirePermission(PermissionCodes.InvitationsViewOwn)]
    public async Task<IActionResult> My(
        string? keyword,
        string? status,
        int page = 1,
        CancellationToken ct = default)
    {
        var rows = await invitations.GetMyInvitationsAsync(CurrentUserId, ct);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            rows = rows.Where(x =>
                x.TopicTitle.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.InvitedByName.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                (x.Message?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<TopicInvitationStatus>(status, true, out var parsed))
        {
            rows = rows.Where(x => x.Status == parsed).ToList();
        }

        ViewBag.Keyword = keyword;
        ViewBag.Status = status;
        return View(PageOf(rows, page, 8));
    }

    [RequirePermission(PermissionCodes.InvitationsRespond)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(Guid id, CancellationToken ct)
    {
        // 学生接受后才生成录取记录；服务层在事务中检查名额、专业、已有录取和 R5 联动。
        var result = await invitations.AcceptAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(My));
    }

    [RequirePermission(PermissionCodes.InvitationsRespond)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        var result = await invitations.RejectAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(My));
    }

    [RequirePermission(PermissionCodes.TopicsInviteStudent)]
    public async Task<IActionResult> Sent(
        Guid? topicId,
        string? keyword,
        string? status,
        int page = 1,
        CancellationToken ct = default)
    {
        var managedTopics = await topics.GetManagedTopicsAsync(CurrentUserId, ct);
        var selectedTopicId = topicId ?? managedTopics.FirstOrDefault()?.Id;
        var selectedTopic = selectedTopicId.HasValue
            ? managedTopics.FirstOrDefault(x => x.Id == selectedTopicId.Value)
            : null;

        IReadOnlyList<InvitationCandidateDto> candidates = [];
        IReadOnlyList<TopicInvitationDto> sent = [];
        if (selectedTopic is not null)
        {
            candidates = await invitations.SearchEligibleStudentsAsync(
                selectedTopic.Id,
                CurrentUserId,
                keyword,
                ct);
            sent = await invitations.GetTeacherInvitationsAsync(
                CurrentUserId,
                selectedTopic.Id,
                ct);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            sent = sent.Where(x =>
                x.StudentName.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.StudentAccount.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                (x.Message?.Contains(value, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<TopicInvitationStatus>(status, true, out var parsed))
        {
            sent = sent.Where(x => x.Status == parsed).ToList();
        }

        var model = new InvitationTeacherViewModel
        {
            ManagedTopics = managedTopics,
            SelectedTopic = selectedTopic,
            Keyword = keyword,
            Status = status,
            Candidates = candidates,
            Invitations = PageOf(sent, page, 8)
        };
        return View(model);
    }

    [RequirePermission(PermissionCodes.TopicsInviteStudent)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(
        Guid topicId,
        Guid studentId,
        string? message,
        CancellationToken ct)
    {
        var result = await invitations.SendAsync(topicId, studentId, CurrentUserId, message, ct);
        Flash(result);
        return RedirectToAction(nameof(Sent), new { topicId });
    }

    [RequirePermission(PermissionCodes.TopicsInviteStudent)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(Guid id, Guid topicId, CancellationToken ct)
    {
        var result = await invitations.CancelAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(Sent), new { topicId });
    }
}
