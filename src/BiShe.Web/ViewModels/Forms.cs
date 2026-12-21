using System.ComponentModel.DataAnnotations;
using BiShe.Application;

namespace BiShe.Web.ViewModels;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "请输入账号")]
    [Display(Name = "账号")]
    public string Account { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入密码")]
    [DataType(DataType.Password)]
    [Display(Name = "密码")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "保持登录")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public sealed class ChangePasswordViewModel
{
    [Required(ErrorMessage = "请输入当前密码")]
    [DataType(DataType.Password)]
    [Display(Name = "当前密码")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "请输入新密码")]
    [MinLength(8, ErrorMessage = "新密码至少 8 个字符")]
    [DataType(DataType.Password)]
    [Display(Name = "新密码")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "请再次输入新密码")]
    [Compare(nameof(NewPassword), ErrorMessage = "两次输入的新密码不一致")]
    [DataType(DataType.Password)]
    [Display(Name = "确认新密码")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class TopicFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "请填写题目名称")]
    [StringLength(150, MinimumLength = 4, ErrorMessage = "题目名称需为 4 至 150 个字符")]
    [Display(Name = "题目名称")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写课题简介")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "课题简介需为 10 至 2000 个字符")]
    [Display(Name = "课题简介")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写学生要求")]
    [StringLength(1000, MinimumLength = 5, ErrorMessage = "学生要求需为 5 至 1000 个字符")]
    [Display(Name = "学生要求")]
    public string Requirements { get; set; } = string.Empty;

    [Range(1, 100, ErrorMessage = "名额需为 1 至 100 的整数")]
    [Display(Name = "名额上限")]
    public int Capacity { get; set; } = 2;

    [Required(ErrorMessage = "请选择面向专业")]
    [Display(Name = "面向专业")]
    public string Major { get; set; } = string.Empty;
}

public sealed class CreateUserViewModel
{
    [Required(ErrorMessage = "请填写账号")]
    [MinLength(3, ErrorMessage = "账号至少 3 个字符")]
    [Display(Name = "账号")]
    public string Account { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写姓名")]
    [MinLength(2, ErrorMessage = "姓名至少 2 个字符")]
    [Display(Name = "姓名")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写初始密码")]
    [MinLength(8, ErrorMessage = "初始密码至少 8 个字符")]
    [DataType(DataType.Password)]
    [Display(Name = "初始密码")]
    public string Password { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "邮箱格式不正确")]
    [Display(Name = "邮箱")]
    public string? Email { get; set; }

    [Display(Name = "专业")]
    public string? Major { get; set; }

    [Display(Name = "角色")]
    public List<Guid> RoleIds { get; set; } = [];
}

public sealed class RoleFormViewModel
{
    [Required(ErrorMessage = "请填写角色编码")]
    [MinLength(2, ErrorMessage = "角色编码至少 2 个字符")]
    [Display(Name = "角色编码")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写角色名称")]
    [MinLength(2, ErrorMessage = "角色名称至少 2 个字符")]
    [Display(Name = "角色名称")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "角色说明")]
    public string? Description { get; set; }
}

public sealed class BatchFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "请填写学年")]
    [Display(Name = "学年")]
    public string AcademicYear { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写批次名称")]
    [Display(Name = "批次名称")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "请选择报名开始时间")]
    [Display(Name = "报名开始")]
    public DateTimeOffset RegistrationStart { get; set; }

    [Required(ErrorMessage = "请选择报名结束时间")]
    [Display(Name = "报名结束")]
    public DateTimeOffset RegistrationEnd { get; set; }

    [Required(ErrorMessage = "请选择审核开始时间")]
    [Display(Name = "审核开始")]
    public DateTimeOffset ReviewStart { get; set; }

    [Required(ErrorMessage = "请选择审核结束时间")]
    [Display(Name = "审核结束")]
    public DateTimeOffset ReviewEnd { get; set; }

    [Range(1, 10, ErrorMessage = "志愿数需为 1 至 10")]
    [Display(Name = "学生志愿数")]
    public int StudentApplicationLimit { get; set; } = 3;

    [Display(Name = "开放批次")]
    public bool IsOpen { get; set; } = true;
}

public sealed class InvitationTeacherViewModel
{
    public IReadOnlyList<TopicSummaryDto> ManagedTopics { get; init; } = [];
    public TopicSummaryDto? SelectedTopic { get; init; }
    public string? Keyword { get; init; }
    public string? Status { get; init; }
    public IReadOnlyList<InvitationCandidateDto> Candidates { get; init; } = [];
    public PagedResult<TopicInvitationDto> Invitations { get; init; } =
        new([], 1, 8, 0);
}
