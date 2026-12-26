using Kernel = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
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
        // Same §5.3 operator as the monthly method. Hourly operation caps
        // the design fraction and uses the design room temperature at zero load.
        var fraction=Math.Min(1d,Kernel.Eq5HeatingCircuitLoad(circuit.HeatingLimitOutdoorTemperatureCelsius,
            outdoorCelsius,circuit.DesignOutdoorTemperatureCelsius));
        var room=circuit.IndoorDesignTemperatureCelsius;
        double Temperature(double design,double exponent) =>
            Kernel.Eq3Or4SlidingCircuitTemperature(fraction,exponent,design,room,room);
        var emitterFlow=Temperature(circuit.DesignSupplyTemperatureCelsius,circuit.EmitterExponent);
        var emitterReturn=Temperature(circuit.DesignReturnTemperatureCelsius,circuit.EmitterExponent);
        // Eq. (4) without emitter exponent provides the source-medium reference.
        // A physically connected source cannot supply a LOWER temperature than
        // the emitter requires. Without a resolved mixer/heat-exchanger, apply
        // the conservative emitter-side upper envelope instead.
        var sourceReferenceFlow=Temperature(circuit.DesignSupplyTemperatureCelsius,1);
        var sourceReferenceReturn=Temperature(circuit.DesignReturnTemperatureCelsius,1);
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
