using System.Globalization;
using System.Text;
using iExam.Infrastructure.Files;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.Identity.Authorization;
using iExam.Modules.Results.Application;
using iExam.Modules.Results.Domain;
using iExam.Web;
using Microsoft.EntityFrameworkCore;

namespace iExam.Hosts.Api.Endpoints;

public sealed record WithholdResultApi(string Reason);

public static class ResultEndpoints
{
    public static void MapResultEndpoints(this IEndpointRouteBuilder app)
    {
        // --- View a single result (with subject breakdown). Tenant-filtered by the query filter. ---
        app.MapGet("/api/v1/results/{publicId:guid}", async (Guid publicId, AppDbContext db, CancellationToken ct) =>
        {
            var r = await db.Set<Result>().AsNoTracking()
                .Where(x => x.PublicId == publicId && x.IsCurrent)
                .Select(x => new
                {
                    x.PublicId, x.TotalMarks, x.Obtained, x.Percent,
                    Outcome = x.Outcome.ToString(), x.Grade,
                    ReleaseStatus = x.ReleaseStatus.ToString(),
                    x.ScoredAtUtc, x.ReleasedAtUtc,
                    Subjects = x.Subjects.Select(s => new { s.SubjectId, s.Max, s.Obtained, s.Percent, s.Passed })
                })
                .FirstOrDefaultAsync(ct);

            return r is null ? Results.NotFound() : Results.Ok(r);
        }).RequireAuthorization(Policy.Permission(Permissions.ResultsView));

        // --- Release a single held result. ---
        app.MapPost("/api/v1/results/{publicId:guid}/release", async (
            Guid publicId, ResultReleaseService svc, CancellationToken ct) =>
            (await svc.ReleaseAsync(publicId, ct)).ToHttpResult())
            .RequireAuthorization(Policy.Permission(Permissions.ResultsRelease));

        // --- Bulk-release every pending result for an examination. ---
        app.MapPost("/api/v1/examinations/{examPublicId:guid}/results/release", async (
            Guid examPublicId, AppDbContext db, ResultReleaseService svc, CancellationToken ct) =>
        {
            var examId = await db.Set<Examination>().AsNoTracking()
                .Where(e => e.PublicId == examPublicId).Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);
            if (examId is null)
            {
                return Results.NotFound();
            }

            return (await svc.ReleaseExaminationAsync(examId.Value, ct)).ToHttpResult();
        }).RequireAuthorization(Policy.Permission(Permissions.ResultsRelease));

        // --- Withhold a result (requires a reason; audited). ---
        app.MapPost("/api/v1/results/{publicId:guid}/withhold", async (
            Guid publicId, WithholdResultApi body, ResultReleaseService svc, CancellationToken ct) =>
            (await svc.WithholdAsync(publicId, body.Reason, ct)).ToHttpResult())
            .RequireAuthorization(Policy.Permission(Permissions.ResultsWithhold));

        // --- Download the generated result-card PDF. ---
        app.MapGet("/api/v1/results/{publicId:guid}/card", async (
            Guid publicId, AppDbContext db, IFileStore files, CancellationToken ct) =>
        {
            var card = await (from r in db.Set<Result>().AsNoTracking()
                              where r.PublicId == publicId && r.IsCurrent
                              join c in db.Set<ResultCard>().AsNoTracking() on r.Id equals c.ResultId
                              where c.Revision == r.Revision
                              join f in db.Set<FileObject>().AsNoTracking() on c.PdfFileId equals f.Id
                              select new { f.Container, f.StorageKey, f.ContentType }).FirstOrDefaultAsync(ct);
            if (card is null)
            {
                return Results.NotFound();
            }

            var bytes = await files.OpenAsync(card.Container, card.StorageKey, ct);
            return Results.File(bytes, card.ContentType, $"result-card-{publicId}.pdf");
        }).RequireAuthorization(Policy.Permission(Permissions.ResultsView));

        // --- Export an examination's results as CSV (released + held; staff view). ---
        app.MapGet("/api/v1/examinations/{examPublicId:guid}/results/export", async (
            Guid examPublicId, AppDbContext db, CancellationToken ct) =>
        {
            var examId = await db.Set<Examination>().AsNoTracking()
                .Where(e => e.PublicId == examPublicId).Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);
            if (examId is null)
            {
                return Results.NotFound();
            }

            var rows = await db.Set<Result>().AsNoTracking()
                .Where(r => r.ExaminationId == examId.Value && r.IsCurrent)
                .OrderBy(r => r.StudentId)
                .Select(r => new { r.StudentId, r.TotalMarks, r.Obtained, r.Percent, r.Outcome, r.Grade, r.ReleaseStatus })
                .ToListAsync(ct);

            var sb = new StringBuilder();
            sb.AppendLine("StudentId,TotalMarks,Obtained,Percent,Outcome,Grade,ReleaseStatus");
            foreach (var r in rows)
            {
                sb.Append(r.StudentId).Append(',')
                  .Append(r.TotalMarks.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Obtained.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Percent.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.Outcome).Append(',')
                  .Append(r.Grade ?? string.Empty).Append(',')
                  .Append(r.ReleaseStatus).Append('\n');
            }

            return Results.File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"results-{examPublicId}.csv");
        }).RequireAuthorization(Policy.Permission(Permissions.ResultsExport));
    }
}
