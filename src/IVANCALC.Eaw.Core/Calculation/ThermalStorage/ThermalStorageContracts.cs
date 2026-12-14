using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.ThermalStorage;

/// <summary>Normative route used to obtain effective zone heat capacity.</summary>
public enum EffectiveHeatCapacityMethod
{
    SimplifiedConstructionMassClass,
    ExplicitPreparedValue,
}

/// <summary>Options governing strict cross-module closure checks.</summary>
public sealed record ThermalStorageCalculationOptions(bool RequireUpstreamClosure)
{
    public static ThermalStorageCalculationOptions Default { get; } = new(true);
}

/// <summary>Unrounded equation (77)/(78) result for one temperature zone.</summary>
public sealed record ZoneThermalStorageResult(
    ZoneId ZoneId,
    ConstructionMassClass ConstructionMassClass,
    EffectiveHeatCapacityMethod EffectiveHeatCapacityMethod,
    double ConditionedGrossVolumeCubicMetres,
    double? VolumetricHeatCapacityFactorWattHoursPerCubicMetreKelvin,
    double? ExplicitHeatCapacityKiloJoulesPerKelvin,
    double EffectiveHeatCapacityWattHoursPerKelvin,
    double TransmissionConductanceHeatingWattsPerKelvin,
    double TransmissionConductanceCoolingWattsPerKelvin,
    MonthlyValues<ThermalConductanceWattsPerKelvin> VentilationConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> VentilationConductanceCooling,
    MonthlyValues<TimeConstantHours> TimeConstantHeatingHours,
    MonthlyValues<TimeConstantHours> TimeConstantCoolingHours);

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1 section 10.1.1 and 10.1.2, equations (77) and (78).
/// Zone values are authoritative for later monthly utilization-factor calculations. Building values
/// are aggregate audit quantities and are not substitutes for separate temperature-zone balances.
/// </summary>
public sealed record ThermalStorageResult(
    double EffectiveHeatCapacityWattHoursPerKelvin,
    MonthlyValues<TimeConstantHours> AggregateTimeConstantHeatingHours,
    MonthlyValues<TimeConstantHours> AggregateTimeConstantCoolingHours,
    IReadOnlyList<ZoneThermalStorageResult> Zones,
    CalculationTrace Trace);

public sealed record ThermalStorageCalculation(
    ThermalStorageResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface IThermalStorageCalculator
{
    ThermalStorageCalculation Calculate(
        PreparedEawProject preparedProject,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        ThermalStorageCalculationOptions? options = null);
}
