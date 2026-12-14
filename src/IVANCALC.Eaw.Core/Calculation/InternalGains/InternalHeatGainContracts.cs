using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.InternalGains;

/// <summary>
/// Executable interpretation of the room-load factor in equations (64) and (65). The printed
/// denominator branch is the normative default; the multiplier branch exists only to audit ANOM-008.
/// </summary>
public enum LightingRoomLoadFactorPolicy
{
    PrintedDenominator,
    MultiplierAuditOnly,
}

/// <summary>
/// Zone-level annual lighting input equivalent to BelEB in ÖNORM B 8110-6-1 equations (64) and (65).
/// The value is specific annual lighting final energy in kWh/(m²·a); the zone gross floor area is
/// supplied by the prepared project.
/// </summary>
public sealed record ZoneAnnualLightingEnergyInput(
    ZoneId ZoneId,
    double AnnualLightingEnergyDemandKilowattHoursPerSquareMetre,
    double RoomLoadFactor,
    string SourceId);

/// <summary>Options for scenario-dependent additions and unresolved normative branches.</summary>
public sealed record InternalHeatGainCalculationOptions(
    LightingRoomLoadFactorPolicy LightingRoomLoadFactorPolicy,
    bool IncludeRecoverableDomesticHotWaterLosses,
    bool RequireLightingSourceForNonResidentialZones,
    MonthlyTimeBasisPolicy MonthlyTimeBasisPolicy = At2025MonthlyTimeBasis.InternalGainsProduction)
{
    public static InternalHeatGainCalculationOptions Default { get; } = new(
        LightingRoomLoadFactorPolicy.PrintedDenominator,
        true,
        true);
}

/// <summary>Unrounded monthly internal-gain decomposition for one use zone.</summary>
public sealed record ZoneInternalHeatGainResult(
    ZoneId ZoneId,
    UsageProfileId UsageProfileId,
    BuildingCategory BuildingCategory,
    double ConditionedGrossFloorAreaSquareMetres,
    double EquationReferenceAreaSquareMetres,
    double InternalGainDensityHeatingWattsPerSquareMetre,
    double InternalGainDensityCoolingWattsPerSquareMetre,
    MonthlyValues<DurationHours> MonthDurationHours,
    MonthlyValues<DaysPerMonth> MonthlyUsageDays,
    MonthlyValues<EnergyKWh> OccupancyEquipmentAndBaseGainsHeating,
    MonthlyValues<EnergyKWh> OccupancyEquipmentAndBaseGainsCooling,
    MonthlyValues<EnergyKWh> LightingGainsHeating,
    MonthlyValues<EnergyKWh> LightingGainsCooling,
    MonthlyValues<EnergyKWh> RecoverableDomesticHotWaterGains,
    MonthlyValues<EnergyKWh> NormativeInternalGainsHeating,
    MonthlyValues<EnergyKWh> NormativeInternalGainsCooling,
    MonthlyValues<EnergyKWh> AdjustedInternalGainsHeating,
    MonthlyValues<EnergyKWh> AdjustedInternalGainsCooling,
    string LightingInputMethod,
    double? AnnualLightingEnergyDemandKilowattHoursPerSquareMetre,
    double? LightingRoomLoadFactor)
{
    /// <summary>Explicit project-only residential q_i,c-style density [W/m²]; null for the normative/default route.</summary>
    public double? ResidentialCoolingInternalGainsOverrideWattsPerSquareMetre { get; init; }

    /// <summary>Monthly energy added only to the scenario-adjusted residential cooling-gain branch.</summary>
    public MonthlyValues<EnergyKWh> ResidentialCoolingInternalGainsOverride { get; init; } = MonthlyValues<EnergyKWh>.Zero;
}

/// <summary>
/// Immutable output of ÖNORM B 8110-6-1 section 9.2, equations (63) to (65). Normative values are
/// kept separate from scenario-adjusted values that include recoverable DHW system losses.
/// </summary>
public sealed record InternalHeatGainResult(
    BuildingCategory BuildingCategory,
    LightingRoomLoadFactorPolicy LightingRoomLoadFactorPolicy,
    bool IncludesRecoverableDomesticHotWaterLosses,
    MonthlyValues<DurationHours> MonthDurationHours,
    MonthlyValues<EnergyKWh> OccupancyEquipmentAndBaseGainsHeating,
    MonthlyValues<EnergyKWh> OccupancyEquipmentAndBaseGainsCooling,
    MonthlyValues<EnergyKWh> LightingGainsHeating,
    MonthlyValues<EnergyKWh> LightingGainsCooling,
    MonthlyValues<EnergyKWh> RecoverableDomesticHotWaterGains,
    MonthlyValues<EnergyKWh> NormativeInternalGainsHeating,
    MonthlyValues<EnergyKWh> NormativeInternalGainsCooling,
    MonthlyValues<EnergyKWh> AdjustedInternalGainsHeating,
    MonthlyValues<EnergyKWh> AdjustedInternalGainsCooling,
    double AnnualNormativeInternalGainsHeatingKilowattHours,
    double AnnualNormativeInternalGainsCoolingKilowattHours,
    double AnnualAdjustedInternalGainsHeatingKilowattHours,
    double AnnualAdjustedInternalGainsCoolingKilowattHours,
    IReadOnlyList<ZoneInternalHeatGainResult> Zones,
    CalculationTrace Trace)
{
    /// <summary>Total explicit residential project cooling-gain additions, kept separate from normative internal gains.</summary>
    public MonthlyValues<EnergyKWh> ResidentialCoolingInternalGainsOverrides { get; init; } = MonthlyValues<EnergyKWh>.Zero;
}

public sealed record InternalHeatGainCalculation(
    InternalHeatGainResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface IInternalHeatGainCalculator
{
    InternalHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        IReadOnlyList<ZoneAnnualLightingEnergyInput>? annualLightingInputs = null,
        InternalHeatGainCalculationOptions? options = null);
}
