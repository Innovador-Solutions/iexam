using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Application;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Examinations;

public static class ExaminationsModule
{
    public static IServiceCollection AddExaminationsModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(ExaminationsModule).Assembly);
        services.AddScoped<PaperService>();
        services.AddScoped<PaperWorkflowService>();
        services.AddScoped<ExaminationService>();
        return services;
    }
}
