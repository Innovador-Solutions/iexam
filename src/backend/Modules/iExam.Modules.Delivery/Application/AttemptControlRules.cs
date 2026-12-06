using iExam.Modules.Delivery.Domain;

namespace iExam.Modules.Delivery.Application;

/// <summary>
/// Pure state-transition rules for an exam controller's live interventions (docs §incidents). Kept free of
/// EF/DB so the allowed transitions are unit-tested in isolation; <see cref="AttemptControlService"/> applies
/// them against the real attempt.
/// </summary>
public static class AttemptControlRules
{
    /// <summary>Extra time can only be granted while the attempt is still running.</summary>
    public static bool CanExtend(AttemptStatus status) => status == AttemptStatus.InProgress;

    /// <summary>
    /// A finished-but-unscored attempt can be reopened (candidate submitted early, was auto-submitted on a
    /// timeout, or was administratively closed). An in-progress attempt needs no reopen; a scored one is final.
    /// </summary>
    public static bool CanReopen(AttemptStatus status) =>
        status is AttemptStatus.Submitted or AttemptStatus.AutoSubmitted or AttemptStatus.Terminated or AttemptStatus.Reopened;

    /// <summary>A candidate can be disqualified while attempting or after an unscored submission, never once scored.</summary>
    public static bool CanDisqualify(AttemptStatus status) =>
        status is AttemptStatus.InProgress or AttemptStatus.Submitted or AttemptStatus.AutoSubmitted or AttemptStatus.Reopened;

    /// <summary>Granted/added minutes must be a sane positive span (guards fat-finger and overflow).</summary>
    public const int MinMinutes = 1;
    public const int MaxMinutes = 240;

    public static bool IsValidMinutes(int minutes) => minutes is >= MinMinutes and <= MaxMinutes;
}
