namespace iExam.Modules.Registration.Eligibility;

/// <summary>
/// Computes the earliest permissible date for a "decimal months" rule (e.g. 35.7 months), using a documented,
/// deterministic convention pinned by <see cref="Version"/>. See docs/11 §5. The Board approves the convention
/// before production; whichever is chosen is stored on every evaluation so decisions never shift.
/// </summary>
public static class MonthDurationConvention
{
    /// <summary>Mean Gregorian month length: 365.2425 / 12.</summary>
    public const double MeanMonthDays = 30.436875;

    public const string V1Hybrid = "v1";       // whole months by calendar, fraction as days
    public const string V1Days = "v1-days";     // whole duration converted to days
    public const string Default = V1Hybrid;

    /// <summary>
    /// Earliest date reached by adding <paramref name="months"/> to <paramref name="anchor"/> under the
    /// convention <paramref name="version"/>.
    /// </summary>
    public static DateOnly EarliestDate(DateOnly anchor, decimal months, string version = Default) => version switch
    {
        V1Hybrid => AddHybrid(anchor, months),
        V1Days => anchor.AddDays(RoundToInt((double)months * MeanMonthDays)),
        _ => throw new ArgumentOutOfRangeException(nameof(version), version, "Unknown duration convention.")
    };

    private static DateOnly AddHybrid(DateOnly anchor, decimal months)
    {
        var whole = (int)Math.Floor(months);
        var fraction = months - whole;                      // e.g. 0.7
        var withMonths = anchor.AddMonths(whole);            // calendar add, clamps day-of-month overflow
        var days = RoundToInt((double)fraction * MeanMonthDays);
        return withMonths.AddDays(days);
    }

    private static int RoundToInt(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
