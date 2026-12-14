using System;

using IVANCALC.Eaw.Grasshopper.Runtime;
using Definition = global::IVANCALC.Eaw.Grasshopper.Runtime.FiniteHeatExchangerRuntime.Definition;
using Evaluation = global::IVANCALC.Eaw.Grasshopper.Runtime.FiniteHeatExchangerRuntime.Evaluation;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage;

/// <summary>
/// Explicit finite-UA, counterflow heat exchanger. Heat-capacity rates must describe
/// BOTH actual circulating streams, not the storage tank's total thermal capacity.
/// Formula epsilon(NTU,Cr) from a steady two-stream energy balance; fixed hot inlet,
/// well-mixed tank as recirculating cold inlet. Integrated storage charging envelope
/// solves C_tank*dT/dt = epsilon*Cmin*(Thot-T) for constant inlet and flow rates.
/// This is a physically bounded research model, not a certified component standard.
/// </summary>
public static class FiniteUaHeatExchangerPhysicalModel
{



    public static Evaluation Evaluate(Definition hx,double tankCapacityKwhPerKelvin,
        double tankInitialCelsius,double hotInletCelsius,double hours)
    {
        ArgumentNullException.ThrowIfNull(hx);hx.Validate();
        if(!double.IsFinite(tankCapacityKwhPerKelvin)||tankCapacityKwhPerKelvin<=0||
           !double.IsFinite(tankInitialCelsius)||!double.IsFinite(hotInletCelsius)||
           !double.IsFinite(hours)||hours<=0)
            throw new ArgumentException("REPAIR93-HX-002: invalid thermal state, capacity or time step.");
        var cmin=Math.Min(hx.HotHeatCapacityRateKilowattsPerKelvin,hx.ColdHeatCapacityRateKilowattsPerKelvin);
        var cmax=Math.Max(hx.HotHeatCapacityRateKilowattsPerKelvin,hx.ColdHeatCapacityRateKilowattsPerKelvin);
        var ratio=cmin/cmax;
        var ntu=hx.UaWattsPerKelvin/1000/cmin;
        double effectiveness;
        if(Math.Abs(1-ratio)<1e-10)
            effectiveness=ntu/(1+ntu);
        else
        {
            var ex=Math.Exp(-ntu*(1-ratio));
            effectiveness=(1-ex)/(1-ratio*ex);
        }
        if(!double.IsFinite(effectiveness)||effectiveness<0||effectiveness>1+1e-12)
            throw new InvalidOperationException("REPAIR93-HX-003: invalid epsilon/NTU.");
        effectiveness=Math.Min(1,effectiveness);
        var conductance=effectiveness*cmin;
        var delta=Math.Max(0,hotInletCelsius-tankInitialCelsius);
        var maxEnergy=tankCapacityKwhPerKelvin*delta*
            (1-Math.Exp(-conductance*hours/tankCapacityKwhPerKelvin));
        var end=tankInitialCelsius+maxEnergy/tankCapacityKwhPerKelvin;
        return new Evaluation(effectiveness,conductance,conductance*delta,maxEnergy,end);
    }
}
