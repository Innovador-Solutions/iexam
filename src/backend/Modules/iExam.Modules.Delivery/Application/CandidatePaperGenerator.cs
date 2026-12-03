using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Delivery.Domain;
using iExam.Modules.Examinations.Domain;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Delivery.Application;

/// <summary>
/// Pre-exam generation of each candidate's stable question paper from the approved snapshot (docs/06 §1.4).
/// Runs when an examination is locked; late/approved candidates are generated on demand. Idempotent: a
/// candidate paper is created once (unique index on RegistrationId).
/// </summary>
public sealed class CandidatePaperGenerator(AppDbContext db, IClock clock)
{
    public async Task<int> GenerateForExaminationAsync(long examinationId, CancellationToken ct = default)
    {
        var context = await LoadExamContextAsync(examinationId, ct);
        if (context is null)
        {
            return 0;
        }

        // Approved registrations that don't yet have a candidate paper.
        var regIds = await db.Database.SqlQuery<long>($"""
            SELECT r.Id AS Value FROM reg.ExamRegistrations r
            WHERE r.ExaminationId = {examinationId} AND r.Status = 1
              AND NOT EXISTS (SELECT 1 FROM dlv.CandidatePapers p WHERE p.RegistrationId = r.Id)
            """).ToListAsync(ct);

        var generated = 0;
        foreach (var regId in regIds)
        {
            BuildAndStage(regId, context);
            generated++;
            if (generated % 500 == 0)
            {
                await db.SaveChangesAsync(ct);
            }
        }

        await db.SaveChangesAsync(ct);
        return generated;
    }

    public async Task<bool> GenerateForRegistrationAsync(long registrationId, long examinationId, CancellationToken ct = default)
    {
        if (await db.Set<CandidatePaper>().AnyAsync(p => p.RegistrationId == registrationId, ct))
        {
            return false;
        }

        var context = await LoadExamContextAsync(examinationId, ct);
        if (context is null)
        {
            return false;
        }

        BuildAndStage(registrationId, context);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private void BuildAndStage(long registrationId, ExamContext ctx)
    {
        var slots = CandidatePaperPlan.Build(ctx.PoolByRule, ctx.Buckets, ctx.OrderingMode, ctx.ShuffleOptions);

        var paper = new CandidatePaper
        {
            RegistrationId = registrationId,
            GeneratedAtUtc = clock.UtcNow,
            OrderHash = HashOrder(slots)
        };
        foreach (var s in slots)
        {
            paper.Items.Add(new CandidatePaperItem
            {
                SlotNo = s.SlotNo,
                SnapshotQuestionId = s.SnapshotQuestionId,
                SubjectId = s.SubjectId,
                Type = (QuestionType)(int)s.Type,
                OptionCount = s.OptionCount,
                OptionOrder = s.OptionOrder,
                Marks = s.Marks,
                NegativeMarks = s.NegativeMarks,
                CorrectMask = s.CorrectMask
            });
        }

        db.Add(paper);
    }

    private async Task<ExamContext?> LoadExamContextAsync(long examinationId, CancellationToken ct)
    {
        var exam = await db.Set<Examination>().FirstOrDefaultAsync(e => e.Id == examinationId, ct);
        if (exam is null)
        {
            return null;
        }

        var version = await db.Set<ExamPaperVersion>()
            .Include(v => v.Subjects).Include(v => v.Rules)
            .FirstOrDefaultAsync(v => v.Id == exam.PaperVersionId, ct);
        if (version is null)
        {
            return null;
        }

        var snapshot = await db.Set<PaperSnapshot>()
            .Include(s => s.Questions).ThenInclude(q => q.Options)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.PaperVersionId == version.Id, ct);
        if (snapshot is null)
        {
            return null;
        }

        var subjectOrder = version.Subjects.ToDictionary(s => s.SubjectId, s => s.DisplayOrder);

        var poolByRule = new Dictionary<long, List<SnapshotQuestionInfo>>();
        foreach (var q in snapshot.Questions.Where(q => q.RuleId is not null))
        {
            var ruleId = q.RuleId!.Value;
            var mask = 0;
            foreach (var o in q.Options.Where(o => o.IsCorrect))
            {
                mask |= 1 << o.CanonicalIndex;
            }

            var info = new SnapshotQuestionInfo(
                q.Id, q.QuestionVersionId, ruleId, q.SubjectId,
                subjectOrder.GetValueOrDefault(q.SubjectId), q.Type, q.Options.Count, mask,
                q.Marks, q.NegativeMarks, q.LockOptionOrder);

            if (!poolByRule.TryGetValue(ruleId, out var list))
            {
                poolByRule[ruleId] = list = [];
            }

            list.Add(info);
        }

        var buckets = version.Rules.Select(r => new RuleBucket(r.Id, r.QuestionCount)).ToList();
        return new ExamContext(poolByRule, buckets, version.OrderingMode, version.ShuffleOptions);
    }

    private static byte[] HashOrder(IReadOnlyList<GeneratedSlot> slots)
    {
        var sb = new StringBuilder();
        foreach (var s in slots)
        {
            sb.Append(s.SlotNo).Append(':').Append(s.SnapshotQuestionId).Append(':').Append(s.OptionOrder).Append('|');
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private sealed record ExamContext(
        IReadOnlyDictionary<long, List<SnapshotQuestionInfo>> PoolByRule,
        IReadOnlyList<RuleBucket> Buckets,
        OrderingMode OrderingMode,
        bool ShuffleOptions);
}
