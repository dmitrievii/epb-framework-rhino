using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Orchestration;

internal static class H5056H5057PeriodCoupling
{
    public static IReadOnlyList<H5057OperatingPeriodSchedule> BuildSchedules(
        EawProject project,
        H5056HeatingPeriodResult periods,
        IUsageProfileService usageProfiles,
        IReadOnlyList<H5057RltDefinition>? definitions = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(periods);
        ArgumentNullException.ThrowIfNull(usageProfiles);

        var diagnostic = definitions?.Where(x => x.DiagnosticEquipmentIndependentHeatingDays).ToArray() ?? Array.Empty<H5057RltDefinition>();
        if (diagnostic.Length != 0 && (diagnostic.Length != 1 || definitions!.Count != 1 || project.UseZones.Count != 1 ||
            diagnostic[0].SystemKind != H5057SystemKind.AirRenewal || diagnostic[0].Conditioning != H5057ConditioningKind.None ||
            diagnostic[0].ResidentialMechanicalNightVentilation != false || diagnostic[0].DailyRltHoursOverride != 24 ||
            diagnostic[0].ResidentialAnnualFanBoundaryConfirmed || project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding))
            throw new InvalidOperationException("EAW-H5057-B12C: isolated residential LE heating-fan diagnostic required.");
        var periodByZone = periods.Zones.ToDictionary(x => x.ZoneId);
        var schedules = new List<H5057OperatingPeriodSchedule>();
        foreach (var zone in project.UseZones)
        {
            var profile = zone.ResolveUsageProfile(usageProfiles);
            var calendar = H5056HeatingPeriodCalculatorCalendar.CalendarDaysAsDouble;
            if (!periodByZone.TryGetValue(zone.Id, out var period))
            {
                schedules.Add(H5057OperatingPeriodSchedule.Unresolved(
                    zone.Id, calendar, profile.MonthlyUsageDays.ToArray(),
                    "H 5056 typed heating-period result is missing; H 5057 period allocation remains fail-closed."));
                continue;
            }

            var dHeiz = period.MonthlyHeatingDays;
            if (diagnostic.Length == 1)
            {
                if (dHeiz is null || period.Months.Count != 12) throw new InvalidOperationException("EAW-H5057-B12C: incomplete upstream period.");
                // H5050-1 Eq.20–27: HWB state excludes recoverable equipment gains.
                // This is a separate fan-only counterfactual, not a modification of H5056 dHeiz.
                var alternativeDays = period.Months.Select(m => EquipmentIndependentHeatingDays(m)).ToArray();
                schedules.Add(new H5057OperatingPeriodSchedule(zone.Id,calendar,profile.MonthlyUsageDays.ToArray(),alternativeDays,true,
                    "B12C validation-only HWB month state, H5050-1 Eq.20–27; fan-only schedule; normative applicability open.").Validate());
                continue;
            }
            var schedule = dHeiz is null
                ? H5057OperatingPeriodSchedule.Unresolved(
                    zone.Id, calendar, profile.MonthlyUsageDays.ToArray(),
                    $"H 5056 period mapping state={period.MappingState}. {period.SourceNote}")
                : new H5057OperatingPeriodSchedule(
                    zone.Id,
                    calendar,
                    profile.MonthlyUsageDays.ToArray(),
                    dHeiz,
                    period.HeatingDaysSourceClosed,
                    $"Typed H 5056 dHeiz hand-off. {period.SourceNote}");
            schedules.Add(schedule.Validate());
        }
        return schedules;
    }

    internal static double EquipmentIndependentHeatingDays(H5056HeatingPeriodMonthResult m)
    {
        double loss=m.HeatTransferHeatingKilowattHours, gain=m.BaseHeatGainsHeatingKilowattHours;
        double a=m.NumericalParameterHeating ?? double.NaN;
        if (!double.IsFinite(loss) || !double.IsFinite(gain) || !double.IsFinite(a) || a<=0 || Math.Abs(loss)<=1e-12 || gain<0)
            throw new InvalidOperationException("EAW-H5057-B12C: invalid independent HWB state.");
        double gamma=gain/loss;
        if ((gamma<=0 && gain>0) || gamma>2) return 0;
        double eta=gamma==1 ? a/(a+1) : gamma<=0 ? 1 : (1-Math.Pow(gamma,a))/(1-Math.Pow(gamma,a+1));
        double demand=loss-eta*gain;
        if (!double.IsFinite(demand)) throw new InvalidOperationException("EAW-H5057-B12C: nonfinite HWB state.");
        return demand>1e-12 ? m.CalendarDays : 0;
    }
}

/// <summary>Shared calendar values without cross-module mutation.</summary>
internal static class H5056HeatingPeriodCalculatorCalendar
{
    public static IReadOnlyList<double> CalendarDaysAsDouble { get; } =
        IVANCALC.Eaw.Normative.At2025.Climate.B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth
            .Select(x => (double)x).ToArray();
}
