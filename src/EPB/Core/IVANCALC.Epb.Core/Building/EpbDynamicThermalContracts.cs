using System.Numerics;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

public enum EpbDynamicComponentUse
{
    Envelope,
    InternalPartition,
}

public enum EpbDynamicApplicabilityState
{
    PlaneOneDimensional,
    CurvatureRatioVerified,
    Unknown,
    NonPlaneOrImportantThermalBridge,
}

public enum EpbDynamicCalculationMethod
{
    FullTransferMatrix,
    AnnexCEffectiveThickness,
    AnnexCThinLayer,
    AnnexCSemiInfinite,
}

public enum EpbDynamicSourceIssueStatus
{
    None,
    SourceAmbiguity,
}

/// <summary>2x2 complex transfer matrix used by EN ISO 13786.</summary>
public readonly record struct EpbComplexMatrix2x2(Complex Z11, Complex Z12, Complex Z21, Complex Z22)
{
    public static EpbComplexMatrix2x2 Identity => new(Complex.One, Complex.Zero, Complex.Zero, Complex.One);

    public Complex Determinant => Z11 * Z22 - Z12 * Z21;

    public EpbComplexMatrix2x2 Multiply(EpbComplexMatrix2x2 right) => new(
        Z11 * right.Z11 + Z12 * right.Z21,
        Z11 * right.Z12 + Z12 * right.Z22,
        Z21 * right.Z11 + Z22 * right.Z21,
        Z21 * right.Z12 + Z22 * right.Z22);
}

public sealed record EpbDynamicLayerResult(
    string LayerId,
    string Name,
    EpbConstructionLayerKind LayerKind,
    double? PeriodicPenetrationDepthMetres,
    double? ThicknessToPenetrationRatio,
    double ThermalResistanceSquareMetreKelvinPerWatt,
    EpbComplexMatrix2x2 TransferMatrix,
    EpbSourceReference Source);

public sealed record EpbDynamicThermalPerformance(
    string StandardId,
    string ConstructionId,
    double PeriodSeconds,
    double AreaSquareMetres,
    EpbDynamicComponentUse ComponentUse,
    EpbHeatFlowDirection HeatFlowDirection,
    EpbDynamicApplicabilityState Applicability,
    EpbComplexMatrix2x2 SurfaceToSurfaceMatrix,
    EpbComplexMatrix2x2 EnvironmentToEnvironmentMatrix,
    EpbComplexMatrix2x2 ReversedSurfaceToSurfaceMatrix,
    EpbComplexMatrix2x2 ReversedEnvironmentToEnvironmentMatrix,
    Complex ThermalAdmittanceSide1WattsPerSquareMetreKelvin,
    Complex ThermalAdmittanceSide2WattsPerSquareMetreKelvin,
    Complex PeriodicThermalTransmittanceWattsPerSquareMetreKelvin,
    Complex? ModifiedInternalPartitionAdmittanceWattsPerSquareMetreKelvin,
    double ArealHeatCapacitySide1JoulesPerSquareMetreKelvin,
    double ArealHeatCapacitySide2JoulesPerSquareMetreKelvin,
    double HeatCapacitySide1JoulesPerKelvin,
    double HeatCapacitySide2JoulesPerKelvin,
    double DecrementFactor,
    double AdmittanceTimeShiftSide1Seconds,
    double AdmittanceTimeShiftSide2Seconds,
    double Formula26LiteralTimeShiftSeconds,
    double PeriodicTransmittanceSemanticTimeShiftSeconds,
    EpbDynamicSourceIssueStatus TimeShiftSourceIssueStatus,
    double SteadyStateThermalTransmittanceU0WattsPerSquareMetreKelvin,
    IReadOnlyList<EpbDynamicLayerResult> Layers,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics);

public sealed record EpbAnnexCHeatCapacityPerformance(
    string StandardId,
    string ConstructionId,
    EpbDynamicCalculationMethod Method,
    double PeriodSeconds,
    double AreaSquareMetres,
    double ArealHeatCapacitySide1BeforeResistanceJoulesPerSquareMetreKelvin,
    double ArealHeatCapacitySide2BeforeResistanceJoulesPerSquareMetreKelvin,
    double EquivalentArealHeatCapacitySide1JoulesPerSquareMetreKelvin,
    double EquivalentArealHeatCapacitySide2JoulesPerSquareMetreKelvin,
    double HeatCapacitySide1JoulesPerKelvin,
    double HeatCapacitySide2JoulesPerKelvin,
    double EffectiveThicknessSide1Metres,
    double EffectiveThicknessSide2Metres,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics);
