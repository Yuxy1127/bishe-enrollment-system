using BiShe.Application;
using Microsoft.Extensions.DependencyInjection;

namespace BiShe.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBiSheServices(this IServiceCollection services)
    {
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IBatchService, BatchService>();
        services.AddScoped<ITopicService, TopicService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IStatisticsService, StatisticsService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<DbInitializer>();
        return services;
    }
}
