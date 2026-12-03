using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Results.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;
using ResultAggregate = iExam.Modules.Results.Domain.Result;
using Result = iExam.SharedKernel.Results.Result;

namespace iExam.Modules.Results.Application;

/// <summary>Controller release / withhold of results for held-release examinations (docs/05 §5).</summary>
public sealed class ResultReleaseService(AppDbContext db, IClock clock, IAuditWriter audit)
{
    public async Task<Result> ReleaseAsync(Guid resultPublicId, CancellationToken ct = default)
    {
        var result = await db.Set<ResultAggregate>().IgnoreQueryFilters().FirstOrDefaultAsync(r => r.PublicId == resultPublicId, ct);
        if (result is null)
        {
            return Error.NotFound("result.not_found", "Result not found.");
        }

        if (result.ReleaseStatus == ReleaseStatus.Released)
        {
            return Result.Success();
        }

        result.ReleaseStatus = ReleaseStatus.Released;
        result.ReleasedAtUtc = clock.UtcNow;
        audit.Write("result.released", nameof(Result), result.PublicId.ToString());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReleaseExaminationAsync(long examinationId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var affected = await db.Set<ResultAggregate>().IgnoreQueryFilters()
            .Where(r => r.ExaminationId == examinationId && r.IsCurrent && r.ReleaseStatus == ReleaseStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.ReleaseStatus, ReleaseStatus.Released)
                .SetProperty(r => r.ReleasedAtUtc, now), ct);
        audit.Write("result.released_bulk", nameof(Result), examinationId.ToString(), after: new { affected });
        return Result.Success();
    }

    public async Task<Result> WithholdAsync(Guid resultPublicId, string reason, CancellationToken ct = default)
    {
        var result = await db.Set<ResultAggregate>().IgnoreQueryFilters().FirstOrDefaultAsync(r => r.PublicId == resultPublicId, ct);
        if (result is null)
        {
            return Error.NotFound("result.not_found", "Result not found.");
        }

        result.ReleaseStatus = ReleaseStatus.Withheld;
        audit.Write("result.withheld", nameof(Result), result.PublicId.ToString(), reason: reason);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
