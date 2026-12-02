using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Modules.Examinations.Domain;
using iExam.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Examinations.Application;

public sealed record SemesterScope(long SemesterId, int SemesterNumber);

public sealed record CreateExaminationInput
{
    public required string Code { get; init; }
    public required string Title { get; init; }
    public required Guid PaperVersionPublicId { get; init; }
    public DateTimeOffset RegistrationOpensUtc { get; init; }
    public DateTimeOffset RegistrationClosesUtc { get; init; }
    public DateTimeOffset WindowOpensUtc { get; init; }
    public DateTimeOffset LastStartUtc { get; init; }
    public DateTimeOffset WindowClosesUtc { get; init; }
    public bool RequireAttendance { get; init; } = true;
    public ResultReleasePolicy ResultReleasePolicy { get; init; } = ResultReleasePolicy.Immediate;
    public int MaxAttempts { get; init; } = 1;
    public bool DurationRuleApplies { get; init; }
    public decimal MinMonthsRule { get; init; } = 35.7m;
    public string ConventionVersion { get; init; } = "v1";
    public IReadOnlyList<SemesterScope> Semesters { get; init; } = [];
}

/// <summary>Creates and schedules examination offerings from an approved paper version, plus venue sittings.</summary>
public sealed class ExaminationService(AppDbContext db, IAuditWriter audit)
{
    public async Task<Result<Guid>> CreateAsync(CreateExaminationInput input, CancellationToken ct = default)
    {
        var version = await db.Set<ExamPaperVersion>().FirstOrDefaultAsync(v => v.PublicId == input.PaperVersionPublicId, ct);
        if (version is null)
        {
            return Error.NotFound("paper_version.not_found", "Paper version not found.");
        }

        if (version.Status != PaperVersionStatus.Approved)
        {
            return Error.Conflict("paper.not_approved", "An examination can only deliver an approved paper version.");
        }

        var paper = await db.Set<ExamPaper>().FirstAsync(p => p.Id == version.ExamPaperId, ct);

        var windowProblem = ValidateWindows(input, version.DurationMinutes);
        if (windowProblem is not null)
        {
            return Error.Validation("examination.invalid_window", windowProblem);
        }

        if (await db.Set<Examination>().IgnoreQueryFilters().AnyAsync(e => e.Code == input.Code, ct))
        {
            return Error.Conflict("examination.duplicate_code", $"Examination code '{input.Code}' already exists.");
        }

        var exam = new Examination
        {
            Code = input.Code,
            Title = input.Title,
            PaperVersionId = version.Id,
            Kind = paper.ExamType,
            Status = ExaminationStatus.Draft,
            RegistrationOpensUtc = input.RegistrationOpensUtc,
            RegistrationClosesUtc = input.RegistrationClosesUtc,
            WindowOpensUtc = input.WindowOpensUtc,
            LastStartUtc = input.LastStartUtc,
            WindowClosesUtc = input.WindowClosesUtc,
            RequireAttendance = input.RequireAttendance,
            ResultReleasePolicy = input.ResultReleasePolicy,
            MaxAttempts = input.MaxAttempts,
            DurationRuleApplies = input.DurationRuleApplies,
            MinMonthsRule = input.MinMonthsRule,
            ConventionVersion = input.ConventionVersion
        };
        foreach (var s in input.Semesters)
        {
            exam.Semesters.Add(new ExaminationSemester { SemesterId = s.SemesterId, SemesterNumber = s.SemesterNumber });
        }

        db.Add(exam);
        audit.Write("examination.created", nameof(Examination), exam.PublicId.ToString(), after: new { input.Code, paper.ExamType });
        await db.SaveChangesAsync(ct);
        return exam.PublicId;
    }

    public async Task<Result> ScheduleAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await TransitionAsync(examinationPublicId, ExaminationStatus.Draft, ExaminationStatus.Scheduled, "examination.scheduled", ct);

