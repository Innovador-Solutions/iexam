using System.Data;
using Dapper;
using iExam.Hosts.ExamApi;
using iExam.Infrastructure.Security;
using iExam.Modules.Delivery;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Delivery.Security;
using iExam.Modules.Results;
using iExam.Modules.Results.Application;
using iExam.Modules.Results.Domain;
using iExam.SharedKernel.Multitenancy;
using iExam.Web;
using iExam.Web.Context;
using iExam.Web.Health;
using iExam.Web.Observability;
using iExam.Web.Security;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Data.SqlClient;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
    ?? throw new InvalidOperationException("No connection string configured.");

builder.Services.AddDeliveryModule(builder.Configuration, connectionString);
builder.Services.AddResultsCore(connectionString);

// Exam delivery/scoring is a server-authoritative backend: its DB connections run Board-scoped so RLS-protected
// reg/res reads and writes work. Candidate ownership is enforced by the three-factor credential + session token.
builder.Services.AddScoped<ITenantContext, SystemTenantContext>();

// Protectors for three-factor real login (same config/pepper as the staff Api that issued the credentials).
var piiOptions = new PiiProtectorOptions();
builder.Configuration.GetSection(PiiProtectorOptions.SectionName).Bind(piiOptions);
builder.Services.AddSingleton(piiOptions);
builder.Services.AddSingleton<IPiiProtector, PiiProtector>();
var credOptions = new ExamCredentialOptions();
builder.Configuration.GetSection(ExamCredentialOptions.SectionName).Bind(credOptions);
builder.Services.AddSingleton(credOptions);
builder.Services.AddSingleton<IExamCredentialProtector, ExamCredentialProtector>();

builder.Services.AddProblemDetails();
builder.Services.AddIExamObservability(builder.Configuration, "iExam.ExamApi");
builder.Services.AddIExamRateLimiter();
builder.Services.AddHealthChecks().AddSqlServerReadiness(connectionString);

var app = builder.Build();
app.UseSerilogRequestLogging();
app.UseIExamSecurityHeaders();
app.UseRateLimiter();

app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });

var exam = app.MapGroup("/exam-api/v1");

// --- Candidate sign-in: three factors (enrollment no + CNIC + password). Returns an exam-session token. ---
exam.MapPost("/auth/login", async (LoginRequest request, DeliveryService svc, CancellationToken ct) =>
{
    var result = await svc.LoginAsync(request, ct);
    return result.ToHttpResult();
}).RequireRateLimiting(RateLimiting.LoginPolicy);

// --- Start / resume the attempt (fixes the server-side deadline). ---
exam.MapPost("/attempt/start", async (HttpContext http, DeliveryService svc, ExamSessionTokenService tokens, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var candidateId))
    {
        return Results.Unauthorized();
    }

    var result = await svc.StartAsync(candidateId, ct);
    return result.ToHttpResult();
});

// --- Load the candidate's paper + current answers (no answer keys are ever included). ---
exam.MapGet("/attempt/{attemptId:long}/paper", async (long attemptId, HttpContext http, DeliveryService svc, ExamSessionTokenService tokens, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var candidateId))
    {
        return Results.Unauthorized();
    }

    var result = await svc.GetPaperAsync(candidateId, attemptId, ct);
    return result.ToHttpResult();
});

// --- Autosave a batch of answers (idempotent, monotonic ClientSeq). ACK after commit. ---
exam.MapPut("/attempt/{attemptId:long}/answers", async (long attemptId, SaveAnswersRequest request, HttpContext http, DeliveryService svc, ExamSessionTokenService tokens, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var candidateId))
    {
        return Results.Unauthorized();
    }

    const int graceSeconds = 5;
    var result = await svc.SaveAnswersAsync(candidateId, attemptId, request.Entries, graceSeconds, ct);
    return result.ToHttpResult();
});

