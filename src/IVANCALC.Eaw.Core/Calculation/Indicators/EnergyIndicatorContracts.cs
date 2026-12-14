using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.Indicators;

/// <summary>
/// Fixed calculation conditions prescribed by ÖNORM B 8110-6-1:2025 equation (108).
/// The values are exposed in the result and may not be silently replaced by project ventilation data.
/// </summary>
public sealed record ExternalCoolingScenarioDefinition(
    double InternalHeatGainsKilowattHours,
    double VentilationAirChangeRatePerHour,
    double InfiltrationAirChangeRatePerHour,
    double AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin)
{
    public static ExternalCoolingScenarioDefinition Normative { get; } = new(0.0, 0.0, 0.15, 0.34);
}

/// <summary>Explicit options for the equation (108) orchestration.</summary>
public sealed record ExternalCoolingDemandCalculationOptions(
    CoolingDemandBalancePolicy CoolingBalancePolicy,
    Equation95ZeroPolicy Equation95ZeroPolicy,
    bool RequireUpstreamClosure,
    double EqualityTolerance,
    ExternalCoolingScenarioDefinition Scenario,
    bool AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = false,
    MonthlyTimeBasisPolicy MonthlyTimeBasisPolicy = At2025MonthlyTimeBasis.Production)
{
    public static ExternalCoolingDemandCalculationOptions Default { get; } = new(
        CoolingDemandBalancePolicy.Iso52016Reconciled,
        Equation95ZeroPolicy.RejectUndefined,
        true,
        1e-12,
        ExternalCoolingScenarioDefinition.Normative);
}

/// <summary>Scenario inputs generated without modifying the immutable EAW project.</summary>
public sealed record ExternalCoolingScenarioInputs(
    VentilationConductanceResult Ventilation,
    InternalHeatGainResult InternalGains,
    CalculationTrace Trace);

/// <summary>Unrounded monthly external-cooling demand for one use zone.</summary>
public sealed record ZoneExternalCoolingDemandResult(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> CoolingDemand,
    double AnnualCoolingDemandKilowattHours);

/// <summary>
/// Result of the complete equation (108) special scenario before division by conditioned gross volume.
/// The monthly demand is Q*c and the annual sum is Q*c,a.
/// </summary>
public sealed record ExternalCoolingDemandResult(
    BuildingCategory BuildingCategory,
    ClimateBasis ClimateBasis,
    ExternalCoolingScenarioDefinition Scenario,
    CoolingDemandBalancePolicy CoolingBalancePolicy,
    MonthlyValues<EnergyKWh> CoolingDemand,
    double AnnualCoolingDemandKilowattHours,
    IReadOnlyList<ZoneExternalCoolingDemandResult> Zones,
    CalculationTrace Trace);

public sealed record ExternalCoolingDemandCalculation(
    ExternalCoolingDemandResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Specialized B 8110 equation (108) scenario calculator.</summary>
public interface IExternalCoolingDemandCalculator
{
    ExternalCoolingDemandCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult transmission,
        SolarHeatGainResult solarGains,
        ExternalCoolingDemandCalculationOptions? options = null);
}

/// <summary>Validation policy for equations (104) to (108).</summary>
public sealed record EnergyIndicatorCalculationOptions(
    bool RejectNegativeAnnualHeatingDemand,
    bool RejectNegativeAnnualCoolingDemand,
    bool RequireTransmissionMeanClosure,
    double EqualityTolerance)
{
    public static EnergyIndicatorCalculationOptions Default { get; } = new(true, true, true, 1e-9);
}

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1:2025 section 11, equations (104) to (108).
/// Values remain unrounded; report formatting and statutory rounding belong downstream.
/// </summary>
public sealed record B8110EnergyIndicatorResult(
    BuildingCategory BuildingCategory,
    ClimateBasis ClimateBasis,
    double TotalTransmissionConductanceWattsPerKelvin,
    double ThermalEnvelopeAreaSquareMetres,
    double MeanThermalTransmittanceWattsPerSquareMetreKelvin,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    double AnnualHeatingDemandKilowattHours,
    double AnnualCoolingDemandKilowattHours,
    double AnnualExternalCoolingDemandKilowattHours,
    double SpecificAnnualHeatingDemandKilowattHoursPerSquareMetre,
    double? SpecificAnnualHeatingDemandNonResidentialKilowattHoursPerSquareMetre,
    double SpecificAnnualCoolingDemandKilowattHoursPerSquareMetre,
    double SpecificExternalCoolingDemandKilowattHoursPerCubicMetre,
    CalculationTrace Trace);

public sealed record B8110EnergyIndicatorCalculation(
    B8110EnergyIndicatorResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Normative indicator service independent of CLI, Grasshopper and report rendering.</summary>
public interface IB8110EnergyIndicatorCalculator
{
    B8110EnergyIndicatorCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult transmission,
        MonthlyDemandResult monthlyDemand,
        ExternalCoolingDemandResult externalCoolingDemand,
        EnergyIndicatorCalculationOptions? options = null);
}
