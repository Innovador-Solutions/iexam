using iExam.Modules.Delivery.Application;
using iExam.Modules.Delivery.Domain;
using Shouldly;
using Xunit;

namespace iExam.Tests.Unit;

public sealed class AttemptControlRulesTests
{
    [Theory]
    [InlineData(AttemptStatus.InProgress, true)]
    [InlineData(AttemptStatus.Submitted, false)]
    [InlineData(AttemptStatus.AutoSubmitted, false)]
    [InlineData(AttemptStatus.Terminated, false)]
    [InlineData(AttemptStatus.Scored, false)]
    [InlineData(AttemptStatus.Reopened, false)]
    public void CanExtend_only_in_progress(AttemptStatus status, bool expected)
        => AttemptControlRules.CanExtend(status).ShouldBe(expected);

    [Theory]
    [InlineData(AttemptStatus.Submitted, true)]
    [InlineData(AttemptStatus.AutoSubmitted, true)]
    [InlineData(AttemptStatus.Terminated, true)]
    [InlineData(AttemptStatus.Reopened, true)]
    [InlineData(AttemptStatus.InProgress, false)]
    [InlineData(AttemptStatus.Scored, false)]
    public void CanReopen_finished_but_unscored(AttemptStatus status, bool expected)
        => AttemptControlRules.CanReopen(status).ShouldBe(expected);

    [Theory]
    [InlineData(AttemptStatus.InProgress, true)]
    [InlineData(AttemptStatus.Submitted, true)]
    [InlineData(AttemptStatus.AutoSubmitted, true)]
    [InlineData(AttemptStatus.Reopened, true)]
    [InlineData(AttemptStatus.Terminated, false)]
    [InlineData(AttemptStatus.Scored, false)]
    public void CanDisqualify_until_scored_or_terminated(AttemptStatus status, bool expected)
        => AttemptControlRules.CanDisqualify(status).ShouldBe(expected);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(240, true)]
    [InlineData(241, false)]
    [InlineData(-5, false)]
    public void IsValidMinutes_bounds(int minutes, bool expected)
        => AttemptControlRules.IsValidMinutes(minutes).ShouldBe(expected);

    [Fact]
    public void A_scored_attempt_is_fully_locked_down()
    {
        AttemptControlRules.CanExtend(AttemptStatus.Scored).ShouldBeFalse();
        AttemptControlRules.CanReopen(AttemptStatus.Scored).ShouldBeFalse();
        AttemptControlRules.CanDisqualify(AttemptStatus.Scored).ShouldBeFalse();
    }
}
