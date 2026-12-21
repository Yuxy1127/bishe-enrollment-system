using BiShe.Application;
using Microsoft.Extensions.DependencyInjection;

namespace BiShe.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBiSheServices(this IServiceCollection services)
    {
        // 这里是服务注册区：只建立“接口 -> 实现”的映射，不直接创建对象。
        // 真正的注入点是使用方构造函数参数，例如 AccountController(IAccountService) 和
        // PermissionAuthorizationHandler(IAccountService)，运行时由 DI 容器自动传入实现。
        // 这些服务依赖请求级 AppDbContext，因此全部使用 Scoped 生命周期。
        // IAccountService 同时承担登录认证查询（ValidateLoginAsync）和授权权限查询（GetPermissionsAsync）。
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IBatchService, BatchService>();
        services.AddScoped<ITopicService, TopicService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<ITopicInvitationService, TopicInvitationService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IStatisticsService, StatisticsService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<DbInitializer>();
        return services;
    }
}
