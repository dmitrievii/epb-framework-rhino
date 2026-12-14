using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Frozen DESIGN-POINT quadratic resistance, not an EN 15316-3 default.
/// DeltaP[kPa] = R[kPa/(m3/h)^2] * flow[m3/h]^2. All parallel branches
/// are identified by the exact ZoneId of their C.4 emitter.</summary>
public sealed record EawHydraulicBranch(string ZoneId,
    double PipeResistanceKpaPerM3hSquared,
    double BalancingValveResistanceKpaPerM3hSquared,
    string Source);

/// <summary>Demand-switched fixed-speed centrifugal pump + parallel branches.
/// Frozen in Zone Manager. No implicit constant-pressure or VFD controller.
/// Efficiency is wire-to-water and is explicit sourced device data.
/// Thermal fractions are optional source-confirmed audit data; they do NOT
/// automatically modify thermal loads or post electricity a second time.</summary>
/// <summary>Source-confirmed physical partition of shared pump ELECTRICAL input.
/// Pump hydraulic work must enter circuit water. Reporting-only until the
/// coupled water/zone thermal solver explicitly accepts those heat sources.</summary>
public sealed record EawPumpThermalPartition(double HeatToWaterFraction,
    double HeatToConditionedZoneFraction,double HeatToExternalFraction,string Source)
{
    /// <summary>Required when pump heat enters a conditioned space in Stage 5B.</summary>
    public string? ConditionedZoneId { get; init; }
    /// <summary>Required physical fraction of the conditioned pump heat to air.
    /// The balance is radiative heat; not copied from occupancy gain assumptions.</summary>
    public double? ConditionedZoneConvectiveFraction { get; init; }
    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(Source)||
           !(Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
             Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
             Source.StartsWith("MODEL:",StringComparison.Ordinal))||
           !double.IsFinite(HeatToWaterFraction)||!double.IsFinite(HeatToConditionedZoneFraction)||
           !double.IsFinite(HeatToExternalFraction)||HeatToWaterFraction<0||
           HeatToConditionedZoneFraction<0||HeatToExternalFraction<0||
           Math.Abs(HeatToWaterFraction+HeatToConditionedZoneFraction+HeatToExternalFraction-1)>1e-9)
            throw new InvalidOperationException("EN3-PHYS-019: sourced pump thermal partition must sum to unity");
    }
}

public sealed record EawHydraulicNetwork(
    string PumpDeviceId,
    double ShutoffHeadKpa,
    double PumpCurveKpaPerM3hSquared,
    double CommonPipeResistanceKpaPerM3hSquared,
    double WireToWaterEfficiency,
    bool ThreeWayConstantFlowBypass,
    IReadOnlyList<EawHydraulicBranch> Branches,
    IReadOnlyList<double> PumpAvailableDutyByHour,
    string Source)
{
    public EawPumpThermalPartition? ThermalPartition { get; init; }
    public const string Owner="DISTRIBUTION";
    public const string Control="DEMAND_SWITCHED_FIXED_SPEED_PARALLEL_VALVES";
    public void Validate(IReadOnlyCollection<string> zones, int stepCount)
    {
        ThermalPartition?.Validate();
        if(string.IsNullOrWhiteSpace(PumpDeviceId)||string.IsNullOrWhiteSpace(Source)||
           !(Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
             Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
             Source.StartsWith("MODEL:",StringComparison.Ordinal)) ||
           !double.IsFinite(ShutoffHeadKpa)||ShutoffHeadKpa<=0||
           !double.IsFinite(PumpCurveKpaPerM3hSquared)||PumpCurveKpaPerM3hSquared<0||
           !double.IsFinite(CommonPipeResistanceKpaPerM3hSquared)||CommonPipeResistanceKpaPerM3hSquared<0||
           !double.IsFinite(WireToWaterEfficiency)||WireToWaterEfficiency<=0||WireToWaterEfficiency>1||
           Branches is null||Branches.Count==0||
           Branches.Any(b=>b is null||string.IsNullOrWhiteSpace(b.ZoneId)||
             string.IsNullOrWhiteSpace(b.Source)||
             !(b.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
               b.Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
               b.Source.StartsWith("MODEL:",StringComparison.Ordinal))||
             !double.IsFinite(b.PipeResistanceKpaPerM3hSquared)||b.PipeResistanceKpaPerM3hSquared<0||
             !double.IsFinite(b.BalancingValveResistanceKpaPerM3hSquared)||b.BalancingValveResistanceKpaPerM3hSquared<0||
             b.PipeResistanceKpaPerM3hSquared+b.BalancingValveResistanceKpaPerM3hSquared<=0)||
           !Branches.Select(b=>b.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(zones)||
           Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()!=Branches.Count||
           PumpAvailableDutyByHour is null||PumpAvailableDutyByHour.Count!=stepCount||
           PumpAvailableDutyByHour.Any(x=>!double.IsFinite(x)||x<0||x>1))
            throw new InvalidOperationException("EN2-4C3-001: incomplete sourced pump curve, unique positive-resistance branches, efficient pump and aligned operating schedule required.");
    }
}
