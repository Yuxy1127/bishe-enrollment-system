using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using BiShe.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class AdminController(
    IAccountService accounts,
    IBatchService batches,
    IStatisticsService statistics,
    IAuditService audit) : AppController
{
    [RequirePermission(PermissionCodes.UsersManage)]
    public async Task<IActionResult> Users(
        string? keyword,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewBag.Keyword = keyword;
        ViewBag.Roles = await accounts.GetRolesAsync(ct);
        var users = await accounts.GetUsersAsync(keyword, ct);
        return View(PageOf(users, page, 8));
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpGet]
    public async Task<IActionResult> CreateUser(CancellationToken ct)
    {
        ViewBag.Roles = await accounts.GetRolesAsync(ct);
        return View(new CreateUserViewModel());
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model, CancellationToken ct)
    {
        // 新建用户时直接分配角色；角色与权限是数据库数据，创建后用户下一次请求即可获得对应访问能力。
        ViewBag.Roles = await accounts.GetRolesAsync(ct);
        if (model.RoleIds.Count == 0)
        {
            ModelState.AddModelError(nameof(model.RoleIds), "请至少选择一个角色。");
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accounts.CreateUserAsync(new CreateUserRequest(
            model.Account,
            model.Name,
            model.Password,
            model.Email,
            model.Major,
            model.RoleIds), ct);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }
        Flash(result);
        return RedirectToAction(nameof(Users));
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUser(Guid id, bool isActive, CancellationToken ct)
    {
        var result = await accounts.SetUserActiveAsync(id, isActive, ct);
        Flash(result);
        return RedirectToAction(nameof(Users));
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken ct)
    {
        var result = await accounts.ResetPasswordAsync(id, ct);
        TempData["ToastType"] = result.Success ? "success" : "error";
        TempData["ToastMessage"] = result.Message;
        if (result.Success)
        {
            TempData["TempPassword"] = result.Data;
        }
        return RedirectToAction(nameof(Users));
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpGet]
    public async Task<IActionResult> UserRoles(Guid id, CancellationToken ct)
    {
        var user = (await accounts.GetUsersAsync(null, ct)).SingleOrDefault(x => x.Id == id);
        if (user is null)
        {
            return NotFound();
        }
        ViewBag.User = user;
        ViewBag.Roles = await accounts.GetRolesAsync(ct);
        ViewBag.Selected = await accounts.GetUserRoleIdsAsync(id, ct);
        return View();
    }

    [RequirePermission(PermissionCodes.UsersManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UserRoles(Guid id, List<Guid> roleIds, CancellationToken ct)
    {
        var result = await accounts.UpdateUserRolesAsync(id, roleIds, ct);
        Flash(result);
        return RedirectToAction(nameof(UserRoles), new { id });
    }

    [RequirePermission(PermissionCodes.RolesManage)]
    public async Task<IActionResult> Roles(CancellationToken ct)
    {
        return View(await accounts.GetRolesAsync(ct));
    }

    [RequirePermission(PermissionCodes.RolesManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateRole(RoleFormViewModel model, CancellationToken ct)
    {
        // 教学秘书等新角色的演示入口：角色创建和权限配置写入数据库，不需要改代码或重新编译程序。
        if (!ModelState.IsValid)
        {
            TempData["ToastType"] = "error";
            TempData["ToastMessage"] = ModelState.Values
                .SelectMany(x => x.Errors)
                .Select(x => x.ErrorMessage)
                .FirstOrDefault() ?? "请检查角色信息。";
            return RedirectToAction(nameof(Roles));
        }
        var result = await accounts.CreateRoleAsync(model.Code, model.Name, model.Description, ct);
        Flash(result);
        return RedirectToAction(nameof(Roles));
    }

    [RequirePermission(PermissionCodes.RolesManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRole(Guid id, CancellationToken ct)
    {
        // 删除动作需要 Roles.Manage 权限和防伪令牌；内置角色及仍被用户使用的角色由服务层拒绝。
        var result = await accounts.DeleteRoleAsync(id, ct);
        Flash(result);
        return RedirectToAction(nameof(Roles));
    }

    [RequirePermission(PermissionCodes.RolesManage)]
    [HttpGet]
    public async Task<IActionResult> RolePermissions(Guid id, CancellationToken ct)
    {
        var role = (await accounts.GetRolesAsync(ct)).SingleOrDefault(x => x.Id == id);
        if (role is null)
        {
            return NotFound();
        }
        ViewBag.Role = role;
        ViewBag.Selected = await accounts.GetRolePermissionsAsync(id, ct);
        return View(await accounts.GetPermissionsCatalogAsync(ct));
    }

    [RequirePermission(PermissionCodes.RolesManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RolePermissions(Guid id, List<string> permissionCodes, CancellationToken ct)
    {
        // 保存勾选的权限点后，下一次受保护请求会重新查询数据库权限，不需要用户重新登录。
        var result = await accounts.UpdateRolePermissionsAsync(id, permissionCodes, ct);
        Flash(result);
        return RedirectToAction(nameof(RolePermissions), new { id });
    }

    [RequirePermission(PermissionCodes.BatchesManage)]
    public async Task<IActionResult> Batches(CancellationToken ct)
    {
        return View(await batches.GetAllAsync(ct));
    }

    [RequirePermission(PermissionCodes.BatchesManage)]
    [HttpGet]
    public async Task<IActionResult> BatchForm(Guid? id, CancellationToken ct)
    {
        if (id.HasValue)
        {
            var batch = await batches.GetAsync(id.Value, ct);
            if (batch is null)
            {
                return NotFound();
            }
            return View(new BatchFormViewModel
            {
                Id = batch.Id,
                AcademicYear = batch.AcademicYear,
                Name = batch.Name,
                RegistrationStart = batch.RegistrationStart,
                RegistrationEnd = batch.RegistrationEnd,
                ReviewStart = batch.ReviewStart,
                ReviewEnd = batch.ReviewEnd,
                StudentApplicationLimit = batch.StudentApplicationLimit,
                IsOpen = batch.IsOpen
            });
        }

        var now = DateTimeOffset.Now;
        return View(new BatchFormViewModel
        {
            AcademicYear = now.Year + "-" + (now.Year + 1),
            Name = now.Year + "-" + (now.Year + 1) + " 学年本科毕业设计",
            RegistrationStart = now.Date,
            RegistrationEnd = now.Date.AddDays(30),
            ReviewStart = now.Date.AddDays(1),
            ReviewEnd = now.Date.AddDays(45)
        });
    }

    [RequirePermission(PermissionCodes.BatchesManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BatchForm(BatchFormViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        var result = await batches.SaveAsync(new SaveBatchRequest(
            model.Id,
            model.AcademicYear,
            model.Name,
            model.RegistrationStart,
            model.RegistrationEnd,
            model.ReviewStart,
            model.ReviewEnd,
            model.StudentApplicationLimit,
            model.IsOpen), ct);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }
        Flash(result);
        return RedirectToAction(nameof(Batches));
    }

    [RequirePermission(PermissionCodes.ResultsPublish)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PublishResults(Guid id, bool published, CancellationToken ct)
    {
        var result = await batches.SetResultsPublishedAsync(id, published, ct);
        Flash(result);
        return RedirectToAction(nameof(Batches));
    }

    [RequirePermission(PermissionCodes.LogsView)]
    public async Task<IActionResult> Logs(
        string? keyword,
        int page = 1,
        CancellationToken ct = default)
    {
        ViewBag.Keyword = keyword;
        var logs = await audit.GetRecentAsync(keyword, ct);
        return View(PageOf(logs, page, 10));
    }

    [RequirePermission(PermissionCodes.StatisticsView)]
    public async Task<IActionResult> Statistics(CancellationToken ct)
    {
        return View(await statistics.GetAsync(ct));
    }

    [RequirePermission(PermissionCodes.StatisticsView)]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var bytes = await statistics.ExportApplicationsCsvAsync(ct);
        return File(bytes, "text/csv; charset=utf-8", $"毕业设计报名名单_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }
}
