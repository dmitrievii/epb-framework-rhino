using System;
using System.Collections.Generic;

namespace IVANCALC.Analysis.Contracts
{
    public enum SurfaceElementKind
    {
        OpaqueWall,
        OpaqueRoof,
        OpaqueFloor,
        Window,
        Rooflight,
        Door,
        Unknown
    }

    public enum BoundaryConditionKind
    {
        Outdoors,
        Ground,
        AdjacentZone,
        AdjacentBuilding,
        InteriorUnmodelledSpace,
        Unresolved
    }

    public enum ThermalBoundaryTreatment
    {
        External,
        GroundCoupled,
        Adiabatic,
        CoupledToAdjacentZone,
        Unresolved
    }

    public enum OrientationSector
    {
        Horizontal,
        N,
        NE,
        E,
        SE,
        S,
        SW,
        W,
        NW,
        Mixed,
        Unknown
    }

    public sealed class SurfaceIdentity
    {
        public SurfaceIdentity(
            string modelId,
            string buildingId,
            string storeyId,
            string zoneId,
            string parentBoundaryId,
            string surfaceElementId,
            string geometryRevision)
        {
            ModelId = modelId ?? string.Empty;
            BuildingId = buildingId ?? string.Empty;
            StoreyId = storeyId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
            ParentBoundaryId = parentBoundaryId ?? string.Empty;
            SurfaceElementId = surfaceElementId ?? string.Empty;
            GeometryRevision = geometryRevision ?? string.Empty;
        }

        public string ModelId { get; }
        public string BuildingId { get; }
        public string StoreyId { get; }
        public string ZoneId { get; }
        public string ParentBoundaryId { get; }
        public string SurfaceElementId { get; }
        public string GeometryRevision { get; }
    }

    public sealed class SolarSurfaceReference
    {
        public SolarSurfaceReference(
            SurfaceIdentity identity,
            SurfaceElementKind kind,
            BoundaryConditionKind condition,
            double areaM2,
            IReadOnlyDictionary<OrientationSector, double>? areaByOrientationM2)
        {
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            Kind = kind;
            Condition = condition;
            AreaM2 = areaM2;
            AreaByOrientationM2 = areaByOrientationM2
                ?? new Dictionary<OrientationSector, double>();
        }

        public SurfaceIdentity Identity { get; }
        public SurfaceElementKind Kind { get; }
        public BoundaryConditionKind Condition { get; }
        public double AreaM2 { get; }
        public IReadOnlyDictionary<OrientationSector, double> AreaByOrientationM2 { get; }
        public override string ToString() => $"{Identity.SurfaceElementId} | {Kind} | {AreaM2:F2} m²";
    }
}

namespace IVANCALC.Analysis.Contracts
{
    /// <summary>
    /// Stable identity for a lazily materialized surface-analysis grid. GridRevision must change
    /// when cell topology changes; material/property changes do not invalidate this identity.
    /// </summary>
    public sealed class SurfaceAnalysisGridIdentity
    {
        public SurfaceAnalysisGridIdentity(string surfaceDomainId, string domainRevision, string gridRevision)
        {
            SurfaceDomainId = surfaceDomainId ?? string.Empty;
            DomainRevision = domainRevision ?? string.Empty;
            GridRevision = gridRevision ?? string.Empty;
        }
        public string SurfaceDomainId { get; }
        public string DomainRevision { get; }
        public string GridRevision { get; }
    }

    public sealed class SurfaceAnalysisCellReference
    {
        public string CellId { get; set; } = string.Empty;
        public double AreaM2 { get; set; }
        public double CentroidX { get; set; }
        public double CentroidY { get; set; }
        public double CentroidZ { get; set; }
        public double NormalX { get; set; }
        public double NormalY { get; set; }
        public double NormalZ { get; set; }
        public double AzimuthDegrees { get; set; }
        public double TiltDegrees { get; set; }
    }

    /// <summary>
    /// Fractional ownership of a future irradiation cell by an opening. A value of 0.73 means
    /// 73 % of the cell's conservative area weight belongs to the opening and 27 % to opaque host.
    /// </summary>
    public sealed class OpeningCellCoverageReference
    {
        public string OpeningId { get; set; } = string.Empty;
        public string CellId { get; set; } = string.Empty;
        public double CoverageFraction { get; set; }
    }
}
