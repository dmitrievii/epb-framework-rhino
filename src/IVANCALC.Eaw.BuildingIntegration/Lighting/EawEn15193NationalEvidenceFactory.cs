using System;
using System.Collections.Generic;
using System.Linq;
using Ivancalc.Epb.En15193;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>Source references for full EN 15193-1 Method 1; not a boolean "compliant" flag.</summary>
public sealed record EawEn15193NationalMethodSources(
    string AnnualCalculationSourceId,
    string NationalChoiceSourceId,
    string DaylightSourceId,
    string OccupancyControlSourceId,
    string StandbySourceId,
    string CalendarSourceId);

/// <summary>
/// FREEZES real 8760 hourly native Method-1 electricity receipts for a single H5050 BelEB posting.
/// The EN15193 useful-floor-area LENI and Austrian BGF BelEB remain distinct. This factory
/// does not qualify original geometry or missing national Annex A choices: those source
/// documents must be independently verified and identified by the caller.
/// </summary>
public static class EawEn15193NationalEvidenceFactory
{
    public static H5059DetailedEn15193Evidence FreezeMethod1(
        ZoneId zoneId, IReadOnlyList<LightingHourResult> sourceHours,
        double enUsefulFloorAreaM2,double austrianGrossFloorAreaM2,
        EawEn15193NationalMethodSources sources,
        IReadOnlyDictionary<DateTimeOffset,int> sourceVerifiedMonthByUtcHour,
        LightingMethodEligibility methodEligibility,
        SoftwareEvidenceGate qualityEvidence)
    {
        ArgumentNullException.ThrowIfNull(sourceHours);
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(sourceVerifiedMonthByUtcHour);
        ArgumentNullException.ThrowIfNull(methodEligibility);
        ArgumentNullException.ThrowIfNull(qualityEvidence);
        if (!methodEligibility.EligibilityConfirmed || !methodEligibility.SelectionIsExplicit ||
            methodEligibility.Method!="method1" || !qualityEvidence.Pass ||
            qualityEvidence.Method!="method1" || qualityEvidence.CertificationClaim ||
            qualityEvidence.MissingEvidence.Count!=0)
            throw new InvalidOperationException("EAW-H5059-EN15193-QUALITY: EN15193 native Method-1 eligibility and source-qualified software quality evidence are both required (not certification).");
        if (!double.IsFinite(enUsefulFloorAreaM2) || enUsefulFloorAreaM2<=0 ||
            !double.IsFinite(austrianGrossFloorAreaM2) || austrianGrossFloorAreaM2<=0)
            throw new InvalidOperationException("EAW-H5059-EN15193-AREA: Useful floor area and national BGF must be positive and separately sourced.");
        var ids=new[]{sources.AnnualCalculationSourceId,sources.NationalChoiceSourceId,
            sources.DaylightSourceId,sources.OccupancyControlSourceId,
            sources.StandbySourceId,sources.CalendarSourceId};
        if(ids.Any(string.IsNullOrWhiteSpace) || ids.Any(x=>!(x.StartsWith("MODEL:",StringComparison.Ordinal)||
            x.StartsWith("NORM:",StringComparison.Ordinal))) ||
            ids.Any(x=>x.Contains("RESEARCH",StringComparison.OrdinalIgnoreCase) ||
                       x.Contains("UNVERIFIED",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("EAW-H5059-EN15193-SOURCE: National/Annex/daylight/control/standby/calendar source identities are required; research-only controllers are excluded.");
        if(sourceHours.Count==0 || sourceHours.Any(x=>
            x.ZoneId!=zoneId.Value ||
            x.MethodId!=EpbLightingBridge.HourlyRoute ||
            x.StandardId!=EpbLightingBridge.StandardId ||
            x.FactorQualification!="EXPLICIT_FACTORS_WITH_SOURCE_PROVENANCE" ||
            string.IsNullOrWhiteSpace(x.CircuitId) ||
            string.IsNullOrWhiteSpace(x.FactorSourceId) ||
            !(x.FactorSourceId.StartsWith("MODEL:",StringComparison.Ordinal) ||
              x.FactorSourceId.StartsWith("NORM:",StringComparison.Ordinal)) ||
            x.FactorSourceId.Contains("RESEARCH",StringComparison.OrdinalIgnoreCase) ||
            !double.IsFinite(x.TotalElectricalEnergyKwh) || x.TotalElectricalEnergyKwh<0 ||
            !double.IsFinite(x.OperationElectricalEnergyKwh) || x.OperationElectricalEnergyKwh<0 ||
            !double.IsFinite(x.StandbyElectricalEnergyKwh) || x.StandbyElectricalEnergyKwh<0 ||
            Math.Abs(x.TotalElectricalEnergyKwh-x.OperationElectricalEnergyKwh-x.StandbyElectricalEnergyKwh)>1e-9))
            throw new InvalidOperationException("EAW-H5059-EN15193-METHOD: Non-Method-1, cross-zone, research, or inconsistent physical electricity receipts cannot become national BelEB.");
        var duplicateCircuitHours=sourceHours.GroupBy(x=>(x.CircuitId,x.IntervalStartUtc))
            .Any(group=>group.Count()!=1);
        var circuitIds=sourceHours.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).ToArray();
        var calendarHours=sourceHours.GroupBy(x=>x.IntervalStartUtc).ToArray();
        if(duplicateCircuitHours || circuitIds.Length==0 ||
           calendarHours.Any(group=>group.Count()!=circuitIds.Length ||
               group.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()!=circuitIds.Length))
            throw new InvalidOperationException("EAW-H5059-EN15193-CIRCUIT: Every frozen circuit must appear exactly once in each of the annual hours.");
        var totals=EpbLightingBridge.AggregateSequentialHours(sourceHours,enUsefulFloorAreaM2);
        var hourSet=sourceHours.Select(x=>x.IntervalStartUtc).ToHashSet();
        if(sourceVerifiedMonthByUtcHour.Count!=8760 ||
            !sourceVerifiedMonthByUtcHour.Keys.ToHashSet().SetEquals(hourSet) ||
            sourceVerifiedMonthByUtcHour.Values.Any(m=>m<1 || m>12) ||
            Enumerable.Range(1,12).Any(m=>!sourceVerifiedMonthByUtcHour.Values.Contains(m)))
            throw new InvalidOperationException("EAW-H5059-EN15193-CALENDAR: Exact 8760 UTC-to-source-calendar month mappings are required; UTC month must not be silently used as building-local month.");
        var months=Enumerable.Range(1,12).Select(month=>sourceHours
            .Where(x=>sourceVerifiedMonthByUtcHour[x.IntervalStartUtc]==month)
            .Sum(x=>x.TotalElectricalEnergyKwh)).ToArray();
        return new H5059DetailedEn15193Evidence(totals.TotalElectricalEnergyKwh,
            enUsefulFloorAreaM2,totals.LeniKwhM2Year,austrianGrossFloorAreaM2,
            8760,EpbLightingBridge.HourlyRoute,sources.AnnualCalculationSourceId,
            sources.NationalChoiceSourceId,sources.DaylightSourceId,sources.OccupancyControlSourceId,
            sources.StandbySourceId,sources.CalendarSourceId,new MonthlyValues<EnergyKWh>(months),
            methodEligibility.EligibilityConfirmed,qualityEvidence.Pass);
    }
}
