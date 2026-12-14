using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Hydronics;

using IVANCALC.Eaw.Grasshopper.Runtime;


using Hour = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316SharedHydraulicsRuntime.Hour;

/// <summary>Physical (not normative EN 15316-3) steady pressure/volume flow closure
/// of parallel branches and one fixed-speed pump. No pump affinity-law scaling,
/// changing valves, thermal pump-heat recovery, network transient or DHW coupling.
/// All pressure units kPa, all volume flows m3/h, electrical powers W.</summary>
public static class FixedSpeedParallelHydronicNetworkSolver
{
    public const string Boundary="RESEARCH_FIXED_SPEED_QUADRATIC_PUMP_PARALLEL_NETWORK; " +
        "ELECTRICITY_DISTRIBUTION_ONLY; PUMP_HEAT_NOT_COUPLED_TO_WATER; NO_H505X_POSTING";


    public static Hour Solve(EawHydraulicNetwork network,
        IReadOnlyDictionary<string,double> zoneRequestKwh,
        IReadOnlyDictionary<string,EawHourlyC4HydronicBoundary> emitters,
        int i,int n,double hours=1d)
    {
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(zoneRequestKwh);
        ArgumentNullException.ThrowIfNull(emitters);
        network.Validate(emitters.Keys.ToArray(),n);
        if(i<0||i>=n||!double.IsFinite(hours)||hours<=0||
           !zoneRequestKwh.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(emitters.Keys)||
           zoneRequestKwh.Values.Any(x=>!double.IsFinite(x)||x<0))
            throw new InvalidOperationException("EN2-4C3-002: aligned nonnegative load and emitter zone inventory required.");
        var flows=emitters.Keys.ToDictionary(k=>k,k=>0d,StringComparer.Ordinal);
        var active=network.Branches.Where(b=>zoneRequestKwh[b.ZoneId]>1e-12).ToArray();
        // Explicit demand-switched controller: no arbitrary pump duty with closed valves.
        if(active.Length==0)return new Hour(i,0,0,0,0,0,0,0,0,flows,0,0);
        var duty=network.PumpAvailableDutyByHour[i];
        if(duty<=0)throw new InvalidOperationException("EN2-4C3-003: demand exists but frozen pump is unavailable.");
        foreach(var branch in active)
        {
            var b=emitters[branch.ZoneId];
            if(b.FlowModulationPermitted && !network.ThreeWayConstantFlowBypass)
                throw new InvalidOperationException("EN2-4C3-004: modulating emission requires an explicitly declared constant-flow three-way bypass.");
            if(b.Equipment.MixingValvePresent)
                throw new InvalidOperationException("EN2-4C3-009: mixed emitter hydraulics need a separate primary/secondary pressure network.");
            if(b.AllowedOnFraction[i]>duty+1e-9)
                throw new InvalidOperationException("EN2-4C3-005: emitter duty exceeds available pump duty.");
        }
        // Sum branch conductances under the common parallel pressure drop.
        var g=active.Sum(b=>1d/Math.Sqrt(b.PipeResistanceKpaPerM3hSquared+b.BalancingValveResistanceKpaPerM3hSquared));
        var parallelHead=network.ShutoffHeadKpa/(1+(network.PumpCurveKpaPerM3hSquared+
            network.CommonPipeResistanceKpaPerM3hSquared)*g*g);
        var root=Math.Sqrt(parallelHead);
        foreach(var b in active)
            flows[b.ZoneId]=root/Math.Sqrt(b.PipeResistanceKpaPerM3hSquared+b.BalancingValveResistanceKpaPerM3hSquared);
        var flow=flows.Values.Sum();
        var head=network.ShutoffHeadKpa-network.PumpCurveKpaPerM3hSquared*flow*flow;
        var trunk=network.CommonPipeResistanceKpaPerM3hSquared*flow*flow;
        var pResidual=Math.Abs(head-trunk-parallelHead);
        var mResidual=Math.Abs(flow-active.Sum(b=>flows[b.ZoneId]));
        if(!(double.IsFinite(flow)&&flow>0&&double.IsFinite(head)&&head>0&&
             pResidual<1e-8*Math.Max(1,head)&&mResidual<1e-9))
            throw new InvalidOperationException("EN2-4C3-006: pump/branch pressure and flow balance failed.");
        foreach(var b in active)
        {
            var e=emitters[b.ZoneId].Equipment;
            var nominal=e.NominalEmitterPowerKw/(e.WaterVolumetricHeatCapacityKwhPerM3K*e.NominalWaterDeltaK);
            if(flows[b.ZoneId]>nominal*(1+1e-9) ||
               flows[b.ZoneId]>nominal*emitters[b.ZoneId].FlowAvailableFraction[i]*(1+1e-9))
                throw new InvalidOperationException("EN2-4C3-007: pump working point exceeds frozen terminal flow ceiling; do not silently throttle without a revised resistance graph.");
        }
        // 1 kPa*m3/h = (1000 Pa * 1/3600 m3/s) = 0.277777... W.
        var hydraulic=head*flow/3.6;
        var electrical=hydraulic/network.WireToWaterEfficiency;
        var kwh=electrical*duty*hours/1000;
        if(!double.IsFinite(kwh)||kwh<0)
            throw new InvalidOperationException("EN2-4C3-008: pump electrical energy overflow.");
        return new Hour(i,flow,trunk,head,parallelHead,hydraulic,electrical,duty,kwh,
            flows,pResidual,mResidual);
    }
}
