using BiShe.Infrastructure;
using BiShe.Web.Authorization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

// ASP.NET Core 是建立在 .NET 上的跨平台 Web 框架。
// Program.cs 是组合根：创建 Web 应用、注册依赖注入服务、配置中间件管道并启动 Web 服务器。
var builder = WebApplication.CreateBuilder(args);

var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("未配置 Database:Default 连接字符串。");

// 依赖注入注册区：AddDbContext 告诉容器如何创建 AppDbContext，Scoped 表示同一请求内共享、请求结束释放。
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlServer(connectionString, sql =>
        {
            sql.EnableRetryOnFailure(5, TimeSpan.FromSeconds(5), null);
        });
    }
});

// Cookie 认证：登录成功后服务器签发经过加密和签名的认证 Cookie；后续请求由 UseAuthentication 解析它。
// 本项目 Cookie 只保存用户身份 Claims，不保存密码、角色或权限；每次受保护请求都会重新查询数据库授权。
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "BiShe.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

// 授权服务注册：AddAuthorization 注册框架授权服务；下面两行注册本项目自定义的动态策略提供器和权限处理器。
// 这里是“服务注册”，真正的“注入点”是这些类以及控制器的构造函数参数。
builder.Services.AddAuthorization();
// 策略提供器按 Permission:xxx 动态创建权限策略，无需为每个权限码手工注册策略。
// 权限处理器依赖请求级 IAccountService/AppDbContext，所以注册为 Scoped，每个请求创建一次。
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddHttpContextAccessor();
// AddBiSheServices 在 DependencyInjection.cs 中把应用层接口映射到基础设施实现；控制器通过构造函数注入这些接口。
builder.Services.AddBiSheServices();
// 启用 MVC 控制器和 Razor 视图，支持模型绑定、DataAnnotations 校验以及读取 [RequirePermission] 元数据。
builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/ErrorStatus", "?code={0}");
app.UseStaticFiles();
app.UseRouting();
// ASP.NET Core 请求管道顺序不能颠倒：路由匹配后先解析 Cookie 生成 HttpContext.User，
// 再执行授权策略，最后才允许请求进入控制器方法。
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.InitializeAsync();
}

app.Run();

public partial class Program;
