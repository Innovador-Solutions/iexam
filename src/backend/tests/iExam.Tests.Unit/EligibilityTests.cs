using iExam.Modules.Registration.Eligibility;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class MonthDurationConventionTests
{
    [Fact]
    public void V1_hybrid_adds_whole_months_then_fraction_as_days()
    {
        // 2021-04-15 + 35 months = 2024-03-15; + round(0.7 * 30.436875)=21 days = 2024-04-05.
        var earliest = MonthDurationConvention.EarliestDate(new DateOnly(2021, 4, 15), 35.7m);
        earliest.ShouldBe(new DateOnly(2024, 4, 5));
    }

    [Fact]
    public void V1_days_adds_total_months_as_days()
    {
        // round(35.7 * 30.436875) = 1087 days from 2021-04-15 = 2024-04-06.
        var earliest = MonthDurationConvention.EarliestDate(new DateOnly(2021, 4, 15), 35.7m, MonthDurationConvention.V1Days);
        earliest.ShouldBe(new DateOnly(2024, 4, 6));
    }

    [Fact]
    public void Whole_months_clamp_month_end()
    {
        // Jan 31 + 1 whole month clamps to Feb 28 (non-leap).
        MonthDurationConvention.EarliestDate(new DateOnly(2021, 1, 31), 1.0m)
            .ShouldBe(new DateOnly(2021, 2, 28));
    }

    [Fact]
    public void Leap_day_anchor_clamps_after_twelve_months()
    {
        MonthDurationConvention.EarliestDate(new DateOnly(2020, 2, 29), 12.0m)
            .ShouldBe(new DateOnly(2021, 2, 28));
    }

    [Fact]
    public void Unknown_convention_throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            MonthDurationConvention.EarliestDate(new DateOnly(2021, 1, 1), 1m, "bogus"));
    }
}

public sealed class EligibilityEvaluatorTests
{
    private static EligibilityInput FinalYear(DateOnly matric, DateOnly registration, bool verified = true) => new()
    {
        RegistrationDate = registration,
        MatricExamDate = matric,
        MatricVerified = verified,
        DurationRuleApplies = true,
        MinMonths = 35.7m,
        RequiredPriorSemesters = [1, 2, 3, 4, 5],
        PassedSemesters = new HashSet<int> { 1, 2, 3, 4, 5 }
    };

    [Fact]
    public void Eligible_when_all_rules_pass()
    {
        var result = EligibilityEvaluator.Evaluate(FinalYear(new(2021, 4, 15), new(2024, 4, 5)));
        result.Eligible.ShouldBeTrue();
        result.Reasons.ShouldBeEmpty();
        result.EarliestPermittedDate.ShouldBe(new DateOnly(2024, 4, 5));
    }

    [Fact]
    public void Boundary_registration_on_earliest_date_is_eligible()
    {
        // Exactly 35.7 months → earliest date itself qualifies (>=).
        EligibilityEvaluator.Evaluate(FinalYear(new(2021, 4, 15), new(2024, 4, 5)))
            .DurationRulePassed.ShouldBeTrue();
    }

    [Fact]
    public void One_day_before_earliest_fails_the_duration_rule()
    {
        var result = EligibilityEvaluator.Evaluate(FinalYear(new(2021, 4, 15), new(2024, 4, 4)));
        result.Eligible.ShouldBeFalse();
        result.DurationRulePassed.ShouldBeFalse();
        result.Reasons.ShouldContain(r => r.Code == EligibilityEvaluator.DurationReasonCode);
    }

    [Fact]
    public void Not_eligible_when_matric_not_verified()
    {
        var result = EligibilityEvaluator.Evaluate(FinalYear(new(2021, 4, 15), new(2024, 5, 1), verified: false));
        result.Eligible.ShouldBeFalse();
        result.MatricVerifiedRulePassed.ShouldBeFalse();
    }

    [Fact]
    public void Not_eligible_when_a_prior_semester_is_unpassed()
    {
        var input = FinalYear(new(2021, 4, 15), new(2024, 5, 1)) with { PassedSemesters = new HashSet<int> { 1, 2, 3, 5 } };
        var result = EligibilityEvaluator.Evaluate(input);
        result.Eligible.ShouldBeFalse();
        result.PriorPassRulePassed.ShouldBeFalse();
        result.Reasons.ShouldContain(r => r.Code == "eligibility.prior_semesters_not_passed");
    }

    [Fact]
    public void Duration_rule_is_skipped_when_it_does_not_apply()
    {
        // A non-final-year exam: duration rule off, so an early registration is fine.
        var input = FinalYear(new(2021, 4, 15), new(2021, 6, 1)) with { DurationRuleApplies = false };
        EligibilityEvaluator.Evaluate(input).Eligible.ShouldBeTrue();
    }

    [Fact]
    public void All_failures_reported_together()
    {
        var input = new EligibilityInput
        {
            RegistrationDate = new(2022, 1, 1),
            MatricExamDate = new(2021, 4, 15),
            MatricVerified = false,
            DurationRuleApplies = true,
            MinMonths = 35.7m,
            RequiredPriorSemesters = [1, 2],
            PassedSemesters = new HashSet<int>()
        };
        var result = EligibilityEvaluator.Evaluate(input);
        result.Reasons.Select(r => r.Code).ShouldBe(
            ["eligibility.matric_not_verified", EligibilityEvaluator.DurationReasonCode, "eligibility.prior_semesters_not_passed"],
            ignoreOrder: true);
    }
}
