using iExam.Modules.Monitoring.Application;
using iExam.SharedKernel.Multitenancy;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Monitoring;

public static class MonitoringModule
{
    /// <summary>Read-only operational dashboards (Dapper). No EF/AppDbContext required.</summary>
    public static IServiceCollection AddMonitoringModule(this IServiceCollection services, string connectionString)
    {
        services.AddScoped(sp => new MonitoringConnectionFactory(connectionString, sp.GetRequiredService<ITenantContext>()));
        services.AddScoped<MonitoringQueries>();
        return services;
    }
}
