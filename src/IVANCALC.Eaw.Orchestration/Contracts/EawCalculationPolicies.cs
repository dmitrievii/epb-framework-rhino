using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Internal production-policy bundle for OIB-Richtlinie 6:2025. Grasshopper exposes only
/// engineering choices; formula-interpretation switches stay inside the calculation layer.
/// </summary>
public sealed record EawCalculationPolicies(
    ThermalBridgeCalculationMethod ThermalBridgeMethod,
    NegativeLinearThermalBridgePolicy NegativeLinearBridgePolicy,
    HeatingTransmissionBranchPolicy HeatingTransmissionPolicy,
    HeatingTransmissionGainPolicy ReversedFlowGainPolicy,
    LightingRoomLoadFactorPolicy LightingRoomLoadFactorPolicy,
    InternalGainScenarioBasis InternalGainBasis,
    CoolingDemandBalancePolicy CoolingBalancePolicy,
    Equation95ZeroPolicy ZeroGainRatioPolicy)
{
    /// <summary>Explicit internal-gain time basis. Calendar-month candidate replays AT25-X-001
    /// from B8110 Part 2; default remains the existing module-specific usage-hours interpretation
    /// until cross-standard admission. No effect on hourly physical gains.</summary>
    public MonthlyTimeBasisPolicy InternalGainTimeBasis { get; init; } = At2025MonthlyTimeBasis.InternalGainsProduction;

    public static EawCalculationPolicies Production(ThermalBridgeCalculationMethod thermalBridgeMethod) => new(
        thermalBridgeMethod,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues,
        HeatingTransmissionBranchPolicy.SignedEquationAllMonths,
        HeatingTransmissionGainPolicy.PrintedSignedEquationTerm,
        LightingRoomLoadFactorPolicy.PrintedDenominator,
        InternalGainScenarioBasis.ScenarioAdjusted,
        CoolingDemandBalancePolicy.Iso52016Reconciled,
        Equation95ZeroPolicy.RejectUndefined);
}
