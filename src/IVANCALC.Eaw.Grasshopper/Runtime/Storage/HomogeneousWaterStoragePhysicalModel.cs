using System;
using System.Collections.Generic;
using System.Linq;

using IVANCALC.Eaw.Grasshopper.Runtime;
using Definition = global::IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime.Definition;
using State = global::IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime.State;
using Request = global::IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime.Request;
using StepResult = global::IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime.StepResult;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage;

/// <summary>
/// Repair9 first physical closure: explicitly parametrized homogeneous water store.
/// Independent research engine; not a certified EN 15316-5 Method A transcription.
/// Conservation reference: E = volume[L]*density[kg/L]*cp[kWh/(kg K)]*T[degC].
/// Standby exchange uses the exact passive ODE solution on two half-steps.
/// Every missing design/thermophysical parameter is an error, not a default.
/// Hydraulic exchanger pinch, stratification and thermal coupling to rooms are NOT represented.
/// </summary>
public static class HomogeneousWaterStoragePhysicalModel
{





    public const string Boundary = "PHYSICAL_HOMOGENEOUS_STORAGE_RESEARCH; exact passive UA exchange; " +
        "ideal direct energy exchange subject to capacity/power and service-temperature limits; " +
        "no implicit mixing/HX/stratification/auxiliaries/zone-feedback; NOT H5056 monthly or EN15316-5 certified";

    /// <summary>Advance one hour (or arbitrary finite step). Both positive and negative
    /// ambient exchange are retained: the store may receive heat from warmer ambient.
    /// A demand is useful only while the mean water temperature remains >= required service temperature.
    /// Charge and discharge are ordered: half passive exchange, charge, discharge, half passive exchange.
    /// This ordering is a declared numerical integration scheme, not a hydraulic connection model.</summary>
    public static StepResult Step(Definition d, State previous, Request request)
    {
        d.Validate();
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(request);
        var v=new []{previous.MeanWaterTemperatureCelsius,request.DurationHours,
            request.AvailableChargeKilowattHours,request.RequestedDischargeKilowattHours,
            request.ChargeSourceTemperatureCelsius,request.MinimumUsefulDeliveryTemperatureCelsius};
        if(v.Any(x=>!double.IsFinite(x)) || request.DurationHours<=0 ||
           request.AvailableChargeKilowattHours<0 || request.RequestedDischargeKilowattHours<0)
            throw new ArgumentException("REPAIR9-STO-002: invalid state or hourly input.");
        var cap=d.CapacityKwhPerKelvin;
        var temp=previous.MeanWaterTemperatureCelsius;
        // A physically hot enough generator is necessary. No fabricated HX effectiveness.
        // Strictly enforce the temperature quality even for idealized charge.
        var k=d.StandbyUaWattsPerKelvin/1000.0/cap;
        double AmbientHalfStep(double hours)
        {
            var after=d.AmbientTemperatureCelsius+
                (temp-d.AmbientTemperatureCelsius)*Math.Exp(-k*hours);
            var exchange=cap*(temp-after); // signed, positive = loss
            temp=after;
            return exchange;
        }
        var environment=AmbientHalfStep(request.DurationHours*0.5);
        // Ideal direct exchange cannot heat the tank beyond the source temperature.
        // A real finite-UA exchanger would require an additional approach temperature.
        var maxThermalAccept=Math.Max(0,cap*(Math.Min(d.MaximumTemperatureCelsius,request.ChargeSourceTemperatureCelsius)-temp));
        var canCharge=request.ChargeSourceTemperatureCelsius>temp;
        var charge=canCharge?Math.Min(request.AvailableChargeKilowattHours,
            Math.Min(d.MaximumChargePowerKilowatts*request.DurationHours,maxThermalAccept)):0;
        temp+=charge/cap;
        var lowestPermitted=Math.Max(d.MinimumTemperatureCelsius,request.MinimumUsefulDeliveryTemperatureCelsius);
        var accessible=Math.Max(0,cap*(temp-lowestPermitted));
        var delivered=Math.Min(request.RequestedDischargeKilowattHours,
            Math.Min(d.MaximumDischargePowerKilowatts*request.DurationHours,accessible));
        temp-=delivered/cap;
        environment+=AmbientHalfStep(request.DurationHours*0.5);
        var delta=cap*(temp-previous.MeanWaterTemperatureCelsius);
        var residual=charge-delivered-environment-delta;
        var limit=1e-9*Math.Max(1,Math.Abs(charge)+Math.Abs(delivered)+Math.Abs(environment)+Math.Abs(delta));
        if(!double.IsFinite(temp) || Math.Abs(residual)>limit)
            throw new InvalidOperationException("REPAIR9-STO-003: storage energy balance failed.");
        return new(new State(temp),charge,delivered,
            request.RequestedDischargeKilowattHours-delivered,
            request.AvailableChargeKilowattHours-charge,environment,delta,residual,Boundary);
    }

    /// <summary>Exact standby step; exposed for Python physical_closure comparison.</summary>
    public static double PassiveTemperatureCelsius(Definition d,double initialCelsius,double hours)
    {
        d.Validate();
        if(!double.IsFinite(initialCelsius)||!double.IsFinite(hours)||hours<0)
            throw new ArgumentException("REPAIR9-STO-004: invalid passive step.");
        return d.AmbientTemperatureCelsius+(initialCelsius-d.AmbientTemperatureCelsius)*
            Math.Exp(-d.StandbyUaWattsPerKelvin/1000.0*hours/d.CapacityKwhPerKelvin);
    }
}
