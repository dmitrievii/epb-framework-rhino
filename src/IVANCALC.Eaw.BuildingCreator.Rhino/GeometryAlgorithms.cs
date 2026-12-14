using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using Rhino;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace IVANCALC.BuildingCreator.Rhino
{
    internal sealed class SurfaceDomainRuntimeCell
    {
        public int Key { get; set; }
        public Point3d A { get; set; }
        public Point3d B { get; set; }
        public Point3d C { get; set; }
        public Point3d Centroid { get; set; }
        public Vector3d Normal { get; set; }
        public double AreaModel2 { get; set; }
        public BoundaryRole Role { get; set; }
        public int DirectionalBand { get; set; } = -1;
        public OrientationSector Sector { get; set; }
    }

    /// <summary>
    /// Per-boundary computational cache created while curved orientation is integrated.  The same
    /// cells are reused for opening allocation, local-role compilation and mesh preview; no second
    /// Mesh.CreateFromBrep/ClosestPoint pass is required for the same analytical domain.
    /// </summary>
    internal sealed class SurfaceDomainRuntime
    {
        public IReadOnlyList<SurfaceDomainRuntimeCell> Cells { get; set; } = Array.Empty<SurfaceDomainRuntimeCell>();
        public Vector3d MeanNormal { get; set; }
        public double IntegratedAreaModel2 { get; set; }
        /// <summary>
        /// Global BrepFace winding correction resolved against the owning closed zone solid.
        /// Null means no owner-solid decision was available. Curved preview authoring must reuse
        /// this sign rather than re-deriving it by comparing normals at different points on a
        /// curved surface (which is invalid for concave/cylindrical faces).
        /// </summary>
        public bool? ReverseFaceNormalsAgainstOwner { get; set; }
    }

    internal sealed class OrientationProfile
    {
        public BoundaryRole Role { get; set; }
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public OrientationSector PrimarySector { get; set; }
        public Vector3d MeanNormal { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaBySectorModel2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyDictionary<int, double> AreaByDirectionalBandModel2 { get; set; }
            = new Dictionary<int, double>();
        public double WallLikeAreaModel2 { get; set; }
        public double RoofLikeAreaModel2 { get; set; }
        public double FloorLikeAreaModel2 { get; set; }
        public SurfaceDomainRuntime? Runtime { get; set; }
    }


    internal sealed class AnalyticalWindowPatch
    {
        public Brep? PreviewGeometry { get; set; }
        public Mesh? PreviewMesh { get; set; }
        public Vector3d PreviewNormal { get; set; } = Vector3d.Unset;
        public double AreaModel2 { get; set; }
        public double TiltDegrees { get; set; }
        public double AzimuthDegrees { get; set; }
        public IReadOnlyDictionary<OrientationSector, double> AreaBySectorModel2 { get; set; }
            = new Dictionary<OrientationSector, double>();
        public IReadOnlyDictionary<int, double> AreaByDirectionalBandModel2 { get; set; }
            = new Dictionary<int, double>();
        public OpeningRepresentationKind Representation { get; set; }
        public SurfaceElementKind Kind { get; set; } = SurfaceElementKind.Window;
        public string LayoutSignature { get; set; } = string.Empty;
    }

    internal sealed class BoundaryPiece
    {
        public Brep Geometry { get; set; } = null!;
        public bool InProfile { get; set; }
        public double ProfileCoverage { get; set; }
    }

    internal sealed class VerticalSegmentPiece
    {
        public int SegmentIndex { get; set; }
        public Brep Geometry { get; set; } = null!;
    }

    internal static class GeometryAlgorithms
    {
        public static Brep? NormalizeSolid(Brep? source, double tolerance)
        {
            if (source == null || !source.IsValid) return null;
            Brep brep = source.DuplicateBrep();
            if (brep == null) return null;
            try { brep.Faces.SplitKinkyFaces(RhinoMath.ToRadians(1.0), true); }
            catch { }
            if (!brep.IsSolid)
            {
                try
                {
                    Brep? capped = brep.CapPlanarHoles(tolerance);
                    if (capped != null) brep = capped;
                }
                catch { }
            }
            if (!brep.IsValid || !brep.IsSolid) return null;
            if (brep.SolidOrientation == BrepSolidOrientation.Inward) brep.Flip();
            return brep;
        }

        private static Brep? NormalizeBooleanSolidPreserveVoids(Brep? source)
        {
            if (source == null || !source.IsValid) return null;
            Brep brep = source.DuplicateBrep();
            if (brep == null) return null;
            try { brep.Faces.SplitKinkyFaces(RhinoMath.ToRadians(1.0), true); }
            catch { }

            // Topology-safe zoning must never repair an open Boolean result by capping it.
            // On an atrium/courtyard section CapPlanarHoles can legally cap the inner loop
            // and thereby manufacture a positive solid inside the intended void.  A Boolean
            // result that is not already closed is therefore rejected fail-closed.
            if (!brep.IsValid || !brep.IsSolid) return null;
            if (brep.SolidOrientation == BrepSolidOrientation.Inward) brep.Flip();
            return brep;
        }

        public static Brep? NormalizeSurface(Brep? source)
        {
            if (source == null || !source.IsValid || source.Faces.Count == 0) return null;
            BrepFace? face = source.Faces
                .OrderByDescending(x => SafeArea(x.DuplicateFace(false)))
                .FirstOrDefault();
            return face?.DuplicateFace(false);
        }

        public static double SafeArea(Brep? geometry)
        {
            if (geometry == null) return 0.0;
            try { return AreaMassProperties.Compute(geometry)?.Area ?? 0.0; }
            catch { return 0.0; }
        }

        public static double SafeVolume(Brep? geometry)
        {
            if (geometry == null) return 0.0;
            try { return Math.Abs(VolumeMassProperties.Compute(geometry)?.Volume ?? 0.0); }
            catch { return 0.0; }
        }

        public static Point3d SafeCentroid(Brep geometry)
        {
            try
            {
                AreaMassProperties? area = AreaMassProperties.Compute(geometry);
                if (area != null && area.Centroid.IsValid) return area.Centroid;
            }
            catch { }
            return geometry.GetBoundingBox(true).Center;
        }

        public static double FloorAreaModel2(Brep zone, double tolerance)
        {
            if (zone == null || !zone.IsValid || !zone.IsSolid) return 0.0;
            BoundingBox box = zone.GetBoundingBox(true);
            if (!box.IsValid) return 0.0;

            // Phase 7.22 BC-01: floor area is an analytical property of the zone, not of a
            // particular Rhino cap-face ordering. Boolean/Split operations on tapered/free-form
            // solids can leave a valid zone while a single near-bottom section happens to cross a
            // trim/tolerance singularity. Probe several deterministic elevations before falling
            // back to projected near-bottom face area.
            double height = Math.Max(0.0, box.Max.Z - box.Min.Z);
            double sectionTolerance = Math.Max(tolerance * 5.0, 1.0e-8);
            double joinTolerance = Math.Max(tolerance * 10.0, 1.0e-8);
            double absoluteInset = Math.Max(tolerance * 50.0, height * 1.0e-6);
            if (height > tolerance * 100.0)
                absoluteInset = Math.Min(absoluteInset, height * 0.01);

            var probeOffsets = new List<double>
            {
                absoluteInset,
                Math.Max(absoluteInset, height * 1.0e-4),
                Math.Max(absoluteInset, height * 5.0e-4),
                Math.Max(absoluteInset, height * 1.0e-3),
                Math.Max(absoluteInset, height * 5.0e-3),
                Math.Max(absoluteInset, height * 1.0e-2),
            };
            foreach (double offset in probeOffsets
                         .Where(x => x > 0.0 && (height <= sectionTolerance || x < height * 0.10))
                         .Distinct()
                         .OrderBy(x => x))
            {
                double sectionArea = TryHorizontalSectionArea(box.Min.Z + offset);
                if (sectionArea > tolerance * tolerance) return sectionArea;
            }

            // Orientation-independent fallback. Only faces spatially belonging to the lower
            // neighbourhood are eligible; otherwise sloped wall/roof faces could be counted merely
            // because their normals have a vertical component. abs(normal.Z) deliberately removes
            // dependence on face orientation/reversal after Rhino Boolean operations.
            double bottomDepth = Math.Max(tolerance * 100.0, height * 0.05);
            double bottomLimit = box.Min.Z + Math.Min(Math.Max(bottomDepth, absoluteInset * 2.0), Math.Max(height * 0.25, bottomDepth));
            double projected = 0.0;
            foreach (BrepFace face in zone.Faces)
            {
                Brep faceBrep = face.DuplicateFace(false);
                BoundingBox faceBox = faceBrep.GetBoundingBox(true);
                Point3d centroid = SafeCentroid(faceBrep);
                if (!faceBox.IsValid || centroid.Z > bottomLimit) continue;

                Vector3d normal = MeanFaceNormal(face, tolerance);
                double verticalShare = Math.Abs(normal.Z);
                if (verticalShare <= BoundaryRoleRules.DefaultWallNormalZTolerance) continue;
                double area = SafeArea(faceBrep);
                projected += area * verticalShare;
            }
            return projected;

            double TryHorizontalSectionArea(double sectionZ)
            {
                Curve[]? sectionCurves = null;
                Point3d[]? sectionPoints = null;
                try
                {
                    Intersection.BrepPlane(
                        zone,
                        new Plane(new Point3d(0.0, 0.0, sectionZ), Vector3d.ZAxis),
                        sectionTolerance,
                        out sectionCurves,
                        out sectionPoints);
                }
                catch { }

                if (sectionCurves == null || sectionCurves.Length == 0) return 0.0;
                try
                {
                    Curve[] joined = Curve.JoinCurves(sectionCurves, joinTolerance);
                    Brep[]? regions = Brep.CreatePlanarBreps(joined, joinTolerance);
                    return regions?.Where(x => x != null && x.IsValid).Sum(SafeArea) ?? 0.0;
                }
                catch { return 0.0; }
            }
        }

        public static Brep CreateBand(BoundingBox box, double z0, double z1, double tolerance)
        {
            double margin = Math.Max(1.0, Math.Max(box.Diagonal.Length * 0.03, tolerance * 100.0));
            return Brep.CreateFromBox(new BoundingBox(
                new Point3d(box.Min.X - margin, box.Min.Y - margin, z0),
                new Point3d(box.Max.X + margin, box.Max.Y + margin, z1)));
        }

        public static IReadOnlyList<Brep> IntersectSolidWithBand(
            Brep solid,
            BoundingBox box,
            double z0,
            double z1,
            double tolerance,
            bool preserveTopologicalVoids = false)
        {
            if (!(z1 > z0 + tolerance)) return Array.Empty<Brep>();
            Brep band = CreateBand(box, z0, z1, tolerance);
            Brep[]? raw = null;
            try { raw = Brep.CreateBooleanIntersection(solid, band, tolerance); }
            catch { }
            if (raw == null) return Array.Empty<Brep>();
            return raw
                .Select(x => preserveTopologicalVoids
                    ? NormalizeBooleanSolidPreserveVoids(x)
                    : NormalizeSolid(x, tolerance))
                .Where(x => x != null)
                .Cast<Brep>()
                .ToArray();
        }

        private static bool RequiresTopologySafeBandIntersection(
            Brep solid,
            IReadOnlyList<double> boundaries,
            double tolerance)
        {
            if (solid == null || boundaries == null || boundaries.Count < 2) return false;
            if (solid.Faces.Any(face => face.Loops.Count > 1)) return true;

            // A source Brep can contain an atrium/courtyard even when no individual source
            // face exposes an inner trim (for example after prior Boolean fragmentation).
            // Probe each storey interval at its mid-height.  Multiple closed section loops or
            // a planar region with an inner loop are sufficient evidence that a generic
            // horizontal Split/Cap repair would be topologically unsafe.
            double sectionTolerance = Math.Max(tolerance * 5.0, 1.0e-9);
            for (int i = 0; i < boundaries.Count - 1; i++)
            {
                double z0 = boundaries[i];
                double z1 = boundaries[i + 1];
                if (!(z1 > z0 + sectionTolerance)) continue;
                double z = 0.5 * (z0 + z1);
                try
                {
                    Curve[]? curves;
                    Point3d[]? points;
                    if (!Intersection.BrepPlane(
                            solid,
                            new Plane(new Point3d(0.0, 0.0, z), Vector3d.ZAxis),
                            sectionTolerance,
                            out curves,
                            out points) || curves == null || curves.Length == 0)
                        continue;

                    Curve[] joined = Curve.JoinCurves(curves, sectionTolerance);
                    int closedLoops = joined.Count(x => x != null && x.IsClosed);
                    if (closedLoops > 1) return true;

                    Brep[]? regions = Brep.CreatePlanarBreps(joined, sectionTolerance);
                    if (regions != null && regions.Any(region =>
                        region != null && region.IsValid && region.Faces.Any(face => face.Loops.Count > 1)))
                        return true;
                }
                catch { }
            }
            return false;
        }

        public static IReadOnlyList<VerticalSegmentPiece> SplitSolidIntoVerticalSegments(
            Brep solid,
            BoundingBox box,
            IReadOnlyList<double> segmentBoundaries,
            double tolerance,
            out bool fallbackUsed,
            out bool topologySafeBandBooleanUsed)
        {
            fallbackUsed = false;
            topologySafeBandBooleanUsed = false;
            if (solid == null || segmentBoundaries == null || segmentBoundaries.Count < 2)
                return Array.Empty<VerticalSegmentPiece>();

            double[] boundaries = segmentBoundaries
                .Where(x => !double.IsNaN(x) && !double.IsInfinity(x))
                .OrderBy(x => x)
                .ToArray();
            if (boundaries.Length < 2) return Array.Empty<VerticalSegmentPiece>();

            // HOTFIX12 atrium/courtyard route. A horizontal Split followed by generic
            // CapPlanarHoles can cap nested section loops independently and thereby create
            // a false slab or even a phantom zone inside an atrium void. Closed Boolean
            // intersection with one vertical band at a time preserves the source solid's
            // positive/negative topology. The detector checks both face trims and actual
            // horizontal section topology because prior Boolean fragmentation can hide inner
            // loops from the source-face representation.
            bool topologySensitive = RequiresTopologySafeBandIntersection(solid, boundaries, tolerance);
            if (topologySensitive)
            {
                topologySafeBandBooleanUsed = true;
                var topologySafe = new List<VerticalSegmentPiece>();
                for (int segment = 0; segment < boundaries.Length - 1; segment++)
                {
                    IReadOnlyList<Brep> pieces = IntersectSolidWithBand(
                        solid, box, boundaries[segment], boundaries[segment + 1], tolerance,
                        preserveTopologicalVoids: true);
                    foreach (Brep piece in pieces)
                        topologySafe.Add(new VerticalSegmentPiece { SegmentIndex = segment, Geometry = piece });
                }
                return topologySafe;
            }

            var cutters = new List<Brep>();
            double margin = Math.Max(1.0, Math.Max(box.Diagonal.Length * 0.02, tolerance * 100.0));
            for (int i = 1; i < boundaries.Length - 1; i++)
            {
                double z = boundaries[i];
                if (z <= box.Min.Z + tolerance * 2.0 || z >= box.Max.Z - tolerance * 2.0)
                    continue;
                Brep? cutter = CreateHorizontalCutter(box, z, margin, tolerance);
                if (cutter != null) cutters.Add(cutter);
            }

            if (cutters.Count == 0)
            {
                Brep? copy = NormalizeSolid(solid.DuplicateBrep(), tolerance);
                if (copy == null) return Array.Empty<VerticalSegmentPiece>();
                int segment = LocateVerticalSegment(boundaries, copy.GetBoundingBox(true).Center.Z, tolerance);
                return segment < 0
                    ? Array.Empty<VerticalSegmentPiece>()
                    : new[] { new VerticalSegmentPiece { SegmentIndex = segment, Geometry = copy } };
            }

            Brep[]? split = null;
            try { split = solid.Split(cutters, tolerance); }
            catch { split = null; }

            if (split != null && split.Length > 0)
            {
                var exact = new List<VerticalSegmentPiece>();
                bool valid = true;
                double zTolerance = Math.Max(tolerance * 20.0, 1.0e-8);
                foreach (Brep raw in split)
                {
                    Brep? piece = NormalizeSolid(raw, tolerance);
                    if (piece == null) { valid = false; break; }
                    BoundingBox pieceBox = piece.GetBoundingBox(true);
                    for (int i = 1; i < boundaries.Length - 1; i++)
                    {
                        double z = boundaries[i];
                        if (pieceBox.Min.Z < z - zTolerance && pieceBox.Max.Z > z + zTolerance)
                        {
                            valid = false;
                            break;
                        }
                    }
                    if (!valid) break;
                    int segment = LocateVerticalSegment(boundaries, pieceBox.Center.Z, tolerance);
                    if (segment < 0) { valid = false; break; }
                    exact.Add(new VerticalSegmentPiece { SegmentIndex = segment, Geometry = piece });
                }
                if (valid && exact.Count > 0) return exact;
            }

            // Conservative fallback retained for geometries that Rhino cannot split
            // with all horizontal cutters in one operation.
            fallbackUsed = true;
            var fallback = new List<VerticalSegmentPiece>();
            for (int segment = 0; segment < boundaries.Length - 1; segment++)
            {
                IReadOnlyList<Brep> pieces = IntersectSolidWithBand(
                    solid, box, boundaries[segment], boundaries[segment + 1], tolerance);
                foreach (Brep piece in pieces)
                    fallback.Add(new VerticalSegmentPiece { SegmentIndex = segment, Geometry = piece });
            }
            return fallback;
        }

        private static Brep? CreateHorizontalCutter(
            BoundingBox box,
            double z,
            double margin,
            double tolerance)
        {
            try
            {
                return Brep.CreateFromCornerPoints(
                    new Point3d(box.Min.X - margin, box.Min.Y - margin, z),
                    new Point3d(box.Max.X + margin, box.Min.Y - margin, z),
                    new Point3d(box.Max.X + margin, box.Max.Y + margin, z),
                    new Point3d(box.Min.X - margin, box.Max.Y + margin, z),
                    tolerance);
            }
            catch { return null; }
        }

        private static int LocateVerticalSegment(
            IReadOnlyList<double> boundaries,
            double z,
            double tolerance)
        {
            for (int i = 0; i < boundaries.Count - 1; i++)
            {
                bool last = i == boundaries.Count - 2;
                if (z >= boundaries[i] - tolerance &&
                    (z < boundaries[i + 1] - tolerance || (last && z <= boundaries[i + 1] + tolerance)))
                    return i;
            }
            return -1;
        }

        public static IReadOnlyList<Brep> SplitSurfaceAtGround(
            Brep surface,
            double groundElevationModel,
            double tolerance) => SplitSurfaceAtElevation(surface, groundElevationModel, tolerance);

        /// <summary>
        /// Splits a boundary surface at a horizontal elevation.  The EAW integration uses this not only
        /// at terrain level but also at terrain - 1.5 m so B 8110-6-1 Table 6 ground-contact
        /// temperature-correction classes are geometrically explicit rather than inferred from a
        /// mixed-depth wall.
        /// </summary>
        public static IReadOnlyList<Brep> SplitSurfaceAtElevation(
            Brep surface,
            double elevationModel,
            double tolerance)
        {
            if (surface == null || surface.Faces.Count == 0) return Array.Empty<Brep>();
            BoundingBox box = surface.GetBoundingBox(true);
            if (box.Min.Z >= elevationModel - tolerance ||
                box.Max.Z <= elevationModel + tolerance)
                return new[] { surface };

            Curve[]? curves = null;
            Point3d[]? points = null;
            try
            {
                Intersection.BrepPlane(
                    surface,
                    new Plane(new Point3d(0.0, 0.0, elevationModel), Vector3d.ZAxis),
                    tolerance,
                    out curves,
                    out points);
            }
            catch { }
            if (curves == null || curves.Length == 0) return new[] { surface };

            Brep? split = null;
            try { split = surface.Faces[0].Split(curves, tolerance); }
            catch { }
            if (split == null || split.Faces.Count <= 1) return new[] { surface };
            return split.Faces.Select(x => x.DuplicateFace(false)).Where(x => x.IsValid).ToArray();
        }

        public static OrientationProfile AnalyzeOrientation(
            Brep surface,
            double northAngleDegrees,
            int sectorCount,
            double tolerance,
            double minimumWallTiltDegrees = 60.0,
            Brep? ownerSolid = null,
            double outwardProbeDistanceModel = 0.0)
        {
            if (surface == null) throw new ArgumentNullException(nameof(surface));
            if (surface.Faces.Count == 0)
                throw new ArgumentException("Orientation analysis requires a Brep with at least one face.", nameof(surface));

            sectorCount = Math.Max(1, Math.Min(72, sectorCount));
            var areaBySector = new Dictionary<OrientationSector, double>();
            var areaByBand = new Dictionary<int, double>();
            double wallNormalZTolerance = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
            Vector3d weightedNormal = Vector3d.Zero;
            double wallArea = 0.0;
            double roofArea = 0.0;
            double floorArea = 0.0;
            double totalArea = 0.0;
            var runtimeCells = new List<SurfaceDomainRuntimeCell>();
            int runtimeCellKey = 0;

            bool handledExactly = false;
            bool? reverseCurvedNormalsAgainstOwner = null;
            if (surface.Faces.Count == 1)
            {
                BrepFace planarFace = surface.Faces[0];
                Plane plane;
                if (planarFace.TryGetPlane(out plane, Math.Max(tolerance * 5.0, 1.0e-9)))
                {
                    Vector3d normal = plane.Normal;
                    if (planarFace.OrientationIsReversed) normal.Reverse();
                    if (!normal.Unitize()) normal = MeanFaceNormal(planarFace, tolerance);
                    double area = SafeArea(surface);
                    if (area > tolerance * tolerance)
                    {
                        AddSample(normal, area);
                        handledExactly = true;
                    }
                }
            }

            // Curved surfaces require local-normal integration. Planar surfaces do
            // not: meshing them is unnecessary and was a major runtime cost for the
            // common box/storey case.
            if (!handledExactly)
            {
                Mesh[]? meshes = null;
                try
                {
                    MeshingParameters mp = MeshingParameters.FastRenderMesh;
                    mp.SimplePlanes = true;
                    mp.RefineGrid = false;
                    meshes = Mesh.CreateFromBrep(surface, mp);
                }
                catch { }

                if (meshes != null)
                {
                    // Phase 6.13 Hotfix 7: BrepFace orientation is not sufficient evidence for
                    // the analytical side of a strongly trimmed/concave facade. The former
                    // curved path could therefore cache every cell with the inward normal and
                    // rotate N<->S / E<->W by exactly 180 degrees even though planar facades
                    // were correct. Resolve the global face sign against the owning closed zone
                    // solid from real render-mesh support points before role/azimuth/band data
                    // are committed. The render mesh is reused below; no second meshing pass is
                    // introduced.
                    if (ownerSolid != null && ownerSolid.IsSolid)
                    {
                        reverseCurvedNormalsAgainstOwner = ResolveCurvedAnalyticalNormalReverse(
                            surface,
                            ownerSolid,
                            meshes,
                            outwardProbeDistanceModel,
                            tolerance,
                            out _);
                    }

                    foreach (Mesh mesh in meshes)
                    {
                        if (mesh == null || !mesh.IsValid) continue;
                        for (int i = 0; i < mesh.Faces.Count; i++)
                        {
                            MeshFace f = mesh.Faces[i];
                            Point3d a = ToPoint(mesh.Vertices[f.A]);
                            Point3d b = ToPoint(mesh.Vertices[f.B]);
                            Point3d c = ToPoint(mesh.Vertices[f.C]);
                            AddTriangle(a, b, c);
                            if (f.IsQuad)
                            {
                                Point3d d = ToPoint(mesh.Vertices[f.D]);
                                AddTriangle(a, c, d);
                            }
                        }
                    }
                }
            }

            if (totalArea <= tolerance * tolerance)
            {
                BrepFace face = surface.Faces[0];
                Vector3d normal = MeanFaceNormal(face, tolerance);
                double area = SafeArea(surface);
                AddSample(normal, area);
            }

            Vector3d mean = weightedNormal;
            if (!mean.Unitize()) mean = Vector3d.ZAxis;
            // Public geometry tilt is the unsigned angle from the horizontal plane and therefore
            // must remain within [0,90] for both upward- and downward-facing surfaces.  The sign
            // of mean.Z is retained separately in MeanNormal and is still used for Roof/Floor role
            // classification; only the reported tilt is normalized here.
            double tilt = Math.Acos(Clamp(Math.Abs(mean.Z), 0.0, 1.0)) * 180.0 / Math.PI;
            double azimuth = Angle360(Math.Atan2(mean.X, mean.Y) * 180.0 / Math.PI - northAngleDegrees);

            BoundaryRole role = BoundaryRoleRules.ClassifyAreaShares(
                wallArea,
                roofArea,
                floorArea,
                BoundaryRoleRules.DefaultDominanceFraction);

            OrientationSector primary = areaBySector.Count == 0
                ? OrientationSector.Unknown
                : areaBySector.OrderByDescending(x => x.Value).First().Key;

            return new OrientationProfile
            {
                Role = role,
                TiltDegrees = tilt,
                AzimuthDegrees = azimuth,
                PrimarySector = primary,
                MeanNormal = mean,
                AreaBySectorModel2 = areaBySector,
                AreaByDirectionalBandModel2 = areaByBand,
                WallLikeAreaModel2 = wallArea,
                RoofLikeAreaModel2 = roofArea,
                FloorLikeAreaModel2 = floorArea,
                Runtime = runtimeCells.Count == 0 ? null : new SurfaceDomainRuntime
                {
                    Cells = runtimeCells.ToArray(),
                    MeanNormal = mean,
                    IntegratedAreaModel2 = totalArea,
                    ReverseFaceNormalsAgainstOwner = reverseCurvedNormalsAgainstOwner
                }
            };

            void AddTriangle(Point3d a, Point3d b, Point3d c)
            {
                Vector3d cross = Vector3d.CrossProduct(b - a, c - a);
                double twiceArea = cross.Length;
                if (twiceArea <= tolerance * tolerance) return;
                Vector3d normal = cross;
                if (!normal.Unitize()) return;

                // Render meshes do not guarantee the same winding as the source
                // BrepFace. Align every integration triangle to the zone-owned
                // outward surface normal before using it for role/orientation.
                if (surface.Faces.Count > 0)
                {
                    Point3d centroid = new Point3d(
                        (a.X + b.X + c.X) / 3.0,
                        (a.Y + b.Y + c.Y) / 3.0,
                        (a.Z + b.Z + c.Z) / 3.0);
                    BrepFace sourceFace = surface.Faces[0];
                    double u;
                    double v;
                    if (sourceFace.ClosestPoint(centroid, out u, out v))
                    {
                        Vector3d reference = sourceFace.NormalAt(u, v);
                        if (sourceFace.OrientationIsReversed) reference.Reverse();
                        if (reference.Unitize() && Vector3d.Multiply(normal, reference) < 0.0)
                            normal.Reverse();
                    }
                }

                // BrepFace.NormalAt follows the face orientation, but a trimmed curved face can
                // still be globally inward relative to the owning zone. Apply the independently
                // verified owner-solid sign before this normal reaches role classification,
                // directional WWR allocation, surface azimuth or solar orientation.
                if (reverseCurvedNormalsAgainstOwner == true)
                    normal.Reverse();

                double triangleArea = 0.5 * twiceArea;
                BoundaryRole localRole = BoundaryRoleRules.ClassifyNormal(normal.Z, wallNormalZTolerance);
                OrientationSector localSector = localRole == BoundaryRole.Wall
                    ? FacadeSectorFromNormal(normal, northAngleDegrees, 8)
                    : OrientationSector.Horizontal;
                int localBand = localRole == BoundaryRole.Wall
                    ? DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount)
                    : -1;
                runtimeCells.Add(new SurfaceDomainRuntimeCell
                {
                    Key = runtimeCellKey++,
                    A = a,
                    B = b,
                    C = c,
                    Centroid = new Point3d((a.X + b.X + c.X) / 3.0, (a.Y + b.Y + c.Y) / 3.0, (a.Z + b.Z + c.Z) / 3.0),
                    Normal = normal,
                    AreaModel2 = triangleArea,
                    Role = localRole,
                    DirectionalBand = localBand,
                    Sector = localSector
                });
                AddSample(normal, triangleArea);
            }

            void AddSample(Vector3d normal, double area)
            {
                if (!(area > 0.0)) return;
                totalArea += area;
                weightedNormal += normal * area;
                BoundaryRole sampleRole = BoundaryRoleRules.ClassifyNormal(normal.Z, wallNormalZTolerance);
                if (sampleRole == BoundaryRole.Roof) roofArea += area;
                else if (sampleRole == BoundaryRole.Floor) floorArea += area;
                else wallArea += area;
                OrientationSector sector = sampleRole == BoundaryRole.Wall
                    ? FacadeSectorFromNormal(normal, northAngleDegrees, 8)
                    : OrientationSector.Horizontal;
                double current;
                areaBySector.TryGetValue(sector, out current);
                areaBySector[sector] = current + area;
                if (sampleRole == BoundaryRole.Wall)
                {
                    int band = DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount);
                    areaByBand.TryGetValue(band, out double bandArea);
                    areaByBand[band] = bandArea + area;
                }
            }
        }

        /// <summary>
        /// Resolves whether normals following the current BrepFace orientation must be reversed
        /// to point out of the owning closed zone solid. Curved/trimmed support points are taken
        /// from the already-created render mesh, not from a UV grid, so concave and heavily
        /// trimmed facades do not silently retain an inward face orientation.
        /// </summary>
        private static bool? ResolveCurvedAnalyticalNormalReverse(
            Brep surface,
            Brep ownerSolid,
            IReadOnlyList<Mesh> meshes,
            double probeDistanceModel,
            double tolerance,
            out double confidence)
        {
            confidence = 0.0;
            if (surface == null || surface.Faces.Count == 0 ||
                ownerSolid == null || !ownerSolid.IsSolid || meshes == null || meshes.Count == 0)
                return null;

            BrepFace sourceFace = surface.Faces[0];
            double probe = Math.Max(
                probeDistanceModel,
                Math.Max(tolerance * 20.0, 1.0e-7));
            int outwardVotes = 0;
            int inwardVotes = 0;
            int attempts = 0;

            int totalFaces = meshes.Where(x => x != null && x.IsValid).Sum(x => x.Faces.Count);
            int stride = Math.Max(1, totalFaces / 24);
            int globalFaceIndex = 0;

            foreach (Mesh mesh in meshes)
            {
                if (mesh == null || !mesh.IsValid) continue;
                for (int i = 0; i < mesh.Faces.Count; i++, globalFaceIndex++)
                {
                    if (globalFaceIndex % stride != 0) continue;
                    MeshFace f = mesh.Faces[i];
                    Point3d point = f.IsQuad
                        ? Average(
                            ToPoint(mesh.Vertices[f.A]),
                            ToPoint(mesh.Vertices[f.B]),
                            ToPoint(mesh.Vertices[f.C]),
                            ToPoint(mesh.Vertices[f.D]))
                        : Average(
                            ToPoint(mesh.Vertices[f.A]),
                            ToPoint(mesh.Vertices[f.B]),
                            ToPoint(mesh.Vertices[f.C]));
                    if (!point.IsValid) continue;

                    double u;
                    double v;
                    if (!sourceFace.ClosestPoint(point, out u, out v)) continue;
                    if (sourceFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Vector3d normal = sourceFace.NormalAt(u, v);
                    if (sourceFace.OrientationIsReversed) normal.Reverse();
                    if (!normal.IsValid || !normal.Unitize()) continue;

                    attempts++;
                    int direction = ProbeSolidNormalDirection(ownerSolid, sourceFace.PointAt(u, v), normal, probe, tolerance);
                    if (direction == 0)
                        direction = ProbeSolidNormalDirection(ownerSolid, sourceFace.PointAt(u, v), normal, probe * 4.0, tolerance);
                    if (direction > 0) outwardVotes++;
                    else if (direction < 0) inwardVotes++;

                    int decisiveVotes = outwardVotes + inwardVotes;
                    // A BrepFace has one global orientation. Three consistent spatial probes are
                    // sufficient to establish its sign; stop early to keep the curved hot path
                    // cheap. Conflicting samples receive a few more opportunities before majority
                    // resolution below.
                    if (decisiveVotes >= 3 && (outwardVotes == 0 || inwardVotes == 0))
                        break;
                    if (decisiveVotes >= 7 || attempts >= 24)
                        break;
                }
                int votes = outwardVotes + inwardVotes;
                if ((votes >= 3 && (outwardVotes == 0 || inwardVotes == 0)) || votes >= 7 || attempts >= 24)
                    break;
            }

            if (outwardVotes + inwardVotes == 0)
            {
                // Last-resort area-centroid probe. Unlike the old UV-grid-only orientation pass,
                // failure remains explicit (null) rather than assuming the current face side.
                Point3d centroid = SafeCentroid(surface);
                double u;
                double v;
                if (centroid.IsValid && sourceFace.ClosestPoint(centroid, out u, out v))
                {
                    Vector3d normal = sourceFace.NormalAt(u, v);
                    if (sourceFace.OrientationIsReversed) normal.Reverse();
                    if (normal.IsValid && normal.Unitize())
                    {
                        int direction = ProbeSolidNormalDirection(ownerSolid, sourceFace.PointAt(u, v), normal, probe, tolerance);
                        if (direction == 0)
                            direction = ProbeSolidNormalDirection(ownerSolid, sourceFace.PointAt(u, v), normal, probe * 4.0, tolerance);
                        if (direction > 0) outwardVotes++;
                        else if (direction < 0) inwardVotes++;
                    }
                }
            }

            int totalVotes = outwardVotes + inwardVotes;
            if (totalVotes == 0) return null;
            confidence = Math.Max(outwardVotes, inwardVotes) / (double)totalVotes;
            if (outwardVotes == inwardVotes || confidence < 0.60) return null;
            return inwardVotes > outwardVotes;
        }

        private static int ProbeSolidNormalDirection(
            Brep ownerSolid,
            Point3d point,
            Vector3d normal,
            double distance,
            double tolerance)
        {
            if (ownerSolid == null || !ownerSolid.IsSolid || !point.IsValid ||
                !normal.IsValid || !normal.Unitize())
                return 0;
            try
            {
                bool plusInside = ownerSolid.IsPointInside(
                    point + normal * distance,
                    Math.Max(tolerance, 1.0e-9),
                    true);
                bool minusInside = ownerSolid.IsPointInside(
                    point - normal * distance,
                    Math.Max(tolerance, 1.0e-9),
                    true);
                if (!plusInside && minusInside) return 1;
                if (plusInside && !minusInside) return -1;
            }
            catch { }
            return 0;
        }

        private static Point3d Average(Point3d a, Point3d b, Point3d c)
            => new Point3d(
                (a.X + b.X + c.X) / 3.0,
                (a.Y + b.Y + c.Y) / 3.0,
                (a.Z + b.Z + c.Z) / 3.0);

        private static Point3d Average(Point3d a, Point3d b, Point3d c, Point3d d)
            => new Point3d(
                (a.X + b.X + c.X + d.X) / 4.0,
                (a.Y + b.Y + c.Y + d.Y) / 4.0,
                (a.Z + b.Z + c.Z + d.Z) / 4.0);

        public static int DirectionalBandIndexFromNormal(Vector3d normal, double northAngleDegrees, int bandCount)
        {
            Vector3d n = normal;
            if (!n.Unitize()) return 0;
            int count = Math.Max(1, Math.Min(72, bandCount));
            if (count == 1) return 0;
            double azimuth = Angle360(Math.Atan2(n.X, n.Y) * 180.0 / Math.PI - northAngleDegrees);
            double width = 360.0 / count;
            return ((int)Math.Floor((azimuth + 0.5 * width) / width)) % count;
        }

        public static string DirectionalBandLabel(int bandIndex, int bandCount)
        {
            int count = Math.Max(1, Math.Min(72, bandCount));
            int index = ((bandIndex % count) + count) % count;
            if (count == 1) return "All";
            if (count == 4) return new[] { "N", "E", "S", "W" }[index];
            if (count == 8) return new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[index];
            double centre = index * 360.0 / count;
            return $"S{index + 1}@{centre:0.#}°";
        }

        /// <summary>
        /// General surface orientation. Near-horizontal geometry is reported as Horizontal.
        /// Use FacadeSectorFromNormal when the local role has already been classified as Wall:
        /// a deliberately inclined wall may have |n.Z| > cos(45°) and must still retain an
        /// azimuthal facade sector rather than being re-labelled as horizontal/non-wall.
        /// </summary>
        public static OrientationSector SectorFromNormal(Vector3d normal, double northAngleDegrees, int sectorCount)
        {
            Vector3d n = normal;
            if (!n.Unitize()) return OrientationSector.Unknown;
            if (Math.Abs(n.Z) >= 0.7071067811865476) return OrientationSector.Horizontal;
            return FacadeSectorFromNormal(n, northAngleDegrees, sectorCount);
        }

        /// <summary>
        /// Azimuthal orientation for geometry already known to be wall-like. This intentionally
        /// has no horizontal cut-off: role classification owns the wall/roof/floor decision.
        /// Keeping these two semantics separate prevents valid inclined free-form wall cells from
        /// appearing as BC_WINDOW_NONWALL_COVERAGE merely because their tilt is below 45°.
        /// </summary>
        public static OrientationSector FacadeSectorFromNormal(Vector3d normal, double northAngleDegrees, int sectorCount)
        {
            Vector3d n = normal;
            if (!n.Unitize()) return OrientationSector.Unknown;
            double horizontalLength = Math.Sqrt(n.X * n.X + n.Y * n.Y);
            if (horizontalLength <= 1.0e-12) return OrientationSector.Unknown;
            double azimuth = Angle360(Math.Atan2(n.X, n.Y) * 180.0 / Math.PI - northAngleDegrees);
            if (sectorCount == 8)
            {
                OrientationSector[] sectors =
                {
                    OrientationSector.N, OrientationSector.NE, OrientationSector.E, OrientationSector.SE,
                    OrientationSector.S, OrientationSector.SW, OrientationSector.W, OrientationSector.NW
                };
                int index = ((int)Math.Floor((azimuth + 22.5) / 45.0)) % 8;
                return sectors[index];
            }
            if (azimuth < 45.0 || azimuth >= 315.0) return OrientationSector.N;
            if (azimuth < 135.0) return OrientationSector.E;
            if (azimuth < 225.0) return OrientationSector.S;
            return OrientationSector.W;
        }

        public static Brep OrientSurfaceToReference(Brep surface, Vector3d referenceNormal, double tolerance = 1.0e-9)
        {
            if (surface == null) throw new ArgumentNullException(nameof(surface));
            if (surface.Faces.Count == 0) return surface;
            Vector3d reference = referenceNormal;
            if (!reference.Unitize()) return surface;
            Vector3d current = MeanFaceNormal(surface.Faces[0], tolerance);
            if (Vector3d.Multiply(current, reference) < 0.0)
                surface.Flip();
            return surface;
        }

        public static Vector3d MeanFaceNormal(BrepFace face)
            => MeanFaceNormal(face, 1.0e-9);

        public static Vector3d MeanFaceNormal(BrepFace face, double tolerance)
        {
            if (face == null) return Vector3d.ZAxis;
            Interval u = face.Domain(0);
            Interval v = face.Domain(1);

            // HOTFIX12: use the same geometric tolerance that identified the face as
            // planar.  The previous hard-coded 1e-9 tolerance could fail on a perfectly
            // usable Rhino cap, after which an annular face had no valid UV/centroid
            // sample and fell through to +Z.  That inverted all lower automatic caps into
            // Roofs and produced floor=0 for atrium buildings.
            Plane planar;
            double planeTolerance = Math.Max(Math.Abs(tolerance), 1.0e-9);
            if (face.TryGetPlane(out planar, planeTolerance))
            {
                Vector3d planarNormal = planar.Normal;
                if (face.OrientationIsReversed) planarNormal.Reverse();
                if (planarNormal.Unitize()) return planarNormal;
            }

            Vector3d sum = Vector3d.Zero;
            int count = 0;
            double[] values = { 0.2, 0.5, 0.8 };
            foreach (double a in values)
            {
                foreach (double b in values)
                {
                    double uu = u.ParameterAt(a);
                    double vv = v.ParameterAt(b);
                    if (face.IsPointOnFace(uu, vv) == PointFaceRelation.Exterior) continue;
                    Vector3d normal = face.NormalAt(uu, vv);
                    if (face.OrientationIsReversed) normal.Reverse();
                    if (!normal.Unitize()) continue;
                    sum += normal;
                    count++;
                }
            }
            if (count > 0 && sum.Unitize()) return sum;

            // Trimmed triangular or highly concave faces may contain none of the
            // regular UV samples. Use the exact area centroid projected back to the
            // source face before falling back to a global axis.
            try
            {
                Brep piece = face.DuplicateFace(false);
                AreaMassProperties? properties = AreaMassProperties.Compute(piece);
                if (properties != null && properties.Centroid.IsValid)
                {
                    double centroidU;
                    double centroidV;
                    if (face.ClosestPoint(properties.Centroid, out centroidU, out centroidV))
                    {
                        Vector3d normal = face.NormalAt(centroidU, centroidV);
                        if (face.OrientationIsReversed) normal.Reverse();
                        if (normal.Unitize()) return normal;
                    }
                }
            }
            catch { }
            return Vector3d.ZAxis;
        }

        public static IReadOnlyList<Point3d> SampleFace(Brep surface, int grid)
        {
            var result = new List<Point3d>();
            if (surface == null || surface.Faces.Count == 0) return result;
            BrepFace face = surface.Faces[0];
            Interval u = face.Domain(0);
            Interval v = face.Domain(1);
            int n = Math.Max(2, grid);
            for (int i = 0; i < n; i++)
            {
                double uu = u.ParameterAt((i + 0.5) / n);
                for (int j = 0; j < n; j++)
                {
                    double vv = v.ParameterAt((j + 0.5) / n);
                    if (face.IsPointOnFace(uu, vv) == PointFaceRelation.Exterior) continue;
                    Point3d point = face.PointAt(uu, vv);
                    if (point.IsValid) result.Add(point);
                }
            }
            Point3d centroid = SafeCentroid(surface);
            if (centroid.IsValid)
            {
                double cu;
                double cv;
                if (face.ClosestPoint(centroid, out cu, out cv) &&
                    face.IsPointOnFace(cu, cv) != PointFaceRelation.Exterior)
                    result.Add(face.PointAt(cu, cv));
            }

            // A narrow ring-shaped or strongly concave trimmed face can still yield too few
            // UV samples for robust adjacency coverage. Fall back to render-mesh face
            // centroids only in that rare case. This is intentionally not the normal hot path.
            if (result.Count < 4)
            {
                try
                {
                    Mesh[]? meshes = Mesh.CreateFromBrep(surface, MeshingParameters.FastRenderMesh);
                    if (meshes != null)
                    {
                        foreach (Mesh mesh in meshes)
                        {
                            if (mesh == null || !mesh.IsValid) continue;
                            for (int fi = 0; fi < mesh.Faces.Count && result.Count < Math.Max(12, n * n); fi++)
                            {
                                MeshFace mf = mesh.Faces[fi];
                                Point3f a = mesh.Vertices[mf.A];
                                Point3f b = mesh.Vertices[mf.B];
                                Point3f c = mesh.Vertices[mf.C];
                                Point3d p;
                                if (mf.IsQuad)
                                {
                                    Point3f d = mesh.Vertices[mf.D];
                                    p = new Point3d((a.X + b.X + c.X + d.X) * 0.25,
                                                    (a.Y + b.Y + c.Y + d.Y) * 0.25,
                                                    (a.Z + b.Z + c.Z + d.Z) * 0.25);
                                }
                                else
                                {
                                    p = new Point3d((a.X + b.X + c.X) / 3.0,
                                                    (a.Y + b.Y + c.Y) / 3.0,
                                                    (a.Z + b.Z + c.Z) / 3.0);
                                }
                                if (p.IsValid) result.Add(p);
                            }
                        }
                    }
                }
                catch { }
            }
            return result;
        }

        public static double CoincidenceFraction(
            Brep query,
            Brep target,
            double maximumDistanceModel,
            bool requireOppositeNormals)
        {
            if (query == null || target == null || query.Faces.Count == 0 || target.Faces.Count == 0)
                return 0.0;
            IReadOnlyList<Point3d> samples = SampleFace(query, 4);
            if (samples.Count == 0) return 0.0;
            Vector3d queryNormal = MeanFaceNormal(query.Faces[0], Math.Max(maximumDistanceModel, 1.0e-9));
            BoundingBox queryBox = query.GetBoundingBox(true);
            double searchDistance = Math.Max(maximumDistanceModel, 1.0e-9);

            // First search individual nearby faces. This is much faster and more
            // predictable than Brep.ClosestPoint against a complete closed solid,
            // especially for a storey face that is known to originate from one of
            // the host building faces.
            var candidateFaces = new List<BrepFace>();
            foreach (BrepFace face in target.Faces)
            {
                Brep faceGeometry = face.DuplicateFace(false);
                if (!BoundingBoxesNear(queryBox, faceGeometry.GetBoundingBox(true), searchDistance * 2.0))
                    continue;
                Vector3d targetNormal = MeanFaceNormal(face, Math.Max(maximumDistanceModel, 1.0e-9));
                double alignment = Vector3d.Multiply(queryNormal, targetNormal);
                if (requireOppositeNormals)
                {
                    if (alignment > -0.60) continue;
                }
                else if (Math.Abs(alignment) < 0.60)
                {
                    continue;
                }
                candidateFaces.Add(face);
            }

            int matched = 0;
            foreach (Point3d point in samples)
            {
                bool pointMatched = false;
                foreach (BrepFace face in candidateFaces)
                {
                    double u;
                    double v;
                    if (!face.ClosestPoint(point, out u, out v)) continue;
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Point3d closest = face.PointAt(u, v);
                    if (!closest.IsValid || point.DistanceTo(closest) > searchDistance) continue;
                    pointMatched = true;
                    break;
                }

                if (!pointMatched && candidateFaces.Count == 0)
                {
                    Point3d closest = Point3d.Unset;
                    ComponentIndex component = ComponentIndex.Unset;
                    double s = 0.0;
                    double t = 0.0;
                    Vector3d normal = Vector3d.Unset;
                    bool ok = false;
                    try
                    {
                        ok = target.ClosestPoint(
                            point, out closest, out component, out s, out t,
                            searchDistance * 2.0, out normal);
                    }
                    catch { }
                    if (ok && closest.IsValid && point.DistanceTo(closest) <= searchDistance)
                    {
                        if (!requireOppositeNormals || (normal.Unitize() && Vector3d.Multiply(queryNormal, normal) <= -0.75))
                            pointMatched = true;
                    }
                }

                if (pointMatched) matched++;
            }
            return matched / (double)samples.Count;
        }

        public static double OpposingNormalFraction(
            Brep query,
            Brep target,
            double maximumDistanceModel,
            int grid = 4)
        {
            if (query == null || target == null || query.Faces.Count == 0 || target.Faces.Count == 0)
                return 0.0;
            BrepFace queryFace = query.Faces[0];
            BrepFace targetFace = target.Faces[0];
            Interval du = queryFace.Domain(0);
            Interval dv = queryFace.Domain(1);
            int n = Math.Max(2, grid);
            int valid = 0;
            int opposing = 0;
            double distance = Math.Max(maximumDistanceModel, 1.0e-9);
            for (int iu = 0; iu < n; iu++)
            {
                double u = du.ParameterAt((iu + 0.5) / n);
                for (int iv = 0; iv < n; iv++)
                {
                    double v = dv.ParameterAt((iv + 0.5) / n);
                    if (queryFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Point3d point = queryFace.PointAt(u, v);
                    Vector3d queryNormal = queryFace.NormalAt(u, v);
                    if (queryFace.OrientationIsReversed) queryNormal.Reverse();
                    if (!point.IsValid || !queryNormal.Unitize()) continue;

                    double tu;
                    double tv;
                    if (!targetFace.ClosestPoint(point, out tu, out tv)) continue;
                    if (targetFace.IsPointOnFace(tu, tv) == PointFaceRelation.Exterior) continue;
                    Point3d closest = targetFace.PointAt(tu, tv);
                    if (!closest.IsValid || closest.DistanceTo(point) > distance) continue;
                    Vector3d targetNormal = targetFace.NormalAt(tu, tv);
                    if (targetFace.OrientationIsReversed) targetNormal.Reverse();
                    if (!targetNormal.Unitize()) continue;
                    valid++;
                    if (Vector3d.Multiply(queryNormal, targetNormal) <= -0.60) opposing++;
                }
            }
            return valid > 0 ? opposing / (double)valid : 0.0;
        }

        public static Brep OrientSurfaceOutwardFromSolid(
            Brep surface,
            Brep ownerSolid,
            double probeDistanceModel,
            double tolerance,
            out double confidence)
        {
            confidence = 0.0;
            if (surface == null) throw new ArgumentNullException(nameof(surface));
            if (ownerSolid == null || !ownerSolid.IsSolid || surface.Faces.Count == 0)
                return surface;

            BrepFace face = surface.Faces[0];
            Interval du = face.Domain(0);
            Interval dv = face.Domain(1);
            int outwardVotes = 0;
            int inwardVotes = 0;
            double probe = Math.Max(probeDistanceModel, Math.Max(tolerance * 20.0, 1.0e-7));

            void Vote(Point3d point, Vector3d normal)
            {
                if (!point.IsValid || !normal.Unitize()) return;
                int direction = ProbeDirection(point, normal, probe);
                if (direction == 0) direction = ProbeDirection(point, normal, probe * 4.0);
                if (direction > 0) outwardVotes++;
                else if (direction < 0) inwardVotes++;
            }

            int ProbeDirection(Point3d point, Vector3d normal, double distance)
            {
                bool plusInside;
                bool minusInside;
                try
                {
                    plusInside = ownerSolid.IsPointInside(
                        point + normal * distance,
                        Math.Max(tolerance, 1.0e-9),
                        true);
                    minusInside = ownerSolid.IsPointInside(
                        point - normal * distance,
                        Math.Max(tolerance, 1.0e-9),
                        true);
                }
                catch
                {
                    return 0;
                }
                if (!plusInside && minusInside) return 1;
                if (plusInside && !minusInside) return -1;
                return 0;
            }

            // Fast path for the overwhelmingly common architectural case: one
            // planar trimmed face.  The former 5x5 IsPointInside probe grid caused
            // thousands of expensive solid-containment calls for multi-storey
            // buildings although a planar face has one invariant normal.  Probe
            // the area centroid first and only fall back to four UV quarter points
            // when the centroid lies outside a strongly trimmed face.
            Plane planar;
            bool planarFace = face.TryGetPlane(out planar, Math.Max(tolerance * 5.0, 1.0e-9));
            if (planarFace)
            {
                Point3d centroid = SafeCentroid(surface);
                double cu;
                double cv;
                if (centroid.IsValid && face.ClosestPoint(centroid, out cu, out cv) &&
                    face.IsPointOnFace(cu, cv) != PointFaceRelation.Exterior)
                {
                    Vector3d normal = face.NormalAt(cu, cv);
                    if (face.OrientationIsReversed) normal.Reverse();
                    Vote(face.PointAt(cu, cv), normal);
                }
                if (outwardVotes + inwardVotes == 0)
                {
                    double[] q = { 0.25, 0.75 };
                    foreach (double fu in q)
                    foreach (double fv in q)
                    {
                        double u = du.ParameterAt(fu);
                        double v = dv.ParameterAt(fv);
                        if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                        Vector3d normal = face.NormalAt(u, v);
                        if (face.OrientationIsReversed) normal.Reverse();
                        Vote(face.PointAt(u, v), normal);
                    }
                }
            }
            else
            {
                const int grid = 3;
                for (int iu = 0; iu < grid; iu++)
                {
                    double u = du.ParameterAt((iu + 0.5) / grid);
                    for (int iv = 0; iv < grid; iv++)
                    {
                        double v = dv.ParameterAt((iv + 0.5) / grid);
                        if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                        Point3d point = face.PointAt(u, v);
                        Vector3d normal = face.NormalAt(u, v);
                        if (face.OrientationIsReversed) normal.Reverse();
                        Vote(point, normal);
                    }
                }
            }

            if (outwardVotes + inwardVotes == 0)
            {
                Point3d centroid = SafeCentroid(surface);
                double u;
                double v;
                if (centroid.IsValid && face.ClosestPoint(centroid, out u, out v))
                {
                    Vector3d normal = face.NormalAt(u, v);
                    if (face.OrientationIsReversed) normal.Reverse();
                    Vote(face.PointAt(u, v), normal);
                }
            }

            int votes = outwardVotes + inwardVotes;
            if (votes == 0) return surface;
            confidence = Math.Max(outwardVotes, inwardVotes) / (double)votes;
            if (inwardVotes > outwardVotes) surface.Flip();
            return surface;
        }


        /// <summary>
        /// Tests whether an already outward-oriented zone boundary is also part of
        /// the exterior shell of the parent building solid.  This distinguishes a
        /// real terrace/roof from an artificial horizontal storey cut without an
        /// expensive sampled surface-to-solid coincidence calculation.
        /// </summary>
        public static bool IsExteriorBoundaryOfSolid(
            Brep surface,
            Brep ownerSolid,
            Vector3d outwardNormal,
            double probeDistanceModel,
            double tolerance,
            out double confidence)
        {
            confidence = 0.0;
            if (surface == null || ownerSolid == null || !ownerSolid.IsSolid || surface.Faces.Count == 0)
                return false;

            BrepFace face = surface.Faces[0];
            Point3d centroid = SafeCentroid(surface);
            double u;
            double v;
            if (!centroid.IsValid || !face.ClosestPoint(centroid, out u, out v))
                return false;
            Point3d point = face.PointAt(u, v);
            Vector3d normal = outwardNormal;
            if (!normal.IsValid || !normal.Unitize())
            {
                normal = face.NormalAt(u, v);
                if (face.OrientationIsReversed) normal.Reverse();
                if (!normal.Unitize()) return false;
            }

            double probe = Math.Max(probeDistanceModel, Math.Max(tolerance * 20.0, 1.0e-7));
            bool plusInside;
            bool minusInside;
            try
            {
                plusInside = ownerSolid.IsPointInside(point + normal * probe, Math.Max(tolerance, 1.0e-9), true);
                minusInside = ownerSolid.IsPointInside(point - normal * probe, Math.Max(tolerance, 1.0e-9), true);
            }
            catch
            {
                return false;
            }
            if (!plusInside && minusInside)
            {
                confidence = 1.0;
                return true;
            }
            if (plusInside && minusInside)
            {
                confidence = 1.0;
                return false;
            }

            // One larger probe handles model tolerances and very thin local
            // details without reverting to the old 25-sample coincidence route.
            try
            {
                plusInside = ownerSolid.IsPointInside(point + normal * probe * 4.0, Math.Max(tolerance, 1.0e-9), true);
                minusInside = ownerSolid.IsPointInside(point - normal * probe * 4.0, Math.Max(tolerance, 1.0e-9), true);
            }
            catch
            {
                return false;
            }
            confidence = 0.5;
            return !plusInside && minusInside;
        }

        public static bool IsPlanarHorizontal(Brep surface, double tolerance, out double elevation)
        {
            elevation = double.NaN;
            if (surface == null || surface.Faces.Count == 0) return false;
            Plane plane;
            if (!surface.Faces[0].TryGetPlane(out plane, Math.Max(tolerance * 5.0, 1.0e-9))) return false;
            Vector3d normal = plane.Normal;
            if (!normal.Unitize() || Math.Abs(normal.Z) < 0.9995) return false;
            elevation = plane.OriginZ;
            return true;
        }

        public static bool AreParallelPlanarSurfaces(Brep first, Brep second, double tolerance)
        {
            if (first == null || second == null || first.Faces.Count == 0 || second.Faces.Count == 0) return false;
            Plane a;
            Plane b;
            if (!first.Faces[0].TryGetPlane(out a, Math.Max(tolerance * 5.0, 1.0e-9)) ||
                !second.Faces[0].TryGetPlane(out b, Math.Max(tolerance * 5.0, 1.0e-9))) return false;
            return Math.Abs(Vector3d.Multiply(a.Normal, b.Normal)) >= 0.999;
        }

        public static bool TryPlanarContactProfile(
            Brep first,
            Brep second,
            double maximumGapModel,
            double tolerance,
            out Brep? profileOnFirst,
            out Brep? profileOnSecond,
            bool requireOppositeNormals = true)
        {
            profileOnFirst = null;
            profileOnSecond = null;
            if (first == null || second == null || first.Faces.Count == 0 || second.Faces.Count == 0)
                return false;
            BrepFace a = first.Faces[0];
            BrepFace b = second.Faces[0];
            Plane pa;
            Plane pb;
            double planeTolerance = Math.Max(tolerance * 5.0, 1.0e-9);
            if (!a.TryGetPlane(out pa, planeTolerance) || !b.TryGetPlane(out pb, planeTolerance))
                return false;
            Vector3d na = MeanFaceNormal(a, tolerance);
            Vector3d nb = MeanFaceNormal(b, tolerance);
            double alignment = Vector3d.Multiply(na, nb);
            if (requireOppositeNormals)
            {
                if (alignment > -0.80) return false;
            }
            else if (Math.Abs(alignment) < 0.80) return false;
            double signedGap = Math.Abs(pa.DistanceTo(pb.Origin));
            if (signedGap > maximumGapModel + tolerance * 10.0) return false;

            profileOnFirst = LargestProjectedOverlapPiece(first, second, maximumGapModel, tolerance);
            profileOnSecond = LargestProjectedOverlapPiece(second, first, maximumGapModel, tolerance);
            if (profileOnFirst == null || profileOnSecond == null) return false;
            return SafeArea(profileOnFirst) > tolerance * tolerance &&
                   SafeArea(profileOnSecond) > tolerance * tolerance;
        }

        private static Brep? LargestProjectedOverlapPiece(
            Brep target,
            Brep reference,
            double maximumGapModel,
            double tolerance)
        {
            if (target == null || reference == null || target.Faces.Count == 0 || reference.Faces.Count == 0)
                return null;
            BrepFace targetFace = target.Faces[0];
            BrepFace referenceFace = reference.Faces[0];
            Plane targetPlane;
            Plane referencePlane;
            if (!targetFace.TryGetPlane(out targetPlane, tolerance * 5.0) ||
                !referenceFace.TryGetPlane(out referencePlane, tolerance * 5.0)) return null;

            Vector3d translation = targetPlane.ClosestPoint(referencePlane.Origin) - referencePlane.Origin;
            var cutters = new List<Curve>();
            foreach (BrepLoop loop in referenceFace.Loops)
            {
                try
                {
                    Curve? curve = loop.To3dCurve();
                    if (curve == null) continue;
                    Curve projected = curve.DuplicateCurve();
                    projected.Transform(Transform.Translation(translation));
                    cutters.Add(projected);
                }
                catch { }
            }

            Brep? split = null;
            if (cutters.Count > 0)
            {
                foreach (double factor in new[] { 1.0, 5.0, 20.0 })
                {
                    try { split = targetFace.Split(cutters, tolerance * factor); }
                    catch { split = null; }
                    if (split != null && split.Faces.Count > 1) break;
                }
            }
            if (split == null || split.Faces.Count == 0) split = target.DuplicateBrep();

            Brep? best = null;
            double bestArea = 0.0;
            foreach (BrepFace splitFace in split.Faces)
            {
                Brep piece = splitFace.DuplicateFace(false);
                double coverage = ProjectedCoverageAcrossGap(
                    piece, referenceFace, maximumGapModel, tolerance, 9);
                if (coverage < 0.55) continue;
                double area = SafeArea(piece);
                if (area > bestArea)
                {
                    best = piece;
                    bestArea = area;
                }
            }
            return best;
        }

        private static double ProjectedCoverageAcrossGap(
            Brep candidate,
            BrepFace referenceFace,
            double maximumGapModel,
            double tolerance,
            int grid)
        {
            IReadOnlyList<Point3d> points = SampleFace(candidate, Math.Max(3, grid));
            if (points.Count == 0) return 0.0;
            int inside = 0;
            double distance = maximumGapModel + tolerance * 20.0;
            foreach (Point3d point in points)
            {
                double u;
                double v;
                if (!referenceFace.ClosestPoint(point, out u, out v)) continue;
                if (referenceFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                Point3d closest = referenceFace.PointAt(u, v);
                if (closest.IsValid && closest.DistanceTo(point) <= distance) inside++;
            }
            return inside / (double)points.Count;
        }

        public static bool TryProjectSurfaceToHost(
            Brep source,
            Brep host,
            double maximumOffsetModel,
            double tolerance,
            out Brep? projected,
            out double matchedFraction)
        {
            projected = null;
            matchedFraction = 0.0;
            Brep? sourceProfile;
            Brep? hostProfile;
            if (TryPlanarContactProfile(
                    source, host, maximumOffsetModel, tolerance,
                    out sourceProfile, out hostProfile, false) && hostProfile != null)
            {
                projected = hostProfile;
                matchedFraction = 1.0;
                return true;
            }
            if (source == null || host == null || source.Faces.Count == 0 || host.Faces.Count == 0)
                return false;

            BrepFace hostFace = host.Faces[0];
            IReadOnlyList<Point3d> samples = SampleFace(source, 9);
            if (samples.Count == 0) return false;
            var uv = new List<Point2d>();
            foreach (Point3d point in samples)
            {
                double u;
                double v;
                if (!hostFace.ClosestPoint(point, out u, out v)) continue;
                if (hostFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                Point3d closest = hostFace.PointAt(u, v);
                if (!closest.IsValid || closest.DistanceTo(point) > maximumOffsetModel + tolerance * 20.0) continue;
                uv.Add(new Point2d(u, v));
            }
            matchedFraction = uv.Count / (double)samples.Count;
            if (uv.Count < 4 || matchedFraction < 0.20) return false;

            Interval du = hostFace.Domain(0);
            Interval dv = hostFace.Domain(1);
            double u0 = Math.Max(du.Min, uv.Min(x => x.X));
            double u1 = Math.Min(du.Max, uv.Max(x => x.X));
            double v0 = Math.Max(dv.Min, uv.Min(x => x.Y));
            double v1 = Math.Min(dv.Max, uv.Max(x => x.Y));
            if (u1 - u0 <= Math.Max(du.Length * 1.0e-5, tolerance) ||
                v1 - v0 <= Math.Max(dv.Length * 1.0e-5, tolerance)) return false;
            Brep? patch = TrimSurfacePatch(hostFace.DuplicateSurface(), u0, u1, v0, v1);
            if (patch == null || !patch.IsValid || SafeArea(patch) <= tolerance * tolerance) return false;
            projected = OrientSurfaceToReference(patch, MeanFaceNormal(hostFace, tolerance), tolerance);
            return true;
        }

        public static IReadOnlyList<BoundaryPiece> SplitByProfile(
            Brep target,
            Brep profile,
            double tolerance)
        {
            if (target == null || profile == null || target.Faces.Count == 0 || profile.Faces.Count == 0)
                return Array.Empty<BoundaryPiece>();
            var cutters = new List<Curve>();
            foreach (BrepLoop loop in profile.Faces[0].Loops)
            {
                try
                {
                    Curve? curve = loop.To3dCurve();
                    if (curve != null) cutters.Add(curve);
                }
                catch { }
            }
            Brep? split = null;
            if (cutters.Count > 0)
            {
                foreach (double factor in new[] { 1.0, 5.0, 20.0 })
                {
                    try { split = target.Faces[0].Split(cutters, tolerance * factor); }
                    catch { split = null; }
                    if (split != null && split.Faces.Count > 1) break;
                }
            }
            if (split == null || split.Faces.Count == 0) split = target.DuplicateBrep();

            var result = new List<BoundaryPiece>();
            foreach (BrepFace face in split.Faces)
            {
                Brep piece = face.DuplicateFace(false);
                double coverage = ProjectedCoverage(piece, profile, tolerance, 11);
                result.Add(new BoundaryPiece
                {
                    Geometry = piece,
                    InProfile = coverage >= 0.70,
                    ProfileCoverage = coverage
                });
            }
            return result;
        }

        public static double ProjectedCoverage(Brep candidate, Brep reference, double tolerance, int grid)
        {
            if (candidate == null || reference == null || candidate.Faces.Count == 0 || reference.Faces.Count == 0)
                return 0.0;
            BrepFace a = candidate.Faces[0];
            BrepFace b = reference.Faces[0];
            IReadOnlyList<Point3d> points = SampleFace(candidate, Math.Max(3, grid));
            if (points.Count == 0) return 0.0;
            int inside = 0;
            foreach (Point3d point in points)
            {
                double u;
                double v;
                if (!b.ClosestPoint(point, out u, out v)) continue;
                if (b.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                Point3d closest = b.PointAt(u, v);
                if (closest.DistanceTo(point) <= Math.Max(tolerance * 20.0, 1.0e-6)) inside++;
            }
            return inside / (double)points.Count;
        }

        public static Brep? BestCoplanarFace(IEnumerable<Brep> solids, Plane plane, double tolerance)
        {
            Brep? best = null;
            double bestArea = 0.0;
            foreach (Brep solid in solids)
            {
                if (solid == null) continue;
                foreach (BrepFace face in solid.Faces)
                {
                    Plane candidate;
                    if (!face.TryGetPlane(out candidate, tolerance * 10.0)) continue;
                    if (Math.Abs(Vector3d.Multiply(candidate.Normal, plane.Normal)) < 0.999) continue;
                    if (Math.Abs(plane.DistanceTo(candidate.Origin)) > tolerance * 30.0) continue;
                    Brep geometry = face.DuplicateFace(false);
                    double area = SafeArea(geometry);
                    if (area > bestArea)
                    {
                        best = geometry;
                        bestArea = area;
                    }
                }
            }
            return best;
        }

        public static bool BoundingBoxesNear(BoundingBox a, BoundingBox b, double gap)
        {
            if (!a.IsValid || !b.IsValid) return false;
            return !(a.Max.X < b.Min.X - gap || a.Min.X > b.Max.X + gap ||
                     a.Max.Y < b.Min.Y - gap || a.Min.Y > b.Max.Y + gap ||
                     a.Max.Z < b.Min.Z - gap || a.Min.Z > b.Max.Z + gap);
        }

        public static bool IsBelowGround(Brep surface, double groundElevationModel, double tolerance)
        {
            BoundingBox box = surface.GetBoundingBox(true);
            return box.Max.Z <= groundElevationModel + Math.Max(tolerance * 20.0, 1.0e-7);
        }

        private readonly struct Rect2d
        {
            public Rect2d(double minX, double maxX, double minY, double maxY)
            {
                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
            }

            public double MinX { get; }
            public double MaxX { get; }
            public double MinY { get; }
            public double MaxY { get; }
            public double Width => Math.Max(0.0, MaxX - MinX);
            public double Height => Math.Max(0.0, MaxY - MinY);
            public double Area => Width * Height;
            public Point2d Center => new Point2d(0.5 * (MinX + MaxX), 0.5 * (MinY + MaxY));
            public bool IsValid => Width > 0.0 && Height > 0.0;
        }

        public static bool IsPlanarSurface(Brep host, double tolerance)
        {
            if (host == null || host.Faces.Count != 1) return false;
            Plane plane;
            return host.Faces[0].TryGetPlane(out plane, Math.Max(tolerance * 5.0, 1.0e-9));
        }

        /// <summary>
        /// Phase 6.13 authoritative opening authoring route. Planar hosts retain exact local-2D
        /// rectangles; curved hosts use a conservative adaptive mesh mask. In both cases the
        /// analytical area is independent of preview-Brep metric reconstruction.
        /// </summary>
        public static IReadOnlyList<AnalyticalWindowPatch> CreateAnalyticalWindowPatchesForBand(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            bool splitAutomaticWindows,
            double modelToMetres,
            SurfaceDomainRuntime? runtime = null,
            double authoritativeHostAreaModel2 = double.NaN)
        {
            if (host == null || host.Faces.Count == 0 || targetAreaModel2 <= tolerance * tolerance)
                return Array.Empty<AnalyticalWindowPatch>();

            Plane planar;
            if (host.Faces.Count == 1 && host.Faces[0].TryGetPlane(out planar, Math.Max(tolerance * 5.0, 1.0e-9)))
            {
                Vector3d normal = MeanFaceNormal(host.Faces[0], tolerance);
                double wallTol = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
                if (BoundaryRoleRules.ClassifyNormal(normal.Z, wallTol) != BoundaryRole.Wall ||
                    DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount) != requiredBand)
                    return Array.Empty<AnalyticalWindowPatch>();

                IReadOnlyList<PlanarWindowPatchData> planarPatches = CreatePlanarWindowPatchData(
                    host, targetAreaModel2, tolerance, blockers, maximumModules, authoritativeHostAreaModel2,
                    splitAutomaticWindows, modelToMetres);
                if (planarPatches.Count == 0)
                    return Array.Empty<AnalyticalWindowPatch>();

                double tilt = Math.Acos(Clamp(Math.Abs(normal.Z), 0.0, 1.0)) * 180.0 / Math.PI;
                double azimuth = Angle360(Math.Atan2(normal.X, normal.Y) * 180.0 / Math.PI - northAngleDegrees);
                OrientationSector sector = FacadeSectorFromNormal(normal, northAngleDegrees, 8);
                var result = new List<AnalyticalWindowPatch>();
                int index = 0;
                foreach (PlanarWindowPatchData patch in planarPatches)
                {
                    double area = patch.AreaModel2;
                    if (!(area > tolerance * tolerance)) continue;
                    result.Add(new AnalyticalWindowPatch
                    {
                        PreviewGeometry = patch.Geometry,
                        PreviewNormal = normal,
                        AreaModel2 = area,
                        TiltDegrees = tilt,
                        AzimuthDegrees = azimuth,
                        AreaBySectorModel2 = new Dictionary<OrientationSector, double> { [sector] = area },
                        AreaByDirectionalBandModel2 = new Dictionary<int, double> { [requiredBand] = area },
                        Representation = OpeningRepresentationKind.PlanarExact2D,
                        LayoutSignature = $"P2D:{requiredBand}:{index++}:{area:R}:{patch.Rectangle.MinX:R}:{patch.Rectangle.MinY:R}:{patch.Rectangle.MaxX:R}:{patch.Rectangle.MaxY:R}"
                    });
                }
                return result;
            }

            return CreateCurvedAdaptiveWindowPatches(
                host, targetAreaModel2, tolerance, blockers, maximumModules,
                requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees,
                splitAutomaticWindows, modelToMetres, runtime, authoritativeHostAreaModel2);
        }

        private sealed class CurvedMaskCell
        {
            public Point3d A;
            public Point3d B;
            public Point3d C;
            public Point3d Centroid;
            public Vector3d Normal;
            public double Area;
            public int Band;
            public OrientationSector Sector;
            public double X;
            public double Y;
            public int Key;
        }

        private sealed class CurvedCarrierSample
        {
            public double DistanceModel;
            public double HorizontalParameter;
            public Point3d Point;
            public int DirectionalBand;
        }

        private sealed class CurvedCarrierRun
        {
            public double StartDistanceModel;
            public double EndDistanceModel;
            public double LengthModel => Math.Max(0.0, EndDistanceModel - StartDistanceModel);
        }

        /// <summary>
        /// Canonical horizontal carrier for a vertically extruded curved facade.  The carrier is
        /// sampled at mid-height and parameterized by physical arc length, not render-mesh order
        /// or local UV centroid order.  Identical storeys cut from one extrusion therefore resolve
        /// identical window phase even when Rhino changes trim/mesh tessellation between storeys.
        /// </summary>
        private sealed class CurvedRowCarrier
        {
            public BrepFace Face = null!;
            public int HorizontalDirection;
            public int VerticalDirection;
            public Interval HorizontalDomain;
            public Interval VerticalDomain;
            public bool ReverseHorizontal;
            /// <summary>
            /// True when BrepFace.NormalAt follows the opposite side from the owning-zone-corrected
            /// cached analytical cells.  This sign must be reused by every UV-band coverage test:
            /// otherwise a concave exterior face can resolve the carrier from corrected normals but
            /// reject every rectangular preview because the later UV sampler sees the opposite band.
            /// </summary>
            public bool ReverseFaceNormal;
            public double LengthModel;
            public double HeightModel;
            public IReadOnlyList<CurvedCarrierSample> Samples = Array.Empty<CurvedCarrierSample>();
            public IReadOnlyList<CurvedCarrierRun> Runs = Array.Empty<CurvedCarrierRun>();

            public double HorizontalParameterAtDistance(double distance)
            {
                if (Samples.Count == 0) return HorizontalDomain.Mid;
                double clamped = Math.Max(0.0, Math.Min(LengthModel, distance));
                CurvedCarrierSample first = Samples[0];
                if (clamped <= first.DistanceModel) return first.HorizontalParameter;
                for (int i = 1; i < Samples.Count; i++)
                {
                    CurvedCarrierSample b = Samples[i];
                    CurvedCarrierSample a = Samples[i - 1];
                    if (clamped > b.DistanceModel) continue;
                    double span = Math.Max(1.0e-12, b.DistanceModel - a.DistanceModel);
                    double t = (clamped - a.DistanceModel) / span;
                    return a.HorizontalParameter + (b.HorizontalParameter - a.HorizontalParameter) * t;
                }
                return Samples[^1].HorizontalParameter;
            }

            public Rect2d RectangleAt(double centreDistanceModel, double widthModel, double heightModel)
            {
                double halfWidth = 0.5 * Math.Max(0.0, widthModel);
                double h0 = HorizontalParameterAtDistance(centreDistanceModel - halfWidth);
                double h1 = HorizontalParameterAtDistance(centreDistanceModel + halfWidth);
                if (h1 < h0) (h0, h1) = (h1, h0);

                double heightFraction = HeightModel > 1.0e-12
                    ? Math.Min(0.96, Math.Max(0.0, heightModel / HeightModel))
                    : 0.0;
                double v0 = VerticalDomain.ParameterAt(0.5 - 0.5 * heightFraction);
                double v1 = VerticalDomain.ParameterAt(0.5 + 0.5 * heightFraction);
                if (v1 < v0) (v0, v1) = (v1, v0);

                return HorizontalDirection == 0
                    ? new Rect2d(h0, h1, v0, v1)
                    : new Rect2d(v0, v1, h0, h1);
            }

            public Point3d PointAt(double horizontalParameter, double verticalFraction)
            {
                double verticalParameter = VerticalDomain.ParameterAt(Math.Max(0.0, Math.Min(1.0, verticalFraction)));
                return HorizontalDirection == 0
                    ? Face.PointAt(horizontalParameter, verticalParameter)
                    : Face.PointAt(verticalParameter, horizontalParameter);
            }
        }

        private static IReadOnlyList<AnalyticalWindowPatch> CreateCurvedAdaptiveWindowPatches(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            bool splitAutomaticWindows,
            double modelToMetres,
            SurfaceDomainRuntime? runtime,
            double authoritativeHostAreaModel2)
        {
            // Phase 6.13: curved geometry is meshed/oriented once by AnalyzeOrientation.  The
            // cached cells are the authoritative spatial support for window masks; this routine
            // performs no Mesh.CreateFromBrep and no BrepFace.ClosestPoint on the normal path.
            SurfaceDomainRuntime? domain = runtime;
            if (domain == null || domain.Cells.Count == 0)
                domain = AnalyzeOrientation(host, northAngleDegrees, sectorCount, tolerance, minimumWallTiltDegrees).Runtime;
            if (domain == null || domain.Cells.Count == 0) return Array.Empty<AnalyticalWindowPatch>();

            IReadOnlyList<SurfaceDomainRuntimeCell> allWallCells = domain.Cells
                .Where(x => x.Role == BoundaryRole.Wall)
                .ToArray();
            double rawWallArea = allWallCells.Sum(x => x.AreaModel2);
            double hostArea = double.IsFinite(authoritativeHostAreaModel2) && authoritativeHostAreaModel2 > tolerance * tolerance
                ? authoritativeHostAreaModel2
                : rawWallArea;
            if (!(hostArea > tolerance * tolerance) || !(rawWallArea > tolerance * tolerance))
                return Array.Empty<AnalyticalWindowPatch>();
            // Runtime triangles come from a render mesh and therefore have a slightly different
            // integrated area than the exact Brep. Scale every wall-cell capacity onto the same
            // authoritative wall-like area basis used by GrossWallAreaByOrientationM2. This makes
            // opening-sector ownership and host-sector capacity directly comparable.
            double analyticalCellAreaScale = hostArea / rawWallArea;

            var blockerBoxes = (blockers ?? Array.Empty<Brep>())
                .Where(x => x != null && x.IsValid)
                .Select(x => x.GetBoundingBox(true))
                .Where(x => x.IsValid)
                .ToArray();

            IReadOnlyList<SurfaceDomainRuntimeCell> wallBandCells = allWallCells
                .Where(x => x.DirectionalBand == requiredBand)
                .ToArray();
            if (wallBandCells.Count == 0) return Array.Empty<AnalyticalWindowPatch>();

            // BC-02: the local layout frame belongs to the requested directional band. A mean
            // normal of the complete curved SurfaceDomain can point between facades and rotate the
            // opening mask onto the wrong side of a tapered/rounded host.
            Vector3d meanNormal = Vector3d.Zero;
            foreach (SurfaceDomainRuntimeCell cell in wallBandCells)
                meanNormal += cell.Normal * cell.AreaModel2;
            if (!meanNormal.Unitize()) meanNormal = domain.MeanNormal;
            if (!meanNormal.Unitize()) meanNormal = new Vector3d(0.0, 1.0, 0.0);
            Vector3d vertical = Vector3d.ZAxis - meanNormal * Vector3d.Multiply(Vector3d.ZAxis, meanNormal);
            if (!vertical.Unitize()) vertical = Vector3d.ZAxis;
            Vector3d horizontal = Vector3d.CrossProduct(vertical, meanNormal);
            if (!horizontal.Unitize()) horizontal = Vector3d.XAxis;

            double areaSum = wallBandCells.Sum(x => x.AreaModel2);
            Point3d origin = areaSum > tolerance * tolerance
                ? new Point3d(
                    wallBandCells.Sum(x => x.Centroid.X * x.AreaModel2) / areaSum,
                    wallBandCells.Sum(x => x.Centroid.Y * x.AreaModel2) / areaSum,
                    wallBandCells.Sum(x => x.Centroid.Z * x.AreaModel2) / areaSum)
                : wallBandCells[0].Centroid;

            var cells = wallBandCells.Select(cell =>
            {
                Vector3d rel = cell.Centroid - origin;
                return new CurvedMaskCell
                {
                    A = cell.A,
                    B = cell.B,
                    C = cell.C,
                    Centroid = cell.Centroid,
                    Normal = cell.Normal,
                    Area = cell.AreaModel2 * analyticalCellAreaScale,
                    Band = cell.DirectionalBand,
                    Sector = cell.Sector,
                    X = Vector3d.Multiply(rel, horizontal),
                    Y = Vector3d.Multiply(rel, vertical),
                    Key = cell.Key
                };
            }).ToList();

            bool IsBlocked(CurvedMaskCell cell)
            {
                foreach (BoundingBox box in blockerBoxes)
                {
                    double pad = Math.Max(tolerance * 20.0, 1.0e-6);
                    if (cell.Centroid.X >= box.Min.X - pad && cell.Centroid.X <= box.Max.X + pad &&
                        cell.Centroid.Y >= box.Min.Y - pad && cell.Centroid.Y <= box.Max.Y + pad &&
                        cell.Centroid.Z >= box.Min.Z - pad && cell.Centroid.Z <= box.Max.Z + pad)
                        return true;
                }
                return false;
            }

            List<CurvedMaskCell> available = cells.Where(x => !IsBlocked(x)).ToList();
            if (available.Count == 0) return Array.Empty<AnalyticalWindowPatch>();

            // The curved analytical mask is allowed to own only cached wall-like cells that are
            // not reserved by manual openings. Never silently fall back to blocked cells: doing
            // so would violate OpeningMask ⊂ WallLikeSubdomain even if the scalar area balance
            // happened to close. A spatial shortfall is surfaced to the engine instead.
            double availableArea = available.Sum(x => x.Area);
            // HOTFIX16: analytical cell capacities are already normalized onto the exact
            // wall-like host area above. Do not reserve an arbitrary 0.1 % safety margin here.
            // That margin made an exact 100 % WWR request fail deterministically on every curved
            // band (for example 41.69 of 41.74 m²) even though the cached cells represented the
            // complete wall-like subdomain. Clamp only to the actually unblocked normalized
            // capacity; numerical closure is handled by the scaled cell weights themselves.
            double target = Math.Min(targetAreaModel2, availableArea);
            if (!(target > tolerance * tolerance)) return Array.Empty<AnalyticalWindowPatch>();

            // A genuinely full-band glazing request is a curtain-wall condition, not a row of
            // punched windows separated by opaque gaps. In this special case the spatial mask
            // itself is the most faithful preview: shade the complete cached band without mesh
            // wires while keeping exact analytical area/orientation ownership on the normalized
            // cell weights. This also avoids false BC_WINDOW_PREVIEW_SUPPORT_SHORTFALL at 100 % WWR.
            double fullBandTolerance = Math.Max(tolerance * tolerance, availableArea * 5.0e-6);
            if (targetAreaModel2 >= availableArea - fullBandTolerance &&
                (blockers?.Count ?? 0) == 0)
            {
                IReadOnlyDictionary<OrientationSector, double> fullBandOwnership =
                    SurfaceAreaMath.AllocateFractionalOrientationOwnership(
                        available.OrderBy(x => x.Key)
                            .Select(x => new KeyValuePair<OrientationSector, double>(x.Sector, x.Area)),
                        target);
                double owned = fullBandOwnership.Values.Sum();
                if (owned > tolerance * tolerance)
                {
                    Vector3d fullNormal = Vector3d.Zero;
                    foreach (CurvedMaskCell cell in available) fullNormal += cell.Normal * cell.Area;
                    if (!fullNormal.Unitize()) fullNormal = meanNormal;
                    if (!fullNormal.Unitize()) fullNormal = new Vector3d(0.0, 1.0, 0.0);
                    Mesh? fullPreview = CreateCurvedMaskPreviewMesh(available);
                    double fullTilt = Math.Acos(Clamp(Math.Abs(fullNormal.Z), 0.0, 1.0)) * 180.0 / Math.PI;
                    double fullAzimuth = Angle360(Math.Atan2(fullNormal.X, fullNormal.Y) * 180.0 / Math.PI - northAngleDegrees);
                    return new[]
                    {
                        new AnalyticalWindowPatch
                        {
                            PreviewGeometry = null,
                            PreviewMesh = fullPreview,
                            PreviewNormal = fullNormal,
                            AreaModel2 = owned,
                            TiltDegrees = fullTilt,
                            AzimuthDegrees = fullAzimuth,
                            AreaBySectorModel2 = fullBandOwnership,
                            AreaByDirectionalBandModel2 = new Dictionary<int, double> { [requiredBand] = owned },
                            Representation = OpeningRepresentationKind.CurvedAdaptiveMask,
                            LayoutSignature = $"CAM16FULLBAND:{requiredBand}:{owned:R}:{available.Count}"
                        }
                    };
                }
            }

            // HOTFIX13: for a vertically extruded curved facade, author split automatic windows
            // from one deterministic physical arc-length carrier.  The former path selected the
            // nearest render-mesh cell for every module; because trim/mesh tessellation can differ
            // between otherwise identical storeys, the resulting horizontal phase looked random.
            // The carrier path is independent of mesh order and therefore repeats exactly between
            // equal storeys. Cached cells remain the analytical spatial support around each fixed
            // window centre, so calculation ownership and preview geometry stay co-located.
            BrepFace? deterministicFace = host.Faces.Count == 1 ? host.Faces[0] : null;
            if (splitAutomaticWindows && deterministicFace != null)
            {
                bool carrierResolved;
                if (TryCreateDeterministicCurvedRowPatches(
                        deterministicFace,
                        target,
                        tolerance,
                        blockers ?? Array.Empty<Brep>(),
                        maximumModules,
                        requiredBand,
                        northAngleDegrees,
                        sectorCount,
                        minimumWallTiltDegrees,
                        modelToMetres,
                        available,
                        meanNormal,
                        domain.ReverseFaceNormalsAgainstOwner,
                        out IReadOnlyList<AnalyticalWindowPatch> deterministicPatches,
                        out carrierResolved))
                    return deterministicPatches;

                // HOTFIX14: once a trimmed face has been positively identified as a vertical
                // extrusion-like facade, never fall back to the old mesh-centroid placement.
                // That fallback is geometry-order dependent and is exactly what produced a
                // different/random-looking window phase on otherwise identical storeys.
                // A failed deterministic authoring attempt is therefore returned fail-closed;
                // the engine preserves the analytical allocation and reports preview shortfall.
                if (carrierResolved)
                    return Array.Empty<AnalyticalWindowPatch>();
            }

            var used = new HashSet<int>();
            var result = new List<AnalyticalWindowPatch>();
            double assigned = 0.0;
            double minX = available.Min(x => x.X);
            double maxX = available.Max(x => x.X);
            double minY = available.Min(x => x.Y);
            double maxY = available.Max(x => x.Y);
            double spanX = Math.Max(maxX - minX, tolerance);
            double spanY = Math.Max(maxY - minY, tolerance);
            double centreY = 0.5 * (minY + maxY);
            double metresPerModel = double.IsFinite(modelToMetres) && modelToMetres > 1.0e-12 ? modelToMetres : 1.0;
            AutomaticWindowLayoutDecision layout = AutomaticWindowLayoutPolicy.Resolve(
                target * metresPerModel * metresPerModel,
                spanX * metresPerModel,
                spanY * metresPerModel,
                maximumModules,
                splitAutomaticWindows);
            int moduleCount = splitAutomaticWindows
                ? Math.Max(1, Math.Min(AutomaticWindowLayoutPolicy.AbsoluteMaximumModules, layout.ModuleCount))
                : 1;

            BrepFace? curvedFace = host.Faces.Count == 1 ? host.Faces[0] : null;
            var occupiedUv = curvedFace == null
                ? new List<Rect2d>()
                : BuildUvBlockerRects(curvedFace, blockers ?? Array.Empty<Brep>());

            for (int module = 0; module < moduleCount; module++)
            {
                double remaining = target - assigned;
                if (remaining <= Math.Max(tolerance * tolerance, target * 1.0e-9)) break;
                int left = moduleCount - module;
                double analyticalArea = remaining / Math.Max(1, left);
                double fx = (module + 0.5) / moduleCount;
                double seedX = minX + fx * spanX;

                CurvedMaskCell? seed = available
                    .Where(x => !used.Contains(x.Key))
                    .OrderBy(x => Math.Pow((x.X - seedX) / spanX, 2.0) + 0.35 * Math.Pow((x.Y - centreY) / spanY, 2.0))
                    .FirstOrDefault();
                if (seed == null)
                    seed = available.OrderBy(x => Math.Abs(x.X - seedX) + Math.Abs(x.Y - centreY)).First();

                var selected = available
                    .Where(x => !used.Contains(x.Key))
                    .OrderBy(x => Math.Pow((x.X - seed.X) / spanX, 2.0) + 0.55 * Math.Pow((x.Y - seed.Y) / spanY, 2.0))
                    .ToList();
                if (selected.Count == 0) selected = new List<CurvedMaskCell> { seed };

                var chosen = new List<CurvedMaskCell>();
                double previewArea = 0.0;
                foreach (CurvedMaskCell cell in selected)
                {
                    chosen.Add(cell);
                    previewArea += cell.Area;
                    used.Add(cell.Key);
                    // A preview cell may be only fractionally owned analytically, but the spatial
                    // support must never be smaller than the area assigned to this opening module.
                    // This is the key Phase 6.13 Hotfix 3 invariant that prevents a sector from
                    // owning more opening area than exists in the same wall-like host cells.
                    if (previewArea + tolerance * tolerance >= analyticalArea) break;
                }
                if (chosen.Count == 0) chosen.Add(seed);

                IReadOnlyDictionary<OrientationSector, double> sectorOwned =
                    SurfaceAreaMath.AllocateFractionalOrientationOwnership(
                        chosen.Select(x => new KeyValuePair<OrientationSector, double>(x.Sector, x.Area)),
                        analyticalArea);
                double ownedArea = sectorOwned.Values.Sum();
                if (!(ownedArea > tolerance * tolerance)) continue;

                var bandOwned = new Dictionary<int, double> { [requiredBand] = ownedArea };
                Vector3d weighted = Vector3d.Zero;
                foreach (CurvedMaskCell cell in chosen) weighted += cell.Normal * cell.Area;
                if (!weighted.Unitize()) weighted = meanNormal;
                double tilt = Math.Acos(Clamp(Math.Abs(weighted.Z), 0.0, 1.0)) * 180.0 / Math.PI;
                double azimuth = Angle360(Math.Atan2(weighted.X, weighted.Y) * 180.0 / Math.PI - northAngleDegrees);

                // Keep cached computational cells authoritative for area/orientation ownership,
                // but materialize a trim-aware surface-following quasi-rectangle for preview and
                // downstream shading geometry whenever the host permits it. This avoids exposing
                // render-mesh triangles as architectural windows on cylindrical/free-form facades.
                Brep? quasiRectangularPreview = null;
                Rect2d? previewUvRect = null;
                if (curvedFace != null)
                {
                    Brep? candidate = FindTrimAwareUvPatch(
                        curvedFace, ownedArea, tolerance, occupiedUv,
                        requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees,
                        seed.Centroid, layout.GapM / metresPerModel,
                        splitAutomaticWindows ? 0.98 : 0.20,
                        domain.ReverseFaceNormalsAgainstOwner == true,
                        out double geometricArea, out Rect2d? occupiedRect);
                    if (candidate != null && candidate.IsValid && occupiedRect.HasValue &&
                        geometricArea >= ownedArea * 0.90 && geometricArea <= ownedArea * 1.10)
                    {
                        quasiRectangularPreview = OrientSurfaceToReference(candidate, weighted, tolerance);
                        previewUvRect = TryMapBrepToUvRect(curvedFace, quasiRectangularPreview, out Rect2d actualRect)
                            ? actualRect
                            : occupiedRect.Value;
                        occupiedUv.Add(previewUvRect.Value);
                    }
                }

                Mesh? preview = quasiRectangularPreview == null && !splitAutomaticWindows
                    ? CreateFacetedPreviewMesh(chosen)
                    : null;
                string signature = string.Join(",", chosen.Select(x => x.Key).OrderBy(x => x));
                string geometrySignature = previewUvRect.HasValue
                    ? $":QRECT:{previewUvRect.Value.MinX:R}:{previewUvRect.Value.MinY:R}:{previewUvRect.Value.MaxX:R}:{previewUvRect.Value.MaxY:R}"
                    : ":FACETED";
                result.Add(new AnalyticalWindowPatch
                {
                    PreviewGeometry = quasiRectangularPreview,
                    PreviewMesh = preview,
                    PreviewNormal = weighted,
                    AreaModel2 = ownedArea,
                    TiltDegrees = tilt,
                    AzimuthDegrees = azimuth,
                    AreaBySectorModel2 = sectorOwned,
                    AreaByDirectionalBandModel2 = bandOwned,
                    Representation = OpeningRepresentationKind.CurvedAdaptiveMask,
                    LayoutSignature = $"CAM13Q:{requiredBand}:{module}:{ownedArea:R}:{signature}{geometrySignature}"
                });
                assigned += ownedArea;
            }

            // Do not scale the last curved patch to hide a spatial shortfall. Any remaining target
            // area is intentionally returned to the engine, which emits BC_WINDOW_MASK_CAPACITY_SHORTFALL.
            // This keeps analytical ownership bounded by the cached wall-like computational cells.
            return result;

            static Mesh? CreateFacetedPreviewMesh(IReadOnlyList<CurvedMaskCell> chosen)
            {
                try
                {
                    var mesh = new Mesh();
                    foreach (CurvedMaskCell cell in chosen)
                    {
                        Point3d pa = cell.A;
                        Point3d pb = cell.B;
                        Point3d pc = cell.C;
                        Vector3d winding = Vector3d.CrossProduct(pb - pa, pc - pa);
                        if (winding.IsValid && cell.Normal.IsValid && Vector3d.Multiply(winding, cell.Normal) < 0.0)
                            (pb, pc) = (pc, pb);
                        int a = mesh.Vertices.Add(pa.X, pa.Y, pa.Z);
                        int b = mesh.Vertices.Add(pb.X, pb.Y, pb.Z);
                        int c = mesh.Vertices.Add(pc.X, pc.Y, pc.Z);
                        mesh.Faces.AddFace(a, b, c);
                    }
                    mesh.Normals.ComputeNormals();
                    mesh.Compact();
                    return mesh.IsValid ? mesh : null;
                }
                catch { return null; }
            }
        }

        private static Mesh? CreateCurvedMaskPreviewMesh(IReadOnlyList<CurvedMaskCell> cells)
        {
            if (cells == null || cells.Count == 0) return null;
            try
            {
                var mesh = new Mesh();
                foreach (CurvedMaskCell cell in cells)
                {
                    Point3d pa = cell.A;
                    Point3d pb = cell.B;
                    Point3d pc = cell.C;
                    Vector3d winding = Vector3d.CrossProduct(pb - pa, pc - pa);
                    if (winding.IsValid && cell.Normal.IsValid && Vector3d.Multiply(winding, cell.Normal) < 0.0)
                        (pb, pc) = (pc, pb);
                    int a = mesh.Vertices.Add(pa.X, pa.Y, pa.Z);
                    int b = mesh.Vertices.Add(pb.X, pb.Y, pb.Z);
                    int c = mesh.Vertices.Add(pc.X, pc.Y, pc.Z);
                    mesh.Faces.AddFace(a, b, c);
                }
                mesh.Normals.ComputeNormals();
                mesh.Compact();
                return mesh.IsValid ? mesh : null;
            }
            catch { return null; }
        }

        private static bool TryCreateDeterministicCurvedRowPatches(
            BrepFace face,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            double modelToMetres,
            IReadOnlyList<CurvedMaskCell> availableCells,
            Vector3d fallbackNormal,
            bool? reverseFaceNormalsAgainstOwner,
            out IReadOnlyList<AnalyticalWindowPatch> patches,
            out bool carrierResolved)
        {
            patches = Array.Empty<AnalyticalWindowPatch>();
            carrierResolved = false;
            if (face == null || availableCells == null || availableCells.Count == 0 ||
                !(targetAreaModel2 > tolerance * tolerance))
                return false;

            // Resolve deterministic eligibility from the underlying surface derivatives first.
            // If it is an extrusion-like facade, carrierResolved remains true even when a later
            // trim/panel construction step fails; the caller then fails closed instead of falling
            // back to render-mesh-centroid placement.
            carrierResolved = IsVerticalExtrusionLikeSurface(face, tolerance);
            if (!carrierResolved) return false;

            if (!TryBuildCurvedRowCarrier(
                    face, availableCells, requiredBand, northAngleDegrees, sectorCount,
                    minimumWallTiltDegrees, tolerance, reverseFaceNormalsAgainstOwner,
                    out CurvedRowCarrier carrier))
                return false;

            double metresPerModel = double.IsFinite(modelToMetres) && modelToMetres > 1.0e-12
                ? modelToMetres
                : 1.0;
            double totalRunLength = carrier.Runs.Sum(x => x.LengthModel);
            if (!(totalRunLength > tolerance) || !(carrier.HeightModel > tolerance))
                return false;

            var occupiedUv = BuildUvBlockerRects(face, blockers ?? Array.Empty<Brep>());
            var usedCells = new HashSet<int>();
            var result = new List<AnalyticalWindowPatch>();
            int remainingModuleCap = Math.Max(1, Math.Min(AutomaticWindowLayoutPolicy.AbsoluteMaximumModules, maximumModules));
            double remainingTarget = targetAreaModel2;
            double remainingRunLength = totalRunLength;
            int globalModule = 0;

            for (int runIndex = 0; runIndex < carrier.Runs.Count; runIndex++)
            {
                CurvedCarrierRun run = carrier.Runs[runIndex];
                if (!(run.LengthModel > tolerance) || !(remainingTarget > tolerance * tolerance)) continue;
                int resultStartIndex = result.Count;

                bool lastRun = runIndex == carrier.Runs.Count - 1;
                double runTarget = lastRun || remainingRunLength <= tolerance
                    ? remainingTarget
                    : remainingTarget * run.LengthModel / remainingRunLength;
                int runCap = lastRun
                    ? remainingModuleCap
                    : Math.Max(1, Math.Min(remainingModuleCap,
                        (int)Math.Round(remainingModuleCap * run.LengthModel / Math.Max(remainingRunLength, tolerance))));

                // HOTFIX14: storey Boolean trims can perturb lengths/areas by tiny kernel-scale
                // amounts even when every storey is cut from the same extrusion. Quantize only
                // the *layout decision* inputs to architectural precision so a threshold cannot
                // flip the module count/phase between identical floors. Analytical ownership
                // below continues to use the unrounded runTarget.
                double layoutTargetM2 = QuantizeLayoutValue(runTarget * metresPerModel * metresPerModel, 1.0e-4);
                double layoutRunLengthM = QuantizeLayoutValue(run.LengthModel * metresPerModel, 1.0e-3);
                double layoutHeightM = QuantizeLayoutValue(carrier.HeightModel * metresPerModel, 1.0e-3);
                AutomaticWindowLayoutDecision layout = AutomaticWindowLayoutPolicy.Resolve(
                    layoutTargetM2,
                    layoutRunLengthM,
                    layoutHeightM,
                    runCap,
                    true);
                int moduleCount = Math.Max(1, Math.Min(runCap, layout.ModuleCount));
                double moduleAreaModel2 = runTarget / moduleCount;
                double widthModel = layout.PreferredWidthM / metresPerModel;
                double heightModel = layout.PreferredHeightM / metresPerModel;
                double[] centreDistancesM = AutomaticWindowLayoutPolicy.ResolveModuleCentreDistancesM(
                    layout, layoutRunLengthM);

                // If Resolve had to fall back to a single module, centre it in the run. Otherwise
                // use the exact equal-edge/equal-inter-window spacing resolved by the policy.
                for (int module = 0; module < moduleCount; module++)
                {
                    double localCentreM = module < centreDistancesM.Length
                        ? centreDistancesM[module]
                        : 0.5 * run.LengthModel * metresPerModel;
                    double centreDistance = run.StartDistanceModel + localCentreM / metresPerModel;
                    centreDistance = Math.Max(run.StartDistanceModel + 0.5 * widthModel,
                        Math.Min(run.EndDistanceModel - 0.5 * widthModel, centreDistance));

                    Rect2d rect = carrier.RectangleAt(centreDistance, widthModel, heightModel);
                    double uvMarginU = Math.Abs(face.Domain(0).Length) * 0.0015;
                    double uvMarginV = Math.Abs(face.Domain(1).Length) * 0.0015;
                    bool rectAvailable = rect.IsValid &&
                                         !RectOverlapsAny(rect, occupiedUv, uvMarginU, uvMarginV) &&
                                         UvRectangleFullyInsideFace(face, rect);

                    Brep? preview = null;
                    double geometricArea = 0.0;
                    if (rectAvailable)
                    {
                        var coverage = EstimateTrimAwareUvArea(
                            face, rect, requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees,
                            carrier.ReverseFaceNormal);
                        if (coverage.Area > tolerance * tolerance && coverage.BandCoverage >= 0.98 - 1.0e-9)
                        {
                            Brep? candidate = CreateTrimAwareFacePatch(face, rect, tolerance);
                            geometricArea = candidate == null ? 0.0 : SafeArea(candidate);
                            if (candidate != null && candidate.IsValid && candidate.Faces.Count == 1 &&
                                candidate.Faces[0].Loops.Count == 1 &&
                                geometricArea >= moduleAreaModel2 * 0.82 &&
                                geometricArea <= moduleAreaModel2 * 1.18)
                            {
                                preview = candidate;
                                occupiedUv.Add(rect);
                            }
                        }
                    }

                    double horizontalParameter = carrier.HorizontalParameterAtDistance(centreDistance);
                    Point3d centrePoint = carrier.PointAt(horizontalParameter, 0.5);
                    List<CurvedMaskCell> selected = availableCells
                        .Where(x => !usedCells.Contains(x.Key))
                        .OrderBy(x => x.Centroid.DistanceToSquared(centrePoint))
                        .ThenBy(x => x.Key)
                        .ToList();
                    if (selected.Count == 0) break;

                    var chosen = new List<CurvedMaskCell>();
                    double supportArea = 0.0;
                    foreach (CurvedMaskCell cell in selected)
                    {
                        chosen.Add(cell);
                        supportArea += cell.Area;
                        usedCells.Add(cell.Key);
                        if (supportArea + tolerance * tolerance >= moduleAreaModel2) break;
                    }
                    if (chosen.Count == 0) break;

                    IReadOnlyDictionary<OrientationSector, double> sectorOwned =
                        SurfaceAreaMath.AllocateFractionalOrientationOwnership(
                            chosen.Select(x => new KeyValuePair<OrientationSector, double>(x.Sector, x.Area)),
                            moduleAreaModel2);
                    double ownedArea = sectorOwned.Values.Sum();
                    if (!(ownedArea > tolerance * tolerance)) continue;

                    Vector3d weighted = Vector3d.Zero;
                    foreach (CurvedMaskCell cell in chosen) weighted += cell.Normal * cell.Area;
                    if (!weighted.Unitize()) weighted = fallbackNormal;
                    if (!weighted.Unitize()) weighted = new Vector3d(0.0, 1.0, 0.0);

                    if (preview != null)
                    {
                        // HOTFIX16: cached owner-corrected computational cells are authoritative
                        // for analytical orientation ownership. Preview Breps may carry an arbitrary
                        // trim/face winding after UV splitting, especially on concave hosts. Re-
                        // analysing that preview could rotate S<->N / E<->W and make a valid opening
                        // appear to exceed a zero-area host sector. Orient the preview visually, but
                        // never overwrite analytical sector ownership or the owner-corrected normal.
                        preview = OrientSurfaceToReference(preview, weighted, tolerance);
                    }

                    double tilt = Math.Acos(Clamp(Math.Abs(weighted.Z), 0.0, 1.0)) * 180.0 / Math.PI;
                    double azimuth = Angle360(Math.Atan2(weighted.X, weighted.Y) * 180.0 / Math.PI - northAngleDegrees);
                    string cellSignature = string.Join(",", chosen.Select(x => x.Key).OrderBy(x => x));
                    string rectSignature = preview != null
                        ? $"{rect.MinX:R}:{rect.MinY:R}:{rect.MaxX:R}:{rect.MaxY:R}"
                        : "DEFERRED";
                    result.Add(new AnalyticalWindowPatch
                    {
                        PreviewGeometry = preview,
                        PreviewMesh = null,
                        PreviewNormal = weighted,
                        AreaModel2 = ownedArea,
                        TiltDegrees = tilt,
                        AzimuthDegrees = azimuth,
                        AreaBySectorModel2 = sectorOwned,
                        AreaByDirectionalBandModel2 = new Dictionary<int, double> { [requiredBand] = ownedArea },
                        Representation = OpeningRepresentationKind.CurvedAdaptiveMask,
                        LayoutSignature = $"CAM14TRIMARC:{requiredBand}:{runIndex}:{globalModule++}:{ownedArea:R}:{centreDistance:R}:{rectSignature}:{cellSignature}"
                    });
                }

                double createdInRun = result.Skip(resultStartIndex).Sum(x => x.AreaModel2);
                remainingTarget = Math.Max(0.0, remainingTarget - createdInRun);
                remainingRunLength = Math.Max(0.0, remainingRunLength - run.LengthModel);
                remainingModuleCap = Math.Max(0, remainingModuleCap - moduleCount);
                if (remainingModuleCap == 0 && remainingTarget > tolerance * tolerance) break;
            }

            if (result.Count == 0) return false;
            patches = result;
            return true;

            static double QuantizeLayoutValue(double value, double quantum)
            {
                if (!double.IsFinite(value) || !(quantum > 0.0)) return value;
                return Math.Round(value / quantum, MidpointRounding.AwayFromZero) * quantum;
            }
        }

        private static bool IsVerticalExtrusionLikeSurface(BrepFace face, double tolerance)
        {
            if (face == null) return false;
            Interval du = face.Domain(0);
            Interval dv = face.Domain(1);
            if (!(Math.Abs(du.Length) > 1.0e-12) || !(Math.Abs(dv.Length) > 1.0e-12)) return false;
            try
            {
                Point3d u0 = face.PointAt(du.ParameterAt(0.45), dv.Mid);
                Point3d u1 = face.PointAt(du.ParameterAt(0.55), dv.Mid);
                Point3d v0 = face.PointAt(du.Mid, dv.ParameterAt(0.45));
                Point3d v1 = face.PointAt(du.Mid, dv.ParameterAt(0.55));
                Vector3d uVector = u1 - u0;
                Vector3d vVector = v1 - v0;
                if (!(uVector.Length > tolerance) || !(vVector.Length > tolerance)) return false;
                double uVerticality = Math.Abs(uVector.Z) / uVector.Length;
                double vVerticality = Math.Abs(vVector.Z) / vVector.Length;
                double horizontalVerticality = Math.Min(uVerticality, vVerticality);
                double verticalVerticality = Math.Max(uVerticality, vVerticality);
                return horizontalVerticality <= 0.35 && verticalVerticality >= 0.65;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryGetTrimmedUvBounds(BrepFace face, double tolerance, out Rect2d bounds)
        {
            bounds = default;
            if (face == null || face.Loops.Count == 0) return false;

            double minU = double.PositiveInfinity;
            double maxU = double.NegativeInfinity;
            double minV = double.PositiveInfinity;
            double maxV = double.NegativeInfinity;
            int sampled = 0;

            // BrepTrim curves live directly in the face UV parameter space. Reading them avoids
            // both the underlying-surface Domain trap and any geometry-order-dependent 3D
            // ClosestPoint projection. It is therefore stable across horizontal Boolean storey
            // cuts of one extrusion even when Rhino re-parameterizes the resulting BrepFace.
            foreach (BrepLoop loop in face.Loops)
            {
                foreach (BrepTrim trim in loop.Trims)
                {
                    if (trim == null || !trim.IsValid) continue;
                    double[] parameters;
                    try
                    {
                        parameters = trim.DivideByCount(24, true) ?? Array.Empty<double>();
                    }
                    catch
                    {
                        parameters = Array.Empty<double>();
                    }
                    if (parameters.Length == 0)
                    {
                        parameters = Enumerable.Range(0, 25)
                            .Select(i => trim.Domain.ParameterAt(i / 24.0))
                            .ToArray();
                    }

                    foreach (double t in parameters)
                    {
                        Point3d uv;
                        try { uv = trim.PointAt(t); }
                        catch { continue; }
                        if (!uv.IsValid) continue;
                        minU = Math.Min(minU, uv.X);
                        maxU = Math.Max(maxU, uv.X);
                        minV = Math.Min(minV, uv.Y);
                        maxV = Math.Max(maxV, uv.Y);
                        sampled++;
                    }
                }
            }

            if (sampled < 4 || !double.IsFinite(minU) || !double.IsFinite(maxU) ||
                !double.IsFinite(minV) || !double.IsFinite(maxV)) return false;

            Interval du = face.Domain(0);
            Interval dv = face.Domain(1);
            minU = Math.Max(du.Min, minU);
            maxU = Math.Min(du.Max, maxU);
            minV = Math.Max(dv.Min, minV);
            maxV = Math.Min(dv.Max, maxV);
            double minSpanU = Math.Max(Math.Abs(du.Length) * 1.0e-7, 1.0e-12);
            double minSpanV = Math.Max(Math.Abs(dv.Length) * 1.0e-7, 1.0e-12);
            if (!(maxU - minU > minSpanU) || !(maxV - minV > minSpanV)) return false;

            bounds = new Rect2d(minU, maxU, minV, maxV);
            return bounds.IsValid;
        }

        private static bool TryBuildCurvedRowCarrier(
            BrepFace face,
            IReadOnlyList<CurvedMaskCell> availableCells,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            double tolerance,
            bool? reverseFaceNormalsAgainstOwner,
            out CurvedRowCarrier carrier)
        {
            carrier = null!;
            if (face == null || availableCells == null || availableCells.Count == 0) return false;
            Interval du = face.Domain(0);
            Interval dv = face.Domain(1);
            if (!(Math.Abs(du.Length) > 1.0e-12) || !(Math.Abs(dv.Length) > 1.0e-12)) return false;

            // HOTFIX14 root fix: BrepFace.Domain() is the underlying surface domain, not the
            // actual storey trim. A horizontal Boolean cut commonly leaves every storey face
            // sharing the full-height underlying V-domain. HOTFIX13 therefore sampled and placed
            // some rows at another storey's elevation, causing deterministic authoring to fail
            // and the mesh-centroid fallback to look random. Resolve the true trimmed UV envelope
            // from the face loops first and use it as the only row coordinate domain.
            if (!TryGetTrimmedUvBounds(face, tolerance, out Rect2d trimmedBounds)) return false;
            Interval trimmedU = new Interval(trimmedBounds.MinX, trimmedBounds.MaxX);
            Interval trimmedV = new Interval(trimmedBounds.MinY, trimmedBounds.MaxY);

            Point3d u0 = face.PointAt(trimmedU.ParameterAt(0.45), trimmedV.Mid);
            Point3d u1 = face.PointAt(trimmedU.ParameterAt(0.55), trimmedV.Mid);
            Point3d v0 = face.PointAt(trimmedU.Mid, trimmedV.ParameterAt(0.45));
            Point3d v1 = face.PointAt(trimmedU.Mid, trimmedV.ParameterAt(0.55));
            Vector3d uVector = u1 - u0;
            Vector3d vVector = v1 - v0;
            if (!(uVector.Length > tolerance) || !(vVector.Length > tolerance)) return false;
            double uVerticality = Math.Abs(uVector.Z) / uVector.Length;
            double vVerticality = Math.Abs(vVector.Z) / vVector.Length;
            int horizontalDirection = uVerticality <= vVerticality ? 0 : 1;
            int verticalDirection = 1 - horizontalDirection;
            double horizontalVerticality = Math.Min(uVerticality, vVerticality);
            double verticalVerticality = Math.Max(uVerticality, vVerticality);

            // This path is deliberately restricted to extrusion-like facades. General doubly-curved
            // surfaces retain the adaptive search path because a single horizontal carrier is not a
            // valid global coordinate system there.
            if (horizontalVerticality > 0.35 || verticalVerticality < 0.65) return false;

            Interval horizontalDomain = horizontalDirection == 0 ? trimmedU : trimmedV;
            Interval verticalDomain = verticalDirection == 0 ? trimmedU : trimmedV;
            Point3d PointAt(double h, double vf)
            {
                double vp = verticalDomain.ParameterAt(vf);
                return horizontalDirection == 0 ? face.PointAt(h, vp) : face.PointAt(vp, h);
            }

            Point3d startPoint = PointAt(horizontalDomain.ParameterAt(0.01), 0.50);
            Point3d endPoint = PointAt(horizontalDomain.ParameterAt(0.99), 0.50);
            bool reverseHorizontal = false;
            double endpointDistance = startPoint.DistanceTo(endPoint);
            if (endpointDistance > Math.Max(tolerance * 100.0, 1.0e-6))
            {
                // Canonical open-curve direction independent of Rhino trim/face ordering.
                reverseHorizontal = ComparePlanPoint(startPoint, endPoint) > 0;
            }

            // BrepFace winding can be globally opposite to the owner-solid-corrected cached cells.
            // HOTFIX15: reuse the sign already resolved by AnalyzeOrientation against the owning
            // closed zone. The former fallback compared a mid-face normal with the nearest cell
            // from the *requested orientation band*. On a cylinder/concave arc that cell can be
            // tens or hundreds of degrees around the curve, so a perfectly correct winding was
            // sometimes inverted purely because two different local normals had a negative dot
            // product. That made the carrier and the later UV-band coverage disagree.
            bool reverseFaceNormal = reverseFaceNormalsAgainstOwner == true;
            if (!reverseFaceNormalsAgainstOwner.HasValue)
            {
                // Owner-less compatibility path only. Compare at the closest available cell and
                // accept the heuristic solely when it is spatially local; otherwise keep the face
                // winding unchanged rather than guessing from normals at different curve stations.
                Point3d signPoint = PointAt(horizontalDomain.ParameterAt(0.50), 0.50);
                double su = horizontalDirection == 0 ? horizontalDomain.ParameterAt(0.50) : verticalDomain.ParameterAt(0.50);
                double sv = horizontalDirection == 0 ? verticalDomain.ParameterAt(0.50) : horizontalDomain.ParameterAt(0.50);
                Vector3d faceNormal = face.NormalAt(su, sv);
                if (face.OrientationIsReversed) faceNormal.Reverse();
                CurvedMaskCell nearest = availableCells
                    .OrderBy(x => x.Centroid.DistanceToSquared(signPoint))
                    .ThenBy(x => x.Key)
                    .First();
                double localLimit = Math.Max(tolerance * 50.0, 1.0e-6);
                if (nearest.Centroid.DistanceTo(signPoint) <= localLimit && faceNormal.IsValid && faceNormal.Unitize() &&
                    nearest.Normal.IsValid && nearest.Normal.SquareLength > 1.0e-18)
                    reverseFaceNormal = Vector3d.Multiply(faceNormal, nearest.Normal) < 0.0;
            }

            const int sampleCount = 193;
            var samples = new List<CurvedCarrierSample>(sampleCount);
            double distance = 0.0;
            Point3d previous = Point3d.Unset;
            double wallTolerance = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
            for (int i = 0; i < sampleCount; i++)
            {
                double canonicalFraction = i / (double)(sampleCount - 1);
                double rawFraction = reverseHorizontal ? 1.0 - canonicalFraction : canonicalFraction;
                double h = horizontalDomain.ParameterAt(rawFraction);
                Point3d point = PointAt(h, 0.50);
                if (previous.IsValid) distance += previous.DistanceTo(point);
                previous = point;

                double u = horizontalDirection == 0 ? h : verticalDomain.Mid;
                double v = horizontalDirection == 0 ? verticalDomain.Mid : h;
                int band = -1;
                if (face.IsPointOnFace(u, v) != PointFaceRelation.Exterior)
                {
                    Vector3d normal = face.NormalAt(u, v);
                    if (face.OrientationIsReversed) normal.Reverse();
                    if (reverseFaceNormal) normal.Reverse();
                    if (normal.IsValid && normal.Unitize() &&
                        BoundaryRoleRules.ClassifyNormal(normal.Z, wallTolerance) == BoundaryRole.Wall)
                        band = DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount);
                }
                samples.Add(new CurvedCarrierSample
                {
                    DistanceModel = distance,
                    HorizontalParameter = h,
                    Point = point,
                    DirectionalBand = band
                });
            }
            if (!(distance > tolerance)) return false;

            var runs = new List<CurvedCarrierRun>();
            int runStart = -1;
            for (int i = 0; i <= samples.Count; i++)
            {
                bool matches = i < samples.Count && samples[i].DirectionalBand == requiredBand;
                if (matches && runStart < 0) runStart = i;
                if (matches || runStart < 0) continue;
                int runEnd = i - 1;
                double startDistance = runStart == 0
                    ? 0.0
                    : 0.5 * (samples[runStart - 1].DistanceModel + samples[runStart].DistanceModel);
                double endDistance = runEnd == samples.Count - 1
                    ? distance
                    : 0.5 * (samples[runEnd].DistanceModel + samples[runEnd + 1].DistanceModel);
                if (endDistance - startDistance > Math.Max(tolerance * 20.0, distance / 500.0))
                    runs.Add(new CurvedCarrierRun { StartDistanceModel = startDistance, EndDistanceModel = endDistance });
                runStart = -1;
            }
            if (runs.Count == 0) return false;

            CurvedCarrierRun longest = runs.OrderByDescending(x => x.LengthModel).First();
            double midDistance = 0.5 * (longest.StartDistanceModel + longest.EndDistanceModel);
            double midH = InterpolateHorizontalParameter(samples, midDistance);
            double height = 0.0;
            Point3d previousVertical = Point3d.Unset;
            const int verticalSamples = 65;
            for (int i = 0; i < verticalSamples; i++)
            {
                double vf = i / (double)(verticalSamples - 1);
                Point3d point = PointAt(midH, vf);
                if (previousVertical.IsValid) height += previousVertical.DistanceTo(point);
                previousVertical = point;
            }
            if (!(height > tolerance)) return false;

            carrier = new CurvedRowCarrier
            {
                Face = face,
                HorizontalDirection = horizontalDirection,
                VerticalDirection = verticalDirection,
                HorizontalDomain = horizontalDomain,
                VerticalDomain = verticalDomain,
                ReverseHorizontal = reverseHorizontal,
                ReverseFaceNormal = reverseFaceNormal,
                LengthModel = distance,
                HeightModel = height,
                Samples = samples,
                Runs = runs
            };
            return true;

            static int ComparePlanPoint(Point3d a, Point3d b)
            {
                const double eps = 1.0e-9;
                if (Math.Abs(a.X - b.X) > eps) return a.X < b.X ? -1 : 1;
                if (Math.Abs(a.Y - b.Y) > eps) return a.Y < b.Y ? -1 : 1;
                if (Math.Abs(a.Z - b.Z) > eps) return a.Z < b.Z ? -1 : 1;
                return 0;
            }

            static double InterpolateHorizontalParameter(IReadOnlyList<CurvedCarrierSample> points, double targetDistance)
            {
                if (points.Count == 0) return 0.0;
                if (targetDistance <= points[0].DistanceModel) return points[0].HorizontalParameter;
                for (int i = 1; i < points.Count; i++)
                {
                    CurvedCarrierSample b = points[i];
                    CurvedCarrierSample a = points[i - 1];
                    if (targetDistance > b.DistanceModel) continue;
                    double span = Math.Max(1.0e-12, b.DistanceModel - a.DistanceModel);
                    double t = (targetDistance - a.DistanceModel) / span;
                    return a.HorizontalParameter + (b.HorizontalParameter - a.HorizontalParameter) * t;
                }
                return points[^1].HorizontalParameter;
            }
        }

        /// <summary>
        /// Creates zone-owned analytical fragments for a manual opening on a CurvedAdaptive host.
        /// The overlap test is host-cell-relative: it never divides by the area of the complete
        /// source opening, so a source surface spanning many automatically generated storeys can
        /// still produce one valid fragment per storey. Wall cells compile as Window, roof cells
        /// as Rooflight; floor/soffit cells are intentionally not eligible.
        /// </summary>
        public static IReadOnlyList<AnalyticalWindowPatch> CreateManualCurvedOpeningPatches(
            Brep source,
            OrientationProfile hostProfile,
            double maximumOffsetModel,
            double tolerance,
            double northAngleDegrees,
            int sectorCount,
            double authoritativeWallAreaModel2,
            double authoritativeRoofAreaModel2)
        {
            if (source == null || !source.IsValid || source.Faces.Count == 0 ||
                hostProfile?.Runtime == null || hostProfile.Runtime.Cells.Count == 0)
                return Array.Empty<AnalyticalWindowPatch>();

            BrepFace sourceFace = source.Faces[0];
            double distance = Math.Max(maximumOffsetModel, Math.Max(tolerance * 20.0, 1.0e-8));
            var result = new List<AnalyticalWindowPatch>(2);

            AddRole(BoundaryRole.Wall, SurfaceElementKind.Window, authoritativeWallAreaModel2);
            AddRole(BoundaryRole.Roof, SurfaceElementKind.Rooflight, authoritativeRoofAreaModel2);
            return result;

            void AddRole(BoundaryRole role, SurfaceElementKind kind, double authoritativeRoleArea)
            {
                SurfaceDomainRuntimeCell[] roleCells = hostProfile.Runtime.Cells
                    .Where(x => x.Role == role)
                    .ToArray();
                if (roleCells.Length == 0) return;
                double rawRoleArea = roleCells.Sum(x => x.AreaModel2);
                if (!(rawRoleArea > tolerance * tolerance)) return;
                double exactRoleArea = double.IsFinite(authoritativeRoleArea) && authoritativeRoleArea > tolerance * tolerance
                    ? authoritativeRoleArea
                    : rawRoleArea;
                double areaScale = exactRoleArea / rawRoleArea;

                var owned = new List<(SurfaceDomainRuntimeCell Cell, double Coverage, double Area)>();
                foreach (SurfaceDomainRuntimeCell cell in roleCells)
                {
                    double coverage = CellCoverage(cell);
                    if (!(coverage > 0.0)) continue;
                    double area = cell.AreaModel2 * areaScale * coverage;
                    if (area > tolerance * tolerance * 0.05)
                        owned.Add((cell, coverage, area));
                }
                double total = owned.Sum(x => x.Area);
                if (!(total > tolerance * tolerance)) return;

                Vector3d weighted = Vector3d.Zero;
                foreach (var item in owned) weighted += item.Cell.Normal * item.Area;
                if (!weighted.Unitize()) weighted = hostProfile.MeanNormal;
                if (!weighted.Unitize()) weighted = Vector3d.ZAxis;
                double tilt = Math.Acos(Clamp(Math.Abs(weighted.Z), 0.0, 1.0)) * 180.0 / Math.PI;
                double azimuth = Angle360(Math.Atan2(weighted.X, weighted.Y) * 180.0 / Math.PI - northAngleDegrees);

                Dictionary<OrientationSector, double> bySector;
                Dictionary<int, double> byBand;
                if (kind == SurfaceElementKind.Rooflight)
                {
                    bySector = new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = total };
                    byBand = new Dictionary<int, double>();
                }
                else
                {
                    bySector = owned.GroupBy(x => x.Cell.Sector)
                        .ToDictionary(g => g.Key, g => g.Sum(x => x.Area));
                    byBand = owned.Where(x => x.Cell.DirectionalBand >= 0)
                        .GroupBy(x => x.Cell.DirectionalBand)
                        .ToDictionary(g => g.Key, g => g.Sum(x => x.Area));
                }

                Mesh? preview = CreateManualMaskPreviewMesh(owned.Select(x => x.Cell).ToArray());
                string signature = string.Join(",", owned
                    .OrderBy(x => x.Cell.Key)
                    .Select(x => $"{x.Cell.Key}:{x.Coverage:F3}"));
                result.Add(new AnalyticalWindowPatch
                {
                    PreviewGeometry = null,
                    PreviewMesh = preview,
                    PreviewNormal = weighted,
                    AreaModel2 = total,
                    TiltDegrees = tilt,
                    AzimuthDegrees = azimuth,
                    AreaBySectorModel2 = bySector,
                    AreaByDirectionalBandModel2 = byBand,
                    Representation = OpeningRepresentationKind.CurvedAdaptiveMask,
                    Kind = kind,
                    LayoutSignature = $"MANUAL_CAM:{kind}:{total:R}:{signature}"
                });
            }

            double CellCoverage(SurfaceDomainRuntimeCell cell)
            {
                Point3d ab = Mid(cell.A, cell.B);
                Point3d bc = Mid(cell.B, cell.C);
                Point3d ca = Mid(cell.C, cell.A);
                Point3d[] samples = { cell.A, cell.B, cell.C, ab, bc, ca, cell.Centroid };
                int matched = 0;
                foreach (Point3d point in samples)
                    if (PointMatchesSource(point)) matched++;
                return matched / (double)samples.Length;
            }

            bool PointMatchesSource(Point3d point)
            {
                double u;
                double v;
                if (!sourceFace.ClosestPoint(point, out u, out v)) return false;
                if (sourceFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) return false;
                Point3d closest = sourceFace.PointAt(u, v);
                return closest.IsValid && closest.DistanceTo(point) <= distance;
            }

            static Point3d Mid(Point3d a, Point3d b)
                => new Point3d(0.5 * (a.X + b.X), 0.5 * (a.Y + b.Y), 0.5 * (a.Z + b.Z));

            static Mesh? CreateManualMaskPreviewMesh(IReadOnlyList<SurfaceDomainRuntimeCell> cells)
            {
                if (cells == null || cells.Count == 0) return null;
                try
                {
                    var mesh = new Mesh();
                    foreach (SurfaceDomainRuntimeCell cell in cells)
                    {
                        Point3d pa = cell.A;
                        Point3d pb = cell.B;
                        Point3d pc = cell.C;
                        Vector3d winding = Vector3d.CrossProduct(pb - pa, pc - pa);
                        if (winding.IsValid && cell.Normal.IsValid && Vector3d.Multiply(winding, cell.Normal) < 0.0)
                            (pb, pc) = (pc, pb);
                        int a = mesh.Vertices.Add(pa.X, pa.Y, pa.Z);
                        int b = mesh.Vertices.Add(pb.X, pb.Y, pb.Z);
                        int c = mesh.Vertices.Add(pc.X, pc.Y, pc.Z);
                        mesh.Faces.AddFace(a, b, c);
                    }
                    mesh.Normals.ComputeNormals();
                    mesh.Compact();
                    return mesh.IsValid ? mesh : null;
                }
                catch { return null; }
            }
        }

        public static Mesh? CreateRolePreviewMesh(OrientationProfile profile, BoundaryRole role)
        {
            if (profile.Runtime == null || profile.Runtime.Cells.Count == 0) return null;
            SurfaceDomainRuntimeCell[] cells = profile.Runtime.Cells.Where(x => x.Role == role).ToArray();
            if (cells.Length == 0) return null;
            try
            {
                var mesh = new Mesh();
                foreach (SurfaceDomainRuntimeCell cell in cells)
                {
                    int a = mesh.Vertices.Add(cell.A.X, cell.A.Y, cell.A.Z);
                    int b = mesh.Vertices.Add(cell.B.X, cell.B.Y, cell.B.Z);
                    int c = mesh.Vertices.Add(cell.C.X, cell.C.Y, cell.C.Z);
                    mesh.Faces.AddFace(a, b, c);
                }
                mesh.Normals.ComputeNormals();
                mesh.Compact();
                return mesh.IsValid ? mesh : null;
            }
            catch { return null; }
        }

        public static IReadOnlyList<Brep> CreateWindowPatches(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            out double createdAreaModel2)
        {
            createdAreaModel2 = 0.0;
            if (host == null || host.Faces.Count == 0 || targetAreaModel2 <= tolerance * tolerance)
                return Array.Empty<Brep>();

            Plane planar;
            if (host.Faces.Count == 1 && host.Faces[0].TryGetPlane(out planar, Math.Max(tolerance * 5.0, 1.0e-9)))
            {
                return CreatePlanarWindowPatches(
                    host,
                    targetAreaModel2,
                    tolerance,
                    blockers,
                    maximumModules,
                    out createdAreaModel2);
            }

            // Curved hosts retain surface-following UV patches. Planar hosts never
            // use UV rectangles because arbitrary surface parameterization can
            // rotate, shear or compress otherwise simple architectural windows.
            return CreateCurvedUvWindowPatches(
                host,
                targetAreaModel2,
                tolerance,
                blockers,
                maximumModules,
                null,
                0.0,
                4,
                60.0,
                out createdAreaModel2);
        }

        public static IReadOnlyList<Brep> CreateWindowPatchesForBand(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            out double createdAreaModel2)
        {
            createdAreaModel2 = 0.0;
            if (host == null || host.Faces.Count == 0) return Array.Empty<Brep>();
            Plane planar;
            if (host.Faces.Count == 1 && host.Faces[0].TryGetPlane(out planar, Math.Max(tolerance * 5.0, 1.0e-9)))
            {
                // The boundary profile was already integrated by BuildingCreatorEngine.
                // Avoid remeshing/re-analysing a planar facade once per orientation band.
                Vector3d localNormal = MeanFaceNormal(host.Faces[0], tolerance);
                double wallTol = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
                if (BoundaryRoleRules.ClassifyNormal(localNormal.Z, wallTol) != BoundaryRole.Wall ||
                    DirectionalBandIndexFromNormal(localNormal, northAngleDegrees, sectorCount) != requiredBand)
                    return Array.Empty<Brep>();
                return CreatePlanarWindowPatches(
                    host, targetAreaModel2, tolerance, blockers, maximumModules, out createdAreaModel2);
            }
            return CreateCurvedUvWindowPatches(
                host,
                targetAreaModel2,
                tolerance,
                blockers,
                maximumModules,
                requiredBand,
                northAngleDegrees,
                sectorCount,
                minimumWallTiltDegrees,
                out createdAreaModel2);
        }

        private sealed class PlanarWindowPatchData
        {
            public Brep Geometry { get; set; } = null!;
            public double AreaModel2 { get; set; }
            public Rect2d Rectangle { get; set; }
        }

        private static IReadOnlyList<Brep> CreatePlanarWindowPatches(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            out double createdAreaModel2)
        {
            IReadOnlyList<PlanarWindowPatchData> data = CreatePlanarWindowPatchData(
                host, targetAreaModel2, tolerance, blockers, maximumModules, double.NaN, false, 1.0);
            createdAreaModel2 = data.Sum(x => x.AreaModel2);
            return data.Select(x => x.Geometry).ToArray();
        }

        private static IReadOnlyList<PlanarWindowPatchData> CreatePlanarWindowPatchData(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            double authoritativeHostAreaModel2,
            bool splitAutomaticWindows,
            double modelToMetres)
        {
            BrepFace face = host.Faces[0];
            if (!TryCreateFacadeFrame(host, face, tolerance, out Plane frame, out Rect2d rawBounds))
                return Array.Empty<PlanarWindowPatchData>();

            double hostArea = double.IsFinite(authoritativeHostAreaModel2) && authoritativeHostAreaModel2 > tolerance * tolerance
                ? authoritativeHostAreaModel2
                : SafeArea(host);
            if (!(hostArea > tolerance * tolerance)) return Array.Empty<PlanarWindowPatchData>();
            double target = Math.Min(targetAreaModel2, hostArea);

            double targetFraction = Math.Min(1.0, target / Math.Max(hostArea, tolerance * tolerance));
            double marginScale = targetFraction <= 0.60
                ? 1.0
                : Math.Max(0.0, Math.Min(1.0, (1.00 - targetFraction) / 0.40));
            double horizontalMargin = rawBounds.Width * 0.06 * marginScale;
            double verticalMargin = rawBounds.Height * 0.12 * marginScale;
            Rect2d usable = new Rect2d(
                rawBounds.MinX + horizontalMargin,
                rawBounds.MaxX - horizontalMargin,
                rawBounds.MinY + verticalMargin,
                rawBounds.MaxY - verticalMargin);
            if (!usable.IsValid) return Array.Empty<PlanarWindowPatchData>();

            double metresPerModel = double.IsFinite(modelToMetres) && modelToMetres > 1.0e-12 ? modelToMetres : 1.0;
            AutomaticWindowLayoutDecision layout = AutomaticWindowLayoutPolicy.Resolve(
                target * metresPerModel * metresPerModel,
                usable.Width * metresPerModel,
                usable.Height * metresPerModel,
                maximumModules,
                splitAutomaticWindows);
            int moduleLimit = splitAutomaticWindows
                ? Math.Max(1, Math.Min(AutomaticWindowLayoutPolicy.AbsoluteMaximumModules, layout.ModuleCount))
                : 1;
            double gapModel = splitAutomaticWindows ? layout.GapM / metresPerModel : 0.0;

            var occupiedLocal = (blockers ?? Array.Empty<Brep>())
                .Select(x => TryLocalBounds(x, frame, out Rect2d r) ? (Rect2d?)r : null)
                .Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var result = new List<PlanarWindowPatchData>();
            double createdAreaModel2 = 0.0;
            double rawRectangleArea = rawBounds.Width * rawBounds.Height;
            bool simpleRectangularHost = rawRectangleArea > tolerance * tolerance
                && Math.Abs(rawRectangleArea - hostArea) / Math.Max(hostArea, tolerance * tolerance) <= 0.005;

            // HOTFIX17: an exact 100 % planar facade request is a full glazing condition,
            // not a row of punched rectangular modules.  Earlier code reserved 0.1 % of
            // the host area and then forced the split-window row into the trimmed facade
            // rectangle; on concave/arched planar trims that necessarily failed closed and
            // left visible opaque wall fragments.  When no manual blocker owns part of the
            // host, materialize the entire trimmed host face as one exact glazing patch.
            // Analytical area remains the authoritative host area, including concave outer
            // loops and inner trims/holes.
            double fullCoverageTolerance = Math.Max(tolerance * tolerance * 25.0, hostArea * 5.0e-6);
            if (targetAreaModel2 >= hostArea - fullCoverageTolerance && occupiedLocal.Count == 0)
            {
                Brep fullPatch = host.DuplicateBrep();
                if (fullPatch != null && fullPatch.IsValid)
                {
                    fullPatch = OrientSurfaceToReference(fullPatch, MeanFaceNormal(face, tolerance), tolerance);
                    return new[]
                    {
                        new PlanarWindowPatchData
                        {
                            Geometry = fullPatch,
                            AreaModel2 = hostArea,
                            Rectangle = rawBounds
                        }
                    };
                }
            }

            // HOTFIX12: materialize the complete automatic window row in one deterministic
            // operation whenever the equal-row rectangles fit the trimmed planar host. All modules have exactly
            // the same width/height and all horizontal gaps (left edge, between windows,
            // right edge) are equal.  The former centre-out greedy placement changed aspect
            // ratio and spacing from one module to the next and could leave analytical-only
            // residual glazing despite ample facade area.
            if (splitAutomaticWindows && occupiedLocal.Count == 0 && moduleLimit > 0)
            {
                double width = layout.PreferredWidthM / metresPerModel;
                double height = layout.PreferredHeightM / metresPerModel;
                double equalGap = layout.GapM / metresPerModel;
                double usedWidth = moduleLimit * width + (moduleLimit + 1) * equalGap;
                if (width > tolerance && height > tolerance &&
                    usedWidth <= usable.Width + Math.Max(tolerance * 10.0, usable.Width * 1.0e-8) &&
                    height <= usable.Height + Math.Max(tolerance * 10.0, usable.Height * 1.0e-8))
                {
                    double y0 = usable.Center.Y - 0.5 * height;
                    double y1 = y0 + height;
                    var uniform = new List<PlanarWindowPatchData>(moduleLimit);
                    bool validUniform = true;
                    for (int module = 0; module < moduleLimit; module++)
                    {
                        double x0 = usable.MinX + equalGap + module * (width + equalGap);
                        Rect2d rectangle = new Rect2d(x0, x0 + width, y0, y1);
                        bool rectangleInsideHost = simpleRectangularHost || RectangleInsidePlanarFace(face, frame, rectangle, tolerance);
                        Brep? patch = rectangleInsideHost ? CreatePlanarRectangle(frame, rectangle, tolerance) : null;
                        if (patch == null || !patch.IsValid)
                        {
                            validUniform = false;
                            break;
                        }
                        patch = OrientSurfaceToReference(patch, MeanFaceNormal(face, tolerance), tolerance);
                        uniform.Add(new PlanarWindowPatchData
                        {
                            Geometry = patch,
                            AreaModel2 = rectangle.Area,
                            Rectangle = rectangle
                        });
                    }
                    if (validUniform && uniform.Count == moduleLimit)
                        return uniform;
                }
            }

            // HOTFIX18: an irregular trimmed facade or a connected manual opening must not
            // disable automatic glazing.  Fall back to a deterministic regular lattice of
            // equal-size modules.  Invalid lattice slots (trimmed cut-outs, arches, manual
            // windows) are skipped, while the remaining automatic modules stay equal in size
            // and aligned to a common facade grid.  This restores the intended three-mode
            // semantics: in WWR/GFR modes manual windows count toward the target and automatic
            // windows fill the remaining admissible wall area; Manual mode creates no automatic
            // windows.
            if (splitAutomaticWindows)
            {
                IReadOnlyList<PlanarWindowPatchData> trimAware = TryCreateTrimAwareUniformPlanarModules(
                    face, frame, usable, target, tolerance, occupiedLocal, maximumModules,
                    simpleRectangularHost, metresPerModel);
                if (trimAware.Count > 0)
                    return trimAware;
                return Array.Empty<PlanarWindowPatchData>();
            }

            for (int module = 0; module < moduleLimit; module++)
            {
                double remaining = target - createdAreaModel2;
                if (remaining <= Math.Max(tolerance * tolerance, target * 0.0025)) break;

                int modulesLeft = moduleLimit - module;
                double desired = splitAutomaticWindows
                    ? remaining / Math.Max(1, modulesLeft)
                    : remaining;
                IReadOnlyList<Rect2d> searchBlockers = gapModel > tolerance
                    ? occupiedLocal.Select(x => InflateRect(x, gapModel)).ToArray()
                    : occupiedLocal;
                Brep? patch = FindPlanarWindowPatch(
                    face, frame, usable, desired, tolerance, searchBlockers, simpleRectangularHost,
                    splitAutomaticWindows ? layout.PreferredAspectRatio : 1.50,
                    out double area, out Rect2d rectangle);
                if (patch == null || area <= tolerance * tolerance) break;

                result.Add(new PlanarWindowPatchData { Geometry = patch, AreaModel2 = area, Rectangle = rectangle });
                occupiedLocal.Add(rectangle);
                createdAreaModel2 += area;
            }
            return result;
        }

        private static IReadOnlyList<PlanarWindowPatchData> TryCreateTrimAwareUniformPlanarModules(
            BrepFace face,
            Plane frame,
            Rect2d usable,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Rect2d> occupiedLocal,
            int maximumModules,
            bool simpleRectangularHost,
            double metresPerModel)
        {
            if (!(targetAreaModel2 > tolerance * tolerance) || !usable.IsValid)
                return Array.Empty<PlanarWindowPatchData>();

            int cap = Math.Max(1, Math.Min(AutomaticWindowLayoutPolicy.AbsoluteMaximumModules, maximumModules));
            double metres = double.IsFinite(metresPerModel) && metresPerModel > 1.0e-12 ? metresPerModel : 1.0;
            double preferredGap = AutomaticWindowLayoutPolicy.DefaultGapM / metres;
            double minimumGap = AutomaticWindowLayoutPolicy.MinimumGapM / metres;
            double preferredAspect = AutomaticWindowLayoutPolicy.PreferredAspectRatio;

            AutomaticWindowLayoutDecision preferred = AutomaticWindowLayoutPolicy.Resolve(
                targetAreaModel2 * metres * metres,
                usable.Width * metres,
                usable.Height * metres,
                cap,
                true);

            int preferredCount = Math.Max(1, Math.Min(cap, preferred.ModuleCount));
            int[] counts = Enumerable.Range(1, cap)
                .OrderBy(n => Math.Abs(n - preferredCount))
                .ThenBy(n => n)
                .ToArray();

            IReadOnlyList<Rect2d> clearanceBlockers = (occupiedLocal ?? Array.Empty<Rect2d>())
                .Select(x => InflateRect(x, minimumGap))
                .ToArray();

            foreach (int count in counts)
            {
                double areaPerModule = targetAreaModel2 / count;
                if (!(areaPerModule > tolerance * tolerance)) continue;

                double width = Math.Sqrt(areaPerModule * preferredAspect);
                double height = areaPerModule / Math.Max(width, tolerance);

                // Preserve exact area while fitting the common module inside the facade envelope.
                if (height > usable.Height)
                {
                    height = usable.Height;
                    width = areaPerModule / Math.Max(height, tolerance);
                }
                if (width > usable.Width)
                {
                    width = usable.Width;
                    height = areaPerModule / Math.Max(width, tolerance);
                }
                if (!(width > tolerance) || !(height > tolerance) ||
                    width > usable.Width + tolerance || height > usable.Height + tolerance)
                    continue;

                // Prefer the architectural 30 cm grid, but relax only as far as the declared
                // 10 cm minimum when a cut-out or manual window makes the preferred grid sparse.
                foreach (double gap in new[] { preferredGap, minimumGap }.Distinct())
                {
                    var rows = BuildRegularPlanarCandidateRows(usable, width, height, gap);
                    if (rows.Count == 0) continue;

                    var validRows = new List<List<Rect2d>>();
                    foreach (List<Rect2d> row in rows)
                    {
                        var valid = row
                            .Where(rectangle =>
                                (simpleRectangularHost || RectangleInsidePlanarFace(face, frame, rectangle, tolerance)) &&
                                !OverlapsAny(rectangle, clearanceBlockers, tolerance))
                            .OrderBy(rectangle => rectangle.Center.X)
                            .ToList();
                        if (valid.Count > 0) validRows.Add(valid);
                    }
                    if (validRows.Sum(x => x.Count) < count) continue;

                    List<Rect2d> selected = SelectRegularPlanarCandidates(validRows, count, usable.Center.X);
                    if (selected.Count != count) continue;

                    var patches = new List<PlanarWindowPatchData>(count);
                    bool validGeometry = true;
                    Vector3d referenceNormal = MeanFaceNormal(face, tolerance);
                    foreach (Rect2d rectangle in selected)
                    {
                        Brep? patch = CreatePlanarRectangle(frame, rectangle, tolerance);
                        if (patch == null || !patch.IsValid)
                        {
                            validGeometry = false;
                            break;
                        }
                        patch = OrientSurfaceToReference(patch, referenceNormal, tolerance);
                        patches.Add(new PlanarWindowPatchData
                        {
                            Geometry = patch,
                            AreaModel2 = areaPerModule,
                            Rectangle = rectangle
                        });
                    }
                    if (validGeometry && patches.Count == count)
                        return patches;
                }
            }

            return Array.Empty<PlanarWindowPatchData>();
        }

        private static List<List<Rect2d>> BuildRegularPlanarCandidateRows(
            Rect2d usable,
            double width,
            double height,
            double gap)
        {
            var result = new List<List<Rect2d>>();
            if (!(width > 0.0) || !(height > 0.0) || !usable.IsValid) return result;

            gap = Math.Max(0.0, gap);
            int columns = Math.Max(1, (int)Math.Floor((usable.Width + gap) / Math.Max(width + gap, 1.0e-12)));
            int rows = Math.Max(1, (int)Math.Floor((usable.Height + gap) / Math.Max(height + gap, 1.0e-12)));
            if (columns <= 0 || rows <= 0) return result;

            double usedWidth = columns * width + Math.Max(0, columns - 1) * gap;
            double usedHeight = rows * height + Math.Max(0, rows - 1) * gap;
            double x0 = usable.Center.X - 0.5 * usedWidth;
            double y0 = usable.Center.Y - 0.5 * usedHeight;

            var indexedRows = new List<(double Distance, double Y, List<Rect2d> Rectangles)>();
            for (int row = 0; row < rows; row++)
            {
                double minY = y0 + row * (height + gap);
                var rectangles = new List<Rect2d>(columns);
                for (int column = 0; column < columns; column++)
                {
                    double minX = x0 + column * (width + gap);
                    rectangles.Add(new Rect2d(minX, minX + width, minY, minY + height));
                }
                double centreY = minY + 0.5 * height;
                indexedRows.Add((Math.Abs(centreY - usable.Center.Y), centreY, rectangles));
            }

            foreach (var row in indexedRows.OrderBy(x => x.Distance).ThenBy(x => x.Y))
                result.Add(row.Rectangles);
            return result;
        }

        private static List<Rect2d> SelectRegularPlanarCandidates(
            IReadOnlyList<List<Rect2d>> validRows,
            int required,
            double facadeCentreX)
        {
            var selected = new List<Rect2d>(required);
            if (required <= 0) return selected;

            // Best case: one regular row contains all required modules.  Pick modules evenly
            // across that row so a central cut-out does not cause a left/right visual bias.
            foreach (List<Rect2d> row in validRows)
            {
                if (row.Count < required) continue;
                if (required == 1)
                {
                    selected.Add(row.OrderBy(x => Math.Abs(x.Center.X - facadeCentreX)).First());
                    return selected;
                }
                for (int i = 0; i < required; i++)
                {
                    int index = (int)Math.Round(i * (row.Count - 1.0) / (required - 1.0));
                    Rect2d candidate = row[Math.Max(0, Math.Min(row.Count - 1, index))];
                    if (!selected.Contains(candidate)) selected.Add(candidate);
                }
                if (selected.Count == required) return selected;
                selected.Clear();
            }

            // Irregular lower storeys may need more than one row.  Keep row priority centred
            // vertically and distribute each row from the facade centre outwards.
            foreach (List<Rect2d> row in validRows)
            {
                foreach (Rect2d candidate in row.OrderBy(x => Math.Abs(x.Center.X - facadeCentreX)).ThenBy(x => x.Center.X))
                {
                    selected.Add(candidate);
                    if (selected.Count == required) return selected;
                }
            }
            return selected;
        }

        private static bool TryCreateFacadeFrame(
            Brep host,
            BrepFace face,
            double tolerance,
            out Plane frame,
            out Rect2d bounds)
        {
            frame = Plane.Unset;
            bounds = default;
            Vector3d normal = MeanFaceNormal(face, tolerance);
            if (!normal.Unitize()) return false;

            Vector3d vertical = Vector3d.ZAxis - normal * Vector3d.Multiply(Vector3d.ZAxis, normal);
            if (!vertical.Unitize()) return false;
            Vector3d horizontal = Vector3d.CrossProduct(vertical, normal);
            if (!horizontal.Unitize()) return false;

            Point3d origin = SafeCentroid(host);
            frame = new Plane(origin, horizontal, vertical);
            BoundingBox local = host.GetBoundingBox(frame);
            if (!local.IsValid) return false;
            bounds = new Rect2d(local.Min.X, local.Max.X, local.Min.Y, local.Max.Y);
            return bounds.Width > tolerance * 5.0 && bounds.Height > tolerance * 5.0;
        }

        private static Brep? FindPlanarWindowPatch(
            BrepFace face,
            Plane frame,
            Rect2d usable,
            double desiredArea,
            double tolerance,
            IReadOnlyList<Rect2d> blockers,
            bool simpleRectangularHost,
            double preferredAspect,
            out double achievedArea,
            out Rect2d achievedRectangle)
        {
            achievedArea = 0.0;
            achievedRectangle = default;
            Rect2d? bestRect = null;
            double hostAspect = usable.Height > tolerance
                ? usable.Width / usable.Height
                : 1.50;
            double[] aspects = { preferredAspect, 1.50, 1.00, hostAspect };

            // Phase 6.13 planar fast path: candidate evaluation is pure 2-D arithmetic.
            // No temporary Breps and no AreaMassProperties are created inside the search loop.
            // A single preview Brep is materialized only after the best analytical rectangle is known.
            foreach (double aspect in aspects.Where(x => x > 0.05).Distinct())
            {
                double width = Math.Sqrt(Math.Max(desiredArea * aspect, tolerance * tolerance));
                double height = desiredArea / Math.Max(width, tolerance);
                FitRectangleDimensions(ref width, ref height, usable.Width, usable.Height, aspect, tolerance);
                if (width <= tolerance || height <= tolerance) continue;

                foreach (Point2d centre in CandidateRectangleCentres(usable, width, height))
                {
                    Rect2d fullRectangle = new Rect2d(
                        centre.X - 0.5 * width, centre.X + 0.5 * width,
                        centre.Y - 0.5 * height, centre.Y + 0.5 * height);
                    bool fullInside = simpleRectangularHost || RectangleInsidePlanarFace(face, frame, fullRectangle, tolerance);
                    if (fullInside && !OverlapsAny(fullRectangle, blockers, tolerance))
                    {
                        double area = fullRectangle.Area;
                        if (area > achievedArea && area <= desiredArea * 1.001)
                        {
                            bestRect = fullRectangle;
                            achievedArea = area;
                        }
                        if (achievedArea >= desiredArea * 0.975) break;
                    }

                    double low = 0.08;
                    double high = 1.0;
                    Rect2d? localBest = null;
                    double localBestArea = 0.0;
                    for (int iteration = 0; iteration < 6; iteration++)
                    {
                        double scale = 0.5 * (low + high);
                        double candidateWidth = width * scale;
                        double candidateHeight = height * scale;
                        Rect2d rectangle = new Rect2d(
                            centre.X - 0.5 * candidateWidth,
                            centre.X + 0.5 * candidateWidth,
                            centre.Y - 0.5 * candidateHeight,
                            centre.Y + 0.5 * candidateHeight);
                        bool valid = (simpleRectangularHost || RectangleInsidePlanarFace(face, frame, rectangle, tolerance)) &&
                                     !OverlapsAny(rectangle, blockers, tolerance);
                        if (!valid)
                        {
                            high = scale;
                            continue;
                        }
                        double area = rectangle.Area;
                        if (area <= desiredArea * 1.001 && area > localBestArea)
                        {
                            localBest = rectangle;
                            localBestArea = area;
                        }
                        if (area > desiredArea) high = scale;
                        else low = scale;
                    }
                    if (localBestArea > achievedArea)
                    {
                        bestRect = localBest;
                        achievedArea = localBestArea;
                    }
                    if (achievedArea >= desiredArea * 0.95) break;
                }
                if (achievedArea >= desiredArea * 0.95) break;
            }

            if (bestRect is null || achievedArea <= tolerance * tolerance) return null;
            achievedRectangle = bestRect.Value;
            Brep? result = CreatePlanarRectangle(frame, bestRect.Value, tolerance);
            if (result == null || !result.IsValid)
            {
                achievedArea = 0.0;
                achievedRectangle = default;
                return null;
            }
            return OrientSurfaceToReference(result, MeanFaceNormal(face, tolerance), tolerance);
        }

        private static void FitRectangleDimensions(
            ref double width,
            ref double height,
            double maximumWidth,
            double maximumHeight,
            double aspect,
            double tolerance)
        {
            if (width > maximumWidth)
            {
                width = maximumWidth;
                height = width / Math.Max(aspect, tolerance);
            }
            if (height > maximumHeight)
            {
                height = maximumHeight;
                width = height * aspect;
            }
            width = Math.Min(width, maximumWidth);
            height = Math.Min(height, maximumHeight);
        }

        private static IEnumerable<Point2d> CandidateRectangleCentres(
            Rect2d usable,
            double width,
            double height)
        {
            double minX = usable.MinX + 0.5 * width;
            double maxX = usable.MaxX - 0.5 * width;
            double minY = usable.MinY + 0.5 * height;
            double maxY = usable.MaxY - 0.5 * height;
            if (maxX < minX || maxY < minY) yield break;

            Point2d centre = usable.Center;
            // Prefer one architecturally legible row, populated from the centre outwards.
            // Secondary Y rows are only fallbacks for short/irregular facade fragments.
            double[] fxValues =
            {
                0.50, 0.25, 0.75, 0.125, 0.875, 0.375, 0.625,
                0.0625, 0.9375, 0.1875, 0.8125, 0.3125, 0.6875, 0.4375, 0.5625
            };
            double[] fyValues = { 0.50, 0.35, 0.65, 0.20, 0.80 };
            var points = new List<(Point2d Point, int Row, int Column)>();
            for (int row = 0; row < fyValues.Length; row++)
            {
                for (int column = 0; column < fxValues.Length; column++)
                {
                    double fx = fxValues[column];
                    double fy = fyValues[row];
                    points.Add((new Point2d(
                        minX + fx * Math.Max(0.0, maxX - minX),
                        minY + fy * Math.Max(0.0, maxY - minY)), row, column));
                }
            }
            foreach (var candidate in points
                         .OrderBy(x => x.Row)
                         .ThenBy(x => x.Column)
                         .ThenBy(x => x.Point.DistanceTo(centre)))
                yield return candidate.Point;
        }

        private static Rect2d InflateRect(Rect2d rectangle, double amount)
        {
            if (!(amount > 0.0)) return rectangle;
            return new Rect2d(
                rectangle.MinX - amount, rectangle.MaxX + amount,
                rectangle.MinY - amount, rectangle.MaxY + amount);
        }

        private static bool TryLocalBounds(Brep brep, Plane frame, out Rect2d rectangle)
        {
            rectangle = default;
            if (brep == null) return false;
            BoundingBox box = brep.GetBoundingBox(frame);
            if (!box.IsValid) return false;
            rectangle = new Rect2d(box.Min.X, box.Max.X, box.Min.Y, box.Max.Y);
            return rectangle.IsValid;
        }

        private static bool OverlapsAny(Rect2d candidate, IReadOnlyList<Rect2d> blockers, double tolerance)
        {
            if (blockers == null || blockers.Count == 0) return false;
            double pad = Math.Max(tolerance * 2.0, 1.0e-9);
            foreach (Rect2d blocker in blockers)
            {
                if (candidate.MaxX <= blocker.MinX + pad || candidate.MinX >= blocker.MaxX - pad ||
                    candidate.MaxY <= blocker.MinY + pad || candidate.MinY >= blocker.MaxY - pad)
                    continue;
                return true;
            }
            return false;
        }

        private static bool RectangleInsidePlanarFace(
            BrepFace face,
            Plane frame,
            Rect2d rectangle,
            double tolerance)
        {
            // Corners + edge mid-points + centre are sufficient for planar trimmed
            // architectural faces and cut closest-point calls by >5×.
            double[] f = { 0.0, 0.5, 1.0 };
            foreach (double fx in f)
            {
                foreach (double fy in f)
                {
                    Point3d point = frame.PointAt(
                        rectangle.MinX + rectangle.Width * fx,
                        rectangle.MinY + rectangle.Height * fy);
                    double u;
                    double v;
                    if (!face.ClosestPoint(point, out u, out v)) return false;
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) return false;
                    Point3d closest = face.PointAt(u, v);
                    if (closest.DistanceTo(point) > Math.Max(tolerance * 20.0, 1.0e-8)) return false;
                }
            }
            return true;
        }

        private static Brep? CreatePlanarRectangle(Plane frame, Rect2d rectangle, double tolerance)
        {
            try
            {
                return Brep.CreateFromCornerPoints(
                    frame.PointAt(rectangle.MinX, rectangle.MinY),
                    frame.PointAt(rectangle.MaxX, rectangle.MinY),
                    frame.PointAt(rectangle.MaxX, rectangle.MaxY),
                    frame.PointAt(rectangle.MinX, rectangle.MaxY),
                    tolerance);
            }
            catch { return null; }
        }

        private static IReadOnlyList<Brep> CreateCurvedUvWindowPatches(
            Brep host,
            double targetAreaModel2,
            double tolerance,
            IReadOnlyList<Brep> blockers,
            int maximumModules,
            int? requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            out double createdAreaModel2)
        {
            createdAreaModel2 = 0.0;
            if (host == null || host.Faces.Count == 0 || targetAreaModel2 <= tolerance * tolerance)
                return Array.Empty<Brep>();

            double hostArea = SafeArea(host);
            if (!(hostArea > tolerance * tolerance)) return Array.Empty<Brep>();
            double target = Math.Min(targetAreaModel2, hostArea);
            int moduleLimit = Math.Max(1, Math.Min(8, maximumModules));
            BrepFace face = host.Faces[0];
            var occupiedUv = BuildUvBlockerRects(face, blockers ?? Array.Empty<Brep>());
            var result = new List<Brep>();

            // Phase 6.10: curved windows are trim-aware surface-following patches.  The search
            // happens almost entirely in UV using sampled physical areas and local normals; a
            // Brep split is performed only for the final few candidates.  This avoids the former
            // 25x13 x aspect x correction x BrepBrep loop, and—critically—does not require the
            // whole rectangular UV envelope to lie inside an irregularly trimmed facade.
            for (int module = 0; module < moduleLimit; module++)
            {
                double remaining = target - createdAreaModel2;
                if (remaining <= Math.Max(tolerance * tolerance, target * 0.0025)) break;
                int modulesLeft = moduleLimit - module;
                double desired = remaining / Math.Max(1, modulesLeft);

                Brep? patch = FindTrimAwareUvPatch(
                    face, desired, tolerance, occupiedUv,
                    requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees,
                    null, 0.0, requiredBand.HasValue ? 0.20 : 0.0, false, out double area, out Rect2d? occupiedRect);

                // If the nominal per-module target is too large for a locally available trimmed
                // region, progressively accept smaller physical panels.  Unlike alpha.92 these
                // retries reuse the cheap UV search and do not multiply Brep/Brep intersections.
                if (patch == null || area <= tolerance * tolerance)
                {
                    foreach (double factor in new[] { 0.65, 0.40, 0.25, 0.15 })
                    {
                        patch = FindTrimAwareUvPatch(
                            face, Math.Max(desired * factor, tolerance * tolerance * 25.0), tolerance, occupiedUv,
                            requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees,
                            null, 0.0, requiredBand.HasValue ? 0.20 : 0.0, false, out area, out occupiedRect);
                        if (patch != null && area > tolerance * tolerance) break;
                    }
                }

                if (patch == null || area <= tolerance * tolerance || occupiedRect is null) break;
                patch = OrientSurfaceToReference(patch, MeanFaceNormal(face, tolerance), tolerance);
                result.Add(patch);
                // The candidate UV rectangle can contain large trimmed-away regions.  Reserving
                // that gross rectangle made the next module believe that valid curved facade area
                // was occupied, which is a major reason alpha.9 stopped at 0 m² on many bands.
                // Reserve the mapped bounds of the actual trimmed patch whenever possible.
                occupiedUv.Add(TryMapBrepToUvRect(face, patch, out Rect2d actualRect)
                    ? actualRect
                    : occupiedRect.Value);
                createdAreaModel2 += area;
                if (area >= remaining * 0.985) break;
            }
            return result;
        }

        private sealed record UvCandidate(Rect2d Rect, double ApproximateArea, double BandCoverage, double Score);

        private static Brep? FindTrimAwareUvPatch(
            BrepFace face,
            double desiredArea,
            double tolerance,
            IReadOnlyList<Rect2d> occupiedUv,
            int? requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            Point3d? preferredWorldPoint,
            double minimumGapModel,
            double minimumBandCoverage,
            bool reverseFaceNormal,
            out double achievedArea,
            out Rect2d? occupiedRect)
        {
            achievedArea = 0.0;
            occupiedRect = null;
            if (face == null || !(desiredArea > tolerance * tolerance)) return null;
            Interval du = face.Domain(0);
            Interval dv = face.Domain(1);
            double faceArea = SafeArea(face.DuplicateFace(false));
            if (!(faceArea > tolerance * tolerance) || !(du.Length > 0.0) || !(dv.Length > 0.0)) return null;

            int centreU = requiredBand.HasValue ? 15 : 11;
            int centreV = requiredBand.HasValue ? 11 : 9;
            double wallTolerance = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
            var centres = new List<Point2d>();
            for (int iu = 0; iu < centreU; iu++)
            {
                double fu = centreU == 1 ? 0.50 : 0.04 + 0.92 * iu / (centreU - 1.0);
                for (int iv = 0; iv < centreV; iv++)
                {
                    double fv = centreV == 1 ? 0.50 : 0.06 + 0.88 * iv / (centreV - 1.0);
                    double u = du.ParameterAt(fu);
                    double v = dv.ParameterAt(fv);
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Vector3d normal = face.NormalAt(u, v);
                    if (face.OrientationIsReversed) normal.Reverse();
                    if (reverseFaceNormal) normal.Reverse();
                    if (BoundaryRoleRules.ClassifyNormal(normal.Z, wallTolerance) != BoundaryRole.Wall) continue;
                    if (requiredBand.HasValue && DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount) != requiredBand.Value) continue;
                    centres.Add(new Point2d(fu, fv));
                }
            }
            if (centres.Count == 0) return null;
            if (preferredWorldPoint.HasValue)
            {
                Point3d preferred = preferredWorldPoint.Value;
                centres = centres.OrderBy(x =>
                {
                    Point3d world = face.PointAt(du.ParameterAt(x.X), dv.ParameterAt(x.Y));
                    return world.DistanceTo(preferred);
                }).ToList();
            }
            else
            {
                centres = centres.OrderBy(x => Math.Abs(x.X - 0.5) + Math.Abs(x.Y - 0.5)).ToList();
            }

            BoundingBox faceBox = face.GetBoundingBox(true);
            double worldScale = faceBox.IsValid ? Math.Max(faceBox.Diagonal.Length, tolerance) : 1.0;
            double baseScale = Math.Sqrt(Math.Max(1.0e-12, desiredArea / faceArea));
            double[] aspects = { 1.50, 1.00, 2.00, 0.67 };
            double[] scaleFactors = { 2.00, 1.50, 1.10, 0.82, 0.60, 0.42, 0.28 };
            var candidates = new List<UvCandidate>();
            double requestedGapFraction = minimumGapModel > 0.0
                ? Math.Min(0.08, minimumGapModel / Math.Max(worldScale, tolerance))
                : 0.004;
            double uvMarginU = Math.Abs(du.Length) * Math.Max(0.004, requestedGapFraction);
            double uvMarginV = Math.Abs(dv.Length) * Math.Max(0.004, requestedGapFraction);

            foreach (Point2d centre in centres)
            {
                foreach (double aspect in aspects)
                {
                    double au = Math.Sqrt(aspect);
                    double av = 1.0 / au;
                    double maxScaleU = 2.0 * Math.Min(centre.X, 1.0 - centre.X) / au;
                    double maxScaleV = 2.0 * Math.Min(centre.Y, 1.0 - centre.Y) / av;
                    double maxScale = Math.Min(maxScaleU, maxScaleV) * 0.995;
                    if (maxScale <= 0.004) continue;

                    foreach (double factor in scaleFactors)
                    {
                        double scale = Math.Min(maxScale, Math.Max(0.008, baseScale * factor));
                        double halfU = 0.5 * du.Length * scale * au;
                        double halfV = 0.5 * dv.Length * scale * av;
                        var rect = new Rect2d(
                            du.ParameterAt(centre.X) - halfU,
                            du.ParameterAt(centre.X) + halfU,
                            dv.ParameterAt(centre.Y) - halfV,
                            dv.ParameterAt(centre.Y) + halfV);
                        if (!rect.IsValid || RectOverlapsAny(rect, occupiedUv, uvMarginU, uvMarginV)) continue;
                        // Architectural automatic windows must remain four-sided surface patches.
                        // Do not accept UV envelopes that cross a trim, atrium edge or facade seam;
                        // the previous trim-tolerant search could return triangular islands which
                        // looked like glazing shards and could intersect neighbouring windows.
                        if (!UvRectangleFullyInsideFace(face, rect)) continue;

                        var estimate = EstimateTrimAwareUvArea(
                            face, rect, requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees, reverseFaceNormal);
                        if (!(estimate.Area > tolerance * tolerance)) continue;
                        // A split architectural window is owned by one directional band. It must
                        // therefore remain almost entirely inside that band; otherwise two independent
                        // band passes can place physically intersecting windows around a curved seam.
                        // Non-split/legacy callers may still request the historical weak threshold.
                        if (requiredBand.HasValue && estimate.BandCoverage + 1.0e-9 < minimumBandCoverage) continue;

                        double ratio = estimate.Area / desiredArea;
                        double sizePenalty = Math.Abs(Math.Log(Math.Max(1.0e-9, ratio)));
                        if (ratio > 1.20) sizePenalty += (ratio - 1.20) * 1.5;
                        double centrePenalty;
                        if (preferredWorldPoint.HasValue)
                        {
                            Point3d worldCentre = face.PointAt(du.ParameterAt(centre.X), dv.ParameterAt(centre.Y));
                            centrePenalty = 0.40 * worldCentre.DistanceTo(preferredWorldPoint.Value) / worldScale;
                        }
                        else
                        {
                            centrePenalty = 0.035 * (Math.Abs(centre.X - 0.5) + Math.Abs(centre.Y - 0.5));
                        }
                        double bandPenalty = requiredBand.HasValue ? 0.20 * (1.0 - estimate.BandCoverage) : 0.0;
                        candidates.Add(new UvCandidate(rect, estimate.Area, estimate.BandCoverage, sizePenalty + centrePenalty + bandPenalty));
                    }
                }
            }

            foreach (UvCandidate candidate in candidates
                         .OrderBy(x => x.Score)
                         .ThenByDescending(x => Math.Min(x.ApproximateArea, desiredArea))
                         .Take(12))
            {
                Brep? exact = CreateTrimAwareFacePatch(face, candidate.Rect, tolerance);
                if (exact == null || !exact.IsValid || exact.Faces.Count != 1 || exact.Faces[0].Loops.Count != 1) continue;
                double exactArea = SafeArea(exact);
                if (!(exactArea > tolerance * tolerance)) continue;

                Rect2d exactRect = candidate.Rect;
                // One metric correction is enough after the sampled physical-area search.  It is
                // intentionally capped to avoid returning to the previous iterative geometry loop.
                if (exactArea > desiredArea * 1.08 || exactArea < desiredArea * 0.80)
                {
                    double factor = Math.Sqrt(desiredArea / exactArea);
                    factor = Math.Max(0.72, Math.Min(1.18, factor));
                    Rect2d corrected = ScaleRect(candidate.Rect, factor, du, dv);
                    if (corrected.IsValid && !RectOverlapsAny(corrected, occupiedUv, uvMarginU, uvMarginV))
                    {
                        var correctedEstimate = EstimateTrimAwareUvArea(
                            face, corrected, requiredBand, northAngleDegrees, sectorCount, minimumWallTiltDegrees, reverseFaceNormal);
                        if (!requiredBand.HasValue || correctedEstimate.BandCoverage + 1.0e-9 >= minimumBandCoverage)
                        {
                            Brep? correctedPatch = CreateTrimAwareFacePatch(face, corrected, tolerance);
                            double correctedArea = correctedPatch == null ? 0.0 : SafeArea(correctedPatch);
                            if (correctedPatch != null && correctedPatch.IsValid && correctedPatch.Faces.Count == 1 &&
                                correctedPatch.Faces[0].Loops.Count == 1 && correctedArea > tolerance * tolerance &&
                                Math.Abs(correctedArea - desiredArea) < Math.Abs(exactArea - desiredArea))
                            {
                                exact = correctedPatch;
                                exactArea = correctedArea;
                                exactRect = corrected;
                            }
                        }
                    }
                }

                // Never satisfy a WWR target by accepting a grossly oversized trimmed fragment.
                // Under-sized patches are useful because subsequent modules can fill the remainder.
                if (exactArea > desiredArea * 1.10) continue;

                achievedArea = exactArea;
                occupiedRect = exactRect;
                return exact;
            }
            return null;
        }

        private static bool UvRectangleFullyInsideFace(BrepFace face, Rect2d rect)
        {
            if (face == null || !rect.IsValid) return false;
            // Corners, edge mid-points and interior points.  A rectangle crossing a trim
            // or hole is rejected before any expensive Brep split is attempted.
            double[] f = { 0.0, 0.25, 0.50, 0.75, 1.0 };
            foreach (double fu in f)
            {
                foreach (double fv in f)
                {
                    double u = rect.MinX + fu * rect.Width;
                    double v = rect.MinY + fv * rect.Height;
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior)
                        return false;
                }
            }
            return true;
        }

        private static (double Area, double BandCoverage) EstimateTrimAwareUvArea(
            BrepFace face,
            Rect2d rect,
            int? requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees,
            bool reverseFaceNormal = false)
        {
            const int cellsU = 5;
            const int cellsV = 5;
            double area = 0.0;
            double matchingArea = 0.0;
            double wallTolerance = BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees);
            for (int iu = 0; iu < cellsU; iu++)
            {
                double u0 = rect.MinX + iu * rect.Width / cellsU;
                double u1 = rect.MinX + (iu + 1) * rect.Width / cellsU;
                double uc = 0.5 * (u0 + u1);
                for (int iv = 0; iv < cellsV; iv++)
                {
                    double v0 = rect.MinY + iv * rect.Height / cellsV;
                    double v1 = rect.MinY + (iv + 1) * rect.Height / cellsV;
                    double vc = 0.5 * (v0 + v1);
                    if (face.IsPointOnFace(uc, vc) == PointFaceRelation.Exterior) continue;

                    Point3d p00 = face.PointAt(u0, v0);
                    Point3d p10 = face.PointAt(u1, v0);
                    Point3d p11 = face.PointAt(u1, v1);
                    Point3d p01 = face.PointAt(u0, v1);
                    double cellArea = TriangleArea(p00, p10, p11) + TriangleArea(p00, p11, p01);
                    if (!(cellArea > 0.0) || !double.IsFinite(cellArea)) continue;
                    area += cellArea;

                    if (!requiredBand.HasValue)
                    {
                        matchingArea += cellArea;
                        continue;
                    }
                    Vector3d normal = face.NormalAt(uc, vc);
                    if (face.OrientationIsReversed) normal.Reverse();
                    if (reverseFaceNormal) normal.Reverse();
                    if (BoundaryRoleRules.ClassifyNormal(normal.Z, wallTolerance) == BoundaryRole.Wall &&
                        DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount) == requiredBand.Value)
                        matchingArea += cellArea;
                }
            }
            return (area, area > 0.0 ? matchingArea / area : 0.0);
        }

        private static double TriangleArea(Point3d a, Point3d b, Point3d c)
        {
            Vector3d ab = b - a;
            Vector3d ac = c - a;
            return 0.5 * Vector3d.CrossProduct(ab, ac).Length;
        }

        private static Rect2d ScaleRect(Rect2d rect, double factor, Interval du, Interval dv)
        {
            Point2d c = rect.Center;
            double halfU = 0.5 * rect.Width * factor;
            double halfV = 0.5 * rect.Height * factor;
            return new Rect2d(
                Math.Max(du.Min, c.X - halfU), Math.Min(du.Max, c.X + halfU),
                Math.Max(dv.Min, c.Y - halfV), Math.Min(dv.Max, c.Y + halfV));
        }

        private static List<Rect2d> BuildUvBlockerRects(BrepFace face, IReadOnlyList<Brep> blockers)
        {
            var result = new List<Rect2d>();
            if (blockers == null) return result;
            foreach (Brep blocker in blockers)
            {
                if (TryMapBrepToUvRect(face, blocker, out Rect2d rect)) result.Add(rect);
            }
            return result;
        }

        private static bool TryMapBrepToUvRect(BrepFace face, Brep brep, out Rect2d rect)
        {
            rect = default;
            if (face == null || brep == null || !brep.IsValid) return false;
            Point3d[] vertices;
            try { vertices = brep.Vertices.Select(x => x.Location).ToArray(); }
            catch { return false; }
            if (vertices.Length == 0) return false;
            double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
            double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;
            int mapped = 0;
            double scale = Math.Max(1.0, brep.GetBoundingBox(true).Diagonal.Length);
            foreach (Point3d point in vertices)
            {
                if (!face.ClosestPoint(point, out double u, out double v)) continue;
                Point3d onFace = face.PointAt(u, v);
                if (onFace.DistanceTo(point) > scale * 1.0e-4) continue;
                minU = Math.Min(minU, u); maxU = Math.Max(maxU, u);
                minV = Math.Min(minV, v); maxV = Math.Max(maxV, v);
                mapped++;
            }
            if (mapped < 2 || !(maxU > minU) || !(maxV > minV)) return false;
            rect = new Rect2d(minU, maxU, minV, maxV);
            return rect.IsValid;
        }

        private static bool RectOverlapsAny(Rect2d rect, IReadOnlyList<Rect2d> occupied, double marginU, double marginV)
        {
            foreach (Rect2d other in occupied)
            {
                if (rect.MaxX <= other.MinX - marginU || rect.MinX >= other.MaxX + marginU ||
                    rect.MaxY <= other.MinY - marginV || rect.MinY >= other.MaxY + marginV)
                    continue;
                return true;
            }
            return false;
        }

        private static Brep? CreateTrimAwareFacePatch(BrepFace face, Rect2d rect, double tolerance)
        {
            try
            {
                Interval du = face.Domain(0);
                Interval dv = face.Domain(1);
                var cutters = new List<Curve>();
                void AddIso(int direction, double parameter, Interval domain)
                {
                    double eps = Math.Abs(domain.Length) * 1.0e-8;
                    if (parameter <= domain.Min + eps || parameter >= domain.Max - eps) return;
                    Curve[] curves = face.TrimAwareIsoCurve(direction, parameter);
                    if (curves != null) cutters.AddRange(curves.Where(x => x != null && x.IsValid));
                }
                // RhinoCommon IsoCurve/TrimAwareIsoCurve direction denotes the curve direction:
                // fixed-U boundaries therefore use direction=1 (V-running curves), while
                // fixed-V boundaries use direction=0 (U-running curves).
                AddIso(1, rect.MinX, du); AddIso(1, rect.MaxX, du);
                AddIso(0, rect.MinY, dv); AddIso(0, rect.MaxY, dv);

                Brep? split = cutters.Count > 0 ? face.Split(cutters, Math.Max(tolerance * 5.0, 1.0e-9)) : null;
                IEnumerable<BrepFace> pieces = split != null && split.Faces.Count > 0
                    ? split.Faces.Cast<BrepFace>()
                    : new[] { face };
                var selected = new List<Brep>();
                foreach (BrepFace pieceFace in pieces)
                {
                    Brep piece = pieceFace.DuplicateFace(false);
                    if (piece == null || !piece.IsValid) continue;
                    Point3d centroid = SafeCentroid(piece);
                    if (!face.ClosestPoint(centroid, out double u, out double v)) continue;
                    if (u < rect.MinX - 1.0e-9 || u > rect.MaxX + 1.0e-9 ||
                        v < rect.MinY - 1.0e-9 || v > rect.MaxY + 1.0e-9) continue;
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    selected.Add(piece);
                }
                if (selected.Count == 0) return null;
                if (selected.Count == 1) return selected[0];
                Brep[] joined = Brep.JoinBreps(selected, Math.Max(tolerance * 5.0, 1.0e-9));
                if (joined != null && joined.Length == 1 && joined[0].IsValid) return joined[0];

                // Trimmed facades can produce several disconnected islands inside one UV envelope.
                // A single opening must remain connected; retain the largest island and let the next
                // automatic module fill the remaining target rather than manufacturing a multi-island window.
                return selected.OrderByDescending(SafeArea).FirstOrDefault();
            }
            catch { return null; }
        }

        private static double UvCellNormalSpreadDegrees(
            BrepFace face,
            double u0,
            double u1,
            double v0,
            double v1)
        {
            double uc = 0.5 * (u0 + u1);
            double vc = 0.5 * (v0 + v1);
            Vector3d centre = face.NormalAt(uc, vc);
            if (face.OrientationIsReversed) centre.Reverse();
            if (!centre.Unitize()) return 180.0;
            double maximum = 0.0;
            double[] f = { 0.0, 0.5, 1.0 };
            foreach (double fu in f)
            {
                foreach (double fv in f)
                {
                    double u = u0 + fu * (u1 - u0);
                    double v = v0 + fv * (v1 - v0);
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Vector3d normal = face.NormalAt(u, v);
                    if (face.OrientationIsReversed) normal.Reverse();
                    if (!normal.Unitize()) continue;
                    double dot = Math.Max(-1.0, Math.Min(1.0, Vector3d.Multiply(centre, normal)));
                    maximum = Math.Max(maximum, Math.Acos(dot) * 180.0 / Math.PI);
                }
            }
            return maximum;
        }

        private static double UvCellBandCoverage(
            BrepFace face,
            double u0,
            double u1,
            double v0,
            double v1,
            int requiredBand,
            double northAngleDegrees,
            int sectorCount,
            double minimumWallTiltDegrees)
        {
            int valid = 0;
            int matching = 0;
            for (int iu = 0; iu < 4; iu++)
            {
                double u = u0 + (iu + 0.5) * (u1 - u0) / 4.0;
                for (int iv = 0; iv < 4; iv++)
                {
                    double v = v0 + (iv + 0.5) * (v1 - v0) / 4.0;
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Vector3d normal = face.NormalAt(u, v);
                    if (face.OrientationIsReversed) normal.Reverse();
                    BoundaryRole role = BoundaryRoleRules.ClassifyNormal(normal.Z,
                        BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(minimumWallTiltDegrees));
                    valid++;
                    if (role == BoundaryRole.Wall &&
                        DirectionalBandIndexFromNormal(normal, northAngleDegrees, sectorCount) == requiredBand) matching++;
                }
            }
            return valid > 0 ? matching / (double)valid : 0.0;
        }

        public static IReadOnlyList<Brep> SplitOpaqueSurface(
            Brep host,
            IReadOnlyList<Brep> openings,
            double tolerance,
            out bool exact)
        {
            exact = openings == null || openings.Count == 0;
            if (host == null) return Array.Empty<Brep>();
            if (openings == null || openings.Count == 0) return new[] { host.DuplicateBrep() };
            var cutters = new List<Curve>();
            foreach (Brep opening in openings)
            {
                if (opening == null) continue;
                try { cutters.AddRange(opening.DuplicateEdgeCurves(true)); }
                catch { }
            }
            if (cutters.Count == 0) return Array.Empty<Brep>();
            Brep? split = null;
            try { split = host.Faces[0].Split(cutters, tolerance * 5.0); }
            catch { }
            if (split == null || split.Faces.Count <= 1) return Array.Empty<Brep>();

            var opaque = new List<Brep>();
            foreach (BrepFace face in split.Faces)
            {
                Brep piece = face.DuplicateFace(false);
                Point3d centroid = SafeCentroid(piece);
                bool isOpening = false;
                foreach (Brep opening in openings)
                {
                    if (opening == null || opening.Faces.Count == 0) continue;
                    double u;
                    double v;
                    BrepFace openingFace = opening.Faces[0];
                    if (!openingFace.ClosestPoint(centroid, out u, out v)) continue;
                    if (openingFace.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    Point3d closest = openingFace.PointAt(u, v);
                    if (closest.DistanceTo(centroid) <= tolerance * 30.0)
                    {
                        isOpening = true;
                        break;
                    }
                }
                if (!isOpening) opaque.Add(piece);
            }
            exact = opaque.Count > 0;
            return opaque;
        }

        private static Brep? ScaleUvPatchToArea(BrepFace hostFace, Brep patch, double targetArea, double tolerance)
        {
            BrepFace patchFace = patch.Faces[0];
            Interval du = patchFace.Domain(0);
            Interval dv = patchFace.Domain(1);
            double uc = du.Mid;
            double vc = dv.Mid;
            double low = 0.05;
            double high = 1.0;
            Brep? best = null;
            for (int i = 0; i < 20; i++)
            {
                double scale = 0.5 * (low + high);
                Interval u = new Interval(uc - du.Length * scale * 0.5, uc + du.Length * scale * 0.5);
                Interval v = new Interval(vc - dv.Length * scale * 0.5, vc + dv.Length * scale * 0.5);
                Brep? candidate = TrimSurfacePatch(hostFace.DuplicateSurface(), u.Min, u.Max, v.Min, v.Max);
                if (candidate == null) { high = scale; continue; }
                double area = SafeArea(candidate);
                if (area <= targetArea)
                {
                    best = candidate;
                    low = scale;
                }
                else high = scale;
            }
            return best;
        }

        private static bool UvCellInside(BrepFace face, double u0, double u1, double v0, double v1)
        {
            double[] us = { u0, 0.5 * (u0 + u1), u1 };
            double[] vs = { v0, 0.5 * (v0 + v1), v1 };
            foreach (double u in us)
                foreach (double v in vs)
                    if (face.IsPointOnFace(u, v) == PointFaceRelation.Exterior) return false;
            return true;
        }

        private static Brep? TrimSurfacePatch(Surface surface, double u0, double u1, double v0, double v1)
        {
            if (!(u1 > u0) || !(v1 > v0)) return null;
            try
            {
                Surface? trimmed = surface.Trim(new Interval(u0, u1), new Interval(v0, v1));
                return trimmed == null ? null : Brep.CreateFromSurface(trimmed);
            }
            catch { return null; }
        }

        /// <summary>
        /// Final geometric safety gate for authored opening previews on different host boundaries.
        /// Same-host spacing is handled in the local/UV layout routines; this method catches the
        /// remaining seam case where previews authored independently on neighbouring facade pieces
        /// physically intersect in model space. Bounding boxes are used only as a cheap reject;
        /// an actual Brep/Brep intersection is required before a preview is rejected.
        /// </summary>
        public static bool SurfacePatchesIntersect(Brep candidate, Brep other, double tolerance)
        {
            if (candidate == null || other == null || !candidate.IsValid || !other.IsValid) return false;
            double tol = Math.Max(Math.Abs(tolerance), 1.0e-9);
            BoundingBox a = candidate.GetBoundingBox(true);
            BoundingBox b = other.GetBoundingBox(true);
            if (!BoundingBoxesNear(a, b, tol * 5.0)) return false;
            try
            {
                if (!Intersection.BrepBrep(candidate, other, tol, out Curve[] curves, out Point3d[] points))
                    return false;
                if (curves != null && curves.Any(c => c != null && c.IsValid && c.GetLength() > tol * 2.0))
                    return true;
                // Isolated contact at a corner/edge is not a window overlap. Require at least two
                // distinct intersection points before treating point-only output as a conflict.
                if (points != null && points.Length >= 2)
                {
                    for (int i = 0; i < points.Length; i++)
                    for (int j = i + 1; j < points.Length; j++)
                        if (points[i].DistanceTo(points[j]) > tol * 2.0) return true;
                }
            }
            catch { }
            return false;
        }

        private static bool IntersectsAny(Brep candidate, IReadOnlyList<Brep> blockers, double tolerance)
        {
            if (blockers == null || blockers.Count == 0) return false;
            BoundingBox box = candidate.GetBoundingBox(true);
            foreach (Brep blocker in blockers)
            {
                if (blocker == null || !BoundingBoxesNear(box, blocker.GetBoundingBox(true), tolerance * 5.0)) continue;
                Curve[]? curves = null;
                Point3d[]? points = null;
                try
                {
                    if (Intersection.BrepBrep(candidate, blocker, tolerance, out curves, out points) &&
                        ((curves != null && curves.Length > 0) || (points != null && points.Length > 0)))
                        return true;
                }
                catch { }
                BoundingBox blockerBox = blocker.GetBoundingBox(true);
                if (box.Contains(blockerBox.Center) || blockerBox.Contains(box.Center)) return true;
            }
            return false;
        }

        private static Point3d ToPoint(Point3f point) => new Point3d(point.X, point.Y, point.Z);
        private static double Clamp(double value, double minimum, double maximum) => Math.Max(minimum, Math.Min(maximum, value));
        private static double Angle360(double value)
        {
            double result = value % 360.0;
            return result < 0.0 ? result + 360.0 : result;
        }
    }
}
