using iExam.Infrastructure.Persistence;
using iExam.Modules.Registration.Application;
using iExam.Modules.Registration.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Registration;

public static class RegistrationModule
{
    public static IServiceCollection AddRegistrationModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(RegistrationModule).Assembly);

        // OCR engine: stub until the real engine is selected on the client's sample certificates (doc 11 Q-OCR).
        services.AddSingleton<IDocumentExtractor, StubDocumentExtractor>();

        // QuestPDF Community licence (free; the Board is a non-commercial examination authority — docs/00 Q-16).
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        services.AddScoped<StudentService>();
        services.AddScoped<EnrollmentService>();
        services.AddScoped<EligibilityService>();
        services.AddScoped<ExamRegistrationService>();
        services.AddScoped<CredentialService>();
        services.AddSingleton<QrTokenService>();
        services.AddScoped<AdmitCardService>();
        services.AddScoped<AttendanceService>();
        return services;
    }
}
