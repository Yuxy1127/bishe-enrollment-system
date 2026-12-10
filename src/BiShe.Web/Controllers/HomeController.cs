using System.Diagnostics;
using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class HomeController(IDashboardService dashboard) : AppController
{
    [Authorize]
    [RequirePermission(PermissionCodes.DashboardView)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await dashboard.GetAsync(CurrentUserId, ct);
        return View(model);
    }

    [AllowAnonymous]
    public IActionResult Error()
    {
        return View(new { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [AllowAnonymous]
    public IActionResult ErrorStatus(int code)
    {
        ViewData["StatusCode"] = code;
        return View();
    }
}
