using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic.Domain;
using iExam.Modules.Identity.Authorization;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record CreateCourseRequest(string Code, string Title, string? Description, QualificationType QualificationType);
public sealed record CreateCourseVersionRequest(int VersionNo, DateOnly EffectiveFrom, int SemesterCount);
public sealed record CreateSemesterRequest(int Number, string Title, decimal PassingPercent);
public sealed record CreateSubjectRequest(string Code, string Title, decimal MaxMarks, decimal PassingMarks);
public sealed record MapSubjectRequest(Guid SubjectPublicId, decimal Weightage, bool IsExamEligible, int DisplayOrder);

public static class AcademicEndpoints
{
    public static void MapAcademicEndpoints(this IEndpointRouteBuilder app)
    {
        var courses = app.MapGroup("/api/v1/courses").RequireAuthorization();

        courses.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Set<Course>().AsNoTracking().OrderBy(c => c.Code)
                .Select(c => new { c.PublicId, c.Code, c.Title, Status = c.Status.ToString() }).ToListAsync()))
            .RequireAuthorization(Policy.Permission(Permissions.CoursesManage));

        courses.MapPost("/", async (CreateCourseRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            if (await db.Set<Course>().IgnoreQueryFilters().AnyAsync(c => c.Code == r.Code))
            {
                return Results.Conflict(new { errorCode = "course.duplicate_code" });
            }

            var c = new Course { Code = r.Code, Title = r.Title, Description = r.Description, QualificationType = r.QualificationType };
            db.Add(c);
            audit.Write("course.created", nameof(Course), c.PublicId.ToString(), after: r);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/courses/{c.PublicId}", new { c.PublicId, c.Code, c.Title });
        }).RequireAuthorization(Policy.Permission(Permissions.CoursesManage));

        courses.MapPost("/{coursePublicId:guid}/versions", async (
            Guid coursePublicId, CreateCourseVersionRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var course = await db.Set<Course>().FirstOrDefaultAsync(c => c.PublicId == coursePublicId);
            if (course is null)
            {
                return Results.NotFound(new { errorCode = "course.not_found" });
            }

            var v = new CourseVersion { CourseId = course.Id, VersionNo = r.VersionNo, EffectiveFrom = r.EffectiveFrom, SemesterCount = r.SemesterCount };
            db.Add(v);
            audit.Write("course_version.created", nameof(CourseVersion), v.PublicId.ToString(), after: r);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/course-versions/{v.PublicId}", new { v.PublicId, v.VersionNo });
        }).RequireAuthorization(Policy.Permission(Permissions.CoursesManage));

        courses.MapGet("/{coursePublicId:guid}/versions", async (Guid coursePublicId, AppDbContext db) =>
        {
            var course = await db.Set<Course>().AsNoTracking().FirstOrDefaultAsync(c => c.PublicId == coursePublicId);
            if (course is null)
            {
                return Results.NotFound(new { errorCode = "course.not_found" });
            }

            var rows = await db.Set<CourseVersion>().AsNoTracking().Where(v => v.CourseId == course.Id)
                .OrderBy(v => v.VersionNo)
                .Select(v => new { v.PublicId, v.VersionNo, Status = v.Status.ToString(), v.EffectiveFrom, v.SemesterCount })
                .ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.CoursesManage));

        app.MapPost("/api/v1/course-versions/{versionPublicId:guid}/semesters", async (
            Guid versionPublicId, CreateSemesterRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var version = await db.Set<CourseVersion>().FirstOrDefaultAsync(v => v.PublicId == versionPublicId);
            if (version is null)
            {
                return Results.NotFound(new { errorCode = "course_version.not_found" });
            }

            var s = new Semester { CourseVersionId = version.Id, Number = r.Number, Title = r.Title, PassingPercent = r.PassingPercent };
            db.Add(s);
            audit.Write("semester.created", nameof(Semester), s.PublicId.ToString(), after: r);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/semesters/{s.PublicId}", new { s.PublicId, s.Number, s.Title });
        }).RequireAuthorization(Policy.Permission(Permissions.SemestersManage));

        var subjects = app.MapGroup("/api/v1/subjects").RequireAuthorization();
        subjects.MapGet("/", async (AppDbContext db) =>
            Results.Ok(await db.Set<Subject>().AsNoTracking().OrderBy(s => s.Code)
                .Select(s => new { s.PublicId, s.Code, s.Title, s.MaxMarks, s.PassingMarks }).ToListAsync()))
            .RequireAuthorization(Policy.Permission(Permissions.SubjectsManage));

        subjects.MapPost("/", async (CreateSubjectRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            if (await db.Set<Subject>().IgnoreQueryFilters().AnyAsync(s => s.Code == r.Code))
            {
                return Results.Conflict(new { errorCode = "subject.duplicate_code" });
            }

            var s = new Subject { Code = r.Code, Title = r.Title, MaxMarks = r.MaxMarks, PassingMarks = r.PassingMarks };
            db.Add(s);
            audit.Write("subject.created", nameof(Subject), s.PublicId.ToString(), after: r);
            await db.SaveChangesAsync();
            return Results.Created($"/api/v1/subjects/{s.PublicId}", new { s.PublicId, s.Code, s.Title });
        }).RequireAuthorization(Policy.Permission(Permissions.SubjectsManage));

        // --- Academic reference reads (non-sensitive, board-global master data). Any authenticated
        // staff may read them: paper setters populate the authoring form, Board admins the academic
        // management screens. Writes above stay gated to the relevant *.manage permissions. ---
        app.MapGet("/api/v1/course-versions", async (AppDbContext db) =>
        {
            var rows = await (from v in db.Set<CourseVersion>().AsNoTracking()
                              join c in db.Set<Course>().AsNoTracking() on v.CourseId equals c.Id
                              orderby c.Code, v.VersionNo
                              select new
                              {
                                  v.PublicId,
                                  CourseCode = c.Code,
                                  CourseTitle = c.Title,
                                  v.VersionNo,
                                  Status = v.Status.ToString(),
                                  v.SemesterCount
                              }).ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization();

        app.MapGet("/api/v1/course-versions/{versionPublicId:guid}/semesters", async (Guid versionPublicId, AppDbContext db) =>
        {
            var version = await db.Set<CourseVersion>().AsNoTracking().FirstOrDefaultAsync(v => v.PublicId == versionPublicId);
            if (version is null)
            {
                return Results.NotFound(new { errorCode = "course_version.not_found" });
            }

            var rows = await db.Set<Semester>().AsNoTracking().Where(s => s.CourseVersionId == version.Id)
                .OrderBy(s => s.Number)
                .Select(s => new { s.PublicId, s.Number, s.Title, s.PassingPercent })
                .ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization();

        app.MapGet("/api/v1/semesters/{semesterPublicId:guid}/subjects", async (Guid semesterPublicId, AppDbContext db) =>
        {
            var semester = await db.Set<Semester>().AsNoTracking().FirstOrDefaultAsync(s => s.PublicId == semesterPublicId);
            if (semester is null)
            {
                return Results.NotFound(new { errorCode = "semester.not_found" });
            }

            var rows = await (from ss in db.Set<SemesterSubject>().AsNoTracking()
                              join subj in db.Set<Subject>().AsNoTracking() on ss.SubjectId equals subj.Id
                              where ss.SemesterId == semester.Id && ss.IsExamEligible
                              orderby ss.DisplayOrder
                              select new { subj.PublicId, subj.Code, subj.Title, subj.MaxMarks, subj.PassingMarks, ss.Weightage, ss.DisplayOrder })
                .ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization();

        // Map a subject into a semester (the semester's 4–7 subjects).
        app.MapPost("/api/v1/semesters/{semesterPublicId:guid}/subjects", async (
            Guid semesterPublicId, MapSubjectRequest r, AppDbContext db, IAuditWriter audit) =>
        {
            var semester = await db.Set<Semester>().FirstOrDefaultAsync(s => s.PublicId == semesterPublicId);
            var subject = await db.Set<Subject>().FirstOrDefaultAsync(s => s.PublicId == r.SubjectPublicId);
            if (semester is null || subject is null)
            {
                return Results.NotFound(new { errorCode = "semester_or_subject.not_found" });
            }

            if (await db.Set<SemesterSubject>().AnyAsync(x => x.SemesterId == semester.Id && x.SubjectId == subject.Id))
            {
                return Results.Conflict(new { errorCode = "semester_subject.exists" });
            }

            db.Add(new SemesterSubject
            {
                SemesterId = semester.Id,
                SubjectId = subject.Id,
                Weightage = r.Weightage,
                IsExamEligible = r.IsExamEligible,
                DisplayOrder = r.DisplayOrder
            });
            audit.Write("semester_subject.mapped", nameof(SemesterSubject), $"{semester.PublicId}:{subject.PublicId}", after: r);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(Policy.Permission(Permissions.SemestersManage));
    }
}
