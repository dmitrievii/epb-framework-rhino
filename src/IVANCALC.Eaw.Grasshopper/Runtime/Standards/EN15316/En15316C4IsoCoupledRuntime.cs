using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Research coupling: the EXISTING Annex C.4 water/emitter solver provides the
/// maximum feasible ON power at the actual ISO52016 zone air temperature.
/// The same ISO52016 hourly solver recomputes thermal state at bounded power;
/// Picard iteration closes the temperature-dependent C.4 capacity for every
/// time step including warm-up. Strict terminal inlet thermal boundary:
/// generator/storage/distribution dispatch is NOT inferred or executed twice.
/// </summary>
public static class En15316C4IsoCoupledRuntime
{
    public const string Boundary="C4_WATER_TO_ROOM_AT_SOURCED_TERMINAL_INLET; " +
        "STATEFUL_ISO52016_PICARD; NO_GENERATOR_DISPATCH; NO_H505X_POSTING";
    public sealed record Hour(double RoomAirC, double SourceInletC, double ReturnWaterC,
        double EmitterOnPowerKw, double SourceOnPowerLimitKw, double ActualFlowM3PerHour,
        double UpstreamFlowM3PerHour, double AllowedOnFraction,
        double AvailableRoomEnergyKwh, double DeliveredRoomEnergyKwh,
        double ActualOnHours, double WaterExtractedKwh, double FirstLawResidualKwh);
    public sealed record Zone(string ZoneId,IReadOnlyList<Hour> Hours,string Source,
        int InitializationHours,int AnnualHours)
    {
        public double AnnualWaterHeatKwh=>Hours.Skip(InitializationHours).Take(AnnualHours)
            .Sum(x=>x.WaterExtractedKwh);
        public double AnnualDeliveredRoomHeatKwh=>Hours.Skip(InitializationHours).Take(AnnualHours)
            .Sum(x=>x.DeliveredRoomEnergyKwh);
        public double AnnualMaxFirstLawResidualKwh=>Hours.Skip(InitializationHours).Take(AnnualHours)
            .Select(x=>Math.Abs(x.FirstLawResidualKwh)).DefaultIfEmpty().Max();
    }
    public sealed record Coupled(EawIso52016HourlyExecutionResult Run,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> Capacities,
        IReadOnlyList<Zone> WaterZones,int Iterations,double MaxTemperatureResidualC,
        double MaxPowerResidualW,string Boundary);

    private static void Finite(double x,string field)
    {
        if(!double.IsFinite(x))throw new InvalidOperationException("EN2-4C1-HYD-001: nonfinite "+field);
    }
    private static void Validate(EawHourlyC4HydronicBoundary b,int n)
    {
        if(b is null ||string.IsNullOrWhiteSpace(b.ZoneId)||string.IsNullOrWhiteSpace(b.Source)||
            !(b.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
              b.Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
              b.Source.StartsWith("MODEL:",StringComparison.Ordinal)))
            throw new InvalidOperationException("EN2-4C1-HYD-002: source-backed zone required.");
        ArgumentNullException.ThrowIfNull(b.Equipment);
        b.Equipment.Validate();
        // No implicit distribution loss allocation or shared generator limits.
        if(b.Equipment.Network is { Branches.Count:>0 } ||
           b.Equipment.RatedPowerScope!="POWER_PER_ZONE_IDENTICAL")
            throw new InvalidOperationException("EN2-4C1-HYD-003: a separate rated emitter and independently dispatched inlet per zone are mandatory; shared hydraulic networks cannot be inferred.");
        if(b.SourceInletTemperatureC is null || b.SourceAvailableOnPowerKw is null ||
            b.FlowAvailableFraction is null || b.AllowedOnFraction is null ||
            b.SourceInletTemperatureC.Count!=n||b.SourceAvailableOnPowerKw.Count!=n||
            b.FlowAvailableFraction.Count!=n||b.AllowedOnFraction.Count!=n)
            throw new InvalidOperationException("EN2-4C1-HYD-004: source temperature/power/flow/duty arrays must align with all warm-up and annual hours.");
        for(int i=0;i<n;i++)
        {
            Finite(b.SourceInletTemperatureC[i],"water inlet temperature");
            Finite(b.SourceAvailableOnPowerKw[i],"source thermal ON limit");
            Finite(b.FlowAvailableFraction[i],"circulation flow fraction");
            Finite(b.AllowedOnFraction[i],"available ON fraction");
            if(b.SourceAvailableOnPowerKw[i]<0||b.FlowAvailableFraction[i]<0||
               b.FlowAvailableFraction[i]>1||b.AllowedOnFraction[i]<0||b.AllowedOnFraction[i]>1)
                throw new InvalidOperationException("EN2-4C1-HYD-005: invalid source thermal / available flow / operation limits.");
        }
    }

