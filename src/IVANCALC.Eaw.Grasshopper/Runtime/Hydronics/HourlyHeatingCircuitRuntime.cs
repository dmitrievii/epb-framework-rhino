using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Non-certifying hourly interpretation of ÖNORM H 5056-1:2025 §5.3,
/// Eq.(3)-(5). This model is only executed when a complete physical circuit
/// snapshot is frozen by Zone Manager. The emitter curve uses exponent 1/n;
/// the source-facing generator temperature intentionally uses n=1 as stated
/// by the medium-temperature qualification in §5.3. No monthly f_pl or f_MG
/// correction is carried into this hourly generation calculation.</summary>
public static class HourlyHeatingCircuitRuntime
{
    public sealed record StepResult(
        double OutdoorTemperatureCelsius,
        double HeatingLoadFraction,
        double EmitterSupplyTemperatureCelsius,
        double EmitterReturnTemperatureCelsius,
        double GeneratorRequiredSupplyTemperatureCelsius,
        double GeneratorRequiredReturnTemperatureCelsius,
        double IdealZoneHeatingDemandKilowattHours,
        double NonRecoverableDistributionLossKilowattHours,
        double GeneratorHeatingRequestKilowattHours,
        string Boundary);

    public static StepResult Evaluate(EawResolvedHourlyHeatingCircuit circuit,
        double outdoorCelsius,double idealHeatingPowerKilowatts,double durationHours)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        circuit.Validate();
        if(!double.IsFinite(outdoorCelsius)||!double.IsFinite(idealHeatingPowerKilowatts)||
           !double.IsFinite(durationHours)||idealHeatingPowerKilowatts<0||durationHours<=0)
            throw new InvalidOperationException("REPAIR7-CURVE-006: invalid hourly thermal input.");
        var fraction=Math.Clamp((circuit.HeatingLimitOutdoorTemperatureCelsius-outdoorCelsius)/
            (circuit.HeatingLimitOutdoorTemperatureCelsius-circuit.DesignOutdoorTemperatureCelsius),0,1);
        // §5.3: emission design curve with emitter exponent; source-facing supply
        // medium without the emitter exponent (linear in the normalized load).
        var emitterFraction=Math.Pow(fraction,1/circuit.EmitterExponent);
        var room=circuit.IndoorDesignTemperatureCelsius;
        var emitterFlow=room+(circuit.DesignSupplyTemperatureCelsius-room)*emitterFraction;
        var emitterReturn=room+(circuit.DesignReturnTemperatureCelsius-room)*emitterFraction;
        // Eq. (4) without emitter exponent provides the source-medium reference.
        // A physically connected source cannot supply a LOWER temperature than
        // the emitter requires. Without a resolved mixer/heat-exchanger, apply
        // the conservative emitter-side upper envelope instead.
        var sourceReferenceFlow=room+(circuit.DesignSupplyTemperatureCelsius-room)*fraction;
        var sourceReferenceReturn=room+(circuit.DesignReturnTemperatureCelsius-room)*fraction;
        var generatorFlow=Math.Max(sourceReferenceFlow,emitterFlow);
        var generatorReturn=Math.Max(sourceReferenceReturn,emitterReturn);
        var zoneEnergy=idealHeatingPowerKilowatts*durationHours;
        var lossEnergy=0d;
        // Zero building heating demand => no assumed circulation; no standby or
        // storage losses are fabricated. For a running plant, UA corresponds only
        // to declared NON-RECOVERABLE distribution heat transfer.
        if(idealHeatingPowerKilowatts>0 && circuit.NonRecoverableDistributionUaWattsPerKelvin is { } ua)
        {
            var environment=circuit.DistributionLossEnvironmentTemperatureCelsius!.Value;
            lossEnergy=ua*Math.Max(0,0.5*(generatorFlow+generatorReturn)-environment)
                /1000*durationHours;
        }
        var boundary=circuit.NonRecoverableDistributionUaWattsPerKelvin.HasValue
            ? "H5056 §5.3 hourly heating-curve interpretation; explicit non-recoverable UA only; post-solve; no storage, DHW or HVAC-zone feedback"
            : "H5056 §5.3 hourly heating-curve interpretation; DISTRIBUTION LOSSES UNRESOLVED; post-solve; no storage, DHW or HVAC-zone feedback";
        return new(outdoorCelsius,fraction,emitterFlow,emitterReturn,generatorFlow,
            generatorReturn,zoneEnergy,lossEnergy,zoneEnergy+lossEnergy,boundary);
    }
}
