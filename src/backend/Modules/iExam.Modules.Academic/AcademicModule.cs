using iExam.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Academic;

public static class AcademicModule
{
    public static IServiceCollection AddAcademicModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(AcademicModule).Assembly);
        return services;
    }
}
