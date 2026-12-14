using System;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Explicit finite-UA, counterflow heat exchanger. Heat-capacity rates must describe
/// BOTH actual circulating streams, not the storage tank's total thermal capacity.
/// Formula epsilon(NTU,Cr) from a steady two-stream energy balance; fixed hot inlet,
/// well-mixed tank as recirculating cold inlet. Integrated storage charging envelope
/// solves C_tank*dT/dt = epsilon*Cmin*(Thot-T) for constant inlet and flow rates.
/// This is a physically bounded research model, not a certified component standard.
/// </summary>
public static class FiniteHeatExchangerRuntime
{

    public sealed record Definition(double UaWattsPerKelvin,
        double HotHeatCapacityRateKilowattsPerKelvin,
        double ColdHeatCapacityRateKilowattsPerKelvin,
        string Provenance)
    {
        public void Validate()
        {
            if(!double.IsFinite(UaWattsPerKelvin)||!double.IsFinite(HotHeatCapacityRateKilowattsPerKelvin)||
               !double.IsFinite(ColdHeatCapacityRateKilowattsPerKelvin)||UaWattsPerKelvin<=0||
               HotHeatCapacityRateKilowattsPerKelvin<=0||ColdHeatCapacityRateKilowattsPerKelvin<=0||
               string.IsNullOrWhiteSpace(Provenance))
                throw new ArgumentException("REPAIR93-HX-001: positive, finite UA and two flow capacity rates are required.");
        }
    }

    public sealed record Evaluation(double Effectiveness,double EffectiveConductanceKilowattsPerKelvin,
        double InitialTransferPowerKilowatts,double MaximumEnergyKilowattHours,
        double FullDutyEndTemperatureCelsius);

    public static Evaluation Evaluate(Definition hx,double tankCapacityKwhPerKelvin,
        double tankInitialCelsius,double hotInletCelsius,double hours)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.FiniteUaHeatExchangerPhysicalModel.Evaluate(hx,tankCapacityKwhPerKelvin,tankInitialCelsius,hotInletCelsius,hours);
}
