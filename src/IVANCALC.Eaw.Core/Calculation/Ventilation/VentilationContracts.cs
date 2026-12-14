using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Calculation.Geometry;

namespace IVANCALC.Eaw.Core.Calculation.Ventilation;

/// <summary>
/// Explicit monthly transfer from the future H 5057 module to B 8110-6-1 equations (42) and (43).
/// Values are mean monthly mechanical air-change rates referred to the mechanically served volume.
/// </summary>
public sealed record NonResidentialRltAirChangeTransfer(
    VentilationId VentilationId,
    MonthlyValues<AirChangeRatePerHour> HeatingAirChangeRates,
    MonthlyValues<AirChangeRatePerHour> CoolingAirChangeRates,
    string SourceId);

/// <summary>Options whose values cannot be inferred from the immutable prepared project.</summary>
public sealed class VentilationCalculationOptions
{
    public double AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin { get; }
    public IReadOnlyList<NonResidentialRltAirChangeTransfer> NonResidentialRltTransfers { get; }
    public bool TreatInsufficientResidentialMechanicalAirflowAsError { get; }
    public MonthlyTimeBasisPolicy MonthlyTimeBasisPolicy { get; }

    public VentilationCalculationOptions(
        double airVolumetricHeatCapacityWattHoursPerCubicMetreKelvin = 0.34,
        IReadOnlyList<NonResidentialRltAirChangeTransfer>? nonResidentialRltTransfers = null,
        bool treatInsufficientResidentialMechanicalAirflowAsError = true,
        MonthlyTimeBasisPolicy monthlyTimeBasisPolicy = At2025MonthlyTimeBasis.Production)
    {
        AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin = airVolumetricHeatCapacityWattHoursPerCubicMetreKelvin;
        NonResidentialRltTransfers = (nonResidentialRltTransfers ?? Array.Empty<NonResidentialRltAirChangeTransfer>()).ToArray();
        TreatInsufficientResidentialMechanicalAirflowAsError = treatInsufficientResidentialMechanicalAirflowAsError;
        MonthlyTimeBasisPolicy = monthlyTimeBasisPolicy;
    }

    public static VentilationCalculationOptions Default { get; } = new();
}

/// <summary>Complete monthly ventilation decomposition for one B 8110 use zone.</summary>
public sealed record ZoneVentilationConductanceResult(
    ZoneId ZoneId,
    VentilationId VentilationId,
    AirTightnessId AirTightnessId,
    VentilationMode Mode,
    double EffectiveAirVolumeCubicMetres,
    double MechanicallyVentilatedVolumeCubicMetres,
    double NaturallyVentilatedVolumeCubicMetres,
    double InfiltrationAirChangeRatePerHour,
    double HeatRecoveryTemperatureEfficiencyBeforeDuctCorrection,
    double EffectiveHeatRecoveryTemperatureEfficiency,
    double TotalSystemTemperatureEfficiencyHeating,
    double TotalSystemTemperatureEfficiencyCooling,
    MonthlyValues<AirChangeRatePerHour> NaturalAirChangeRatesHeating,
    MonthlyValues<AirChangeRatePerHour> NaturalAirChangeRatesCooling,
    MonthlyValues<AirChangeRatePerHour> MechanicalAirChangeRatesHeating,
    MonthlyValues<AirChangeRatePerHour> MechanicalAirChangeRatesCooling,
    MonthlyValues<ThermalConductanceWattsPerKelvin> NaturalConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> NaturalConductanceCooling,
    MonthlyValues<ThermalConductanceWattsPerKelvin> MechanicalConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> MechanicalConductanceCooling,
    MonthlyValues<ThermalConductanceWattsPerKelvin> InfiltrationConductance,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceCooling);

/// <summary>Aggregate of all zone contributions assigned to one ventilation definition.</summary>
public sealed record VentilationDefinitionConductanceResult(
    VentilationId VentilationId,
    IReadOnlyList<ZoneId> ZoneIds,
    VentilationMode Mode,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceCooling);

/// <summary>Immutable output of B 8110-6-1 section 7, equations (16) to (46).</summary>
public sealed record VentilationConductanceResult(
    BuildingCategory BuildingCategory,
    double EffectiveAirVolumeCubicMetres,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceHeating,
    MonthlyValues<ThermalConductanceWattsPerKelvin> TotalConductanceCooling,
    IReadOnlyList<ZoneVentilationConductanceResult> Zones,
    IReadOnlyList<VentilationDefinitionConductanceResult> Definitions,
    CalculationTrace Trace);

/// <summary>Non-throwing calculation envelope for CLI, tests and the future Grasshopper adapter.</summary>
public sealed record VentilationConductanceCalculation(
    VentilationConductanceResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Normative ventilation-conductance service contract independent of any UI.</summary>
public interface IVentilationConductanceCalculator
{
    VentilationConductanceCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        VentilationCalculationOptions? options = null);
}
