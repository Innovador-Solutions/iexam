using iExam.Infrastructure.Persistence;
using iExam.SharedKernel.Multitenancy;
using iExam.Web.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace iExam.Hosts.Migrator;

/// <summary>
/// Design-time factory so <c>dotnet ef migrations</c> can build the full model (all modules) with migrations
/// emitted into this project. Uses a placeholder connection — no database is contacted at design time.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        ModuleBootstrap.RegisterAllModels();

        var connection = Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
            ?? "Server=localhost;Database=iexam;Trusted_Connection=False;User Id=sa;Password=placeholder;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connection, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContextFactory).Assembly.GetName().Name);
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "cfg");
            })
            .Options;

        ITenantContext tenant = new SystemTenantContext();
        return new AppDbContext(options, tenant);
    }
}
