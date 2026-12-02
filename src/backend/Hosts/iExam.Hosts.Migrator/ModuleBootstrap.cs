using iExam.Infrastructure.Persistence;

namespace iExam.Hosts.Migrator;

/// <summary>Registers every module's EF configuration assembly into the <see cref="ModelRegistry"/>.</summary>
public static class ModuleBootstrap
{
    public static void RegisterAllModels()
    {
        ModelRegistry.Register(typeof(iExam.Modules.Identity.IdentityModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Organization.OrganizationModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Academic.AcademicModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Registration.RegistrationModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.QuestionBank.QuestionBankModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Examinations.ExaminationsModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Delivery.DeliveryModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Notifications.NotificationsModule).Assembly);
        ModelRegistry.Register(typeof(iExam.Modules.Results.ResultsModule).Assembly);
    }
}
