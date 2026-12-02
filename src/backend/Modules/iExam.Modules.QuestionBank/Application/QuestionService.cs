using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Execution;
using iExam.Infrastructure.Persistence;
using iExam.Modules.QuestionBank.Domain;
using iExam.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.QuestionBank.Application;

/// <summary>
/// Question authoring and the approval workflow (Draft → Submitted → Approved/Rejected). Enforces separation
/// of duties: the Checker who approves/rejects must not be the Setter who submitted the question.
/// </summary>
public sealed class QuestionService(AppDbContext db, IAuditWriter audit, IExecutionContext execution)
{
    public async Task<Result<Guid>> CreateAsync(long subjectId, string code, QuestionDraft draft, CancellationToken ct = default)
    {
        var errors = QuestionContent.Validate(draft);
        if (errors.Count > 0)
        {
            return Error.Validation("question.invalid", string.Join(" ", errors));
        }

        if (await db.Set<Question>().IgnoreQueryFilters().AnyAsync(q => q.Code == code, ct))
        {
            return Error.Conflict("question.duplicate_code", $"Question code '{code}' already exists.");
        }

        var hash = QuestionContent.ComputeHash(draft);
        var question = new Question { Code = code, SubjectId = subjectId, Status = QuestionStatus.Draft };
        var version = BuildVersion(draft, hash, versionNo: 1);
        question.Versions.Add(version);
        db.Add(question);
        await db.SaveChangesAsync(ct);

        question.CurrentVersionId = version.Id;
        audit.Write("question.created", nameof(Question), question.PublicId.ToString(),
            after: new { question.Code, question.SubjectId, draft.Type });
        await db.SaveChangesAsync(ct);
        return question.PublicId;
    }

    public async Task<Result> SubmitAsync(Guid questionPublicId, CancellationToken ct = default)
    {
        var (question, version) = await LoadCurrentAsync(questionPublicId, ct);
        if (question is null || version is null)
        {
            return Error.NotFound("question.not_found", "Question not found.");
        }

        if (version.Status is not (QuestionStatus.Draft or QuestionStatus.Rejected))
        {
            return Error.Conflict("question.invalid_state", $"Only a Draft or Rejected question can be submitted (currently {version.Status}).");
        }

        version.Status = QuestionStatus.Submitted;
        version.SetByUserId = execution.ActorId;
        question.Status = QuestionStatus.Submitted;
        audit.Write("question.submitted", nameof(Question), question.PublicId.ToString());
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ReviewAsync(Guid questionPublicId, bool approve, string? comments, CancellationToken ct = default)
    {
        var (question, version) = await LoadCurrentAsync(questionPublicId, ct);
        if (question is null || version is null)
        {
            return Error.NotFound("question.not_found", "Question not found.");
        }

        if (version.Status != QuestionStatus.Submitted)
        {
            return Error.Conflict("question.not_submitted", $"Only a Submitted question can be reviewed (currently {version.Status}).");
        }

        // Separation of duties: a Checker cannot approve/reject their own submitted question.
        if (version.SetByUserId is not null && execution.ActorId == version.SetByUserId)
        {
            return Error.Forbidden("question.sod_violation", "The Checker cannot review a question they set.");
        }

        version.CheckedByUserId = execution.ActorId;
        version.CheckerComments = comments;
        version.Status = approve ? QuestionStatus.Approved : QuestionStatus.Rejected;
        question.Status = version.Status;
        audit.Write(approve ? "question.approved" : "question.rejected", nameof(Question),
            question.PublicId.ToString(), reason: comments);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    internal static QuestionVersion BuildVersion(QuestionDraft draft, byte[] hash, int versionNo)
    {
        var version = new QuestionVersion
        {
            VersionNo = versionNo,
            Type = draft.Type,
            Text = draft.Text.Trim(),
            Difficulty = draft.Difficulty,
            Marks = draft.Marks,
            NegativeMarks = draft.NegativeMarks,
            Explanation = draft.Explanation,
            Status = QuestionStatus.Draft,
            ContentHash = hash
        };

        byte idx = 0;
        foreach (var opt in draft.Options)
        {
            version.Options.Add(new QuestionOption
            {
                CanonicalIndex = idx++,
                Label = opt.Label,
                Text = opt.Text.Trim(),
                IsCorrect = opt.IsCorrect
            });
        }

        return version;
    }

    private async Task<(Question?, QuestionVersion?)> LoadCurrentAsync(Guid questionPublicId, CancellationToken ct)
    {
        var question = await db.Set<Question>().FirstOrDefaultAsync(q => q.PublicId == questionPublicId, ct);
        if (question is null)
        {
            return (null, null);
        }

        var version = await db.Set<QuestionVersion>().FirstOrDefaultAsync(v => v.Id == question.CurrentVersionId, ct);
        return (question, version);
    }
}