    public async Task<Result> PublishAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await TransitionAsync(examinationPublicId, ExaminationStatus.Scheduled, ExaminationStatus.RegistrationOpen, "examination.published", ct);

    public async Task<Result> CloseRegistrationAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await TransitionAsync(examinationPublicId, ExaminationStatus.RegistrationOpen, ExaminationStatus.RegistrationClosed, "examination.registration_closed", ct);

    public async Task<Result> LockAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await TransitionAsync(examinationPublicId, ExaminationStatus.RegistrationClosed, ExaminationStatus.Locked, "examination.locked", ct);

    public async Task<Result> GoLiveAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await TransitionAsync(examinationPublicId, ExaminationStatus.Locked, ExaminationStatus.Live, "examination.live", ct);

    /// <summary>Resolves an examination's internal id (for the candidate-paper generation job).</summary>
    public async Task<long?> ResolveIdAsync(Guid examinationPublicId, CancellationToken ct = default)
        => await db.Set<Examination>().Where(e => e.PublicId == examinationPublicId).Select(e => (long?)e.Id).FirstOrDefaultAsync(ct);

    public async Task<Result<Guid>> AddSittingAsync(
        Guid examinationPublicId, long examVenueId, DateTimeOffset startsUtc, DateTimeOffset lastStartUtc,
        int? capacity, long? setByUserId, CancellationToken ct = default)
    {
        var exam = await db.Set<Examination>().FirstOrDefaultAsync(e => e.PublicId == examinationPublicId, ct);
        if (exam is null)
        {
            return Error.NotFound("examination.not_found", "Examination not found.");
        }

        if (startsUtc < exam.WindowOpensUtc || lastStartUtc > exam.WindowClosesUtc || startsUtc > lastStartUtc)
        {
            return Error.Validation("sitting.out_of_window", "The sitting times must fall within the examination window.");
        }

        var sitting = new Sitting
        {
            ExaminationId = exam.Id, ExamVenueId = examVenueId, StartsUtc = startsUtc,
            LastStartUtc = lastStartUtc, Capacity = capacity, SetByUserId = setByUserId
        };
        db.Add(sitting);
        audit.Write("sitting.created", nameof(Sitting), sitting.PublicId.ToString(), after: new { examVenueId, startsUtc });
        await db.SaveChangesAsync(ct);
        return sitting.PublicId;
    }

    private static string? ValidateWindows(CreateExaminationInput i, int durationMinutes)
    {
        if (!(i.RegistrationOpensUtc < i.RegistrationClosesUtc))
        {
            return "Registration opening must be before registration closing.";
        }

        if (!(i.RegistrationClosesUtc <= i.WindowOpensUtc))
        {
            return "Registration must close on or before the examination window opens.";
        }

        if (!(i.WindowOpensUtc <= i.LastStartUtc && i.LastStartUtc < i.WindowClosesUtc))
        {
            return "The last permitted start must be within the examination window.";
        }

        if (i.WindowClosesUtc - i.WindowOpensUtc > TimeSpan.FromHours(24))
        {
            return "The examination availability window cannot exceed 24 hours.";
        }

        if (i.LastStartUtc > i.WindowClosesUtc - TimeSpan.FromMinutes(durationMinutes))
        {
            return "The last permitted start leaves less than the full duration before the window closes.";
        }

        return null;
    }

    private async Task<Result> TransitionAsync(
        Guid publicId, ExaminationStatus from, ExaminationStatus to, string action, CancellationToken ct)
    {
        var exam = await db.Set<Examination>().FirstOrDefaultAsync(e => e.PublicId == publicId, ct);
        if (exam is null)
        {
            return Error.NotFound("examination.not_found", "Examination not found.");
        }

        if (exam.Status != from)
        {
            return Error.Conflict("examination.invalid_state", $"Examination must be {from} (currently {exam.Status}).");
        }

        exam.Status = to;
        audit.Write(action, nameof(Examination), exam.PublicId.ToString(), after: new { to });
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }
}
