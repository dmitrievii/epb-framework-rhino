using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using ModelClimateBasis = IVANCALC.Eaw.Core.Model.ClimateBasis;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.Demand;

/// <summary>
/// Explicit execution policies for the apparent term-order inconsistency in equations (88) and (91).
/// The selected policy is always recorded in the calculation trace and is never changed implicitly.
/// </summary>
public enum CoolingDemandBalancePolicy
{
    /// <summary>Apply the printed expression f_corr * (Q_l,c - eta_c * Q_g,c).</summary>
    PrintedLossMinusUtilizedGains,

    /// <summary>
    /// Production interpretation reconciled against normatively referenced EN ISO 52016-1 Eq. (101):
    /// f_corr * (Q_g,c - eta_c * Q_l,c). The literal B 8110-6-1 printed term order is audit-only.
    /// </summary>
    Iso52016Reconciled,

    /// <summary>Audit-only branch returning the positive magnitude of the printed expression.</summary>
    AbsolutePrintedMagnitudeAuditOnly,
}

/// <summary>Execution policy for the undefined gamma_h = 0 branch of printed equation (95).</summary>
public enum Equation95ZeroPolicy
{
    /// <summary>Reject an undefined 1/gamma_h evaluation.</summary>
    RejectUndefined,

    /// <summary>
    /// Audit-only analytic branch: set heating demand to zero and retain eta_h = 0 as a finite marker.
    /// This branch must not be selected without validation evidence.
    /// </summary>
    ZeroDemandLimitAuditOnly,
}

/// <summary>Numerical and normative branch options for equations (79) to (103).</summary>
public sealed record MonthlyDemandCalculationOptions(
    CoolingDemandBalancePolicy CoolingBalancePolicy,
    Equation95ZeroPolicy Equation95ZeroPolicy,
    bool RequireUpstreamClosure,
    double EqualityTolerance)
{
    public static MonthlyDemandCalculationOptions Default { get; } = new(
        CoolingDemandBalancePolicy.Iso52016Reconciled,
        Equation95ZeroPolicy.RejectUndefined,
        true,
        1e-12);
}

/// <summary>Unrounded monthly utilization-factor and useful-demand result for one temperature zone.</summary>
public sealed record ZoneMonthlyDemandResult(
    ZoneId ZoneId,
    ModelClimateBasis ClimateBasis,
    MonthlyValues<EnergyKWh> HeatTransferHeating,
    MonthlyValues<EnergyKWh> HeatTransferCooling,
    MonthlyValues<EnergyKWh> HeatGainsHeating,
    MonthlyValues<EnergyKWh> HeatGainsCooling,
    MonthlyValues<TimeConstantHours> TimeConstantHeatingHours,
    MonthlyValues<TimeConstantHours> TimeConstantCoolingHours,
    MonthlyValues<DimensionlessFraction> GainLossRatioHeating,
    MonthlyValues<DimensionlessFraction> GainLossRatioCooling,
    MonthlyValues<DimensionlessFraction> NumericalParameterHeating,
    MonthlyValues<DimensionlessFraction> NumericalParameterCooling,
    MonthlyValues<DimensionlessFraction> UtilizationFactorHeating,
    MonthlyValues<DimensionlessFraction> UtilizationFactorCooling,
    MonthlyValues<DimensionlessFraction> CoolingCorrectionFactor,
    MonthlyValues<EnergyKWh> HeatingDemand,
    MonthlyValues<EnergyKWh> CoolingDemand,
    double AnnualHeatingDemandKilowattHours,
    double AnnualCoolingDemandKilowattHours,
    IReadOnlyList<string> HeatingBranchByMonth,
    IReadOnlyList<string> CoolingBranchByMonth);

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1:2025 sections 10.2 to 10.5, equations (79) to (103).
/// Annual values are sums of unrounded monthly zone results. No specific indicators are calculated here.
/// </summary>
public sealed record MonthlyDemandResult(
    BuildingCategory BuildingCategory,
    ModelClimateBasis ClimateBasis,
    CoolingDemandBalancePolicy CoolingBalancePolicy,
    Equation95ZeroPolicy Equation95ZeroPolicy,
    MonthlyValues<EnergyKWh> HeatingDemand,
    MonthlyValues<EnergyKWh> CoolingDemand,
    double AnnualHeatingDemandKilowattHours,
    double AnnualCoolingDemandKilowattHours,
    IReadOnlyList<ZoneMonthlyDemandResult> Zones,
    CalculationTrace Trace);

public sealed record MonthlyDemandCalculation(
    MonthlyDemandResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface IMonthlyDemandCalculator
{
    MonthlyDemandCalculation Calculate(
        PreparedEawProject preparedProject,
        MonthlyHeatLossResult heatLosses,
        TotalHeatGainResult totalGains,
        ThermalStorageResult thermalStorage,
        MonthlyDemandCalculationOptions? options = null);
}
