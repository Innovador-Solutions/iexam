using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.Infrastructure.Persistence.Interceptors;
using iExam.SharedKernel.Multitenancy;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the shared persistence stack: the clock, tenant/execution defaults, EF Core
    /// <see cref="AppDbContext"/> with audit/outbox + RLS interceptors, and the audit writer. Hosts add an
    /// HTTP-bound <see cref="ITenantContext"/> / <see cref="IExecutionContext"/> on top.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string? migrationsAssembly = null)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, SystemClock>();

        // Safe defaults; replaced per request by the host's HTTP-scoped implementations.
        services.AddScoped<ITenantContext>(_ => EmptyTenantContext.Instance);
        services.AddScoped<IExecutionContext, SystemExecutionContext>();

        services.AddScoped<AuditAndOutboxInterceptor>();
        services.AddScoped<TenantSessionContextInterceptor>();
        services.AddScoped<IAuditWriter, AuditWriter>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "cfg");
                sql.CommandTimeout(60);
                if (migrationsAssembly is not null)
                {
                    sql.MigrationsAssembly(migrationsAssembly);
                }
            });
            options.AddInterceptors(
                sp.GetRequiredService<AuditAndOutboxInterceptor>(),
                sp.GetRequiredService<TenantSessionContextInterceptor>());
        });

        return services;
    }
}
