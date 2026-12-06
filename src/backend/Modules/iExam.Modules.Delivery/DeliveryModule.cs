using iExam.Infrastructure.Persistence;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Delivery.Security;
using iExam.SharedKernel.Multitenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Delivery;

public static class DeliveryModule
{
    public static IServiceCollection AddDeliveryModule(
        this IServiceCollection services, IConfiguration configuration, string connectionString)
    {
        ModelRegistry.Register(typeof(DeliveryModule).Assembly);

        var options = new ExamSecurityOptions();
        configuration.GetSection(ExamSecurityOptions.SectionName).Bind(options);
        services.AddSingleton(options);

        services.AddScoped(sp => new DeliveryConnectionFactory(connectionString, sp.GetRequiredService<ITenantContext>()));
        services.AddSingleton<ExamPasswordHasher>();
        services.AddSingleton<ExamSessionTokenService>();
        services.AddScoped<DeliveryService>();
        services.AddScoped<RealDeliveryService>();
        // NOTE: CandidatePaperGenerator needs AppDbContext (EF) and is registered only by hosts that have it
        // (Api/Worker), not the lean ExamApi. See AddCandidatePaperGenerator.

        return services;
    }

    /// <summary>Registers the EF-backed candidate-paper generator (hosts with AppDbContext only).</summary>
    public static IServiceCollection AddCandidatePaperGenerator(this IServiceCollection services)
    {
        services.AddScoped<Application.CandidatePaperGenerator>();
        return services;
    }

    /// <summary>Registers the EF-backed live attempt controller (extend/reopen/disqualify; AppDbContext hosts only).</summary>
    public static IServiceCollection AddAttemptControl(this IServiceCollection services)
    {
        services.AddScoped<Application.AttemptControlService>();
        return services;
    }
}