    private static En15316AnnexC4EmitterRuntime.OnStateCapacity OnState(
        EawHourlyC4HydronicBoundary b,int i,double room,double flow)
    {
        var e=b.Equipment;
        return global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(
            room,b.SourceInletTemperatureC[i],e.NominalEmitterPowerKw,
            e.NominalMeanWaterToAirDeltaK,e.NominalWaterDeltaK,e.EmitterExponent,
            e.WaterVolumetricHeatCapacityKwhPerM3K,e.MaximumEmitterFlowTemperatureC,
            e.MixingValvePresent,flow);
    }
    private static En15316AnnexC4EmitterRuntime.OnStateCapacity Available(
        EawHourlyC4HydronicBoundary b,int i,double room)
    {
        var maxFlow=b.FlowAvailableFraction[i];
        var sourceLimit=b.SourceAvailableOnPowerKw[i];
        // Water at or below zone temperature, no heat source, no circulation,
        // or no permitted ON time => physically zero deliverable capacity.
        if(b.SourceInletTemperatureC[i]<=room||sourceLimit==0||maxFlow==0||b.AllowedOnFraction[i]==0)
            return OnState(b,i,room,0);
        var on=OnState(b,i,room,maxFlow);
        if(on.HeatPowerKw<=sourceLimit+1e-8*Math.Max(1,sourceLimit))return on;
        if(!b.FlowModulationPermitted)
            throw new InvalidOperationException("EN2-4C1-HYD-006: declared source ON power cannot sustain fixed emitter water flow; must declare modulation or a feasible inlet boundary: "+b.ZoneId+"/"+i);
        double low=0,high=maxFlow;
        for(int iteration=0;iteration<55;iteration++)
        {
            var mid=(low+high)*.5;
            var trial=OnState(b,i,room,mid);
            if(trial.HeatPowerKw>sourceLimit)high=mid;else low=mid;
        }
        on=OnState(b,i,room,low);
        if(on.HeatPowerKw>sourceLimit+1e-7*Math.Max(1,sourceLimit))
            throw new InvalidOperationException("EN2-4C1-HYD-007: source ON rating exceeded.");
        return on;
    }

