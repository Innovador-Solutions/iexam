using System.Text;
using iExam.Hosts.Migrator;
using iExam.Infrastructure;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic;
using iExam.Modules.Delivery;
using iExam.Modules.Identity;
using iExam.Modules.Organization;
using iExam.Modules.Examinations;
using iExam.Modules.Notifications;
using iExam.Modules.Results;
using iExam.Modules.QuestionBank;
using iExam.Modules.Registration;
using iExam.SharedKernel.Multitenancy;
using iExam.Web.Context;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

ModuleBootstrap.RegisterAllModels();

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
    ?? throw new InvalidOperationException("No connection string configured (ConnectionStrings:Default or IEXAM_CONNECTION).");

builder.Services.AddInfrastructure(connectionString,
    migrationsAssembly: typeof(Program).Assembly.GetName().Name, configuration: builder.Configuration);
// The migrator/seeder runs Board-scoped so it bypasses tenant query filters and RLS.
builder.Services.AddScoped<ITenantContext, SystemTenantContext>();
builder.Services.AddIdentityModule();
builder.Services.AddOrganizationModule();
builder.Services.AddAcademicModule();
builder.Services.AddRegistrationModule();
builder.Services.AddQuestionBankModule();
builder.Services.AddExaminationsModule();
builder.Services.AddNotificationsModule();
builder.Services.AddResultsCore(connectionString);
builder.Services.AddResultsManagement();
builder.Services.AddDeliveryModule(builder.Configuration, connectionString);

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Migrator");

using (var scope = host.Services.CreateScope())
{
    var sp = scope.ServiceProvider;
    var db = sp.GetRequiredService<AppDbContext>();

    logger.LogInformation("Applying EF Core migrations...");
    await db.Database.MigrateAsync();

    logger.LogInformation("Running SQL scripts (procedures, RLS)...");
    await RunSqlScriptsAsync(connectionString, logger);

    logger.LogInformation("Seeding permissions, roles and initial accounts...");
    var seeder = sp.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync();

    logger.LogInformation("Seeding default grade scheme...");
    var resultsSeeder = sp.GetRequiredService<iExam.Modules.Results.ResultsSeeder>();
    await resultsSeeder.SeedAsync();

    logger.LogInformation("Migration + seed complete.");
}

return 0;

static async Task RunSqlScriptsAsync(string connectionString, ILogger logger)
{
    var dir = Path.Combine(AppContext.BaseDirectory, "sql");
    if (!Directory.Exists(dir))
    {
        logger.LogWarning("No sql directory at {Dir}; skipping scripts.", dir);
        return;
    }

    await using var conn = new SqlConnection(connectionString);
    await conn.OpenAsync();

    foreach (var file in Directory.GetFiles(dir, "*.sql").OrderBy(f => f, StringComparer.Ordinal))
    {
        logger.LogInformation("  {Script}", Path.GetFileName(file));
        var text = await File.ReadAllTextAsync(file);
        foreach (var batch in SplitOnGo(text))
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = batch;
            cmd.CommandTimeout = 120;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

// Split a script on lines containing only GO (SQL Server batch separator; not a T-SQL statement).
static IEnumerable<string> SplitOnGo(string script)
{
    var sb = new StringBuilder();
    foreach (var line in script.Split('\n'))
    {
        if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
        {
            yield return sb.ToString();
            sb.Clear();
        }
        else
        {
            sb.Append(line).Append('\n');
        }
    }

    yield return sb.ToString();
}

/// <summary>Exposed so the design-time factory can reference the assembly name.</summary>
public partial class Program;
