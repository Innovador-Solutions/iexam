using iExam.Infrastructure.Persistence;
using iExam.Modules.Results.Application;
using iExam.Modules.Results.Domain;
using iExam.SharedKernel.Multitenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace iExam.Modules.Results;

public static class ResultsModule
{
    /// <summary>Dapper scoring core — safe for the lean ExamApi (no EF/AppDbContext required).</summary>
    public static IServiceCollection AddResultsCore(this IServiceCollection services, string connectionString)
    {
        ModelRegistry.Register(typeof(ResultsModule).Assembly);
        services.AddScoped(sp => new ResultsConnectionFactory(connectionString, sp.GetRequiredService<ITenantContext>()));
        services.AddScoped<ResultService>();
        return services;
    }

    /// <summary>EF-backed management (release, card generation, seeding) — hosts with AppDbContext only.</summary>
    public static IServiceCollection AddResultsManagement(this IServiceCollection services)
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        services.AddScoped<ResultReleaseService>();
        services.AddScoped<ResultCardService>();
        services.AddScoped<ResultsSeeder>();
        return services;
    }
}

/// <summary>Seeds the default grade scheme (A+ … F). Idempotent; run by the Migrator after the main seed.</summary>
public sealed class ResultsSeeder(AppDbContext db)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Set<GradeScheme>().AnyAsync(s => s.IsDefault, ct))
        {
            return;
        }

        var scheme = new GradeScheme { Code = "default", Name = "Default Grade Scheme", IsDefault = true };
        (string Code, string Label, decimal Min)[] bands =
        [
            ("A+", "A Plus", 90m), ("A", "A", 80m), ("B", "B", 70m),
            ("C", "C", 60m), ("D", "D", 50m), ("F", "Fail", 0m)
        ];
        foreach (var (code, label, min) in bands)
        {
            scheme.Bands.Add(new GradeBand { Code = code, Label = label, MinPercent = min });
        }

        db.Add(scheme);
        await db.SaveChangesAsync(ct);
    }
}
