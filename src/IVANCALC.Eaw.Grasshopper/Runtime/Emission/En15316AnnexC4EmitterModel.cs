using System;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Emission;

using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;


using Inputs = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime.Inputs;
using Result = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime.Result;
using OnStateCapacity = global::IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime.OnStateCapacity;

/// <summary>
/// EN 15316-1:2017 Annex C.4 — physically reconstructed intermittent-flow (ON/OFF) circuit.
/// ONE executable interpretation: calibrated logarithmic-mean emitter law, mass/enthalpy
/// conservation at the water boundary and bounded operating time. No literal C.47/C.48/C.49
/// equations are executed. Quasi-steady emitter during ON periods: emitter inertia and
/// off-cycle natural convection are outside this model, not presumed to be zero in a building.
/// Source thermal capacity is not inferred; supplied inlet temperature is an upstream boundary.
/// </summary>
public static class En15316AnnexC4EmitterModel
{
    public const string Source = "EN 15316-1:2017 Annex C.4; physical reconstruction, not literal C.47-C.50";
    public const string ModelBoundary = "QUASI_STEADY_ON_OFF_WATER_TO_ROOM; constant on-flow; no emitter inertia, " +
        "pump auxiliary, distribution loss, source capacity or zone feedback inferred";



    private static void Finite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentException($"EN15316-1-C4-INPUT: {name} must be finite.");
    }
    private static void Positive(double value, string name)
    {
        Finite(value,name);
        if (value <= 0) throw new ArgumentOutOfRangeException(name,"Must be positive.");
    }

    /// <summary>
    /// Logarithmic mean temperature difference for a water emitter exchanging heat with
    /// a room at constant temperature. Both end temperatures must be at or above room.
    /// The zero-difference endpoint is the limit (0 K); near-equal values use log1p.
    /// </summary>
    public static double LogMeanWaterToRoomDeltaK(double flowTemperatureC, double returnTemperatureC,
        double indoorTemperatureC)
    {
        Finite(flowTemperatureC,nameof(flowTemperatureC));
        Finite(returnTemperatureC,nameof(returnTemperatureC));
        Finite(indoorTemperatureC,nameof(indoorTemperatureC));
        var high=flowTemperatureC-indoorTemperatureC;
        var low=returnTemperatureC-indoorTemperatureC;
        if (high<0 || low<0 || high<low)
            throw new ArgumentException("EN15316-1-C4: water temperatures must satisfy supply >= return >= room.");
        if(high==0 || low==0) return 0;
        var x=(high-low)/low;
        if(Math.Abs(x)<1e-8) return low*(1+x/2-x*x/12);
        var logarithm=x>1e10 ? Math.Log(high)-Math.Log(low) : Math.Log(1+x);
        return (high-low)/logarithm;
    }

    private static double EmitterPower(double flowC,double returnC, double roomC,
        double ratedPowerKw,double ratedLmtK,double exponent)
    {
        var lmtd=LogMeanWaterToRoomDeltaK(flowC,returnC,roomC);
        return ratedPowerKw*Math.Pow(lmtd/ratedLmtK,exponent);
    }

    /// <summary>Steady ON state solved uniquely from emitter and water energy equations.
    /// Return temperature constrained between room and supply, using bisection.
    /// This does not require a guessed return temperature or guessed heat transfer factor.</summary>
    private static (double powerKw,double returnC) OnState(double emitterFlowC,double roomC,
        double volumetricFlowM3h,double volumetricHeatCapacityKwhM3K,
        double ratedPowerKw,double ratedLmtdK,double exponent)
    {
        if(emitterFlowC<=roomC || volumetricFlowM3h<=0) return (0,emitterFlowC);
        var capacityRate=volumetricFlowM3h*volumetricHeatCapacityKwhM3K; // kW/K
        double lo=roomC,hi=emitterFlowC;
        // At lo, water power is positive and emitter law is zero; at hi water power is zero.
        for(int i=0;i<100;i++)
        {
            var mid=lo+(hi-lo)*0.5;
            var waterPower=capacityRate*(emitterFlowC-mid);
            var emitterPower=EmitterPower(emitterFlowC,mid,roomC,ratedPowerKw,ratedLmtdK,exponent);
            // A deterministic update which leaves the bracket bitwise unchanged is
            // a fixed point of the original loop. All remaining iterations would
            // evaluate the same inputs and produce the same result. Keep the
            // original iteration cap and comparisons, including signed zero.
            if(waterPower>emitterPower)
            {
                if(BitConverter.DoubleToInt64Bits(lo)==BitConverter.DoubleToInt64Bits(mid))break;
                lo=mid;
            }
            else
            {
                if(BitConverter.DoubleToInt64Bits(hi)==BitConverter.DoubleToInt64Bits(mid))break;
                hi=mid;
            }
        }
        var ret=lo+(hi-lo)*0.5;
        return (capacityRate*(emitterFlowC-ret),ret);
    }

    // The outer inverse needs only the predicate, not the inner return temperature.
    // For a finite bounded temperature bracket, its rounded midpoint stays inside it.
    // Water power is nonincreasing in return temperature (positive finite capacity).
    // Once a retained half-bracket proves the strict comparison, every possible
    // final midpoint of the ORIGINAL iteration has the same comparison. No root
    // approximation, changed tolerance or assumption about emitter-law monotonicity.
    // Nonphysical/exotic numeric ranges use the original complete solver.
    private static bool OnPowerBelow(double flowC,double roomC,double volumetricFlowM3h,
        double waterCapacity,double ratedPower,double ratedLmtd,double exponent,double target)
    {
        var capacityRate=volumetricFlowM3h*waterCapacity;
        if(!(flowC>roomC && volumetricFlowM3h>0 && capacityRate>0 &&
            double.IsFinite(capacityRate) && Math.Abs(roomC)<=1000 && Math.Abs(flowC)<=1000 &&
            double.IsFinite(capacityRate*(flowC-roomC)) && ratedLmtd>0 && double.IsFinite(ratedLmtd) &&
            double.IsFinite(target) && target>0))
            return OnState(flowC,roomC,volumetricFlowM3h,waterCapacity,ratedPower,ratedLmtd,exponent).powerKw<target;
        double lo=roomC,hi=flowC;
        for(int i=0;i<100;i++)
        {
            var mid=lo+(hi-lo)*0.5;
            var waterPower=capacityRate*(flowC-mid);
            var emitterPower=EmitterPower(flowC,mid,roomC,ratedPower,ratedLmtd,exponent);
            if(waterPower>emitterPower)
            {
                // The original solver retains [mid, hi].
                if(waterPower<target)return true;
                if(BitConverter.DoubleToInt64Bits(lo)==BitConverter.DoubleToInt64Bits(mid))break;
                lo=mid;
            }
            else
            {
                // The original solver retains [lo, mid]. Equality is NOT below.
                if(waterPower>=target)return false;
                if(BitConverter.DoubleToInt64Bits(hi)==BitConverter.DoubleToInt64Bits(mid))break;
                hi=mid;
            }
        }
        var ret=lo+(hi-lo)*0.5;
        return capacityRate*(flowC-ret)<target;
    }

    /// <summary>Same one-state water/emitter energy solver as Execute(), exposed to the
    /// coupled ISO 52016 capacity runtime. A source peak limit is NOT silently converted
    /// to a reduced flow: the caller must explicitly authorize a modulating flow circuit.</summary>

    public static OnStateCapacity EvaluateOnCapacity(
        double roomC, double sourceFlowC, double nominalPowerKw,
        double nominalMeanWaterToAirDeltaK, double nominalWaterDeltaK,
        double emitterExponent, double waterHeatCapacityKwhM3K,
        double maximumEmitterFlowC, bool mixingValve, double flowFraction=1d)
    {
        using var phase=CoupledHourlyPerformance.Measure("emitter_on_capacity");
        Finite(roomC,nameof(roomC));Finite(sourceFlowC,nameof(sourceFlowC));
        Positive(nominalPowerKw,nameof(nominalPowerKw));
        Positive(nominalMeanWaterToAirDeltaK,nameof(nominalMeanWaterToAirDeltaK));
        Positive(nominalWaterDeltaK,nameof(nominalWaterDeltaK));
        Positive(emitterExponent,nameof(emitterExponent));
        Positive(waterHeatCapacityKwhM3K,nameof(waterHeatCapacityKwhM3K));
        Finite(maximumEmitterFlowC,nameof(maximumEmitterFlowC));
        Finite(flowFraction,nameof(flowFraction));
        if(flowFraction<0 || flowFraction>1 || nominalMeanWaterToAirDeltaK<=nominalWaterDeltaK/2)
            throw new InvalidOperationException("EN15316-1-C4-ON-001: invalid rated water/room state or flow fraction.");
        if(!mixingValve && sourceFlowC>maximumEmitterFlowC+1e-8 && flowFraction>0)
            throw new InvalidOperationException("EN15316-1-C4-ON-002: source exceeds emitter maximum without a declared mixer.");
        double nominalFlow=nominalPowerKw/(waterHeatCapacityKwhM3K*nominalWaterDeltaK);
        double actualFlow=nominalFlow*flowFraction;
        double inlet=mixingValve?Math.Min(sourceFlowC,maximumEmitterFlowC):sourceFlowC;
        if(inlet<=roomC || actualFlow==0)
            return new OnStateCapacity(0,inlet,actualFlow,0,actualFlow,0);
        double ratedLmtd=LogMeanWaterToRoomDeltaK(
            roomC+nominalMeanWaterToAirDeltaK+nominalWaterDeltaK/2,
            roomC+nominalMeanWaterToAirDeltaK-nominalWaterDeltaK/2,roomC);
        var (power,ret)=OnState(inlet,roomC,actualFlow,waterHeatCapacityKwhM3K,
            nominalPowerKw,ratedLmtd,emitterExponent);
        double fraction=mixingValve?(inlet-ret)/(sourceFlowC-ret):1d;
        if(!double.IsFinite(fraction)||fraction<-1e-10||fraction>1+1e-10)
            throw new InvalidOperationException("EN15316-1-C4-ON-003: mixer mass/enthalpy violation.");
        fraction=Math.Clamp(fraction,0,1);
        double upstreamFlow=actualFlow*fraction;
        double upstreamHeat=upstreamFlow*waterHeatCapacityKwhM3K*(sourceFlowC-ret);
        if(Math.Abs(upstreamHeat-power)>1e-8*Math.Max(1,power))
            throw new InvalidOperationException("EN15316-1-C4-ON-004: source/emitter conservation violation.");
        return new OnStateCapacity(power,ret,actualFlow,upstreamFlow,
            actualFlow-upstreamFlow,upstreamHeat-power);
    }

    public static Result Execute(Inputs p)
    {
        using var phase=CoupledHourlyPerformance.Measure("emitter_operating_point");
        ArgumentNullException.ThrowIfNull(p);
        Finite(p.RequiredRoomHeatKwh,nameof(p.RequiredRoomHeatKwh));
        if(p.RequiredRoomHeatKwh<0) throw new ArgumentOutOfRangeException(nameof(p.RequiredRoomHeatKwh));
        Positive(p.StepHours,nameof(p.StepHours));
        Finite(p.AvailableOnHours,nameof(p.AvailableOnHours));
        if(p.AvailableOnHours<0 || p.AvailableOnHours>p.StepHours)
            throw new ArgumentOutOfRangeException(nameof(p.AvailableOnHours));
        Finite(p.IndoorTemperatureC,nameof(p.IndoorTemperatureC));
        Finite(p.SourceFlowTemperatureC,nameof(p.SourceFlowTemperatureC));
        Positive(p.NominalEmitterPowerKw,nameof(p.NominalEmitterPowerKw));
        Positive(p.NominalMeanWaterToAirDeltaK,nameof(p.NominalMeanWaterToAirDeltaK));
        Positive(p.NominalWaterDeltaK,nameof(p.NominalWaterDeltaK));
        Positive(p.EmitterExponent,nameof(p.EmitterExponent));
        Positive(p.WaterVolumetricHeatCapacityKwhPerM3K,nameof(p.WaterVolumetricHeatCapacityKwhPerM3K));
        Finite(p.MaximumEmitterFlowTemperatureC,nameof(p.MaximumEmitterFlowTemperatureC));
        if(p.MaximumEmitterFlowTemperatureC<=p.IndoorTemperatureC)
            throw new ArgumentOutOfRangeException(nameof(p.MaximumEmitterFlowTemperatureC));
        Finite(p.DesiredOnDutyFraction,nameof(p.DesiredOnDutyFraction));
        if(p.DesiredOnDutyFraction<=0 || p.DesiredOnDutyFraction>1)
            throw new ArgumentOutOfRangeException(nameof(p.DesiredOnDutyFraction));
        if(p.NominalMeanWaterToAirDeltaK<=p.NominalWaterDeltaK/2)
            throw new ArgumentException("EN15316-1-C4: nominal return water must remain hotter than room.");
        var room=p.IndoorTemperatureC;
        var nominalFlow=p.NominalEmitterPowerKw/
            (p.WaterVolumetricHeatCapacityKwhPerM3K*p.NominalWaterDeltaK);
        var ratedLmtd=LogMeanWaterToRoomDeltaK(
            room+p.NominalMeanWaterToAirDeltaK+p.NominalWaterDeltaK/2,
            room+p.NominalMeanWaterToAirDeltaK-p.NominalWaterDeltaK/2,room);

        // Required instantaneous output for the authored desired fraction of permitted ON time.
        // Inverse via the SAME physical on-state solver, never through an inconsistent C.47/C.48.
        double? requiredSupply=null;
        if(p.RequiredRoomHeatKwh>0 && p.AvailableOnHours>0)
        {
            var targetPower=p.RequiredRoomHeatKwh/(p.AvailableOnHours*p.DesiredOnDutyFraction);
            var atMaximum=OnState(p.MaximumEmitterFlowTemperatureC,room,nominalFlow,
                p.WaterVolumetricHeatCapacityKwhPerM3K,p.NominalEmitterPowerKw,ratedLmtd,p.EmitterExponent);
            if(targetPower<=atMaximum.powerKw+1e-10*Math.Max(1,atMaximum.powerKw))
            {
                var lo=room;
                var hi=p.MaximumEmitterFlowTemperatureC;
                for(int i=0;i<90;i++)
                {
                    var mid=lo+(hi-lo)/2;
                    if(OnPowerBelow(mid,room,nominalFlow,p.WaterVolumetricHeatCapacityKwhPerM3K,
                        p.NominalEmitterPowerKw,ratedLmtd,p.EmitterExponent,targetPower))
                    {
                        if(BitConverter.DoubleToInt64Bits(lo)==BitConverter.DoubleToInt64Bits(mid))break;
                        lo=mid;
                    }
                    else
                    {
                        if(BitConverter.DoubleToInt64Bits(hi)==BitConverter.DoubleToInt64Bits(mid))break;
                        hi=mid;
                    }
                }
                requiredSupply=(lo+hi)/2;
            }
        }

        if(p.RequiredRoomHeatKwh==0 || p.AvailableOnHours==0 || p.SourceFlowTemperatureC<=room)
            return new Result(nominalFlow,ratedLmtd,requiredSupply,
                p.SourceFlowTemperatureC,p.SourceFlowTemperatureC,0,0,0,0,
                p.RequiredRoomHeatKwh==0?0:null,0,0,0,p.RequiredRoomHeatKwh,
                0,0,0,0,p.RequiredRoomHeatKwh==0?"OFF_NO_DEMAND":
                    p.AvailableOnHours==0?"UNMET_CONTROL_DISABLED":"UNMET_SOURCE_NOT_ABOVE_ROOM",ModelBoundary);

        if(!p.MixingValvePresent && p.SourceFlowTemperatureC>p.MaximumEmitterFlowTemperatureC+1e-8)
            throw new InvalidOperationException("EN15316-1-C4: source hotter than emitter limit without mixing; cannot operate safely.");

        // With a mixing valve the controller reduces emitter inlet to the required target
        // (or maximum safe emitter temperature when the target is beyond rating).
        var emitterFlow=p.MixingValvePresent
            ? Math.Min(p.SourceFlowTemperatureC, requiredSupply??p.MaximumEmitterFlowTemperatureC)
            : p.SourceFlowTemperatureC;
        emitterFlow=Math.Min(emitterFlow,p.MaximumEmitterFlowTemperatureC);
        var (powerKw,returnC)=OnState(emitterFlow,room,nominalFlow,
            p.WaterVolumetricHeatCapacityKwhPerM3K,p.NominalEmitterPowerKw,ratedLmtd,p.EmitterExponent);
        if(!double.IsFinite(powerKw) || powerKw<0)throw new InvalidOperationException("EN15316-1-C4: invalid emitter power.");
        var tReq=powerKw>0?p.RequiredRoomHeatKwh/powerKw:double.PositiveInfinity;
        var onHours=Math.Min(tReq,p.AvailableOnHours);
        var delivered=Math.Min(p.RequiredRoomHeatKwh,powerKw*onHours);
        var unmet=Math.Max(0,p.RequiredRoomHeatKwh-delivered);
        // Physical mixing: f_hot*(T_source-T_return) = (T_emitter_flow-T_return).
        // The remaining emitter circuit water recirculates from its own return.
        var mixFraction=p.MixingValvePresent
            ? (emitterFlow-returnC)/(p.SourceFlowTemperatureC-returnC)
            : 1d;
        if(!double.IsFinite(mixFraction) || mixFraction<-1e-10 || mixFraction>1+1e-10)
            throw new InvalidOperationException("EN15316-1-C4: mixing violates enthalpy or mass conservation.");
        mixFraction=Math.Clamp(mixFraction,0,1);
        var upstreamFlow=nominalFlow*mixFraction;
        var recirculated=nominalFlow-upstreamFlow;
        var waterHeat=nominalFlow*p.WaterVolumetricHeatCapacityKwhPerM3K*(emitterFlow-returnC)*onHours;
        var upstreamHeat=upstreamFlow*p.WaterVolumetricHeatCapacityKwhPerM3K*
            (p.SourceFlowTemperatureC-returnC)*onHours;
        var residual=upstreamHeat-delivered;
        if(Math.Abs(residual)>1e-8*Math.Max(1,delivered))
            throw new InvalidOperationException("EN15316-1-C4: upstream energy does not match delivered heat.");
        var duty=onHours/p.StepHours;
        var onRelative=powerKw/p.NominalEmitterPowerKw;
        var meanRelative=onRelative*duty;
        return new Result(nominalFlow,ratedLmtd,requiredSupply,emitterFlow,returnC,powerKw,powerKw,
            upstreamFlow,recirculated,tReq,onHours,delivered,waterHeat,unmet,duty,onRelative,
            meanRelative,residual,unmet>1e-8*Math.Max(1,p.RequiredRoomHeatKwh)?
            "UNMET_SOURCE_OR_EMITTER_LIMIT":"DELIVERED_QUASI_STEADY",ModelBoundary);
    }
}
