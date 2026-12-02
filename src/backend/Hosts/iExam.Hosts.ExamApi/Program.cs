using System.Data;
using Dapper;
using iExam.Hosts.ExamApi;
using iExam.Modules.Delivery;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Delivery.Security;
using iExam.Web;
using Microsoft.Data.SqlClient;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration).WriteTo.Console());

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? Environment.GetEnvironmentVariable("IEXAM_CONNECTION")
    ?? throw new InvalidOperationException("No connection string configured.");

builder.Services.AddDeliveryModule(builder.Configuration, connectionString);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();
app.UseSerilogRequestLogging();

app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

var exam = app.MapGroup("/exam-api/v1");

// --- Candidate sign-in: three factors (enrollment no + CNIC + password). Returns an exam-session token. ---
exam.MapPost("/auth/login", async (LoginRequest request, DeliveryService svc, CancellationToken ct) =>
{
    var result = await svc.LoginAsync(request, ct);
    return result.ToHttpResult();
});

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
