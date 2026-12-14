using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Analysis.Contracts;

namespace IVANCALC.BuildingCreator.Core
{
    /// <summary>
    /// Authoritative computational representation used after Rhino topology extraction.
    /// PlanarExact2D stores an exact local-plane domain. CurvedAdaptive stores a conservative
    /// locally-oriented surface domain whose preview is allowed to be approximate while area
    /// weights remain source-closed.
    /// </summary>
    public enum SurfaceDomainKind
    {
        Unknown,
        PlanarExact2D,
        CurvedAdaptive
    }

    public enum OpeningRepresentationKind
    {
        Unknown,
        ManualProjected,
        PlanarExact2D,
        CurvedAdaptiveMask
    }

    public sealed class DirectionalAreaRecord
    {
        public int BandIndex { get; set; }
        public double CentreAzimuthDegrees { get; set; }
        public double AreaM2 { get; set; }
    }

    /// <summary>
    /// Conservative local role ownership inside one analytical surface domain.  A free-form
    /// boundary may therefore contribute independently to wall, roof and floor physics without
    /// being split into exact CAD Breps.  Boundary.Role remains only a dominant/UI summary.
    /// </summary>
    public sealed class SurfaceRolePartitionRecord
    {
        public BoundaryRole Role { get; set; }
        public double GrossAreaM2 { get; set; }
        public double OpeningAreaM2 { get; set; }
        public double NetOpaqueAreaM2 { get; set; }
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> GrossAreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyDictionary<OrientationSector, double> NetOpaqueAreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyList<DirectionalAreaRecord> GrossDirectionalAreas { get; set; }
            = Array.Empty<DirectionalAreaRecord>();
        public IReadOnlyList<DirectionalAreaRecord> NetOpaqueDirectionalAreas { get; set; }
            = Array.Empty<DirectionalAreaRecord>();
    }

    public sealed class SurfaceDomainRecord
    {
        public string SurfaceDomainId { get; set; } = string.Empty;
        public string BoundaryId { get; set; } = string.Empty;
        public string GeometryRevision { get; set; } = string.Empty;
        public string DomainRevision { get; set; } = string.Empty;
        public string SolarGridIdentitySeed { get; set; } = string.Empty;
        public SurfaceDomainKind Kind { get; set; }
        public double GrossAreaM2 { get; set; }
        public bool SpatialGridMaterialized { get; set; }
        /// <summary>True when the Rhino adapter cached the local computational cells used by free-form physics.</summary>
        public bool ComputationalCellsCached { get; set; }
        /// <summary>Number of cached local cells. Zero for exact planar domains or when no runtime tessellation is needed.</summary>
        public int ComputationalCellCount { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaByOrientationM2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyList<DirectionalAreaRecord> DirectionalAreas { get; set; }
            = Array.Empty<DirectionalAreaRecord>();
        public IReadOnlyList<SurfaceRolePartitionRecord> RolePartitions { get; set; }
            = Array.Empty<SurfaceRolePartitionRecord>();
    }

    /// <summary>
    /// Pure conservative area operations used by both planar and curved surface domains.
    /// Geometry may be approximate; these methods guarantee that analytical area totals remain
    /// equal to the exact host/opening totals supplied by BuildingCreator.
    /// </summary>
    public static class SurfaceAreaMath
    {
        public static IReadOnlyDictionary<OrientationSector, double> NormalizeOrientationAreas(
            IReadOnlyDictionary<OrientationSector, double>? source,
            double targetArea)
        {
            targetArea = Math.Max(0.0, targetArea);
            if (targetArea <= 1.0e-12)
                return new Dictionary<OrientationSector, double>();

            var positive = (source ?? new Dictionary<OrientationSector, double>())
                .Where(x => x.Value > 0.0 && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value))
                .ToDictionary(x => x.Key, x => x.Value);
            double sum = positive.Values.Sum();
            if (sum <= 1.0e-12)
                return new Dictionary<OrientationSector, double> { [OrientationSector.Unknown] = targetArea };

            double scale = targetArea / sum;
            return positive.ToDictionary(x => x.Key, x => x.Value * scale);
        }

