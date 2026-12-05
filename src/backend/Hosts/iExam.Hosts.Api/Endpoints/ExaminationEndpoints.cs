using System.Security.Claims;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic.Domain;
using iExam.Modules.Delivery.Application;
using iExam.Modules.Examinations.Application;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Organization.Domain;
using iExam.Modules.Registration.Application;
using iExam.Modules.Registration.Domain;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record ExamSemesterApi(Guid SemesterPublicId, int SemesterNumber);
public sealed record CreateExaminationApi(
    string Code, string Title, Guid PaperVersionPublicId,
    DateTimeOffset RegistrationOpensUtc, DateTimeOffset RegistrationClosesUtc,
    DateTimeOffset WindowOpensUtc, DateTimeOffset LastStartUtc, DateTimeOffset WindowClosesUtc,
    bool RequireAttendance, ResultReleasePolicy ResultReleasePolicy, int MaxAttempts,
    bool DurationRuleApplies, decimal MinMonthsRule, string ConventionVersion, List<ExamSemesterApi> Semesters);
public sealed record AddSittingApi(Guid ExamVenuePublicId, DateTimeOffset StartsUtc, DateTimeOffset LastStartUtc, int? Capacity);
public sealed record RegisterCandidateApi(Guid StudentPublicId);
public sealed record RejectRegistrationApi(string Reason);

