using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.TotalGains;

/// <summary>
/// Explicit executable policies for ANOM-001 in equation (62). The printed equation adds the signed
/// transmission term although that term is negative when the outdoor temperature exceeds the heating
/// setpoint. Alternative branches are audit-only and are never selected implicitly.
/// </summary>
public enum HeatingTransmissionGainPolicy
{
    /// <summary>Apply equation (62) literally by adding its signed transmission term.</summary>
    PrintedSignedEquationTerm,

    /// <summary>
    /// Audit-only physical interpretation: add the positive magnitude of heat entering through the
    /// envelope when the outdoor temperature exceeds the heating setpoint.
    /// </summary>
    PositiveMagnitudeAuditOnly,

    /// <summary>Audit-only comparison branch that omits the equation (62) transmission term.</summary>
    ExcludeTransmissionGainAuditOnly,
}

/// <summary>Determines whether normative or scenario-adjusted internal gains are assembled.</summary>
public enum InternalGainScenarioBasis
{
    NormativeOnly,
    ScenarioAdjusted,
}

/// <summary>Options controlling only explicit scenario selection and unresolved normative branches.</summary>
public sealed record TotalHeatGainCalculationOptions(
    HeatingTransmissionGainPolicy HeatingTransmissionGainPolicy,
    InternalGainScenarioBasis InternalGainBasis,
    bool RequireUpstreamClosure)
{
    public static TotalHeatGainCalculationOptions Default { get; } = new(
        HeatingTransmissionGainPolicy.PrintedSignedEquationTerm,
        InternalGainScenarioBasis.ScenarioAdjusted,
        true);
}

/// <summary>Unrounded monthly total-gain decomposition for one B 8110 temperature zone.</summary>
public sealed record ZoneTotalHeatGainResult(
    ZoneId ZoneId,
    UsageProfileId UsageProfileId,
    double HeatingSetpointCelsius,
    MonthlyValues<TemperatureCelsius> OutdoorTemperatureCelsius,
    MonthlyValues<EnergyKWh> InternalGainsHeating,
    MonthlyValues<EnergyKWh> InternalGainsCooling,
    MonthlyValues<EnergyKWh> SolarGainsHeating,
    MonthlyValues<EnergyKWh> SolarGainsCooling,
    MonthlyValues<EnergyKWh> Equation62SignedTransmissionTerm,
    MonthlyValues<EnergyKWh> AppliedTransmissionGainHeating,
    MonthlyValues<EnergyKWh> TotalGainsHeating,
    MonthlyValues<EnergyKWh> TotalGainsCooling,
    IReadOnlyList<string> HeatingBranchByMonth);

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1 section 9.1, equations (61) and (62). Cooling gains are
/// assembled from the cooling-case internal and solar gain vectors; equation (62) is heating-specific.
/// </summary>
public sealed record TotalHeatGainResult(
    BuildingCategory BuildingCategory,
    ClimateBasis ClimateBasis,
    HeatingTransmissionGainPolicy HeatingTransmissionGainPolicy,
    InternalGainScenarioBasis InternalGainBasis,
    MonthlyValues<EnergyKWh> InternalGainsHeating,
    MonthlyValues<EnergyKWh> InternalGainsCooling,
    MonthlyValues<EnergyKWh> SolarGainsHeating,
    MonthlyValues<EnergyKWh> SolarGainsCooling,
    MonthlyValues<EnergyKWh> Equation62SignedTransmissionTerm,
    MonthlyValues<EnergyKWh> AppliedTransmissionGainHeating,
    MonthlyValues<EnergyKWh> TotalGainsHeating,
    MonthlyValues<EnergyKWh> TotalGainsCooling,
    double AnnualTotalGainsHeatingKilowattHours,
    double AnnualTotalGainsCoolingKilowattHours,
    IReadOnlyList<ZoneTotalHeatGainResult> Zones,
    CalculationTrace Trace);

public sealed record TotalHeatGainCalculation(
    TotalHeatGainResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface ITotalHeatGainCalculator
{
    TotalHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        TransmissionConductanceResult transmission,
        InternalHeatGainResult internalGains,
        SolarHeatGainResult solarGains,
        TotalHeatGainCalculationOptions? options = null);
}
