using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic.Domain;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Organization.Domain;
using iExam.Modules.Registration.Application;
using iExam.Modules.Registration.Domain;
using iExam.Modules.Registration.Eligibility;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record CreateStudentApiRequest(
    Guid InstitutionPublicId, Guid CampusPublicId, string FullName, string? FatherName,
    DateOnly? DateOfBirth, string? Cnic, string? Email, string? Mobile);
public sealed record CreateEnrollmentApiRequest(Guid StudentPublicId, Guid CourseVersionPublicId);
public sealed record UploadDocApiRequest(MatricDocType DocType, string ContentBase64, string ContentType);
public sealed record VerifyApiRequest(Dictionary<string, string?>? Corrections, string? DiscrepancyNotes);
public sealed record EvaluateEligibilityApiRequest(
    long ExaminationId, Guid StudentPublicId, DateOnly RegistrationDate, bool DurationRuleApplies,
    decimal? MinMonths, string? ConventionVersion, int[]? RequiredPriorSemesters, int[]? PassedSemesters);

public static class EnrollmentEndpoints
{
    public static void MapEnrollmentEndpoints(this IEndpointRouteBuilder app)
    {
        // --- Students ---
        var students = app.MapGroup("/api/v1/students").RequireAuthorization();
        students.MapPost("/", async (CreateStudentApiRequest r, AppDbContext db, StudentService svc) =>
        {
            var inst = await db.Set<Institution>().FirstOrDefaultAsync(i => i.PublicId == r.InstitutionPublicId);
            var campus = await db.Set<Campus>().FirstOrDefaultAsync(c => c.PublicId == r.CampusPublicId);
            if (inst is null || campus is null || campus.InstitutionId != inst.Id)
            {
                return Results.NotFound(new { errorCode = "institution_or_campus.not_found" });
            }

            var result = await svc.CreateAsync(new CreateStudentRequest
            {
                InstitutionId = inst.Id,
                CampusId = campus.Id,
                FullName = r.FullName,
                FatherName = r.FatherName,
                DateOfBirth = r.DateOfBirth,
                Cnic = r.Cnic,
                Email = r.Email,
                Mobile = r.Mobile
            });
            return result.ToHttpResult(id => Results.Created($"/api/v1/students/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.StudentsCreate));

        students.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Set<Student>().AsNoTracking().OrderBy(s => s.StudentNo)
                .Select(s => new { s.PublicId, s.StudentNo, s.FullName, Status = s.Status.ToString() }).ToListAsync()))
            .RequireAuthorization(Policy.Permission(Permissions.StudentsCreate));

        // --- Course enrollment workflow ---
        var enroll = app.MapGroup("/api/v1/enrollments").RequireAuthorization();

        enroll.MapPost("/", async (CreateEnrollmentApiRequest r, AppDbContext db, EnrollmentService svc) =>
        {
            var version = await db.Set<CourseVersion>().FirstOrDefaultAsync(v => v.PublicId == r.CourseVersionPublicId);
            if (version is null)
            {
                return Results.NotFound(new { errorCode = "course_version.not_found" });
            }

            var result = await svc.CreateAsync(r.StudentPublicId, version.Id);
            return result.ToHttpResult(id => Results.Created($"/api/v1/enrollments/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.EnrollmentsCreate));

        enroll.MapPost("/{enrollmentPublicId:guid}/documents", async (
            Guid enrollmentPublicId, UploadDocApiRequest r, EnrollmentService svc) =>
        {
            byte[] bytes;
            try { bytes = Convert.FromBase64String(r.ContentBase64); }
            catch (FormatException) { return Results.BadRequest(new { errorCode = "document.invalid_base64" }); }

            var result = await svc.UploadDocumentAsync(enrollmentPublicId, r.DocType, bytes, r.ContentType);
            return result.ToHttpResult(extraction => Results.Ok(new
            {
                extraction.Provider,
                extraction.ModelVersion,
                extraction.MinConfidence,
                fields = extraction.Fields
            }));
        }).RequireAuthorization(Policy.Permission(Permissions.DocumentsUpload));

        enroll.MapPost("/{enrollmentPublicId:guid}/verify", async (
            Guid enrollmentPublicId, VerifyApiRequest r, EnrollmentService svc) =>
        {
            var result = await svc.VerifyAndApproveAsync(
                enrollmentPublicId,
                r.Corrections ?? new Dictionary<string, string?>(),
                r.DiscrepancyNotes);
            return result.ToHttpResult(Results.NoContent());
        }).RequireAuthorization(Policy.Permission(Permissions.AcademicMasterVerify));

        enroll.MapPost("/{enrollmentPublicId:guid}/submit", async (Guid enrollmentPublicId, EnrollmentService svc) =>
            (await svc.SubmitAsync(enrollmentPublicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.EnrollmentsSubmit));

        enroll.MapPost("/{enrollmentPublicId:guid}/approve", async (Guid enrollmentPublicId, EnrollmentService svc) =>
            (await svc.ApproveAsync(enrollmentPublicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.EnrollmentsApprove));

        enroll.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
        {
            var rows = await (
                from e in db.Set<CourseEnrollment>().AsNoTracking()
                join s in db.Set<Student>().AsNoTracking() on e.StudentId equals s.Id into sj
                from s in sj.DefaultIfEmpty()
                join cv in db.Set<CourseVersion>().AsNoTracking() on e.CourseVersionId equals cv.Id into cvj
                from cv in cvj.DefaultIfEmpty()
                join c in db.Set<Course>().AsNoTracking() on cv.CourseId equals c.Id into cj
                from c in cj.DefaultIfEmpty()
                orderby e.Id descending
                select new
                {
                    e.PublicId,
                    e.EnrollmentNo,
                    Status = e.Status.ToString(),
                    StudentNo = s != null ? s.StudentNo : null,
                    FullName = s != null ? s.FullName : null,
                    CourseLabel = c != null ? c.Code + " v" + cv.VersionNo : null
                }).Take(2000).ToListAsync(ct);
            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.EnrollmentsCreate));

        // --- Eligibility ---
        app.MapPost("/api/v1/eligibility/evaluate", async (
            EvaluateEligibilityApiRequest r, AppDbContext db, EligibilityService svc) =>
        {
            var student = await db.Set<Student>().FirstOrDefaultAsync(s => s.PublicId == r.StudentPublicId);
            if (student is null)
            {
                return Results.NotFound(new { errorCode = "student.not_found" });
            }

            var result = await svc.EvaluateAndSnapshotAsync(new EvaluateEligibilityRequest
            {
                ExaminationId = r.ExaminationId,
                StudentId = student.Id,
                RegistrationDate = r.RegistrationDate,
                DurationRuleApplies = r.DurationRuleApplies,
                MinMonths = r.MinMonths ?? 35.7m,
                ConventionVersion = r.ConventionVersion ?? MonthDurationConvention.Default,
                RequiredPriorSemesters = r.RequiredPriorSemesters ?? [],
                PassedSemesters = (r.PassedSemesters ?? []).ToHashSet()
            });
            return result.ToHttpResult(e => Results.Ok(new
            {
                e.Eligible,
                e.DurationRulePassed,
                e.PriorPassRulePassed,
                e.MatricVerifiedRulePassed,
                earliestPermittedDate = e.EarliestPermittedDate,
                reasons = e.Reasons
            }));
        }).RequireAuthorization(Policy.Permission(Permissions.EligibilityGenerate));
    }
}
