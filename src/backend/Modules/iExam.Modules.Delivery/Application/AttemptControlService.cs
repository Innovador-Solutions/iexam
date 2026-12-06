using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Delivery.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Delivery.Application;

public sealed record AttemptControlResult(Guid AttemptPublicId, string Status, DateTimeOffset? DeadlineUtc);

/// <summary>
/// An exam controller's live interventions on a candidate's attempt: grant extra time, reopen a
/// finished-but-unscored attempt, or disqualify. Every action is permission-gated at the endpoint, requires a
/// reason and is written to the immutable audit trail. Uses the EF context (admin-side, low volume) rather
/// than the candidate hot path; the transition rules live in <see cref="AttemptControlRules"/>.
/// </summary>
public sealed class AttemptControlService(AppDbContext db, IClock clock, IAuditWriter audit, IExecutionContext execution)
{
    public async Task<Result<AttemptControlResult>> ExtendTimeAsync(
        Guid attemptPublicId, int addMinutes, string reason, CancellationToken ct = default)
    {
        if (!AttemptControlRules.IsValidMinutes(addMinutes))
        {
            return Error.Validation("attempt.invalid_minutes", $"Extra time must be between {AttemptControlRules.MinMinutes} and {AttemptControlRules.MaxMinutes} minutes.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation("attempt.reason_required", "A reason is required to extend time.");
        }

        var attempt = await db.Set<Attempt>().FirstOrDefaultAsync(a => a.PublicId == attemptPublicId, ct);
        if (attempt is null)
        {
            return Error.NotFound("attempt.not_found", "Attempt not found.");
        }

        if (!AttemptControlRules.CanExtend(attempt.Status))
        {
            return Error.Conflict("attempt.not_extendable", "Only an in-progress attempt can be granted extra time.");
        }

        var before = new { attempt.DeadlineUtc };
        attempt.DeadlineUtc = attempt.DeadlineUtc.AddMinutes(addMinutes);
        audit.Write("attempt.time_extended", nameof(Attempt), attempt.PublicId.ToString(),
            before: before, after: new { attempt.DeadlineUtc, addMinutes, actor = execution.ActorId }, reason: reason);
        await db.SaveChangesAsync(ct);

        return new AttemptControlResult(attempt.PublicId, attempt.Status.ToString(), attempt.DeadlineUtc);
    }

    public async Task<Result<AttemptControlResult>> ReopenAsync(
        Guid attemptPublicId, int addMinutes, string reason, CancellationToken ct = default)
    {
        if (!AttemptControlRules.IsValidMinutes(addMinutes))
        {
            return Error.Validation("attempt.invalid_minutes", $"The reopened window must be between {AttemptControlRules.MinMinutes} and {AttemptControlRules.MaxMinutes} minutes.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation("attempt.reason_required", "A reason is required to reopen an attempt.");
        }

        var attempt = await db.Set<Attempt>().FirstOrDefaultAsync(a => a.PublicId == attemptPublicId, ct);
        if (attempt is null)
        {
            return Error.NotFound("attempt.not_found", "Attempt not found.");
        }

        if (!AttemptControlRules.CanReopen(attempt.Status))
        {
            return attempt.Status == AttemptStatus.Scored
                ? Error.Conflict("attempt.already_scored", "A scored attempt is final and cannot be reopened.")
                : Error.Conflict("attempt.not_reopenable", "Only a finished, unscored attempt can be reopened.");
        }

        var before = new { Status = attempt.Status.ToString(), attempt.DeadlineUtc, attempt.SubmittedAtUtc };
        attempt.Status = AttemptStatus.InProgress;
        attempt.DeadlineUtc = clock.UtcNow.AddMinutes(addMinutes);
        attempt.SubmittedAtUtc = null;
        attempt.SubmitReason = null;
        audit.Write("attempt.reopened", nameof(Attempt), attempt.PublicId.ToString(),
            before: before, after: new { Status = attempt.Status.ToString(), attempt.DeadlineUtc, addMinutes, actor = execution.ActorId }, reason: reason);
        await db.SaveChangesAsync(ct);

        return new AttemptControlResult(attempt.PublicId, attempt.Status.ToString(), attempt.DeadlineUtc);
    }

    public async Task<Result<AttemptControlResult>> DisqualifyAsync(
        Guid attemptPublicId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Error.Validation("attempt.reason_required", "A reason is required to disqualify a candidate.");
        }

        var attempt = await db.Set<Attempt>().FirstOrDefaultAsync(a => a.PublicId == attemptPublicId, ct);
        if (attempt is null)
        {
            return Error.NotFound("attempt.not_found", "Attempt not found.");
        }

        if (!AttemptControlRules.CanDisqualify(attempt.Status))
        {
            return Error.Conflict("attempt.not_disqualifiable", "This attempt can no longer be disqualified.");
        }

        var before = new { Status = attempt.Status.ToString() };
        attempt.Status = AttemptStatus.Terminated;
        attempt.SubmitReason = SubmitReason.Disqualified;
        attempt.SubmittedAtUtc ??= clock.UtcNow;
        audit.Write("attempt.disqualified", nameof(Attempt), attempt.PublicId.ToString(),
            before: before, after: new { Status = attempt.Status.ToString(), actor = execution.ActorId }, reason: reason);
        await db.SaveChangesAsync(ct);

        return new AttemptControlResult(attempt.PublicId, attempt.Status.ToString(), attempt.DeadlineUtc);
    }
}
