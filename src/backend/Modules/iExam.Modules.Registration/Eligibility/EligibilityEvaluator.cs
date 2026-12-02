namespace iExam.Modules.Registration.Eligibility;

/// <summary>Inputs to an eligibility evaluation. All dates are date-only in the Board's operating time zone.</summary>
public sealed record EligibilityInput
{
    public required DateOnly RegistrationDate { get; init; }
    public DateOnly? MatricExamDate { get; init; }
    public bool MatricVerified { get; init; }

    /// <summary>True when the duration rule applies (final-year / configured 6th-semester exams).</summary>
    public bool DurationRuleApplies { get; init; }
    public decimal MinMonths { get; init; } = 35.7m;
    public string ConventionVersion { get; init; } = MonthDurationConvention.Default;

    /// <summary>Semester numbers that must have been passed before this exam (e.g. [1,2,3,4,5]).</summary>
    public IReadOnlyCollection<int> RequiredPriorSemesters { get; init; } = [];

    /// <summary>Semester numbers the student has actually passed (incl. those covered by comprehensive exams).</summary>
    public IReadOnlySet<int> PassedSemesters { get; init; } = new HashSet<int>();
}

public sealed record EligibilityReason(string Code, string Message);

public sealed record EligibilityResult
{
    public required bool Eligible { get; init; }
    public bool MatricVerifiedRulePassed { get; init; }
    public bool DurationRulePassed { get; init; }
    public bool PriorPassRulePassed { get; init; }
    public DateOnly? EarliestPermittedDate { get; init; }
    public IReadOnlyList<EligibilityReason> Reasons { get; init; } = [];
}

/// <summary>
/// Pure eligibility decision. Deterministic and side-effect free, so it is fully unit-tested; the service
/// layer persists the result as an immutable snapshot. Rules are evaluated and ALL failures are reported
/// (not short-circuited) so the Factotum sees every reason at once.
/// </summary>
public static class EligibilityEvaluator
{
    public const string DurationReasonCode = "eligibility.duration_not_met";

    public static EligibilityResult Evaluate(EligibilityInput input)
    {
        var reasons = new List<EligibilityReason>();

        // 1. Matric verified.
        var matricOk = input.MatricVerified && input.MatricExamDate is not null;
        if (!matricOk)
        {
            reasons.Add(new("eligibility.matric_not_verified",
                "The student's Matriculation record has not been verified."));
        }

        // 2. Duration rule (only when it applies and we have a matric date to measure from).
        DateOnly? earliest = null;
        var durationOk = true;
        if (input.DurationRuleApplies)
        {
            if (input.MatricExamDate is { } matricDate)
            {
                earliest = MonthDurationConvention.EarliestDate(matricDate, input.MinMonths, input.ConventionVersion);
                durationOk = input.RegistrationDate >= earliest.Value;
            }
            else
            {
                durationOk = false;
            }

            if (!durationOk)
            {
                reasons.Add(new(DurationReasonCode,
                    "Final Year Examination registration is not permitted because the minimum "
                    + $"{Trim(input.MinMonths)}-month duration from Matriculation Examination Date has not been completed."));
            }
        }

        // 3. Prior-pass rule.
        var missing = input.RequiredPriorSemesters.Where(s => !input.PassedSemesters.Contains(s)).ToList();
        var priorOk = missing.Count == 0;
        if (!priorOk)
        {
            reasons.Add(new("eligibility.prior_semesters_not_passed",
                "The student has not passed all required previous semester-end examinations: "
                + string.Join(", ", missing.OrderBy(x => x)) + "."));
        }

        var eligible = matricOk && durationOk && priorOk;
        return new EligibilityResult
        {
            Eligible = eligible,
            MatricVerifiedRulePassed = matricOk,
            DurationRulePassed = durationOk,
            PriorPassRulePassed = priorOk,
            EarliestPermittedDate = earliest,
            Reasons = reasons
        };
    }

    private static string Trim(decimal value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