    public static Coupled Execute(EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<EawHourlyC4HydronicBoundary> hydronic,
        IReadOnlyList<EawHourlyEmitterCapacitySchedule> otherZoneCapacities,
        IReadOnlyList<EawAdaptiveControlDefinition>? controls=null,
        IReadOnlyList<EawAvfControlDefinition>? avf=null)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(hydronic);
        ArgumentNullException.ThrowIfNull(otherZoneCapacities);
        if(hydronic.Count==0)throw new InvalidOperationException("EN2-4C1-HYD-008: no hydronic zones declared.");
        var inputs=materialization.InputsByZoneId;
        int n=inputs.Values.First().Boundary.Count;
        var byZone=new Dictionary<string,EawHourlyC4HydronicBoundary>(StringComparer.Ordinal);
        foreach(var b in hydronic)
        {
            Validate(b,n);
            if(!inputs.ContainsKey(b.ZoneId)||!byZone.TryAdd(b.ZoneId,b))
                throw new InvalidOperationException("EN2-4C1-HYD-009: hydronic zone must exist and have one owner.");
        }
        var external=new Dictionary<string,EawHourlyEmitterCapacitySchedule>(StringComparer.Ordinal);
        foreach(var c in otherZoneCapacities)
            if(c is null||byZone.ContainsKey(c.ZoneId)||!inputs.ContainsKey(c.ZoneId)||!external.TryAdd(c.ZoneId,c))
                throw new InvalidOperationException("EN2-4C1-HYD-010: hydronic/external capacity overlap or unknown zone.");
        if(byZone.Count+external.Count!=inputs.Count)
            throw new InvalidOperationException("EN2-4C1-HYD-011: all zones must have independently owned terminal capacity.");
        var zoneTemp=byZone.ToDictionary(x=>x.Key,x=>Enumerable.Repeat(
            inputs[x.Key].InitialStateTemperatureCelsius,n).ToArray(),StringComparer.Ordinal);
        var lastCap=byZone.ToDictionary(x=>x.Key,x=>new double[n],StringComparer.Ordinal);
        EawIso52016HourlyExecutionResult? run=null;
        Dictionary<string,EawHourlyEmitterCapacitySchedule>? supplied=null;
        double maxT=double.PositiveInfinity,maxP=double.PositiveInfinity;
        int iterations=0;
        const int maxIterations=24;
        for(int it=1;it<=maxIterations;it++)
        {
            iterations=it;
            supplied=new Dictionary<string,EawHourlyEmitterCapacitySchedule>(external,StringComparer.Ordinal);
            maxP=0;
            foreach(var (id,b) in byZone)
            {
                var h=new double[n];
                for(int i=0;i<n;i++)
                {
                    var on=Available(b,i,zoneTemp[id][i]);
                    h[i]=on.HeatPowerKw*1000d*b.AllowedOnFraction[i];
                    Finite(h[i],"emitter capacity");
                    maxP=Math.Max(maxP,Math.Abs(h[i]-lastCap[id][i]));
                    lastCap[id][i]=h[i];
                }
                supplied.Add(id,new EawHourlyEmitterCapacitySchedule(id,"MODEL:C4:"+b.Source,h,new double[n]));
            }
            run=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,
                "ISO52016-C4-WATER-SOURCE-COUPLED",controls,avf,null,supplied);
            maxT=0;
            foreach(var (id,_) in byZone)
            {
                var actual=run.ThermalBalance.Zones.Single(z=>z.ZoneId==id).Hourly!.AirTemperatureCelsius;
                for(int i=0;i<n;i++)
                {
                    double delta=actual[i]-zoneTemp[id][i];
                    maxT=Math.Max(maxT,Math.Abs(delta));
                    // Damping prevents oscillation around thermostatic switching surfaces.
                    zoneTemp[id][i]+=0.65*delta;
                }
            }
            if(maxT<=0.015 && maxP<=1.0)break;
        }
        if(run is null||supplied is null ||maxT>0.015||maxP>1.0)
            throw new InvalidOperationException($"EN2-4C1-HYD-012: no room/emitter fixed point after {iterations} ISO passes; temperature residual={maxT:R} C; power residual={maxP:R} W.");
        // The actual requested heat is the unconstrained load at the SAME thermal state;
        // physical delivery is the signed output from the thermal solver itself.
        var zoneOutputs=new List<Zone>();
        foreach(var (id,b) in byZone)
        {
            var actual=run.ThermalBalance.Zones.Single(z=>z.ZoneId==id).Hourly!;
            var h=new Hour[n];
            for(int i=0;i<n;i++)
            {
                var water=Available(b,i,actual.AirTemperatureCelsius[i]);
                var delivered=Math.Max(0,actual.SignedLoadWatts[i])/1000d;
                var allowed=b.AllowedOnFraction[i];
                double onHours=water.HeatPowerKw>0?delivered/water.HeatPowerKw:0;
                if(delivered>water.HeatPowerKw*allowed+1.5e-3 ||onHours>allowed+1e-3)
                    throw new InvalidOperationException("EN2-4C1-HYD-013: actual ISO heat exceeds same-state C4 emitter availability: "+id+"/"+i);
                // At the 1 W iterative stopping tolerance, ISO delivery may exceed
                // the exact on-power product by a few millijoules. Physical duty
                // can NEVER exceed its source-authored schedule. The remaining
                // small water/room numerical residual is retained and audited.
                onHours=Math.Min(onHours,allowed);
                double waterEnergy=water.FlowM3PerHour*b.Equipment.WaterVolumetricHeatCapacityKwhPerM3K*
                    Math.Max(0,b.SourceInletTemperatureC[i]>b.Equipment.MaximumEmitterFlowTemperatureC && b.Equipment.MixingValvePresent
                        ? b.Equipment.MaximumEmitterFlowTemperatureC-water.ReturnTemperatureC
                        : b.SourceInletTemperatureC[i]-water.ReturnTemperatureC)*onHours;
                double upstream=water.UpstreamFlowM3PerHour*b.Equipment.WaterVolumetricHeatCapacityKwhPerM3K*
                    Math.Max(0,b.SourceInletTemperatureC[i]-water.ReturnTemperatureC)*onHours;
                if(Math.Abs(upstream-delivered)>2e-3*Math.Max(1,delivered))
                    throw new InvalidOperationException("EN2-4C1-HYD-014: terminal water/room first law fails.");
                h[i]=new Hour(actual.AirTemperatureCelsius[i],b.SourceInletTemperatureC[i],
                    water.ReturnTemperatureC,water.HeatPowerKw,b.SourceAvailableOnPowerKw[i],
                    water.FlowM3PerHour,water.UpstreamFlowM3PerHour,allowed,
                    water.HeatPowerKw*allowed,delivered,onHours,waterEnergy,upstream-delivered);
            }
            zoneOutputs.Add(new Zone(id,Array.AsReadOnly(h),b.Source,
                inputs[id].InitializationHours,inputs[id].AnnualHours));
        }
        return new Coupled(run,supplied,zoneOutputs.AsReadOnly(),iterations,maxT,maxP,Boundary);
    }
}
