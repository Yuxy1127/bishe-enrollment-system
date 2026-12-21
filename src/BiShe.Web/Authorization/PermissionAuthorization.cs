using System.Security.Claims;
using BiShe.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace BiShe.Web.Authorization;

// 本文件是本项目的自定义授权部分，不是 Cookie 认证本身：
// Cookie 认证负责确认“当前是谁”，这里的策略提供器和权限处理器负责判断“当前用户能否执行该接口”。

/// <summary>
/// 表示当前授权策略要求用户拥有的权限码；具体是否满足由权限处理器查询数据库判定。
/// </summary>
public sealed class PermissionRequirement(string code) : IAuthorizationRequirement
{
    public string Code { get; } = code;
}

/// <summary>
/// 将接口上的权限码转换为 ASP.NET Core 策略名 "Permission:{code}"，
/// 使控制器方法在进入业务代码前统一执行服务端授权。
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string code)
    {
        Code = code;
        Policy = $"{PermissionPolicyProvider.Prefix}{code}";
    }

    public string Code { get; }
}

/// <summary>
/// 动态生成权限策略，避免为每个权限码预先注册一套相同的策略。
/// </summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);
    public const string Prefix = "Permission:";

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return _fallback.GetPolicyAsync(policyName);
        }

        var code = policyName[Prefix.Length..];
        // 权限策略同时要求已登录且拥有指定权限码，未登录与无权限会进入不同的处理流程。
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(code))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}

/// <summary>
/// 根据当前登录用户 ID 实时查询数据库权限，并完成 PermissionRequirement 判定。
/// 构造函数中的 IAccountService 是关键的依赖注入点，由框架解析权限处理器时自动传入。
/// Cookie 不缓存权限，因此角色授权变更或账号停用会在下一次请求生效。
/// </summary>
public sealed class PermissionAuthorizationHandler(IAccountService accounts)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return;
        }

        var permissions = await accounts.GetPermissionsAsync(userId);
        if (permissions.Contains(requirement.Code))
        {
            context.Succeed(requirement);
        }
        // 未登录、用户 ID 无效或没有权限时直接返回且不调用 Succeed，要求保持未满足：
        // 未满足登录要求走 Challenge（跳转登录），已登录但缺权限走 Forbid（跳转无权限页）。
    }
}
