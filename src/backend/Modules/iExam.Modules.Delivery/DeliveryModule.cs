using iExam.Infrastructure.Persistence;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Delivery.Security;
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

        services.AddSingleton(new DeliveryConnectionFactory(connectionString));
        services.AddSingleton<ExamPasswordHasher>();
        services.AddSingleton<ExamSessionTokenService>();
        services.AddScoped<DeliveryService>();

        return services;
    }
}
