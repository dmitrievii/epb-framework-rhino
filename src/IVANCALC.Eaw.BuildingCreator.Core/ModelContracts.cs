using System;
using System.Collections.Generic;
using IVANCALC.Analysis.Contracts;

namespace IVANCALC.BuildingCreator.Core
{
    public sealed class ValidationMessage
    {
        public ValidationMessage(ValidationSeverity severity, string code, string text, string entityId = "")
        {
            Severity = severity;
            Code = code ?? string.Empty;
            Text = text ?? string.Empty;
            EntityId = entityId ?? string.Empty;
        }
        public ValidationSeverity Severity { get; }
        public string Code { get; }
        public string Text { get; }
        public string EntityId { get; }
        public override string ToString() => $"{Severity} {Code}: {Text}";
    }

    public sealed class BuildingRecord
    {
        public string BuildingId { get; set; } = string.Empty;
        public string ExternalKey { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public double VolumeM3 { get; set; }
        public IReadOnlyList<string> StoreyIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> ZoneIds { get; set; } = Array.Empty<string>();
    }

    public sealed class StoreyRecord
    {
        public string StoreyId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public int LevelIndex { get; set; }
        public double BottomElevationM { get; set; }
        public double TopElevationM { get; set; }
        public IReadOnlyList<string> ZoneIds { get; set; } = Array.Empty<string>();
    }

    public sealed class ZoneRecord
    {
        public string ZoneId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public string StoreyId { get; set; } = string.Empty;
        public string ExternalKey { get; set; } = string.Empty;
        /// <summary>User-facing semantic group imported from explicit-zone authoring. Empty for automatic/ungrouped zones.</summary>
        public string SourceGroup { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public int LevelIndex { get; set; }
        public int ComponentIndex { get; set; }
        public bool Automatic { get; set; }
        public double VolumeM3 { get; set; }
        public double FloorAreaM2 { get; set; }
        public string FloorAreaResolutionMethod { get; set; } = string.Empty;
        public bool FloorAreaIsApproximate { get; set; }
        public int FloorAreaSupportCellCount { get; set; }
        public IReadOnlyList<string> BoundaryIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> OpeningIds { get; set; } = Array.Empty<string>();
    }

