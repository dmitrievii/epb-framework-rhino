using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso13789;

public enum Iso13789ElementKind
{
    Opaque,
    Window,
    Door,
    CurtainWall,
    Other,
}

public enum Iso13789ThermalBridgeAggregationMode
{
    Detailed,
    AnnexBDefaultAllowance,
    ExplicitlyNoApplicableBridges,
}

public enum Iso13789AirHeatCapacityPolicy
{
    Clause8Conventional,
    Table6LiteralDiagnostic,
    ExplicitVolumetric,
}

public sealed record Iso13789PlaneElementInput(
    string ElementId,
    Iso13789ElementKind Kind,
    double AreaSquareMetres,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double? ThermalResistanceSquareMetreKelvinPerWatt,
    EpbDimensionSystem DimensionSystem,
    EpbSourceReference Source,
    bool IsPartyWall = false)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ElementId)) throw new ArgumentException("Element id is required.", nameof(ElementId));
        if (!(AreaSquareMetres > 0.0) || !double.IsFinite(AreaSquareMetres)) throw new ArgumentOutOfRangeException(nameof(AreaSquareMetres));
        if (ThermalTransmittanceWattsPerSquareMetreKelvin < 0.0 || !double.IsFinite(ThermalTransmittanceWattsPerSquareMetreKelvin)) throw new ArgumentOutOfRangeException(nameof(ThermalTransmittanceWattsPerSquareMetreKelvin));
        if (ThermalResistanceSquareMetreKelvinPerWatt is { } r && (r < 0.0 || !double.IsFinite(r))) throw new ArgumentOutOfRangeException(nameof(ThermalResistanceSquareMetreKelvinPerWatt));
    }
}

public sealed record Iso13789UnconditionedSpaceInput(
    string SpaceId,
    double TransmissionConditionedToUnconditionedWattsPerKelvin,
    double TransmissionUnconditionedToExteriorWattsPerKelvin,
    EpbAirflowRate ConditionedToUnconditionedAirflow,
    EpbAirflowRate UnconditionedToExteriorAirflow,
    double GeneratedHeatFlowWatts = 0.0)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SpaceId)) throw new ArgumentException("Unconditioned-space id is required.", nameof(SpaceId));
        if (TransmissionConditionedToUnconditionedWattsPerKelvin < 0 || !double.IsFinite(TransmissionConditionedToUnconditionedWattsPerKelvin)) throw new ArgumentOutOfRangeException(nameof(TransmissionConditionedToUnconditionedWattsPerKelvin));
        if (TransmissionUnconditionedToExteriorWattsPerKelvin < 0 || !double.IsFinite(TransmissionUnconditionedToExteriorWattsPerKelvin)) throw new ArgumentOutOfRangeException(nameof(TransmissionUnconditionedToExteriorWattsPerKelvin));
        ConditionedToUnconditionedAirflow.Validate();
        UnconditionedToExteriorAirflow.Validate();
        if (ConditionedToUnconditionedAirflow.QuantityKind != EpbAirflowQuantityKind.ActualAirflow || UnconditionedToExteriorAirflow.QuantityKind != EpbAirflowQuantityKind.ActualAirflow)
            throw new InvalidOperationException("ISO 13789 unconditioned-space coupling requires actual airflow, not an IAQ/design requirement.");
        if (GeneratedHeatFlowWatts < 0 || !double.IsFinite(GeneratedHeatFlowWatts)) throw new ArgumentOutOfRangeException(nameof(GeneratedHeatFlowWatts));
    }
}

public sealed record Iso13789UnconditionedSpaceResult(
    string SpaceId,
    double VentilationConditionedToUnconditionedWattsPerKelvin,
    double VentilationUnconditionedToExteriorWattsPerKelvin,
    double DirectConditionedToUnconditionedWattsPerKelvin,
    double UnconditionedToExteriorWattsPerKelvin,
    double AdjustmentFactor,
    double EffectiveTransmissionWattsPerKelvin,
    double? SteadyStateTemperatureCelsius,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics);

public sealed record Iso13789AdjacentBuildingInput(
    string AdjacentId,
    double DirectHeatTransferCoefficientWattsPerKelvin,
    double InternalTemperatureCelsius,
    double AdjacentTemperatureCelsius,
    double ExternalTemperatureCelsius)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(AdjacentId)) throw new ArgumentException("Adjacent-building id is required.", nameof(AdjacentId));
        if (DirectHeatTransferCoefficientWattsPerKelvin < 0 || !double.IsFinite(DirectHeatTransferCoefficientWattsPerKelvin)) throw new ArgumentOutOfRangeException(nameof(DirectHeatTransferCoefficientWattsPerKelvin));
        foreach (var value in new[] { InternalTemperatureCelsius, AdjacentTemperatureCelsius, ExternalTemperatureCelsius })
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
    }
}

