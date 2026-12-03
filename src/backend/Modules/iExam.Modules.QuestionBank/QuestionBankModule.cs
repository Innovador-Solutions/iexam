using iExam.Infrastructure.Persistence;
using iExam.Modules.QuestionBank.Application;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.QuestionBank;

public static class QuestionBankModule
{
    public static IServiceCollection AddQuestionBankModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(QuestionBankModule).Assembly);
        services.AddScoped<QuestionService>();
        services.AddScoped<QuestionImportService>();
        return services;
    }
}