    public sealed class BoundaryRecord
    {
        public string BoundaryId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public string StoreyId { get; set; } = string.Empty;
        public string ZoneId { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public BoundaryRole Role { get; set; }
        public BoundaryConditionKind Condition { get; set; }
        public ThermalBoundaryTreatment ThermalTreatment { get; set; }
        public string AdjacentZoneId { get; set; } = string.Empty;
        public string AdjacentBuildingId { get; set; } = string.Empty;
        public string PairId { get; set; } = string.Empty;
        public double GrossAreaM2 { get; set; }
        public double OpeningAreaM2 { get; set; }
        public double NetOpaqueAreaM2 { get; set; }
        public string SurfaceDomainId { get; set; } = string.Empty;
        public string SurfaceDomainRevision { get; set; } = string.Empty;
        public SurfaceDomainKind SurfaceDomainKind { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> OpeningAreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyDictionary<OrientationSector, double> NetOpaqueAreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public double WallLikeAreaM2 { get; set; }
        public double RoofLikeAreaM2 { get; set; }
        public double FloorLikeAreaM2 { get; set; }
        public double MinimumElevationM { get; set; }
        public double MaximumElevationM { get; set; }
        public OrientationSector PrimaryOrientation { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyList<string> OpeningIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> SurfaceElementIds { get; set; } = Array.Empty<string>();
    }

    public sealed class OpeningRecord
    {
        public string OpeningId { get; set; } = string.Empty;
        public string SourceOpeningId { get; set; } = string.Empty;
        public double SourceAreaM2 { get; set; }
        public int FragmentIndex { get; set; }
        public string BuildingId { get; set; } = string.Empty;
        public string StoreyId { get; set; } = string.Empty;
        public string ZoneId { get; set; } = string.Empty;
        public string HostBoundaryId { get; set; } = string.Empty;
        public string SurfaceElementId { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public string LayoutRevision { get; set; } = string.Empty;
        public string SurfaceDomainId { get; set; } = string.Empty;
        public OpeningRepresentationKind Representation { get; set; }
        /// <summary>Transparent opening kind resolved from the local analytical host role.</summary>
        public SurfaceElementKind Kind { get; set; } = SurfaceElementKind.Window;
        public bool Manual { get; set; }
        public double AreaM2 { get; set; }
        /// <summary>Analytical opening width in metres resolved from native opening geometry when available.</summary>
        public double? WidthM { get; set; }
        /// <summary>Analytical opening height in metres resolved from native opening geometry when available.</summary>
        public double? HeightM { get; set; }
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyList<DirectionalAreaRecord> DirectionalAreas { get; set; }
            = Array.Empty<DirectionalAreaRecord>();
    }

    public sealed class SurfaceElementRecord
    {
        public string SurfaceElementId { get; set; } = string.Empty;
        public string ParentBoundaryId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public string StoreyId { get; set; } = string.Empty;
        public string ZoneId { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public string SurfaceDomainId { get; set; } = string.Empty;
        public SurfaceElementKind Kind { get; set; }
        public BoundaryConditionKind Condition { get; set; }
        public double AreaM2 { get; set; }
        /// <summary>Area-weighted orientation of this final surface element, not merely its parent boundary.</summary>
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyList<DirectionalAreaRecord> DirectionalAreas { get; set; }
            = Array.Empty<DirectionalAreaRecord>();
    }

    public sealed class UnzonedVolumeRecord
    {
        public string UnzonedVolumeId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public double VolumeM3 { get; set; }
    }


    /// <summary>Building-level analytical ground-contact region exported for EPB M2-5 / ISO 13370. Area and perimeter are derived from analytical boundary geometry, never from preview meshes.</summary>
    public sealed class GroundContactRegionRecord
    {
        public string GroundContactRegionId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public double FloorAreaM2 { get; set; }
        public double ExposedPerimeterM { get; set; }
        public double GroundElevationM { get; set; }
        public double FloorElevationM { get; set; }
        public double MeanBasementDepthM { get; set; }
        public IReadOnlyList<string> ZoneIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> GroundBoundaryIds { get; set; } = Array.Empty<string>();
    }


    public enum AnalyticalDimensionBasisKind
    {
        External,
        OverallInternal,
        Internal,
        Unspecified
    }

    public enum AnalyticalJunctionTopologyKind
    {
        RoofWall,
        ExternalCorner,
        IntermediateFloorExternalWall,
        InternalWallExternalEnvelope,
        GroundFloorExternalWall,
        OpeningExternalWall,
        Balcony,
        PillarInExternalWall,
        Other
    }

    /// <summary>Geometry-truth record for EPB M2-5 thermal-bridge mapping. It never assigns an ISO 14683 Annex-C detail ID; normative selection is downstream.</summary>
    public sealed class AnalyticalJunctionRecord
    {
        public string JunctionId { get; set; } = string.Empty;
        public string BuildingId { get; set; } = string.Empty;
        public AnalyticalJunctionTopologyKind Topology { get; set; }
        public double LengthM { get; set; }
        public AnalyticalDimensionBasisKind ReferenceDimensionBasis { get; set; } = AnalyticalDimensionBasisKind.External;
        public IReadOnlyList<string> ZoneIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> BoundaryIds { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> OpeningIds { get; set; } = Array.Empty<string>();
        public string GeometryBasis { get; set; } = string.Empty;
        public double GeometryConfidence { get; set; }
    }

    public sealed class BuildingModelSnapshot
    {
        public string PackageType { get; set; } = "ivancalc_building_creator";
        public string SchemaVersion { get; set; } = "1.4.0-alpha.1";
        public string ComponentVersion { get; set; } = "0.1.0-alpha.23-phase7.22-m2-geometry-closure";
        public string ModelId { get; set; } = string.Empty;
        public double GroundElevationM { get; set; }
        public IReadOnlyList<BuildingRecord> Buildings { get; set; } = Array.Empty<BuildingRecord>();
        public IReadOnlyList<StoreyRecord> Storeys { get; set; } = Array.Empty<StoreyRecord>();
        public IReadOnlyList<ZoneRecord> Zones { get; set; } = Array.Empty<ZoneRecord>();
        public IReadOnlyList<BoundaryRecord> Boundaries { get; set; } = Array.Empty<BoundaryRecord>();
        public IReadOnlyList<SurfaceDomainRecord> SurfaceDomains { get; set; } = Array.Empty<SurfaceDomainRecord>();
        public IReadOnlyList<GroundContactRegionRecord> GroundContactRegions { get; set; } = Array.Empty<GroundContactRegionRecord>();
        public IReadOnlyList<AnalyticalJunctionRecord> AnalyticalJunctions { get; set; } = Array.Empty<AnalyticalJunctionRecord>();
        public IReadOnlyList<OpeningRecord> Openings { get; set; } = Array.Empty<OpeningRecord>();
        public IReadOnlyList<SurfaceElementRecord> SurfaceElements { get; set; } = Array.Empty<SurfaceElementRecord>();
        public IReadOnlyList<UnzonedVolumeRecord> UnzonedVolumes { get; set; } = Array.Empty<UnzonedVolumeRecord>();
        public IReadOnlyList<ValidationMessage> Validation { get; set; } = Array.Empty<ValidationMessage>();
        public IReadOnlyDictionary<string, double> TimingsSeconds { get; set; }
            = new Dictionary<string, double>();
        public bool IsValid { get; set; }
        public override string ToString() => $"BuildingCreator {ComponentVersion} | {Buildings.Count} buildings | {Zones.Count} zones | {Boundaries.Count} boundaries";
    }
}
