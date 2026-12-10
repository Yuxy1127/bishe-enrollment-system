using System.Security.Claims;

namespace BiShe.Web.Extensions;

public static class UserExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : Guid.Empty;
    }

    public static string GetDisplayName(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Name) ?? "用户";

    public static string GetAccount(this ClaimsPrincipal user) =>
        user.FindFirstValue("account") ?? string.Empty;

    public static string GetMajor(this ClaimsPrincipal user) =>
        user.FindFirstValue("major") ?? string.Empty;
}
