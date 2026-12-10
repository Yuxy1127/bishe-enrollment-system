using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class JointController(ITopicService topics) : AppController
{
    [RequirePermission(PermissionCodes.JointRespond)]
    public async Task<IActionResult> Invitations(CancellationToken ct)
    {
        return View(await topics.GetPendingInvitationsAsync(CurrentUserId, ct));
    }

    [RequirePermission(PermissionCodes.JointRespond)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(Guid id, bool accept, CancellationToken ct)
    {
        var result = await topics.RespondInvitationAsync(id, CurrentUserId, accept, ct);
        Flash(result);
        return RedirectToAction(nameof(Invitations));
    }
}
