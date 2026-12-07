using iExam.Hosts.Api;
using iExam.Hosts.Api.Endpoints;
using iExam.Infrastructure;
using iExam.Infrastructure.Execution;
using iExam.Modules.Academic;
using iExam.Modules.Identity;
using iExam.Modules.Organization;
using iExam.Modules.Examinations;
using iExam.Modules.Delivery;
using iExam.Modules.Notifications;
using iExam.Modules.Monitoring;
using iExam.Modules.QuestionBank;
using iExam.Modules.Registration;
using iExam.Modules.Results;
using iExam.SharedKernel.Multitenancy;
using iExam.Web.Context;
using iExam.Web.Health;
using iExam.Web.Observability;
using iExam.Web.Security;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
    ?? throw new InvalidOperationException("No connection string configured.");

builder.Services.AddInfrastructure(connectionString, configuration: builder.Configuration);
builder.Services.AddIdentityModule();
builder.Services.AddOrganizationModule();
builder.Services.AddAcademicModule();
builder.Services.AddRegistrationModule();
builder.Services.AddQuestionBankModule();
builder.Services.AddExaminationsModule();
builder.Services.AddNotificationsModule();
builder.Services.AddDeliveryModule(builder.Configuration, connectionString);
builder.Services.AddCandidatePaperGenerator();
builder.Services.AddAttemptControl();
builder.Services.AddResultsCore(connectionString);
builder.Services.AddResultsManagement();
builder.Services.AddMonitoringModule(connectionString);

// HTTP-scoped tenant/execution context derived from the authenticated principal (override Infrastructure defaults).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<IExecutionContext, HttpExecutionContext>();

builder.Services.AddAuthentication(AuthSchemes.Staff)
    .AddCookie(AuthSchemes.Staff, o => ConfigureCookie(o, "__Host-iexam"))
    .AddCookie(AuthSchemes.PlatformAdmin, o => ConfigureCookie(o, "__Host-iexam-console"));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddIExamObservability(builder.Configuration, "iExam.Api");
builder.Services.AddIExamRateLimiter();
builder.Services.AddHealthChecks().AddSqlServerReadiness(connectionString);

var app = builder.Build();
app.UseSerilogRequestLogging();
app.UseIExamSecurityHeaders();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
app.MapOpenApi();
app.MapScalarApiReference();

app.MapAuthEndpoints();
app.MapConsoleEndpoints();
app.MapIdentityManagementEndpoints();
app.MapOrganizationEndpoints();
app.MapAcademicEndpoints();
app.MapEnrollmentEndpoints();
app.MapQuestionEndpoints();
app.MapPaperEndpoints();
app.MapExaminationEndpoints();
app.MapCredentialAttendanceEndpoints();
app.MapResultEndpoints();
app.MapMonitoringEndpoints();
app.MapLiveControlEndpoints();
app.MapAuditEndpoints();

app.Run();

static void ConfigureCookie(CookieAuthenticationOptions o, string name)
{
    o.Cookie.Name = name;
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.SlidingExpiration = true;
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    // APIs: return status codes instead of redirecting to a login page.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
}

public partial class Program;
