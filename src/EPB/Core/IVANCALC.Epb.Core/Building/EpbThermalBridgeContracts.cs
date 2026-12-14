using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

public enum EpbDimensionSystem
{
    External,
    OverallInternal,
    Internal,
}

public enum EpbThermalBridgeTopology
{
    RoofWall,
    Balcony,
    ExternalCorner,
    IntermediateFloorExternalWall,
    InternalWallExternalEnvelope,
    GroundFloorExternalWall,
    PillarInExternalWall,
    OpeningExternalWall,
    Other,
}

public enum EpbPrincipalInsulationLocation
{
    Unknown,
    Outside,
    Middle,
    Inside,
    Throughout,
}

public enum EpbThermalBridgeMethodKind
{
    AnnexCDefault,
    ExternalCatalogue,
    ManualMethod,
    ExternalIso10211,
    ExplicitProjectValue,
}

public enum EpbThermalBridgeResolutionStatus
{
    Resolved,
    Ambiguous,
    NeedsReview,
    Unsupported,
}

public enum EpbPointThermalBridgePolicy
{
    ExplicitlyOmitted,
    ExplicitValue,
    ExternalIso10211,
}

public sealed record EpbLinearThermalBridgePerformance(
    string BridgeId,
    EpbThermalBridgeTopology Topology,
    string? StandardDetailId,
    double LengthMetres,
    double LinearThermalTransmittanceWattsPerMetreKelvin,
    EpbDimensionSystem DimensionSystem,
    EpbThermalBridgeMethodKind Method,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics)
{
    public double ConductanceWattsPerKelvin => LengthMetres * LinearThermalTransmittanceWattsPerMetreKelvin;
}

public sealed record EpbPointThermalBridgePerformance(
    string BridgeId,
    double PointThermalTransmittanceWattsPerKelvin,
    EpbPointThermalBridgePolicy Policy,
    EpbSourceReference Source);

public sealed record EpbThermalBridgeCandidateSet(
    EpbThermalBridgeTopology Topology,
    EpbThermalBridgeResolutionStatus Status,
    IReadOnlyList<string> CandidateDetailIds,
    string MappingBasis,
    IReadOnlyList<string> Diagnostics);
