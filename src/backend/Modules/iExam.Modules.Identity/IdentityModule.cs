using iExam.Infrastructure.Identity;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Identity.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Identity;

public static class IdentityModule
{
    /// <summary>
    /// Registers the Identity module: its EF configurations, ASP.NET Core Identity (user store only — roles
    /// are handled by this module's own permission model), the authorization handler + policy provider, and
    /// the seeder. Call <see cref="DatabaseSeeder.SeedAsync"/> at startup after migrations.
    /// </summary>
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        ModelRegistry.Register(typeof(IdentityModule).Assembly);

        // Required by Identity token providers (used by the seeder and by password/MFA token flows).
        services.AddDataProtection();

        services.AddIdentityCore<AppUser>(options =>
        {
            options.Password.RequiredLength = 12;
            options.Password.RequireNonAlphanumeric = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireDigit = true;
            options.User.RequireUniqueEmail = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.SignIn.RequireConfirmedAccount = false;
        })
        .AddUserStore<UserOnlyStore<AppUser, AppDbContext, long>>()
        .AddDefaultTokenProviders();

        services.AddSingleton<IPasswordHasher<PlatformAdmin>, PasswordHasher<PlatformAdmin>>();
        services.AddSingleton<Application.MfaTicketService>();
        services.AddSingleton<Application.PlatformLoginTicketService>();
        services.AddScoped<UserAuthorizationService>();
        services.AddScoped<DatabaseSeeder>();

        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddAuthorization();

        return services;
    }
}
