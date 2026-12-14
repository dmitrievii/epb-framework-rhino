using System;
using System.Linq;

using IVANCALC.Eaw.Grasshopper.Runtime;
using InnerTank = global::IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime.InnerTank;
using Definition = global::IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime.Definition;
using State = global::IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime.State;
using Request = global::IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime.Request;
using StepResult = global::IVANCALC.Eaw.Grasshopper.Runtime.TankInTankRuntime.StepResult;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage;

/// <summary>
/// Research tank-in-tank: an outer HEATING-water buffer and a distinct inner POTABLE-water tank.
/// No mass crosses their wall.  Thermal coupling uses exact two-capacitance conductance solution.
/// The drinking-water replacement is an explicitly selected perfectly mixed CSTR model:
/// T_out=T_cold+(T_in-T_cold)*exp(-V_draw/V_inner). This is NOT a stratified DHW claim.
/// All equipment properties and each hourly potable draw must be supplied; no normative defaults.
/// </summary>
public static class TankInTankPhysicalModel
{






    public const string Boundary="REPAIR94_RESEARCH_TANK_IN_TANK; TWO_SEPARATE WATER MASSES; " +
        "EXACT TWO-BODY WALL TRANSFER; HOMOGENEOUS_DHW_CONTINUOUS_MIXING; " +
        "EXPLICIT_DHW_LITRES_AND_COLD_T; NO STRATIFICATION, THERMOSTATIC MIXER, EXTERNAL DHW DISTRIBUTION, " +
        "LEGIONELLA_CONTROL OR ZONE_THERMAL_FEEDBACK; NOT CERTIFIED EN15316-5 OR H5056";

    private static double TransferWall(Definition d,ref double outer,ref double potable,double duration)
    {
        var co=d.Outer.CapacityKwhPerKelvin;
        var ci=d.Inner.CapacityKwhPerKelvin;
        var harmonic=co*ci/(co+ci);
        // Exact solution of coupled ODEs C1*dT1/dt=-UA*(T1-T2), C2*dT2/dt=+UA*(T1-T2).
        var transfer=harmonic*(outer-potable)*(1-Math.Exp(-d.Inner.WallUaWattsPerKelvin/1000.0*duration/harmonic));
        outer-=transfer/co;
        potable+=transfer/ci;
        return transfer; // signed transfer to potable; no heat creation
    }
    private static double AmbientHalf(Definition d,ref double outer,double dt)
    {
        var start=outer;
        var cap=d.Outer.CapacityKwhPerKelvin;
        outer=d.Outer.AmbientTemperatureCelsius+
              (start-d.Outer.AmbientTemperatureCelsius)*Math.Exp(-d.Outer.StandbyUaWattsPerKelvin/1000.0*dt/cap);
        return cap*(start-outer); // signed: positive loss; negative heat gain
    }

