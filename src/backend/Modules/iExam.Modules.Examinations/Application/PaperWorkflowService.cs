using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.QuestionBank.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Examinations.Application;

public enum ReviewAction { Approve, Reject, Return }

/// <summary>
/// Paper approval workflow (Setter → Checker) with separation of duties, and the immutable snapshot freeze on
/// approval. Modifying an approved version is done by cloning it to a new Draft (the old one is Revoked).
/// </summary>
public sealed class PaperWorkflowService(
    AppDbContext db, IClock clock, IAuditWriter audit, IExecutionContext execution, PaperService papers)
{
    public async Task<Result> SubmitAsync(Guid paperVersionPublicId, CancellationToken ct = default)
    {
        var version = await db.Set<ExamPaperVersion>().FirstOrDefaultAsync(v => v.PublicId == paperVersionPublicId, ct);
        if (version is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        if (version.Status is not (PaperVersionStatus.Draft or PaperVersionStatus.Returned))
        {
            return Error.Conflict("paper.invalid_state", $"Only a Draft or Returned paper can be submitted (currently {version.Status}).");
        }

        var validation = await papers.ValidateAsync(paperVersionPublicId, ct);
        if (validation.IsFailure)
        {
            return validation.Error;
        }

        if (!validation.Value.IsValid)
        {
            return Error.Validation("paper.invalid", string.Join(" ", validation.Value.Problems));
        }

        version.Status = PaperVersionStatus.Submitted;
        version.SetterUserId = execution.ActorId;
        version.Approvals.Add(new PaperApproval { Action = PaperAction.Submitted, ByUserId = execution.ActorId, AtUtc = clock.UtcNow });
        audit.Write("paper.submitted", nameof(ExamPaperVersion), version.PublicId.ToString());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReviewAsync(Guid paperVersionPublicId, ReviewAction action, string? comments, CancellationToken ct = default)
    {
        var version = await db.Set<ExamPaperVersion>().Include(v => v.Approvals)
            .FirstOrDefaultAsync(v => v.PublicId == paperVersionPublicId, ct);
        if (version is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        if (version.Status is not (PaperVersionStatus.Submitted or PaperVersionStatus.InReview))
        {
            return Error.Conflict("paper.not_submitted", $"Only a Submitted paper can be reviewed (currently {version.Status}).");
        }

        if (version.SetterUserId is not null && execution.ActorId == version.SetterUserId)
        {
            return Error.Forbidden("paper.sod_violation", "The Checker cannot review a paper they set.");
        }

        version.CheckerUserId = execution.ActorId;

        switch (action)
        {
            case ReviewAction.Return:
                version.Status = PaperVersionStatus.Returned;
                version.Approvals.Add(Approval(PaperAction.Returned, comments));
                break;
            case ReviewAction.Reject:
                version.Status = PaperVersionStatus.Rejected;
                version.Approvals.Add(Approval(PaperAction.Rejected, comments));
                break;
            case ReviewAction.Approve:
                var validation = await papers.ValidateAsync(paperVersionPublicId, ct);
                if (validation.IsFailure || !validation.Value.IsValid)
                {
                    return Error.Validation("paper.invalid",
                        validation.IsFailure ? validation.Error.Message : string.Join(" ", validation.Value.Problems));
                }

                await FreezeSnapshotAsync(version, ct);
                version.Status = PaperVersionStatus.Approved;
                version.Approvals.Add(Approval(PaperAction.Approved, comments));
                break;
        }

        audit.Write($"paper.{action.ToString().ToLowerInvariant()}", nameof(ExamPaperVersion),
            version.PublicId.ToString(), reason: comments);
        await db.SaveChangesAsync(ct);
        return Result.Success();

        PaperApproval Approval(PaperAction a, string? c) => new()
        {
            Action = a, ByUserId = execution.ActorId, Comments = c, AtUtc = clock.UtcNow
        };
    }

    /// <summary>Clones an approved version to a new Draft version and revokes the original (edit-after-approval).</summary>
    public async Task<Result<Guid>> CloneForEditAsync(Guid paperVersionPublicId, CancellationToken ct = default)
    {
        var src = await db.Set<ExamPaperVersion>()
            .Include(v => v.Subjects).Include(v => v.Rules).Include(v => v.Semesters)
            .FirstOrDefaultAsync(v => v.PublicId == paperVersionPublicId, ct);
        if (src is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        if (src.Status != PaperVersionStatus.Approved)
        {
            return Error.Conflict("paper.not_approved", "Only an approved version is cloned for edit.");
        }

        var maxVersion = await db.Set<ExamPaperVersion>().Where(v => v.ExamPaperId == src.ExamPaperId).MaxAsync(v => v.VersionNo, ct);
        var clone = new ExamPaperVersion
        {
            ExamPaperId = src.ExamPaperId,
            VersionNo = maxVersion + 1,
            Status = PaperVersionStatus.Draft,
            PaperMode = src.PaperMode,
            TotalQuestions = src.TotalQuestions,
            TotalMarks = src.TotalMarks,
            PassingPercent = src.PassingPercent,
            ComprehensivePassPercent = src.ComprehensivePassPercent,
            DurationMinutes = src.DurationMinutes,
            MultiAnswerPolicy = src.MultiAnswerPolicy,
            NegativeMarking = src.NegativeMarking,
            OrderingMode = src.OrderingMode,
            ShuffleOptions = src.ShuffleOptions,
            AllowBackNavigation = src.AllowBackNavigation
        };
        foreach (var s in src.Semesters)
        {
            clone.Semesters.Add(new PaperSemester { SemesterId = s.SemesterId, DisplayOrder = s.DisplayOrder });
        }

        foreach (var s in src.Subjects)
        {
            clone.Subjects.Add(new PaperSubject
            {
                SubjectId = s.SubjectId, QuestionPercent = s.QuestionPercent, MarksPercent = s.MarksPercent,
                MinPassPercent = s.MinPassPercent, DisplayOrder = s.DisplayOrder
            });
        }

        foreach (var r in src.Rules)
        {
            clone.Rules.Add(new PaperRule
            {
                SubjectId = r.SubjectId, Difficulty = r.Difficulty, TopicId = r.TopicId,
                QuestionCount = r.QuestionCount, MarksPerQuestion = r.MarksPerQuestion,
                NegativeMarksPerQuestion = r.NegativeMarksPerQuestion
            });
        }

        src.Status = PaperVersionStatus.Revoked;
        src.Approvals.Add(new PaperApproval { Action = PaperAction.Revoked, ByUserId = execution.ActorId, AtUtc = clock.UtcNow });
        db.Add(clone);
        audit.Write("paper.cloned_for_edit", nameof(ExamPaperVersion), src.PublicId.ToString());
        await db.SaveChangesAsync(ct);
        return clone.PublicId;
    }

    private async Task FreezeSnapshotAsync(ExamPaperVersion version, CancellationToken ct)
    {
        var rules = await db.Set<PaperRule>().Where(r => r.PaperVersionId == version.Id).ToListAsync(ct);
        var snapshot = new PaperSnapshot { PaperVersionId = version.Id, FrozenAtUtc = clock.UtcNow };
        var added = new HashSet<long>();

        foreach (var rule in rules)
        {
            var query =
                from q in db.Set<Question>().IgnoreQueryFilters()
                join v in db.Set<QuestionVersion>() on q.CurrentVersionId equals v.Id
                where q.SubjectId == rule.SubjectId && !q.IsDeleted
                      && v.Difficulty == rule.Difficulty && v.Status == QuestionStatus.Approved
                      && (rule.TopicId == null || v.TopicId == rule.TopicId)
                select v;

            foreach (var v in await query.Include(v => v.Options).AsNoTracking().ToListAsync(ct))
            {
                if (!added.Add(v.Id))
                {
                    continue;   // already captured by another rule bucket
                }

                var sq = new SnapshotQuestion
                {
                    QuestionVersionId = v.Id,
                    RuleId = rule.Id,
                    SubjectId = rule.SubjectId,
                    Difficulty = v.Difficulty,
                    Type = v.Type,
                    Text = v.Text,
                    Marks = rule.MarksPerQuestion,                 // marks come from the rule (doc 03 R-22)
                    NegativeMarks = version.NegativeMarking ? rule.NegativeMarksPerQuestion : 0m,
                    LockOptionOrder = v.LockOptionOrder
                };
                foreach (var o in v.Options.OrderBy(o => o.CanonicalIndex))
                {
                    sq.Options.Add(new SnapshotOption { CanonicalIndex = o.CanonicalIndex, Text = o.Text, IsCorrect = o.IsCorrect });
                }

                snapshot.Questions.Add(sq);
            }
        }

        snapshot.PoolSize = snapshot.Questions.Count;
        snapshot.SnapshotHash = ComputeHash(snapshot);
        db.Add(snapshot);
    }

    private static byte[] ComputeHash(PaperSnapshot snapshot)
    {
        var sb = new StringBuilder();
        foreach (var q in snapshot.Questions.OrderBy(q => q.QuestionVersionId))
        {
            sb.Append(q.QuestionVersionId).Append(':')
              .Append(q.Marks.ToString(CultureInfo.InvariantCulture)).Append(':')
              .Append(q.NegativeMarks.ToString(CultureInfo.InvariantCulture)).Append(':');
            foreach (var o in q.Options.OrderBy(o => o.CanonicalIndex))
            {
                sb.Append(o.CanonicalIndex).Append(o.IsCorrect ? '1' : '0').Append(',');
            }

            sb.Append('\u001e');
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
    }
}
