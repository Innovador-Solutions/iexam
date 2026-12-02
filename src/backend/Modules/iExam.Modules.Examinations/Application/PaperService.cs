using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Domain;
using iExam.Modules.QuestionBank.Domain;
using iExam.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Examinations.Application;

/// <summary>Authoring of exam papers: create, configure subjects/rules, and validate the structure.</summary>
public sealed class PaperService(AppDbContext db, IAuditWriter audit)
{
    private const decimal Tolerance = 0.01m;

    public async Task<Result<Guid>> CreatePaperAsync(
        string code, string title, ExamType type, long courseVersionId, CancellationToken ct = default)
    {
        if (await db.Set<ExamPaper>().IgnoreQueryFilters().AnyAsync(p => p.Code == code, ct))
        {
            return Error.Conflict("paper.duplicate_code", $"Paper code '{code}' already exists.");
        }

        var paper = new ExamPaper { Code = code, Title = title, ExamType = type, CourseVersionId = courseVersionId };
        paper.Versions.Add(new ExamPaperVersion { VersionNo = 1, Status = PaperVersionStatus.Draft });
        db.Add(paper);
        audit.Write("paper.created", nameof(ExamPaper), paper.PublicId.ToString(), after: new { code, type });
        await db.SaveChangesAsync(ct);
        return paper.PublicId;
    }