// --- Submit (End Exam). Idempotent; scores immediately. ---
exam.MapPost("/attempt/{attemptId:long}/submit", async (long attemptId, HttpContext http, DeliveryService svc, ExamSessionTokenService tokens, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var candidateId))
    {
        return Results.Unauthorized();
    }

    var result = await svc.SubmitAsync(candidateId, attemptId, reason: 0, ct);
    return result.ToHttpResult();
});

// =========================== REAL delivery path (Phase 7) ===========================
// Three-factor login against real student/registration/credential rows; start/submit via real procedures.
// Paper fetch, autosave and heartbeat below are shared (the session token's id is the exam-registration id).

exam.MapPost("/real/auth/login", async (RealLoginRequest request, RealDeliveryService svc, CancellationToken ct) =>
    (await svc.LoginAsync(request, ct)).ToHttpResult())
    .RequireRateLimiting(RateLimiting.LoginPolicy);

exam.MapPost("/real/attempt/start", async (HttpContext http, RealDeliveryService svc, ExamSessionTokenService tokens, IExamMetrics metrics, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var registrationId))
    {
        return Results.Unauthorized();
    }

    var result = await svc.StartAsync(registrationId, ct);
    if (result.IsSuccess)
    {
        metrics.AttemptStarted();
    }

    return result.ToHttpResult();
});

exam.MapPost("/real/attempt/{attemptId:long}/submit", async (long attemptId, HttpContext http, ResultService results, ExamSessionTokenService tokens, IExamMetrics metrics, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var registrationId))
    {
        return Results.Unauthorized();
    }

    var result = await results.SubmitAndScoreAsync(registrationId, attemptId, reason: 0, ct);
    if (result.IsSuccess)
    {
        metrics.AttemptSubmitted(0);
        if (!result.Value.AlreadyScored)
        {
            metrics.ResultScored(((ResultOutcome)result.Value.Outcome).ToString());
        }
    }

    return result.ToHttpResult(v => v.ReleaseStatus == 1
        // Released (immediate policy): show the result now.
        ? Results.Ok(new { released = true, v.Outcome, v.TotalMarks, v.Obtained, v.Percent, v.Grade })
        // Held: acknowledge submission; the result is released later by the Controller.
        : Results.Ok(new { released = false, message = "Your examination has been submitted. Your result will be released by the Board." }));
});

// --- Heartbeat: server-synced clock + current deadline (candidate presence; picks up extensions). ---
exam.MapPost("/attempt/{attemptId:long}/heartbeat", async (long attemptId, HttpContext http, ExamSessionTokenService tokens, CancellationToken ct) =>
{
    if (!ExamAuth.TryGetCandidate(http, tokens, out var ownerId))
    {
        return Results.Unauthorized();
    }

    await using var conn = new SqlConnection(connectionString);
    var row = await conn.QuerySingleOrDefaultAsync<(long RegistrationId, DateTimeOffset Deadline, byte Status)>(new CommandDefinition(
        "SELECT RegistrationId, DeadlineUtc, Status FROM dlv.Attempts WHERE Id = @attemptId",
        new { attemptId }, cancellationToken: ct));
    if (row.RegistrationId != ownerId)
    {
        return Results.Forbid();
    }

    return Results.Ok(new { serverNowUtc = DateTimeOffset.UtcNow, deadlineUtc = row.Deadline, status = row.Status });
});

// --- DEV ONLY: generate load-test data. Guarded to non-production environments. ---
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("AllowDevSeed"))
{
    exam.MapPost("/dev/seed-load", async (int candidates, int questions, ExamPasswordHasher hasher, CancellationToken ct) =>
    {
        var hmac = hasher.Hash("exampass");
        var cnic = new byte[16];
        await using var conn = new SqlConnection(connectionString);
        var examId = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            "dlv.usp_SeedLoad",
            new { Candidates = candidates, Questions = questions, PasswordHmac = hmac, Cnic = cnic, DurationMinutes = 90, ExamId = 0L },
            commandType: CommandType.StoredProcedure, commandTimeout: 600, cancellationToken: ct));
        return Results.Ok(new { examId, candidates, questions, password = "exampass" });
    });
}

app.Run();

public partial class Program;
