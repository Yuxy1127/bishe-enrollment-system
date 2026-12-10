using BiShe.Application;
using BiShe.Domain;
using BiShe.Web.Authorization;
using BiShe.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

public sealed class TopicsController(
    ITopicService topics,
    IAccountService accounts) : AppController
{
    private static readonly string[] Majors =
    [
        "计算机科学与技术",
        "软件工程",
        "人工智能",
        "数据科学与大数据技术",
        "网络工程",
        "信息安全"
    ];

    [RequirePermission(PermissionCodes.TopicsView)]
    public async Task<IActionResult> Index(
        string? keyword,
        string? major,
        string? teacher,
        string? status,
        int page = 1,
        CancellationToken ct = default)
    {
        var request = new TopicSearchRequest(keyword, major, teacher, status, page, 8);
        var result = await topics.SearchAsync(request, CurrentUserId, ct);
        ViewBag.Keyword = keyword;
        ViewBag.Major = major;
        ViewBag.Teacher = teacher;
        ViewBag.Status = status;
        ViewBag.Majors = Majors;
        return View(result);
    }

    [RequirePermission(PermissionCodes.TopicsView)]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var model = await topics.GetDetailsAsync(id, CurrentUserId, ct);
        if (model is null)
        {
            return NotFound();
        }
        var permissions = await accounts.GetPermissionsAsync(CurrentUserId, ct);
        var user = await accounts.GetUserAsync(CurrentUserId, ct);
        var isApplicant = permissions.Contains(PermissionCodes.ApplicationsSubmit);
        var majorEligible = user is not null && IsMajorEligible(user.Major, model.Major);
        ViewBag.IsStudentApplicant = isApplicant;
        ViewBag.MajorEligible = majorEligible;
        ViewBag.StudentMajor = user?.Major;
        ViewBag.CanApply = isApplicant && majorEligible;
        return View(model);
    }

    [RequirePermission(PermissionCodes.TopicsCreate)]
    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Majors = Majors;
        return View(new TopicFormViewModel());
    }

    [RequirePermission(PermissionCodes.TopicsCreate)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TopicFormViewModel model, CancellationToken ct)
    {
        ViewBag.Majors = Majors;
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        var result = await topics.CreateAsync(
            new SaveTopicRequest(model.Title, model.Description, model.Requirements, model.Capacity, model.Major),
            CurrentUserId,
            ct);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [RequirePermission(PermissionCodes.TopicsManageOwn)]
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var details = await topics.GetDetailsAsync(id, CurrentUserId, ct);
        if (details is null)
        {
            return NotFound();
        }
        if (!details.CanManage)
        {
            return Forbid();
        }
        ViewBag.Majors = Majors;
        return View("Form", new TopicFormViewModel
        {
            Id = details.Id,
            Title = details.Title,
            Description = details.Description,
            Requirements = details.Requirements,
            Capacity = details.Capacity,
            Major = details.Major
        });
    }

    [RequirePermission(PermissionCodes.TopicsManageOwn)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, TopicFormViewModel model, CancellationToken ct)
    {
        ViewBag.Majors = Majors;
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }
        var result = await topics.UpdateAsync(
            id,
            new SaveTopicRequest(model.Title, model.Description, model.Requirements, model.Capacity, model.Major),
            CurrentUserId,
            ct);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View("Form", model);
        }
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [RequirePermission(PermissionCodes.TopicsWithdraw)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var result = await topics.WithdrawAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [RequirePermission(PermissionCodes.TopicsManageOwn)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var result = await topics.CloseAsync(id, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [RequirePermission(PermissionCodes.JointInvite)]
    [HttpGet]
    public async Task<IActionResult> TeacherLookup(string keyword, CancellationToken ct)
    {
        var items = await accounts.SearchTeachersAsync(keyword, ct);
        return Json(items.Where(x => x.Id != CurrentUserId));
    }

    [RequirePermission(PermissionCodes.JointInvite)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(Guid id, Guid teacherId, CancellationToken ct)
    {
        var result = await topics.InviteJointAsync(id, CurrentUserId, teacherId, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [RequirePermission(PermissionCodes.JointManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveJoint(Guid topicId, Guid assignmentId, CancellationToken ct)
    {
        var result = await topics.RemoveJointAsync(assignmentId, CurrentUserId, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = topicId });
    }

    [RequirePermission(PermissionCodes.JointManage)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferPrimary(Guid id, Guid teacherId, CancellationToken ct)
    {
        var result = await topics.TransferPrimaryAsync(id, CurrentUserId, teacherId, ct);
        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    private static bool IsMajorEligible(string? studentMajor, string topicMajor)
    {
        if (string.IsNullOrWhiteSpace(studentMajor))
        {
            return false;
        }

        var targetMajor = topicMajor.Trim();
        return targetMajor is "不限" or "不限专业" ||
               string.Equals(studentMajor.Trim(), targetMajor, StringComparison.OrdinalIgnoreCase);
    }
}
