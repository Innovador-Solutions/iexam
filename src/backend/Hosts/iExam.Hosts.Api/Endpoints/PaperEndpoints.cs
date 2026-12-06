using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic.Domain;
using iExam.Modules.Examinations.Application;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.QuestionBank.Domain;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record CreatePaperApi(string Code, string Title, ExamType ExamType, Guid CourseVersionPublicId);
public sealed record PaperSubjectApi(Guid SubjectPublicId, decimal QuestionPercent, decimal MarksPercent, decimal? MinPassPercent, int DisplayOrder);
public sealed record PaperRuleApi(Guid SubjectPublicId, Difficulty Difficulty, int QuestionCount, decimal MarksPerQuestion, decimal NegativeMarksPerQuestion);
public sealed record ConfigurePaperApi(
    PaperMode PaperMode, int TotalQuestions, decimal TotalMarks, decimal PassingPercent, decimal? ComprehensivePassPercent,
    int DurationMinutes, MultiAnswerPolicy MultiAnswerPolicy, bool NegativeMarking, OrderingMode OrderingMode,
    bool ShuffleOptions, bool AllowBackNavigation, List<Guid> SemesterPublicIds, List<PaperSubjectApi> Subjects, List<PaperRuleApi> Rules);
public sealed record ReviewPaperApi(ReviewAction Action, string? Comments);

public static class PaperEndpoints
{
    public static void MapPaperEndpoints(this IEndpointRouteBuilder app)
    {
        // --- List papers with their latest version's summary, for the console (read-only metadata; no
        // question content). Workflow actions below stay permission-gated. ---
        app.MapGet("/api/v1/papers", async (AppDbContext db, CancellationToken ct) =>
        {
            var rows = await db.Set<ExamPaper>().AsNoTracking().Where(p => !p.IsDeleted)
                .OrderBy(p => p.Code)
                .Select(p => new
                {
                    p.PublicId,
                    p.Code,
                    p.Title,
                    ExamType = p.ExamType.ToString(),
                    CourseVersionPublicId = db.Set<CourseVersion>()
                        .Where(cv => cv.Id == p.CourseVersionId).Select(cv => (Guid?)cv.PublicId).FirstOrDefault(),
                    CourseLabel = (from cv in db.Set<CourseVersion>()
                                   join c in db.Set<Course>() on cv.CourseId equals c.Id
                                   where cv.Id == p.CourseVersionId
                                   select c.Code + " v" + cv.VersionNo).FirstOrDefault(),
                    Version = p.Versions.OrderByDescending(v => v.VersionNo).Select(v => new
                    {
                        v.PublicId,
                        v.VersionNo,
                        Status = v.Status.ToString(),
                        Mode = v.PaperMode.ToString(),
                        v.TotalQuestions,
                        v.TotalMarks,
                        v.DurationMinutes,
                        v.PassingPercent
                    }).FirstOrDefault()
                })
                .Take(500)
                .ToListAsync(ct);

            return Results.Ok(rows);
        }).RequireAuthorization();

        app.MapPost("/api/v1/papers", async (CreatePaperApi r, AppDbContext db, PaperService svc) =>
        {
            var cv = await db.Set<CourseVersion>().FirstOrDefaultAsync(c => c.PublicId == r.CourseVersionPublicId);
            if (cv is null)
            {
                return Results.NotFound(new { errorCode = "course_version.not_found" });
            }

            var result = await svc.CreatePaperAsync(r.Code, r.Title, r.ExamType, cv.Id);
            return result.ToHttpResult(id => Results.Created($"/api/v1/papers/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.PapersCreate));

        app.MapPut("/api/v1/paper-versions/{publicId:guid}/configure", async (
            Guid publicId, ConfigurePaperApi r, AppDbContext db, PaperService svc) =>
        {
            // Resolve academic public ids → internal ids.
            var subjectIds = await ResolveSubjects(db, r.Subjects.Select(s => s.SubjectPublicId)
                .Concat(r.Rules.Select(x => x.SubjectPublicId)));
            var semesterIds = await ResolveSemesters(db, r.SemesterPublicIds);
            if (subjectIds is null || semesterIds is null)
            {
                return Results.NotFound(new { errorCode = "subject_or_semester.not_found" });
            }

            var input = new ConfigurePaperInput
            {
                PaperMode = r.PaperMode,
                TotalQuestions = r.TotalQuestions,
                TotalMarks = r.TotalMarks,
                PassingPercent = r.PassingPercent,
                ComprehensivePassPercent = r.ComprehensivePassPercent,
                DurationMinutes = r.DurationMinutes,
                MultiAnswerPolicy = r.MultiAnswerPolicy,
                NegativeMarking = r.NegativeMarking,
                OrderingMode = r.OrderingMode,
                ShuffleOptions = r.ShuffleOptions,
                AllowBackNavigation = r.AllowBackNavigation,
                SemesterIds = r.SemesterPublicIds.Select(p => semesterIds[p]).ToList(),
                Subjects = r.Subjects.Select(s => new PaperSubjectInput(
                    subjectIds[s.SubjectPublicId], s.QuestionPercent, s.MarksPercent, s.MinPassPercent, s.DisplayOrder)).ToList(),
                Rules = r.Rules.Select(x => new PaperRuleInput(
                    subjectIds[x.SubjectPublicId], x.Difficulty, null, x.QuestionCount, x.MarksPerQuestion, x.NegativeMarksPerQuestion)).ToList()
            };
            return (await svc.ConfigureAsync(publicId, input)).ToHttpResult(Results.NoContent());
        }).RequireAuthorization(Policy.Permission(Permissions.PapersCreate));

        app.MapGet("/api/v1/paper-versions/{publicId:guid}/validate", async (Guid publicId, PaperService svc) =>
            (await svc.ValidateAsync(publicId)).ToHttpResult(v => Results.Ok(v)))
            .RequireAuthorization(Policy.Permission(Permissions.PapersCreate));

        app.MapPost("/api/v1/paper-versions/{publicId:guid}/submit", async (Guid publicId, PaperWorkflowService wf) =>
            (await wf.SubmitAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.PapersSubmit));

        app.MapPost("/api/v1/paper-versions/{publicId:guid}/review", async (Guid publicId, ReviewPaperApi r, PaperWorkflowService wf) =>
            (await wf.ReviewAsync(publicId, r.Action, r.Comments)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.PapersReview));
    }

    private static async Task<Dictionary<Guid, long>?> ResolveSubjects(AppDbContext db, IEnumerable<Guid> publicIds)
    {
        var ids = publicIds.Distinct().ToList();
        var found = await db.Set<Subject>().Where(s => ids.Contains(s.PublicId))
            .Select(s => new { s.PublicId, s.Id }).ToListAsync();
        return found.Count == ids.Count ? found.ToDictionary(x => x.PublicId, x => x.Id) : null;
    }

    private static async Task<Dictionary<Guid, long>?> ResolveSemesters(AppDbContext db, IEnumerable<Guid> publicIds)
    {
        var ids = publicIds.Distinct().ToList();
        var found = await db.Set<Semester>().Where(s => ids.Contains(s.PublicId))
            .Select(s => new { s.PublicId, s.Id }).ToListAsync();
        return found.Count == ids.Count ? found.ToDictionary(x => x.PublicId, x => x.Id) : null;
    }
}
