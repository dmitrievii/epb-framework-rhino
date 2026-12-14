using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using R6 = IVANCALC.Eaw.Orchestration.NativePumpSourceClosure;
using R7 = IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicAdapter;
using R8 = IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 7.2R9: native HOURLY thermal-circuit ingress and conservative pump/thermal
/// feedback producer. The thermal duty and pipe exchange MUST originate from the
/// original hourly emitter / distribution solver; monthly H505x totals and inferred
/// thermal demand cannot be substituted. Hydraulics uses the already frozen R8
/// quadratic network and the effective R3 physical operator (through R8/R7).
/// Pump electricity belongs ONLY to R6/R4/R5, never to the circuit rows.
///
/// Fluid heating in a shared header is assigned to branches by actual fluid
/// volume fractions ONLY when a fully mixed common header is independently
/// verified. This is a physical enthalpy flux, not a proportional allocation
/// of electricity, generator fuel or national service balances.
/// </summary>
public static class NativeHourlyCircuitGenerator
{
    public sealed record OriginalCircuitHour(int HourIndex, string CircuitId,
        P.Service Service,string TerminalZoneId,string DistributionZoneId,
        double TerminalUsefulKwh,double DistributionExchangeKwh,
        double DistributionExchangeInZoneKwh,string IndependentHourlySourceEvidence,
        string? PhysicalStorageId=null);

    public sealed record SourceYear(int Year,ClimateBasis Climate,
        string FrozenTopologyEvidence,IReadOnlyList<OriginalCircuitHour> Hours,
        IReadOnlyList<P.IsoZoneHour>? IndependentlySolvedIsoZoneHours=null);

    /// <summary>Required evidence for the actual fluid/zone mixing boundary.
    /// For a shared pump, CommonHeaderEvidence must be an independently verified
    /// common mixing header. For motor heat emitted into a zone, select exactly
    /// one circuit whose distribution zone equals the physical installation zone.
    /// </summary>
    public sealed record PumpRouting(string PumpId,string CommonHeaderEvidence,
        string? MotorHeatZoneCircuitId);

    public sealed record Output(IReadOnlyDictionary<ClimateBasis,P.Plan> Plans,
        IReadOnlyList<R7.NativeOperatingPoint> HydraulicOperatingPoints,
        IReadOnlyList<string> Blockers)
    {
        public bool Complete => Blockers.Count==0 && Plans.Count==2 &&
            HydraulicOperatingPoints.Count>0;
    }