public sealed record Iso13789AdjacentBuildingResult(
    string AdjacentId,
    double AdjustmentFactor,
    double AdjustedHeatTransferCoefficientWattsPerKelvin,
    EpbSourceReference Source);

public sealed record Iso13789ChoiceSet(
    EpbDimensionSystem DimensionSystem,
    bool Formula3RestrictionsApply,
    bool IncludePartyWallHeatTransfer,
    bool MeasuredThermalTransmittanceAllowed,
    double DefaultThermalBridgeAllowanceWattsPerSquareMetreKelvin,
    string AirflowDeterminationReference,
    bool GroundMonthlyFactorsUseFormula4,
    EpbSourceReference Source)
{
    public static Iso13789ChoiceSet InformativeAnnexB(EpbDimensionSystem dimensionSystem) => new(
        dimensionSystem,
        Formula3RestrictionsApply: false,
        IncludePartyWallHeatTransfer: false,
        MeasuredThermalTransmittanceAllowed: true,
        DefaultThermalBridgeAllowanceWattsPerSquareMetreKelvin: 0.1,
        AirflowDeterminationReference: "EN_16798_7",
        GroundMonthlyFactorsUseFormula4: true,
        Source: Iso13789Standard.Source("Annex B", note: "Informative defaults; Table B.2 has no dimensional-system default, so dimension system is explicit.", evidence: EpbSourceEvidenceStatus.InformativeDefault));
}

public sealed record Iso13789BuildingInput(
    IReadOnlyList<Iso13789PlaneElementInput> DirectExteriorElements,
    IReadOnlyList<EpbLinearThermalBridgePerformance> LinearThermalBridges,
    IReadOnlyList<EpbPointThermalBridgePerformance> PointThermalBridges,
    Iso13789ThermalBridgeAggregationMode ThermalBridgeMode,
    double TotalExposedEnvelopeAreaSquareMetres,
    double ThermalEnvelopeAreaSquareMetres,
    EpbGroundThermalPerformance? Ground,
    IReadOnlyList<Iso13789UnconditionedSpaceResult> UnconditionedSpaces,
    IReadOnlyList<Iso13789AdjacentBuildingResult> AdjacentBuildings,
    EpbAirflowRate BuildingActualAirflow,
    EpbDimensionSystem DimensionSystem,
    Iso13789ChoiceSet Choices);

public sealed record Iso13789BuildingHeatTransferResult(
    double DirectTransmissionWattsPerKelvin,
    double GroundTransmissionWattsPerKelvin,
    double UnconditionedTransmissionWattsPerKelvin,
    double AdjacentBuildingTransmissionWattsPerKelvin,
    double ThermalBridgeContributionWattsPerKelvin,
    double TotalTransmissionWattsPerKelvin,
    double VentilationWattsPerKelvin,
    double MeanThermalTransmittanceWattsPerSquareMetreKelvin,
    double ThermalEnvelopeAreaSquareMetres,
    EpbDimensionSystem DimensionSystem,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics);

/// <summary>Explicit M2-2 handoff retaining per-element and ISO 13370 ground quantities needed by ISO 52016-1.</summary>
public sealed record Iso13789M22Handoff(
    Iso13789BuildingHeatTransferResult Aggregate,
    IReadOnlyList<Iso13789PlaneElementInput> DirectExteriorElements,
    EpbGroundThermalPerformance? Ground,
    IReadOnlyList<EpbLinearThermalBridgePerformance> LinearThermalBridges,
    IReadOnlyList<EpbPointThermalBridgePerformance> PointThermalBridges,
    Iso13789SurfaceCoefficientSet SurfaceCoefficients,
    EpbSourceReference Source);

public sealed record Iso13789SurfaceCoefficientSet(
    EpbHeatFlowDirection HeatFlowDirection,
    double InternalConvectiveWattsPerSquareMetreKelvin,
    double InternalRadiativeWattsPerSquareMetreKelvin,
    double ExternalConvectiveWattsPerSquareMetreKelvin,
    double ExternalRadiativeWattsPerSquareMetreKelvin);
