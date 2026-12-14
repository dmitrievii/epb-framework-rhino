using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Repair9 first physical closure: explicitly parametrized homogeneous water store.
/// Independent research engine; not a certified EN 15316-5 Method A transcription.
/// Conservation reference: E = volume[L]*density[kg/L]*cp[kWh/(kg K)]*T[degC].
/// Standby exchange uses the exact passive ODE solution on two half-steps.
/// Every missing design/thermophysical parameter is an error, not a default.
/// Hydraulic exchanger pinch, stratification and thermal coupling to rooms are NOT represented.
/// </summary>
public static class PhysicalStorageRuntime
{

    public sealed record Definition(
        double VolumeLitres, double WaterDensityKgPerL,
        double WaterSpecificHeatKwhPerKgKelvin, double StandbyUaWattsPerKelvin,
        double AmbientTemperatureCelsius, double MinimumTemperatureCelsius,
        double MaximumTemperatureCelsius, double MaximumChargePowerKilowatts,
        double MaximumDischargePowerKilowatts, string Source)
    {
        public double CapacityKwhPerKelvin => VolumeLitres * WaterDensityKgPerL * WaterSpecificHeatKwhPerKgKelvin;
        public void Validate()
        {
            var vals = new []{VolumeLitres,WaterDensityKgPerL,WaterSpecificHeatKwhPerKgKelvin,
                StandbyUaWattsPerKelvin,AmbientTemperatureCelsius,MinimumTemperatureCelsius,
                MaximumTemperatureCelsius,MaximumChargePowerKilowatts,MaximumDischargePowerKilowatts};
            if(vals.Any(x=>!double.IsFinite(x)) || VolumeLitres<=0 || WaterDensityKgPerL<=0 ||
               WaterSpecificHeatKwhPerKgKelvin<=0 || StandbyUaWattsPerKelvin<0 ||
               MaximumChargePowerKilowatts<0 || MaximumDischargePowerKilowatts<0 ||
               MinimumTemperatureCelsius>=MaximumTemperatureCelsius || string.IsNullOrWhiteSpace(Source))
                throw new ArgumentException("REPAIR9-STO-001: physical storage parameters missing or invalid.");
        }
    }

    public sealed record State(double MeanWaterTemperatureCelsius);

    public sealed record Request(double DurationHours, double AvailableChargeKilowattHours,
        double RequestedDischargeKilowattHours, double ChargeSourceTemperatureCelsius,
        double MinimumUsefulDeliveryTemperatureCelsius);

    public sealed record StepResult(
        State EndState, double AcceptedChargeKilowattHours,
        double DeliveredUsefulKilowattHours, double UnmetUsefulKilowattHours,
        double UnacceptedChargeKilowattHours, double AmbientExchangeKilowattHours,
        double DeltaStoredEnergyKilowattHours, double EnergyResidualKilowattHours,
        string Boundary);

    public const string Boundary = "PHYSICAL_HOMOGENEOUS_STORAGE_RESEARCH; exact passive UA exchange; " +
        "ideal direct energy exchange subject to capacity/power and service-temperature limits; " +
        "no implicit mixing/HX/stratification/auxiliaries/zone-feedback; NOT H5056 monthly or EN15316-5 certified";

    public static StepResult Step(Definition d, State previous, Request request)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.Step(d,previous,request);

    public static double PassiveTemperatureCelsius(Definition d,double initialCelsius,double hours)
    => global::IVANCALC.Eaw.Grasshopper.Runtime.Storage.HomogeneousWaterStoragePhysicalModel.PassiveTemperatureCelsius(d,initialCelsius,hours);
}