public static class ExaminationEndpoints
{
    public static void MapExaminationEndpoints(this IEndpointRouteBuilder app)
    {
        // --- List examinations (summary) for the staff console's exam picker. Examinations are Board-defined
        // (not institution-scoped); registrations/results are what RLS scopes. Supports an optional status filter. ---
        app.MapGet("/api/v1/examinations", async (int? status, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Set<Examination>().AsNoTracking().AsQueryable();
            if (status is not null)
            {
                query = query.Where(e => (int)e.Status == status);
            }

            var rows = await query
                .OrderByDescending(e => e.WindowOpensUtc)
                .Select(e => new
                {
                    e.PublicId, e.Code, e.Title, Kind = e.Kind.ToString(), Status = e.Status.ToString(),
                    StatusCode = (int)e.Status, e.RegistrationOpensUtc, e.RegistrationClosesUtc,
                    e.WindowOpensUtc, e.WindowClosesUtc, ResultReleasePolicy = e.ResultReleasePolicy.ToString()
                })
                .Take(500)
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        app.MapPost("/api/v1/examinations", async (CreateExaminationApi r, AppDbContext db, ExaminationService svc) =>
        {
            var semesters = new List<SemesterScope>();
            foreach (var s in r.Semesters)
            {
                var sem = await db.Set<Semester>().FirstOrDefaultAsync(x => x.PublicId == s.SemesterPublicId);
                if (sem is null)
                {
                    return Results.NotFound(new { errorCode = "semester.not_found" });
                }

                semesters.Add(new SemesterScope(sem.Id, s.SemesterNumber));
            }

            var result = await svc.CreateAsync(new CreateExaminationInput
            {
                Code = r.Code, Title = r.Title, PaperVersionPublicId = r.PaperVersionPublicId,
                RegistrationOpensUtc = r.RegistrationOpensUtc, RegistrationClosesUtc = r.RegistrationClosesUtc,
                WindowOpensUtc = r.WindowOpensUtc, LastStartUtc = r.LastStartUtc, WindowClosesUtc = r.WindowClosesUtc,
                RequireAttendance = r.RequireAttendance, ResultReleasePolicy = r.ResultReleasePolicy, MaxAttempts = r.MaxAttempts,
                DurationRuleApplies = r.DurationRuleApplies, MinMonthsRule = r.MinMonthsRule,
                ConventionVersion = r.ConventionVersion, Semesters = semesters
            });
            return result.ToHttpResult(id => Results.Created($"/api/v1/examinations/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.ExaminationsSchedule));

        app.MapPost("/api/v1/examinations/{publicId:guid}/schedule", async (Guid publicId, ExaminationService svc) =>
            (await svc.ScheduleAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.ExaminationsSchedule));

        app.MapPost("/api/v1/examinations/{publicId:guid}/publish", async (Guid publicId, ExaminationService svc) =>
            (await svc.PublishAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.ExaminationsPublish));

        app.MapPost("/api/v1/examinations/{publicId:guid}/close-registration", async (Guid publicId, ExaminationService svc) =>
            (await svc.CloseRegistrationAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.ExaminationsSchedule));

        // Lock the examination and generate every approved candidate's paper from the frozen snapshot.
        app.MapPost("/api/v1/examinations/{publicId:guid}/lock", async (
            Guid publicId, ExaminationService svc, CandidatePaperGenerator generator) =>
        {
            var lockResult = await svc.LockAsync(publicId);
            if (lockResult.IsFailure)
            {
                return ResultExtensions.Problem(lockResult.Error);
            }

            var examId = await svc.ResolveIdAsync(publicId);
            var count = examId is null ? 0 : await generator.GenerateForExaminationAsync(examId.Value);
            return Results.Ok(new { locked = true, papersGenerated = count });
        }).RequireAuthorization(Policy.Permission(Permissions.ExaminationsSchedule));

        app.MapPost("/api/v1/examinations/{publicId:guid}/go-live", async (Guid publicId, ExaminationService svc) =>
            (await svc.GoLiveAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.ExaminationsPublish));

        app.MapPost("/api/v1/examinations/{publicId:guid}/sittings", async (
            Guid publicId, AddSittingApi r, AppDbContext db, ExaminationService svc, HttpContext http) =>
        {
            var venue = await db.Set<ExamVenue>().FirstOrDefaultAsync(v => v.PublicId == r.ExamVenuePublicId);
            if (venue is null)
            {
                return Results.NotFound(new { errorCode = "venue.not_found" });
            }

            long? actor = long.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var a) ? a : null;
            var result = await svc.AddSittingAsync(publicId, venue.Id, r.StartsUtc, r.LastStartUtc, r.Capacity, actor);
            return result.ToHttpResult(id => Results.Created($"/api/v1/sittings/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.SittingsSetTime));

        // --- List an examination's venue sittings (console scheduling view) ---
        app.MapGet("/api/v1/examinations/{publicId:guid}/sittings", async (Guid publicId, AppDbContext db, CancellationToken ct) =>
        {
            var examId = await db.Set<Examination>().AsNoTracking()
                .Where(e => e.PublicId == publicId).Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);
            if (examId is null)
            {
                return Results.NotFound();
            }

            var rows = await (
                from s in db.Set<Sitting>().AsNoTracking()
                where s.ExaminationId == examId
                join vv in db.Set<ExamVenue>().AsNoTracking() on s.ExamVenueId equals vv.Id into vj
                from vv in vj.DefaultIfEmpty()
                orderby s.StartsUtc
                select new
                {
                    s.PublicId,
                    VenueCode = vv != null ? vv.Code : null,
                    VenueName = vv != null ? vv.Name : null,
                    s.StartsUtc,
                    s.LastStartUtc,
                    s.Capacity
                }).ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));

        // --- Eligibility-gated candidate registration ---
        app.MapPost("/api/v1/examinations/{publicId:guid}/register", async (
            Guid publicId, RegisterCandidateApi r, AppDbContext db, ExamRegistrationService svc) =>
        {
            var exam = await db.Set<Examination>().Include(e => e.Semesters).FirstOrDefaultAsync(e => e.PublicId == publicId);
            if (exam is null)
            {
                return Results.NotFound(new { errorCode = "examination.not_found" });
            }

            // Prior-pass prerequisites: for a final-year exam, all earlier semesters must be passed. The
            // passed-set is sourced from results in Phase 8; until then it is empty (so final-year prior-pass
            // is reported, not silently skipped).
            var required = exam.DurationRuleApplies && exam.Semesters.Count > 0
                ? Enumerable.Range(1, exam.Semesters.Max(s => s.SemesterNumber) - 1).ToArray()
                : [];

            var ctx = new ExaminationGateContext
            {
                ExaminationId = exam.Id,
                IsRegistrationOpen = exam.Status == ExaminationStatus.RegistrationOpen,
                RegistrationDate = DateOnly.FromDateTime(DateTime.UtcNow),
                DurationRuleApplies = exam.DurationRuleApplies,
                MinMonths = exam.MinMonthsRule,
                ConventionVersion = exam.ConventionVersion,
                RequiredPriorSemesters = required,
                PassedSemesters = new HashSet<int>(),
                MaxAttempts = exam.MaxAttempts
            };

            var result = await svc.RegisterAsync(r.StudentPublicId, ctx);
            return result.ToHttpResult(o => o.Eligible
                ? Results.Created($"/api/v1/exam-registrations/{o.RegistrationPublicId}",
                    new { registrationPublicId = o.RegistrationPublicId, eligible = true })
                : Results.Ok(new { eligible = false, reasons = o.Eligibility.Reasons }));
        }).RequireAuthorization(Policy.Permission(Permissions.RegistrationsSubmit));

        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/approve", async (
            Guid publicId, ExamRegistrationService svc, HttpContext http) =>
        {
            long actor = long.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var a) ? a : 0;
            return (await svc.ApproveAsync(publicId, actor)).ToHttpResult(Results.NoContent());
        }).RequireAuthorization(Policy.Permission(Permissions.RegistrationsApprove));

        app.MapPost("/api/v1/exam-registrations/{publicId:guid}/reject", async (
            Guid publicId, RejectRegistrationApi r, ExamRegistrationService svc) =>
            (await svc.RejectAsync(publicId, r.Reason)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.RegistrationsReject));

        // --- List an examination's registrations (console approval queue). ExamRegistration is tenant-owned,
        // so the EF query filter + RLS scope this to the caller's institution(s); Board sees all. ---
        app.MapGet("/api/v1/examinations/{publicId:guid}/registrations", async (
            Guid publicId, string? status, AppDbContext db, CancellationToken ct) =>
        {
            var examId = await db.Set<Examination>().AsNoTracking()
                .Where(e => e.PublicId == publicId).Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);
            if (examId is null)
            {
                return Results.NotFound();
            }

            var query = db.Set<ExamRegistration>().AsNoTracking().Where(r => r.ExaminationId == examId);
            if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ExamRegistrationStatus>(status, true, out var st))
            {
                query = query.Where(r => r.Status == st);
            }

            var rows = await (
                from r in query
                join s in db.Set<Student>().AsNoTracking() on r.StudentId equals s.Id
                orderby s.StudentNo
                select new
                {
                    r.PublicId,
                    s.StudentNo,
                    s.FullName,
                    Status = r.Status.ToString(),
                    r.AttemptNo,
                    r.RejectionReason
                }).Take(2000).ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.ReportsView));
    }
}
