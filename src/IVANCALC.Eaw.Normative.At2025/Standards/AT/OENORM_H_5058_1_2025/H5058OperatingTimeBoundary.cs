using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>H5058-1 Table 15 / Eq.30: one operating calendar, distinct from H5057 d-dHeiz.</summary>
public static class H5058OperatingTimeBoundary
{
    public sealed record Receipt(double DailyRltHours, double[] UsageDays, double[] OperatingHours, string Source);

    public static Receipt Resolve(H5058CoolingDefinition definition, ResolvedUsageProfile profile,
        IReadOnlyList<double> calendarDays, H5058Eq1To18MonthlyLedger ledger, H5057ZoneResult? rlt)
    {
        return Resolve(definition,profile,calendarDays,ledger.CoolingPeriodFraction.ToArray(),rlt);
    }

    internal static Receipt Resolve(H5058CoolingDefinition definition, ResolvedUsageProfile profile,
        IReadOnlyList<double> calendarDays, IReadOnlyList<double> fractions,H5057ZoneResult? rlt)
    {
        var daily = profile.DailyRltHours ?? profile.DailyCoolingHours ?? profile.DailyUsageHours;
        var usage = profile.MonthlyUsageDays.ToArray();
        var source = "B8110 usage profile";
        // H5057 nonresidential postbalance materializes the physical runtime, including overrides.
        // Do not mistake residential/default zero arrays for a resolved operating calendar.
        if (rlt is { MonthlyFanReceipts.Count: 12, EffectiveAirVolumeCubicMetres: > 0 } && !rlt.ResidentialAnnualFanCalculated)
        {
            var hours = rlt.DailyRltRuntimeHours;
            if (hours.Count != 12 || rlt.MonthlyUsageDays.Count != 12 || hours.Any(x => !double.IsFinite(x) || x < 0 || x > 24) || hours.Any(x => x != hours[0]))
                throw new ArgumentException("REF9X: H5057 runtime must be a complete constant daily schedule.");
            daily = hours[0]; usage = rlt.MonthlyUsageDays.ToArray(); source = "H5057 physical runtime";
        }
        return Calculate(definition, daily, usage, calendarDays, fractions, source);
    }

    public static Receipt Calculate(H5058CoolingDefinition definition, double daily, IReadOnlyList<double> usage,
        IReadOnlyList<double> calendarDays, IReadOnlyList<double> fractions, string source)
    {
        if (!double.IsFinite(daily) || daily < 0 || daily > 24 || usage.Count != 12 || calendarDays.Count != 12 || fractions.Count != 12)
            throw new ArgumentException("REF9X: invalid operating calendar.");
        var hours = new double[12];
        for (int m=0;m<12;m++)
        {
            if (!double.IsFinite(calendarDays[m]) || calendarDays[m] <= 0 || !double.IsFinite(usage[m]) || usage[m] < 0 || usage[m] > calendarDays[m])
                throw new ArgumentException("REF9X: invalid usage days.");
            var dc = H5058EquationKernel.Eq4CoolingDays(calendarDays[m],fractions[m]);
            hours[m] = definition.CoolingOperatingTimeKind switch
            {
                H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled => H5058EquationKernel.FullyAutomaticCoolingOperatingHours(daily,usage[m],fractions[m]),
                H5058CoolingOperatingTimeKind.SeasonalNightWeekendShutdown => H5058EquationKernel.SeasonalNightWeekendCoolingOperatingHours(calendarDays[m],dc,usage[m],definition.NightSetbackHoursPerDay,definition.WeekendSetbackHoursPerWeek),
                H5058CoolingOperatingTimeKind.SeasonalShutdown => H5058EquationKernel.SeasonalCoolingOperatingHours(dc),
                H5058CoolingOperatingTimeKind.YearRound => H5058EquationKernel.YearRoundMonthlyOperatingHours(calendarDays[m]),
                _ => throw new ArgumentOutOfRangeException(nameof(definition.CoolingOperatingTimeKind))
            };
        }
        return new(daily,usage.ToArray(),hours,source);
    }
}
