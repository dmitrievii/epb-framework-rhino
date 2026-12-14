using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.SolarGains;

/// <summary>Method used to obtain the permanent shading factors Fs,h and Fs,c.</summary>
public enum PermanentShadingFactorMethod
{
    PreparedProjectFactors,
    DetailedTables12To14,
    SimplifiedSection93122,
}

/// <summary>Seasonal table branch used by B 8110-6-1 Tables 12 to 14.</summary>
public enum SolarShadingSeason { Winter, Summer }

/// <summary>One detailed geometric permanent-shading input for Tables 12 to 14.</summary>
public sealed record DetailedPermanentShadingInput(
    ElementId ElementId,
    double HorizonAngleDegrees,
    double OverhangAngleDegrees,
    double SideFinAngleDegrees,
    string SourceId);

/// <summary>
/// Prepared input for the simplified opaque solar term of equation (76). ZON and fop may be taken
/// from exact Table 16/17 nodes or from a separately documented preparation calculation.
/// </summary>
public sealed record OpaqueSolarGainInput(
    ElementId ElementId,
    double OrientationTiltFactor,
    double IrradiationCorrectionKiloKelvinHoursPerMonth,
    string SourceId);

/// <summary>
/// Prepared monthly solar additions, e.g. transparent insulation or a separately modelled glazed
/// porch. They remain visible and are never folded into the transparent collector-area calculation.
/// </summary>
public sealed record ZoneAdditionalSolarGainTransfer(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> HeatingGains,
    MonthlyValues<EnergyKWh> CoolingGains,
    string SourceId);

/// <summary>Calculation controls that do not alter the immutable project input.</summary>
public sealed record SolarHeatGainCalculationOptions(
    PermanentShadingFactorMethod PermanentShadingFactorMethod,
    bool IncludeOpaqueCoolingGains,
    bool IncludeAdditionalTransfers,
    bool RequireClimateSurfaceForEveryOutdoorTransparentElement)
{
    public static SolarHeatGainCalculationOptions Default { get; } = new(
        PermanentShadingFactorMethod.PreparedProjectFactors,
        true,
        true,
        true);
}

/// <summary>Unrounded result for one transparent element.</summary>
public sealed record TransparentSolarElementResult(
    ElementId ElementId,
    ZoneId ZoneId,
    double GrossAreaSquareMetres,
    double EffectiveGlazingFraction,
    double GlazingAreaSquareMetres,
    double PermanentShadingFactorHeating,
    double PermanentShadingFactorCooling,
    double UnshadedSolarEnergyTransmittance,
    double? ActivatedTotalSolarEnergyTransmittance,
    MonthlyValues<DimensionlessFraction> ShadingActivationFractionCooling,
    MonthlyValues<DimensionlessFraction> EffectiveSolarEnergyTransmittanceCooling,
    double CollectorAreaHeatingSquareMetres,
    MonthlyValues<AreaSquareMetres> CollectorAreaCoolingSquareMetres,
    MonthlyValues<IrradiationKWhPerSquareMetre> SurfaceIrradiation,
    MonthlyValues<EnergyKWh> SolarGainsHeating,
    MonthlyValues<EnergyKWh> SolarGainsCooling,
    string PermanentShadingMethod,
    string PermanentShadingSourceId,
    string MovableShadingControlMethod,
    SurfaceInterpolationTrace IrradiationInterpolationTrace);

/// <summary>Unrounded equation (76) result for one opaque element.</summary>
public sealed record OpaqueSolarElementResult(
    ElementId ElementId,
    ZoneId ZoneId,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double AreaSquareMetres,
    double OrientationTiltFactor,
    double IrradiationCorrectionKiloKelvinHoursPerMonth,
    MonthlyValues<EnergyKWh> SolarGainsCooling,
    string SourceId);

/// <summary>Zone-level decomposition retained for audit and later equation (61)/(62) assembly.</summary>
public sealed record ZoneSolarHeatGainResult(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> TransparentSolarGainsHeating,
    MonthlyValues<EnergyKWh> TransparentSolarGainsCooling,
    MonthlyValues<EnergyKWh> OpaqueSolarGainsCooling,
    MonthlyValues<EnergyKWh> AdditionalSolarGainsHeating,
    MonthlyValues<EnergyKWh> AdditionalSolarGainsCooling,
    string? AdditionalSolarGainSourceId,
    MonthlyValues<EnergyKWh> TotalSolarGainsHeating,
    MonthlyValues<EnergyKWh> TotalSolarGainsCooling);

/// <summary>Immutable output of B 8110-6-1 section 9.3, equations (66) to (76).</summary>
public sealed record SolarHeatGainResult(
    BuildingCategory BuildingCategory,
    ClimateBasis ClimateBasis,
    PermanentShadingFactorMethod PermanentShadingFactorMethod,
    double GlazingSolarYieldReductionFactor,
    MonthlyValues<EnergyKWh> TransparentSolarGainsHeating,
    MonthlyValues<EnergyKWh> TransparentSolarGainsCooling,
    MonthlyValues<EnergyKWh> OpaqueSolarGainsCooling,
    MonthlyValues<EnergyKWh> AdditionalSolarGainsHeating,
    MonthlyValues<EnergyKWh> AdditionalSolarGainsCooling,
    MonthlyValues<EnergyKWh> TotalSolarGainsHeating,
    MonthlyValues<EnergyKWh> TotalSolarGainsCooling,
    double AnnualSolarGainsHeatingKilowattHours,
    double AnnualSolarGainsCoolingKilowattHours,
    IReadOnlyList<TransparentSolarElementResult> TransparentElements,
    IReadOnlyList<OpaqueSolarElementResult> OpaqueElements,
    IReadOnlyList<ZoneSolarHeatGainResult> Zones,
    CalculationTrace Trace);

public sealed record SolarHeatGainCalculation(
    SolarHeatGainResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface ISolarHeatGainCalculator
{
    SolarHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        IReadOnlyList<DetailedPermanentShadingInput>? detailedShadingInputs = null,
        IReadOnlyList<OpaqueSolarGainInput>? opaqueSolarInputs = null,
        IReadOnlyList<ZoneAdditionalSolarGainTransfer>? additionalTransfers = null,
        SolarHeatGainCalculationOptions? options = null);
}
