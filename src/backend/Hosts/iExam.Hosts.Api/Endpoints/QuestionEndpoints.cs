using iExam.Infrastructure.Persistence;
using iExam.Modules.Academic.Domain;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.QuestionBank.Application;
using iExam.Modules.QuestionBank.Domain;
using iExam.Modules.QuestionBank.Excel;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record OptionApi(string Label, string Text, bool IsCorrect);
public sealed record CreateQuestionApi(
    string Code, QuestionType Type, string Text, Difficulty Difficulty, decimal Marks,
    decimal NegativeMarks, string? Explanation, List<OptionApi> Options);
public sealed record ReviewQuestionApi(bool Approve, string? Comments);
public sealed record ImportApi(QuestionType Type, string ContentBase64);

public static class QuestionEndpoints
{
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static void MapQuestionEndpoints(this IEndpointRouteBuilder app)
    {
        // --- Downloadable templates (one per question type) ---
        app.MapGet("/api/v1/question-templates/{type}", (string type) =>
        {
            if (!TryParseType(type, out var qt))
            {
                return Results.BadRequest(new { errorCode = "template.unknown_type" });
            }

            var bytes = QuestionTemplateBuilder.Build(qt);
            return Results.File(bytes, XlsxContentType, $"iexam-questions-{type.ToLowerInvariant()}-template.xlsx");
        }).RequireAuthorization(Policy.Permission(Permissions.QuestionsCreate));

        // --- Authoring + workflow ---
        app.MapPost("/api/v1/subjects/{subjectPublicId:guid}/questions", async (
            Guid subjectPublicId, CreateQuestionApi r, AppDbContext db, QuestionService svc) =>
        {
            var subject = await db.Set<Subject>().FirstOrDefaultAsync(s => s.PublicId == subjectPublicId);
            if (subject is null)
            {
                return Results.NotFound(new { errorCode = "subject.not_found" });
            }

            var draft = new QuestionDraft
            {
                Type = r.Type,
                Text = r.Text,
                Difficulty = r.Difficulty,
                Marks = r.Marks,
                NegativeMarks = r.NegativeMarks,
                Explanation = r.Explanation,
                Options = r.Options.Select(o => new OptionDraft(o.Label, o.Text, o.IsCorrect)).ToList()
            };
            var result = await svc.CreateAsync(subject.Id, r.Code, draft);
            return result.ToHttpResult(id => Results.Created($"/api/v1/questions/{id}", new { publicId = id }));
        }).RequireAuthorization(Policy.Permission(Permissions.QuestionsCreate));

        app.MapPost("/api/v1/questions/{publicId:guid}/submit", async (Guid publicId, QuestionService svc) =>
            (await svc.SubmitAsync(publicId)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.QuestionsCreate));

        app.MapPost("/api/v1/questions/{publicId:guid}/review", async (Guid publicId, ReviewQuestionApi r, QuestionService svc) =>
            (await svc.ReviewAsync(publicId, r.Approve, r.Comments)).ToHttpResult(Results.NoContent()))
            .RequireAuthorization(Policy.Permission(Permissions.QuestionsApprove));

        app.MapGet("/api/v1/questions", async (AppDbContext db, Guid? subjectPublicId) =>
        {
            var q = db.Set<Question>().AsNoTracking();
            if (subjectPublicId is { } sp)
            {
                var subject = await db.Set<Subject>().FirstOrDefaultAsync(s => s.PublicId == sp);
                if (subject is not null)
                {
                    q = q.Where(x => x.SubjectId == subject.Id);
                }
            }

            var rows = await (
                from x in q
                join v in db.Set<QuestionVersion>().AsNoTracking() on x.CurrentVersionId equals v.Id into vj
                from v in vj.DefaultIfEmpty()
                join s in db.Set<Subject>().AsNoTracking() on x.SubjectId equals s.Id into sj
                from s in sj.DefaultIfEmpty()
                orderby x.Code
                select new
                {
                    x.PublicId,
                    x.Code,
                    Status = x.Status.ToString(),
                    Type = v != null ? (int?)v.Type : null,
                    Text = v != null ? v.Text : null,
                    Difficulty = v != null ? (int?)v.Difficulty : null,
                    Marks = v != null ? (decimal?)v.Marks : null,
                    SubjectCode = s != null ? s.Code : null
                }).Take(1000).ToListAsync();

            return Results.Ok(rows);
        }).RequireAuthorization(Policy.Permission(Permissions.QuestionsView));

        // --- Excel import ---
        app.MapPost("/api/v1/subjects/{subjectPublicId:guid}/question-imports/preview", async (
            Guid subjectPublicId, ImportApi r, AppDbContext db, QuestionImportService svc) =>
        {
            var subject = await db.Set<Subject>().FirstOrDefaultAsync(s => s.PublicId == subjectPublicId);
            if (subject is null)
            {
                return Results.NotFound(new { errorCode = "subject.not_found" });
            }

            byte[] bytes;
            try { bytes = Convert.FromBase64String(r.ContentBase64); }
            catch (FormatException) { return Results.BadRequest(new { errorCode = "import.invalid_base64" }); }

            var result = await svc.PreviewAsync(subject.Id, subject.Code, r.Type, bytes);
            return result.ToHttpResult(p => Results.Ok(p));
        }).RequireAuthorization(Policy.Permission(Permissions.QuestionsImport));

        app.MapPost("/api/v1/question-imports/{jobPublicId:guid}/commit", async (Guid jobPublicId, QuestionImportService svc) =>
            (await svc.CommitAsync(jobPublicId)).ToHttpResult(n => Results.Ok(new { imported = n })))
            .RequireAuthorization(Policy.Permission(Permissions.QuestionsImport));

        app.MapGet("/api/v1/question-imports/{jobPublicId:guid}/errors", async (Guid jobPublicId, QuestionImportService svc) =>
        {
            var result = await svc.BuildErrorReportAsync(jobPublicId);
            return result.ToHttpResult(bytes => Results.File(bytes, XlsxContentType, "import-errors.xlsx"));
        }).RequireAuthorization(Policy.Permission(Permissions.QuestionsImport));
    }

    private static bool TryParseType(string s, out QuestionType type)
    {
        switch (s.ToLowerInvariant())
        {
            case "truefalse": case "tf": type = QuestionType.TrueFalse; return true;
            case "single": case "singlechoice": type = QuestionType.SingleChoice; return true;
            case "multiple": case "multiplechoice": type = QuestionType.MultipleChoice; return true;
            default: type = default; return false;
        }
    }
}
