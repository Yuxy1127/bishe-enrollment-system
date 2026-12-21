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
    // 当前专业列表在代码中维护；权限和角色可数据配置，但新增专业仍需修改代码，
    // 后续可迁移为数据库中的专业字典表，避免代码与教务数据不一致。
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

    [RequirePermission(PermissionCodes.TopicsManageOwn)]
    public async Task<IActionResult> My(
        string? keyword,
        string? status,
        int page = 1,
        CancellationToken ct = default)
    {
        var managed = await topics.GetManagedTopicsAsync(CurrentUserId, ct);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var value = keyword.Trim();
            managed = managed.Where(x =>
                x.Title.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.Description.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                x.Major.Contains(value, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        managed = status?.ToLowerInvariant() switch
        {
            "published" => managed.Where(x =>
                x.Status == TopicStatus.Published && x.ApprovedCount < x.Capacity).ToList(),
            "full" => managed.Where(x =>
                x.Status == TopicStatus.Published && x.ApprovedCount >= x.Capacity).ToList(),
            "closed" => managed.Where(x => x.Status == TopicStatus.Closed).ToList(),
            "withdrawn" => managed.Where(x => x.Status == TopicStatus.Withdrawn).ToList(),
            _ => managed
        };

        ViewBag.Keyword = keyword;
        ViewBag.Status = status;
        const int pageSize = 8;
        var pageNumber = Math.Max(1, page);
        var total = managed.Count;
        var items = managed
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToList();
        return View(new PagedResult<TopicSummaryDto>(items, pageNumber, pageSize, total));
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
        // 页面上的专业判断只用于决定是否显示报名入口；提交和审核时服务层仍会重新校验。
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
