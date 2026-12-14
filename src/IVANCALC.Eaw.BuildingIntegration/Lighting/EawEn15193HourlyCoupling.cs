using System;
using System.Collections.Generic;
using System.Linq;
using Ivancalc.Epb.En15193;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Explicit source-qualified inputs for the complete PREPARED time axis, including 744 warm-up hours
/// on an annual climate. Each physical lighting circuit has one event in every hour; no unsourced
/// lighting profile, Annex A choice, standby fraction, or heat-retention factor is fabricated.
/// The existing Austrian H5050 ledger remains the only national electricity posting path.
/// Its BelEB amount is supplied by the SINGLE selected H5059 fast-track/benchmark or by
/// a source-qualified EN 15193-1 Method 1 under H5059 §5.1/§5.3.3.
/// These hourly receipts are physical evidence, not a second national posting.
/// </summary>
public sealed record EawEn15193HourlySource(
    IReadOnlyDictionary<string,IReadOnlyList<LightingHourInput>> CircuitHoursByZoneId,
    string SourceId,
    string FinalEnergyOwnership="AT_H5059_EXISTING_LEDGER")
{
    public void Validate(EawIso52016HourlyMaterialization materialization)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        if (CircuitHoursByZoneId is null || string.IsNullOrWhiteSpace(SourceId) ||
            !(SourceId.StartsWith("MODEL:",StringComparison.Ordinal) || SourceId.StartsWith("MEASURED:",StringComparison.Ordinal)) ||
            FinalEnergyOwnership != "AT_H5059_EXISTING_LEDGER")
            throw new InvalidOperationException("WP014-HOLD: source and unique Austrian H5059 energy owner must be explicit");
        var inputs=materialization.InputsByZoneId;
        var n=inputs.Values.First().Boundary.Count;
        if (n<=0)
            throw new InvalidOperationException("WP014-HOLD: no prepared climate hours");
        var active=materialization.ResolvedModel.SystemOwnership.ByZoneId
            .Where(x=>x.Value.LightingSystemAssigned).Select(x=>x.Key).ToHashSet(StringComparer.Ordinal);
        if (active.Count==0 || !CircuitHoursByZoneId.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(active))
            throw new InvalidOperationException("WP014-HOLD: lighting source must cover exactly all installed lighting zones; no mixed native/legacy gain ownership");
        foreach (var (zone,hours) in CircuitHoursByZoneId)
        {
            if (hours is null || hours.Count!=n)
                throw new InvalidOperationException("WP014-HOLD: expected one fully sourced circuit per prepared hour, including warm-up: "+zone);
            for (var i=0;i<n;i++)
            {
                var item=hours[i];
                var input=inputs[zone];
                if(item is null || item.ZoneId!=zone || string.IsNullOrWhiteSpace(item.CircuitId) ||
                   string.IsNullOrWhiteSpace(item.FactorSourceId) ||
                   (!item.FactorSourceId.StartsWith("MODEL:",StringComparison.Ordinal) &&
                    !item.FactorSourceId.StartsWith("MEASURED:",StringComparison.Ordinal)) ||
                   item.IntervalStartUtc.Offset!=TimeSpan.Zero ||
                   item.IntervalStartUtc!=materialization.PreparedWeatherSamples[i].Timestamp.ToUniversalTime() ||
                   Math.Abs(item.TimeStepHours-input.Boundary.DurationSeconds[i]/3600.0)>1e-10)
                    throw new InvalidOperationException($"WP014-HOLD: lighting event misaligned with prepared climate/zone/circuit at {zone}/{i}");
                if (i>0 && !string.Equals(item.CircuitId,hours[0].CircuitId,StringComparison.Ordinal))
                    throw new InvalidOperationException("WP014-HOLD: circuit ownership changes within simulation: "+zone);
                // Perform all numerical/domain guards in the canonical normative port.
                _=EpbLightingBridge.CalculateHours(new[]{item});
            }
        }
    }
}

public static class EawEn15193HourlyFlux
{
    public const string NationalOwner="AT_H5059_EXISTING_LEDGER";
    public const string DynamicQualification="EAW_SIA_RELATIVE_TAUV_RESEARCH_CONTROL_NOT_EN15193_ANNEX_F9";
    public const string LuxQualification="EAW_ISO52016PART3_DESK_LUX_CONTROL_NOT_EN15193_ANNEX_F9";

    /// <summary>Reconcile the accepted within-hour controller state with electrical and thermal receipts.
    /// Standby is unchanged. Only operation electricity changes with the accepted lighting factor.
    /// The legacy ISO internal gain split (40% convective/60% radiant) is required for this branch.</summary>
    public static LightingHourResult AcceptedWithDaylightControl(LightingHourInput source,
        LightingHourResult baseline,double sourceOperationMaxPowerW,double acceptedOperationFraction,
        string qualification=DynamicQualification)
    {
        if(sourceOperationMaxPowerW<=0 || !double.IsFinite(sourceOperationMaxPowerW) ||
           !double.IsFinite(acceptedOperationFraction) || acceptedOperationFraction<0 || acceptedOperationFraction>1 ||
           Math.Abs(source.RadiantHeatFraction-0.60)>1e-12 ||
           source.OperationHeatRetainedInZoneFraction<=0)
            throw new InvalidOperationException("WP014-HOLD: unqualified dynamic lighting control/split, source or actuator");
        var operationKwh=sourceOperationMaxPowerW*acceptedOperationFraction*source.TimeStepHours/1000;
        var retainedWh=1000*(operationKwh*source.OperationHeatRetainedInZoneFraction+
            baseline.StandbyElectricalEnergyKwh*source.StandbyHeatRetainedInZoneFraction);
        var retainedW=retainedWh/source.TimeStepHours;
        return baseline with
        {
            OperationElectricalEnergyKwh=operationKwh,
            TotalElectricalEnergyKwh=operationKwh+baseline.StandbyElectricalEnergyKwh,
            ConvectiveHeatGainW=retainedW*(1-source.RadiantHeatFraction),
            RadiantHeatGainW=retainedW*source.RadiantHeatFraction,
            RetainedThermalEnergyWh=retainedWh,
            MethodId=EpbLightingBridge.HourlyRoute+(qualification==LuxQualification?"+EAW_ACTUAL_DESK_LUX":"+EAW_ACTUAL_TAUV_STATE"),
            FactorQualification=qualification
        };
    }
}
