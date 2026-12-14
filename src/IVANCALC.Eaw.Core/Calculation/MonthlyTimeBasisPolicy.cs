namespace IVANCALC.Eaw.Core.Calculation;

/// <summary>
/// Explicit interpretations of monthly time used by the AT2025 calculation chain. CalendarMonthHours
/// is required for continuous transmission/ventilation heat transfer. UsageDaysTimesDailyUsageHours
/// is required for non-residential occupancy and equipment gains tied to the use profile.
/// </summary>
public enum MonthlyTimeBasisPolicy
{
    UsageDaysTimesDailyUsageHours,
    CalendarMonthHours,
}

/// <summary>Module-specific AT2025 production time-basis decisions.</summary>
public static class At2025MonthlyTimeBasis
{
    /// <summary>Continuous monthly thermal-transfer duration.</summary>
    public const MonthlyTimeBasisPolicy Production = MonthlyTimeBasisPolicy.CalendarMonthHours;

    /// <summary>Non-residential occupancy/equipment duration from B 8110-5 use days and daily hours.</summary>
    public const MonthlyTimeBasisPolicy InternalGainsProduction = MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours;

    public const string InterpretationId = "AT25-X-001";
    public const string InternalGainsInterpretationId = "AT25-X-001-IG";
}