    /// <summary>Compute the EXACT same pre-charge half-step used in Step so generator energy
    /// is requested only when tank volume can physically accept it.</summary>
    public static (double PreChargeOuterCelsius,double ChargeCapacityKwh) PreCharge(Definition d,State previous,double hours)
    {
        d.Validate();ValidateState(previous);
        if(!double.IsFinite(hours)||hours<=0)
            throw new ArgumentException("REPAIR94-TIT-003: invalid duration.");
        var outer=previous.OuterCelsius;
        var potable=previous.PotableCelsius;
        AmbientHalf(d,ref outer,hours/2);
        TransferWall(d,ref outer,ref potable,hours/2);
        var target=Math.Min(d.Outer.MaximumTemperatureCelsius,Math.Min(d.ChargeTargetCelsius,d.GeneratorSupplyCelsius));
        var maximum=Math.Max(0,d.Outer.CapacityKwhPerKelvin*(target-outer));
        return (outer,Math.Min(maximum,d.Outer.MaximumChargePowerKilowatts*hours));
    }
    private static void ValidateState(State state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(!double.IsFinite(state.OuterCelsius)||!double.IsFinite(state.PotableCelsius))
            throw new ArgumentException("REPAIR94-TIT-004: invalid thermal state.");
    }
    public static StepResult Step(Definition d,State previous,Request request)
    {
        d.Validate();ValidateState(previous);ArgumentNullException.ThrowIfNull(request);
        var values=new[]{request.DurationHours,request.AvailableGeneratorHeatKwh,
            request.HeatingCircuitHeatRequestKwh,request.HeatingMinimumSupplyCelsius,
            request.PotableWithdrawnLitres,request.ColdInletCelsius,request.MinimumDhwOutletCelsius};
        if(values.Any(x=>!double.IsFinite(x))||request.DurationHours<=0||request.AvailableGeneratorHeatKwh<0||
           request.HeatingCircuitHeatRequestKwh<0||request.PotableWithdrawnLitres<0||
           request.MinimumDhwOutletCelsius<=request.ColdInletCelsius)
            throw new ArgumentException("REPAIR94-TIT-005: invalid hourly demand, inlet, delivery or duration.");

        var outer=previous.OuterCelsius;var potable=previous.PotableCelsius;
        var cap=d.Outer.CapacityKwhPerKelvin;var innerCap=d.Inner.CapacityKwhPerKelvin;
        double ambient=AmbientHalf(d,ref outer,request.DurationHours/2);
        var transfer=TransferWall(d,ref outer,ref potable,request.DurationHours/2);
        var preTarget=Math.Min(d.Outer.MaximumTemperatureCelsius,
            Math.Min(d.ChargeTargetCelsius,d.GeneratorSupplyCelsius));
        var chargeLimit=Math.Min(d.Outer.MaximumChargePowerKilowatts*request.DurationHours,
            Math.Max(0,cap*(preTarget-outer)));
        var charged=Math.Min(chargeLimit,request.AvailableGeneratorHeatKwh);
        outer+=charged/cap;
        // Outer tank alone supplies space heating; potable inventory never serves heating directly.
        var accessible=Math.Max(0,cap*(outer-Math.Max(d.Outer.MinimumTemperatureCelsius,request.HeatingMinimumSupplyCelsius)));
        var heating=Math.Min(request.HeatingCircuitHeatRequestKwh,
            Math.Min(d.Outer.MaximumDischargePowerKilowatts*request.DurationHours,accessible));
        outer-=heating/cap;

        // Exact constant-volume, well-mixed potable withdrawal with equal cold makeup.
        // Reference energy is defined relative to the inlet temperature, so cold makeup energy
        // is not falsely treated as useful heat supplied by the generator.
        var t0=potable;
        var fraction=request.PotableWithdrawnLitres/d.Inner.VolumeLitres;
        var tEnd=request.ColdInletCelsius+(t0-request.ColdInletCelsius)*Math.Exp(-fraction);
        var totalDhwEnergy=innerCap*(t0-tEnd);
        // Temperature quality is evaluated on the actual leaving-water trajectory.
        // If/when it falls below required temperature, enthalpy still leaves the vessel,
        // but that low-quality energy is NOT counted as useful DHW.
        double qualifiedLitres;
        if(t0<request.MinimumDhwOutletCelsius)
            qualifiedLitres=0;
        else if(tEnd>=request.MinimumDhwOutletCelsius)
            qualifiedLitres=request.PotableWithdrawnLitres;
        else
        {
            var ratio=(t0-request.ColdInletCelsius)/
                      (request.MinimumDhwOutletCelsius-request.ColdInletCelsius);
            qualifiedLitres=Math.Min(request.PotableWithdrawnLitres,
                Math.Max(0,d.Inner.VolumeLitres*Math.Log(ratio)));
        }
        var tQualifiedEnd=request.ColdInletCelsius+
             (t0-request.ColdInletCelsius)*Math.Exp(-qualifiedLitres/d.Inner.VolumeLitres);
        var goodEnthalpy=innerCap*(t0-tQualifiedEnd);
        var useful=qualifiedLitres*d.Inner.DensityKgPerL*d.Inner.SpecificHeatKwhPerKgKelvin*
                   (request.MinimumDhwOutletCelsius-request.ColdInletCelsius);
        var aboveSetpoint=goodEnthalpy-useful;
        var lowGrade=totalDhwEnergy-goodEnthalpy;
        var required=request.PotableWithdrawnLitres*d.Inner.DensityKgPerL*
            d.Inner.SpecificHeatKwhPerKgKelvin*(request.MinimumDhwOutletCelsius-request.ColdInletCelsius);
        potable=tEnd;
        transfer+=TransferWall(d,ref outer,ref potable,request.DurationHours/2);
        ambient+=AmbientHalf(d,ref outer,request.DurationHours/2);
        var delta=cap*(outer-previous.OuterCelsius)+innerCap*(potable-previous.PotableCelsius);
        var residual=charged-heating-totalDhwEnergy-ambient-delta;
        var tol=1e-9*Math.Max(1,Math.Abs(charged)+Math.Abs(heating)+Math.Abs(totalDhwEnergy)+
                                Math.Abs(ambient)+Math.Abs(delta));
        if(!double.IsFinite(residual)||Math.Abs(residual)>tol||
           Math.Abs(totalDhwEnergy-useful-aboveSetpoint-lowGrade)>tol)
            throw new InvalidOperationException("REPAIR94-TIT-006: coupled heat/mass balance failed.");
        return new StepResult(new State(outer,potable),charged,request.AvailableGeneratorHeatKwh-charged,
            heating,request.HeatingCircuitHeatRequestKwh-heating,totalDhwEnergy,
            useful,aboveSetpoint,lowGrade,qualifiedLitres,required-useful,
            ambient,delta,transfer,residual,Boundary);
    }
}