    public async Task<Result> ConfigureAsync(Guid paperVersionPublicId, ConfigurePaperInput input, CancellationToken ct = default)
    {
        var version = await LoadVersionAsync(paperVersionPublicId, ct);
        if (version is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        if (version.Status is not (PaperVersionStatus.Draft or PaperVersionStatus.Returned))
        {
            return Error.Conflict("paper.not_editable", $"Only a Draft or Returned paper can be configured (currently {version.Status}).");
        }

        version.PaperMode = input.PaperMode;
        version.TotalQuestions = input.TotalQuestions;
        version.TotalMarks = input.TotalMarks;
        version.PassingPercent = input.PassingPercent;
        version.ComprehensivePassPercent = input.ComprehensivePassPercent;
        version.DurationMinutes = input.DurationMinutes;
        version.MultiAnswerPolicy = input.MultiAnswerPolicy;
        version.NegativeMarking = input.NegativeMarking;
        version.OrderingMode = input.OrderingMode;
        version.ShuffleOptions = input.ShuffleOptions;
        version.AllowBackNavigation = input.AllowBackNavigation;

        version.Semesters.Clear();
        var order = 0;
        foreach (var semesterId in input.SemesterIds.Distinct())
        {
            version.Semesters.Add(new PaperSemester { SemesterId = semesterId, DisplayOrder = order++ });
        }

        version.Subjects.Clear();
        foreach (var s in input.Subjects)
        {
            version.Subjects.Add(new PaperSubject
            {
                SubjectId = s.SubjectId,
                QuestionPercent = s.QuestionPercent,
                MarksPercent = s.MarksPercent,
                MinPassPercent = s.MinPassPercent,
                DisplayOrder = s.DisplayOrder
            });
        }

        version.Rules.Clear();
        foreach (var r in input.Rules)
        {
            version.Rules.Add(new PaperRule
            {
                SubjectId = r.SubjectId,
                Difficulty = r.Difficulty,
                TopicId = r.TopicId,
                QuestionCount = r.QuestionCount,
                MarksPerQuestion = r.MarksPerQuestion,
                NegativeMarksPerQuestion = r.NegativeMarksPerQuestion
            });
        }

        audit.Write("paper.configured", nameof(ExamPaperVersion), version.PublicId.ToString(),
            after: new { input.TotalQuestions, input.TotalMarks, subjects = input.Subjects.Count, rules = input.Rules.Count });
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<PaperValidationResult>> ValidateAsync(Guid paperVersionPublicId, CancellationToken ct = default)
    {
        var version = await LoadVersionAsync(paperVersionPublicId, ct);
        if (version is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        var paper = await db.Set<ExamPaper>().FirstAsync(p => p.Id == version.ExamPaperId, ct);
        var problems = new List<string>();

        // Semester count by exam type.
        if (paper.ExamType is ExamType.Modular or ExamType.SemesterEnd && version.Semesters.Count != 1)
        {
            problems.Add($"{paper.ExamType} papers must include exactly one semester.");
        }

        if (paper.ExamType is ExamType.Comprehensive && version.Semesters.Count < 1)
        {
            problems.Add("Comprehensive papers must include at least one semester.");
        }

        if (version.Subjects.Count == 0)
        {
            problems.Add("At least one subject must be included.");
        }

        // Weightage sums.
        if (version.Subjects.Count > 0)
        {
            var qSum = version.Subjects.Sum(s => s.QuestionPercent);
            var mSum = version.Subjects.Sum(s => s.MarksPercent);
            if (Math.Abs(qSum - 100m) > Tolerance)
            {
                problems.Add($"Subject question weightages must total 100% (currently {qSum}%).");
            }

            if (Math.Abs(mSum - 100m) > Tolerance)
            {
                problems.Add($"Subject marks weightages must total 100% (currently {mSum}%).");
            }
        }

        // Rule count / marks totals.
        var ruleCount = version.Rules.Sum(r => r.QuestionCount);
        if (ruleCount != version.TotalQuestions)
        {
            problems.Add($"Rule question counts ({ruleCount}) must total the paper's {version.TotalQuestions} questions.");
        }

        var ruleMarks = version.Rules.Sum(r => r.QuestionCount * r.MarksPerQuestion);
        if (Math.Abs(ruleMarks - version.TotalMarks) > Tolerance)
        {
            problems.Add($"Rule marks ({ruleMarks}) must total the paper's {version.TotalMarks} marks.");
        }

        // Per-subject expected distribution (Hamilton) vs the Setter's rule counts.
        var distribution = new List<SubjectDistribution>();
        if (version.Subjects.Count > 0 && Math.Abs(version.Subjects.Sum(s => s.QuestionPercent) - 100m) <= Tolerance)
        {
            var items = version.Subjects
                .Select(s => new AllocationItem<long>(s.SubjectId, s.QuestionPercent, s.DisplayOrder))
                .ToList();
            var expected = DistributionAllocator.Allocate(version.TotalQuestions, items)
                .ToDictionary(a => a.Key, a => a.Count);

            foreach (var s in version.Subjects.OrderBy(s => s.DisplayOrder))
            {
                var subjectRules = version.Rules.Where(r => r.SubjectId == s.SubjectId).ToList();
                var cnt = subjectRules.Sum(r => r.QuestionCount);
                var mk = subjectRules.Sum(r => r.QuestionCount * r.MarksPerQuestion);
                var exp = expected.GetValueOrDefault(s.SubjectId);
                distribution.Add(new SubjectDistribution(s.SubjectId, exp, cnt, mk));
                if (cnt != exp)
                {
                    problems.Add($"Subject {s.SubjectId}: rule questions ({cnt}) must equal its weightage allocation ({exp}).");
                }
            }
        }

        // Question availability in the bank per rule bucket.
        foreach (var r in version.Rules)
        {
            var available = await CountApprovedAsync(r.SubjectId, r.Difficulty, r.TopicId, ct);
            if (available < r.QuestionCount)
            {
                problems.Add($"Only {available} approved question(s) available for subject {r.SubjectId} / {r.Difficulty}"
                    + (r.TopicId is null ? "" : $" / topic {r.TopicId}") + $", but {r.QuestionCount} required.");
            }
        }

        return new PaperValidationResult(problems.Count == 0, problems, distribution);
    }

    internal async Task<int> CountApprovedAsync(long subjectId, Difficulty difficulty, long? topicId, CancellationToken ct)
    {
        var q = from question in db.Set<Question>().IgnoreQueryFilters()
                join v in db.Set<QuestionVersion>() on question.CurrentVersionId equals v.Id
                where question.SubjectId == subjectId && !question.IsDeleted
                      && v.Difficulty == difficulty && v.Status == QuestionStatus.Approved
                      && (topicId == null || v.TopicId == topicId)
                select v.Id;
        return await q.CountAsync(ct);
    }

    private async Task<ExamPaperVersion?> LoadVersionAsync(Guid publicId, CancellationToken ct)
        => await db.Set<ExamPaperVersion>()
            .Include(v => v.Subjects).Include(v => v.Rules).Include(v => v.Semesters)
            .FirstOrDefaultAsync(v => v.PublicId == publicId, ct);
}
