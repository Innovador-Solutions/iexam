using Hangfire;
using Hangfire.SqlServer;
using iExam.Hosts.Worker;
using iExam.Infrastructure;
using iExam.Modules.Delivery;
using iExam.Modules.Notifications;
using iExam.Modules.Results;
using iExam.SharedKernel.Multitenancy;
using iExam.Web.Context;
using iExam.Web.Health;
using iExam.Web.Observability;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
    ?? throw new InvalidOperationException("No connection string configured.");

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddScoped<ITenantContext, SystemTenantContext>(); // background jobs run Board-scoped
builder.Services.AddDeliveryModule(builder.Configuration, connectionString);
builder.Services.AddNotificationsModule();
builder.Services.AddResultsCore(connectionString);
builder.Services.AddResultsManagement();

// Hangfire for queued/recurring jobs (PDF, notifications, exports in later phases). Uses its own schema.
builder.Services.AddHangfire(cfg => cfg
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
    {
        SchemaName = "hangfire",
        PrepareSchemaIfNecessary = true,
        QueuePollInterval = TimeSpan.FromSeconds(5),
    }));
builder.Services.AddHangfireServer(o => o.WorkerCount = Environment.ProcessorCount * 2);

// Sub-minute background loops (below Hangfire's 1-minute cron granularity).
builder.Services.AddHostedService<OutboxDispatcher>();
builder.Services.AddHostedService<ExpiredAttemptSweeper>();
builder.Services.AddHostedService<ResultScoringDrain>();
builder.Services.AddHostedService<ResultCardDrain>();
builder.Services.AddHostedService<NotificationDrainService>();

builder.Services.AddIExamObservability(builder.Configuration, "iExam.Worker");
builder.Services.AddHealthChecks().AddSqlServerReadiness(connectionString);

var app = builder.Build();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.Run();
