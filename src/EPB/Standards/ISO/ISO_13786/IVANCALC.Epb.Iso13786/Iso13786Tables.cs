namespace IVANCALC.Epb.Iso13786;

public static class Iso13786Tables
{
    public const double OneHourSeconds = 3_600.0;
    public const double OneDaySeconds = 86_400.0;
    public const double OneWeekSeconds = 604_800.0;
    public const double OneYearSeconds = 31_536_000.0;

    /// <summary>Normative Annex C Table C.1 exact values. No interpolation or extrapolation.</summary>
    public static double TableC1MaximumEffectiveThicknessMetres(double periodSeconds)
    {
        if (Nearly(periodSeconds, OneHourSeconds)) return 0.020;
        if (Nearly(periodSeconds, OneDaySeconds)) return 0.100;
        if (Nearly(periodSeconds, OneWeekSeconds)) return 0.250;
        throw new KeyNotFoundException("ISO 13786 Table C.1 contains exact default maximum effective thicknesses only for 1 hour, 1 day and 1 week. Use Formula (C.3) only under an explicit method/profile choice for other periods.");
    }

    public static IReadOnlyDictionary<string, double> PracticalPeriodsSeconds { get; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
    {
        ["ONE_HOUR"] = OneHourSeconds,
        ["ONE_DAY"] = OneDaySeconds,
        ["ONE_WEEK"] = OneWeekSeconds,
        ["ONE_YEAR"] = OneYearSeconds,
    };

    private static bool Nearly(double a, double b) => Math.Abs(a - b) <= Math.Max(1e-9, Math.Abs(b) * 1e-12);
}