        /// <summary>
        /// Assigns an analytical opening area to an ordered set of spatial support cells without
        /// ever owning more than the supplied cell area. The final cell may be fractionally owned.
        /// This is used by CurvedAdaptive openings so orientation bookkeeping remains a true subset
        /// of the wall-like host domain instead of rescaling a coarse preview mesh beyond capacity.
        /// </summary>
        public static IReadOnlyDictionary<OrientationSector, double> AllocateFractionalOrientationOwnership(
            IEnumerable<KeyValuePair<OrientationSector, double>>? orderedCells,
            double targetArea)
        {
            targetArea = Math.Max(0.0, targetArea);
            var result = new Dictionary<OrientationSector, double>();
            if (targetArea <= 1.0e-12 || orderedCells == null) return result;

            double remaining = targetArea;
            foreach (KeyValuePair<OrientationSector, double> cell in orderedCells)
            {
                if (remaining <= 1.0e-12) break;
                double capacity = cell.Value;
                if (!(capacity > 0.0) || double.IsNaN(capacity) || double.IsInfinity(capacity)) continue;
                double owned = Math.Min(capacity, remaining);
                result.TryGetValue(cell.Key, out double current);
                result[cell.Key] = current + owned;
                remaining -= owned;
            }
            return result;
        }

        public static IReadOnlyDictionary<OrientationSector, double> SubtractOrientationAreas(
            IReadOnlyDictionary<OrientationSector, double>? gross,
            IReadOnlyDictionary<OrientationSector, double>? openings,
            double targetNetArea)
        {
            var keys = new HashSet<OrientationSector>((gross ?? new Dictionary<OrientationSector, double>()).Keys);
            foreach (var key in (openings ?? new Dictionary<OrientationSector, double>()).Keys) keys.Add(key);
            var raw = new Dictionary<OrientationSector, double>();
            foreach (var key in keys)
            {
                double g = gross != null && gross.TryGetValue(key, out var gv) ? Math.Max(0.0, gv) : 0.0;
                double o = openings != null && openings.TryGetValue(key, out var ov) ? Math.Max(0.0, ov) : 0.0;
                double value = Math.Max(0.0, g - o);
                if (value > 1.0e-12) raw[key] = value;
            }
            return NormalizeOrientationAreas(raw, Math.Max(0.0, targetNetArea));
        }

        /// <summary>
        /// Returns a source-closed role split.  The relative role weights may come from a render
        /// mesh, but the returned values always close exactly to the authoritative host area.
        /// </summary>
        public static IReadOnlyDictionary<BoundaryRole, double> NormalizeRoleAreas(
            double wallArea,
            double roofArea,
            double floorArea,
            double targetArea)
        {
            targetArea = Math.Max(0.0, targetArea);
            wallArea = Math.Max(0.0, wallArea);
            roofArea = Math.Max(0.0, roofArea);
            floorArea = Math.Max(0.0, floorArea);
            double sum = wallArea + roofArea + floorArea;
            if (targetArea <= 1.0e-12)
                return new Dictionary<BoundaryRole, double>();
            if (sum <= 1.0e-12)
                return new Dictionary<BoundaryRole, double> { [BoundaryRole.Mixed] = targetArea };
            double scale = targetArea / sum;
            return new Dictionary<BoundaryRole, double>
            {
                [BoundaryRole.Wall] = wallArea * scale,
                [BoundaryRole.Roof] = roofArea * scale,
                [BoundaryRole.Floor] = floorArea * scale
            };
        }

        public static IReadOnlyList<DirectionalAreaRecord> NormalizeDirectionalAreas(
            IReadOnlyDictionary<int, double>? source,
            double targetArea,
            int bandCount)
        {
            int count = Math.Max(1, Math.Min(72, bandCount));
            targetArea = Math.Max(0.0, targetArea);
            var positive = (source ?? new Dictionary<int, double>())
                .Where(x => x.Value > 0.0 && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value))
                .ToDictionary(x => x.Key, x => x.Value);
            double sum = positive.Values.Sum();
            if (targetArea <= 1.0e-12 || sum <= 1.0e-12) return Array.Empty<DirectionalAreaRecord>();
            double scale = targetArea / sum;
            return positive.OrderBy(x => x.Key).Select(x => new DirectionalAreaRecord
            {
                BandIndex = ((x.Key % count) + count) % count,
                CentreAzimuthDegrees = (((x.Key % count) + count) % count) * 360.0 / count,
                AreaM2 = x.Value * scale
            }).ToArray();
        }
    }
}
