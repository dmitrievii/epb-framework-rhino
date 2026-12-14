using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using ModelClimateBasis = IVANCALC.Eaw.Core.Model.ClimateBasis;

namespace IVANCALC.Eaw.Core.Calculation.HeatLosses;

/// <summary>
/// Explicit executable policies for the editorially inconsistent applicability statement attached to
/// ÖNORM B 8110-6-1:2025 equation (48). The selected policy is always retained in the calculation trace.
/// </summary>
public enum HeatingTransmissionBranchPolicy
{
    /// <summary>
    /// Evaluate the signed equation for all months. This preserves the algebraic heat-transfer term
    /// required by the later monthly balance and does not silently clip negative values.
    /// </summary>
    SignedEquationAllMonths,

    /// <summary>
    /// Retain only positive heating-loss magnitudes. Months with outdoor temperature greater than or
    /// equal to the heating setpoint receive zero transmission heat loss.
    /// </summary>
    PositiveLossOnly,

    /// <summary>
    /// Apply equation (48) only under the literal printed condition theta_i,h less than or equal to
    /// theta_e. This audit-only branch can produce negative values and is not the default.
    /// </summary>
    LiteralPrintedCondition,
}

/// <summary>
/// Controls whether an explicitly supplied infiltration conductance is added when a non-residential
/// zone retains a Natural ventilation mode. Ordinary B 8110 natural-ventilation routes keep the
/// existing embedded-rate interpretation; the equation-(108) external-cooling scenario is the narrow
/// source-defined exception because it independently prescribes n=0 and nInf=0.15 1/h.
/// </summary>
public enum NaturalModeInfiltrationPolicy
{
    EmbeddedInNaturalVentilationRate,
    AddExplicitInfiltration,
}

/// <summary>Options controlling only unresolved normative branches; no hidden defaults are applied.</summary>
public sealed record MonthlyHeatLossCalculationOptions(
    HeatingTransmissionBranchPolicy HeatingTransmissionPolicy,
    bool RequireUpstreamClosure,
    MonthlyTimeBasisPolicy MonthlyTimeBasisPolicy = At2025MonthlyTimeBasis.Production,
    NaturalModeInfiltrationPolicy NaturalModeInfiltrationPolicy = NaturalModeInfiltrationPolicy.EmbeddedInNaturalVentilationRate)
{
    /// <summary>Default signed monthly balance policy used until B 8110-6-2 closes ANOM-001.</summary>
    public static MonthlyHeatLossCalculationOptions Default { get; } = new(
        HeatingTransmissionBranchPolicy.SignedEquationAllMonths,
        true);
}

/// <summary>Monthly heat-loss decomposition for one B 8110 use zone.</summary>
public sealed record ZoneMonthlyHeatLossResult(
    ZoneId ZoneId,
    VentilationMode VentilationMode,
    double HeatingSetpointCelsius,
    double? CoolingSetpointCelsius,
    bool CoolingApplicable,
    MonthlyValues<DurationHours> MonthDurationHours,
    MonthlyValues<TemperatureCelsius> OutdoorTemperatureCelsius,
    MonthlyValues<EnergyKWh> TransmissionHeatTransferHeating,
    MonthlyValues<EnergyKWh> TransmissionHeatTransferCooling,
    MonthlyValues<EnergyKWh> NaturalVentilationHeatTransferHeating,
    MonthlyValues<EnergyKWh> NaturalVentilationHeatTransferCooling,
    MonthlyValues<EnergyKWh> MechanicalVentilationHeatTransferHeating,
    MonthlyValues<EnergyKWh> MechanicalVentilationHeatTransferCooling,
    MonthlyValues<EnergyKWh> InfiltrationHeatTransferHeating,
    MonthlyValues<EnergyKWh> InfiltrationHeatTransferCooling,
    MonthlyValues<EnergyKWh> VentilationHeatTransferHeating,
    MonthlyValues<EnergyKWh> VentilationHeatTransferCooling,
    MonthlyValues<EnergyKWh> TotalHeatTransferHeating,
    MonthlyValues<EnergyKWh> TotalHeatTransferCooling,
    string VentilationAggregationMethod);

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1 section 8, equations (47) to (60). Values are signed equation
/// results unless the caller explicitly selects a clipping policy for equation (48).
/// </summary>
public sealed record MonthlyHeatLossResult(
    BuildingCategory BuildingCategory,
    ModelClimateBasis ClimateBasis,
    HeatingTransmissionBranchPolicy HeatingTransmissionPolicy,
    MonthlyValues<DurationHours> MonthDurationHours,
    MonthlyValues<EnergyKWh> TransmissionHeatTransferHeating,
    MonthlyValues<EnergyKWh> TransmissionHeatTransferCooling,
    MonthlyValues<EnergyKWh> VentilationHeatTransferHeating,
    MonthlyValues<EnergyKWh> VentilationHeatTransferCooling,
    MonthlyValues<EnergyKWh> TotalHeatTransferHeating,
    MonthlyValues<EnergyKWh> TotalHeatTransferCooling,
    double AnnualTransmissionHeatTransferHeatingKilowattHours,
    double AnnualTransmissionHeatTransferCoolingKilowattHours,
    double AnnualVentilationHeatTransferHeatingKilowattHours,
    double AnnualVentilationHeatTransferCoolingKilowattHours,
    double AnnualTotalHeatTransferHeatingKilowattHours,
    double AnnualTotalHeatTransferCoolingKilowattHours,
    IReadOnlyList<ZoneMonthlyHeatLossResult> Zones,
    CalculationTrace Trace);

/// <summary>Non-throwing calculation envelope for CLI, tests and future Grasshopper adapters.</summary>
public sealed record MonthlyHeatLossCalculation(
    MonthlyHeatLossResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Normative monthly heat-loss service contract independent of any user interface.</summary>
public interface IMonthlyHeatLossCalculator
{
    MonthlyHeatLossCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        MonthlyHeatLossCalculationOptions? options = null);
}
