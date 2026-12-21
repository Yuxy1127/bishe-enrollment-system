using System.Security.Claims;
using BiShe.Application;
using BiShe.Web.Extensions;
using BiShe.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BiShe.Web.Controllers;

// AccountController 的构造函数是认证相关服务的注入点：
// ASP.NET Core DI 在创建控制器时自动注入 IAccountService 和 IAuditService。
public sealed class AccountController(
    IAccountService accounts,
    IAuditService audit) : AppController
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await accounts.ValidateLoginAsync(model.Account, model.Password, ct);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "账号或密码不正确，或账号已停用。");
            return View(model);
        }

        // Cookie 认证流程：密码验证成功后只把身份信息写入 Claims，角色和权限由授权处理器在每次请求时查询数据库。
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Name),
            new("account", user.Account),
            new("major", user.Major ?? string.Empty)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        // SignInAsync 生成经过加密和签名的 BiShe.Auth Cookie；浏览器后续请求自动携带，由 UseAuthentication 解析。
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(model.RememberMe ? 24 : 8)
            });
        await audit.WriteAsync(user.Id, "登录", "Session", null,
            $"{user.Name} 登录系统。", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await audit.WriteAsync(CurrentUserId, "登出", "Session", null,
            $"{User.GetDisplayName()} 退出系统。", HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        // 删除认证 Cookie，后续请求不再被识别为已登录用户。
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var model = await accounts.GetProfileAsync(CurrentUserId, ct);
        return model is null ? NotFound() : View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        var result = await accounts.ChangePasswordAsync(CurrentUserId, model.CurrentPassword, model.NewPassword, ct);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["ToastType"] = "success";
        TempData["ToastMessage"] = result.Message;
        return RedirectToAction(nameof(Login));
    }

    // 已登录但缺少 [RequirePermission] 权限时，Cookie 授权中间件会跳转到此页面。
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