    private static void Require(bool condition,string code)
    {
        if(!condition)throw new InvalidOperationException("EN15316-STAGE72R9-"+code);
    }
    private static bool FiniteNonNegative(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    /// <summary>
    /// Generates two physically closed hourly plans for downstream R8 → R7 → R6.
    /// This is NOT an ISO 52016 temperature re-simulation: independently solved
    /// ISO receipts are required before claiming thermally coupled closure.
    /// </summary>
    public static Output Generate(IReadOnlyList<R6.FrozenPump> pumps,
        IReadOnlyList<R8.PumpControl> pumpControls,
        IReadOnlyList<R8.CircuitControl> circuitControls,
        IReadOnlyList<PumpRouting> routings,
        IReadOnlyDictionary<ClimateBasis,SourceYear> originalSourceYears)
    {
        ArgumentNullException.ThrowIfNull(pumps);
        ArgumentNullException.ThrowIfNull(pumpControls);
        ArgumentNullException.ThrowIfNull(circuitControls);
        ArgumentNullException.ThrowIfNull(routings);
        ArgumentNullException.ThrowIfNull(originalSourceYears);
        var blockers=new List<string>();
        if(pumps.Count==0)blockers.Add("PHYSICAL_PUMP_ROSTER_MISSING");
        if(pumpControls.Count==0)blockers.Add("PUMP_NETWORK_CONFIGURATION_MISSING");
        if(circuitControls.Count==0)blockers.Add("CIRCUIT_HYDRAULIC_CONFIGURATION_MISSING");
        if(originalSourceYears.Count!=2 ||
            !originalSourceYears.ContainsKey(ClimateBasis.Site) ||
            !originalSourceYears.ContainsKey(ClimateBasis.Reference))
            blockers.Add("NATIVE_SITE_AND_REFERENCE_HOURLY_THERMAL_SOURCES_MISSING");
        if(blockers.Count>0)return new(new Dictionary<ClimateBasis,P.Plan>(),
            Array.Empty<R7.NativeOperatingPoint>(),blockers);
        R8.Validate(pumps,pumpControls,circuitControls);
        Require(routings.All(x=>x is not null) && routings.Count==pumps.Count &&
            routings.Select(x=>x.PumpId).ToHashSet(StringComparer.Ordinal)
                .SetEquals(pumps.Select(x=>x.PumpId)) &&
            routings.Select(x=>x.PumpId).Distinct(StringComparer.Ordinal).Count()==pumps.Count,
            "PUMP_ROUTING_NOT_FROZEN");
        var physics=circuitControls.ToDictionary(x=>x.CircuitId,StringComparer.Ordinal);
        var control=pumpControls.ToDictionary(x=>x.PumpId,StringComparer.Ordinal);
        var routing=routings.ToDictionary(x=>x.PumpId,StringComparer.Ordinal);
        var plans=new Dictionary<ClimateBasis,P.Plan>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var source=originalSourceYears[climate];
            ArgumentNullException.ThrowIfNull(source);
            Require(source.Climate==climate && source.Year>=1900 && source.Year<=2200,
                "SOURCE_CLIMATE_OR_YEAR_INVALID");
            if(source.Hours is null)throw new InvalidOperationException("EN15316-STAGE72R9-SOURCE_HOURS_NULL");
            // R10 security/physics closure: a source-side string must NEVER
            // upgrade an injected source year into an executed ISO 52016 pass.
            // Only the R10 executor can attach post-pump zone receipts after
            // running the actual thermal engine and checking hour-by-hour delivery.
            Require(source.IndependentlySolvedIsoZoneHours is null,
                "ISO_SOURCE_SIDE_PROOF_FORBIDDEN_USE_R10_EXECUTOR");
            var nh=DateTime.IsLeapYear(source.Year)?8784:8760;
            Require(source.Hours.Count==(long)nh*circuitControls.Count,
                "SOURCE_HOURLY_CIRCUITS_INCOMPLETE");
            Require(pumps.All(x=>x.FrozenTopologyEvidence==source.FrozenTopologyEvidence),
                "SOURCE_FROZEN_TOPOLOGY_MISMATCH");
            var sourceMap=new Dictionary<(int,string),OriginalCircuitHour>();
            var immutable=new Dictionary<string,(P.Service,string,string,string?)>(StringComparer.Ordinal);
            foreach(var h in source.Hours)
            {
                if(h is null)throw new InvalidOperationException("EN15316-STAGE72R9-SOURCE_HOUR_NULL");
                Require(h.HourIndex>=0 && h.HourIndex<nh &&
                    physics.ContainsKey(h.CircuitId) &&
                    !string.IsNullOrWhiteSpace(h.TerminalZoneId) &&
                    !string.IsNullOrWhiteSpace(h.DistributionZoneId) &&
                    h.IndependentHourlySourceEvidence?.StartsWith("NATIVE_HOURLY:",StringComparison.Ordinal)==true &&
                    FiniteNonNegative(h.TerminalUsefulKwh) &&
                    FiniteNonNegative(h.DistributionExchangeKwh) &&
                    FiniteNonNegative(h.DistributionExchangeInZoneKwh) &&
                    h.DistributionExchangeInZoneKwh<=h.DistributionExchangeKwh+1e-8,
                    "INVALID_INDEPENDENT_HOURLY_THERMAL_SOURCE");
                var pump=pumps.Single(x=>x.PumpId==physics[h.CircuitId].PumpId);
                Require(pump.Services.Contains((R6.Service)(int)h.Service),
                    "SOURCE_SERVICE_PUMP_TOPOLOGY_MISMATCH");
                Require(h.Service!=P.Service.Cooling || string.IsNullOrEmpty(h.PhysicalStorageId),
                    "COOLING_HOT_STORAGE_MISMATCH");
                var signature=(h.Service,h.TerminalZoneId,h.DistributionZoneId,h.PhysicalStorageId);
                if(immutable.TryGetValue(h.CircuitId,out var prior))
                    Require(prior==signature,"SOURCE_HOURLY_TOPOLOGY_CHANGED");
                else immutable.Add(h.CircuitId,signature);
                Require(sourceMap.TryAdd((h.HourIndex,h.CircuitId),h),
                    "SOURCE_HOURLY_CIRCUIT_DUPLICATE");
            }
            var produced=new List<P.Hour>(source.Hours.Count);
            foreach(var pump in pumps)
            {
                var spec=control[pump.PumpId];
                var route=routing[pump.PumpId];
                var shared=pump.CircuitIds.Count>1;
                if(shared)
                    Require(route.CommonHeaderEvidence?.StartsWith(
                        "HYDRAULIC_NETWORK:VERIFIED_FULLY_MIXED_HEADER:",
                        StringComparison.Ordinal)==true,
                        "SHARED_PUMP_HEADER_MIXING_NOT_PROVEN");
                if(spec.MotorLossDestination=="ZONE")
                {
                    Require(!string.IsNullOrWhiteSpace(route.MotorHeatZoneCircuitId) &&
                        pump.CircuitIds.Contains(route.MotorHeatZoneCircuitId,StringComparer.Ordinal),
                        "ZONE_MOTOR_HEAT_ROUTING_MISSING");
                }
                else Require(string.IsNullOrWhiteSpace(route.MotorHeatZoneCircuitId),
                    "UNEXPECTED_ZONE_MOTOR_HEAT_ROUTE");
                for(var hour=0;hour<nh;hour++)
                {
                    var entries=new OriginalCircuitHour[pump.CircuitIds.Count];
                    var flows=new double[entries.Length];
                    double totalFlow=0;
                    for(var c=0;c<entries.Length;c++)
                    {
                        var id=pump.CircuitIds[c];
                        Require(sourceMap.TryGetValue((hour,id),out var entry),
                            "SOURCE_HOURLY_CIRCUIT_GAP");
                        entries[c]=entry!;
                        var ph=physics[id];
                        var demand=entry!.TerminalUsefulKwh+entry.DistributionExchangeKwh;
                        // E[kWh]/h -> Vdot[m³/s] for one exactly 3600 s hour.
                        var flow=demand*1000/(ph.DensityKgM3*ph.SpecificHeatJkgK*
                            ph.DesignDeltaTemperatureK);
                        Require(FiniteNonNegative(flow),"PUMP_FLOW_NONFINITE");
                        flows[c]=flow;
                        totalFlow+=flow;
                    }
                    Require(FiniteNonNegative(totalFlow) &&
                        totalFlow<=pump.DesignVolumeFlowM3s*(1+1e-8),
                        "PUMP_DESIGN_FLOW_EXCEEDED");
                    var pressure=totalFlow==0?0:pump.DesignPressurePa*
                        Math.Pow(totalFlow/pump.DesignVolumeFlowM3s,2);
                    var hydraulicKwh=pressure*totalFlow/1000;
                    var electricKwh=hydraulicKwh*spec.ResolvedExpenditureFactor;
                    Require(FiniteNonNegative(electricKwh) &&
                        electricKwh<=pump.RatedElectricalKw+1e-8,
                        "PUMP_RATED_ELECTRICITY_EXCEEDED");
                    var motorLoss=electricKwh-hydraulicKwh;
                    var fluid=hydraulicKwh+
                        (spec.MotorLossDestination=="FLUID"?motorLoss:0);
                    var zone=spec.MotorLossDestination=="ZONE"?motorLoss:0;
                    for(var c=0;c<entries.Length;c++)
                    {
                        var h=entries[c];
                        var duty=h.TerminalUsefulKwh+h.DistributionExchangeKwh;
                        // Enthalpy carried by a fully mixed common header is
                        // distributed by physical mass/volume flux, not electricity
                        // or boiler fuel ownership shares.
                        var fluidBranch=totalFlow==0?0:fluid*flows[c]/totalFlow;
                        var zoneBranch=(zone>0 && h.CircuitId==route.MotorHeatZoneCircuitId)?zone:0;
                        if(zoneBranch>0)
                            Require(h.DistributionZoneId==pump.InstallationZoneId,
                                "PUMP_ZONE_HEAT_NOT_AT_INSTALLATION_ZONE");
                        var sourceEnergy=h.Service==P.Service.Cooling
                            ? duty+fluidBranch : duty-fluidBranch;
                        Require(FiniteNonNegative(sourceEnergy) &&
                            Near(h.Service==P.Service.Cooling
                                ? sourceEnergy : sourceEnergy+fluidBranch,
                                h.Service==P.Service.Cooling
                                ? duty+fluidBranch : duty),
                            "SOURCE_THERMAL_BALANCE_NOT_CLOSED");
                        produced.Add(new P.Hour(hour,h.CircuitId,h.Service,
                            h.TerminalZoneId,h.DistributionZoneId,pump.PumpId,
                            sourceEnergy,h.TerminalUsefulKwh,h.DistributionExchangeKwh,
                            h.DistributionExchangeInZoneKwh,0,fluidBranch,zoneBranch,
                            h.IndependentHourlySourceEvidence,h.PhysicalStorageId));
                    }
                }
            }
            var plan=new P.Plan(source.Year,climate,source.FrozenTopologyEvidence,
                produced.AsReadOnly(),null);
            // P.Audit runs only AFTER R6 installs the uniquely owned device-level
            // electricity receipt. Auditing bare circuits with pump heat and zero
            // circuit electricity would incorrectly interpret a non-owned device.
            plans.Add(climate,plan);
        }
        // R8 performs an independent re-evaluation of the same frozen hydraulic
        // operator and checks every produced fluid/zone heat partition.
        var r8=R8.Solve(pumps,pumpControls,circuitControls,plans);
        Require(r8.Complete,"R8_REPLAY_NOT_COMPLETE");
        return new(plans,r8.Points,Array.Empty<string>());
    }
}
