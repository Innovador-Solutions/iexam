using iExam.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Organization;

public static class OrganizationModule
{
    public static IServiceCollection AddOrganizationModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(OrganizationModule).Assembly);
        return services;
    }
}
