#if !GRASSHOPPER_STUBS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Grasshopper;
using Grasshopper.GUI.Base;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.BuildingCreator.Rhino;
using IVANCALC.Compute;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace IVANCALC.Eaw.Grasshopper.Components
{
    public sealed class ZoneGeneratorComponent : GH_Component
    {
        private const string Version = "0.7.22-alpha.1-m2-geometry-closure";
        private const string AutoControllerMarker = "IVANCALC_BUILDINGCREATOR_AUTO";
        private bool _controllersScheduled;
        private readonly List<PreviewItem> _previewItems = new List<PreviewItem>();
        private readonly List<PreviewLabel> _previewLabels = new List<PreviewLabel>();
        private BoundingBox _clippingBox = BoundingBox.Empty;
        private string _resultCacheKey = string.Empty;
        private readonly BuildingCreatorEngine _engine = new BuildingCreatorEngine();
        private RhinoBuildingCreatorResult? _resultCache;
        private string _previewCacheKey = string.Empty;

        private static readonly EawDynamicInputSpec BuildingsInput = new("Buildings", "Buildings", "Optional closed building Breps. Multiple buildings are supported.", GH_ParamAccess.list, EawDynamicInputKind.Generic);
        private static readonly EawDynamicInputSpec BuildingKeysInput = new("BuildingKeys", "BuildingKeys", "Optional persistent external keys matching Buildings. Empty uses deterministic geometry identity.", GH_ParamAccess.list, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec ZonesInput = new("Zones", "Zones", "Optional explicit closed zone Breps or Explicit Zone Group values. Grouped inputs preserve semantic SourceGroup metadata without changing stable ZoneId identity.", GH_ParamAccess.list, EawDynamicInputKind.Generic);
        private static readonly EawDynamicInputSpec ZoneKeysInput = new("ZoneKeys", "ZoneKeys", "Optional persistent external keys matching explicit Zones.", GH_ParamAccess.list, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec ZoneModeInput = new("ZoneMode", "ZoneMode", "Auto, AutomaticFromBuildings, ExplicitZones or Hybrid.", GH_ParamAccess.item, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec StoreyHeightsInput = new("StoreyHeights", "StoreyHeights", "Floor-to-floor heights [m]. The last list value repeats for all higher storeys.", GH_ParamAccess.list, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec GroundElevationInput = new("GroundElevation", "GroundElevation", "Horizontal ground elevation [m]. Default 0.0 m (World XY). No automatic slider is created.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec ManualWindowsInput = new("ManualWindows", "ManualWindows", "Optional planar or curved manual transparent-opening surfaces. Wall fragments compile as Window; roof fragments compile as Rooflight. Sources crossing multiple zone-owned surfaces are fragmented analytically by host.", GH_ParamAccess.list, EawDynamicInputKind.Generic);
        private static readonly EawDynamicInputSpec WindowModeInput = new("WindowMode", "WindowMode", "Three primary modes: WWR, Glazing Ratio, Manual. In WWR and Glazing Ratio modes, connected ManualWindows are retained and subtract from the automatic glazing target; Manual creates only the connected manual openings.", GH_ParamAccess.item, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec GlazingRatioInput = new("GlazingRatio", "GlazingRatio", "Glazing-to-floor ratio. Present only in Glazing Ratio mode. Connected manual windows count toward this target and reduce the remaining automatic area.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec WallMinTiltInput = new("WallMinTilt", "WallMinTilt", "Minimum surface tilt from horizontal [deg] that is classified as wall-like. Default 60°. No automatic slider is created.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec OrientationValuesInput = new("OrientationValues", "OrientationValues", "WWR/GFR values in equal authoring azimuth bands (one value = entire facade). Curved surfaces are independently sampled in at least 24 local computational orientation bands.", GH_ParamAccess.list, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec NorthAngleInput = new("NorthAngle", "NorthAngle", "Clockwise angle [deg] from Rhino +Y to geographic north. Default 0°. No automatic slider is created.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec MinZoneHeightInput = new("MinZoneHeight", "MinZoneHeight", "Minimum valid automatic zone height [m].", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec MaxTopExtensionInput = new("MaxTopExtension", "MaxTopExtension", "Maximum top remainder [m] added to the highest complete storey. Larger remainder becomes UnzonedVolume.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec AdjacencyGapInput = new("AdjacencyGap", "AdjacencyGap", "Maximum construction gap [m] for matching opposite zone/building boundaries. Default 0.40 m. No automatic slider is created.", GH_ParamAccess.item, EawDynamicInputKind.Number);
        private static readonly EawDynamicInputSpec PreviewModeInput = new("PreviewMode", "PreviewMode", "Complete, Zones, Boundaries, Openings, SolarTargets or Off.", GH_ParamAccess.item, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec LabelModeInput = new("LabelMode", "LabelMode", "Off, Zones, Boundaries, Openings or All.", GH_ParamAccess.item, EawDynamicInputKind.Text);
        private static readonly EawDynamicInputSpec RunInput = new("Run", "Run", "Execute BuildingCreator.", GH_ParamAccess.item, EawDynamicInputKind.Boolean);
        private static readonly EawDynamicInputSpec SplitWindowsInput = new("SplitWindows", "SplitWindows", "Advanced: split automatically generated glazing into architecturally proportioned modules. Optional; default false. No controller is auto-created.", GH_ParamAccess.item, EawDynamicInputKind.Boolean);

        public ZoneGeneratorComponent()
            : base(
                "Zone Generator",
                "Zones",
                "Generates buildings/storeys/zones, classifies roof/wall/floor/ground/adjacency boundaries, creates windows and stable surface identities for direct EAW building-physics materialization.",
                "EAW",
                "02 Geometry")
        {
        }

        public override Guid ComponentGuid => new Guid("A37A4E9A-AB61-4D9F-9BB1-2E183C06F6D3");
        public override GH_Exposure Exposure => GH_Exposure.primary;
        protected override Bitmap? Icon => null;
        public override BoundingBox ClippingBox => _clippingBox;

        protected override void RegisterInputParams(GH_InputParamManager p)
        {
            foreach (var spec in DesiredInputs("WWR")) AddInput(p, spec);
        }

        private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(string windowModeText)
        {
            var mode = ParseWindowMode(windowModeText);
            var glazingToFloor = mode == WindowCreationMode.GlazingToFloorRatio;
            var result = new List<EawDynamicInputSpec>
            {
                BuildingsInput, BuildingKeysInput, ZonesInput, ZoneKeysInput, ZoneModeInput, StoreyHeightsInput, GroundElevationInput, ManualWindowsInput, WindowModeInput
            };
            if (glazingToFloor) result.Add(GlazingRatioInput);
            result.AddRange(new[] { WallMinTiltInput, OrientationValuesInput, NorthAngleInput, MinZoneHeightInput, MaxTopExtensionInput, AdjacencyGapInput, PreviewModeInput, LabelModeInput, RunInput, SplitWindowsInput });
            return result;
        }

        private static void AddInput(GH_InputParamManager p, EawDynamicInputSpec spec)
        {
            var index = spec.Kind switch
            {
                EawDynamicInputKind.Text => p.AddTextParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
                EawDynamicInputKind.Number => p.AddNumberParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
                EawDynamicInputKind.Boolean => p.AddBooleanParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
                EawDynamicInputKind.Generic => p.AddGenericParameter(spec.Name, spec.NickName, spec.Description, spec.Access),
                _ => throw new ArgumentOutOfRangeException(nameof(spec.Kind), spec.Kind, null),
            };
            p[index].Optional = spec.Optional;
        }

        protected override void RegisterOutputParams(GH_OutputParamManager p)
        {
            p.AddGenericParameter("Model", "Model", "Typed BuildingCreator snapshot with stable entity IDs, zone topology and surface identities. Connect directly to Building Physics Preset.", GH_ParamAccess.item);
            p.AddBrepParameter("Buildings", "Buildings", "Normalized building solids ordered by BuildingId.", GH_ParamAccess.list);
            p.AddBrepParameter("Zones", "Zones", "Closed zone solids ordered by building, storey and component.", GH_ParamAccess.list);
            p.AddBrepParameter("Outdoor", "Outdoor", "Zone boundary pieces classified as Outdoors.", GH_ParamAccess.list);
            p.AddBrepParameter("AdjacentZones", "AdjacentZones", "Zone boundary sides adjacent to another zone. Same-regime interfaces are internal; differing conditioning regimes fail closed until a source-backed inter-zone heat-flow route is implemented.", GH_ParamAccess.list);
            p.AddBrepParameter("AdjacentBuildings", "AdjacentBuildings", "Zone boundary sides adjacent to another building. They are retained as explicit topology and are not treated as outdoor transmission.", GH_ParamAccess.list);
            p.AddBrepParameter("Roof", "Roof", "Outdoor opaque roof surface elements. Role-specific roof geometry is used for mixed/curved hosts when materialized; suitable for direct PV geometry authoring.", GH_ParamAccess.list);
            p.AddBrepParameter("Ground", "Ground", "Zone boundary pieces classified as Ground.", GH_ParamAccess.list);
            p.AddBrepParameter("Interior", "Interior", "Zone boundary pieces facing unmodelled space inside an assigned building; initially adiabatic.", GH_ParamAccess.list);
            p.AddBrepParameter("Openings", "Openings", "Manual and automatically generated window fragments owned by individual zones.", GH_ParamAccess.list);
            p.AddGenericParameter("SolarTargets", "SolarTargets", "Outdoors opaque/window surface targets. Each target carries SurfaceElementId and GeometryRevision.", GH_ParamAccess.list);
            p.AddBrepParameter("Unzoned", "Unzoned", "Building residual volumes not converted into automatic zones.", GH_ParamAccess.list);
            p.AddTextParameter("Report", "Report", "Readable model, topology, identity, allocation and validation report.", GH_ParamAccess.item);
            p.AddTextParameter("Zone IDs", "Zone IDs", "Stable generated zone IDs in the same order as Zones geometry.", GH_ParamAccess.list);
            p.AddBrepParameter("Surface Geometry", "Surface Geometry", "Reference Breps ordered by stable SurfaceElementId for Energy 3D Viewer. Analytical AreaM2 and local role masks are authoritative; mixed curved role partitions are lazily faceted from cached cells and exact CAD window cutting is intentionally not performed.", GH_ParamAccess.list);
            p.AddTextParameter("Surface IDs", "Surface IDs", "Stable SurfaceElementIds in the same order as Surface Geometry.", GH_ParamAccess.list);
            p.AddGenericParameter("Zone Groups", "Zone Groups", "Named analytical Zone Sets reconstructed from Explicit Zone Group inputs. Empty for automatic/ungrouped zones.", GH_ParamAccess.list);
        }

        public override void AddedToDocument(GH_Document document)
        {
            base.AddedToDocument(document);
            foreach (IGH_Param output in Params.Output)
            {
                if (output is IGH_PreviewObject preview) preview.Hidden = true;
            }
            ScheduleDefaultControllers(document);
        }

        protected override void SolveInstance(IGH_DataAccess da)
        {
            var componentTotal = Stopwatch.StartNew();
            var inputTimer = Stopwatch.StartNew();
            ScheduleDefaultControllers(OnPingDocument());

            var rawBuildings = new List<object>();
            var buildingKeys = new List<string>();
            var rawZones = new List<object>();
            var zoneKeys = new List<string>();
            string zoneModeText = "Auto";
            var storeyHeights = new List<double>();
            double groundElevationM = 0.0;
            var rawWindows = new List<object>();
            string windowModeText = "WWR";
            double glazingRatio = 0.30;
            double wallMinTilt = 60.0;
            var orientationValues = new List<double>();
            double northAngle = 0.0;
            double minZoneHeight = 1.80;
            double maxTopExtension = 0.50;
            double adjacencyGap = 0.40;
            string previewMode = "Complete";
            string labelMode = "Off";
            bool run = true;
            bool splitWindows = false;

            var windowModeIndex = DynamicInputs.IndexOf(this, "WindowMode");
            if (windowModeIndex < 0) throw new InvalidOperationException("Zone Generator WindowMode input is unavailable.");
            da.GetData(windowModeIndex, ref windowModeText);
            var desiredInputs = DesiredInputs(windowModeText);
            if (!DynamicInputs.Ensure(this, desiredInputs, d => ScheduleGlazingRatioController(d, windowModeText))) return;

            int I(string name)
            {
                var index = DynamicInputs.IndexOf(this, name);
                if (index < 0) throw new InvalidOperationException($"Zone Generator input '{name}' is unavailable in mode '{windowModeText}'.");
                return index;
            }

            da.GetDataList(I("Buildings"), rawBuildings);
            da.GetDataList(I("BuildingKeys"), buildingKeys);
            da.GetDataList(I("Zones"), rawZones);
            da.GetDataList(I("ZoneKeys"), zoneKeys);
            da.GetData(I("ZoneMode"), ref zoneModeText);
            da.GetDataList(I("StoreyHeights"), storeyHeights);
            da.GetData(I("GroundElevation"), ref groundElevationM);
            da.GetDataList(I("ManualWindows"), rawWindows);
            if (DynamicInputs.IndexOf(this, "GlazingRatio") is var glazingIndex && glazingIndex >= 0) da.GetData(glazingIndex, ref glazingRatio);
            da.GetData(I("WallMinTilt"), ref wallMinTilt);
            da.GetDataList(I("OrientationValues"), orientationValues);
            da.GetData(I("NorthAngle"), ref northAngle);
            da.GetData(I("MinZoneHeight"), ref minZoneHeight);
            da.GetData(I("MaxTopExtension"), ref maxTopExtension);
            da.GetData(I("AdjacencyGap"), ref adjacencyGap);
            da.GetData(I("PreviewMode"), ref previewMode);
            da.GetData(I("LabelMode"), ref labelMode);
            da.GetData(I("Run"), ref run);
            da.GetData(I("SplitWindows"), ref splitWindows);

            var expandedZones = ExpandExplicitZoneInputs(rawZones, zoneKeys);
            rawZones = expandedZones.Geometry.ToList();
            zoneKeys = expandedZones.Keys.ToList();
            var zoneGroups = expandedZones.Groups.ToList();

            inputTimer.Stop();

            if (!run)
            {
                ClearPreview();
                _previewCacheKey = string.Empty;
                Message = "Ready";
                da.SetData(12, "Zone Generator " + Version + "\nStatus: Run is False.");
                return;
            }

            RhinoDoc? doc = RhinoDoc.ActiveDoc;
            if (doc == null)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "No active Rhino document.");
                return;
            }

            double modelToMetres = RhinoMath.UnitScale(doc.ModelUnitSystem, UnitSystem.Meters);
            if (!(modelToMetres > 0.0))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Rhino document units cannot be converted to metres.");
                return;
            }

            try
            {
                List<Brep> buildings = ExtractClosedBreps(rawBuildings, doc.ModelAbsoluteTolerance, "Buildings");
                List<Brep> zones = ExtractClosedBreps(rawZones, doc.ModelAbsoluteTolerance, "Zones");
                List<Brep> windows = ExtractSurfaceBreps(rawWindows, doc.ModelAbsoluteTolerance, "ManualWindows");
                if (storeyHeights.Count == 0) storeyHeights.Add(3.0);
                if (orientationValues.Count == 0)
                    orientationValues.AddRange(Enumerable.Repeat(0.25, 4));

                var settings = new BuildingCreatorSettings
                {
                    ZoneMode = ParseZoneMode(zoneModeText),
                    WindowMode = ParseWindowMode(windowModeText),
                    GlazingRatio = NormalizeFraction(glazingRatio),
                    OrientationValues = orientationValues.Take(72).Select(NormalizeFraction).ToArray(),
                    NorthAngleDegrees = NormalizeAngle(northAngle),
                    MinimumWallTiltDegrees = Math.Max(0.0, Math.Min(90.0, wallMinTilt)),
                    MaximumFacadeGlazing = 1.00,
                    MinimumZoneHeightM = Math.Max(0.50, minZoneHeight),
                    MaximumTopStoreyExtensionM = Math.Max(0.0, maxTopExtension),
                    MaximumAdjacencyGapM = Math.Max(0.001, adjacencyGap),
                    SplitAutomaticWindows = splitWindows,
                    MaximumAutomaticWindowModulesPerFacade = 24,
                    Parallelism = new ParallelExecutionOptions
                    {
                        // Internal policy: use all logical cores for thread-safe numerical work.
                        // RhinoCommon Brep Boolean/Split calls remain serialized by GeometryBooleanConcurrency=1.
                        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount),
                        GeometryBooleanConcurrency = 1,
                        Deterministic = true
                    }
                };

                var request = new RhinoBuildingCreatorRequest
                {
                    Buildings = buildings,
                    BuildingKeys = buildingKeys,
                    Zones = zones,
                    ZoneKeys = zoneKeys,
                    ZoneGroups = zoneGroups,
                    StoreyHeightsM = storeyHeights,
                    GroundElevationModel = groundElevationM / modelToMetres,
                    ManualWindows = windows,
                    GenerateSolarTargets = string.Equals(previewMode, "SolarTargets", StringComparison.OrdinalIgnoreCase) || Params.Output[10].Recipients.Count > 0,
                    MaterializeOpeningBreps = Params.Output[9].Recipients.Count > 0 || Params.Output[14].Recipients.Count > 0 || Params.Output[10].Recipients.Count > 0,
                    MaterializeSurfaceElementBreps = Params.Output[6].Recipients.Count > 0 || Params.Output[14].Recipients.Count > 0 || Params.Output[10].Recipients.Count > 0,
                    GenerateBoundaryRolePreviewMeshes = NeedsBoundaryRolePreviewMeshes(previewMode),
                    Settings = settings,
                    ModelToMetres = modelToMetres,
                    ToleranceModel = Math.Max(doc.ModelAbsoluteTolerance, 1.0e-7)
                };

                var cacheTimer = Stopwatch.StartNew();
                string topologyCacheKey = BuildTopologyCacheKey(request);
                request.TopologyCacheKey = topologyCacheKey;
                string cacheKey = BuildRequestCacheKey(request, topologyCacheKey);
                cacheTimer.Stop();
                bool cacheHit = _resultCache != null && string.Equals(_resultCacheKey, cacheKey, StringComparison.Ordinal);
                Message = cacheHit ? "Cache" : "Working";
                RhinoBuildingCreatorResult result;
                var engineTimer = Stopwatch.StartNew();
                if (cacheHit)
                {
                    result = _resultCache!;
                }
                else
                {
                    result = _engine.Execute(request);
                    _resultCacheKey = cacheKey;
                    _resultCache = result;
                }
                engineTimer.Stop();

                var outputTimer = Stopwatch.StartNew();
                SetOutputs(da, result, request);
                outputTimer.Stop();

                var previewTimer = Stopwatch.StartNew();
                string previewKey = cacheKey + "|" + previewMode + "|" + labelMode + "|" + modelToMetres.ToString("R", CultureInfo.InvariantCulture);
                bool previewCacheHit = string.Equals(_previewCacheKey, previewKey, StringComparison.Ordinal);
                if (!previewCacheHit)
                {
                    BuildPreview(result, previewMode, labelMode, modelToMetres, doc.ModelAbsoluteTolerance);
                    _previewCacheKey = previewKey;
                }
                previewTimer.Stop();
                componentTotal.Stop();
                da.SetData(12, result.Report + Environment.NewLine +
                    "Grasshopper component timing:" + Environment.NewLine +
                    $"- Inputs/request: {inputTimer.Elapsed.TotalSeconds:0.000} s" + Environment.NewLine +
                    $"- Cache fingerprint: {cacheTimer.Elapsed.TotalSeconds:0.000} s" + Environment.NewLine +
                    $"- BuildingCreator engine: {engineTimer.Elapsed.TotalSeconds:0.000} s{(cacheHit ? " [cache hit]" : string.Empty)}" + Environment.NewLine +
                    $"- Outputs: {outputTimer.Elapsed.TotalSeconds:0.000} s" + Environment.NewLine +
                    $"- Preview: {previewTimer.Elapsed.TotalSeconds:0.000} s{(previewCacheHit ? " [cache hit]" : string.Empty)}" + Environment.NewLine +
                    $"- Total component: {componentTotal.Elapsed.TotalSeconds:0.000} s");
                Message = result.Model.IsValid
                    ? $"{result.Model.Buildings.Count} B | {result.Model.Zones.Count} Z | {result.Model.Openings.Count} W"
                    : $"{result.Model.Zones.Count} zones | CHECK";
                foreach (ValidationMessage message in result.Model.Validation.Take(16))
                {
                    GH_RuntimeMessageLevel level = message.Severity == ValidationSeverity.Error
                        ? GH_RuntimeMessageLevel.Error
                        : message.Severity == ValidationSeverity.Warning
                            ? GH_RuntimeMessageLevel.Warning
                            : GH_RuntimeMessageLevel.Remark;
                    AddRuntimeMessage(level, message.Code + ": " + message.Text);
                }
            }
            catch (Exception ex)
            {
                ClearPreview();
                _previewCacheKey = string.Empty;
                Message = "ERROR";
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
                da.SetData(12, "Zone Generator " + Version + "\nStatus: ERROR\n" + ex);
            }
        }

        private void SetOutputs(IGH_DataAccess da, RhinoBuildingCreatorResult result, RhinoBuildingCreatorRequest request)
        {
            EawModelGeometryRegistry.Register(result, request.ModelToMetres, request.Settings.MaximumAdjacencyGapM, request.ToleranceModel);
            da.SetData(0, result.Model);
            da.SetDataList(1, result.BuildingGeometry.OrderBy(x => x.Key).Select(x => x.Value));
            // Zone geometry and Zone IDs are a single identity-bearing pair.  Never sort the
            // geometry dictionary independently from the model records: doing so permutes
            // calculated zone values onto unrelated Breps in downstream spatial viewers.
            var orderedZoneIds = result.Model.Zones
                .OrderBy(x => x.LevelIndex)
                .ThenBy(x => x.ComponentIndex)
                .ThenBy(x => x.ZoneId, StringComparer.Ordinal)
                .Select(x => x.ZoneId)
                .Where(result.ZoneGeometry.ContainsKey)
                .ToArray();
            da.SetDataList(2, orderedZoneIds.Select(id => result.ZoneGeometry[id]));
            da.SetDataList(3, SelectBoundaries(result, BoundaryConditionKind.Outdoors));
            da.SetDataList(4, SelectBoundaries(result, BoundaryConditionKind.AdjacentZone));
            da.SetDataList(5, SelectBoundaries(result, BoundaryConditionKind.AdjacentBuilding));
            da.SetDataList(6, SelectRoofSurfaces(result));
            da.SetDataList(7, SelectBoundaries(result, BoundaryConditionKind.Ground));
            da.SetDataList(8, SelectBoundaries(result, BoundaryConditionKind.InteriorUnmodelledSpace));
            da.SetDataList(9, result.OpeningGeometry.OrderBy(x => x.Key).Select(x => x.Value));
            da.SetDataList(10, result.SolarTargets.Cast<object>());
            da.SetDataList(11, result.UnzonedGeometry.OrderBy(x => x.Key).Select(x => x.Value));
            da.SetData(12, result.Report);
            da.SetDataList(13, orderedZoneIds);
            var orderedSurfaceIds = result.Model.SurfaceElements.Select(x => x.SurfaceElementId).OrderBy(x => x, StringComparer.Ordinal).Where(result.SurfaceElementGeometry.ContainsKey).ToArray();
            da.SetDataList(14, orderedSurfaceIds.Select(id => result.SurfaceElementGeometry[id]));
            da.SetDataList(15, orderedSurfaceIds);
            var groupSets = result.Model.Zones
                .Where(z => !string.IsNullOrWhiteSpace(z.SourceGroup))
                .GroupBy(z => z.SourceGroup, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g =>
                {
                    var refs = g.OrderBy(z => z.LevelIndex).ThenBy(z => z.ComponentIndex).ThenBy(z => z.ZoneId, StringComparer.Ordinal)
                        .Select(z => EawZoneReference.From(result.Model, z)).ToArray();
                    return new EawZoneSet($"{g.Key}: {refs.Length} zones", EawFingerprint.Of(new { result.Model.ModelId, Group = g.Key, ZoneIds = refs.Select(x => x.ZoneId).ToArray() }), false)
                    {
                        ModelId = result.Model.ModelId, Name = g.Key, ZoneIds = refs.Select(x => x.ZoneId).ToArray(), Zones = refs, Source = "EXPLICIT_ZONE_GROUP"
                    };
                }).ToArray();
            da.SetDataList(16, groupSets);
        }

        private static IEnumerable<Brep> SelectRoofSurfaces(RhinoBuildingCreatorResult result)
        {
            // Use canonical OpaqueRoof surface-elements instead of all Outdoors boundary Breps.
            // This keeps curved/mixed Wall+Roof hosts role-specific and avoids sending facade area
            // into the PV authoring component. SurfaceElementGeometry is materialized on demand
            // whenever the Roof output has recipients.
            foreach (SurfaceElementRecord element in result.Model.SurfaceElements
                .Where(x => x.Kind == SurfaceElementKind.OpaqueRoof && x.Condition == BoundaryConditionKind.Outdoors)
                .OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal))
            {
                if (result.SurfaceElementGeometry.TryGetValue(element.SurfaceElementId, out Brep? geometry) && geometry != null)
                    yield return geometry;
            }
        }

        private static IEnumerable<Brep> SelectBoundaries(RhinoBuildingCreatorResult result, BoundaryConditionKind condition)
        {
            foreach (BoundaryRecord boundary in result.Model.Boundaries.Where(x => x.Condition == condition).OrderBy(x => x.BoundaryId))
            {
                if (result.BoundaryGeometry.TryGetValue(boundary.BoundaryId, out Brep? geometry) && geometry != null)
                    yield return geometry;
            }
        }

        public override void DrawViewportMeshes(IGH_PreviewArgs args)
        {
            if (args?.Display == null) return;
            foreach (PreviewItem item in _previewItems)
            {
                if (!item.DrawShaded) continue;
                if (item.Mesh != null && item.Mesh.IsValid)
                {
                    args.Display.DrawMeshShaded(item.Mesh, item.Material);
                    continue;
                }
                if (item.Geometry == null || !item.Geometry.IsValid) continue;
                args.Display.DrawBrepShaded(item.Geometry, item.Material);
            }
        }

        public override void DrawViewportWires(IGH_PreviewArgs args)
        {
            if (args?.Display == null) return;
            foreach (PreviewItem item in _previewItems)
            {
                if (!item.DrawWires) continue;
                if (item.Mesh != null && item.Mesh.IsValid)
                {
                    args.Display.DrawMeshWires(item.Mesh, item.WireColor, item.WireThickness);
                    continue;
                }
                if (item.Geometry == null || !item.Geometry.IsValid) continue;
                args.Display.DrawBrepWires(item.Geometry, item.WireColor, item.WireThickness);
            }
            foreach (PreviewLabel label in _previewLabels)
            {
                Vector3d toCamera = args.Viewport.CameraLocation - label.Plane.Origin;
                if (label.Normal.IsValid && label.Normal.SquareLength > 1.0e-18)
                {
                    Vector3d normal = label.Normal;
                    if (normal.Unitize() && toCamera.Unitize() && Vector3d.Multiply(normal, toCamera) <= 0.02)
                        continue;
                }
                using (var text = new Text3d(label.Text, label.Plane, label.Height))
                    args.Display.Draw3dText(text, label.Color);
            }
        }

        private void BuildPreview(
            RhinoBuildingCreatorResult result,
            string previewMode,
            string labelMode,
            double modelToMetres,
            double modelTolerance)
        {
            ClearPreview();
            var boundaryById = result.Model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
            string mode = NormalizeChoice(previewMode, "Complete", "Complete", "Zones", "Boundaries", "Openings", "SolarTargets", "Off");
            string labels = NormalizeChoice(labelMode, "Off", "Off", "Zones", "Boundaries", "Openings", "All");
            if (mode == "Off") return;

            if (mode == "Zones")
            {
                // Do not render every storey with one identical colour. On a smooth free-form
                // envelope that collapses all zone-owned facade bands into one visually continuous
                // surface, and the coincident Brep edge alone is too weak to recover the storey
                // topology. Keep the requested opaque zone fill, but alternate a restrained blue
                // value by LevelIndex. A dedicated wire overlay is added after all shading below.
                foreach (ZoneRecord zone in result.Model.Zones
                    .OrderBy(x => x.BuildingId, StringComparer.Ordinal)
                    .ThenBy(x => x.LevelIndex)
                    .ThenBy(x => x.ZoneId, StringComparer.Ordinal))
                {
                    if (!result.ZoneGeometry.TryGetValue(zone.ZoneId, out Brep? geometry) || geometry == null) continue;
                    AddPreview(geometry, ZoneFillColor(zone.LevelIndex), 0.0, ZoneWireColor(zone.LevelIndex), 1, false);
                }
                foreach (KeyValuePair<string, Brep> residual in result.UnzonedGeometry)
                    AddPreview(residual.Value, Color.FromArgb(80, 150, 90), 0.0, Color.FromArgb(40, 95, 50), 1, true);
            }
            else if (mode == "Complete")
            {
                // Zone topology is drawn as a dedicated wire overlay after boundaries/openings so
                // storey contours remain visible on organic facades instead of being buried under
                // boundary and opening mesh wires. Closed zone solids are not shaded here: that
                // would reintroduce coincident-face z-fighting with the envelope preview.
                foreach (KeyValuePair<string, Brep> residual in result.UnzonedGeometry)
                    AddPreview(residual.Value, Color.FromArgb(80, 150, 90), 0.0, Color.FromArgb(40, 95, 50), 1, true);
            }

            if (mode == "Complete" || mode == "Boundaries")
            {
                var drawnPairs = new HashSet<string>(StringComparer.Ordinal);
                foreach (BoundaryRecord boundary in result.Model.Boundaries)
                {
                    if (!string.IsNullOrWhiteSpace(boundary.PairId) && !drawnPairs.Add(boundary.PairId))
                        continue;
                    Color color = BoundaryColor(boundary.Condition, boundary.Role);
                    double transparency = 0.0;
                    // Rendering the exact net-opaque fragments is useful as an output contract but
                    // disastrous as a viewport representation on strongly trimmed/NURBS facades:
                    // each opening split contributes coincident trim wires and tiny islands, which
                    // Rhino displays as the starburst/honeycomb artefacts seen on curved buildings.
                    // Preview the unsplit host boundary once; openings are then drawn explicitly on
                    // top.  This changes no calculation geometry or stable SurfaceElement identity.
                    if (boundary.Condition == BoundaryConditionKind.Outdoors &&
                        result.BoundaryRolePreviewMeshes.TryGetValue(boundary.BoundaryId, out IReadOnlyDictionary<BoundaryRole, Mesh>? roleMeshes) &&
                        roleMeshes != null && roleMeshes.Count > 0)
                    {
                        // Mixed free-form domains are coloured by their local analytical role cells,
                        // not by the dominant Boundary.Role. Mesh shading is intentionally wire-free
                        // so computational triangulation does not leak into the architectural preview.
                        foreach (KeyValuePair<BoundaryRole, Mesh> roleMesh in roleMeshes.OrderBy(x => x.Key))
                            AddPreview(roleMesh.Value, BoundaryRoleColor(roleMesh.Key), transparency, Color.FromArgb(35, 35, 35), false);
                        if (result.BoundaryGeometry.TryGetValue(boundary.BoundaryId, out Brep? hostWire) && hostWire != null)
                            AddWirePreview(hostWire, Color.FromArgb(55, 55, 55), 1);
                        continue;
                    }

                    if (result.BoundaryGeometry.TryGetValue(boundary.BoundaryId, out Brep? geometry) && geometry != null)
                        AddPreview(geometry, color, transparency, Color.FromArgb(35, 35, 35), 1, true);
                }
            }

            if (mode == "Complete" || mode == "Openings")
            {
                foreach (OpeningRecord opening in result.Model.Openings)
                {
                    // CurvedAdaptive openings are previewed directly from the cached analytical
                    // cell mask.  The mesh is already locally offset by the engine, so this route
                    // performs no Mesh→Brep, DuplicateBrep, AreaMassProperties or ClosestPoint.
                    if (result.OpeningPreviewMeshes.TryGetValue(opening.OpeningId, out Mesh? mesh) && mesh != null && mesh.IsValid)
                    {
                        // Curved masks are shaded as glass without DrawMeshWires: the latter draws
                        // every computational triangle and visually destroys zone/storey contours.
                        AddPreview(mesh, Color.FromArgb(65, 180, 235), 0.0, Color.FromArgb(20, 80, 120), false);
                        continue;
                    }
                    if (!result.OpeningGeometry.TryGetValue(opening.OpeningId, out Brep? geometry) || geometry == null) continue;
                    Brep preview = geometry.DuplicateBrep();
                    boundaryById.TryGetValue(opening.HostBoundaryId, out BoundaryRecord? host);
                    if (host != null && modelToMetres > 0.0 &&
                        result.BoundaryGeometry.TryGetValue(host.BoundaryId, out Brep? hostGeometry) && hostGeometry != null)
                    {
                        // HOTFIX14 root fix: the viewport stand-off must be resolved locally at
                        // the opening, against the owning closed zone solid. A boundary-wide mean
                        // normal is insufficient for atrium and concave hosts and can have the
                        // opposite sign even when the displayed host-face normals are correct.
                        result.ZoneGeometry.TryGetValue(host.ZoneId, out Brep? ownerZone);
                        // Keep BoundaryOutwardNormals as the compatibility fallback for older results / ambiguous local probes.
                        result.BoundaryOutwardNormals.TryGetValue(host.BoundaryId, out Vector3d semanticFallback);
                        Vector3d normal = ResolveOpeningPreviewOutwardNormal(
                            hostGeometry, preview, ownerZone, semanticFallback, modelTolerance, modelToMetres);
                        if (normal.Unitize()) preview.Transform(Transform.Translation(normal * (0.015 / modelToMetres)));
                    }
                    AddPreview(preview, Color.FromArgb(65, 180, 235), 0.0, Color.FromArgb(20, 80, 120), 2, true);
                }
            }

            if (mode == "SolarTargets")
            {
                foreach (SolarSurfaceTarget target in result.SolarTargets)
                {
                    Color color = target.Reference.Kind is SurfaceElementKind.Window or SurfaceElementKind.Rooflight
                        ? Color.FromArgb(65, 180, 235)
                        : Color.FromArgb(215, 155, 80);
                    AddPreview(target.Geometry, color, 0.0, Color.FromArgb(35, 35, 35), 1, true);
                }
            }

            if (mode == "Complete" || mode == "Zones")
            {
                // Draw zone topology last, after all shaded geometry. Zones mode intentionally uses
                // a stronger line so the horizontal storey split remains legible even on smooth,
                // strongly curved facades; Complete mode stays slightly lighter to avoid competing
                // with envelope/opening semantics.
                int zoneWireThickness = mode == "Zones" ? 3 : 2;
                foreach (ZoneRecord zone in result.Model.Zones
                    .OrderBy(x => x.BuildingId, StringComparer.Ordinal)
                    .ThenBy(x => x.LevelIndex)
                    .ThenBy(x => x.ZoneId, StringComparer.Ordinal))
                {
                    if (!result.ZoneGeometry.TryGetValue(zone.ZoneId, out Brep? geometry) || geometry == null) continue;
                    AddWirePreview(geometry, ZoneWireColor(zone.LevelIndex), zoneWireThickness);
                }
            }

            if (labels == "Zones" || labels == "All")
            {
                foreach (ZoneRecord zone in result.Model.Zones)
                {
                    if (!result.ZoneGeometry.TryGetValue(zone.ZoneId, out Brep? geometry) || geometry == null) continue;
                    AddZoneLabel(geometry,
                        zone.ZoneId + "\nLevel " + zone.LevelIndex + " · V " + zone.VolumeM3.ToString("F1", CultureInfo.InvariantCulture) + " m³\nFloor " + zone.FloorAreaM2.ToString("F1", CultureInfo.InvariantCulture) + " m²", modelToMetres);
                }
            }
            if (labels == "Boundaries" || labels == "All")
            {
                var labelledPairs = new HashSet<string>(StringComparer.Ordinal);
                foreach (BoundaryRecord boundary in result.Model.Boundaries)
                {
                    if (!string.IsNullOrWhiteSpace(boundary.PairId) && !labelledPairs.Add(boundary.PairId)) continue;
                    if (!result.BoundaryGeometry.TryGetValue(boundary.BoundaryId, out Brep? geometry) || geometry == null) continue;
                    AddSurfaceLabel(geometry,
                        BoundarySemanticLabel(boundary) + "\nGross " + boundary.GrossAreaM2.ToString("F2", CultureInfo.InvariantCulture) + " m² · net " + boundary.NetOpaqueAreaM2.ToString("F2", CultureInfo.InvariantCulture) + " m²\n" + boundary.BoundaryId, modelToMetres);
                }
            }
            if (labels == "Openings" || labels == "All")
            {
                foreach (OpeningRecord opening in result.Model.Openings)
                {
                    string text = (opening.Manual ? "Manual" : "Automatic") + " window\n" + opening.AreaM2.ToString("F2", CultureInfo.InvariantCulture) + " m²\n" + opening.SurfaceElementId;
                    if (result.OpeningPreviewMeshes.TryGetValue(opening.OpeningId, out Mesh? mesh) && mesh != null && mesh.IsValid)
                    {
                        AddSurfaceLabel(mesh, text, modelToMetres);
                        continue;
                    }
                    if (!result.OpeningGeometry.TryGetValue(opening.OpeningId, out Brep? geometry) || geometry == null) continue;
                    AddSurfaceLabel(geometry, text, modelToMetres);
                }
            }
        }

        private void AddPreview(Brep geometry, Color color, double transparency, Color wireColor, int wireThickness, bool wires)
        {
            if (geometry == null || !geometry.IsValid) return;
            _previewItems.Add(new PreviewItem
            {
                Geometry = geometry,
                Material = new DisplayMaterial(color) { Transparency = Math.Max(0.0, Math.Min(1.0, transparency)) },
                WireColor = wireColor,
                WireThickness = Math.Max(1, wireThickness),
                DrawWires = wires,
                DrawShaded = true
            });
            IncludeBox(geometry.GetBoundingBox(false));
        }

        private void AddPreview(Mesh geometry, Color color, double transparency, Color wireColor, bool wires)
        {
            if (geometry == null || !geometry.IsValid) return;
            _previewItems.Add(new PreviewItem
            {
                Mesh = geometry,
                Material = new DisplayMaterial(color) { Transparency = Math.Max(0.0, Math.Min(1.0, transparency)) },
                WireColor = wireColor,
                WireThickness = 1,
                DrawWires = wires,
                DrawShaded = true
            });
            IncludeBox(geometry.GetBoundingBox(false));
        }

        private void AddWirePreview(Brep geometry, Color wireColor, int wireThickness)
        {
            if (geometry == null || !geometry.IsValid) return;
            _previewItems.Add(new PreviewItem
            {
                Geometry = geometry,
                Material = new DisplayMaterial(Color.White) { Transparency = 1.0 },
                WireColor = wireColor,
                WireThickness = Math.Max(1, wireThickness),
                DrawWires = true,
                DrawShaded = false
            });
            IncludeBox(geometry.GetBoundingBox(false));
        }

        private void AddSurfaceLabel(Mesh geometry, string text, double modelToMetres)
        {
            if (geometry == null || !geometry.IsValid || string.IsNullOrWhiteSpace(text) || !(modelToMetres > 0.0)) return;
            Point3d anchor = geometry.GetBoundingBox(true).Center;
            Vector3d normal = Vector3d.Zero;
            if (geometry.FaceNormals.Count != geometry.Faces.Count)
                geometry.FaceNormals.ComputeFaceNormals();
            for (int i = 0; i < geometry.FaceNormals.Count; i++)
            {
                var fn = geometry.FaceNormals[i];
                normal += new Vector3d(fn.X, fn.Y, fn.Z);
            }
            if (!normal.Unitize()) normal = Vector3d.ZAxis;
            AddLabel(anchor, normal, text, modelToMetres);
        }

        private void AddLabel(Point3d anchor, Vector3d normal, string text, double modelToMetres)
        {
            if (!anchor.IsValid || !normal.IsValid || string.IsNullOrWhiteSpace(text) || !(modelToMetres > 0.0)) return;
            if (!normal.Unitize()) return;
            Point3d origin = anchor + normal * (0.030 / modelToMetres);
            Vector3d yAxis = Vector3d.ZAxis - normal * Vector3d.Multiply(Vector3d.ZAxis, normal);
            Vector3d xAxis;
            if (!yAxis.Unitize())
            {
                xAxis = Vector3d.XAxis - normal * Vector3d.Multiply(Vector3d.XAxis, normal);
                if (!xAxis.Unitize()) xAxis = Vector3d.YAxis;
                yAxis = Vector3d.CrossProduct(normal, xAxis);
                if (!yAxis.Unitize()) return;
            }
            else
            {
                xAxis = Vector3d.CrossProduct(yAxis, normal);
                if (!xAxis.Unitize()) return;
            }
            var plane = new Plane(origin, xAxis, yAxis);
            double height = 0.16 / modelToMetres;
            _previewLabels.Add(new PreviewLabel { Plane = plane, Normal = normal, Text = text, Color = Color.FromArgb(25, 25, 25), Height = height });
            IncludeBox(new BoundingBox(origin, origin));
        }

        private void AddSurfaceLabel(Brep geometry, string text, double modelToMetres)
        {
            if (geometry == null || !geometry.IsValid || string.IsNullOrWhiteSpace(text) || !(modelToMetres > 0.0)) return;
            BrepFace face = geometry.Faces[0];
            Point3d anchor = geometry.GetBoundingBox(true).Center;
            try
            {
                AreaMassProperties? amp = AreaMassProperties.Compute(geometry);
                if (amp != null && amp.Centroid.IsValid) anchor = amp.Centroid;
            }
            catch { }

            double u;
            double v;
            Vector3d normal;
            if (face.ClosestPoint(anchor, out u, out v))
            {
                anchor = face.PointAt(u, v);
                normal = face.NormalAt(u, v);
                if (face.OrientationIsReversed) normal.Reverse();
            }
            else
            {
                normal = MeanNormal(geometry);
            }
            if (!normal.Unitize()) return;

            Point3d origin = anchor + normal * (0.030 / modelToMetres);
            Vector3d yAxis = Vector3d.ZAxis - normal * Vector3d.Multiply(Vector3d.ZAxis, normal);
            Vector3d xAxis;
            if (!yAxis.Unitize())
            {
                xAxis = Vector3d.XAxis - normal * Vector3d.Multiply(Vector3d.XAxis, normal);
                if (!xAxis.Unitize()) xAxis = Vector3d.YAxis;
                yAxis = Vector3d.CrossProduct(normal, xAxis);
                if (!yAxis.Unitize()) return;
            }
            else
            {
                xAxis = Vector3d.CrossProduct(yAxis, normal);
                if (!xAxis.Unitize()) return;
            }
            var plane = new Plane(origin, xAxis, yAxis);
            double height = 0.16 / modelToMetres;
            _previewLabels.Add(new PreviewLabel { Plane = plane, Normal = normal, Text = text, Color = Color.FromArgb(25, 25, 25), Height = height });
            IncludeBox(new BoundingBox(origin, origin));
        }

        private void AddZoneLabel(Brep geometry, string text, double modelToMetres)
        {
            if (geometry == null || !geometry.IsValid || string.IsNullOrWhiteSpace(text) || !(modelToMetres > 0.0)) return;
            BoundingBox box = geometry.GetBoundingBox(true);
            Point3d origin = new Point3d(box.Center.X, box.Center.Y, box.Max.Z + 0.030 / modelToMetres);
            var plane = new Plane(origin, Vector3d.XAxis, Vector3d.YAxis);
            _previewLabels.Add(new PreviewLabel { Plane = plane, Normal = Vector3d.ZAxis, Text = text, Color = Color.FromArgb(25, 25, 25), Height = 0.18 / modelToMetres });
            IncludeBox(new BoundingBox(origin, origin));
        }

        private void IncludeBox(BoundingBox box)
        {
            if (!box.IsValid) return;
            if (!_clippingBox.IsValid) _clippingBox = box;
            else _clippingBox.Union(box);
        }

        private void ClearPreview()
        {
            _previewItems.Clear();
            _previewLabels.Clear();
            _clippingBox = BoundingBox.Empty;
        }

        private void ScheduleDefaultControllers(GH_Document? document)
        {
            if (_controllersScheduled || document == null) return;
            _controllersScheduled = true;
            document.ScheduleSolution(20, doc =>
            {
                try
                {
                    // HOTFIX17: keep only IVANCALC-created sliders synchronized with the
                    // current component contract when an older GH document is reopened.
                    // User-created/manual sliders are intentionally left untouched.  In
                    // particular, directional FacadeWWR sliders must expose the exact 0..1
                    // range so 1.000 is selectable as true full-facade glazing.
                    SyncAutomaticSliderRange("StoreyHeights", 1.80m, 8.00m, 2, false);
                    SyncAutomaticSliderRange("OrientationValues", 0.0m, 1.0m, 3, false);
                    SyncAutomaticSliderRange("MinZoneHeight", 1.20m, 4.00m, 2, false);
                    SyncAutomaticSliderRange("MaxTopExtension", 0.0m, 2.00m, 2, false);

                    CreateValueList(doc, "ZoneMode", "Zone mode", new[] { "Auto", "AutomaticFromBuildings", "ExplicitZones", "Hybrid" }, 0);
                    CreateSlider(doc, "StoreyHeights", "Storey height [m]", 1.80m, 8.00m, 3.00m, 2, false);
                    SyncAutomaticWindowModeValueList();
                    CreateValueList(doc, "WindowMode", "Window mode", new[] { "WWR", "Glazing Ratio", "Manual" }, 0);
                    CreateOrientationSliders(doc, 4);
                    CreateSlider(doc, "MinZoneHeight", "Min zone height [m]", 1.20m, 4.00m, 1.80m, 2, false);
                    CreateSlider(doc, "MaxTopExtension", "Max top extension [m]", 0.0m, 2.00m, 0.50m, 2, false);
                    CreateValueList(doc, "PreviewMode", "Preview", new[] { "Complete", "Zones", "Boundaries", "Openings", "SolarTargets", "Off" }, 0);
                    CreateValueList(doc, "LabelMode", "Labels", new[] { "Off", "Zones", "Boundaries", "Openings", "All" }, 0);
                    CreateToggle(doc, "Run", true, "Run");
                }
                catch (Exception ex)
                {
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Automatic controller creation failed: " + ex.Message);
                }
            });
        }

        private void ScheduleGlazingRatioController(GH_Document document, string windowModeText)
        {
            var mode = ParseWindowMode(windowModeText);
            var glazingToFloor = mode == WindowCreationMode.GlazingToFloorRatio;
            if (!glazingToFloor) return;
            document.ScheduleSolution(1, doc =>
            {
                SyncAutomaticSliderRange("GlazingRatio", 0.0m, 1.0m, 3, false);
                CreateSlider(doc, "GlazingRatio", "Glazing ratio", 0.0m, 1.0m, 0.30m, 3, false);
            });
        }

        private void CreateOrientationSliders(GH_Document document, int sectors)
        {
            IGH_Param? input = FindInput("OrientationValues");
            if (input == null || input.SourceCount > 0) return;
            string[] names = sectors == 8
                ? new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }
                : new[] { "N", "E", "S", "W" };
            decimal value = sectors == 8 ? 0.125m : 0.25m;
            for (int i = 0; i < names.Length; i++)
            {
                var slider = NewSlider(names[i] + " WWR / share", 0.0m, 1.0m, value, 3, false, "OrientationValues");
                slider.Attributes.Pivot = ControllerPivot(input, 225f, (i - (names.Length - 1) * 0.5f) * 23f);
                document.AddObject(slider, false);
                input.AddSource(slider);
            }
        }

        private void SyncAutomaticWindowModeValueList()
        {
            IGH_Param? input = FindInput("WindowMode");
            if (input == null) return;
            foreach (IGH_Param source in input.Sources)
            {
                if (source is not GH_ValueList list || !IsAutomaticController(list)) continue;

                string current = list.ListItems.FirstOrDefault(x => x.Selected)?.Name ?? string.Empty;
                WindowCreationMode resolved = ParseWindowMode(current);
                int selected = resolved == WindowCreationMode.GlazingToFloorRatio ? 1
                    : resolved == WindowCreationMode.Manual ? 2 : 0;

                string[] labels = { "WWR", "Glazing Ratio", "Manual" };
                list.Name = "Window mode";
                list.NickName = "Window mode";
                list.Description = AutoControllerMarker + " WindowMode";
                list.ListItems.Clear();
                for (int i = 0; i < labels.Length; i++)
                    list.ListItems.Add(new GH_ValueListItem(labels[i], "\"" + labels[i] + "\"") { Selected = i == selected });
            }
        }

        private void CreateValueList(GH_Document document, string inputName, string nickname, IEnumerable<string> values, int selected, bool numeric = false)
        {
            IGH_Param? input = FindInput(inputName);
            if (input == null || input.SourceCount > 0) return;
            var list = new GH_ValueList { Name = nickname, NickName = nickname, Description = AutoControllerMarker + " " + inputName };
            list.CreateAttributes();
            list.ListItems.Clear();
            int index = 0;
            foreach (string value in values)
            {
                string expression = numeric ? value : "\"" + value.Replace("\"", "\\\"") + "\"";
                list.ListItems.Add(new GH_ValueListItem(value, expression) { Selected = index == selected });
                index++;
            }
            list.Attributes.Pivot = ControllerPivot(input, 205f);
            document.AddObject(list, false);
            input.AddSource(list);
        }

        private void CreateSlider(GH_Document document, string inputName, string nickname, decimal min, decimal max, decimal value, int decimals, bool integer)
        {
            IGH_Param? input = FindInput(inputName);
            if (input == null || input.SourceCount > 0) return;
            GH_NumberSlider slider = NewSlider(nickname, min, max, value, decimals, integer, inputName);
            slider.Attributes.Pivot = ControllerPivot(input, 225f);
            document.AddObject(slider, false);
            input.AddSource(slider);
        }

        private static GH_NumberSlider NewSlider(string nickname, decimal min, decimal max, decimal value, int decimals, bool integer, string inputName)
        {
            var slider = new GH_NumberSlider { Name = nickname, NickName = nickname, Description = AutoControllerMarker + " " + inputName };
            slider.CreateAttributes();
            slider.Slider.Minimum = min;
            slider.Slider.Maximum = max;
            slider.Slider.DecimalPlaces = decimals;
            slider.Slider.Type = integer ? GH_SliderAccuracy.Integer : GH_SliderAccuracy.Float;
            slider.SetSliderValue(value);
            return slider;
        }

        private void SyncAutomaticSliderRange(string inputName, decimal min, decimal max, int decimals, bool integer)
        {
            IGH_Param? input = FindInput(inputName);
            if (input == null) return;
            foreach (IGH_Param source in input.Sources)
            {
                if (source is not GH_NumberSlider slider || !IsAutomaticController(slider)) continue;
                slider.Slider.Minimum = min;
                slider.Slider.Maximum = max;
                slider.Slider.DecimalPlaces = decimals;
                slider.Slider.Type = integer ? GH_SliderAccuracy.Integer : GH_SliderAccuracy.Float;

                // Clamp a value saved by an older component version without relying on
                // undocumented internal slider members. GH_NumberSlider.CurrentValue is
                // accessed reflectively so this repair stays API-compatible across Rhino 8
                // Grasshopper patch releases.
                try
                {
                    object? raw = slider.GetType().GetProperty("CurrentValue")?.GetValue(slider);
                    if (raw != null)
                    {
                        decimal current = Convert.ToDecimal(raw, CultureInfo.InvariantCulture);
                        slider.SetSliderValue(Math.Max(min, Math.Min(max, current)));
                    }
                }
                catch { }
            }
        }

        private void CreateToggle(GH_Document document, string inputName, bool value, string nickname)
        {
            IGH_Param? input = FindInput(inputName);
            if (input == null || input.SourceCount > 0) return;
            var toggle = new GH_BooleanToggle { Name = nickname, NickName = nickname, Description = AutoControllerMarker + " " + inputName, Value = value };
            toggle.CreateAttributes();
            toggle.Attributes.Pivot = ControllerPivot(input, 145f);
            document.AddObject(toggle, false);
            input.AddSource(toggle);
        }

        private IGH_Param? FindInput(string name)
        {
            return Params.Input.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(x.NickName, name, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsAutomaticController(IGH_Param parameter)
        {
            return parameter != null && (parameter.Description ?? string.Empty).StartsWith(AutoControllerMarker, StringComparison.Ordinal);
        }

        private PointF ControllerPivot(IGH_Param input, float xOffset, float yOffset = 0f)
        {
            float componentX = Attributes?.Pivot.X ?? 0f;
            float componentY = Attributes?.Pivot.Y ?? 0f;
            int inputIndex = Math.Max(0, Params.Input.IndexOf(input));
            float centre = Math.Max(0f, (Params.Input.Count - 1) * 0.5f);
            float fallbackY = componentY + (inputIndex - centre) * 20f;
            bool unresolved = input.Attributes != null &&
                              Math.Abs(input.Attributes.Pivot.X) < 0.001f &&
                              Math.Abs(input.Attributes.Pivot.Y) < 0.001f &&
                              (Math.Abs(componentX) >= 0.001f || Math.Abs(componentY) >= 0.001f);
            float inputY = input.Attributes != null && !unresolved ? input.Attributes.Pivot.Y : fallbackY;
            return new PointF(componentX - xOffset, inputY + yOffset);
        }

        private sealed record ExpandedZoneInputs(IReadOnlyList<object> Geometry, IReadOnlyList<string> Keys, IReadOnlyList<string> Groups);

        private static ExpandedZoneInputs ExpandExplicitZoneInputs(IReadOnlyList<object> raw, IReadOnlyList<string> directKeys)
        {
            var geometry = new List<object>();
            var keys = new List<string>();
            var groups = new List<string>();
            var containsGroup = raw.Any(x => UnwrapValue(x) is EawExplicitZoneGroup);
            if (containsGroup && directKeys.Count > 0)
                throw new ArgumentException("ZoneKeys cannot be supplied in parallel when Zones contains Explicit Zone Group values. Put optional keys into each Explicit Zone Group instead.");

            var directIndex = 0;
            foreach (var rawItem in raw)
            {
                var item = UnwrapValue(rawItem);
                if (item is EawExplicitZoneGroup group)
                {
                    if (group.ZoneKeys.Count != 0 && group.ZoneKeys.Count != group.Zones.Count)
                        throw new ArgumentException($"Explicit Zone Group '{group.Name}' has {group.ZoneKeys.Count} keys for {group.Zones.Count} zones.");
                    for (var i = 0; i < group.Zones.Count; i++)
                    {
                        geometry.Add(group.Zones[i]);
                        keys.Add(group.ZoneKeys.Count == group.Zones.Count ? group.ZoneKeys[i] : string.Empty);
                        groups.Add(group.Name.Trim());
                    }
                }
                else if (item is not null)
                {
                    geometry.Add(item);
                    keys.Add(directIndex < directKeys.Count ? directKeys[directIndex] : string.Empty);
                    groups.Add(string.Empty);
                    directIndex++;
                }
            }
            if (!containsGroup && directKeys.Count != 0 && directKeys.Count != geometry.Count)
                throw new ArgumentException($"ZoneKeys count is {directKeys.Count}; expected 0 or {geometry.Count}.");
            return new ExpandedZoneInputs(geometry, keys, groups);
        }

        private static object? UnwrapValue(object? value)
        {
            object? current = value;
            for (var i = 0; i < 5 && current is not null; i++)
            {
                if (current is IGH_Goo goo)
                {
                    var next = goo.ScriptVariable();
                    if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
                }
                break;
            }
            return current;
        }

        private List<Brep> ExtractClosedBreps(IEnumerable<object> values, double tolerance, string label)
        {
            var result = new List<Brep>();
            int index = 0;
            foreach (object value in values ?? Enumerable.Empty<object>())
            {
                GeometryBase? geometry = UnwrapGeometry(value);
                Brep? brep = ToBrep(geometry, true, tolerance);
                if (brep == null)
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, label + "[" + index + "] is not a valid closed Brep and was ignored.");
                else result.Add(brep);
                index++;
            }
            return result;
        }

        private List<Brep> ExtractSurfaceBreps(IEnumerable<object> values, double tolerance, string label)
        {
            var result = new List<Brep>();
            int index = 0;
            foreach (object value in values ?? Enumerable.Empty<object>())
            {
                GeometryBase? geometry = UnwrapGeometry(value);
                Brep? brep = ToBrep(geometry, false, tolerance);
                if (brep == null)
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, label + "[" + index + "] has no usable surface and was ignored.");
                else result.Add(brep);
                index++;
            }
            return result;
        }

        private static GeometryBase? UnwrapGeometry(object value)
        {
            object? current = value;
            for (int i = 0; i < 5 && current != null; i++)
            {
                if (current is GH_ObjectWrapper wrapper) { current = wrapper.Value; continue; }
                if (current is IGH_Goo goo)
                {
                    object? next = null;
                    try { next = goo.ScriptVariable(); } catch { }
                    if (next != null && !ReferenceEquals(next, current)) { current = next; continue; }
                }
                break;
            }
            return current as GeometryBase;
        }

        private static Brep? ToBrep(GeometryBase? geometry, bool requireSolid, double tolerance)
        {
            if (geometry == null) return null;
            Brep? brep = null;
            if (geometry is Brep b) brep = b.DuplicateBrep();
            else if (geometry is Extrusion e) brep = e.ToBrep(true);
            else if (geometry is Surface s) brep = s.ToBrep();
            else if (geometry is Mesh m)
            {
                if (requireSolid && !m.IsClosed) return null;
                brep = Brep.CreateFromMesh(m, true);
            }
            else if (geometry is Curve c && c.IsClosed)
            {
                Brep[] planar = Brep.CreatePlanarBreps(c, tolerance);
                if (planar != null && planar.Length > 0) brep = planar.OrderByDescending(Area).First();
            }
            if (brep == null || !brep.IsValid) return null;
            if (requireSolid)
            {
                if (!brep.IsSolid) brep = brep.CapPlanarHoles(tolerance) ?? brep;
                if (!brep.IsSolid) return null;
                if (brep.SolidOrientation == BrepSolidOrientation.Inward) brep.Flip();
            }
            else if (brep.Faces.Count > 1)
            {
                BrepFace face = brep.Faces.OrderByDescending(x => Area(x.DuplicateFace(false))).First();
                brep = face.DuplicateFace(false);
            }
            return brep;
        }

        private static double Area(Brep brep)
        {
            try { return AreaMassProperties.Compute(brep)?.Area ?? 0.0; }
            catch { return 0.0; }
        }

        private static string BuildRequestCacheKey(RhinoBuildingCreatorRequest request, string topologyCacheKey)
        {
            var text = new System.Text.StringBuilder();
            text.Append("BC_PHASE613_FULL_CYLINDER_FIX1|").Append(topologyCacheKey).Append('|');
            AppendGeometry(request.ManualWindows);
            BuildingCreatorSettings settings = request.Settings;
            text.Append(settings.WindowMode).Append('|');
            text.Append(settings.GlazingRatio.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(string.Join(";", settings.OrientationValues.Select(x => x.ToString("R", CultureInfo.InvariantCulture)))).Append('|');
            text.Append(settings.MaximumFacadeGlazing.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.SplitAutomaticWindows ? "SPLIT_WINDOWS_ON" : "SPLIT_WINDOWS_OFF").Append('|');
            text.Append(settings.MaximumAutomaticWindowModulesPerFacade).Append('|');
            text.Append(request.GenerateSolarTargets ? "SOLAR_ON" : "SOLAR_LAZY").Append('|');
            text.Append(request.MaterializeOpeningBreps ? "OPENING_BREP_ON" : "OPENING_BREP_LAZY").Append('|');
            text.Append(request.MaterializeSurfaceElementBreps ? "SURFACE_BREP_ON" : "SURFACE_BREP_LAZY").Append('|');
            text.Append(request.GenerateBoundaryRolePreviewMeshes ? "ROLE_PREVIEW_ON" : "ROLE_PREVIEW_OFF").Append('|');
            return text.ToString();

            void AppendGeometry(IReadOnlyList<Brep> geometry)
            {
                text.Append(geometry?.Count ?? 0).Append(':');
                foreach (Brep item in geometry ?? Array.Empty<Brep>())
                {
                    uint crc = 0u;
                    try { crc = item.DataCRC(crc); }
                    catch { crc = unchecked((uint)item.GetHashCode()); }
                    BoundingBox box = item.GetBoundingBox(false);
                    text.Append(crc).Append(',').Append(item.Faces.Count).Append(',').Append(item.Edges.Count).Append(',');
                    if (box.IsValid)
                    {
                        text.Append(box.Min.X.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Min.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Min.Z.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.X.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.Z.ToString("R", CultureInfo.InvariantCulture));
                    }
                    text.Append(';');
                }
                text.Append('|');
            }
        }

        private static string BuildTopologyCacheKey(RhinoBuildingCreatorRequest request)
        {
            var text = new System.Text.StringBuilder("BC_PHASE613_TOPOLOGY_CYLINDER_FIX1|");
            AppendGeometry(request.Buildings);
            AppendGeometry(request.Zones);
            text.Append(string.Join(";", request.BuildingKeys ?? Array.Empty<string>())).Append('|');
            text.Append(string.Join(";", request.ZoneKeys ?? Array.Empty<string>())).Append('|');
            text.Append(string.Join(";", request.ZoneGroups ?? Array.Empty<string>())).Append('|');
            text.Append(string.Join(";", request.StoreyHeightsM.Select(x => x.ToString("R", CultureInfo.InvariantCulture)))).Append('|');
            BuildingCreatorSettings settings = request.Settings;
            text.Append(settings.ZoneMode).Append('|');
            text.Append(settings.OrientationBandCount).Append('/').Append(settings.ComputationalBandCount).Append('|');
            text.Append(settings.NorthAngleDegrees.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MinimumWallTiltDegrees.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MinimumZoneHeightM.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MaximumTopStoreyExtensionM.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MaximumAdjacencyGapM.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MinimumZoneVolumeM3.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MinimumSurfaceAreaM2.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(settings.MaximumAutomaticStoreys).Append('|');
            text.Append(request.GroundElevationModel.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(request.ModelToMetres.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            text.Append(request.ToleranceModel.ToString("R", CultureInfo.InvariantCulture));
            return text.ToString();

            void AppendGeometry(IReadOnlyList<Brep> geometry)
            {
                text.Append(geometry?.Count ?? 0).Append(':');
                foreach (Brep item in geometry ?? Array.Empty<Brep>())
                {
                    uint crc = 0u;
                    try { crc = item.DataCRC(crc); }
                    catch { crc = unchecked((uint)item.GetHashCode()); }
                    BoundingBox box = item.GetBoundingBox(false);
                    text.Append(crc).Append(',').Append(item.Faces.Count).Append(',').Append(item.Edges.Count).Append(',');
                    if (box.IsValid)
                    {
                        text.Append(box.Min.X.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Min.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Min.Z.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.X.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                        text.Append(box.Max.Z.ToString("R", CultureInfo.InvariantCulture));
                    }
                    text.Append(';');
                }
                text.Append('|');
            }
        }

        private static double NormalizeFraction(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0.0;
            return Math.Max(0.0, Math.Min(1.0, value > 1.0 ? value / 100.0 : value));
        }

        private static double NormalizeAngle(double value)
        {
            double result = value % 360.0;
            return result < 0.0 ? result + 360.0 : result;
        }

        private static ZoneCreationMode ParseZoneMode(string value)
        {
            ZoneCreationMode parsed;
            return Enum.TryParse(value?.Replace(" ", string.Empty), true, out parsed) ? parsed : ZoneCreationMode.Auto;
        }

        private static WindowCreationMode ParseWindowMode(string value)
        {
            // HOTFIX18: public UI has exactly three modes.  Manual windows are orthogonal
            // geometry input, not a separate mixed-mode switch: WWR/GFR always retain
            // connected manual glazing and author only the missing automatic area.
            // Historical aliases remain accepted so older GH documents continue to open.
            string canonical = (value ?? string.Empty).Trim()
                .Replace("+", "And", StringComparison.OrdinalIgnoreCase)
                .Replace("_", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("-", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace(" ", string.Empty, StringComparison.OrdinalIgnoreCase);

            if (canonical.Equals("WWR", StringComparison.OrdinalIgnoreCase) ||
                canonical.Equals("FacadeWWR", StringComparison.OrdinalIgnoreCase) ||
                canonical.Equals("ManualAndFacadeWWR", StringComparison.OrdinalIgnoreCase))
                return WindowCreationMode.FacadeWWR;

            if (canonical.Equals("GlazingRatio", StringComparison.OrdinalIgnoreCase) ||
                canonical.Equals("GlazingToFloorRatio", StringComparison.OrdinalIgnoreCase) ||
                canonical.Equals("GFR", StringComparison.OrdinalIgnoreCase) ||
                canonical.Equals("ManualAndGlazingToFloorRatio", StringComparison.OrdinalIgnoreCase))
                return WindowCreationMode.GlazingToFloorRatio;

            if (canonical.Equals("Manual", StringComparison.OrdinalIgnoreCase))
                return WindowCreationMode.Manual;
            if (canonical.Equals("None", StringComparison.OrdinalIgnoreCase))
                return WindowCreationMode.None;

            return WindowCreationMode.FacadeWWR;
        }

        private static string NormalizeChoice(string value, string fallback, params string[] choices)
        {
            foreach (string choice in choices)
                if (string.Equals(value?.Trim(), choice, StringComparison.OrdinalIgnoreCase)) return choice;
            return fallback;
        }

        private static bool NeedsBoundaryRolePreviewMeshes(string value)
        {
            string mode = NormalizeChoice(value, "Complete", "Complete", "Zones", "Boundaries", "Openings", "SolarTargets", "Off");
            return mode == "Complete" || mode == "Boundaries";
        }

        private static Color ZoneFillColor(int levelIndex)
        {
            // Alternating opaque fills make adjacent storeys readable even when their common edge
            // is depth-coincident with a smooth free-form facade. The palette stays within the same
            // blue zone semantic and does not encode performance or boundary type.
            return (levelIndex & 1) == 0 ? Color.FromArgb(72, 132, 198) : Color.FromArgb(102, 158, 211);
        }

        private static Color ZoneWireColor(int levelIndex)
        {
            // Alternating dark-blue values reinforce the storey boundary without introducing a new
            // semantic colour scale into the envelope preview.
            return (levelIndex & 1) == 0 ? Color.FromArgb(25, 60, 105) : Color.FromArgb(20, 85, 120);
        }

        private static Color BoundaryRoleColor(BoundaryRole role)
        {
            if (role == BoundaryRole.Roof) return Color.FromArgb(230, 115, 45);
            if (role == BoundaryRole.Floor) return Color.FromArgb(145, 125, 105);
            return Color.FromArgb(210, 160, 85);
        }

        private static string BoundarySemanticLabel(BoundaryRecord boundary)
        {
            if (boundary.Condition == BoundaryConditionKind.Outdoors && boundary.Role == BoundaryRole.Floor)
                return "External floor / soffit / Outdoors";
            if (boundary.Condition == BoundaryConditionKind.Ground && boundary.Role == BoundaryRole.Floor)
                return "Ground / foundation";
            return boundary.Role + " / " + boundary.Condition;
        }

        private static Color BoundaryColor(BoundaryConditionKind condition, BoundaryRole role)
        {
            if (condition == BoundaryConditionKind.Ground) return Color.FromArgb(105, 80, 55);
            if (condition == BoundaryConditionKind.AdjacentZone) return Color.FromArgb(205, 205, 205);
            if (condition == BoundaryConditionKind.AdjacentBuilding) return Color.FromArgb(145, 105, 180);
            if (condition == BoundaryConditionKind.InteriorUnmodelledSpace) return Color.FromArgb(170, 135, 195);
            if (role == BoundaryRole.Mixed) return Color.FromArgb(185, 135, 75);
            return BoundaryRoleColor(role);
        }

        private static Vector3d MeanNormal(Brep brep)
        {
            if (brep == null || brep.Faces.Count == 0) return Vector3d.ZAxis;
            BrepFace face = brep.Faces[0];
            Vector3d normal = face.NormalAt(face.Domain(0).Mid, face.Domain(1).Mid);
            if (face.OrientationIsReversed) normal.Reverse();
            if (!normal.Unitize()) normal = Vector3d.ZAxis;
            return normal;
        }

        private static Vector3d ResolveOpeningPreviewOutwardNormal(
            Brep host,
            Brep opening,
            Brep? ownerZone,
            Vector3d semanticFallback,
            double tolerance,
            double modelToMetres)
        {
            Vector3d local = LocalHostNormal(host, opening);
            Point3d anchor = opening?.GetBoundingBox(true).Center ?? host.GetBoundingBox(true).Center;
            try
            {
                AreaMassProperties? amp = opening == null ? null : AreaMassProperties.Compute(opening);
                if (amp != null && amp.Centroid.IsValid) anchor = amp.Centroid;
            }
            catch { }

            if (local.IsValid && local.Unitize() && ownerZone != null && ownerZone.IsValid && ownerZone.IsSolid)
            {
                double probe = modelToMetres > 0.0
                    ? Math.Max(0.005 / modelToMetres, Math.Max(tolerance * 30.0, 1.0e-7))
                    : Math.Max(tolerance * 30.0, 1.0e-7);
                int direction = ProbeOpeningNormalDirection(ownerZone, anchor, local, probe, tolerance);
                if (direction == 0)
                    direction = ProbeOpeningNormalDirection(ownerZone, anchor, local, probe * 4.0, tolerance);
                if (direction < 0) local.Reverse();
                if (direction != 0) return local;
            }

            // Compatibility/failure fallback: retain the geometrically local direction and only
            // use the boundary-wide semantic vector to resolve its sign. This avoids translating a
            // curved opening along a global average vector that is not tangent-normal at the panel.
            if (local.IsValid && local.Unitize())
            {
                Vector3d semantic = semanticFallback;
                if (semantic.IsValid && semantic.Unitize() && Vector3d.Multiply(local, semantic) < 0.0)
                    local.Reverse();
                return local;
            }
            return semanticFallback;
        }

        private static int ProbeOpeningNormalDirection(
            Brep ownerZone,
            Point3d point,
            Vector3d normal,
            double probeDistance,
            double tolerance)
        {
            if (ownerZone == null || !ownerZone.IsSolid || !normal.IsValid || !normal.Unitize()) return 0;
            double distance = Math.Max(probeDistance, Math.Max(tolerance * 20.0, 1.0e-7));
            try
            {
                bool plusInside = ownerZone.IsPointInside(
                    point + normal * distance, Math.Max(tolerance, 1.0e-9), true);
                bool minusInside = ownerZone.IsPointInside(
                    point - normal * distance, Math.Max(tolerance, 1.0e-9), true);
                if (!plusInside && minusInside) return 1;
                if (plusInside && !minusInside) return -1;
            }
            catch { }
            return 0;
        }

        private static Vector3d LocalHostNormal(Brep host, Brep opening)
        {
            if (host == null || host.Faces.Count == 0) return Vector3d.Unset;
            Point3d anchor = opening?.GetBoundingBox(true).Center ?? host.GetBoundingBox(true).Center;
            try
            {
                AreaMassProperties? amp = opening == null ? null : AreaMassProperties.Compute(opening);
                if (amp != null && amp.Centroid.IsValid) anchor = amp.Centroid;
            }
            catch { }

            double bestDistance = double.PositiveInfinity;
            Vector3d best = Vector3d.Unset;
            foreach (BrepFace face in host.Faces)
            {
                if (!face.ClosestPoint(anchor, out double u, out double v)) continue;
                Point3d point = face.PointAt(u, v);
                double distance = point.DistanceToSquared(anchor);
                if (distance >= bestDistance) continue;
                Vector3d normal = face.NormalAt(u, v);
                if (face.OrientationIsReversed) normal.Reverse();
                if (!normal.IsValid || normal.SquareLength <= 1.0e-18) continue;
                bestDistance = distance;
                best = normal;
            }
            return best.IsValid && best.SquareLength > 1.0e-18 ? best : MeanNormal(host);
        }

        private sealed class PreviewItem
        {
            public Brep? Geometry;
            public Mesh? Mesh;
            public DisplayMaterial Material = null!;
            public Color WireColor;
            public int WireThickness;
            public bool DrawWires;
            public bool DrawShaded = true;
        }

        private struct PreviewLabel
        {
            public Plane Plane;
            public Vector3d Normal;
            public string Text;
            public Color Color;
            public double Height;
        }
    }
}

#endif
