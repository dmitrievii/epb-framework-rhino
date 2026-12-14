using System;
using System.Collections.Generic;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using Rhino.Geometry;

namespace IVANCALC.BuildingCreator.Rhino
{
    public sealed class RhinoBuildingCreatorRequest
    {
        public IReadOnlyList<Brep> Buildings { get; set; } = Array.Empty<Brep>();
        public IReadOnlyList<string> BuildingKeys { get; set; } = Array.Empty<string>();
        public IReadOnlyList<Brep> Zones { get; set; } = Array.Empty<Brep>();
        public IReadOnlyList<string> ZoneKeys { get; set; } = Array.Empty<string>();
        /// <summary>Optional semantic source-group name parallel to Zones. Does not participate in stable geometry identity.</summary>
        public IReadOnlyList<string> ZoneGroups { get; set; } = Array.Empty<string>();
        public IReadOnlyList<double> StoreyHeightsM { get; set; } = new[] { 3.0 };
        public double GroundElevationModel { get; set; }
        public IReadOnlyList<Brep> ManualWindows { get; set; } = Array.Empty<Brep>();
        /// <summary>Materialize lightweight legacy SolarTarget preview/reference geometry when requested. Phase 6.13 keeps masked solar ownership analytical and does not cut exact CAD Breps in the BuildingCreator hot path.</summary>
        public bool GenerateSolarTargets { get; set; }
        /// <summary>Materialize Brep representations for analytical curved openings only when downstream geometry outputs require them.</summary>
        public bool MaterializeOpeningBreps { get; set; }
        /// <summary>Materialize role-specific Breps for Surface Geometry output. Analytical areas remain authoritative.</summary>
        public bool MaterializeSurfaceElementBreps { get; set; }
        /// <summary>Build lightweight cached-cell role meshes only when the Grasshopper viewport needs local free-form role colouring.</summary>
        public bool GenerateBoundaryRolePreviewMeshes { get; set; }
        /// <summary>Content key for geometry/topology/domain state. Opening-layout controls are intentionally excluded.</summary>
        public string TopologyCacheKey { get; set; } = string.Empty;
        public BuildingCreatorSettings Settings { get; set; } = new BuildingCreatorSettings();
        public double ModelToMetres { get; set; } = 1.0;
        public double ToleranceModel { get; set; } = 0.001;
    }

    public sealed class SolarSurfaceTarget
    {
        public SolarSurfaceTarget(SolarSurfaceReference reference, Brep geometry)
        {
            Reference = reference ?? throw new ArgumentNullException(nameof(reference));
            Geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
        }
        public SolarSurfaceReference Reference { get; }
        public Brep Geometry { get; }
        public string SurfaceElementId => Reference.Identity.SurfaceElementId;
        public string GeometryRevision => Reference.Identity.GeometryRevision;
        public override string ToString() => Reference.ToString();
    }

    public sealed class RhinoBuildingCreatorResult
    {
        public BuildingModelSnapshot Model { get; set; } = new BuildingModelSnapshot();
        public IReadOnlyDictionary<string, Brep> BuildingGeometry { get; set; } = new Dictionary<string, Brep>();
        public IReadOnlyDictionary<string, Brep> ZoneGeometry { get; set; } = new Dictionary<string, Brep>();
        public IReadOnlyDictionary<string, Brep> BoundaryGeometry { get; set; } = new Dictionary<string, Brep>();
        /// <summary>
        /// Boundary-wide semantic outward normals keyed by BoundaryId. These remain useful for
        /// analytical summaries and as a preview fallback, but a concave/atrium host can require
        /// a local sign resolved at the opening centroid against the owning closed zone solid.
        /// The boundary-wide vector itself is still resolved against the owning closed zone solid;
        /// Brep preview consumers should therefore resolve the local host normal first and use
        /// this map only when the owner-zone point-in-solid probe is ambiguous or unavailable.
        /// </summary>
        public IReadOnlyDictionary<string, Vector3d> BoundaryOutwardNormals { get; set; } = new Dictionary<string, Vector3d>();
        public IReadOnlyDictionary<string, Brep> OpeningGeometry { get; set; } = new Dictionary<string, Brep>();
        /// <summary>Lightweight pre-offset mesh previews for CurvedAdaptiveMask openings. These avoid Mesh→Brep conversion in normal viewport use.</summary>
        public IReadOnlyDictionary<string, Mesh> OpeningPreviewMeshes { get; set; } = new Dictionary<string, Mesh>();
        /// <summary>Optional local-role viewport meshes keyed by boundary then Wall/Roof/Floor. They are visual only; analytical role partitions remain authoritative.</summary>
        public IReadOnlyDictionary<string, IReadOnlyDictionary<BoundaryRole, Mesh>> BoundaryRolePreviewMeshes { get; set; } = new Dictionary<string, IReadOnlyDictionary<BoundaryRole, Mesh>>();
        public IReadOnlyDictionary<string, Brep> SurfaceElementGeometry { get; set; } = new Dictionary<string, Brep>();
        public IReadOnlyDictionary<string, Brep> UnzonedGeometry { get; set; } = new Dictionary<string, Brep>();
        public IReadOnlyList<SolarSurfaceTarget> SolarTargets { get; set; } = Array.Empty<SolarSurfaceTarget>();
        public string Report { get; set; } = string.Empty;
    }
}
