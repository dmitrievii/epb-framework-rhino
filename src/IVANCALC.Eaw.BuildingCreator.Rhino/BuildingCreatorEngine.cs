using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Compute;
using Rhino.Geometry;

namespace IVANCALC.BuildingCreator.Rhino
{
    public sealed class BuildingCreatorEngine
    {
        private const string Version = "0.1.0-alpha.23-phase7.22-m2-geometry-closure-r7f4-hf2-junction";
        private readonly object _topologyCacheSync = new object();
        private string _topologyCacheKey = string.Empty;
        private TopologyCacheState? _topologyCache;

        public RhinoBuildingCreatorResult Execute(RhinoBuildingCreatorRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (!(request.ModelToMetres > 0.0)) throw new ArgumentOutOfRangeException(nameof(request.ModelToMetres));
            if (!(request.ToleranceModel > 0.0)) throw new ArgumentOutOfRangeException(nameof(request.ToleranceModel));

            var total = Stopwatch.StartNew();
            var stage = Stopwatch.StartNew();
            var timings = new Dictionary<string, double>(StringComparer.Ordinal);
            var validation = new List<ValidationMessage>();
            using RuntimeStageTrace trace = RuntimeStageTrace.Start();
            BuildingCreatorSettings settings = request.Settings ?? new BuildingCreatorSettings();
            request.Settings = settings;
            double m = request.ModelToMetres;
            double tolerance = request.ToleranceModel;

            List<MutableBuilding> buildings;
            List<MutableZone> zones;
            List<MutableBoundary> boundaries;
            string topologyKey = request.TopologyCacheKey ?? string.Empty;

            TopologyCacheState? cached = null;
            if (!string.IsNullOrWhiteSpace(topologyKey))
            {
                lock (_topologyCacheSync)
                {
                    if (_topologyCache != null && string.Equals(_topologyCacheKey, topologyKey, StringComparison.Ordinal))
                        cached = _topologyCache;
                }
            }

            if (cached != null)
            {
                stage.Restart();
                trace.Begin("Topology cache restore");
                buildings = cached.Buildings;
                zones = cached.Zones;
                boundaries = cached.Boundaries.Select(CloneTopologyBoundary).ToList();
                validation.AddRange(cached.Validation);
                timings["Input normalization"] = 0.0;
                timings["Zone/building assignment"] = 0.0;
                timings["Zone creation"] = 0.0;
                timings["Boundary extraction"] = 0.0;
                timings["Zone adjacency"] = 0.0;
                timings["Boundary classification"] = 0.0;
                timings["Topology cache restore"] = stage.Elapsed.TotalSeconds;
                trace.End();
            }
            else
            {
                trace.Begin("Input normalization");
                buildings = NormalizeBuildings(request, validation);
                List<MutableZone> explicitZones = NormalizeExplicitZones(request, validation);
                timings["Input normalization"] = stage.Elapsed.TotalSeconds;
                trace.End();

                if (buildings.Count == 0 && explicitZones.Count == 0)
                    throw new InvalidOperationException("Connect at least one closed Building or Zone Brep.");

                stage.Restart();
                trace.Begin("Zone/building assignment");
                AssignExplicitZonesToBuildings(explicitZones, buildings, request, validation);
                timings["Zone/building assignment"] = stage.Elapsed.TotalSeconds;
                trace.End();

                stage.Restart();
                trace.Begin("Zone creation");
                zones = BuildZones(request, buildings, explicitZones, validation);
                if (zones.Count == 0) throw new InvalidOperationException("No valid zones were created.");
                AssignStoreys(zones, buildings, tolerance, m);
                timings["Zone creation"] = stage.Elapsed.TotalSeconds;
                trace.End();

                stage.Restart();
                trace.Begin("Boundary extraction");
                boundaries = ExtractBoundaries(zones, request, validation);
                timings["Boundary extraction"] = stage.Elapsed.TotalSeconds;
                trace.End();

                stage.Restart();
                trace.Begin("Zone adjacency");
                ResolveZoneAdjacency(boundaries, zones, request, validation);
                RepairPairedNormals(boundaries, zones, request, validation);
                timings["Zone adjacency"] = stage.Elapsed.TotalSeconds;
                trace.End();

                stage.Restart();
                trace.Begin("Boundary classification");
                ResolveExplicitConstructionJunctions(boundaries, buildings, request, validation);
                ClassifyUnpairedBoundaries(boundaries, buildings, request, validation);
                EnforceAutomaticCapOrientation(boundaries, request);
                NormalizeBoundaryConditions(boundaries);
                AuditBoundaryTopology(boundaries, request, validation);
                AssignBoundaryIds(boundaries, tolerance);
                AssignSurfaceDomains(boundaries, request);
                RefineZoneFloorAreasFromAnalyticalBoundaries(zones, boundaries, request, validation);
                timings["Boundary classification"] = stage.Elapsed.TotalSeconds;
                trace.End();

                if (!string.IsNullOrWhiteSpace(topologyKey))
                {
                    var state = new TopologyCacheState
                    {
                        Buildings = buildings,
                        Zones = zones,
                        Boundaries = boundaries.Select(CloneTopologyBoundary).ToArray(),
                        Validation = validation.ToArray()
                    };
                    lock (_topologyCacheSync)
                    {
                        _topologyCacheKey = topologyKey;
                        _topologyCache = state;
                    }
                }
            }

            stage.Restart();
            trace.Begin("Openings");
            List<MutableOpening> openings = AssignManualWindows(request, boundaries, validation);
            GenerateAutomaticWindows(request, zones, boundaries, openings, validation);
            AssignOpeningIds(openings, tolerance);
            if (request.MaterializeOpeningBreps || request.GenerateSolarTargets)
                MaterializeOpeningBreps(openings);
            timings["Openings"] = stage.Elapsed.TotalSeconds;
            trace.End();

            stage.Restart();
            trace.Begin("Surface elements");
            FinalizeBoundaryAreas(boundaries, openings, m, settings.ComputationalBandCount, validation);
            var surfaceBuild = BuildSurfaceElements(request, boundaries, openings, validation);
            timings["Surface elements"] = stage.Elapsed.TotalSeconds;
            trace.End();

            stage.Restart();
            trace.Begin("Snapshot and validation");
            string modelId = BuildModelId(buildings, zones);
            BuildingModelSnapshot model = BuildSnapshot(
                modelId, buildings, zones, boundaries, openings,
                surfaceBuild.Elements, validation, timings,
                request.GroundElevationModel, m, settings.ComputationalBandCount);
            ValidateModel(model, validation);
            model.Validation = validation.ToArray();
            model.IsValid = !validation.Any(x => x.Severity == ValidationSeverity.Error);
            total.Stop();
            timings["Total"] = total.Elapsed.TotalSeconds;
            model.TimingsSeconds = new Dictionary<string, double>(timings);
            string report = BuildReport(model, request, buildings, zones, boundaries, openings, surfaceBuild, validation);
            trace.End();

            trace.Begin("Solar target materialization");
            var solarTargets = new List<SolarSurfaceTarget>();
            foreach (SurfaceElementRecord element in model.SurfaceElements.Where(x => x.Condition == BoundaryConditionKind.Outdoors))
            {
                if (!surfaceBuild.SolarGeometry.TryGetValue(
                        element.SurfaceElementId,
                        out Brep? geometry) || geometry == null)
                    continue;
                var identity = new SurfaceIdentity(
                    model.ModelId,
                    element.BuildingId,
                    element.StoreyId,
                    element.ZoneId,
                    element.ParentBoundaryId,
                    element.SurfaceElementId,
                    element.GeometryRevision);
                solarTargets.Add(new SolarSurfaceTarget(
                    new SolarSurfaceReference(
                        identity,
                        element.Kind,
                        element.Condition,
                        element.AreaM2,
                        element.AreaByOrientationM2),
                    geometry.DuplicateBrep()));
            }

            trace.End();
            trace.Begin("Result geometry duplication");
            var finalResult = new RhinoBuildingCreatorResult
            {
                Model = model,
                BuildingGeometry = buildings.ToDictionary(x => x.Id, x => x.Geometry.DuplicateBrep()),
                ZoneGeometry = zones.ToDictionary(x => x.Id, x => x.Geometry.DuplicateBrep()),
                BoundaryGeometry = boundaries.ToDictionary(x => x.Id, x => x.Geometry.DuplicateBrep()),
                BoundaryOutwardNormals = boundaries.ToDictionary(
                    x => x.Id,
                    x => x.OutwardReferenceNormal.IsValid && x.OutwardReferenceNormal.SquareLength > 1.0e-18
                        ? x.OutwardReferenceNormal
                        : x.Profile.MeanNormal),
                OpeningGeometry = openings.Where(x => x.Geometry != null && x.Geometry.IsValid).ToDictionary(x => x.Id, x => x.Geometry!.DuplicateBrep()),
                OpeningPreviewMeshes = BuildOpeningPreviewMeshes(openings, boundaries, request.ModelToMetres, request.ToleranceModel),
                BoundaryRolePreviewMeshes = BuildBoundaryRolePreviewMeshes(boundaries, request.GenerateBoundaryRolePreviewMeshes),
                SurfaceElementGeometry = surfaceBuild.Geometry.ToDictionary(x => x.Key, x => x.Value.DuplicateBrep()),
                UnzonedGeometry = buildings.SelectMany(x => x.Unzoned).ToDictionary(x => x.Id, x => x.Geometry.DuplicateBrep()),
                SolarTargets = solarTargets,
                Report = report
            };
            trace.End();
            trace.Complete();
            return finalResult;
        }

        private static List<MutableBuilding> NormalizeBuildings(
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            var result = new List<MutableBuilding>();
            for (int i = 0; i < request.Buildings.Count; i++)
            {
                Brep? normalized = GeometryAlgorithms.NormalizeSolid(request.Buildings[i], request.ToleranceModel);
                if (normalized == null)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning, "BC_INPUT_BUILDING_INVALID",
                        $"Building[{i}] is not a valid closed Brep and was ignored."));
                    continue;
                }
                string revision = GeometryFingerprint.ForGeometry(normalized, request.ToleranceModel);
                string key = i < request.BuildingKeys.Count ? request.BuildingKeys[i]?.Trim() ?? string.Empty : string.Empty;
                string id = string.IsNullOrWhiteSpace(key)
                    ? GeometryFingerprint.StableId("BLD", revision)
                    : GeometryFingerprint.StableId("BLD", key);
                if (result.Any(x => x.Id == id)) id = GeometryFingerprint.StableId("BLD", id, i.ToString(CultureInfo.InvariantCulture));
                result.Add(new MutableBuilding
                {
                    Id = id,
                    ExternalKey = key,
                    GeometryRevision = revision,
                    Geometry = normalized,
                    Box = normalized.GetBoundingBox(true),
                    VolumeM3 = GeometryAlgorithms.SafeVolume(normalized) * Math.Pow(request.ModelToMetres, 3.0)
                });
            }
            return result;
        }

        private static List<MutableZone> NormalizeExplicitZones(
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            var result = new List<MutableZone>();
            for (int i = 0; i < request.Zones.Count; i++)
            {
                Brep? normalized = GeometryAlgorithms.NormalizeSolid(request.Zones[i], request.ToleranceModel);
                if (normalized == null)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning, "BC_INPUT_ZONE_INVALID",
                        $"Zone[{i}] is not a valid closed Brep and was ignored."));
                    continue;
                }
                string revision = GeometryFingerprint.ForGeometry(normalized, request.ToleranceModel);
                string key = i < request.ZoneKeys.Count ? request.ZoneKeys[i]?.Trim() ?? string.Empty : string.Empty;
                string sourceGroup = i < request.ZoneGroups.Count ? request.ZoneGroups[i]?.Trim() ?? string.Empty : string.Empty;
                result.Add(new MutableZone
                {
                    ExternalKey = key,
                    SourceGroup = sourceGroup,
                    GeometryRevision = revision,
                    Geometry = normalized,
                    Box = normalized.GetBoundingBox(true),
                    VolumeM3 = GeometryAlgorithms.SafeVolume(normalized) * Math.Pow(request.ModelToMetres, 3.0),
                    FloorAreaM2 = GeometryAlgorithms.FloorAreaModel2(normalized, request.ToleranceModel) * request.ModelToMetres * request.ModelToMetres,
                    FloorAreaResolutionMethod = "PreBoundarySectionOrLowerProjection",
                    FloorAreaIsApproximate = true,
                    SourceIndex = i,
                    Automatic = false,
                    LevelIndex = -1
                });
            }
            return result;
        }

        private static void AssignExplicitZonesToBuildings(
            List<MutableZone> zones,
            List<MutableBuilding> buildings,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            if (zones.Count == 0 || buildings.Count == 0) return;
            int workers = request.Settings.Parallelism.ResolveGeometryWorkerCount(zones.Count);
            IReadOnlyList<ZoneAssignment> assignments = DeterministicParallel.Select(
                zones,
                (zone, index) => FindBuildingAssignment(zone, buildings, request),
                workers);
            for (int i = 0; i < zones.Count; i++)
            {
                ZoneAssignment assignment = assignments[i];
                zones[i].BuildingId = assignment.BuildingId;
                if (assignment.Ambiguous)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error, "BC_ZONE_BUILDING_AMBIGUOUS",
                        $"Explicit zone[{zones[i].SourceIndex}] is contained by more than one building.", zones[i].GeometryRevision));
                }
                else if (string.IsNullOrWhiteSpace(assignment.BuildingId))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning, "BC_ZONE_STANDALONE",
                        $"Explicit zone[{zones[i].SourceIndex}] is not contained by a supplied building and is treated as a standalone zone.", zones[i].GeometryRevision));
                }
                else if (assignment.ContainmentFraction < 0.995)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error, "BC_ZONE_OUTSIDE_BUILDING",
                        $"Explicit zone[{zones[i].SourceIndex}] extends outside {assignment.BuildingId}; contained volume fraction {assignment.ContainmentFraction:P2}.", zones[i].GeometryRevision));
                }
            }
        }

        private static ZoneAssignment FindBuildingAssignment(
            MutableZone zone,
            IReadOnlyList<MutableBuilding> buildings,
            RhinoBuildingCreatorRequest request)
        {
            double zoneVolume = Math.Max(GeometryAlgorithms.SafeVolume(zone.Geometry), 1.0e-12);
            var matches = new List<Tuple<string, double>>();
            foreach (MutableBuilding building in buildings)
            {
                if (!GeometryAlgorithms.BoundingBoxesNear(zone.Box, building.Box, request.ToleranceModel * 20.0)) continue;
                Brep[]? intersection = null;
                try { intersection = Brep.CreateBooleanIntersection(zone.Geometry, building.Geometry, request.ToleranceModel); }
                catch { }
                double fraction = intersection == null
                    ? 0.0
                    : intersection.Sum(GeometryAlgorithms.SafeVolume) / zoneVolume;
                if (fraction > 0.01) matches.Add(Tuple.Create(building.Id, Math.Min(1.0, fraction)));
            }
            Tuple<string, double>? best = matches.OrderByDescending(x => x.Item2).FirstOrDefault();
            bool ambiguous = matches.Count(x => x.Item2 >= 0.995) > 1;
            return new ZoneAssignment
            {
                BuildingId = best != null && best.Item2 >= 0.50 ? best.Item1 : string.Empty,
                ContainmentFraction = best?.Item2 ?? 0.0,
                Ambiguous = ambiguous
            };
        }

        private static List<MutableZone> BuildZones(
            RhinoBuildingCreatorRequest request,
            List<MutableBuilding> buildings,
            List<MutableZone> explicitZones,
            List<ValidationMessage> validation)
        {
            ZoneCreationMode mode = request.Settings.ZoneMode;
            if (mode == ZoneCreationMode.Auto)
                mode = explicitZones.Count > 0 ? ZoneCreationMode.ExplicitZones : ZoneCreationMode.AutomaticFromBuildings;

            var result = new List<MutableZone>();
            if (mode == ZoneCreationMode.ExplicitZones || mode == ZoneCreationMode.Hybrid)
                result.AddRange(explicitZones);

            if (mode == ZoneCreationMode.AutomaticFromBuildings || mode == ZoneCreationMode.Hybrid)
            {
                var automaticBuildings = mode == ZoneCreationMode.Hybrid
                    ? buildings.Where(b => !explicitZones.Any(z => z.BuildingId == b.Id)).ToArray()
                    : buildings.ToArray();
                int workers = request.Settings.Parallelism.ResolveGeometryWorkerCount(automaticBuildings.Length);
                IReadOnlyList<AutoBuildingResult> built = DeterministicParallel.Select(
                    automaticBuildings,
                    (building, index) => BuildAutomaticZonesForBuilding(building, request),
                    workers);
                foreach (AutoBuildingResult item in built)
                {
                    result.AddRange(item.Zones);
                    MutableBuilding building = buildings.First(x => x.Id == item.BuildingId);
                    building.Unzoned.AddRange(item.Unzoned);
                    validation.AddRange(item.Validation);
                }
            }

            foreach (MutableZone zone in result)
            {
                string parent = string.IsNullOrWhiteSpace(zone.BuildingId) ? "STANDALONE" : zone.BuildingId;
                string key = string.IsNullOrWhiteSpace(zone.ExternalKey) ? zone.GeometryRevision : zone.ExternalKey;
                zone.Id = GeometryFingerprint.StableId("ZN", parent, key);
            }
            foreach (IGrouping<string, MutableZone> duplicates in result.GroupBy(x => x.Id).Where(x => x.Count() > 1))
            {
                int index = 0;
                foreach (MutableZone zone in duplicates.OrderBy(x => x.SourceIndex))
                    zone.Id = GeometryFingerprint.StableId("ZN", duplicates.Key, (index++).ToString(CultureInfo.InvariantCulture));
            }
            return result.OrderBy(x => x.BuildingId).ThenBy(x => x.LevelIndex).ThenBy(x => x.Box.Min.Z).ThenBy(x => x.Id).ToList();
        }

        private static AutoBuildingResult BuildAutomaticZonesForBuilding(
            MutableBuilding building,
            RhinoBuildingCreatorRequest request)
        {
            var result = new AutoBuildingResult { BuildingId = building.Id };
            double m = request.ModelToMetres;
            BoundingBox box = building.Box;
            double totalHeightM = (box.Max.Z - box.Min.Z) * m;
            // HOTFIX12: the zoning schedule is authoritative for geometry splitting.
            // If MaxTopExtension absorbs a small top remainder, the nominal top-storey
            // ceiling is deliberately NOT inserted as a cutter. The highest zone is then
            // produced directly from the original building solid up to the real building top.
            // This avoids the fragile "split remainder, then BooleanUnion it back" path which
            // failed on atrium/courtyard solids and made MaxTopExtension appear ineffective.
            StoreyScheduleResult schedule = StoreyHeightSchedule.Build(
                totalHeightM,
                request.StoreyHeightsM,
                request.Settings.MinimumZoneHeightM,
                request.Settings.MaximumTopStoreyExtensionM);

            int maximumStoreys = Math.Max(1, request.Settings.MaximumAutomaticStoreys);
            if (schedule.Bands.Count > maximumStoreys)
            {
                throw new InvalidOperationException(
                    $"{building.Id}: automatic zoning would create {schedule.Bands.Count} storeys, " +
                    $"exceeding the safety limit {maximumStoreys}. Check Rhino document units, " +
                    "building dimensions and StoreyHeights.");
            }

            var absoluteBoundaries = new SortedSet<double>();
            foreach (StoreyBandDefinition band in schedule.Bands)
            {
                absoluteBoundaries.Add(box.Min.Z + band.BottomM / m);
                absoluteBoundaries.Add(box.Min.Z + band.TopM / m);
            }
            if (schedule.HasUnzonedRemainder)
            {
                absoluteBoundaries.Add(box.Min.Z + schedule.UnzonedRemainderBottomM / m);
                absoluteBoundaries.Add(box.Min.Z + schedule.UnzonedRemainderTopM / m);
            }

            bool splitFallbackUsed;
            bool topologySafeBandBooleanUsed;
            IReadOnlyList<VerticalSegmentPiece> splitPieces = GeometryAlgorithms.SplitSolidIntoVerticalSegments(
                building.Geometry,
                box,
                absoluteBoundaries.ToArray(),
                request.ToleranceModel,
                out splitFallbackUsed,
                out topologySafeBandBooleanUsed);

            if (topologySafeBandBooleanUsed)
            {
                result.Validation.Add(new ValidationMessage(
                    ValidationSeverity.Info, "BC_ZONE_SPLIT_TOPOLOGY_SAFE",
                    $"{building.Id}: multi-loop horizontal topology was detected; storeys were cut by closed per-band Boolean intersection without planar-cap repair so atrium/courtyard voids remain voids.", building.Id));
            }
            else if (splitFallbackUsed)
            {
                result.Validation.Add(new ValidationMessage(
                    ValidationSeverity.Warning, "BC_ZONE_SPLIT_FALLBACK",
                    $"{building.Id}: the single multi-plane storey split failed; per-band Boolean fallback was used.", building.Id));
            }

            // HOTFIX12 topology conservation gate.  The complete set of vertical bands covers the
            // source building from bounding-box bottom to top, so their positive solid volume must
            // conserve the authoritative source volume.  This catches the former atrium failure in
            // which a capped inner loop appeared as an additional positive (phantom) storey solid.
            double sourceVolumeModel3 = GeometryAlgorithms.SafeVolume(building.Geometry);
            double splitVolumeModel3 = splitPieces.Sum(x => GeometryAlgorithms.SafeVolume(x.Geometry));
            if (sourceVolumeModel3 > Math.Pow(request.ToleranceModel, 3.0) && splitPieces.Count > 0)
            {
                double relativeVolumeError = Math.Abs(splitVolumeModel3 - sourceVolumeModel3) / sourceVolumeModel3;
                if (relativeVolumeError > 0.005)
                {
                    result.Validation.Add(new ValidationMessage(
                        ValidationSeverity.Error, "BC_ZONE_SPLIT_VOLUME_NONCONSERVATIVE",
                        $"{building.Id}: automatic storey volume differs from the source by {relativeVolumeError:P2} (source={sourceVolumeModel3 * Math.Pow(m, 3.0):F3} m³; split={splitVolumeModel3 * Math.Pow(m, 3.0):F3} m³). A phantom or missing zoning volume is therefore rejected by the Rhino-native acceptance gate.",
                        building.Id));
                }
            }
            if (topologySafeBandBooleanUsed && splitPieces.Count == 0)
            {
                result.Validation.Add(new ValidationMessage(
                    ValidationSeverity.Error, "BC_ZONE_SPLIT_TOPOLOGY_FAILED",
                    $"{building.Id}: topology-safe band Boolean zoning produced no closed positive solids. No CapPlanarHoles fallback is permitted for an atrium/courtyard topology.",
                    building.Id));
            }

            var componentsByLevel = new Dictionary<int, int>();
            int unzonedIndex = 0;
            foreach (VerticalSegmentPiece splitPiece in splitPieces
                .OrderBy(x => x.SegmentIndex)
                .ThenBy(x => x.Geometry.GetBoundingBox(true).Center.X)
                .ThenBy(x => x.Geometry.GetBoundingBox(true).Center.Y))
            {
                Brep piece = splitPiece.Geometry;
                BoundingBox pieceBox = piece.GetBoundingBox(true);
                double relativeMidM = (pieceBox.Center.Z - box.Min.Z) * m;
                StoreyBandDefinition? band = schedule.Bands.FirstOrDefault(x =>
                    relativeMidM >= x.BottomM - 1.0e-7 && relativeMidM <= x.TopM + 1.0e-7);
                double volumeM3 = GeometryAlgorithms.SafeVolume(piece) * Math.Pow(m, 3.0);
                if (volumeM3 < request.Settings.MinimumZoneVolumeM3) continue;
                string revision = GeometryFingerprint.ForGeometry(piece, request.ToleranceModel);

                if (band != null)
                {
                    int component;
                    componentsByLevel.TryGetValue(band.LevelIndex, out component);
                    componentsByLevel[band.LevelIndex] = component + 1;
                    result.Zones.Add(new MutableZone
                    {
                        BuildingId = building.Id,
                        Geometry = piece,
                        GeometryRevision = revision,
                        Box = pieceBox,
                        VolumeM3 = volumeM3,
                        FloorAreaM2 = GeometryAlgorithms.FloorAreaModel2(piece, request.ToleranceModel) * m * m,
                        FloorAreaResolutionMethod = "PreBoundarySectionOrLowerProjection",
                        FloorAreaIsApproximate = true,
                        Automatic = true,
                        LevelIndex = band.LevelIndex,
                        ComponentIndex = component,
                        ExternalKey = building.Id + "_L" + band.LevelIndex.ToString("00", CultureInfo.InvariantCulture)
                    });
                    continue;
                }

                if (schedule.HasUnzonedRemainder &&
                    relativeMidM >= schedule.UnzonedRemainderBottomM - 1.0e-7 &&
                    relativeMidM <= schedule.UnzonedRemainderTopM + 1.0e-7)
                {
                    result.Unzoned.Add(new MutableUnzoned
                    {
                        Id = GeometryFingerprint.StableId("UV", building.Id, revision, (unzonedIndex++).ToString(CultureInfo.InvariantCulture)),
                        BuildingId = building.Id,
                        Geometry = piece,
                        GeometryRevision = revision,
                        VolumeM3 = volumeM3,
                        Reason = "Top remainder exceeds the maximum automatic extension and is not a valid automatic storey."
                    });
                }
            }

            if (result.Unzoned.Count > 0)
            {
                result.Validation.Add(new ValidationMessage(
                    ValidationSeverity.Warning, "BC_TOP_UNZONED",
                    $"{building.Id}: top remainder {schedule.UnzonedRemainderTopM - schedule.UnzonedRemainderBottomM:F2} m was exported as UnzonedVolume.", building.Id));
            }
            return result;
        }

        private static void AssignStoreys(
            List<MutableZone> zones,
            List<MutableBuilding> buildings,
            double tolerance,
            double modelToMetres)
        {
            foreach (IGrouping<string, MutableZone> group in zones.GroupBy(x => x.BuildingId ?? string.Empty))
            {
                List<MutableZone> explicitGroup = group.Where(x => !x.Automatic).OrderBy(x => x.Box.Min.Z).ToList();
                double elevationTolerance = Math.Max(tolerance * 20.0, 0.05 / modelToMetres);
                var elevations = new List<double>();
                foreach (MutableZone zone in explicitGroup)
                {
                    if (!elevations.Any(z => Math.Abs(z - zone.Box.Min.Z) <= elevationTolerance))
                        elevations.Add(zone.Box.Min.Z);
                }
                elevations.Sort();
                foreach (MutableZone zone in explicitGroup)
                {
                    int level = elevations.FindIndex(z => Math.Abs(z - zone.Box.Min.Z) <= elevationTolerance);
                    zone.LevelIndex = Math.Max(0, level);
                }

                foreach (IGrouping<int, MutableZone> levelGroup in group.GroupBy(x => x.LevelIndex))
                {
                    int component = 0;
                    foreach (MutableZone zone in levelGroup.OrderBy(x => x.Box.Center.X).ThenBy(x => x.Box.Center.Y))
                    {
                        zone.ComponentIndex = component++;
                        string parent = string.IsNullOrWhiteSpace(zone.BuildingId) ? "STANDALONE" : zone.BuildingId;
                        zone.StoreyId = GeometryFingerprint.StableId("STY", parent, zone.LevelIndex.ToString(CultureInfo.InvariantCulture));
                    }
                }
            }
        }

        private static List<MutableBoundary> ExtractBoundaries(
            IReadOnlyList<MutableZone> zones,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            var work = zones.ToArray();
            int workers = request.Settings.Parallelism.ResolveGeometryWorkerCount(work.Length);
            IReadOnlyList<MutableBoundary[]> partitions = DeterministicParallel.Select(
                work,
                (zone, index) =>
                {
                    var local = new List<MutableBoundary>();
                    for (int faceIndex = 0; faceIndex < zone.Geometry.Faces.Count; faceIndex++)
                    {
                        BrepFace sourceFace = zone.Geometry.Faces[faceIndex];
                        Vector3d outwardNormal = GeometryAlgorithms.MeanFaceNormal(sourceFace, request.ToleranceModel);
                        Brep face = sourceFace.DuplicateFace(false);
                        face = GeometryAlgorithms.OrientSurfaceToReference(face, outwardNormal, request.ToleranceModel);
                        BoundingBox faceBox = face.GetBoundingBox(true);
                        IReadOnlyList<Brep> groundPieces = CrossesElevation(faceBox, request.GroundElevationModel, request.ToleranceModel)
                            ? GeometryAlgorithms.SplitSurfaceAtGround(face, request.GroundElevationModel, request.ToleranceModel)
                            : new[] { face };
                        double deepGroundElevation = request.GroundElevationModel - 1.5 / request.ModelToMetres;
                        foreach (Brep groundPiece in groundPieces)
                        {
                            BoundingBox groundBox = groundPiece.GetBoundingBox(true);
                            IReadOnlyList<Brep> deepPieces = CrossesElevation(groundBox, deepGroundElevation, request.ToleranceModel)
                                ? GeometryAlgorithms.SplitSurfaceAtElevation(groundPiece, deepGroundElevation, request.ToleranceModel)
                                : new[] { groundPiece };
                            foreach (Brep rawPiece in deepPieces)
                            {
                            Brep piece = GeometryAlgorithms.OrientSurfaceToReference(rawPiece, outwardNormal, request.ToleranceModel);
                            double capTolerance = Math.Max(request.ToleranceModel * 25.0, 0.002 / request.ModelToMetres);
                            bool automaticCap = false;
                            double outwardConfidence;
                            if (zone.Automatic && GeometryAlgorithms.IsPlanarHorizontal(piece, request.ToleranceModel, out double capZ))
                            {
                                // Automatic zones are produced by deterministic horizontal storey slicing.
                                // Their top/bottom cap direction is therefore known exactly from topology and
                                // must not be re-inferred by sampled solid probing (which can flip exposed
                                // terrace/podium roofs on stepped buildings).
                                if (Math.Abs(capZ - zone.Box.Min.Z) <= capTolerance)
                                {
                                    piece = GeometryAlgorithms.OrientSurfaceToReference(piece, -Vector3d.ZAxis, request.ToleranceModel);
                                    automaticCap = true;
                                }
                                else if (Math.Abs(capZ - zone.Box.Max.Z) <= capTolerance)
                                {
                                    piece = GeometryAlgorithms.OrientSurfaceToReference(piece, Vector3d.ZAxis, request.ToleranceModel);
                                    automaticCap = true;
                                }
                            }
                            Plane automaticPlanarPlane;
                            bool automaticPlanarSourceFace =
                                zone.Automatic &&
                                piece.Faces.Count == 1 &&
                                piece.Faces[0].TryGetPlane(
                                    out automaticPlanarPlane,
                                    Math.Max(request.ToleranceModel * 5.0, 1.0e-9));

                            if (automaticCap || automaticPlanarSourceFace)
                            {
                                // HOTFIX20: automatic zones come from normalized closed Boolean solids whose
                                // SolidOrientation is already forced Outward. For any planar source face the
                                // source BrepFace orientation is therefore authoritative. Split/trimmed pieces
                                // inherit that source normal through OrientSurfaceToReference above and must not
                                // be re-flipped by a secondary IsPointInside probe. The latter can be ambiguous
                                // near strongly sloped/concave CCTV overhangs and previously turned an upward
                                // roof (n.Z ~= +0.977) into a downward Floor/soffit. Curved automatic faces and
                                // explicit/manual zones retain the solid-probe fallback below.
                                piece = GeometryAlgorithms.OrientSurfaceToReference(
                                    piece,
                                    outwardNormal,
                                    request.ToleranceModel);
                                outwardConfidence = 1.0;
                            }
                            else
                            {
                                piece = GeometryAlgorithms.OrientSurfaceOutwardFromSolid(
                                    piece,
                                    zone.Geometry,
                                    Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres),
                                    request.ToleranceModel,
                                    out outwardConfidence);
                            }
                            // Explicit closed-zone extrema are just as authoritative as automatic caps.
                            // Do not trust a second sampled normal probe to choose their sign.
                            if (!zone.Automatic && zone.Geometry.IsSolid &&
                                GeometryAlgorithms.IsPlanarHorizontal(piece, request.ToleranceModel, out double explicitZ))
                            {
                                double eps = Math.Max(request.ToleranceModel * 5.0, 1.0e-9);
                                if (Math.Abs(explicitZ - zone.Box.Max.Z) <= eps && zone.Box.Max.Z - zone.Box.Min.Z > 2 * eps)
                                {
                                    piece = GeometryAlgorithms.OrientSurfaceToReference(piece, Vector3d.ZAxis, request.ToleranceModel);
                                    outwardConfidence = 1.0;
                                }
                                else if (Math.Abs(explicitZ - zone.Box.Min.Z) <= eps && zone.Box.Max.Z - zone.Box.Min.Z > 2 * eps)
                                {
                                    piece = GeometryAlgorithms.OrientSurfaceToReference(piece, -Vector3d.ZAxis, request.ToleranceModel);
                                    outwardConfidence = 1.0;
                                }
                            }
                            Vector3d pieceOutwardNormal = GeometryAlgorithms.MeanFaceNormal(piece.Faces[0], request.ToleranceModel);
                            double areaM2 = GeometryAlgorithms.SafeArea(piece) * request.ModelToMetres * request.ModelToMetres;
                            if (areaM2 < request.Settings.MinimumSurfaceAreaM2) continue;
                            OrientationProfile profile = GeometryAlgorithms.AnalyzeOrientation(
                                piece,
                                request.Settings.NorthAngleDegrees,
                                request.Settings.ComputationalBandCount,
                                request.ToleranceModel,
                                request.Settings.MinimumWallTiltDegrees,
                                zone.Geometry,
                                Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres));
                            local.Add(new MutableBoundary
                            {
                                ZoneId = zone.Id,
                                BuildingId = zone.BuildingId,
                                StoreyId = zone.StoreyId,
                                Geometry = piece,
                                Box = piece.GetBoundingBox(true),
                                Role = profile.Role,
                                Condition = BoundaryConditionKind.Unresolved,
                                Profile = profile,
                                GrossAreaM2 = areaM2,
                                SourceFaceIndex = faceIndex,
                                ZoneLevelIndex = zone.LevelIndex,
                                ZoneAutomatic = zone.Automatic,
                                ZoneBottomZ = zone.Box.Min.Z,
                                ZoneTopZ = zone.Box.Max.Z,
                                OutwardReferenceNormal = pieceOutwardNormal,
                                OutwardOrientationConfidence = outwardConfidence,
                                OwnerZoneGeometry = zone.Geometry
                            });
                            }
                        }
                    }
                    return local.ToArray();
                },
                workers);
            return partitions.SelectMany(x => x).OrderBy(x => x.BuildingId).ThenBy(x => x.ZoneId).ThenBy(x => x.SourceFaceIndex).ToList();
        }

        private static bool CrossesElevation(BoundingBox box, double elevation, double tolerance)
        {
            double eps = Math.Max(tolerance * 5.0, 1.0e-9);
            return box.Min.Z < elevation - eps && box.Max.Z > elevation + eps;
        }

        private static void ResolveZoneAdjacency(
            List<MutableBoundary> boundaries,
            IReadOnlyList<MutableZone> zones,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            double gapModel = Math.Max(
                request.Settings.MaximumAdjacencyGapM / request.ModelToMetres,
                request.ToleranceModel * 20.0);
            int pairCounter = 0;

            // Automatic storey interfaces are known from the zoning schedule.
            // Rebuild the candidate set after every fragmentation pass. Atrium/free-form buildings
            // can create one-to-many storey transitions (one cap overlaps two or more zones above);
            // a single precomputed candidate list leaves all plans after the first split pointing
            // at a boundary object that no longer exists. Those interfaces were therefore exported
            // as InteriorUnmodelledSpace and later triggered BC_AUTOMATIC_STOREY_INTERFACE_UNPAIRED.
            for (int automaticPass = 0; automaticPass < 16; automaticPass++)
            {
                var automaticCandidates = new List<Tuple<MutableBoundary, MutableBoundary>>();
                foreach (IGrouping<string, MutableBoundary> buildingGroup in boundaries
                    .Where(x => x.ZoneAutomatic && !string.IsNullOrWhiteSpace(x.BuildingId))
                    .GroupBy(x => x.BuildingId))
                {
                    List<MutableBoundary> tops = buildingGroup
                        .Where(x => x.Condition == BoundaryConditionKind.Unresolved &&
                                    IsAutomaticTopBoundary(x, request))
                        .ToList();
                    List<MutableBoundary> bottoms = buildingGroup
                        .Where(x => x.Condition == BoundaryConditionKind.Unresolved &&
                                    IsAutomaticBottomBoundary(x, request))
                        .ToList();
                    foreach (MutableBoundary lowerTop in tops)
                    {
                        foreach (MutableBoundary upperBottom in bottoms.Where(x =>
                            x.ZoneLevelIndex == lowerTop.ZoneLevelIndex + 1 &&
                            x.ZoneId != lowerTop.ZoneId))
                        {
                            if (!GeometryAlgorithms.BoundingBoxesNear(lowerTop.Box, upperBottom.Box, gapModel)) continue;
                            automaticCandidates.Add(Tuple.Create(lowerTop, upperBottom));
                        }
                    }
                }

                if (automaticCandidates.Count == 0) break;
                bool automaticChanged = ApplyCandidateSet(
                    automaticCandidates,
                    BoundaryConditionKind.AdjacentZone,
                    boundaries,
                    request,
                    gapModel,
                    ref pairCounter,
                    false,
                    useAutomaticHorizontalFastPath: true);
                if (!automaticChanged) break;
            }

            // Explicit/mixed horizontal cap interfaces: process nearest planes first,
            // rebuilding the candidate set after fragmentation for one-to-many contacts.
            ResolveExplicitHorizontalAdjacency(boundaries, request, gapModel, ref pairCounter, validation);

            // General zone/building adjacency. Candidate discovery is deliberately
            // broad-phase first.  The former six O(n²) full scans were the dominant
            // cost for large zone counts; an X-axis sweep now emits only bounding-box
            // neighbours before the exact Rhino contact tests are evaluated.
            for (int pass = 0; pass < 6; pass++)
            {
                var candidates = new List<Tuple<MutableBoundary, MutableBoundary>>();
                foreach (var pair in EnumerateNearBoundaryPairs(boundaries, gapModel))
                {
                    MutableBoundary a = pair.Item1;
                    MutableBoundary b = pair.Item2;
                    // Automatic zones cut from the same building are segmented only by the
                    // scheduled horizontal storey planes. Their possible mutual interfaces have
                    // already been handled by the deterministic interstorey fast path above.
                    // Re-testing those pairs with expensive Rhino contact geometry in every
                    // general pass is redundant and dominated the 85-zone adjacency runtime.
                    if (a.ZoneAutomatic && b.ZoneAutomatic &&
                        !string.IsNullOrWhiteSpace(a.BuildingId) &&
                        string.Equals(a.BuildingId, b.BuildingId, StringComparison.Ordinal))
                        continue;
                    // Never let the sampled generic path override a verified horizontal-cap
                    // partition or silently pair an entire unresolved partial contact.
                    if (TryOrderExplicitCaps(a, b, request, gapModel, out _, out _, out _)) continue;
                    double alignment = Vector3d.Multiply(a.Profile.MeanNormal, b.Profile.MeanNormal);
                    bool bothPlanar = GeometryAlgorithms.AreParallelPlanarSurfaces(a.Geometry, b.Geometry, request.ToleranceModel);
                    if (!bothPlanar && alignment > -0.55) continue;
                    candidates.Add(pair);
                }
                if (candidates.Count == 0) break;
                bool changed = ApplyCandidateSet(
                    candidates,
                    null,
                    boundaries,
                    request,
                    gapModel,
                    ref pairCounter,
                    true,
                    useAutomaticHorizontalFastPath: false);
                if (!changed) break;
            }
        }

        private static int HorizontalCapSign(MutableBoundary boundary, RhinoBuildingCreatorRequest request)
        {
            if (boundary.OwnerZoneGeometry == null || !boundary.OwnerZoneGeometry.IsSolid ||
                boundary.Geometry.Faces.Count != 1 ||
                !GeometryAlgorithms.IsPlanarHorizontal(boundary.Geometry, request.ToleranceModel, out double z)) return 0;
            double eps = Math.Max(request.ToleranceModel * 5.0, 1.0e-9);
            if (boundary.Box.Max.Z - boundary.Box.Min.Z > eps || boundary.ZoneTopZ - boundary.ZoneBottomZ <= 2 * eps) return 0;
            if (Math.Abs(z - boundary.ZoneTopZ) <= eps) return 1;
            if (Math.Abs(z - boundary.ZoneBottomZ) <= eps) return -1;
            return 0;
        }

        private static bool TryOrderExplicitCaps(MutableBoundary a, MutableBoundary b, RhinoBuildingCreatorRequest request,
            double maximumGap, out MutableBoundary lower, out MutableBoundary upper, out double distance)
        {
            lower = a; upper = b; distance = double.NaN;
            if (a.ZoneId == b.ZoneId || (a.ZoneAutomatic && b.ZoneAutomatic)) return false;
            int sa = HorizontalCapSign(a, request), sb = HorizontalCapSign(b, request);
            if (sa == 0 || sb == 0 || sa == sb) return false;
            if (sa < 0) { lower = b; upper = a; }
            double eps = Math.Max(request.ToleranceModel * 5.0, 1.0e-9);
            distance = upper.Box.Center.Z - lower.Box.Center.Z;
            // Owners must lie on the correct sides of the interface, not interpenetrate.
            if (distance < -eps || distance > maximumGap + eps || lower.ZoneTopZ > upper.ZoneBottomZ + eps) return false;
            return Math.Min(lower.Box.Max.X, upper.Box.Max.X) - Math.Max(lower.Box.Min.X, upper.Box.Min.X) > eps &&
                   Math.Min(lower.Box.Max.Y, upper.Box.Max.Y) - Math.Max(lower.Box.Min.Y, upper.Box.Min.Y) > eps;
        }

        private static bool TryConvexHorizontalTrim(MutableBoundary boundary, double tolerance,
            out List<HorizontalContactMath.Point> polygon)
        {
            polygon = new List<HorizontalContactMath.Point>();
            var face = boundary.Geometry.Faces[0];
            // Do not fill holes, approximate curves, or flatten sloped caps.
            if (face.Loops.Count != 1 || boundary.Box.Max.Z - boundary.Box.Min.Z > Math.Max(tolerance * 1.0e-3, 1.0e-9)) return false;
            try
            {
                Curve? curve = face.Loops[0].To3dCurve();
                if (curve == null || !curve.IsClosed) return false;
                if (!curve.TryGetPolyline(out Polyline polyline))
                {
                    // A rectangular CAD trim can be a PolyCurve of linear NURBS segments.
                    // Admit only genuinely linear segments, never a tessellated curved loop.
                    Curve[]? segments = curve.DuplicateSegments();
                    if (segments == null || segments.Length < 3 || segments.Any(c => !c.IsLinear(Math.Max(tolerance * 1.0e-5, 1.0e-10)))) return false;
                    polyline = new Polyline(segments.Select(c => c.PointAtStart).Concat(new[] { segments[^1].PointAtEnd }));
                }
                if (!polyline.IsClosed) return false;
                double eps = Math.Max(tolerance * 1.0e-5, 1.0e-10);
                if (!HorizontalContactMath.TryConvex(polyline.Select(p => new HorizontalContactMath.Point(p.X, p.Y)), eps, out polygon)) return false;
                double area = GeometryAlgorithms.SafeArea(boundary.Geometry);
                return Math.Abs(Math.Abs(HorizontalContactMath.SignedArea(polygon)) - area) <= Math.Max(tolerance * tolerance, area * 1.0e-8);
            }
            catch { return false; }
        }

        private static IReadOnlyList<BoundaryPiece>? MakeHorizontalPieces(MutableBoundary source,
            IReadOnlyList<HorizontalContactMath.Point> contact, IReadOnlyList<List<HorizontalContactMath.Point>> residual, double tolerance)
        {
            var result = new List<BoundaryPiece>();
            foreach (var polygon in new[] { contact }.Concat(residual))
            {
                bool inProfile = result.Count == 0;
                var points = polygon.Select(p => new Point3d(p.X, p.Y, source.Box.Center.Z)).ToList();
                points.Add(points[0]);
                Brep[]? regions = Brep.CreatePlanarBreps(new Curve[] { new PolylineCurve(points) }, tolerance);
                if (regions == null || regions.Length != 1 || !regions[0].IsValid) return null;
                double expected = Math.Abs(HorizontalContactMath.SignedArea(polygon));
                if (Math.Abs(GeometryAlgorithms.SafeArea(regions[0]) - expected) > Math.Max(tolerance * tolerance, expected * 1.0e-8)) return null;
                result.Add(new BoundaryPiece { Geometry = regions[0], InProfile = inProfile, ProfileCoverage = inProfile ? 1.0 : 0.0 });
            }
            return result;
        }

        private static ContactPlan? BuildExplicitHorizontalContactPlan(MutableBoundary lower, MutableBoundary upper,
            double gapModel, double tolerance, out bool overlapDetected)
        {
            overlapDetected = false;
            double areaA = GeometryAlgorithms.SafeArea(lower.Geometry), areaB = GeometryAlgorithms.SafeArea(upper.Geometry);
            if (TryConvexHorizontalTrim(lower, tolerance, out var a) && TryConvexHorizontalTrim(upper, tolerance, out var b))
            {
                double eps = Math.Max(tolerance * 1.0e-5, 1.0e-10);
                var contactA = HorizontalContactMath.Partition(a, b, eps, out var residualA);
                var contactB = HorizontalContactMath.Partition(b, a, eps, out var residualB);
                double overlap = Math.Abs(HorizontalContactMath.SignedArea(contactA));
                overlapDetected = overlap > tolerance * tolerance;
                if (!overlapDetected) return null; // exact disjoint/tangent polygons, not adjacency
                double uncertainty = Math.Max(tolerance * tolerance, overlap * 1.0e-8);
                if (Math.Abs(overlap - Math.Abs(HorizontalContactMath.SignedArea(contactB))) > uncertainty) return null;
                if (residualA.Count == 0 && residualB.Count == 0 && Math.Abs(areaA-overlap) <= uncertainty && Math.Abs(areaB-overlap) <= uncertainty)
                    return new ContactPlan { A = lower, B = upper, Whole = true, Score = overlap, ExplicitHorizontal = true };
                try
                {
                    var piecesA = MakeHorizontalPieces(lower, contactA, residualA, tolerance);
                    var piecesB = MakeHorizontalPieces(upper, contactB, residualB, tolerance);
                    if (piecesA == null || piecesB == null) return null;
                    return new ContactPlan { A = lower, B = upper, Score = overlap, ExplicitHorizontal = true,
                        ExactPiecesA = piecesA, ExactPiecesB = piecesB, ProfileA = piecesA[0].Geometry, ProfileB = piecesB[0].Geometry };
                }
                catch { return null; }
            }
            // Irregular or holed faces: preserve the existing trimmed planar routines.
            // Only bypass opposing normal comparison after the closed-zone cap order is proven.
            var plan = BuildAutomaticHorizontalContactPlan(lower, upper, gapModel, tolerance);
            overlapDetected = plan != null || HasInteriorHorizontalOverlap(lower.Geometry, upper.Geometry, gapModel, tolerance);
            if (plan != null) plan.ExplicitHorizontal = true;
            return plan;
        }

        private static bool HasInteriorHorizontalOverlap(Brep a, Brep b, double gap, double tolerance)
        {
            // Independent positive-overlap evidence for irregular planar faces when the
            // legacy cutter fails. Interior points only; edge/vertex contact is not area.
            bool SamplesOverlap(Brep source, Brep target)
            {
                BrepFace sf = source.Faces[0], tf = target.Faces[0];
                foreach (Point3d point in GeometryAlgorithms.SampleFace(source, 21))
                {
                    if (!sf.ClosestPoint(point, out double su, out double sv) || sf.IsPointOnFace(su, sv) != PointFaceRelation.Interior) continue;
                    if (!tf.ClosestPoint(point, out double tu, out double tv) || tf.IsPointOnFace(tu, tv) != PointFaceRelation.Interior) continue;
                    Point3d projected = tf.PointAt(tu,tv);
                    if (Math.Abs(projected.X - point.X) <= tolerance * 5 && Math.Abs(projected.Y - point.Y) <= tolerance * 5 &&
                        Math.Abs(projected.Z - point.Z) <= gap + tolerance * 5) return true;
                }
                return false;
            }
            return SamplesOverlap(a,b) || SamplesOverlap(b,a);
        }

        private static void ResolveExplicitHorizontalAdjacency(List<MutableBoundary> boundaries, RhinoBuildingCreatorRequest request,
            double gapModel, ref int pairCounter, List<ValidationMessage> validation)
        {
            // Re-evaluate residuals until no progress. A generous guard prevents malformed
            // native geometry from causing an unbounded splitter loop; unresolved evidence is audited.
            for (int pass = 0; pass < 64; pass++)
            {
                var candidates = new List<(MutableBoundary Lower, MutableBoundary Upper, double Gap)>();
                foreach (var pair in EnumerateNearBoundaryPairs(boundaries, gapModel))
                    if (TryOrderExplicitCaps(pair.Item1, pair.Item2, request, gapModel, out var lower, out var upper, out double gap))
                        candidates.Add((lower, upper, Math.Max(0, gap)));
                bool changed = false;
                foreach (var item in candidates.OrderBy(x => x.Gap).ThenByDescending(x => Math.Min(x.Lower.GrossAreaM2,x.Upper.GrossAreaM2)))
                {
                    if (!boundaries.Contains(item.Lower) || !boundaries.Contains(item.Upper) ||
                        item.Lower.Condition != BoundaryConditionKind.Unresolved || item.Upper.Condition != BoundaryConditionKind.Unresolved) continue;
                    var plan = BuildExplicitHorizontalContactPlan(item.Lower,item.Upper,gapModel,request.ToleranceModel,out _);
                    if (plan == null) continue;
                    var condition = string.Equals(item.Lower.BuildingId,item.Upper.BuildingId,StringComparison.Ordinal)
                        ? BoundaryConditionKind.AdjacentZone : BoundaryConditionKind.AdjacentBuilding;
                    if (ApplyContactPlan(plan,condition,boundaries,request,ref pairCounter)) changed = true;
                }
                if (!changed) break;
            }
            // Fail closed for positive residual overlap that could not be paired.
            foreach (var pair in EnumerateNearBoundaryPairs(boundaries,gapModel))
            {
                if (!TryOrderExplicitCaps(pair.Item1,pair.Item2,request,gapModel,out var lower,out var upper,out double gap)) continue;
                BuildExplicitHorizontalContactPlan(lower,upper,gapModel,request.ToleranceModel,out bool overlap);
                if (overlap)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error,"BC_EXPLICIT_HORIZONTAL_INTERFACE_UNPAIRED",
                        $"Horizontal ceiling/floor overlap with {upper.ZoneId} remains unpaired (gap {gap * request.ModelToMetres:G6} m). Check contact fragmentation; exterior classification is not admitted.",lower.ZoneId));
            }
        }

        private static IEnumerable<Tuple<MutableBoundary, MutableBoundary>> EnumerateNearBoundaryPairs(
            IReadOnlyList<MutableBoundary> boundaries,
            double gapModel)
        {
            MutableBoundary[] unresolved = boundaries
                .Where(x => x.Condition == BoundaryConditionKind.Unresolved)
                .OrderBy(x => x.Box.Min.X)
                .ThenBy(x => x.Box.Min.Y)
                .ThenBy(x => x.Box.Min.Z)
                .ToArray();
            var active = new List<MutableBoundary>();
            foreach (MutableBoundary current in unresolved)
            {
                double minX = current.Box.Min.X - gapModel;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    if (active[i].Box.Max.X < minX) active.RemoveAt(i);
                }
                foreach (MutableBoundary other in active)
                {
                    if (string.Equals(other.ZoneId, current.ZoneId, StringComparison.Ordinal)) continue;
                    if (other.Box.Max.Y < current.Box.Min.Y - gapModel ||
                        other.Box.Min.Y > current.Box.Max.Y + gapModel ||
                        other.Box.Max.Z < current.Box.Min.Z - gapModel ||
                        other.Box.Min.Z > current.Box.Max.Z + gapModel)
                        continue;
                    yield return Tuple.Create(other, current);
                }
                active.Add(current);
            }
        }

        private static bool IsAutomaticTopBoundary(MutableBoundary boundary, RhinoBuildingCreatorRequest request)
        {
            double zTolerance = Math.Max(request.ToleranceModel * 25.0, 0.003 / request.ModelToMetres);
            return GeometryAlgorithms.IsPlanarHorizontal(boundary.Geometry, request.ToleranceModel, out double z) &&
                   Math.Abs(z - boundary.ZoneTopZ) <= zTolerance;
        }

        private static bool IsAutomaticBottomBoundary(MutableBoundary boundary, RhinoBuildingCreatorRequest request)
        {
            double zTolerance = Math.Max(request.ToleranceModel * 25.0, 0.003 / request.ModelToMetres);
            return GeometryAlgorithms.IsPlanarHorizontal(boundary.Geometry, request.ToleranceModel, out double z) &&
                   Math.Abs(z - boundary.ZoneBottomZ) <= zTolerance;
        }

        private static bool ApplyCandidateSet(
            IReadOnlyList<Tuple<MutableBoundary, MutableBoundary>> candidates,
            BoundaryConditionKind? forcedCondition,
            List<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request,
            double gapModel,
            ref int pairCounter,
            bool requireOppositeNormals,
            bool useAutomaticHorizontalFastPath)
        {
            if (candidates == null || candidates.Count == 0) return false;
            int workers = request.Settings.Parallelism.ResolveGeometryWorkerCount(candidates.Count);
            IReadOnlyList<ContactPlan?> plans = DeterministicParallel.Select(
                candidates,
                (pair, index) => useAutomaticHorizontalFastPath
                    ? BuildAutomaticHorizontalContactPlan(pair.Item1, pair.Item2, gapModel, request.ToleranceModel)
                    : BuildContactPlan(pair.Item1, pair.Item2, gapModel, request.ToleranceModel, requireOppositeNormals),
                workers);
            bool changed = false;
            foreach (ContactPlan plan in plans.Where(x => x != null).Cast<ContactPlan>().OrderByDescending(x => x.Score))
            {
                if (!boundaries.Contains(plan.A) || !boundaries.Contains(plan.B) ||
                    plan.A.Condition != BoundaryConditionKind.Unresolved ||
                    plan.B.Condition != BoundaryConditionKind.Unresolved)
                    continue;
                BoundaryConditionKind condition = forcedCondition ??
                    (string.Equals(plan.A.BuildingId, plan.B.BuildingId, StringComparison.Ordinal)
                     || (string.IsNullOrWhiteSpace(plan.A.BuildingId) && string.IsNullOrWhiteSpace(plan.B.BuildingId))
                        ? BoundaryConditionKind.AdjacentZone
                        : BoundaryConditionKind.AdjacentBuilding);

                if (ApplyContactPlan(plan, condition, boundaries, request, ref pairCounter))
                    changed = true;
            }
            return changed;
        }

        private static bool ApplyContactPlan(
            ContactPlan plan,
            BoundaryConditionKind condition,
            List<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request,
            ref int pairCounter)
        {
            string pairId = "PAIR_" + pairCounter.ToString("00000", CultureInfo.InvariantCulture);
            if (plan.Whole)
            {
                if (plan.ExplicitHorizontal && !HorizontalAreasAgree(plan.A.GrossAreaM2, plan.B.GrossAreaM2, request)) return false;
                Pair(plan.A, plan.B, condition, pairId);
                pairCounter++;
                return true;
            }
            if (plan.ProfileA == null || plan.ProfileB == null) return false;
            IReadOnlyList<BoundaryPiece> piecesA = plan.ExactPiecesA ?? GeometryAlgorithms.SplitByProfile(
                plan.A.Geometry, plan.ProfileA, request.ToleranceModel);
            IReadOnlyList<BoundaryPiece> piecesB = plan.ExactPiecesB ?? GeometryAlgorithms.SplitByProfile(
                plan.B.Geometry, plan.ProfileB, request.ToleranceModel);
            if (!piecesA.Any(x => x.InProfile) || !piecesB.Any(x => x.InProfile)) return false;

            List<MutableBoundary> newA = RebuildPieces(plan.A, piecesA, request);
            List<MutableBoundary> newB = RebuildPieces(plan.B, piecesB, request);
            if (newA.Count == 0 || newB.Count == 0) return false;
            if (plan.ExplicitHorizontal)
            {
                // Commit only a reciprocal, area-conserving split. RebuildPieces may discard
                // small fragments; such a split must not silently remove thermal envelope area.
                if (!HorizontalAreasAgree(plan.A.GrossAreaM2, newA.Sum(x=>x.GrossAreaM2), request) ||
                    !HorizontalAreasAgree(plan.B.GrossAreaM2, newB.Sum(x=>x.GrossAreaM2), request)) return false;
                if (piecesA.Count(x=>x.InProfile)!=1 || piecesB.Count(x=>x.InProfile)!=1 ||
                    newA.Count != piecesA.Count || newB.Count != piecesB.Count) return false;
            }
            MutableBoundary pairedA = plan.ExactPiecesA != null ? newA[0] : newA
                .OrderByDescending(x => GeometryAlgorithms.ProjectedCoverage(
                    x.Geometry, plan.ProfileA, request.ToleranceModel, 9))
                .First();
            MutableBoundary pairedB = plan.ExactPiecesB != null ? newB[0] : newB
                .OrderByDescending(x => GeometryAlgorithms.ProjectedCoverage(
                    x.Geometry, plan.ProfileB, request.ToleranceModel, 9))
                .First();
            if (plan.ExplicitHorizontal &&
                (!HorizontalAreasAgree(pairedA.GrossAreaM2, pairedB.GrossAreaM2, request) ||
                 !HorizontalAreasAgree(pairedA.GrossAreaM2, GeometryAlgorithms.SafeArea(plan.ProfileA) * request.ModelToMetres * request.ModelToMetres, request) ||
                 !HorizontalAreasAgree(pairedB.GrossAreaM2, GeometryAlgorithms.SafeArea(plan.ProfileB) * request.ModelToMetres * request.ModelToMetres, request))) return false;
            boundaries.Remove(plan.A);
            boundaries.Remove(plan.B);
            boundaries.AddRange(newA);
            boundaries.AddRange(newB);
            Pair(pairedA, pairedB, condition, pairId);
            pairCounter++;
            return true;
        }


        private static bool HorizontalAreasAgree(double a, double b, RhinoBuildingCreatorRequest request)
        {
            double toleranceM = request.ModelToMetres * request.ToleranceModel;
            return Math.Abs(a - b) <= Math.Max(4 * toleranceM * toleranceM, Math.Max(a,b) * 1.0e-6);
        }

        private static ContactPlan? BuildAutomaticHorizontalContactPlan(
            MutableBoundary a,
            MutableBoundary b,
            double gapModel,
            double tolerance)
        {
            // Automatic storey interfaces are guaranteed horizontal by the caller.
            // The generic path sampled each face twice with CoincidenceFraction and
            // only then computed an exact planar overlap. For automatic storey caps
            // the planar overlap itself is authoritative, so compute it once and use
            // its area to distinguish whole from partial stepped interfaces.
            double areaA = GeometryAlgorithms.SafeArea(a.Geometry);
            double areaB = GeometryAlgorithms.SafeArea(b.Geometry);
            if (areaA <= tolerance * tolerance || areaB <= tolerance * tolerance) return null;

            if (!GeometryAlgorithms.TryPlanarContactProfile(
                    a.Geometry, b.Geometry, gapModel, tolerance,
                    out Brep? pa, out Brep? pb, requireOppositeNormals: false))
                return null;
            if (pa == null || pb == null) return null;

            double overlap = Math.Min(GeometryAlgorithms.SafeArea(pa), GeometryAlgorithms.SafeArea(pb));
            double minArea = Math.Min(areaA, areaB);
            double maxArea = Math.Max(areaA, areaB);
            double fractionOfSmaller = overlap / Math.Max(1.0e-12, minArea);
            double fractionOfLarger = overlap / Math.Max(1.0e-12, maxArea);
            if (fractionOfSmaller < 0.02) return null;

            bool sameArea = Math.Abs(areaA - areaB) <= Math.Max(tolerance * tolerance * 25.0, maxArea * 1.0e-6);
            if (sameArea && fractionOfSmaller >= 0.999999 && fractionOfLarger >= 0.999999)
                return new ContactPlan { A = a, B = b, Whole = true, Score = fractionOfSmaller };

            return new ContactPlan
            {
                A = a,
                B = b,
                Whole = false,
                ProfileA = pa,
                ProfileB = pb,
                Score = fractionOfSmaller
            };
        }

        private static ContactPlan? BuildContactPlan(
            MutableBoundary a,
            MutableBoundary b,
            double gapModel,
            double tolerance,
            bool requireOppositeNormals)
        {
            // Phase 6.13 planar adjacency fast path: for planar-planar candidates the
            // exact plane/profile overlap is authoritative. Avoid the two sampled
            // CoincidenceFraction/ClosestPoint passes entirely.
            if (GeometryAlgorithms.IsPlanarSurface(a.Geometry, tolerance) &&
                GeometryAlgorithms.IsPlanarSurface(b.Geometry, tolerance))
            {
                double areaA = GeometryAlgorithms.SafeArea(a.Geometry);
                double areaB = GeometryAlgorithms.SafeArea(b.Geometry);
                if (areaA <= tolerance * tolerance || areaB <= tolerance * tolerance) return null;
                if (!GeometryAlgorithms.TryPlanarContactProfile(
                        a.Geometry, b.Geometry, gapModel, tolerance,
                        out Brep? planarA, out Brep? planarB, requireOppositeNormals) ||
                    planarA == null || planarB == null)
                    return null;

                double planarOverlap = Math.Min(GeometryAlgorithms.SafeArea(planarA), GeometryAlgorithms.SafeArea(planarB));
                double minArea = Math.Min(areaA, areaB);
                double maxArea = Math.Max(areaA, areaB);
                double fractionSmall = planarOverlap / Math.Max(1.0e-12, minArea);
                double fractionLarge = planarOverlap / Math.Max(1.0e-12, maxArea);
                if (fractionSmall < 0.02) return null;
                bool sameArea = Math.Abs(areaA - areaB) <= Math.Max(tolerance * tolerance * 25.0, maxArea * 1.0e-6);
                if (sameArea && fractionSmall >= 0.999999 && fractionLarge >= 0.999999)
                    return new ContactPlan { A = a, B = b, Whole = true, Score = fractionSmall };
                return new ContactPlan
                {
                    A = a, B = b, Whole = false,
                    ProfileA = planarA, ProfileB = planarB, Score = fractionSmall
                };
            }

            double ca = GeometryAlgorithms.CoincidenceFraction(a.Geometry, b.Geometry, gapModel, requireOppositeNormals);
            double cb = GeometryAlgorithms.CoincidenceFraction(b.Geometry, a.Geometry, gapModel, requireOppositeNormals);
            double wholeScore = Math.Min(ca, cb);
            if (wholeScore >= 0.82)
                return new ContactPlan { A = a, B = b, Whole = true, Score = wholeScore };
            Brep? pa;
            Brep? pb;
            if (!GeometryAlgorithms.TryPlanarContactProfile(a.Geometry, b.Geometry, gapModel, tolerance, out pa, out pb, requireOppositeNormals))
                return null;
            double overlap = Math.Min(GeometryAlgorithms.SafeArea(pa), GeometryAlgorithms.SafeArea(pb));
            double fraction = overlap / Math.Max(1.0e-12, Math.Min(GeometryAlgorithms.SafeArea(a.Geometry), GeometryAlgorithms.SafeArea(b.Geometry)));
            if (fraction < 0.02) return null;
            return new ContactPlan { A = a, B = b, Whole = false, ProfileA = pa, ProfileB = pb, Score = fraction };
        }

        private static List<MutableBoundary> RebuildPieces(
            MutableBoundary source,
            IReadOnlyList<BoundaryPiece> pieces,
            RhinoBuildingCreatorRequest request)
        {
            var result = new List<MutableBoundary>();
            foreach (BoundaryPiece piece in pieces)
            {
                Brep geometry = GeometryAlgorithms.OrientSurfaceToReference(
                    piece.Geometry,
                    source.OutwardReferenceNormal.IsValid
                        ? source.OutwardReferenceNormal
                        : source.Profile.MeanNormal,
                    request.ToleranceModel);
                double outwardConfidence = source.OutwardOrientationConfidence;
                Brep? ownerZoneGeometry = source.OwnerZoneGeometry;
                double capTolerance = Math.Max(request.ToleranceModel * 25.0, 0.003 / request.ModelToMetres);
                if (source.ZoneAutomatic && GeometryAlgorithms.IsPlanarHorizontal(geometry, request.ToleranceModel, out double capZ))
                {
                    // A split fragment of an automatic storey cap has an exact
                    // topological direction. Rhino face splitting can reverse an
                    // individual residual trim, which previously turned exposed
                    // podium/terrace roofs into Floors. Preserve the storey-cap
                    // direction instead of re-inferring it from a sampled solid probe.
                    if (Math.Abs(capZ - source.ZoneTopZ) <= capTolerance)
                    {
                        geometry = GeometryAlgorithms.OrientSurfaceToReference(geometry, Vector3d.ZAxis, request.ToleranceModel);
                        outwardConfidence = 1.0;
                    }
                    else if (Math.Abs(capZ - source.ZoneBottomZ) <= capTolerance)
                    {
                        geometry = GeometryAlgorithms.OrientSurfaceToReference(geometry, -Vector3d.ZAxis, request.ToleranceModel);
                        outwardConfidence = 1.0;
                    }
                    else if (ownerZoneGeometry is not null)
                    {
                        geometry = GeometryAlgorithms.OrientSurfaceOutwardFromSolid(
                            geometry, ownerZoneGeometry,
                            Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres),
                            request.ToleranceModel, out outwardConfidence);
                    }
                }
                else if (ownerZoneGeometry is not null)
                {
                    geometry = GeometryAlgorithms.OrientSurfaceOutwardFromSolid(
                        geometry,
                        ownerZoneGeometry,
                        Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres),
                        request.ToleranceModel,
                        out outwardConfidence);
                }
                Vector3d outwardNormal = GeometryAlgorithms.MeanFaceNormal(geometry.Faces[0], request.ToleranceModel);
                double areaM2 = GeometryAlgorithms.SafeArea(geometry) * request.ModelToMetres * request.ModelToMetres;
                if (areaM2 < request.Settings.MinimumSurfaceAreaM2) continue;
                OrientationProfile profile = GeometryAlgorithms.AnalyzeOrientation(
                    geometry,
                    request.Settings.NorthAngleDegrees,
                    request.Settings.ComputationalBandCount,
                    request.ToleranceModel,
                    request.Settings.MinimumWallTiltDegrees,
                    ownerZoneGeometry,
                    Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres));
                result.Add(new MutableBoundary
                {
                    ZoneId = source.ZoneId,
                    BuildingId = source.BuildingId,
                    StoreyId = source.StoreyId,
                    Geometry = geometry,
                    Box = geometry.GetBoundingBox(true),
                    Role = profile.Role,
                    Condition = BoundaryConditionKind.Unresolved,
                    Profile = profile,
                    GrossAreaM2 = areaM2,
                    SourceFaceIndex = source.SourceFaceIndex,
                    ZoneLevelIndex = source.ZoneLevelIndex,
                    ZoneAutomatic = source.ZoneAutomatic,
                    ZoneBottomZ = source.ZoneBottomZ,
                    ZoneTopZ = source.ZoneTopZ,
                    OutwardReferenceNormal = outwardNormal,
                    OutwardOrientationConfidence = outwardConfidence,
                    OwnerZoneGeometry = source.OwnerZoneGeometry
                });
            }
            return result;
        }

        private static void Pair(
            MutableBoundary a,
            MutableBoundary b,
            BoundaryConditionKind condition,
            string pairId)
        {
            a.Condition = condition;
            b.Condition = condition;
            a.PairId = pairId;
            b.PairId = pairId;
            a.AdjacentZoneId = b.ZoneId;
            b.AdjacentZoneId = a.ZoneId;
            if (condition == BoundaryConditionKind.AdjacentBuilding)
            {
                a.AdjacentBuildingId = b.BuildingId;
                b.AdjacentBuildingId = a.BuildingId;
            }
        }

        private static void RepairPairedNormals(
            IReadOnlyList<MutableBoundary> boundaries,
            IReadOnlyList<MutableZone> zones,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            var zoneById = zones
                .Where(x => !string.IsNullOrWhiteSpace(x.Id) && x.Geometry != null)
                .GroupBy(x => x.Id)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);

            foreach (IGrouping<string, MutableBoundary> pair in boundaries
                .Where(x => !string.IsNullOrWhiteSpace(x.PairId))
                .GroupBy(x => x.PairId))
            {
                MutableBoundary[] sides = pair.ToArray();
                if (sides.Length != 2) continue;

                bool changed = false;
                foreach (MutableBoundary side in sides)
                {
                    if (!zoneById.TryGetValue(side.ZoneId, out MutableZone? owner) || owner is null) continue;
                    changed |= RefreshOutwardOrientation(side, owner.Geometry, request);
                }

                // Automatic floor-to-floor interfaces have an exact topological
                // direction even when Rhino returns weak probe evidence on a
                // trimmed cap. Use the storey order only as a deterministic
                // fallback; do not rotate one arbitrary side relative to the other.
                if (!PairNormalsValid(sides[0], sides[1], request) &&
                    sides[0].ZoneAutomatic && sides[1].ZoneAutomatic &&
                    sides[0].ZoneLevelIndex != sides[1].ZoneLevelIndex &&
                    GeometryAlgorithms.IsPlanarHorizontal(sides[0].Geometry, request.ToleranceModel, out _) &&
                    GeometryAlgorithms.IsPlanarHorizontal(sides[1].Geometry, request.ToleranceModel, out _))
                {
                    MutableBoundary lowerTop = sides[0].ZoneLevelIndex < sides[1].ZoneLevelIndex
                        ? sides[0] : sides[1];
                    MutableBoundary upperBottom = ReferenceEquals(lowerTop, sides[0])
                        ? sides[1] : sides[0];
                    RefreshBoundaryGeometry(
                        lowerTop,
                        GeometryAlgorithms.OrientSurfaceToReference(lowerTop.Geometry, Vector3d.ZAxis, request.ToleranceModel),
                        request,
                        Vector3d.ZAxis,
                        1.0);
                    RefreshBoundaryGeometry(
                        upperBottom,
                        GeometryAlgorithms.OrientSurfaceToReference(upperBottom.Geometry, -Vector3d.ZAxis, request.ToleranceModel),
                        request,
                        -Vector3d.ZAxis,
                        1.0);
                    changed = true;
                }

                if (changed && PairNormalsValid(sides[0], sides[1], request))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Info,
                        "BC_PAIR_NORMALS_REPAIRED",
                        $"{pair.Key}: both sides were re-oriented from their owning closed zone solids.",
                        pair.Key));
                }
            }
        }

        private static bool RefreshOutwardOrientation(
            MutableBoundary boundary,
            Brep ownerZone,
            RhinoBuildingCreatorRequest request)
        {
            Vector3d before = boundary.OutwardReferenceNormal;
            double beforeConfidence = boundary.OutwardOrientationConfidence;
            double probe = Math.Max(
                request.ToleranceModel * 30.0,
                0.005 / request.ModelToMetres);
            double confidence;
            Brep oriented = GeometryAlgorithms.OrientSurfaceOutwardFromSolid(
                boundary.Geometry,
                ownerZone,
                probe,
                request.ToleranceModel,
                out confidence);
            Vector3d outward = GeometryAlgorithms.MeanFaceNormal(oriented.Faces[0], request.ToleranceModel);
            RefreshBoundaryGeometry(boundary, oriented, request, outward, confidence);
            Vector3d a = before;
            Vector3d b = outward;
            if (!a.Unitize() || !b.Unitize()) return confidence > beforeConfidence + 1.0e-9;
            return Vector3d.Multiply(a, b) < 0.999 || confidence > beforeConfidence + 1.0e-9;
        }

        private static bool PairNormalsValid(
            MutableBoundary a,
            MutableBoundary b,
            RhinoBuildingCreatorRequest request)
        {
            // Storey topology is stronger evidence than a sampled normal on a
            // Boolean cap and avoids persistent false errors on cylinders/domes.
            if (a.ZoneAutomatic && b.ZoneAutomatic &&
                a.ZoneLevelIndex != b.ZoneLevelIndex &&
                GeometryAlgorithms.IsPlanarHorizontal(a.Geometry, request.ToleranceModel, out _) &&
                GeometryAlgorithms.IsPlanarHorizontal(b.Geometry, request.ToleranceModel, out _))
                return true;

            Vector3d na = a.OutwardReferenceNormal;
            Vector3d nb = b.OutwardReferenceNormal;
            bool haveA = na.Unitize();
            bool haveB = nb.Unitize();
            if (haveA && haveB && Vector3d.Multiply(na, nb) <= -0.25)
                return true;

            double distance = Math.Max(
                request.Settings.MaximumAdjacencyGapM / request.ModelToMetres,
                request.ToleranceModel * 25.0);
            double localOpposition = GeometryAlgorithms.OpposingNormalFraction(
                a.Geometry, b.Geometry, distance, 5);
            if (localOpposition >= 0.35) return true;

            // Report a hard orientation defect only when both owner-solid probes
            // gave reliable but contradictory evidence. If the trim is too small
            // or singular to probe, the contact geometry remains authoritative.
            if (a.OutwardOrientationConfidence < 0.50 ||
                b.OutwardOrientationConfidence < 0.50)
                return true;

            return false;
        }

        private static void RefreshBoundaryGeometry(
            MutableBoundary boundary,
            Brep geometry,
            RhinoBuildingCreatorRequest request,
            Vector3d outwardReference,
            double outwardConfidence)
        {
            boundary.Geometry = geometry;
            boundary.Box = geometry.GetBoundingBox(true);
            boundary.GrossAreaM2 = GeometryAlgorithms.SafeArea(geometry) *
                request.ModelToMetres * request.ModelToMetres;
            boundary.Profile = GeometryAlgorithms.AnalyzeOrientation(
                geometry,
                request.Settings.NorthAngleDegrees,
                request.Settings.ComputationalBandCount,
                request.ToleranceModel,
                request.Settings.MinimumWallTiltDegrees,
                boundary.OwnerZoneGeometry,
                Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres));
            boundary.Role = boundary.Profile.Role;
            boundary.OutwardReferenceNormal = outwardReference;
            boundary.OutwardOrientationConfidence = outwardConfidence;
        }

        // An air-volume model has no reciprocal cap over the footprint of an
        // internal wall. Infer only the finite strip backed by TWO actual cap
        // contacts and a reciprocal planar wall pair on the other storey.
        // Never create artificial zone faces, PairIds, or exterior area.
        private static void ResolveExplicitConstructionJunctions(
            List<MutableBoundary> boundaries, IReadOnlyList<MutableBuilding> buildings,
            RhinoBuildingCreatorRequest request, List<ValidationMessage> validation)
        {
            double tol=request.ToleranceModel;
            double eps=Math.Max(tol*2.0,1e-9);
            double gap=request.Settings.MaximumAdjacencyGapM/request.ModelToMetres;
            if (gap<=eps) return;
            var pairs=boundaries.Where(b=>b.Condition==BoundaryConditionKind.AdjacentZone && !string.IsNullOrEmpty(b.PairId))
                .GroupBy(b=>b.PairId).Select(g=>g.ToArray()).Where(p=>p.Length==2 &&
                    p[0].ZoneId==p[1].AdjacentZoneId && p[1].ZoneId==p[0].AdjacentZoneId).ToArray();
            var wallPairs=pairs.Where(p=>p.All(b=>b.Geometry.Faces.Count==1 && b.Geometry.Faces[0].IsPlanar(tol) &&
                Math.Abs(b.OutwardReferenceNormal.Z)<1e-5)).ToArray();
            var wallsByZone=wallPairs.SelectMany(p=>p.Select(b=>(b.ZoneId,p))).ToLookup(x=>x.ZoneId,x=>x.p,StringComparer.Ordinal);
            var capsByOwner=pairs.SelectMany(p=>new[]{(Own:p[0],Other:p[1]),(Own:p[1],Other:p[0])})
                .Where(p=>HorizontalCapSign(p.Own,request)!=0 && HorizontalCapSign(p.Other,request)==-HorizontalCapSign(p.Own,request))
                .ToLookup(p=>p.Own.ZoneId,StringComparer.Ordinal);
            var hosts=buildings.ToDictionary(b=>b.Id,StringComparer.Ordinal);
            // Snapshot residuals; each residual is partitioned transactionally in memory.
            foreach (var source in boundaries.Where(b=>!b.ZoneAutomatic && b.Condition==BoundaryConditionKind.Unresolved).ToArray())
            {
                int sign=HorizontalCapSign(source,request);
                if(sign==0 || GeometryAlgorithms.IsBelowGround(source.Geometry,request.GroundElevationModel,tol)) continue;
                var contacts=capsByOwner[source.ZoneId].Where(p=>Math.Abs(p.Own.Box.Center.Z-source.Box.Center.Z)<=eps &&
                    p.Other.BuildingId==source.BuildingId && HorizontalCapSign(p.Own,request)==sign).ToArray();
                if(contacts.Length<2) continue;
                var byOther=contacts.ToLookup(p=>p.Other.ZoneId,StringComparer.Ordinal);
                var candidates=contacts.SelectMany(p=>wallsByZone[p.Other.ZoneId]).Distinct().ToArray();
                if(candidates.Length==0 || !TryConvexHorizontalTrim(source,tol,out var sourcePoly)) continue;
                var remaining=new List<List<HorizontalContactMath.Point>>{sourcePoly};
                var covered=new List<List<HorizontalContactMath.Point>>();
                foreach(var walls in candidates)
                {
                    if(walls[0].BuildingId!=source.BuildingId || walls[1].BuildingId!=source.BuildingId ||
                       Vector3d.Multiply(walls[0].OutwardReferenceNormal,walls[1].OutwardReferenceNormal)>-0.999) continue;
                    foreach(var left in byOther[walls[0].ZoneId])
                    foreach(var right in byOther[walls[1].ZoneId])
                    {
                        double z=left.Other.Box.Center.Z;
                        if(Math.Abs(z-right.Other.Box.Center.Z)>eps || sign*(z-source.Box.Center.Z)<-eps ||
                           Math.Abs(z-source.Box.Center.Z)>gap+eps) continue;
                        foreach(var a in JunctionContactEdges(walls[0],left.Other,z,tol,eps))
                        foreach(var b in JunctionContactEdges(walls[1],right.Other,z,tol,eps))
                        {
                            if(!HorizontalContactMath.TryParallelSpan(a.A,a.B,b.A,b.B,eps,eps,gap+eps,out var strip)) continue;
                            // Both zone outward normals must face the strip, not away from it.
                            double dx=strip[3].X-strip[0].X,dy=strip[3].Y-strip[0].Y;
                            if(dx*walls[0].OutwardReferenceNormal.X+dy*walls[0].OutwardReferenceNormal.Y<=eps ||
                               dx*walls[1].OutwardReferenceNormal.X+dy*walls[1].OutwardReferenceNormal.Y>=-eps) continue;
                            if(!HorizontalContactMath.TryConvex(strip,eps*1e-4,out var mask)) continue;
                            var next=new List<List<HorizontalContactMath.Point>>();
                            foreach(var fragment in remaining)
                            {
                                var intersection=HorizontalContactMath.Partition(fragment,mask,eps*1e-4,out var rest);
                                if(intersection.Count<3 || Math.Abs(HorizontalContactMath.SignedArea(intersection))*request.ModelToMetres*request.ModelToMetres<request.Settings.MinimumSurfaceAreaM2)
                                {next.Add(fragment);continue;}
                                // When an envelope exists, do not infer across known outdoor space.
                                if(hosts.TryGetValue(source.BuildingId,out var host) && !JunctionInsideEnvelope(intersection,source.Box.Center.Z,z,host.Geometry,tol))
                                {next.Add(fragment);continue;}
                                covered.Add(intersection); next.AddRange(rest);
                            }
                            remaining=next;
                        }
                    }
                }
                if(covered.Count==0) continue;
                var all=covered.Concat(remaining).ToArray();
                var pieces=MakeHorizontalPieces(source,all[0],all.Skip(1).ToList(),tol);
                var rebuilt=pieces==null?null:RebuildPieces(source,pieces,request);
                if(rebuilt==null || rebuilt.Count!=all.Length || !HorizontalAreasAgree(source.GrossAreaM2,rebuilt.Sum(b=>b.GrossAreaM2),request))
                {
                    validation.Add(new ValidationMessage(ValidationSeverity.Error,"BC_EXPLICIT_JUNCTION_PARTITION_FAILED",
                        "A supported internal construction strip could not be conservatively partitioned; no approximation committed.",source.ZoneId));
                    continue;
                }
                for(int i=0;i<covered.Count;i++) rebuilt[i].Condition=BoundaryConditionKind.InteriorUnmodelledSpace;
                boundaries.Remove(source);boundaries.AddRange(rebuilt);
                validation.Add(new ValidationMessage(ValidationSeverity.Warning,"BC_EXPLICIT_JUNCTION_ADIABATIC_APPROXIMATION",
                    $"{rebuilt.Take(covered.Count).Sum(b=>b.GrossAreaM2):G6} m² inferred internal wall/slab junction from reciprocal wall and cap contacts. Uses existing InteriorUnmodelledSpace adiabatic approximation (no reciprocal cap or junction heat transfer); verify construction gaps, not outdoor slots. No synthetic adjacent-zone area.",source.ZoneId));
            }
        }

        private static IEnumerable<(HorizontalContactMath.Point A,HorizontalContactMath.Point B)> JunctionContactEdges(
            MutableBoundary wall,MutableBoundary cap,double z,double tol,double eps)
        {
            if(!TryConvexHorizontalTrim(cap,tol,out var poly)) yield break;
            foreach(var edge in wall.Geometry.Edges)
            {
                if(!edge.IsLinear(Math.Max(tol*1e-4,1e-10))) continue;
                var a=edge.PointAtStart;var b=edge.PointAtEnd;
                if(Math.Abs(a.Z-z)>eps || Math.Abs(b.Z-z)>eps) continue;
                var pa=new HorizontalContactMath.Point(a.X,a.Y);var pb=new HorizontalContactMath.Point(b.X,b.Y);
                for(int i=0;i<poly.Count;i++)
                {
                    if(HorizontalContactMath.TryParallelSpan(pa,pb,poly[i],poly[(i+1)%poly.Count],eps,0,eps,out var common))
                        yield return (common[0],common[1]);
                }
            }
        }

        private static bool JunctionInsideEnvelope(IReadOnlyList<HorizontalContactMath.Point> polygon,
            double z0,double z1,Brep host,double tol)
        {
            if(!host.IsSolid) return false;
            double x=polygon.Average(p=>p.X),y=polygon.Average(p=>p.Y);
            // Inset vertex probes and centroid at both cap planes and midpoint.
            // This is an exposure veto, not an exact solid-coverage certificate.
            foreach(var p in polygon.Select(p=>new HorizontalContactMath.Point((p.X+x)/2,(p.Y+y)/2))
                .Concat(new[]{new HorizontalContactMath.Point(x,y)}))
                foreach(double z in new[]{z0,(z0+z1)/2,z1})
                    if(!host.IsPointInside(new Point3d(p.X,p.Y,z),tol,true)) return false;
            return true;
        }

        private static void ClassifyUnpairedBoundaries(
            List<MutableBoundary> boundaries,
            IReadOnlyList<MutableBuilding> buildings,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            double shellTolerance = Math.Max(request.ToleranceModel * 25.0, 0.005 / request.ModelToMetres);
            var buildingById = buildings
                .Where(x => !string.IsNullOrWhiteSpace(x.Id))
                .GroupBy(x => x.Id)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            foreach (MutableBoundary boundary in boundaries.Where(x => x.Condition == BoundaryConditionKind.Unresolved))
            {
                if (GeometryAlgorithms.IsBelowGround(boundary.Geometry, request.GroundElevationModel, request.ToleranceModel))
                {
                    boundary.Condition = BoundaryConditionKind.Ground;
                    continue;
                }
                if (string.IsNullOrWhiteSpace(boundary.BuildingId))
                {
                    boundary.Condition = BoundaryConditionKind.Outdoors;
                    continue;
                }
                if (!buildingById.TryGetValue(boundary.BuildingId, out MutableBuilding? host) || host is null)
                {
                    boundary.Condition = BoundaryConditionKind.Unresolved;
                    continue;
                }

                // AdjacentBuilding is never assigned from a one-sided shell coincidence score.
                // A building-to-building interface is valid only when ResolveZoneAdjacency created
                // an exact reciprocal contact profile, split both owner boundaries as required,
                // and assigned a common PairId.  The former whole-building CoincidenceFraction
                // fallback could reclassify exposed residual strips at T-junctions as adiabatic
                // AdjacentBuilding surfaces after the true contact patch had already been split off.
                // Unpaired residuals therefore continue through ordinary exterior/interior
                // classification below.

                bool horizontal = GeometryAlgorithms.IsPlanarHorizontal(
                    boundary.Geometry, request.ToleranceModel, out _);
                // Automatic zone boundaries are intersections of the original
                // building solid with horizontal storey bands. Once zone adjacency
                // has been resolved, an unpaired side is external unless it is an
                // artificial horizontal cut through still-existing building volume.
                // For horizontal stepped roofs/terraces use a direct solid exposure
                // probe. This fixes the former lower-roof misclassification on tower
                // + podium geometries and is much cheaper than sampled coincidence.
                if (boundary.ZoneAutomatic)
                {
                    if (!horizontal)
                    {
                        boundary.Condition = BoundaryConditionKind.Outdoors;
                        continue;
                    }
                    if (GeometryAlgorithms.IsExteriorBoundaryOfSolid(
                            boundary.Geometry,
                            host.Geometry,
                            boundary.OutwardReferenceNormal,
                            Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres),
                            request.ToleranceModel,
                            out _))
                    {
                        boundary.Condition = BoundaryConditionKind.Outdoors;
                        continue;
                    }
                }

                double shell = GeometryAlgorithms.CoincidenceFraction(
                    boundary.Geometry, host.Geometry, shellTolerance, false);
                double threshold = boundary.ZoneAutomatic ? 0.30 : 0.65;
                boundary.Condition = shell >= threshold
                    ? BoundaryConditionKind.Outdoors
                    : BoundaryConditionKind.InteriorUnmodelledSpace;
            }

            foreach (MutableBoundary boundary in boundaries.Where(x => x.Condition == BoundaryConditionKind.Unresolved))
            {
                validation.Add(new ValidationMessage(
                    ValidationSeverity.Error, "BC_BOUNDARY_UNRESOLVED",
                    "A zone boundary could not be classified.", boundary.ZoneId));
            }
        }

        private static void EnforceAutomaticCapOrientation(
            IReadOnlyList<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request)
        {
            // Automatic storey slicing gives horizontal cap topology stronger than any
            // sampled Brep normal. Re-assert it after all adjacency/splitting operations,
            // because Rhino can reverse residual trims during Split/Boolean operations.
            // This is the canonical rule requested by the public contract:
            // upward exterior cap = roof; downward cap = floor/soffit.
            foreach (MutableBoundary boundary in boundaries.Where(x => !x.ZoneAutomatic))
            {
                int sign = HorizontalCapSign(boundary, request);
                if (sign == 0) continue;
                Vector3d outward = sign > 0 ? Vector3d.ZAxis : -Vector3d.ZAxis;
                Brep oriented = GeometryAlgorithms.OrientSurfaceToReference(boundary.Geometry, outward, request.ToleranceModel);
                RefreshBoundaryGeometry(boundary, oriented, request, outward, 1.0);
            }
            foreach (MutableBoundary boundary in boundaries.Where(x => x.ZoneAutomatic))
            {
                if (!GeometryAlgorithms.IsPlanarHorizontal(boundary.Geometry, request.ToleranceModel, out _))
                    continue;

                if (IsAutomaticTopBoundary(boundary, request))
                {
                    Brep oriented = GeometryAlgorithms.OrientSurfaceToReference(boundary.Geometry, Vector3d.ZAxis, request.ToleranceModel);
                    RefreshBoundaryGeometry(boundary, oriented, request, Vector3d.ZAxis, 1.0);
                }
                else if (IsAutomaticBottomBoundary(boundary, request))
                {
                    Brep oriented = GeometryAlgorithms.OrientSurfaceToReference(boundary.Geometry, -Vector3d.ZAxis, request.ToleranceModel);
                    RefreshBoundaryGeometry(boundary, oriented, request, -Vector3d.ZAxis, 1.0);
                }
            }
        }

        private static void NormalizeBoundaryConditions(List<MutableBoundary> boundaries)
        {
            foreach (MutableBoundary boundary in boundaries)
            {
                boundary.ThermalTreatment = boundary.Condition switch
                {
                    BoundaryConditionKind.Outdoors => ThermalBoundaryTreatment.External,
                    BoundaryConditionKind.Ground => ThermalBoundaryTreatment.GroundCoupled,
                    BoundaryConditionKind.AdjacentZone => ThermalBoundaryTreatment.Adiabatic,
                    BoundaryConditionKind.AdjacentBuilding => ThermalBoundaryTreatment.Adiabatic,
                    BoundaryConditionKind.InteriorUnmodelledSpace => ThermalBoundaryTreatment.Adiabatic,
                    _ => ThermalBoundaryTreatment.Unresolved
                };

                // Role is a geometric property of the zone-owned side. The former
                // |nz| >= 0.707 rule treated roofs steeper than 45° as walls. Use the
                // integrated surface role instead; only the semantic distinction
                // Roof/Ceiling depends on the final boundary condition.
                if (boundary.Profile.Role == BoundaryRole.Floor)
                {
                    boundary.Role = BoundaryRole.Floor;
                }
                else if (boundary.Profile.Role == BoundaryRole.Roof)
                {
                    boundary.Role = boundary.Condition == BoundaryConditionKind.Outdoors
                        ? BoundaryRole.Roof
                        : BoundaryRole.Ceiling;
                }
                else if (boundary.Profile.Role == BoundaryRole.Wall)
                {
                    boundary.Role = BoundaryRole.Wall;
                }
                else
                {
                    boundary.Role = boundary.Profile.Role;
                }
            }
        }

        private static void AuditBoundaryTopology(
            IReadOnlyList<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            foreach (MutableBoundary boundary in boundaries)
            {
                double nz = boundary.Profile.MeanNormal.Z;
                int explicitCap = boundary.ZoneAutomatic ? 0 : HorizontalCapSign(boundary, request);
                if (explicitCap != 0 && (nz * explicitCap < 0.99 ||
                    (explicitCap < 0 && boundary.Role != BoundaryRole.Floor) ||
                    (explicitCap > 0 && boundary.Role != (boundary.Condition == BoundaryConditionKind.Outdoors ? BoundaryRole.Roof : BoundaryRole.Ceiling))))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_EXPLICIT_HORIZONTAL_ORIENTATION_INVALID",
                        "A closed-zone horizontal cap has inconsistent outward orientation or thermal role.", boundary.ZoneId));
                if (boundary.Profile.Role == BoundaryRole.Floor && boundary.Role != BoundaryRole.Floor)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ROLE_NORMAL_INCONSISTENT",
                        "A lower zone boundary is not classified as Floor.",
                        boundary.ZoneId));
                }
                if (boundary.Profile.Role == BoundaryRole.Roof &&
                    boundary.Role != BoundaryRole.Roof &&
                    boundary.Role != BoundaryRole.Ceiling)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ROLE_NORMAL_INCONSISTENT",
                        "An upper zone boundary is neither Roof nor Ceiling.",
                        boundary.ZoneId));
                }
                if (boundary.Condition == BoundaryConditionKind.Ground &&
                    nz > BoundaryRoleRules.WallNormalZToleranceFromMinimumTiltDegrees(request.Settings.MinimumWallTiltDegrees))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning,
                        "BC_GROUND_UPWARD_SIDE",
                        "A Ground boundary faces upward. Verify that this is a buried ceiling rather than a reversed floor side.",
                        boundary.ZoneId));
                }
            }

            foreach (MutableBoundary boundary in boundaries.Where(x => x.Condition == BoundaryConditionKind.AdjacentBuilding))
            {
                if (string.IsNullOrWhiteSpace(boundary.PairId))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ADJACENT_BUILDING_UNPAIRED",
                        "AdjacentBuilding is valid only for an exact reciprocal paired contact; this boundary has no PairId.",
                        boundary.ZoneId));
                }
                if (string.IsNullOrWhiteSpace(boundary.AdjacentBuildingId) ||
                    string.Equals(boundary.AdjacentBuildingId, boundary.BuildingId, StringComparison.Ordinal))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ADJACENT_BUILDING_OWNER_INVALID",
                        "AdjacentBuilding must reference a different owning building.",
                        boundary.ZoneId));
                }
            }

            double adjacencyAuditGap = Math.Max(
                request.Settings.MaximumAdjacencyGapM / request.ModelToMetres,
                request.ToleranceModel * 20.0);
            foreach (IGrouping<string, MutableBoundary> buildingPair in boundaries
                .Where(x => x.Condition == BoundaryConditionKind.AdjacentBuilding && !string.IsNullOrWhiteSpace(x.PairId))
                .GroupBy(x => x.PairId))
            {
                MutableBoundary[] sides = buildingPair.ToArray();
                if (sides.Length != 2) continue;
                bool reciprocal =
                    !string.Equals(sides[0].BuildingId, sides[1].BuildingId, StringComparison.Ordinal) &&
                    string.Equals(sides[0].AdjacentBuildingId, sides[1].BuildingId, StringComparison.Ordinal) &&
                    string.Equals(sides[1].AdjacentBuildingId, sides[0].BuildingId, StringComparison.Ordinal);
                if (!reciprocal)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ADJACENT_BUILDING_RECIPROCITY",
                        $"{buildingPair.Key} does not carry reciprocal building ownership.",
                        buildingPair.Key));
                }
                double maxArea = Math.Max(sides[0].GrossAreaM2, sides[1].GrossAreaM2);
                double relativeArea = maxArea <= 1.0e-12 ? 0.0 : Math.Abs(sides[0].GrossAreaM2 - sides[1].GrossAreaM2) / maxArea;
                if (relativeArea > 0.01)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ADJACENT_BUILDING_AREA_MISMATCH",
                        $"{buildingPair.Key} reciprocal contact areas differ by {relativeArea:P2}.",
                        buildingPair.Key));
                }
                ContactPlan? contact = TryOrderExplicitCaps(sides[0], sides[1], request, adjacencyAuditGap, out var lower, out var upper, out _)
                    ? BuildExplicitHorizontalContactPlan(lower, upper, adjacencyAuditGap, request.ToleranceModel, out _)
                    : BuildContactPlan(sides[0], sides[1], adjacencyAuditGap, request.ToleranceModel, requireOppositeNormals: true);
                if (contact is null || !contact.Whole)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ADJACENT_BUILDING_PROFILE_MISMATCH",
                        $"{buildingPair.Key} paired sides do not resolve as one complete reciprocal contact profile.",
                        buildingPair.Key));
                }
            }

            foreach (IGrouping<string, MutableBoundary> pair in boundaries
                .Where(x => !string.IsNullOrWhiteSpace(x.PairId))
                .GroupBy(x => x.PairId))
            {
                MutableBoundary[] sides = pair.ToArray();
                if (sides.Length != 2) continue;
                if (!PairNormalsValid(sides[0], sides[1], request))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_PAIR_NORMALS_INVALID",
                        $"{pair.Key} paired sides do not have opposing outward normals.",
                        pair.Key));
                }
            }

            double zTolerance = Math.Max(
                request.ToleranceModel * 25.0,
                0.005 / request.ModelToMetres);
            List<MutableBoundary> automaticHorizontal = boundaries
                .Where(x => x.ZoneAutomatic && GeometryAlgorithms.IsPlanarHorizontal(x.Geometry, request.ToleranceModel, out _))
                .ToList();
            foreach (MutableBoundary lowerTop in automaticHorizontal.Where(x => IsAutomaticTopBoundary(x, request)))
            {
                bool hasUpperZone = automaticHorizontal.Any(x =>
                    x.BuildingId == lowerTop.BuildingId &&
                    x.ZoneLevelIndex == lowerTop.ZoneLevelIndex + 1 &&
                    IsAutomaticBottomBoundary(x, request) &&
                    GeometryAlgorithms.BoundingBoxesNear(lowerTop.Box, x.Box, zTolerance) &&
                    GeometryAlgorithms.TryPlanarContactProfile(
                        lowerTop.Geometry, x.Geometry, zTolerance, request.ToleranceModel,
                        out _, out _, requireOppositeNormals: false));
                if (hasUpperZone && lowerTop.Condition != BoundaryConditionKind.AdjacentZone)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_AUTOMATIC_STOREY_INTERFACE_UNPAIRED",
                        "An automatic storey ceiling overlaps the floor of the next storey but was not classified as AdjacentZone.",
                        lowerTop.ZoneId));
                }
            }
        }

        private static void AssignBoundaryIds(List<MutableBoundary> boundaries, double tolerance)
        {
            foreach (MutableBoundary boundary in boundaries)
            {
                boundary.GeometryRevision = GeometryFingerprint.ForGeometry(boundary.Geometry, tolerance);
                boundary.Id = GeometryFingerprint.StableId("BND", boundary.ZoneId, boundary.GeometryRevision, boundary.Condition.ToString());
            }
            foreach (IGrouping<string, MutableBoundary> group in boundaries.GroupBy(x => x.Id).Where(x => x.Count() > 1))
            {
                int index = 0;
                foreach (MutableBoundary boundary in group.OrderBy(x => x.Box.Center.X).ThenBy(x => x.Box.Center.Y).ThenBy(x => x.Box.Center.Z))
                    boundary.Id = GeometryFingerprint.StableId("BND", group.Key, (index++).ToString(CultureInfo.InvariantCulture));
            }
        }

        // M2 Closure 2 / BC-01. Floor area is resolved from the already compiled analytical
        // lower-boundary domains whenever possible. This avoids dependence on Rhino cap-face order
        // or a single Brep/Plane intersection immediately above a Boolean/split seam. For each
        // downward-facing local cell, its horizontal projection A*|n_z| is accumulated. Planar
        // lower faces use the exact analytical face area and mean normal; curved/free-form faces
        // reuse the cached integration cells created during orientation analysis.
        private static void RefineZoneFloorAreasFromAnalyticalBoundaries(
            IReadOnlyList<MutableZone> zones,
            IReadOnlyList<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request,
            List<ValidationMessage> validation)
        {
            double areaFactor = request.ModelToMetres * request.ModelToMetres;
            double minimum = request.Settings.MinimumSurfaceAreaM2;
            foreach (MutableZone zone in zones)
            {
                MutableBoundary[] owned = boundaries
                    .Where(x => string.Equals(x.ZoneId, zone.Id, StringComparison.Ordinal) &&
                                x.GrossFloorLikeAreaM2 > 1.0e-12)
                    .ToArray();

                double projectedM2 = 0.0;
                int supportCells = 0;
                foreach (MutableBoundary boundary in owned)
                {
                    if (boundary.Profile.Runtime != null && boundary.Profile.Runtime.Cells.Count > 0)
                    {
                        foreach (SurfaceDomainRuntimeCell cell in boundary.Profile.Runtime.Cells.Where(x => x.Role == BoundaryRole.Floor))
                        {
                            projectedM2 += AnalyticalGeometryClosureMath.HorizontalProjectedArea(cell.AreaModel2 * areaFactor, cell.Normal.Z);
                            supportCells++;
                        }
                    }
                    else
                    {
                        double nz = Math.Abs(boundary.Profile.MeanNormal.Z);
                        if (nz > 1.0e-9)
                        {
                            projectedM2 += AnalyticalGeometryClosureMath.HorizontalProjectedArea(boundary.GrossFloorLikeAreaM2, nz);
                            supportCells++;
                        }
                    }
                }

                double preliminary = zone.FloorAreaM2;
                if (projectedM2 > minimum && double.IsFinite(projectedM2))
                {
                    zone.FloorAreaM2 = projectedM2;
                    zone.FloorAreaResolutionMethod = "AnalyticalLowerBoundaryHorizontalProjection";
                    zone.FloorAreaIsApproximate = false;
                    zone.FloorAreaSupportCellCount = supportCells;
                    if (!(preliminary > minimum))
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Info,
                            "BC_ZONE_FLOOR_AREA_RECOVERED",
                            $"{zone.Id}: preliminary section-based floor area was {preliminary:F3} m²; analytical lower-boundary projection recovered {projectedM2:F3} m² from {supportCells} support cell(s).",
                            zone.Id));
                    }
                    else
                    {
                        double relative = Math.Abs(projectedM2 - preliminary) / Math.Max(projectedM2, preliminary);
                        if (relative > 0.05)
                            validation.Add(new ValidationMessage(
                                ValidationSeverity.Info,
                                "BC_ZONE_FLOOR_AREA_REFINED",
                                $"{zone.Id}: analytical lower-boundary projection {projectedM2:F3} m² replaces preliminary section result {preliminary:F3} m² (Δ={relative:P1}).",
                                zone.Id));
                    }
                }
                else if (preliminary > minimum && double.IsFinite(preliminary))
                {
                    zone.FloorAreaResolutionMethod = "PreBoundarySectionOrLowerProjectionFallback";
                    zone.FloorAreaIsApproximate = true;
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning,
                        "BC_ZONE_FLOOR_AREA_ANALYTICAL_FALLBACK",
                        $"{zone.Id}: no positive downward analytical floor projection was resolved; retained preliminary floor area {preliminary:F3} m². Review this free-form zone in the Rhino-native acceptance gate.",
                        zone.Id));
                }
                else
                {
                    zone.FloorAreaM2 = 0.0;
                    zone.FloorAreaResolutionMethod = "Unresolved";
                    zone.FloorAreaIsApproximate = true;
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ZONE_FLOOR_AREA_INVALID",
                        $"{zone.Id}: floor plan area could not be resolved from either horizontal sections or analytical lower-boundary projection.",
                        zone.Id));
                }
            }
        }

        private static void AssignSurfaceDomains(
            IReadOnlyList<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request)
        {
            double areaFactor = request.ModelToMetres * request.ModelToMetres;
            foreach (MutableBoundary boundary in boundaries)
            {
                boundary.SurfaceDomainKind = GeometryAlgorithms.IsPlanarSurface(boundary.Geometry, request.ToleranceModel)
                    ? SurfaceDomainKind.PlanarExact2D
                    : SurfaceDomainKind.CurvedAdaptive;
                boundary.SurfaceDomainId = GeometryFingerprint.StableId("SDOM", boundary.Id);
                boundary.SurfaceDomainRevision = GeometryFingerprint.StableId(
                    "SDREV",
                    boundary.GeometryRevision,
                    boundary.SurfaceDomainKind.ToString(),
                    request.Settings.ComputationalBandCount.ToString(CultureInfo.InvariantCulture),
                    request.Settings.NorthAngleDegrees.ToString("R", CultureInfo.InvariantCulture),
                    request.Settings.MinimumWallTiltDegrees.ToString("R", CultureInfo.InvariantCulture));

                var grossOrientationRaw = boundary.Profile.AreaBySectorModel2
                    .ToDictionary(x => x.Key, x => x.Value * areaFactor);
                boundary.GrossAreaByOrientationM2 = SurfaceAreaMath.NormalizeOrientationAreas(
                    grossOrientationRaw, boundary.GrossAreaM2).ToDictionary(x => x.Key, x => x.Value);

                IReadOnlyDictionary<BoundaryRole, double> roleAreas = SurfaceAreaMath.NormalizeRoleAreas(
                    boundary.Profile.WallLikeAreaModel2 * areaFactor,
                    boundary.Profile.RoofLikeAreaModel2 * areaFactor,
                    boundary.Profile.FloorLikeAreaModel2 * areaFactor,
                    boundary.GrossAreaM2);
                boundary.GrossWallLikeAreaM2 = GetRoleArea(roleAreas, BoundaryRole.Wall);
                boundary.GrossRoofLikeAreaM2 = GetRoleArea(roleAreas, BoundaryRole.Roof);
                boundary.GrossFloorLikeAreaM2 = GetRoleArea(roleAreas, BoundaryRole.Floor);

                var grossWallOrientationRaw = boundary.Profile.AreaBySectorModel2
                    .Where(x => x.Key != OrientationSector.Horizontal)
                    .ToDictionary(x => x.Key, x => x.Value * areaFactor);
                boundary.GrossWallAreaByOrientationM2 = boundary.GrossWallLikeAreaM2 > 1.0e-12
                    ? SurfaceAreaMath.NormalizeOrientationAreas(grossWallOrientationRaw, boundary.GrossWallLikeAreaM2)
                        .ToDictionary(x => x.Key, x => x.Value)
                    : new Dictionary<OrientationSector, double>();

                var grossDirectionalRaw = boundary.Profile.AreaByDirectionalBandModel2
                    .ToDictionary(x => x.Key, x => x.Value * areaFactor);
                boundary.GrossAreaByDirectionalBandM2 = SurfaceAreaMath.NormalizeDirectionalAreas(
                        grossDirectionalRaw, boundary.GrossWallLikeAreaM2, request.Settings.ComputationalBandCount)
                    .ToDictionary(x => x.BandIndex, x => x.AreaM2);

                (boundary.WallTiltDegrees, boundary.WallAzimuthDegrees) = RoleOrientation(
                    boundary.Profile, BoundaryRole.Wall, request.Settings.NorthAngleDegrees);
                (boundary.RoofTiltDegrees, boundary.RoofAzimuthDegrees) = RoleOrientation(
                    boundary.Profile, BoundaryRole.Roof, request.Settings.NorthAngleDegrees);
                (boundary.FloorTiltDegrees, boundary.FloorAzimuthDegrees) = RoleOrientation(
                    boundary.Profile, BoundaryRole.Floor, request.Settings.NorthAngleDegrees);
            }

            static double GetRoleArea(IReadOnlyDictionary<BoundaryRole, double> values, BoundaryRole role)
                => values.TryGetValue(role, out double value) ? value : 0.0;
        }

        private static (double TiltDegrees, double AzimuthDegrees) RoleOrientation(
            OrientationProfile profile,
            BoundaryRole role,
            double northAngleDegrees)
        {
            if (profile.Runtime != null)
            {
                SurfaceDomainRuntimeCell[] cells = profile.Runtime.Cells.Where(x => x.Role == role).ToArray();
                if (cells.Length > 0)
                {
                    Vector3d weighted = Vector3d.Zero;
                    foreach (SurfaceDomainRuntimeCell cell in cells) weighted += cell.Normal * cell.AreaModel2;
                    if (weighted.Unitize())
                    {
                        double tilt = Math.Acos(Math.Max(0.0, Math.Min(1.0, Math.Abs(weighted.Z)))) * 180.0 / Math.PI;
                        double azimuth = Math.Atan2(weighted.X, weighted.Y) * 180.0 / Math.PI - northAngleDegrees;
                        azimuth %= 360.0;
                        if (azimuth < 0.0) azimuth += 360.0;
                        return (tilt, azimuth);
                    }
                }
            }
            if (profile.Role == role) return (profile.TiltDegrees, profile.AzimuthDegrees);
            return (role == BoundaryRole.Wall ? 90.0 : 0.0, 0.0);
        }

        private static List<MutableOpening> AssignManualWindows(
            RhinoBuildingCreatorRequest request,
            List<MutableBoundary> boundaries,
            List<ValidationMessage> validation)
        {
            var result = new List<MutableOpening>();
            // Hotfix8: a manual transparent opening may belong to either the local wall partition
            // (Window) or the local roof partition (Rooflight). Floor/soffit ownership remains
            // intentionally unsupported. Curved hosts are fragmented against their cached runtime
            // cells, so a source surface spanning many storeys is not rejected by a global 20%
            // source-sample fraction.
            List<MutableBoundary> hosts = boundaries
                .Where(x => x.Condition == BoundaryConditionKind.Outdoors &&
                            (x.GrossWallLikeAreaM2 > request.Settings.MinimumSurfaceAreaM2 ||
                             x.GrossRoofLikeAreaM2 > request.Settings.MinimumSurfaceAreaM2))
                .ToList();
            double hostSearchGap = Math.Max(1.0 / request.ModelToMetres, request.ToleranceModel * 30.0);
            double areaFactor = request.ModelToMetres * request.ModelToMetres;

            for (int sourceIndex = 0; sourceIndex < request.ManualWindows.Count; sourceIndex++)
            {
                Brep? opening = GeometryAlgorithms.NormalizeSurface(request.ManualWindows[sourceIndex]);
                if (opening == null)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning, "BC_WINDOW_INVALID",
                        $"Manual opening[{sourceIndex}] has no valid surface and was ignored."));
                    continue;
                }

                string sourceId = GeometryFingerprint.StableId(
                    "SRCWIN",
                    GeometryFingerprint.ForGeometry(opening, request.ToleranceModel),
                    sourceIndex.ToString(CultureInfo.InvariantCulture));
                int fragments = 0;
                int sourceResultStart = result.Count;
                double sourceAreaM2 = GeometryAlgorithms.SafeArea(opening) * areaFactor;
                BoundingBox openingBox = opening.GetBoundingBox(true);

                foreach (MutableBoundary host in hosts.Where(x => GeometryAlgorithms.BoundingBoxesNear(openingBox, x.Box, hostSearchGap)))
                {
                    if (host.SurfaceDomainKind == SurfaceDomainKind.CurvedAdaptive &&
                        host.Profile.Runtime != null && host.Profile.Runtime.Cells.Count > 0)
                    {
                        IReadOnlyList<AnalyticalWindowPatch> patches = GeometryAlgorithms.CreateManualCurvedOpeningPatches(
                            opening,
                            host.Profile,
                            1.0 / request.ModelToMetres,
                            request.ToleranceModel,
                            request.Settings.NorthAngleDegrees,
                            request.Settings.ComputationalBandCount,
                            host.GrossWallLikeAreaM2 / areaFactor,
                            host.GrossRoofLikeAreaM2 / areaFactor);

                        foreach (AnalyticalWindowPatch patch in patches)
                        {
                            double areaM2 = patch.AreaModel2 * areaFactor;
                            if (areaM2 < request.Settings.MinimumSurfaceAreaM2) continue;

                            IReadOnlyDictionary<OrientationSector, double> orientationAreas =
                                SurfaceAreaMath.NormalizeOrientationAreas(
                                    patch.AreaBySectorModel2.ToDictionary(x => x.Key, x => x.Value * areaFactor),
                                    areaM2);
                            IReadOnlyList<DirectionalAreaRecord> directional = patch.Kind == SurfaceElementKind.Window
                                ? SurfaceAreaMath.NormalizeDirectionalAreas(
                                    patch.AreaByDirectionalBandModel2.ToDictionary(x => x.Key, x => x.Value * areaFactor),
                                    areaM2,
                                    request.Settings.ComputationalBandCount)
                                : Array.Empty<DirectionalAreaRecord>();

                            result.Add(new MutableOpening
                            {
                                SourceId = sourceId,
                                SourceAreaM2 = sourceAreaM2,
                                FragmentIndex = fragments++,
                                HostBoundaryId = host.Id,
                                ZoneId = host.ZoneId,
                                BuildingId = host.BuildingId,
                                StoreyId = host.StoreyId,
                                SurfaceDomainId = host.SurfaceDomainId,
                                Representation = OpeningRepresentationKind.CurvedAdaptiveMask,
                                Kind = patch.Kind,
                                Geometry = null,
                                PreviewMesh = patch.PreviewMesh,
                                PreviewNormal = patch.PreviewNormal,
                                AreaM2 = areaM2,
                                TiltDegrees = patch.TiltDegrees,
                                AzimuthDegrees = patch.AzimuthDegrees,
                                AreaByOrientationM2 = orientationAreas.ToDictionary(x => x.Key, x => x.Value),
                                AreaByDirectionalBandM2 = directional.ToDictionary(x => x.BandIndex, x => x.AreaM2),
                                LayoutRevision = GeometryFingerprint.StableId(
                                    "OLAY", sourceId, host.SurfaceDomainRevision, patch.Kind.ToString(),
                                    patch.LayoutSignature, areaM2.ToString("R", CultureInfo.InvariantCulture)),
                                Manual = true
                            });
                        }
                        continue;
                    }

                    // Exact planar path is retained. Unlike the old code it accepts both wall and
                    // roof hosts and resolves the final transparent element kind from the local
                    // analytical role of the projected fragment.
                    if (!GeometryAlgorithms.TryProjectSurfaceToHost(
                            opening,
                            host.Geometry,
                            1.0 / request.ModelToMetres,
                            request.ToleranceModel,
                            out Brep? profileOnHost,
                            out _) || profileOnHost == null)
                        continue;

                    double areaM2Planar = GeometryAlgorithms.SafeArea(profileOnHost) * areaFactor;
                    if (areaM2Planar < request.Settings.MinimumSurfaceAreaM2) continue;
                    if (OverlapsNonOutdoorContact(profileOnHost, host, boundaries, request))
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Warning,
                            "BC_MANUAL_WINDOW_ADJACENCY_REJECTED",
                            $"Manual opening[{sourceIndex}] fragment on {host.Id} was rejected because it overlaps an adjacent-zone/building region.",
                            sourceId));
                        continue;
                    }

                    OrientationProfile openingProfile = GeometryAlgorithms.AnalyzeOrientation(
                        profileOnHost,
                        request.Settings.NorthAngleDegrees,
                        request.Settings.ComputationalBandCount,
                        request.ToleranceModel,
                        request.Settings.MinimumWallTiltDegrees,
                        host.OwnerZoneGeometry,
                        Math.Max(request.ToleranceModel * 30.0, 0.005 / request.ModelToMetres));
                    double wallM2 = openingProfile.WallLikeAreaModel2 * areaFactor;
                    double roofM2 = openingProfile.RoofLikeAreaModel2 * areaFactor;
                    double floorM2 = openingProfile.FloorLikeAreaModel2 * areaFactor;
                    double roleTolerance = Math.Max(0.01, areaM2Planar * 0.005);
                    if (floorM2 > roleTolerance)
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Error,
                            "BC_MANUAL_OPENING_FLOOR_COVERAGE",
                            $"Manual opening[{sourceIndex}] fragment covers {floorM2:F3} m² of floor/soffit area and was rejected.",
                            sourceId));
                        continue;
                    }
                    if (wallM2 > roleTolerance && roofM2 > roleTolerance)
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Error,
                            "BC_MANUAL_OPENING_ROLE_AMBIGUOUS",
                            $"Manual opening[{sourceIndex}] planar fragment spans both wall ({wallM2:F3} m²) and roof ({roofM2:F3} m²) roles; use a role-separated opening surface.",
                            sourceId));
                        continue;
                    }

                    SurfaceElementKind kind = roofM2 > wallM2
                        ? SurfaceElementKind.Rooflight
                        : SurfaceElementKind.Window;
                    var orientationAreasPlanar = SurfaceAreaMath.NormalizeOrientationAreas(
                        openingProfile.AreaBySectorModel2.ToDictionary(x => x.Key, x => x.Value * areaFactor),
                        areaM2Planar);
                    IReadOnlyList<DirectionalAreaRecord> directionalPlanar = kind == SurfaceElementKind.Window
                        ? SurfaceAreaMath.NormalizeDirectionalAreas(
                            openingProfile.AreaByDirectionalBandModel2.ToDictionary(x => x.Key, x => x.Value * areaFactor),
                            areaM2Planar,
                            request.Settings.ComputationalBandCount)
                        : Array.Empty<DirectionalAreaRecord>();

                    result.Add(new MutableOpening
                    {
                        SourceId = sourceId,
                        SourceAreaM2 = sourceAreaM2,
                        FragmentIndex = fragments++,
                        HostBoundaryId = host.Id,
                        ZoneId = host.ZoneId,
                        BuildingId = host.BuildingId,
                        StoreyId = host.StoreyId,
                        SurfaceDomainId = host.SurfaceDomainId,
                        Representation = OpeningRepresentationKind.ManualProjected,
                        Kind = kind,
                        Geometry = profileOnHost,
                        AreaM2 = areaM2Planar,
                        TiltDegrees = openingProfile.TiltDegrees,
                        AzimuthDegrees = openingProfile.AzimuthDegrees,
                        AreaByOrientationM2 = orientationAreasPlanar.ToDictionary(x => x.Key, x => x.Value),
                        AreaByDirectionalBandM2 = directionalPlanar.ToDictionary(x => x.BandIndex, x => x.AreaM2),
                        LayoutRevision = GeometryFingerprint.StableId(
                            "OLAY", sourceId, host.SurfaceDomainRevision, kind.ToString(),
                            areaM2Planar.ToString("R", CultureInfo.InvariantCulture)),
                        Manual = true
                    });
                }

                if (fragments > 0 && sourceAreaM2 > request.Settings.MinimumSurfaceAreaM2)
                {
                    MutableOpening[] sourceFragments = result.Skip(sourceResultStart).ToArray();
                    double assignedArea = sourceFragments.Sum(x => x.AreaM2);
                    double capTolerance = Math.Max(0.01, sourceAreaM2 * 0.005);
                    if (assignedArea > sourceAreaM2 + capTolerance)
                    {
                        double ownershipAmbiguityTolerance = Math.Max(0.05, sourceAreaM2 * 0.02);
                        if (assignedArea > sourceAreaM2 + ownershipAmbiguityTolerance)
                        {
                            validation.Add(new ValidationMessage(
                                ValidationSeverity.Error,
                                "BC_MANUAL_OPENING_SOURCE_OWNERSHIP_AMBIGUOUS",
                                $"Manual opening[{sourceIndex}] is claimed by analytical host fragments totalling {assignedArea:F3} m² for an authoritative source area of {sourceAreaM2:F3} m². This exceeds the geometry-fragment tolerance and indicates duplicate/ambiguous host ownership. The area is capped for downstream safety, but the model remains invalid until ownership is resolved.",
                                sourceId));
                        }
                        double scale = sourceAreaM2 / assignedArea;
                        foreach (MutableOpening fragment in sourceFragments)
                        {
                            fragment.AreaM2 *= scale;
                            foreach (OrientationSector key in fragment.AreaByOrientationM2.Keys.ToArray())
                                fragment.AreaByOrientationM2[key] *= scale;
                            foreach (int key in fragment.AreaByDirectionalBandM2.Keys.ToArray())
                                fragment.AreaByDirectionalBandM2[key] *= scale;
                            fragment.LayoutRevision = GeometryFingerprint.StableId(
                                "OLAY", fragment.LayoutRevision, "SOURCE_AREA_CAP", scale.ToString("R", CultureInfo.InvariantCulture));
                        }
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Info,
                            "BC_MANUAL_OPENING_SOURCE_AREA_CAPPED",
                            $"Manual opening[{sourceIndex}] cell-fragment estimate {assignedArea:F3} m² was conservatively normalized to the exact source area {sourceAreaM2:F3} m².",
                            sourceId));
                    }
                }

                if (fragments == 0)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning,
                        "BC_WINDOW_NO_OUTDOOR_HOST",
                        $"Manual opening[{sourceIndex}] was not assigned because no overlapping Outdoors wall/roof subdomain was found.",
                        sourceId));
                }
            }
            return result;
        }

        private static void GenerateAutomaticWindows(
            RhinoBuildingCreatorRequest request,
            IReadOnlyList<MutableZone> zones,
            List<MutableBoundary> boundaries,
            List<MutableOpening> openings,
            List<ValidationMessage> validation)
        {
            WindowCreationMode mode = request.Settings.WindowMode;
            bool automatic = mode == WindowCreationMode.FacadeWWR ||
                             mode == WindowCreationMode.GlazingToFloorRatio ||
                             mode == WindowCreationMode.ManualAndFacadeWWR ||
                             mode == WindowCreationMode.ManualAndGlazingToFloorRatio;
            if (!automatic) return;
            bool gfr = mode == WindowCreationMode.GlazingToFloorRatio ||
                       mode == WindowCreationMode.ManualAndGlazingToFloorRatio;

            int bandCount = request.Settings.ComputationalBandCount;
            IReadOnlyList<double> values = request.Settings.ComputationalOrientationValues(distributionShares: gfr);
            double modelAreaFactor = request.ModelToMetres * request.ModelToMetres;

            foreach (MutableZone zone in zones)
            {
                // A curved facade may have any dominant summary role (Wall/Mixed/Roof/Floor)
                // while still containing a positive local wall-like partition. Automatic windows
                // use that local wall ownership rather than the dominant Boundary.Role.
                List<MutableBoundary> facades = boundaries
                    .Where(x => x.ZoneId == zone.Id &&
                                x.Condition == BoundaryConditionKind.Outdoors &&
                                x.GrossWallLikeAreaM2 > request.Settings.MinimumSurfaceAreaM2)
                    .ToList();
                int nonWallSummaryCount = facades.Count(x => x.Role != BoundaryRole.Wall);
                if (nonWallSummaryCount > 0)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Info,
                        "BC_WINDOW_LOCAL_WALL_PARTITION",
                        $"{zone.Id}: {nonWallSummaryCount} Outdoors domain(s) whose dominant summary role is not Wall still contain valid local wall-like area; automatic windows use the local wall partition.",
                        zone.Id));
                }
                if (facades.Count == 0)
                {
                    if (gfr)
                        validation.Add(new ValidationMessage(ValidationSeverity.Warning, "BC_GFR_NO_OUTDOOR_FACADE",
                            $"{zone.Id}: GlazingToFloorRatio requested glazing but the zone has no wall-like Outdoors surface area.", zone.Id));
                    continue;
                }
                if (gfr && zone.FloorAreaM2 <= request.Settings.MinimumSurfaceAreaM2)
                {
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_GFR_FLOOR_AREA_ZERO",
                        $"{zone.Id}: floor area is {zone.FloorAreaM2:F3} m²; GlazingToFloorRatio cannot be evaluated.", zone.Id));
                    continue;
                }

                MutableOpening[] zoneManual = openings
                    .Where(x => x.ZoneId == zone.Id && x.Manual && x.Kind == SurfaceElementKind.Window)
                    .ToArray();
                var manualByBoundary = zoneManual.GroupBy(x => x.HostBoundaryId)
                    .ToDictionary(x => x.Key, x => x.Sum(y => y.AreaM2), StringComparer.Ordinal);
                var manualByBoundaryBand = new Dictionary<string, Dictionary<int, double>>(StringComparer.Ordinal);
                foreach (MutableOpening manual in zoneManual)
                {
                    if (!manualByBoundaryBand.TryGetValue(manual.HostBoundaryId, out Dictionary<int, double>? byBand))
                    {
                        byBand = new Dictionary<int, double>();
                        manualByBoundaryBand[manual.HostBoundaryId] = byBand;
                    }
                    foreach (KeyValuePair<int, double> part in manual.AreaByDirectionalBandM2)
                    {
                        byBand.TryGetValue(part.Key, out double current);
                        byBand[part.Key] = current + part.Value;
                    }
                }

                var desired = facades.ToDictionary(x => x.Id, _ => new Dictionary<int, double>(), StringComparer.Ordinal);
                double zoneTargetTotalM2 = gfr ? zone.FloorAreaM2 * request.Settings.GlazingRatio : 0.0;
                double zoneManualTotalM2 = manualByBoundary.Values.Sum();
                double zoneAllocatedAutomaticM2 = 0.0;

                if (!gfr)
                {
                    foreach (MutableBoundary facade in facades)
                    {
                        Dictionary<int, double> byBand = desired[facade.Id];
                        double wallGrossM2 = facade.GrossWallLikeAreaM2;
                        double facadeManual = Get(manualByBoundary, facade.Id);
                        double capacity = Math.Max(0.0,
                            wallGrossM2 * request.Settings.MaximumFacadeGlazing - facadeManual);
                        foreach (KeyValuePair<int, double> part in facade.GrossAreaByDirectionalBandM2)
                        {
                            int band = part.Key;
                            double ratio = band >= 0 && band < values.Count ? values[band] : 0.0;
                            double grossBandM2 = part.Value;
                            double manualBand = manualByBoundaryBand.TryGetValue(facade.Id, out Dictionary<int, double>? manualBands) &&
                                                manualBands.TryGetValue(band, out double manualValue)
                                ? manualValue : 0.0;
                            byBand[band] = WindowAuthoringMath.MissingFacadeWwrArea(grossBandM2, ratio, manualBand);
                        }
                        double requested = byBand.Values.Sum();
                        if (requested > capacity + 0.01 && requested > 1.0e-12)
                        {
                            double scale = capacity / requested;
                            foreach (int band in byBand.Keys.ToArray()) byBand[band] *= scale;
                            validation.Add(new ValidationMessage(ValidationSeverity.Warning, "BC_WWR_CAPACITY",
                                $"{facade.Id}: requested local facade WWR exceeds the {request.Settings.MaximumFacadeGlazing:P0} wall-like area limit; automatic glazing was capped.", facade.Id));
                        }
                        zoneAllocatedAutomaticM2 += byBand.Values.Sum();
                    }
                }
                else
                {
                    double requestedAutomatic = Math.Max(0.0, zoneTargetTotalM2 - zoneManualTotalM2);
                    var virtualBands = new List<BandCapacity>();
                    foreach (MutableBoundary facade in facades)
                    {
                        foreach (KeyValuePair<int, double> part in facade.GrossAreaByDirectionalBandM2)
                        {
                            double grossBand = part.Value;
                            if (grossBand <= request.Settings.MinimumSurfaceAreaM2) continue;
                            double manualBand = manualByBoundaryBand.TryGetValue(facade.Id, out Dictionary<int, double>? manualBands) &&
                                                manualBands.TryGetValue(part.Key, out double manualValue)
                                ? manualValue : 0.0;
                            virtualBands.Add(new BandCapacity(facade.Id, part.Key, grossBand, manualBand,
                                request.Settings.MaximumFacadeGlazing));
                        }
                    }

                    // First honour the user-provided equal-width directional shares.
                    for (int band = 0; band < bandCount; band++)
                    {
                        double bandTarget = requestedAutomatic * (band < values.Count ? values[band] : 0.0);
                        AllocateBand(virtualBands.Where(x => x.Band == band).ToArray(), bandTarget, desired);
                    }
                    double allocated = desired.Sum(x => x.Value.Values.Sum());
                    double overflow = Math.Max(0.0, requestedAutomatic - allocated);
                    int redistributeGuard = 0;
                    while (overflow > 1.0e-8 && redistributeGuard++ < 16)
                    {
                        var spare = virtualBands.Select(x => new
                            {
                                Item = x,
                                Spare = Math.Max(0.0, x.CapacityM2 - GetBand(desired[x.BoundaryId], x.Band))
                            })
                            .Where(x => x.Spare > 1.0e-8).ToArray();
                        if (spare.Length == 0) break;
                        double spareTotal = spare.Sum(x => x.Spare);
                        if (spareTotal <= 1.0e-12) break;
                        double moved = 0.0;
                        foreach (var item in spare)
                        {
                            double addition = Math.Min(item.Spare, overflow * item.Spare / spareTotal);
                            desired[item.Item.BoundaryId][item.Item.Band] = GetBand(desired[item.Item.BoundaryId], item.Item.Band) + addition;
                            moved += addition;
                        }
                        if (moved <= 1.0e-10) break;
                        overflow -= moved;
                    }
                    zoneAllocatedAutomaticM2 = desired.Sum(x => x.Value.Values.Sum());
                    if (zoneAllocatedAutomaticM2 + 0.01 < requestedAutomatic)
                        validation.Add(new ValidationMessage(ValidationSeverity.Warning, "BC_GFR_UNALLOCATED",
                            $"{zone.Id}: {requestedAutomatic - zoneAllocatedAutomaticM2:F2} m² glazing could not be allocated within the {request.Settings.MaximumFacadeGlazing:P0} wall-like facade limit.", zone.Id));
                }

                double zoneCreatedAutomaticM2 = 0.0;
                foreach (MutableBoundary facade in facades)
                {
                    Dictionary<int, double> targets = desired[facade.Id];
                    // A curved host is partitioned into disjoint cached directional-band
                    // cells. An automatic opening authored in one band must NOT block the
                    // wall cells of the next band just because its world-axis-aligned
                    // preview Brep bounding box overlaps their centroids (cylinders in
                    // particular). Only pre-existing MANUAL openings are true mask
                    // obstructions here; same-host auto bands have independent cached
                    // physical cell ownership and are processed once per band.
                    List<Brep> blockers = openings
                        .Where(x => x.HostBoundaryId == facade.Id && x.Manual &&
                                    x.Geometry != null && x.Geometry.IsValid)
                        .Select(x => x.Geometry!)
                        .ToList();
                    foreach (KeyValuePair<int, double> target in targets.OrderBy(x => x.Key))
                    {
                        if (target.Value < request.Settings.MinimumSurfaceAreaM2) continue;
                        string bandLabel = GeometryAlgorithms.DirectionalBandLabel(target.Key, bandCount);
                        double targetModel2 = target.Value / modelAreaFactor;
                        List<AnalyticalWindowPatch> authored = GeometryAlgorithms.CreateAnalyticalWindowPatchesForBand(
                            facade.Geometry,
                            targetModel2,
                            request.ToleranceModel,
                            blockers,
                            request.Settings.MaximumAutomaticWindowModulesPerFacade,
                            target.Key,
                            request.Settings.NorthAngleDegrees,
                            bandCount,
                            request.Settings.MinimumWallTiltDegrees,
                            request.Settings.SplitAutomaticWindows,
                            request.ModelToMetres,
                            facade.Profile.Runtime,
                            facade.GrossWallLikeAreaM2 / modelAreaFactor).ToList();

                        bool strictCurvedMask = facade.SurfaceDomainKind == SurfaceDomainKind.CurvedAdaptive && facade.Profile.Runtime != null;
                        if (authored.Count == 0)
                        {
                            if (strictCurvedMask)
                            {
                                validation.Add(new ValidationMessage(
                                    ValidationSeverity.Error,
                                    "BC_WINDOW_MASK_ALLOCATION_FAILED",
                                    $"{facade.Id}/{bandLabel}: {target.Value:F2} m² glazing was allocated analytically, but no unblocked wall-like computational cells are available. Phase 6.13 does not fabricate a phantom curved opening because that would violate the local wall-mask ownership contract.",
                                    facade.Id));
                                continue;
                            }

                            // Planar fallback preserves scalar allocation only when the planar preview
                            // rectangle could not be materialized. CurvedAdaptive never uses this path.
                            IReadOnlyDictionary<OrientationSector, double> ownership = AllocatePlanarFallbackOrientationOwnership(
                                facade,
                                openings,
                                Array.Empty<AnalyticalWindowPatch>(),
                                targetModel2,
                                modelAreaFactor);
                            double ownedModel2 = ownership.Values.Sum();
                            if (ownedModel2 + Math.Max(request.ToleranceModel * request.ToleranceModel, targetModel2 * 1.0e-6) < targetModel2)
                            {
                                validation.Add(new ValidationMessage(
                                    ValidationSeverity.Error,
                                    "BC_WINDOW_ANALYTICAL_ORIENTATION_CAPACITY_SHORTFALL",
                                    $"{facade.Id}/{bandLabel}: only {ownedModel2 * modelAreaFactor:F2} m² of the requested {target.Value:F2} m² planar analytical glazing can be assigned to remaining physical host-orientation capacity.",
                                    facade.Id));
                            }
                            authored = new List<AnalyticalWindowPatch>
                            {
                                new AnalyticalWindowPatch
                                {
                                    PreviewGeometry = null,
                                    AreaModel2 = ownedModel2,
                                    TiltDegrees = facade.WallTiltDegrees,
                                    AzimuthDegrees = facade.WallAzimuthDegrees,
                                    AreaBySectorModel2 = ownership,
                                    AreaByDirectionalBandModel2 = new Dictionary<int, double> { [target.Key] = ownedModel2 },
                                    Representation = OpeningRepresentationKind.PlanarExact2D,
                                    LayoutSignature = $"ANALYTICAL_PLANAR_FALLBACK:{target.Key}:{ownedModel2:R}"
                                }
                            };
                            validation.Add(new ValidationMessage(
                                ValidationSeverity.Info,
                                "BC_WINDOW_PREVIEW_DEFERRED",
                                $"{facade.Id}/{bandLabel}: {target.Value:F2} m² planar glazing remains analytical because preview geometry could not be materialized for this band.",
                                facade.Id));
                        }

                        // HOTFIX12 final cross-host safety gate. Adjacent facade pieces are authored
                        // independently, so a curved/faceted seam can otherwise produce two valid local
                        // patches that intersect in world space. Never expose such geometry to shading:
                        // retain the analytical opening area but reject the conflicting preview.
                        if (request.Settings.SplitAutomaticWindows)
                        {
                            Brep[] crossHostPreviews = openings
                                .Where(x => x.StoreyId == facade.StoreyId &&
                                            x.HostBoundaryId != facade.Id &&
                                            x.Geometry != null && x.Geometry.IsValid)
                                .Select(x => x.Geometry!)
                                .ToArray();
                            if (crossHostPreviews.Length > 0)
                            {
                                foreach (AnalyticalWindowPatch patch in authored)
                                {
                                    if (patch.PreviewGeometry == null || !patch.PreviewGeometry.IsValid) continue;
                                    if (!crossHostPreviews.Any(existing =>
                                            GeometryAlgorithms.SurfacePatchesIntersect(
                                                patch.PreviewGeometry, existing, request.ToleranceModel))) continue;

                                    patch.PreviewGeometry = null;
                                    patch.PreviewMesh = null;
                                    validation.Add(new ValidationMessage(
                                        ValidationSeverity.Warning,
                                        "BC_WINDOW_PREVIEW_INTERSECTION_REJECTED",
                                        $"{facade.Id}/{bandLabel}: a candidate automatic window preview intersected a window on a neighbouring facade fragment and was rejected. Analytical glazing ownership is retained; no intersecting geometry is passed to shading.",
                                        facade.Id));
                                }
                            }
                        }

                        double authoredModel2 = authored.Sum(x => x.AreaModel2);

                        // BC-02 regression bookkeeping: requested allocation, analytical ownership
                        // and preview support are three separate quantities. Never infer one from
                        // another, particularly on curved/split hosts.
                        double bandOwnedModel2 = authored.Sum(x =>
                            x.AreaByDirectionalBandModel2.TryGetValue(target.Key, out double owned) ? owned : 0.0);
                        if (Math.Abs(bandOwnedModel2 - authoredModel2) >
                            Math.Max(request.ToleranceModel * request.ToleranceModel, authoredModel2 * 1.0e-6))
                        {
                            validation.Add(new ValidationMessage(
                                ValidationSeverity.Error,
                                "BC_WINDOW_BAND_OWNERSHIP_MISMATCH",
                                $"HostBoundaryId={facade.Id}; SurfaceDomainId={facade.SurfaceDomainId}; ZoneId={facade.ZoneId}; band={bandLabel}: analytical opening area is {authoredModel2 * modelAreaFactor:F3} m² but {bandOwnedModel2 * modelAreaFactor:F3} m² is owned by the requested directional band.",
                                facade.Id));
                        }

                        double previewSupportedModel2 = authored
                            .Where(x => (x.PreviewGeometry != null && x.PreviewGeometry.IsValid) ||
                                        (x.PreviewMesh != null && x.PreviewMesh.IsValid))
                            .Sum(x => x.AreaModel2);
                        double previewShortfallModel2 = Math.Max(0.0, authoredModel2 - previewSupportedModel2);
                        if (previewShortfallModel2 >
                            Math.Max(request.ToleranceModel * request.ToleranceModel, authoredModel2 * 1.0e-6))
                        {
                            validation.Add(new ValidationMessage(
                                ValidationSeverity.Warning,
                                "BC_WINDOW_PREVIEW_SUPPORT_SHORTFALL",
                                $"HostBoundaryId={facade.Id}; SurfaceDomainId={facade.SurfaceDomainId}; ZoneId={facade.ZoneId}; band={bandLabel}: requested={targetModel2 * modelAreaFactor:F3} m², analytical={authoredModel2 * modelAreaFactor:F3} m², preview-supported={previewSupportedModel2 * modelAreaFactor:F3} m². Analytical ownership is retained; preview coverage is incomplete.",
                                facade.Id));
                        }

                        double residualModel2 = Math.Max(0.0, targetModel2 - authoredModel2);
                        if (residualModel2 > Math.Max(request.ToleranceModel * request.ToleranceModel, targetModel2 * 1.0e-6))
                        {
                            if (strictCurvedMask)
                            {
                                validation.Add(new ValidationMessage(
                                    ValidationSeverity.Error,
                                    "BC_WINDOW_MASK_CAPACITY_SHORTFALL",
                                    $"{facade.Id}/{bandLabel}: cached unblocked wall-like cells provide {authoredModel2 * modelAreaFactor:F2} m² of the requested {target.Value:F2} m². The {residualModel2 * modelAreaFactor:F2} m² shortfall is not fabricated outside the spatial mask.",
                                    facade.Id));
                            }
                            else
                            {
                                IReadOnlyDictionary<OrientationSector, double> ownership = AllocatePlanarFallbackOrientationOwnership(
                                    facade,
                                    openings,
                                    authored,
                                    residualModel2,
                                    modelAreaFactor);
                                double ownedResidualModel2 = ownership.Values.Sum();
                                if (ownedResidualModel2 + Math.Max(request.ToleranceModel * request.ToleranceModel, residualModel2 * 1.0e-6) < residualModel2)
                                {
                                    validation.Add(new ValidationMessage(
                                        ValidationSeverity.Error,
                                        "BC_WINDOW_ANALYTICAL_ORIENTATION_CAPACITY_SHORTFALL",
                                        $"{facade.Id}/{bandLabel}: only {ownedResidualModel2 * modelAreaFactor:F2} m² of the {residualModel2 * modelAreaFactor:F2} m² planar preview residual can be assigned to remaining physical host-orientation capacity.",
                                        facade.Id));
                                }
                                authored.Add(new AnalyticalWindowPatch
                                {
                                    PreviewGeometry = null,
                                    AreaModel2 = ownedResidualModel2,
                                    TiltDegrees = facade.WallTiltDegrees,
                                    AzimuthDegrees = facade.WallAzimuthDegrees,
                                    AreaBySectorModel2 = ownership,
                                    AreaByDirectionalBandModel2 = new Dictionary<int, double> { [target.Key] = ownedResidualModel2 },
                                    Representation = OpeningRepresentationKind.PlanarExact2D,
                                    LayoutSignature = $"ANALYTICAL_PLANAR_RESIDUAL:{target.Key}:{ownedResidualModel2:R}"
                                });
                                validation.Add(new ValidationMessage(
                                    ValidationSeverity.Info,
                                    "BC_WINDOW_PREVIEW_PARTIAL",
                                    $"{facade.Id}/{bandLabel}: {ownedResidualModel2 * modelAreaFactor:F2} m² of allocated planar glazing is retained analytically without additional preview geometry.",
                                    facade.Id));
                            }
                        }

                        string sourceId = GeometryFingerprint.StableId("AUTOWIN", facade.Id, "BAND", target.Key.ToString(CultureInfo.InvariantCulture));
                        int fragment = openings.Count(x => x.SourceId == sourceId);
                        foreach (AnalyticalWindowPatch patch in authored)
                        {
                            double areaM2 = patch.AreaModel2 * modelAreaFactor;
                            var orientationAreas = SurfaceAreaMath.NormalizeOrientationAreas(
                                patch.AreaBySectorModel2.ToDictionary(x => x.Key, x => x.Value * modelAreaFactor), areaM2);
                            var directionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                                patch.AreaByDirectionalBandModel2.ToDictionary(x => x.Key, x => x.Value * modelAreaFactor),
                                areaM2,
                                bandCount);
                            string layoutRevision = GeometryFingerprint.StableId(
                                "OLAY",
                                facade.SurfaceDomainRevision,
                                target.Key.ToString(CultureInfo.InvariantCulture),
                                patch.LayoutSignature,
                                areaM2.ToString("R", CultureInfo.InvariantCulture));
                            openings.Add(new MutableOpening
                            {
                                SourceId = sourceId,
                                FragmentIndex = fragment++,
                                HostBoundaryId = facade.Id,
                                ZoneId = facade.ZoneId,
                                BuildingId = facade.BuildingId,
                                StoreyId = facade.StoreyId,
                                SurfaceDomainId = facade.SurfaceDomainId,
                                Representation = patch.Representation,
                                Kind = SurfaceElementKind.Window,
                                Geometry = patch.PreviewGeometry,
                                PreviewMesh = patch.PreviewMesh,
                                PreviewNormal = patch.PreviewNormal,
                                AreaM2 = areaM2,
                                TiltDegrees = patch.TiltDegrees,
                                AzimuthDegrees = patch.AzimuthDegrees,
                                AreaByOrientationM2 = orientationAreas.ToDictionary(x => x.Key, x => x.Value),
                                AreaByDirectionalBandM2 = directionalAreas.ToDictionary(x => x.BandIndex, x => x.AreaM2),
                                LayoutRevision = layoutRevision,
                                Manual = false
                            });
                            // Do not add automatic preview Breps to later-band mask
                            // blockers. Their axis-aligned bounds are not physical window
                            // occupancy on a curved facade; cross-band cell sets are disjoint.
                            zoneCreatedAutomaticM2 += areaM2;
                        }
                    }
                }

                // Invariance diagnostic for replicated floors / varying GH list cardinality.
                // The sector field is now independent of input count; any remaining local
                // capacity shortfall must be visible rather than silently altering Q_H,nd.
                double allocationDeltaM2 = Math.Abs(zoneCreatedAutomaticM2 - zoneAllocatedAutomaticM2);
                double allocationToleranceM2 = Math.Max(0.01, zoneAllocatedAutomaticM2 * 1.0e-4);
                if (allocationDeltaM2 > allocationToleranceM2)
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_WINDOW_ZONE_ALLOCATION_MISMATCH",
                        $"{zone.Id}: analytical created {zoneCreatedAutomaticM2:F3} m² versus requested allocation {zoneAllocatedAutomaticM2:F3} m² (difference {allocationDeltaM2:F3} m²). Verify curved window mask and any blocked cells; do not compare zone heating demand until the mismatch is resolved.",
                        zone.Id));
                if (gfr)
                    validation.Add(new ValidationMessage(ValidationSeverity.Info, "BC_GFR_SUMMARY",
                        $"{zone.Id}: floor {zone.FloorAreaM2:F2} m² × {request.Settings.GlazingRatio:P1} = {zoneTargetTotalM2:F2} m² total glazing; manual {zoneManualTotalM2:F2} m²; automatic allocated {zoneAllocatedAutomaticM2:F2} m²; analytical created {zoneCreatedAutomaticM2:F2} m².", zone.Id));
                else
                    validation.Add(new ValidationMessage(ValidationSeverity.Info, "BC_WWR_ZONE_SUMMARY",
                        $"{zone.Id}: WWR authoring directions {request.Settings.OrientationBandCount}, local orientation bands {bandCount}; automatically allocated {zoneAllocatedAutomaticM2:F3} m², analytically created {zoneCreatedAutomaticM2:F3} m²; manual windows {zoneManualTotalM2:F3} m².", zone.Id));
            }

            static double GetBand(IReadOnlyDictionary<int, double> valuesByBand, int band)
                => valuesByBand.TryGetValue(band, out double value) ? value : 0.0;

            static void AllocateBand(IReadOnlyList<BandCapacity> items, double target,
                IDictionary<string, Dictionary<int, double>> output)
            {
                double remaining = Math.Max(0.0, target);
                var active = items.ToList();
                int guard = 0;
                while (remaining > 1.0e-8 && active.Count > 0 && guard++ < 16)
                {
                    double weightSum = active.Sum(x => x.GrossAreaM2);
                    if (weightSum <= 1.0e-12) break;
                    double moved = 0.0;
                    var next = new List<BandCapacity>();
                    foreach (BandCapacity item in active)
                    {
                        double current = GetBand(output[item.BoundaryId], item.Band);
                        double spare = Math.Max(0.0, item.CapacityM2 - current);
                        double addition = Math.Min(spare, remaining * item.GrossAreaM2 / weightSum);
                        output[item.BoundaryId][item.Band] = current + addition;
                        moved += addition;
                        if (spare - addition > 1.0e-8) next.Add(item);
                    }
                    if (moved <= 1.0e-10) break;
                    remaining -= moved;
                    active = next;
                }
            }
        }

        private sealed class BandCapacity
        {
            public BandCapacity(string boundaryId, int band, double grossAreaM2, double manualAreaM2, double maximumGlazingFraction)
            {
                BoundaryId = boundaryId;
                Band = band;
                GrossAreaM2 = Math.Max(0.0, grossAreaM2);
                ManualAreaM2 = Math.Max(0.0, manualAreaM2);
                CapacityM2 = Math.Max(0.0, GrossAreaM2 * Math.Clamp(maximumGlazingFraction, 0.0, 1.0) - ManualAreaM2);
            }
            public string BoundaryId { get; }
            public int Band { get; }
            public double GrossAreaM2 { get; }
            public double ManualAreaM2 { get; }
            public double CapacityM2 { get; }
        }

        private static bool OverlapsNonOutdoorContact(
            Brep patch,
            MutableBoundary host,
            IReadOnlyList<MutableBoundary> boundaries,
            RhinoBuildingCreatorRequest request)
        {
            double tolerance = Math.Max(request.ToleranceModel * 25.0, 0.003 / request.ModelToMetres);
            BoundingBox box = patch.GetBoundingBox(true);
            foreach (MutableBoundary boundary in boundaries)
            {
                if (boundary.Id == host.Id) continue;
                if (boundary.Condition != BoundaryConditionKind.AdjacentZone &&
                    boundary.Condition != BoundaryConditionKind.AdjacentBuilding) continue;
                if (!GeometryAlgorithms.BoundingBoxesNear(box, boundary.Box, tolerance)) continue;
                Vector3d patchNormal = GeometryAlgorithms.MeanFaceNormal(patch.Faces[0], request.ToleranceModel);
                double normalAlignment = Math.Abs(Vector3d.Multiply(
                    patchNormal, boundary.Profile.MeanNormal));
                if (normalAlignment < 0.80) continue;
                double coincidence = GeometryAlgorithms.CoincidenceFraction(patch, boundary.Geometry, tolerance, false);
                if (coincidence >= 0.20) return true;
            }
            return false;
        }

        private static void AssignOpeningIds(List<MutableOpening> openings, double tolerance)
        {
            foreach (MutableOpening opening in openings)
            {
                if (string.IsNullOrWhiteSpace(opening.LayoutRevision))
                {
                    string orientationToken = string.Join(",", opening.AreaByOrientationM2
                        .OrderBy(x => x.Key)
                        .Select(x => $"{x.Key}:{x.Value:R}"));
                    opening.LayoutRevision = GeometryFingerprint.StableId(
                        "OLAY", opening.SourceId, opening.HostBoundaryId,
                        opening.AreaM2.ToString("R", CultureInfo.InvariantCulture), orientationToken);
                }
                opening.GeometryRevision = opening.Geometry != null && opening.Geometry.IsValid
                    ? GeometryFingerprint.ForGeometry(opening.Geometry, tolerance)
                    : GeometryFingerprint.StableId("GREV", opening.LayoutRevision, "PREVIEW_DEFERRED");
                // Stable opening identity follows the analytical layout. Preview tessellation may
                // change independently without invalidating thermal/solar ownership.
                opening.Id = GeometryFingerprint.StableId(
                    "OPN", opening.SourceId, opening.HostBoundaryId,
                    opening.FragmentIndex.ToString(CultureInfo.InvariantCulture), opening.LayoutRevision);
                opening.SurfaceElementId = GeometryFingerprint.StableId("SURF", opening.Id, opening.Kind.ToString().ToUpperInvariant());
            }
        }

        private static void MaterializeOpeningBreps(IReadOnlyList<MutableOpening> openings)
        {
            foreach (MutableOpening opening in openings)
            {
                if (opening.Geometry != null && opening.Geometry.IsValid) continue;
                if (opening.PreviewMesh == null || !opening.PreviewMesh.IsValid) continue;
                try
                {
                    Brep? materialized = Brep.CreateFromMesh(opening.PreviewMesh, true);
                    if (materialized != null && materialized.IsValid)
                        opening.Geometry = materialized;
                }
                catch { }
            }
        }

        private static IReadOnlyDictionary<string, Mesh> BuildOpeningPreviewMeshes(
            IReadOnlyList<MutableOpening> openings,
            IReadOnlyList<MutableBoundary> boundaries,
            double modelToMetres,
            double toleranceModel)
        {
            var result = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            var hosts = boundaries.ToDictionary(x => x.Id, StringComparer.Ordinal);
            var hostNormalReverseCache = new Dictionary<string, bool?>(StringComparer.Ordinal);
            // Preview-only stand-off. Analytical areas and solar/thermal ownership remain on the
            // source SurfaceDomain; only the viewport mesh is moved.  Hotfix6 deliberately does
            // NOT trust Mesh.Normals or the patch-average PreviewNormal for the sign of this
            // displacement.  Curved opening preview normals are reconstructed from the already
            // outward-oriented host BrepFace at each local triangle, with the owning zone solid
            // used once per host/opening as an independent sign check.
            double offset = modelToMetres > 0.0 ? 0.020 / modelToMetres : 0.0;
            double probe = modelToMetres > 0.0
                ? Math.Max(0.005 / modelToMetres, toleranceModel * 30.0)
                : Math.Max(toleranceModel * 30.0, 1.0e-7);

            foreach (MutableOpening opening in openings)
            {
                if (opening.PreviewMesh == null || !opening.PreviewMesh.IsValid) continue;
                Mesh mesh = opening.PreviewMesh.DuplicateMesh();
                if (offset > 0.0 &&
                    opening.Representation == OpeningRepresentationKind.CurvedAdaptiveMask &&
                    hosts.TryGetValue(opening.HostBoundaryId, out MutableBoundary? host) &&
                    host.Geometry != null && host.Geometry.IsValid && host.Geometry.Faces.Count > 0)
                {
                    try
                    {
                        if (!hostNormalReverseCache.TryGetValue(host.Id, out bool? reverseHostNormals))
                        {
                            reverseHostNormals = ResolveHostPreviewNormalReverse(
                                mesh, host, probe, toleranceModel);
                            hostNormalReverseCache[host.Id] = reverseHostNormals;
                        }
                        OffsetCurvedOpeningPreviewOutward(
                            mesh, host, offset, reverseHostNormals == true);
                    }
                    catch
                    {
                        // Preview must never invalidate a valid analytical model.  If local outward
                        // reconstruction fails, leave the mesh on its analytical host instead of
                        // applying an unverified average-normal translation that could move it
                        // inside the zone.
                    }
                }
                result[opening.Id] = mesh;
            }
            return result;
        }

        private static bool? ResolveHostPreviewNormalReverse(
            Mesh mesh,
            MutableBoundary host,
            double probeDistance,
            double tolerance)
        {
            if (mesh == null || !mesh.IsValid || mesh.Faces.Count == 0 ||
                host.Geometry == null || !host.Geometry.IsValid || host.Geometry.Faces.Count == 0 ||
                host.OwnerZoneGeometry == null || !host.OwnerZoneGeometry.IsSolid)
                return null;

            int samples = Math.Min(mesh.Faces.Count, 7);
            for (int sample = 0; sample < samples; sample++)
            {
                int faceIndex = samples == 1
                    ? 0
                    : (int)Math.Round(sample * (mesh.Faces.Count - 1.0) / (samples - 1.0));
                Point3d centroid = MeshFaceCentroid(mesh, mesh.Faces[faceIndex]);
                if (!TryNearestHostFaceNormal(host.Geometry, centroid, out Vector3d candidate)) continue;
                int direction = ProbeNormalDirection(
                    host.OwnerZoneGeometry, centroid, candidate, probeDistance, tolerance);
                if (direction == 0)
                    direction = ProbeNormalDirection(
                        host.OwnerZoneGeometry, centroid, candidate, probeDistance * 4.0, tolerance);
                if (direction > 0) return false;
                if (direction < 0) return true;
            }
            return null;
        }

        private static void OffsetCurvedOpeningPreviewOutward(
            Mesh mesh,
            MutableBoundary host,
            double offset,
            bool reverseHostNormals)
        {
            if (mesh == null || !mesh.IsValid || mesh.Faces.Count == 0 || host.Geometry.Faces.Count == 0) return;

            // The sign has already been resolved once for this host against the owning zone solid.
            // Local normals are still sampled independently from the host face for every preview
            // triangle, which is what keeps a concave/U-shaped facade spatially correct.
            var accumulated = new Vector3d[mesh.Vertices.Count];
            var weights = new int[mesh.Vertices.Count];
            for (int faceIndex = 0; faceIndex < mesh.Faces.Count; faceIndex++)
            {
                MeshFace face = mesh.Faces[faceIndex];
                Point3d centroid = MeshFaceCentroid(mesh, face);
                if (!TryNearestHostFaceNormal(host.Geometry, centroid, out Vector3d outward))
                {
                    outward = host.OutwardReferenceNormal;
                    if (!outward.IsValid || !outward.Unitize()) continue;
                    if (reverseHostNormals) outward.Reverse();
                }
                else if (reverseHostNormals)
                {
                    outward.Reverse();
                }

                Add(face.A, outward);
                Add(face.B, outward);
                Add(face.C, outward);
                if (face.IsQuad) Add(face.D, outward);
            }

            for (int i = 0; i < mesh.Vertices.Count; i++)
            {
                Vector3d outward = accumulated[i];
                if (weights[i] == 0 || !outward.IsValid || !outward.Unitize()) continue;
                Point3f v = mesh.Vertices[i];
                mesh.Vertices.SetVertex(
                    i,
                    v.X + outward.X * offset,
                    v.Y + outward.Y * offset,
                    v.Z + outward.Z * offset);
            }
            mesh.FaceNormals.ComputeFaceNormals();
            mesh.Normals.ComputeNormals();

            void Add(int vertexIndex, Vector3d normal)
            {
                if (vertexIndex < 0 || vertexIndex >= accumulated.Length) return;
                accumulated[vertexIndex] += normal;
                weights[vertexIndex]++;
            }
        }

        private static bool TryNearestHostFaceNormal(Brep hostGeometry, Point3d point, out Vector3d normal)
        {
            normal = Vector3d.Unset;
            if (hostGeometry == null || !hostGeometry.IsValid || hostGeometry.Faces.Count == 0) return false;

            // BC-02: a split/trimmed host may contain several BrepFaces. Using Faces[0] for all
            // preview triangles makes the stand-off direction dependent on Rhino face ordering and
            // can move windows on a different facade. Resolve the geometrically nearest real face
            // for every sampled point instead.
            double bestDistance = double.PositiveInfinity;
            Vector3d best = Vector3d.Unset;
            foreach (BrepFace face in hostGeometry.Faces)
            {
                double u;
                double v;
                if (!face.ClosestPoint(point, out u, out v)) continue;
                Point3d closest = face.PointAt(u, v);
                double distance = closest.DistanceTo(point);
                if (!double.IsFinite(distance) || distance >= bestDistance) continue;
                Vector3d candidate = face.NormalAt(u, v);
                if (face.OrientationIsReversed) candidate.Reverse();
                if (!candidate.IsValid || !candidate.Unitize()) continue;
                bestDistance = distance;
                best = candidate;
            }
            if (!best.IsValid || !best.Unitize()) return false;
            normal = best;
            return true;
        }

        private static int ProbeNormalDirection(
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

        private static Point3d MeshFaceCentroid(Mesh mesh, MeshFace face)
        {
            Point3f a = mesh.Vertices[face.A];
            Point3f b = mesh.Vertices[face.B];
            Point3f c = mesh.Vertices[face.C];
            if (!face.IsQuad)
                return new Point3d((a.X + b.X + c.X) / 3.0, (a.Y + b.Y + c.Y) / 3.0, (a.Z + b.Z + c.Z) / 3.0);
            Point3f d = mesh.Vertices[face.D];
            return new Point3d((a.X + b.X + c.X + d.X) / 4.0, (a.Y + b.Y + c.Y + d.Y) / 4.0, (a.Z + b.Z + c.Z + d.Z) / 4.0);
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<BoundaryRole, Mesh>> BuildBoundaryRolePreviewMeshes(
            IReadOnlyList<MutableBoundary> boundaries,
            bool enabled)
        {
            var result = new Dictionary<string, IReadOnlyDictionary<BoundaryRole, Mesh>>(StringComparer.Ordinal);
            if (!enabled) return result;

            foreach (MutableBoundary boundary in boundaries)
            {
                if (boundary.Condition != BoundaryConditionKind.Outdoors ||
                    boundary.SurfaceDomainKind != SurfaceDomainKind.CurvedAdaptive ||
                    boundary.Profile.Runtime == null)
                    continue;

                int roleCount = 0;
                if (boundary.GrossWallLikeAreaM2 > 1.0e-9) roleCount++;
                if (boundary.GrossRoofLikeAreaM2 > 1.0e-9) roleCount++;
                if (boundary.GrossFloorLikeAreaM2 > 1.0e-9) roleCount++;
                if (roleCount <= 1) continue;

                var byRole = new Dictionary<BoundaryRole, Mesh>();
                foreach (BoundaryRole role in new[] { BoundaryRole.Wall, BoundaryRole.Roof, BoundaryRole.Floor })
                {
                    Mesh? mesh = GeometryAlgorithms.CreateRolePreviewMesh(boundary.Profile, role);
                    if (mesh != null && mesh.IsValid)
                        byRole[role] = mesh;
                }
                if (byRole.Count > 0) result[boundary.Id] = byRole;
            }
            return result;
        }

        private static void FinalizeBoundaryAreas(
            List<MutableBoundary> boundaries,
            IReadOnlyList<MutableOpening> openings,
            double modelToMetres,
            int orientationBandCount,
            List<ValidationMessage> validation)
        {
            var openingsByHost = openings
                .GroupBy(x => x.HostBoundaryId, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);
            foreach (MutableBoundary boundary in boundaries)
            {
                openingsByHost.TryGetValue(boundary.Id, out MutableOpening[]? hosted);
                hosted ??= Array.Empty<MutableOpening>();
                boundary.OpeningIds = hosted.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                boundary.WallOpeningAreaM2 = hosted.Where(x => x.Kind == SurfaceElementKind.Window).Sum(x => x.AreaM2);
                boundary.RoofOpeningAreaM2 = hosted.Where(x => x.Kind == SurfaceElementKind.Rooflight).Sum(x => x.AreaM2);
                boundary.OpeningAreaM2 = boundary.WallOpeningAreaM2 + boundary.RoofOpeningAreaM2;

                // Hotfix8: transparent ownership is role-aware. Facade windows consume only the
                // wall-like partition; rooflights consume only the roof-like partition. Floor and
                // soffit partitions remain opaque and cannot host transparent openings.
                boundary.NetWallOpaqueAreaM2 = Math.Max(0.0, boundary.GrossWallLikeAreaM2 - boundary.WallOpeningAreaM2);
                boundary.NetRoofOpaqueAreaM2 = Math.Max(0.0, boundary.GrossRoofLikeAreaM2 - boundary.RoofOpeningAreaM2);
                boundary.NetFloorOpaqueAreaM2 = boundary.GrossFloorLikeAreaM2;
                boundary.NetOpaqueAreaM2 = boundary.NetWallOpaqueAreaM2 +
                                           boundary.NetRoofOpaqueAreaM2 +
                                           boundary.NetFloorOpaqueAreaM2;

                var wallOpeningOrientationRaw = hosted
                    .Where(x => x.Kind == SurfaceElementKind.Window)
                    .SelectMany(x => x.AreaByOrientationM2)
                    .Where(x => x.Key != OrientationSector.Horizontal)
                    .GroupBy(x => x.Key)
                    .ToDictionary(x => x.Key, x => x.Sum(y => y.Value));
                var allOpeningOrientationRaw = new Dictionary<OrientationSector, double>(wallOpeningOrientationRaw);
                if (boundary.RoofOpeningAreaM2 > 1.0e-12)
                    allOpeningOrientationRaw[OrientationSector.Horizontal] = boundary.RoofOpeningAreaM2;
                boundary.OpeningAreaByOrientationM2 = boundary.OpeningAreaM2 > 1.0e-12
                    ? SurfaceAreaMath.NormalizeOrientationAreas(allOpeningOrientationRaw, boundary.OpeningAreaM2)
                        .ToDictionary(x => x.Key, x => x.Value)
                    : new Dictionary<OrientationSector, double>();

                IReadOnlyDictionary<OrientationSector, double> normalizedWallOpeningOrientation =
                    boundary.WallOpeningAreaM2 > 1.0e-12
                        ? SurfaceAreaMath.NormalizeOrientationAreas(wallOpeningOrientationRaw, boundary.WallOpeningAreaM2)
                        : new Dictionary<OrientationSector, double>();
                boundary.NetWallAreaByOrientationM2 = SurfaceAreaMath.SubtractOrientationAreas(
                        boundary.GrossWallAreaByOrientationM2,
                        normalizedWallOpeningOrientation,
                        boundary.NetWallOpaqueAreaM2)
                    .ToDictionary(x => x.Key, x => x.Value);

                // Whole-domain orientation is only a compatibility summary. Role-specific
                // partitions are authoritative; roof/floor remain represented as Horizontal.
                var wholeNetOrientationRaw = new Dictionary<OrientationSector, double>(boundary.NetWallAreaByOrientationM2);
                double horizontalNet = boundary.NetRoofOpaqueAreaM2 + boundary.NetFloorOpaqueAreaM2;
                if (horizontalNet > 1.0e-12)
                    wholeNetOrientationRaw[OrientationSector.Horizontal] = horizontalNet;
                boundary.NetOpaqueAreaByOrientationM2 = SurfaceAreaMath.NormalizeOrientationAreas(
                        wholeNetOrientationRaw,
                        boundary.NetOpaqueAreaM2)
                    .ToDictionary(x => x.Key, x => x.Value);

                boundary.OpeningAreaByDirectionalBandM2 = hosted
                    .Where(x => x.Kind == SurfaceElementKind.Window)
                    .SelectMany(x => x.AreaByDirectionalBandM2)
                    .GroupBy(x => x.Key)
                    .ToDictionary(x => x.Key, x => x.Sum(y => y.Value));
                var netDirectionalRaw = boundary.GrossAreaByDirectionalBandM2.Keys
                    .Union(boundary.OpeningAreaByDirectionalBandM2.Keys)
                    .Distinct()
                    .ToDictionary(
                        x => x,
                        x => Math.Max(0.0,
                            (boundary.GrossAreaByDirectionalBandM2.TryGetValue(x, out var g) ? g : 0.0) -
                            (boundary.OpeningAreaByDirectionalBandM2.TryGetValue(x, out var o) ? o : 0.0)));
                boundary.NetOpaqueAreaByDirectionalBandM2 = SurfaceAreaMath.NormalizeDirectionalAreas(
                        netDirectionalRaw,
                        boundary.NetWallOpaqueAreaM2,
                        orientationBandCount)
                    .ToDictionary(x => x.BandIndex, x => x.AreaM2);

                if (boundary.WallOpeningAreaM2 > boundary.GrossWallLikeAreaM2 + 0.01)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_OPENING_AREA_EXCEEDS_WALL_SUBDOMAIN",
                        $"Facade windows {boundary.WallOpeningAreaM2:F2} m² exceed the wall-like host subdomain {boundary.GrossWallLikeAreaM2:F2} m².",
                        boundary.Id));
                }
                if (boundary.RoofOpeningAreaM2 > boundary.GrossRoofLikeAreaM2 + 0.01)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ROOFLIGHT_AREA_EXCEEDS_ROOF_SUBDOMAIN",
                        $"Rooflights {boundary.RoofOpeningAreaM2:F2} m² exceed the roof-like host subdomain {boundary.GrossRoofLikeAreaM2:F2} m².",
                        boundary.Id));
                }
                foreach (var part in boundary.OpeningAreaByOrientationM2)
                {
                    double gross = part.Key == OrientationSector.Horizontal
                        ? boundary.GrossRoofLikeAreaM2
                        : (boundary.GrossWallAreaByOrientationM2.TryGetValue(part.Key, out var value) ? value : 0.0);
                    if (part.Value > gross + 0.02)
                    {
                        string code = part.Key == OrientationSector.Horizontal
                            ? "BC_ROOFLIGHT_ORIENTATION_EXCEEDS_ROOF_SUBDOMAIN"
                            : "BC_OPENING_ORIENTATION_EXCEEDS_WALL_SUBDOMAIN";
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Error,
                            code,
                            $"{boundary.Id}/{part.Key}: transparent opening area {part.Value:F2} m² exceeds the compatible host-role area {gross:F2} m² in the same orientation sector.",
                            boundary.Id));
                    }
                }

                double roleGross = boundary.GrossWallLikeAreaM2 + boundary.GrossRoofLikeAreaM2 + boundary.GrossFloorLikeAreaM2;
                if (Math.Abs(roleGross - boundary.GrossAreaM2) > 1.0e-7 * Math.Max(1.0, boundary.GrossAreaM2))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_ROLE_GROSS_AREA_CLOSURE",
                        $"{boundary.Id}: wall/roof/floor gross partitions sum to {roleGross:R} m² instead of {boundary.GrossAreaM2:R} m².",
                        boundary.Id));
                }
                double closure = boundary.NetOpaqueAreaM2 + boundary.OpeningAreaM2 - boundary.GrossAreaM2;
                if (Math.Abs(closure) > 1.0e-7 * Math.Max(1.0, boundary.GrossAreaM2))
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_SURFACE_AREA_CLOSURE",
                        $"{boundary.Id}: gross/opening/net analytical area closure residual is {closure:R} m².",
                        boundary.Id));
                }
            }
        }

        private static SurfaceBuildResult BuildSurfaceElements(
            RhinoBuildingCreatorRequest request,
            List<MutableBoundary> boundaries,
            List<MutableOpening> openings,
            List<ValidationMessage> validation)
        {
            var result = new SurfaceBuildResult();
            var boundaryById = boundaries.ToDictionary(x => x.Id, StringComparer.Ordinal);
            var openingsByHost = openings
                .GroupBy(x => x.HostBoundaryId, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);

            foreach (MutableOpening opening in openings)
            {
                MutableBoundary host = boundaryById[opening.HostBoundaryId];
                var element = new SurfaceElementRecord
                {
                    SurfaceElementId = opening.SurfaceElementId,
                    ParentBoundaryId = host.Id,
                    BuildingId = host.BuildingId,
                    StoreyId = host.StoreyId,
                    ZoneId = host.ZoneId,
                    GeometryRevision = opening.GeometryRevision,
                    SurfaceDomainId = opening.SurfaceDomainId,
                    Kind = opening.Kind,
                    Condition = host.Condition,
                    AreaM2 = opening.AreaM2,
                    TiltDegrees = opening.TiltDegrees,
                    AzimuthDegrees = opening.AzimuthDegrees,
                    AreaByOrientationM2 = new Dictionary<OrientationSector, double>(opening.AreaByOrientationM2),
                    DirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        opening.AreaByDirectionalBandM2,
                        opening.AreaM2,
                        request.Settings.ComputationalBandCount)
                };
                result.Elements.Add(element);
                if (opening.Geometry != null && opening.Geometry.IsValid)
                {
                    result.Geometry[element.SurfaceElementId] = opening.Geometry;
                    if (request.GenerateSolarTargets)
                        result.SolarGeometry[element.SurfaceElementId] = opening.Geometry;
                }
            }

            foreach (MutableBoundary boundary in boundaries)
            {
                openingsByHost.TryGetValue(boundary.Id, out MutableOpening[]? hosted);
                hosted ??= Array.Empty<MutableOpening>();

                int opaqueRoleCount = 0;
                if (boundary.NetWallOpaqueAreaM2 > 1.0e-9) opaqueRoleCount++;
                if (boundary.NetRoofOpaqueAreaM2 > 1.0e-9) opaqueRoleCount++;
                if (boundary.NetFloorOpaqueAreaM2 > 1.0e-9) opaqueRoleCount++;

                AddOpaqueRole(
                    boundary,
                    BoundaryRole.Wall,
                    SurfaceElementKind.OpaqueWall,
                    boundary.NetWallOpaqueAreaM2,
                    boundary.WallTiltDegrees,
                    boundary.WallAzimuthDegrees,
                    boundary.NetWallAreaByOrientationM2,
                    boundary.NetOpaqueAreaByDirectionalBandM2,
                    opaqueRoleCount,
                    hosted.Length);
                AddOpaqueRole(
                    boundary,
                    BoundaryRole.Roof,
                    SurfaceElementKind.OpaqueRoof,
                    boundary.NetRoofOpaqueAreaM2,
                    boundary.RoofTiltDegrees,
                    boundary.RoofAzimuthDegrees,
                    HorizontalArea(boundary.NetRoofOpaqueAreaM2),
                    new Dictionary<int, double>(),
                    opaqueRoleCount,
                    hosted.Length);
                AddOpaqueRole(
                    boundary,
                    BoundaryRole.Floor,
                    SurfaceElementKind.OpaqueFloor,
                    boundary.NetFloorOpaqueAreaM2,
                    boundary.FloorTiltDegrees,
                    boundary.FloorAzimuthDegrees,
                    HorizontalArea(boundary.NetFloorOpaqueAreaM2),
                    new Dictionary<int, double>(),
                    opaqueRoleCount,
                    hosted.Length);

                boundary.SurfaceElementIds.AddRange(hosted.Select(x => x.SurfaceElementId));
            }
            return result;

            Dictionary<OrientationSector, double> HorizontalArea(double area)
                => area > 1.0e-12
                    ? new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = area }
                    : new Dictionary<OrientationSector, double>();

            void AddOpaqueRole(
                MutableBoundary boundary,
                BoundaryRole role,
                SurfaceElementKind kind,
                double netAreaM2,
                double tiltDegrees,
                double azimuthDegrees,
                IReadOnlyDictionary<OrientationSector, double> netOrientation,
                IReadOnlyDictionary<int, double> netDirectional,
                int opaqueRoleCount,
                int hostedOpeningCount)
            {
                if (netAreaM2 <= 1.0e-9) return;
                string roleToken = role.ToString().ToUpperInvariant();
                string revision = GeometryFingerprint.StableId(
                    "AREV",
                    boundary.SurfaceDomainRevision,
                    "OPAQUE_" + roleToken,
                    netAreaM2.ToString("R", CultureInfo.InvariantCulture),
                    string.Join(",", netOrientation.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value:R}")));
                string id = GeometryFingerprint.StableId("SURF", boundary.Id, "OPAQUE_" + roleToken, revision);
                var element = new SurfaceElementRecord
                {
                    SurfaceElementId = id,
                    ParentBoundaryId = boundary.Id,
                    BuildingId = boundary.BuildingId,
                    StoreyId = boundary.StoreyId,
                    ZoneId = boundary.ZoneId,
                    GeometryRevision = revision,
                    SurfaceDomainId = boundary.SurfaceDomainId,
                    Kind = kind,
                    Condition = boundary.Condition,
                    AreaM2 = netAreaM2,
                    TiltDegrees = tiltDegrees,
                    AzimuthDegrees = azimuthDegrees,
                    AreaByOrientationM2 = new Dictionary<OrientationSector, double>(netOrientation),
                    DirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        netDirectional,
                        role == BoundaryRole.Wall ? netAreaM2 : 0.0,
                        request.Settings.ComputationalBandCount)
                };
                result.Elements.Add(element);

                // One boundary Brep cannot geometrically represent multiple local role partitions.
                // Re-use it only for a single-role domain.  For an explicitly connected Surface
                // Geometry output, a mixed curved domain is materialized lazily from the already
                // cached role cells; this does not participate in calculation area semantics.
                if (opaqueRoleCount == 1)
                {
                    // The boundary Brep remains the complete *gross* facade, even when its
                    // analytical opaque area has already been reduced by openings. Preserve
                    // it for general viewport diagnostics, but never pass gross geometry as
                    // a *net opaque* solar target: doing so creates phantom opaque area and
                    // an overlapping opening/opaque shading receiver (WWR < 1 discontinuity).
                    result.Geometry[id] = boundary.Geometry;
                    if (request.GenerateSolarTargets && hostedOpeningCount == 0)
                        result.SolarGeometry[id] = boundary.Geometry;
                }
                else if (request.MaterializeSurfaceElementBreps)
                {
                    Mesh? roleMesh = GeometryAlgorithms.CreateRolePreviewMesh(boundary.Profile, role);
                    if (roleMesh != null && roleMesh.IsValid)
                    {
                        try
                        {
                            Brep? roleBrep = Brep.CreateFromMesh(roleMesh, true);
                            if (roleBrep != null && roleBrep.IsValid)
                            {
                                result.Geometry[id] = roleBrep;
                                if (request.GenerateSolarTargets && hostedOpeningCount == 0)
                                    result.SolarGeometry[id] = roleBrep;
                            }
                        }
                        catch { }
                    }
                    if (!result.Geometry.ContainsKey(id))
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Warning,
                            "BC_ROLE_PREVIEW_DEFERRED",
                            $"{boundary.Id}/{role}: analytical role partition is valid but role-specific Surface Geometry could not be materialized.",
                            boundary.Id));
                    }
                }
                if (request.GenerateSolarTargets && hostedOpeningCount > 0)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Warning,
                        "BC_SOLAR_OPAQUE_RESIDUAL_GEOMETRY_DEFERRED",
                        $"{boundary.Id}/{role}: {hostedOpeningCount} opening(s) reduce the analytical opaque area to {netAreaM2:F3} m². The uncut gross-host Brep cannot be reused as a net-opaque solar target; residual geometry is deferred until a trim-exact opening subtraction is available. Analytical opaque areas remain valid.",
                        boundary.Id));
                }
                boundary.SurfaceElementIds.Add(id);
            }
        }

        private static string BuildModelId(IReadOnlyList<MutableBuilding> buildings, IReadOnlyList<MutableZone> zones)
        {
            string source = string.Join("|", buildings.Select(x => x.GeometryRevision).OrderBy(x => x)) + "||" +
                            string.Join("|", zones.Select(x => x.GeometryRevision).OrderBy(x => x));
            return GeometryFingerprint.StableId("MODEL", source);
        }

        private static (double? WidthM, double? HeightM) ResolveOpeningDimensionsMetres(
            Brep? geometry,
            double modelToMetres)
        {
            if (geometry == null || !geometry.IsValid || !(modelToMetres > 0.0) || !double.IsFinite(modelToMetres))
                return (null, null);

            if (geometry.Faces.Count <= 0)
                return (null, null);
            if (!geometry.Faces[0].TryGetPlane(out Plane plane))
                return (null, null);

            Vector3d normal = plane.Normal;
            if (!normal.Unitize())
                return (null, null);

            // Height follows the projection of global vertical into the opening plane.
            // Width is the orthogonal in-plane horizontal axis. This is independent of
            // project north and therefore remains valid after azimuth normalization.
            Vector3d heightAxis = Vector3d.ZAxis - normal * Vector3d.Multiply(Vector3d.ZAxis, normal);
            if (!heightAxis.Unitize())
            {
                // Horizontal rooflights do not have a unique vertical in-plane axis. Keep
                // a deterministic plane basis; shading consumers may still use the extents.
                heightAxis = plane.YAxis;
                if (!heightAxis.Unitize()) return (null, null);
            }
            Vector3d widthAxis = Vector3d.CrossProduct(heightAxis, normal);
            if (!widthAxis.Unitize())
            {
                widthAxis = plane.XAxis;
                if (!widthAxis.Unitize()) return (null, null);
            }

            Point3d[] points = geometry.Vertices.Select(v => v.Location).ToArray();
            if (points.Length < 3)
                points = geometry.GetBoundingBox(true).GetCorners();
            if (points.Length < 3)
                return (null, null);

            Point3d origin = plane.Origin;
            double minW = double.PositiveInfinity, maxW = double.NegativeInfinity;
            double minH = double.PositiveInfinity, maxH = double.NegativeInfinity;
            foreach (Point3d point in points)
            {
                Vector3d delta = point - origin;
                double w = Vector3d.Multiply(delta, widthAxis);
                double h = Vector3d.Multiply(delta, heightAxis);
                minW = Math.Min(minW, w); maxW = Math.Max(maxW, w);
                minH = Math.Min(minH, h); maxH = Math.Max(maxH, h);
            }

            double widthM = (maxW - minW) * modelToMetres;
            double heightM = (maxH - minH) * modelToMetres;
            return widthM > 1.0e-6 && heightM > 1.0e-6 && double.IsFinite(widthM) && double.IsFinite(heightM)
                ? (widthM, heightM)
                : (null, null);
        }

        private static BuildingModelSnapshot BuildSnapshot(
            string modelId,
            List<MutableBuilding> buildings,
            List<MutableZone> zones,
            List<MutableBoundary> boundaries,
            List<MutableOpening> openings,
            List<SurfaceElementRecord> elements,
            List<ValidationMessage> validation,
            Dictionary<string, double> timings,
            double groundElevationModel,
            double modelToMetres,
            int orientationBandCount)
        {
            var storeys = zones.GroupBy(x => x.StoreyId).Select(g => new StoreyRecord
            {
                StoreyId = g.Key,
                BuildingId = g.First().BuildingId,
                LevelIndex = g.First().LevelIndex,
                BottomElevationM = g.Min(x => x.Box.Min.Z) * modelToMetres,
                TopElevationM = g.Max(x => x.Box.Max.Z) * modelToMetres,
                ZoneIds = g.Select(x => x.Id).OrderBy(x => x).ToArray()
            }).OrderBy(x => x.BuildingId).ThenBy(x => x.LevelIndex).ToArray();

            GroundContactRegionRecord[] groundContactRegions = BuildGroundContactRegions(
                buildings, boundaries, groundElevationModel, modelToMetres);
            AnalyticalJunctionRecord[] analyticalJunctions = BuildAnalyticalJunctions(
                buildings, boundaries, openings, groundContactRegions, modelToMetres);

            return new BuildingModelSnapshot
            {
                ComponentVersion = Version,
                ModelId = modelId,
                GroundElevationM = groundElevationModel * modelToMetres,
                Buildings = buildings.Select(b => new BuildingRecord
                {
                    BuildingId = b.Id,
                    ExternalKey = b.ExternalKey,
                    GeometryRevision = b.GeometryRevision,
                    VolumeM3 = b.VolumeM3,
                    StoreyIds = storeys.Where(x => x.BuildingId == b.Id).Select(x => x.StoreyId).ToArray(),
                    ZoneIds = zones.Where(x => x.BuildingId == b.Id).Select(x => x.Id).ToArray()
                }).ToArray(),
                Storeys = storeys,
                Zones = zones.Select(z => new ZoneRecord
                {
                    ZoneId = z.Id,
                    BuildingId = z.BuildingId,
                    StoreyId = z.StoreyId,
                    ExternalKey = z.ExternalKey,
                    SourceGroup = z.SourceGroup,
                    GeometryRevision = z.GeometryRevision,
                    LevelIndex = z.LevelIndex,
                    ComponentIndex = z.ComponentIndex,
                    Automatic = z.Automatic,
                    VolumeM3 = z.VolumeM3,
                    FloorAreaM2 = z.FloorAreaM2,
                    FloorAreaResolutionMethod = z.FloorAreaResolutionMethod,
                    FloorAreaIsApproximate = z.FloorAreaIsApproximate,
                    FloorAreaSupportCellCount = z.FloorAreaSupportCellCount,
                    BoundaryIds = boundaries.Where(x => x.ZoneId == z.Id).Select(x => x.Id).OrderBy(x => x).ToArray(),
                    OpeningIds = openings.Where(x => x.ZoneId == z.Id).Select(x => x.Id).OrderBy(x => x).ToArray()
                }).ToArray(),
                Boundaries = boundaries.Select(b => new BoundaryRecord
                {
                    BoundaryId = b.Id,
                    BuildingId = b.BuildingId,
                    StoreyId = b.StoreyId,
                    ZoneId = b.ZoneId,
                    GeometryRevision = b.GeometryRevision,
                    Role = b.Role,
                    Condition = b.Condition,
                    ThermalTreatment = b.ThermalTreatment,
                    AdjacentZoneId = b.AdjacentZoneId,
                    AdjacentBuildingId = b.AdjacentBuildingId,
                    PairId = b.PairId,
                    GrossAreaM2 = b.GrossAreaM2,
                    OpeningAreaM2 = b.OpeningAreaM2,
                    NetOpaqueAreaM2 = b.NetOpaqueAreaM2,
                    SurfaceDomainId = b.SurfaceDomainId,
                    SurfaceDomainRevision = b.SurfaceDomainRevision,
                    SurfaceDomainKind = b.SurfaceDomainKind,
                    OpeningAreaByOrientationM2 = new Dictionary<OrientationSector, double>(b.OpeningAreaByOrientationM2),
                    NetOpaqueAreaByOrientationM2 = new Dictionary<OrientationSector, double>(b.NetOpaqueAreaByOrientationM2),
                    TiltDegrees = b.Profile.TiltDegrees,
                    AzimuthDegrees = b.Profile.AzimuthDegrees,
                    WallLikeAreaM2 = b.GrossWallLikeAreaM2,
                    RoofLikeAreaM2 = b.GrossRoofLikeAreaM2,
                    FloorLikeAreaM2 = b.GrossFloorLikeAreaM2,
                    MinimumElevationM = b.Box.Min.Z * modelToMetres,
                    MaximumElevationM = b.Box.Max.Z * modelToMetres,
                    PrimaryOrientation = b.Profile.PrimarySector,
                    AreaByOrientationM2 = new Dictionary<OrientationSector, double>(b.GrossAreaByOrientationM2),
                    OpeningIds = b.OpeningIds.ToArray(),
                    SurfaceElementIds = b.SurfaceElementIds.ToArray()
                }).ToArray(),
                GroundContactRegions = groundContactRegions,
                AnalyticalJunctions = analyticalJunctions,
                SurfaceDomains = boundaries.Select(b => new SurfaceDomainRecord
                {
                    SurfaceDomainId = b.SurfaceDomainId,
                    BoundaryId = b.Id,
                    GeometryRevision = b.GeometryRevision,
                    DomainRevision = b.SurfaceDomainRevision,
                    SolarGridIdentitySeed = GeometryFingerprint.StableId("SGRID", b.SurfaceDomainRevision),
                    Kind = b.SurfaceDomainKind,
                    GrossAreaM2 = b.GrossAreaM2,
                    SpatialGridMaterialized = false,
                    ComputationalCellsCached = b.Profile.Runtime != null && b.Profile.Runtime.Cells.Count > 0,
                    ComputationalCellCount = b.Profile.Runtime?.Cells.Count ?? 0,
                    AreaByOrientationM2 = new Dictionary<OrientationSector, double>(b.GrossAreaByOrientationM2),
                    DirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        b.GrossAreaByDirectionalBandM2,
                        b.GrossWallLikeAreaM2,
                        orientationBandCount),
                    RolePartitions = BuildRolePartitions(b, orientationBandCount)
                }).ToArray(),
                Openings = openings.Select(o =>
                {
                    var dimensions = ResolveOpeningDimensionsMetres(o.Geometry, modelToMetres);
                    return new OpeningRecord
                    {
                    OpeningId = o.Id,
                    SourceOpeningId = o.SourceId,
                    SourceAreaM2 = o.SourceAreaM2,
                    FragmentIndex = o.FragmentIndex,
                    BuildingId = o.BuildingId,
                    StoreyId = o.StoreyId,
                    ZoneId = o.ZoneId,
                    HostBoundaryId = o.HostBoundaryId,
                    SurfaceElementId = o.SurfaceElementId,
                    GeometryRevision = o.GeometryRevision,
                    LayoutRevision = o.LayoutRevision,
                    SurfaceDomainId = o.SurfaceDomainId,
                    Representation = o.Representation,
                    Kind = o.Kind,
                    Manual = o.Manual,
                    AreaM2 = o.AreaM2,
                    TiltDegrees = o.TiltDegrees,
                    AzimuthDegrees = o.AzimuthDegrees,
                    AreaByOrientationM2 = new Dictionary<OrientationSector, double>(o.AreaByOrientationM2),
                    WidthM = dimensions.WidthM,
                    HeightM = dimensions.HeightM,
                    DirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        o.AreaByDirectionalBandM2,
                        o.AreaM2,
                        orientationBandCount)
                    };
                }).ToArray(),
                SurfaceElements = elements.ToArray(),
                UnzonedVolumes = buildings.SelectMany(x => x.Unzoned).Select(x => new UnzonedVolumeRecord
                {
                    UnzonedVolumeId = x.Id,
                    BuildingId = x.BuildingId,
                    GeometryRevision = x.GeometryRevision,
                    Reason = x.Reason,
                    VolumeM3 = x.VolumeM3
                }).ToArray(),
                Validation = validation.ToArray(),
                TimingsSeconds = new Dictionary<string, double>(timings)
            };
        }

        /// <summary>Rebuild condition-dependent geometry records after a manual classification edit.
        /// The original gross boundary Breps, not area proxies or preview meshes, are authoritative.</summary>
        public static void RebuildManualBoundaryDerivedGeometry(BuildingModelSnapshot model,
            IReadOnlyDictionary<string, Brep> grossGeometry, IReadOnlyDictionary<string, Brep> openingGeometry,
            IReadOnlyDictionary<string,Vector3d> normals, double modelToMetres, double gapMetres, double tolerance, IReadOnlyList<AnalyticalJunctionRecord> originalJunctions)
        {
            if (!(modelToMetres > 0) || !double.IsFinite(modelToMetres)) throw new ArgumentException("Missing original model unit scale.");
            var buildings = model.Buildings.Select(b => new MutableBuilding { Id=b.BuildingId }).ToList();
            var boundaries = new List<MutableBoundary>();
            foreach(var b in model.Boundaries)
            {
                if(!grossGeometry.TryGetValue(b.BoundaryId,out var g) || !g.IsValid) throw new InvalidOperationException("Missing original gross boundary geometry: " + b.BoundaryId);
                var area=AreaMassProperties.Compute(g)?.Area*modelToMetres*modelToMetres ?? 0.0;
                if(Math.Abs(area-b.GrossAreaM2)>Math.Max(0.01,b.GrossAreaM2*0.001)) throw new InvalidOperationException("Gross geometry area mismatch: "+b.BoundaryId);
                boundaries.Add(new MutableBoundary { Id=b.BoundaryId,BuildingId=b.BuildingId,ZoneId=b.ZoneId,Geometry=g,Box=g.GetBoundingBox(true),Condition=b.Condition,Role=b.Role,GrossWallLikeAreaM2=b.WallLikeAreaM2,GrossRoofLikeAreaM2=b.RoofLikeAreaM2,GrossFloorLikeAreaM2=b.FloorLikeAreaM2 });
            }
            // New manually linked faces must be a strict full-face convex planar match.
            // Matching by area alone or sampled coverage is not sufficient.
            foreach(var group in model.Boundaries.Where(x=>x.PairId.StartsWith("BC_MANUAL_PAIR_",StringComparison.Ordinal)).GroupBy(x=>x.PairId))
            {
                var sides=group.ToArray();
                if(sides.Length!=2 || !FullManualContact(grossGeometry[sides[0].BoundaryId],grossGeometry[sides[1].BoundaryId],normals[sides[0].BoundaryId],normals[sides[1].BoundaryId],gapMetres/modelToMetres,tolerance))
                    throw new InvalidOperationException("Manual pair is not a full opposing planar contact within AdjacencyGap: "+group.Key+". Split irregular/partial interfaces in Building Creator first.");
            }
            var openings=model.Openings.Select(o=>new MutableOpening { Id=o.OpeningId,BuildingId=o.BuildingId,ZoneId=o.ZoneId,HostBoundaryId=o.HostBoundaryId,Geometry=openingGeometry.TryGetValue(o.OpeningId,out var g)?g:null }).ToList();
            var ground=BuildGroundContactRegions(buildings,boundaries,model.GroundElevationM/modelToMetres,modelToMetres);
            if(ground.Any(r=>!(r.ExposedPerimeterM>0)))throw new InvalidOperationException("Ground region has no resolved analytical perimeter.");
            var junctions=BuildAnalyticalJunctions(buildings,boundaries,openings,ground,modelToMetres);
            model.GroundContactRegions=ground;
            // Hosting an opening is prohibited for changed boundaries. Retain the source's
            // exact opening-junction inventory rather than lose it when previews are lazy.
            model.AnalyticalJunctions=junctions.Where(j=>j.Topology!=AnalyticalJunctionTopologyKind.OpeningExternalWall)
                .Concat(originalJunctions.Where(j=>j.Topology==AnalyticalJunctionTopologyKind.OpeningExternalWall)).OrderBy(j=>j.BuildingId,StringComparer.Ordinal).ThenBy(j=>j.Topology).ThenBy(j=>j.JunctionId,StringComparer.Ordinal).ToArray();
        }

        private static bool FullManualContact(Brep a,Brep b,Vector3d na,Vector3d nb,double gap,double tol)
        {
            if(!double.IsFinite(gap)||gap<0||!double.IsFinite(tol)||tol<=0||a.Faces.Count!=1||b.Faces.Count!=1||!na.Unitize()||!nb.Unitize())return false;
            if(Vector3d.Multiply(na,nb)>-0.999999)return false;
            var eps=Math.Max(tol*1e-5,1e-10);
            if(!a.Faces[0].TryGetPlane(out var pa,eps)||!b.Faces[0].TryGetPlane(out var pb,eps))return false;
            if(Math.Abs(Vector3d.Multiply(pa.Normal,pb.Normal))<0.999999 || Math.Abs(Vector3d.Multiply(na,pa.Normal))<0.999999 || Math.Abs(Vector3d.Multiply(nb,pb.Normal))<0.999999)return false;
            var separation=Vector3d.Multiply(pb.Origin-pa.Origin,na);
            if(separation < -tol || separation>gap+tol)return false;
            bool Polygon(Brep brep,out List<HorizontalContactMath.Point> points)
            {
                points=new();var face=brep.Faces[0];if(face.Loops.Count!=1)return false;
                var curve=face.Loops[0].To3dCurve();if(curve==null||!curve.IsClosed)return false;
                if(!curve.TryGetPolyline(out Polyline line))
                {
                    var segments=curve.DuplicateSegments();if(segments==null||segments.Length<3||segments.Any(c=>!c.IsLinear(eps)))return false;
                    line=new Polyline(segments.Select(c=>c.PointAtStart).Concat(new[]{segments[^1].PointAtEnd}));
                }
                if(!line.IsClosed)return false;
                return HorizontalContactMath.TryConvex(line.Select(p=>new HorizontalContactMath.Point(Vector3d.Multiply(p-pa.Origin,pa.XAxis),Vector3d.Multiply(p-pa.Origin,pa.YAxis))),eps,out points);
            }
            if(!Polygon(a,out var ap)||!Polygon(b,out var bp))return false;
            var areaA=GeometryAlgorithms.SafeArea(a);var areaB=GeometryAlgorithms.SafeArea(b);
            var allowed=Math.Max(tol*tol,Math.Max(areaA,areaB)*1e-8);
            var contact=HorizontalContactMath.Partition(ap,bp,eps,out var residualA);
            HorizontalContactMath.Partition(bp,ap,eps,out var residualB);
            var overlap=Math.Abs(HorizontalContactMath.SignedArea(contact));
            return residualA.Count==0&&residualB.Count==0&&overlap>tol*tol&&Math.Abs(overlap-areaA)<=allowed&&Math.Abs(overlap-areaB)<=allowed;
        }

        private static GroundContactRegionRecord[] BuildGroundContactRegions(
            List<MutableBuilding> buildings,
            List<MutableBoundary> boundaries,
            double groundElevationModel,
            double modelToMetres)
        {
            const double zGroupingToleranceModel = 1.0e-5;
            double KeyZ(double z) => Math.Round(z / zGroupingToleranceModel) * zGroupingToleranceModel;

            var result = new List<GroundContactRegionRecord>();
            foreach (MutableBuilding building in buildings.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                MutableBoundary[] groundFloors = boundaries
                    .Where(x => x.BuildingId == building.Id
                        && x.Condition == BoundaryConditionKind.Ground
                        && x.GrossFloorLikeAreaM2 > 1.0e-12)
                    .ToArray();

                foreach (var levelGroup in groundFloors.GroupBy(x => KeyZ(x.Box.Min.Z)).OrderBy(x => x.Key))
                {
                    MutableBoundary[] floorBoundaries = levelGroup.ToArray();
                    double areaM2 = floorBoundaries.Sum(x => x.GrossFloorLikeAreaM2);
                    if (!(areaM2 > 1.0e-9)) continue;

                    double perimeterModel = AnalyticalExposedGroundPerimeterModel(
                        floorBoundaries,
                        boundaries.Where(x => x.BuildingId == building.Id && x.Condition == BoundaryConditionKind.AdjacentBuilding).ToArray(),
                        levelGroup.Key,
                        zGroupingToleranceModel);

                    // Conservative analytical fallback. A rectangular bounding-box perimeter is deliberately
                    // not used: that would silently corrupt curved/free-form buildings. If edge topology cannot
                    // be resolved, expose zero and let downstream ISO 13370 fail closed on P<=0.
                    string[] groundBoundaryIds = floorBoundaries.Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    string regionId = GeometryFingerprint.StableId(
                        "GROUND",
                        building.Id + "|" + levelGroup.Key.ToString("R", CultureInfo.InvariantCulture) + "|" + string.Join("|", groundBoundaryIds));
                    string[] zoneIds = floorBoundaries.Select(x => x.ZoneId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
                    double floorElevationM = levelGroup.Key * modelToMetres;
                    double groundElevationM = groundElevationModel * modelToMetres;
                    result.Add(new GroundContactRegionRecord
                    {
                        GroundContactRegionId = regionId,
                        BuildingId = building.Id,
                        FloorAreaM2 = areaM2,
                        ExposedPerimeterM = perimeterModel * modelToMetres,
                        GroundElevationM = groundElevationM,
                        FloorElevationM = floorElevationM,
                        MeanBasementDepthM = Math.Max(0.0, groundElevationM - floorElevationM),
                        ZoneIds = zoneIds,
                        GroundBoundaryIds = groundBoundaryIds
                    });
                }
            }
            return result.ToArray();
        }

        private static double AnalyticalExposedGroundPerimeterModel(
            IReadOnlyList<MutableBoundary> floorBoundaries,
            IReadOnlyList<MutableBoundary> adjacentBuildingBoundaries,
            double floorElevationModel,
            double toleranceModel)
        {
            double keyTolerance = Math.Max(toleranceModel * 20.0, 1.0e-7);
            var floorEdges = new Dictionary<string, (int Count, double Length)>(StringComparer.Ordinal);

            foreach (MutableBoundary boundary in floorBoundaries)
            {
                Curve[] edges;
                try { edges = boundary.Geometry.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>(); }
                catch { continue; }
                foreach (Curve edge in edges)
                {
                    if (!TryHorizontalEdgeKey(edge, floorElevationModel, keyTolerance, out string key, out double length)) continue;
                    if (floorEdges.TryGetValue(key, out var state)) floorEdges[key] = (state.Count + 1, Math.Max(state.Length, length));
                    else floorEdges[key] = (1, length);
                }
            }

            // Party-wall base edges are not part of ISO 13370 exposed perimeter. Boundary extraction normally
            // partitions the party wall on the same analytical edge, so matching keys remove it without mesh work.
            var partyKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (MutableBoundary boundary in adjacentBuildingBoundaries)
            {
                Curve[] edges;
                try { edges = boundary.Geometry.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>(); }
                catch { continue; }
                foreach (Curve edge in edges)
                    if (TryHorizontalEdgeKey(edge, floorElevationModel, keyTolerance, out string key, out _)) partyKeys.Add(key);
            }

            double perimeter = 0.0;
            foreach (var pair in floorEdges)
            {
                // Interior seams occur twice and cancel. Odd multiplicity retains one exposed analytical edge.
                if ((pair.Value.Count & 1) == 0 || partyKeys.Contains(pair.Key)) continue;
                perimeter += pair.Value.Length;
            }
            return perimeter;
        }

        private static bool TryHorizontalEdgeKey(Curve edge, double elevation, double tolerance, out string key, out double length)
        {
            key = string.Empty;
            length = 0.0;
            if (edge == null || !edge.IsValid) return false;
            BoundingBox box;
            try { box = edge.GetBoundingBox(true); length = edge.GetLength(); }
            catch { return false; }
            if (!box.IsValid || !(length > tolerance)) return false;
            if (Math.Abs(box.Max.Z - box.Min.Z) > tolerance * 4.0) return false;
            if (Math.Abs(box.Center.Z - elevation) > tolerance * 8.0) return false;

            Point3d a = edge.PointAtStart;
            Point3d b = edge.PointAtEnd;
            string A = QuantizedPointKey(a, tolerance);
            string B = QuantizedPointKey(b, tolerance);
            if (string.CompareOrdinal(A, B) > 0) (A, B) = (B, A);
            string C = QuantizedPointKey(box.Center, tolerance);
            long L = (long)Math.Round(length / tolerance);
            key = A + "|" + B + "|" + C + "|" + L.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        private static string QuantizedPointKey(Point3d point, double tolerance)
        {
            long x = (long)Math.Round(point.X / tolerance);
            long y = (long)Math.Round(point.Y / tolerance);
            long z = (long)Math.Round(point.Z / tolerance);
            return x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + "," + z.ToString(CultureInfo.InvariantCulture);
        }

        private static AnalyticalJunctionRecord[] BuildAnalyticalJunctions(
            IReadOnlyList<MutableBuilding> buildings,
            IReadOnlyList<MutableBoundary> boundaries,
            IReadOnlyList<MutableOpening> openings,
            IReadOnlyList<GroundContactRegionRecord> groundRegions,
            double modelToMetres)
        {
            const double keyTolerance = 1.0e-5;
            var result = new Dictionary<string, AnalyticalJunctionRecord>(StringComparer.Ordinal);

            void Add(string buildingId, AnalyticalJunctionTopologyKind topology, double lengthModel,
                IEnumerable<string> zoneIds, IEnumerable<string> boundaryIds, IEnumerable<string> openingIds,
                string basis, double confidence, string geometryKey)
            {
                if (!(lengthModel > keyTolerance)) return;
                string id = GeometryFingerprint.StableId("JUNCTION", buildingId + "|" + topology + "|" + geometryKey);
                if (result.ContainsKey(id)) return;
                result[id] = new AnalyticalJunctionRecord
                {
                    JunctionId = id,
                    BuildingId = buildingId,
                    Topology = topology,
                    LengthM = lengthModel * modelToMetres,
                    ReferenceDimensionBasis = AnalyticalDimensionBasisKind.External,
                    ZoneIds = zoneIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                    BoundaryIds = boundaryIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                    OpeningIds = openingIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                    GeometryBasis = basis,
                    GeometryConfidence = confidence
                };
            }

            // ISO 13370 exposed perimeter and ISO 14683 ground-floor junction use the same analytical curve measure.
            foreach (GroundContactRegionRecord region in groundRegions)
            {
                if (!(region.ExposedPerimeterM > 0.0)) continue;
                string key = region.GroundContactRegionId;
                string id = GeometryFingerprint.StableId("JUNCTION", region.BuildingId + "|" + AnalyticalJunctionTopologyKind.GroundFloorExternalWall + "|" + key);
                result[id] = new AnalyticalJunctionRecord
                {
                    JunctionId = id,
                    BuildingId = region.BuildingId,
                    Topology = AnalyticalJunctionTopologyKind.GroundFloorExternalWall,
                    LengthM = region.ExposedPerimeterM,
                    ReferenceDimensionBasis = AnalyticalDimensionBasisKind.External,
                    ZoneIds = region.ZoneIds,
                    BoundaryIds = region.GroundBoundaryIds,
                    GeometryBasis = "ISO 13370 GroundContactRegion exposed analytical perimeter; no preview/bounding-box geometry.",
                    GeometryConfidence = 1.0
                };
            }

            // Exact analytical opening perimeter when materialized. Lazy/unmaterialized preview geometry is intentionally not used.
            foreach (MutableOpening opening in openings.Where(x => x.Geometry != null && x.Geometry.IsValid))
            {
                double length = 0.0;
                try { length = (opening.Geometry!.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>()).Sum(x => x.GetLength()); }
                catch { length = 0.0; }
                if (!(length > keyTolerance)) continue;
                Add(opening.BuildingId, AnalyticalJunctionTopologyKind.OpeningExternalWall, length,
                    new[] { opening.ZoneId }, new[] { opening.HostBoundaryId }, new[] { opening.Id },
                    "Exact analytical opening Brep edge curves.", 1.0, opening.Id);
            }

            foreach (MutableBuilding building in buildings)
            {
                MutableBoundary[] bset = boundaries.Where(x => x.BuildingId == building.Id).ToArray();
                var edgeOwners = new Dictionary<string, List<(MutableBoundary Boundary, double Length)>>(StringComparer.Ordinal);
                foreach (MutableBoundary boundary in bset)
                {
                    Curve[] edges;
                    try { edges = boundary.Geometry.DuplicateEdgeCurves(true) ?? Array.Empty<Curve>(); }
                    catch { continue; }
                    foreach (Curve edge in edges)
                    {
                        if (!TryAnalyticalCurveKey(edge, keyTolerance, out string key, out double length)) continue;
                        if (!edgeOwners.TryGetValue(key, out var owners)) edgeOwners[key] = owners = new();
                        owners.Add((boundary, length));
                    }
                }

                foreach (var pair in edgeOwners)
                {
                    var owners = pair.Value.GroupBy(x => x.Boundary.Id).Select(x => x.First()).ToArray();
                    if (owners.Length < 2) continue;
                    for (int i = 0; i < owners.Length - 1; i++)
                    for (int j = i + 1; j < owners.Length; j++)
                    {
                        var a = owners[i].Boundary; var b = owners[j].Boundary;
                        AnalyticalJunctionTopologyKind? topology = ClassifyAnalyticalJunction(a, b);
                        if (!topology.HasValue) continue;
                        Add(building.Id, topology.Value, Math.Min(owners[i].Length, owners[j].Length),
                            new[] { a.ZoneId, b.ZoneId }, new[] { a.Id, b.Id }, Array.Empty<string>(),
                            "Shared exact analytical boundary edge curve.", 0.95, pair.Key + "|" + topology.Value);
                    }
                }
            }

            return result.Values.OrderBy(x => x.BuildingId, StringComparer.Ordinal).ThenBy(x => x.Topology).ThenBy(x => x.JunctionId, StringComparer.Ordinal).ToArray();
        }

        private static AnalyticalJunctionTopologyKind? ClassifyAnalyticalJunction(MutableBoundary a, MutableBoundary b)
        {
            bool AOutdoorWall = a.Condition == BoundaryConditionKind.Outdoors && a.GrossWallLikeAreaM2 > 1.0e-9;
            bool BOutdoorWall = b.Condition == BoundaryConditionKind.Outdoors && b.GrossWallLikeAreaM2 > 1.0e-9;
            bool AOutdoorRoof = a.Condition == BoundaryConditionKind.Outdoors && a.GrossRoofLikeAreaM2 > 1.0e-9;
            bool BOutdoorRoof = b.Condition == BoundaryConditionKind.Outdoors && b.GrossRoofLikeAreaM2 > 1.0e-9;
            if ((AOutdoorWall && BOutdoorRoof) || (BOutdoorWall && AOutdoorRoof)) return AnalyticalJunctionTopologyKind.RoofWall;
            if (AOutdoorWall && BOutdoorWall) return AnalyticalJunctionTopologyKind.ExternalCorner;

            bool AInteriorHorizontal = a.Condition == BoundaryConditionKind.AdjacentZone && a.GrossFloorLikeAreaM2 > 1.0e-9;
            bool BInteriorHorizontal = b.Condition == BoundaryConditionKind.AdjacentZone && b.GrossFloorLikeAreaM2 > 1.0e-9;
            if ((AOutdoorWall && BInteriorHorizontal) || (BOutdoorWall && AInteriorHorizontal)) return AnalyticalJunctionTopologyKind.IntermediateFloorExternalWall;

            bool AInteriorWall = a.Condition == BoundaryConditionKind.AdjacentZone && a.GrossWallLikeAreaM2 > 1.0e-9;
            bool BInteriorWall = b.Condition == BoundaryConditionKind.AdjacentZone && b.GrossWallLikeAreaM2 > 1.0e-9;
            if ((AOutdoorWall && BInteriorWall) || (BOutdoorWall && AInteriorWall)) return AnalyticalJunctionTopologyKind.InternalWallExternalEnvelope;
            return null;
        }

        private static bool TryAnalyticalCurveKey(Curve edge, double tolerance, out string key, out double length)
        {
            key = string.Empty; length = 0.0;
            if (edge == null || !edge.IsValid) return false;
            BoundingBox box;
            try { box = edge.GetBoundingBox(true); length = edge.GetLength(); }
            catch { return false; }
            if (!box.IsValid || !(length > tolerance)) return false;
            string A = QuantizedPointKey(edge.PointAtStart, tolerance);
            string B = QuantizedPointKey(edge.PointAtEnd, tolerance);
            if (string.CompareOrdinal(A, B) > 0) (A, B) = (B, A);
            string C = QuantizedPointKey(box.Center, tolerance);
            long L = (long)Math.Round(length / tolerance);
            key = A + "|" + B + "|" + C + "|" + L.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        private static IReadOnlyList<SurfaceRolePartitionRecord> BuildRolePartitions(
            MutableBoundary boundary,
            int orientationBandCount)
        {
            var result = new List<SurfaceRolePartitionRecord>(3);
            Add(
                BoundaryRole.Wall,
                boundary.GrossWallLikeAreaM2,
                boundary.WallOpeningAreaM2,
                boundary.NetWallOpaqueAreaM2,
                boundary.WallTiltDegrees,
                boundary.WallAzimuthDegrees,
                boundary.GrossWallAreaByOrientationM2,
                boundary.NetWallAreaByOrientationM2,
                boundary.GrossAreaByDirectionalBandM2,
                boundary.NetOpaqueAreaByDirectionalBandM2);
            Add(
                BoundaryRole.Roof,
                boundary.GrossRoofLikeAreaM2,
                boundary.RoofOpeningAreaM2,
                boundary.NetRoofOpaqueAreaM2,
                boundary.RoofTiltDegrees,
                boundary.RoofAzimuthDegrees,
                Horizontal(boundary.GrossRoofLikeAreaM2),
                Horizontal(boundary.NetRoofOpaqueAreaM2),
                new Dictionary<int, double>(),
                new Dictionary<int, double>());
            Add(
                BoundaryRole.Floor,
                boundary.GrossFloorLikeAreaM2,
                0.0,
                boundary.NetFloorOpaqueAreaM2,
                boundary.FloorTiltDegrees,
                boundary.FloorAzimuthDegrees,
                Horizontal(boundary.GrossFloorLikeAreaM2),
                Horizontal(boundary.NetFloorOpaqueAreaM2),
                new Dictionary<int, double>(),
                new Dictionary<int, double>());
            return result;

            Dictionary<OrientationSector, double> Horizontal(double area)
                => area > 1.0e-12
                    ? new Dictionary<OrientationSector, double> { [OrientationSector.Horizontal] = area }
                    : new Dictionary<OrientationSector, double>();

            void Add(
                BoundaryRole role,
                double grossArea,
                double openingArea,
                double netArea,
                double tilt,
                double azimuth,
                IReadOnlyDictionary<OrientationSector, double> grossOrientation,
                IReadOnlyDictionary<OrientationSector, double> netOrientation,
                IReadOnlyDictionary<int, double> grossDirectional,
                IReadOnlyDictionary<int, double> netDirectional)
            {
                if (grossArea <= 1.0e-12) return;
                result.Add(new SurfaceRolePartitionRecord
                {
                    Role = role,
                    GrossAreaM2 = grossArea,
                    OpeningAreaM2 = openingArea,
                    NetOpaqueAreaM2 = netArea,
                    TiltDegrees = tilt,
                    AzimuthDegrees = azimuth,
                    GrossAreaByOrientationM2 = new Dictionary<OrientationSector, double>(grossOrientation),
                    NetOpaqueAreaByOrientationM2 = new Dictionary<OrientationSector, double>(netOrientation),
                    GrossDirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        grossDirectional,
                        role == BoundaryRole.Wall ? grossArea : 0.0,
                        orientationBandCount),
                    NetOpaqueDirectionalAreas = SurfaceAreaMath.NormalizeDirectionalAreas(
                        netDirectional,
                        role == BoundaryRole.Wall ? netArea : 0.0,
                        orientationBandCount)
                });
            }
        }

        private static void ValidateModel(BuildingModelSnapshot model, List<ValidationMessage> validation)
        {
            foreach (BoundaryRecord boundary in model.Boundaries.Where(x => x.Condition == BoundaryConditionKind.AdjacentBuilding))
            {
                if (string.IsNullOrWhiteSpace(boundary.PairId))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ADJACENT_BUILDING_UNPAIRED", "AdjacentBuilding boundary has no reciprocal PairId.", boundary.BoundaryId));
                if (string.IsNullOrWhiteSpace(boundary.AdjacentBuildingId) || string.Equals(boundary.AdjacentBuildingId,boundary.BuildingId,StringComparison.Ordinal))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ADJACENT_BUILDING_OWNER_INVALID", "AdjacentBuilding boundary does not reference a different building.", boundary.BoundaryId));
            }

            foreach (IGrouping<string, BoundaryRecord> pair in model.Boundaries.Where(x => !string.IsNullOrWhiteSpace(x.PairId)).GroupBy(x => x.PairId))
            {
                if (pair.Count() != 2)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_PAIR_CARDINALITY", $"{pair.Key} has {pair.Count()} sides instead of two.", pair.Key));
                else
                {
                    double[] areas = pair.Select(x => x.GrossAreaM2).ToArray();
                    double relative = Math.Abs(areas[0] - areas[1]) / Math.Max(areas[0], areas[1]);
                    if (relative > 0.05)
                        validation.Add(new ValidationMessage(ValidationSeverity.Warning, "BC_PAIR_AREA_MISMATCH", $"{pair.Key} paired areas differ by {relative:P1}.", pair.Key));
                    BoundaryRecord[] sides=pair.ToArray();
                    if(sides.Any(x=>x.Condition==BoundaryConditionKind.AdjacentBuilding))
                    {
                        if(sides.Any(x=>x.Condition!=BoundaryConditionKind.AdjacentBuilding) ||
                           string.Equals(sides[0].BuildingId,sides[1].BuildingId,StringComparison.Ordinal) ||
                           !string.Equals(sides[0].AdjacentBuildingId,sides[1].BuildingId,StringComparison.Ordinal) ||
                           !string.Equals(sides[1].AdjacentBuildingId,sides[0].BuildingId,StringComparison.Ordinal))
                            validation.Add(new ValidationMessage(ValidationSeverity.Error,"BC_ADJACENT_BUILDING_RECIPROCITY",$"{pair.Key} has invalid reciprocal building ownership.",pair.Key));
                        if(relative>0.01)
                            validation.Add(new ValidationMessage(ValidationSeverity.Error,"BC_ADJACENT_BUILDING_AREA_MISMATCH",$"{pair.Key} AdjacentBuilding paired areas differ by {relative:P2}.",pair.Key));
                    }
                }
            }

            var boundariesById = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
            var domainsByBoundary = model.SurfaceDomains
                .GroupBy(x => x.BoundaryId, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);
            var elementsByBoundary = model.SurfaceElements
                .GroupBy(x => x.ParentBoundaryId, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);
            var openingsByBoundary = model.Openings
                .GroupBy(x => x.HostBoundaryId, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.ToArray(), StringComparer.Ordinal);

            foreach (BoundaryRecord boundary in model.Boundaries)
            {
                double delta = Math.Abs(boundary.GrossAreaM2 - boundary.OpeningAreaM2 - boundary.NetOpaqueAreaM2);
                if (delta > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_AREA_CONSERVATION", $"Boundary area balance error {delta:F3} m².", boundary.BoundaryId));

                double roleGross = boundary.WallLikeAreaM2 + boundary.RoofLikeAreaM2 + boundary.FloorLikeAreaM2;
                if (Math.Abs(roleGross - boundary.GrossAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROLE_GROSS_AREA_CLOSURE", $"Local wall/roof/floor partitions sum to {roleGross:F3} m² instead of {boundary.GrossAreaM2:F3} m².", boundary.BoundaryId));
                openingsByBoundary.TryGetValue(boundary.BoundaryId, out OpeningRecord[]? boundaryOpenings);
                boundaryOpenings ??= Array.Empty<OpeningRecord>();
                double wallOpeningArea = boundaryOpenings.Where(x => x.Kind == SurfaceElementKind.Window).Sum(x => x.AreaM2);
                double roofOpeningArea = boundaryOpenings.Where(x => x.Kind == SurfaceElementKind.Rooflight).Sum(x => x.AreaM2);
                if (wallOpeningArea > boundary.WallLikeAreaM2 + 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_AREA_EXCEEDS_WALL_SUBDOMAIN", $"Facade-window area {wallOpeningArea:F3} m² exceeds wall-like host area {boundary.WallLikeAreaM2:F3} m².", boundary.BoundaryId));
                if (roofOpeningArea > boundary.RoofLikeAreaM2 + 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROOFLIGHT_AREA_EXCEEDS_ROOF_SUBDOMAIN", $"Rooflight area {roofOpeningArea:F3} m² exceeds roof-like host area {boundary.RoofLikeAreaM2:F3} m².", boundary.BoundaryId));

                if (!domainsByBoundary.TryGetValue(boundary.BoundaryId, out SurfaceDomainRecord[]? domains) || domains.Length != 1)
                {
                    validation.Add(new ValidationMessage(
                        ValidationSeverity.Error,
                        "BC_SURFACE_DOMAIN_CARDINALITY",
                        $"Boundary must own exactly one analytical surface domain; found {(domains == null ? 0 : domains.Length)}.",
                        boundary.BoundaryId));
                    continue;
                }
                SurfaceDomainRecord domain = domains[0];
                if (!string.Equals(domain.SurfaceDomainId, boundary.SurfaceDomainId, StringComparison.Ordinal))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_SURFACE_DOMAIN_ID_MISMATCH", "Boundary and analytical surface-domain identities differ.", boundary.BoundaryId));

                double partitionGross = domain.RolePartitions.Sum(x => x.GrossAreaM2);
                double partitionOpening = domain.RolePartitions.Sum(x => x.OpeningAreaM2);
                double partitionNet = domain.RolePartitions.Sum(x => x.NetOpaqueAreaM2);
                if (Math.Abs(partitionGross - boundary.GrossAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROLE_PARTITION_GROSS_CLOSURE", $"Role partitions gross area is {partitionGross:F3} m² instead of {boundary.GrossAreaM2:F3} m².", boundary.BoundaryId));
                if (Math.Abs(partitionOpening - boundary.OpeningAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROLE_PARTITION_OPENING_CLOSURE", $"Role partitions opening area is {partitionOpening:F3} m² instead of {boundary.OpeningAreaM2:F3} m².", boundary.BoundaryId));
                if (Math.Abs(partitionNet - boundary.NetOpaqueAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROLE_PARTITION_NET_CLOSURE", $"Role partitions net area is {partitionNet:F3} m² instead of {boundary.NetOpaqueAreaM2:F3} m².", boundary.BoundaryId));
                SurfaceRolePartitionRecord? floorPartitionForOpening = domain.RolePartitions.FirstOrDefault(x => x.Role == BoundaryRole.Floor);
                if ((floorPartitionForOpening?.OpeningAreaM2 ?? 0.0) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_FLOOR_OWNERSHIP", "A transparent opening is allocated to the local floor/soffit partition.", boundary.BoundaryId));

                double orientationSum = boundary.AreaByOrientationM2.Values.Sum();
                if (Math.Abs(orientationSum - boundary.GrossAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_GROSS_ORIENTATION_CLOSURE", $"Gross orientation areas sum to {orientationSum:F3} m² instead of {boundary.GrossAreaM2:F3} m².", boundary.BoundaryId));
                double openingOrientationSum = boundary.OpeningAreaByOrientationM2.Values.Sum();
                if (Math.Abs(openingOrientationSum - boundary.OpeningAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_ORIENTATION_CLOSURE", $"Opening orientation areas sum to {openingOrientationSum:F3} m² instead of {boundary.OpeningAreaM2:F3} m².", boundary.BoundaryId));
                double netOrientationSum = boundary.NetOpaqueAreaByOrientationM2.Values.Sum();
                if (Math.Abs(netOrientationSum - boundary.NetOpaqueAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_NET_ORIENTATION_CLOSURE", $"Net opaque orientation areas sum to {netOrientationSum:F3} m² instead of {boundary.NetOpaqueAreaM2:F3} m².", boundary.BoundaryId));

                elementsByBoundary.TryGetValue(boundary.BoundaryId, out SurfaceElementRecord[]? surfaceElements);
                surfaceElements ??= Array.Empty<SurfaceElementRecord>();
                double opaqueElementArea = surfaceElements.Where(x => x.Kind != SurfaceElementKind.Window && x.Kind != SurfaceElementKind.Rooflight && x.Kind != SurfaceElementKind.Door).Sum(x => x.AreaM2);
                if (Math.Abs(opaqueElementArea - boundary.NetOpaqueAreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_SURFACE_ELEMENT_OPAQUE_CLOSURE", $"Compiled opaque elements sum to {opaqueElementArea:F3} m² instead of {boundary.NetOpaqueAreaM2:F3} m².", boundary.BoundaryId));

                SurfaceRolePartitionRecord? wall = domain.RolePartitions.FirstOrDefault(x => x.Role == BoundaryRole.Wall);
                SurfaceRolePartitionRecord? roof = domain.RolePartitions.FirstOrDefault(x => x.Role == BoundaryRole.Roof);
                SurfaceRolePartitionRecord? floor = domain.RolePartitions.FirstOrDefault(x => x.Role == BoundaryRole.Floor);
                ValidateKind(SurfaceElementKind.OpaqueWall, wall?.NetOpaqueAreaM2 ?? 0.0);
                ValidateKind(SurfaceElementKind.OpaqueRoof, roof?.NetOpaqueAreaM2 ?? 0.0);
                ValidateKind(SurfaceElementKind.OpaqueFloor, floor?.NetOpaqueAreaM2 ?? 0.0);
                ValidateKind(SurfaceElementKind.Window, wall?.OpeningAreaM2 ?? 0.0);
                ValidateKind(SurfaceElementKind.Rooflight, roof?.OpeningAreaM2 ?? 0.0);

                void ValidateKind(SurfaceElementKind kind, double expectedArea)
                {
                    double actual = surfaceElements.Where(x => x.Kind == kind).Sum(x => x.AreaM2);
                    if (Math.Abs(actual - expectedArea) > 0.01 && Math.Max(actual, expectedArea) >= 0.005)
                        validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_SURFACE_ELEMENT_ROLE_CLOSURE", $"{kind} area is {actual:F3} m² instead of role-partition area {expectedArea:F3} m².", boundary.BoundaryId));
                }
            }

            foreach (OpeningRecord opening in model.Openings)
            {
                if (!boundariesById.TryGetValue(opening.HostBoundaryId, out BoundaryRecord? host))
                {
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_WINDOW_HOST_MISSING", "Opening host boundary is missing.", opening.OpeningId));
                    continue;
                }
                if (!string.Equals(opening.SurfaceDomainId, host.SurfaceDomainId, StringComparison.Ordinal))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_WINDOW_DOMAIN_MISMATCH", "Opening and host boundary reference different analytical surface domains.", opening.OpeningId));
                if (!string.Equals(opening.ZoneId, host.ZoneId, StringComparison.Ordinal) ||
                    !string.Equals(opening.BuildingId, host.BuildingId, StringComparison.Ordinal) ||
                    !string.Equals(opening.StoreyId, host.StoreyId, StringComparison.Ordinal))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_OWNER_MISMATCH", "Opening ZoneId/BuildingId/StoreyId must exactly match its analytical host boundary owner.", opening.OpeningId));
                if (!(opening.AreaM2 > 0.0) || !double.IsFinite(opening.AreaM2))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_AREA_INVALID", $"Opening analytical area is {opening.AreaM2:R} m².", opening.OpeningId));

                if (opening.Kind == SurfaceElementKind.Rooflight)
                {
                    if (host.Condition != BoundaryConditionKind.Outdoors || host.RoofLikeAreaM2 <= 1.0e-9)
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Error,
                            "BC_ROOFLIGHT_HOST_INVALID",
                            $"Rooflight is hosted by {host.Role}/{host.Condition}, but the host has no valid Outdoors roof-like subdomain.",
                            opening.OpeningId));
                    }
                    double horizontal = opening.AreaByOrientationM2.TryGetValue(OrientationSector.Horizontal, out double h) ? h : 0.0;
                    double nonRoof = Math.Max(0.0, opening.AreaM2 - horizontal);
                    if (nonRoof > 0.01)
                        validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_ROOFLIGHT_NONROOF_COVERAGE", $"Rooflight contains {nonRoof:F3} m² outside the roof-like analytical coverage.", opening.OpeningId));
                }
                else
                {
                    if (host.Condition != BoundaryConditionKind.Outdoors || host.WallLikeAreaM2 <= 1.0e-9)
                    {
                        validation.Add(new ValidationMessage(
                            ValidationSeverity.Error,
                            "BC_WINDOW_HOST_INVALID",
                            $"Window is hosted by {host.Role}/{host.Condition}, but the host has no valid Outdoors wall-like subdomain.",
                            opening.OpeningId));
                    }
                    double horizontalOpening = opening.AreaByOrientationM2.TryGetValue(OrientationSector.Horizontal, out double horizontal) ? horizontal : 0.0;
                    if (horizontalOpening > 0.01)
                        validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_WINDOW_NONWALL_COVERAGE", $"Window contains {horizontalOpening:F3} m² of horizontal/non-wall analytical coverage.", opening.OpeningId));
                }

                double orientationSum = opening.AreaByOrientationM2.Values.Sum();
                if (Math.Abs(orientationSum - opening.AreaM2) > 0.01)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_WINDOW_ORIENTATION_CLOSURE", $"Opening orientation areas sum to {orientationSum:F3} m² instead of {opening.AreaM2:F3} m².", opening.OpeningId));
            }

            // M2 Closure 2 / BC-02: a curved/manual source may legitimately fragment across
            // storeys and local wall/roof roles, but those fragments still represent one source
            // opening. Their analytical area may never exceed the authoritative source area and
            // fragment indices must be unique. This catches duplicate host ownership instead of
            // silently allowing the same transparent area to enter multiple zones.
            foreach (IGrouping<string, OpeningRecord> sourceGroup in model.Openings
                         .Where(x => x.Manual && !string.IsNullOrWhiteSpace(x.SourceOpeningId))
                         .GroupBy(x => x.SourceOpeningId, StringComparer.Ordinal))
            {
                OpeningRecord[] fragments = sourceGroup.OrderBy(x => x.FragmentIndex).ToArray();
                foreach (IGrouping<int, OpeningRecord> duplicateFragment in fragments.GroupBy(x => x.FragmentIndex).Where(x => x.Count() > 1))
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_SOURCE_FRAGMENT_DUPLICATE", $"Source opening owns duplicate FragmentIndex {duplicateFragment.Key}.", sourceGroup.Key));

                double[] declared = fragments.Select(x => x.SourceAreaM2).Where(x => x > 0.0 && double.IsFinite(x)).Distinct().ToArray();
                if (declared.Length > 1)
                    validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_SOURCE_AREA_INCONSISTENT", "Fragments of one manual source opening carry inconsistent authoritative source areas.", sourceGroup.Key));
                else if (declared.Length == 1)
                {
                    double assigned = fragments.Sum(x => x.AreaM2);
                    if (AnalyticalGeometryClosureMath.ExceedsAuthoritativeSourceArea(declared[0], assigned))
                        validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_OPENING_SOURCE_AREA_EXCEEDED", $"Manual source analytical fragments sum to {assigned:F3} m², exceeding authoritative source area {declared[0]:F3} m².", sourceGroup.Key));
                }
            }

            foreach (IGrouping<string, SurfaceDomainRecord> duplicate in model.SurfaceDomains.GroupBy(x => x.SurfaceDomainId).Where(x => x.Count() > 1))
                validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_SURFACE_DOMAIN_ID_DUPLICATE", "Duplicate SurfaceDomainId.", duplicate.Key));
            foreach (IGrouping<string, SurfaceElementRecord> duplicate in model.SurfaceElements.GroupBy(x => x.SurfaceElementId).Where(x => x.Count() > 1))
                validation.Add(new ValidationMessage(ValidationSeverity.Error, "BC_SURFACE_ID_DUPLICATE", "Duplicate SurfaceElementId.", duplicate.Key));
        }

        private static IReadOnlyDictionary<OrientationSector, double> AllocatePlanarFallbackOrientationOwnership(
            MutableBoundary facade,
            IReadOnlyList<MutableOpening> existingOpenings,
            IEnumerable<AnalyticalWindowPatch> pendingPatches,
            double requestedAreaModel2,
            double modelAreaFactor)
        {
            requestedAreaModel2 = Math.Max(0.0, requestedAreaModel2);
            if (requestedAreaModel2 <= 1.0e-12 || modelAreaFactor <= 0.0)
                return new Dictionary<OrientationSector, double>();

            var occupiedBySectorModel2 = new Dictionary<OrientationSector, double>();
            foreach (MutableOpening opening in existingOpenings.Where(x =>
                         x.HostBoundaryId == facade.Id && x.Kind == SurfaceElementKind.Window))
            {
                foreach (KeyValuePair<OrientationSector, double> part in opening.AreaByOrientationM2)
                {
                    if (part.Key is OrientationSector.Horizontal or OrientationSector.Unknown) continue;
                    occupiedBySectorModel2.TryGetValue(part.Key, out double current);
                    occupiedBySectorModel2[part.Key] = current + Math.Max(0.0, part.Value / modelAreaFactor);
                }
            }

            foreach (AnalyticalWindowPatch patch in pendingPatches ?? Array.Empty<AnalyticalWindowPatch>())
            {
                foreach (KeyValuePair<OrientationSector, double> part in patch.AreaBySectorModel2)
                {
                    if (part.Key is OrientationSector.Horizontal or OrientationSector.Unknown) continue;
                    occupiedBySectorModel2.TryGetValue(part.Key, out double current);
                    occupiedBySectorModel2[part.Key] = current + Math.Max(0.0, part.Value);
                }
            }

            // A preview-less planar opening still belongs to the physical orientation of its
            // host facade.  Do not infer this ownership from the centre of a directional WWR
            // allocation band: with one 360° band that centre is 0° and every residual used to
            // become North regardless of the actual wall normal.  Remaining host-sector capacity
            // is authoritative and also prevents analytical ownership from exceeding the wall.
            var capacities = facade.GrossWallAreaByOrientationM2
                .Where(x => x.Key is not OrientationSector.Horizontal and not OrientationSector.Unknown)
                .Select(x =>
                {
                    double grossModel2 = Math.Max(0.0, x.Value / modelAreaFactor);
                    occupiedBySectorModel2.TryGetValue(x.Key, out double occupiedModel2);
                    return new KeyValuePair<OrientationSector, double>(x.Key, Math.Max(0.0, grossModel2 - occupiedModel2));
                })
                .Where(x => x.Value > 1.0e-12)
                .OrderByDescending(x => x.Value)
                .ThenBy(x => (int)x.Key)
                .ToArray();

            return SurfaceAreaMath.AllocateFractionalOrientationOwnership(capacities, requestedAreaModel2);
        }

        private static string BuildReport(
            BuildingModelSnapshot model,
            RhinoBuildingCreatorRequest request,
            List<MutableBuilding> buildings,
            List<MutableZone> zones,
            List<MutableBoundary> boundaries,
            List<MutableOpening> openings,
            SurfaceBuildResult surfaceBuild,
            List<ValidationMessage> validation)
        {
            var text = new StringBuilder();
            double totalZoneFloorAreaM2 = zones.Sum(x => Math.Max(0.0, x.FloorAreaM2));
            double totalZoneVolumeM3 = zones.Sum(x => Math.Max(0.0, x.VolumeM3));
            MutableBoundary[] outdoorBoundaries = boundaries.Where(x => x.Condition == BoundaryConditionKind.Outdoors).ToArray();
            MutableBoundary[] groundBoundaries = boundaries.Where(x => x.Condition == BoundaryConditionKind.Ground).ToArray();

            double externalWallGrossM2 = outdoorBoundaries.Sum(x => x.GrossWallLikeAreaM2);
            double externalWallOpeningM2 = outdoorBoundaries.Sum(x => x.WallOpeningAreaM2);
            double externalWallNetM2 = outdoorBoundaries.Sum(x => x.NetWallOpaqueAreaM2);
            double roofGrossM2 = outdoorBoundaries.Sum(x => x.GrossRoofLikeAreaM2);
            double roofOpeningM2 = outdoorBoundaries.Sum(x => x.RoofOpeningAreaM2);
            double roofNetM2 = outdoorBoundaries.Sum(x => x.NetRoofOpaqueAreaM2);
            double soffitGrossM2 = outdoorBoundaries.Sum(x => x.GrossFloorLikeAreaM2);
            double soffitNetM2 = outdoorBoundaries.Sum(x => x.NetFloorOpaqueAreaM2);
            double groundGrossM2 = groundBoundaries.Sum(x => x.GrossAreaM2);
            double groundOpeningM2 = groundBoundaries.Sum(x => x.OpeningAreaM2);
            double groundNetM2 = groundBoundaries.Sum(x => x.NetOpaqueAreaM2);
            double pairedInterfaceAreaM2 = boundaries
                .Where(x => !string.IsNullOrWhiteSpace(x.PairId))
                .GroupBy(x => x.PairId, StringComparer.Ordinal)
                .Sum(group => group.Average(x => x.GrossAreaM2));

            double totalWindowM2 = openings.Where(x => x.Kind == SurfaceElementKind.Window).Sum(x => x.AreaM2);
            double totalRooflightM2 = openings.Where(x => x.Kind == SurfaceElementKind.Rooflight).Sum(x => x.AreaM2);
            double totalExternalGrossM2 = externalWallGrossM2 + roofGrossM2 + soffitGrossM2 + groundGrossM2;
            double totalExternalTransparentM2 = totalWindowM2 + totalRooflightM2;
            double totalExternalNetOpaqueM2 = externalWallNetM2 + roofNetM2 + soffitNetM2 + groundNetM2;
            double overallVerticalWwr = externalWallGrossM2 > 1.0e-12
                ? Math.Max(0.0, Math.Min(1.0, externalWallOpeningM2 / externalWallGrossM2))
                : 0.0;

            MutableOpening[] automaticPreviewlessWindows = openings
                .Where(x => !x.Manual &&
                            x.Kind == SurfaceElementKind.Window &&
                            (x.Geometry == null || !x.Geometry.IsValid) &&
                            (x.PreviewMesh == null || !x.PreviewMesh.IsValid))
                .ToArray();
            double automaticPreviewlessWindowAreaM2 = automaticPreviewlessWindows.Sum(x => x.AreaM2);
            double automaticPreviewlessWindowShare = totalWindowM2 > 1.0e-12
                ? automaticPreviewlessWindowAreaM2 / totalWindowM2
                : 0.0;
            double largestAutomaticPreviewlessWindowM2 = automaticPreviewlessWindows.Length > 0
                ? automaticPreviewlessWindows.Max(x => x.AreaM2)
                : 0.0;

            OrientationSector[] facadeSectors =
            {
                OrientationSector.N, OrientationSector.NE, OrientationSector.E, OrientationSector.SE,
                OrientationSector.S, OrientationSector.SW, OrientationSector.W, OrientationSector.NW
            };
            var facadeGrossByOrientationM2 = facadeSectors.ToDictionary(
                sector => sector,
                sector => outdoorBoundaries.Sum(boundary =>
                    boundary.GrossWallAreaByOrientationM2.TryGetValue(sector, out double area) ? area : 0.0));
            var facadeWindowByOrientationM2 = facadeSectors.ToDictionary(
                sector => sector,
                sector => outdoorBoundaries.Sum(boundary =>
                    boundary.OpeningAreaByOrientationM2.TryGetValue(sector, out double area) ? area : 0.0));

            text.AppendLine("IVANCALC BuildingCreator v" + Version);
            text.AppendLine("Status: " + (model.IsValid ? "VALID" : "COMPLETED WITH ERRORS"));
            text.AppendLine("ModelId: " + model.ModelId);
            text.AppendLine("Runtime trace: " + RuntimeStageTrace.TracePath);
            text.AppendLine();
            text.AppendLine("MODEL");
            text.AppendLine($"- Buildings: {buildings.Count}");
            text.AppendLine($"- Storeys: {model.Storeys.Count}");
            text.AppendLine($"- Zones: {zones.Count} ({zones.Count(x => x.Automatic)} automatic, {zones.Count(x => !x.Automatic)} explicit)");
            text.AppendLine($"- Total zone floor area: {totalZoneFloorAreaM2:F2} m²");
            text.AppendLine($"- Total zoned volume: {totalZoneVolumeM3:F2} m³");
            text.AppendLine($"- Floor-area resolution: {zones.Count(x => !x.FloorAreaIsApproximate)} analytical lower-boundary projection, {zones.Count(x => x.FloorAreaIsApproximate)} fallback/unresolved");
            text.AppendLine($"- Boundaries: {boundaries.Count}");
            foreach (IGrouping<BoundaryConditionKind, MutableBoundary> group in boundaries.GroupBy(x => x.Condition).OrderBy(x => x.Key.ToString()))
                text.AppendLine($"  - {group.Key}: {group.Count()} side(s), {group.Sum(x => x.GrossAreaM2):F2} m²");
            text.AppendLine($"- Paired interfaces: {boundaries.Where(x => !string.IsNullOrWhiteSpace(x.PairId)).Select(x => x.PairId).Distinct().Count()}");
            text.AppendLine($"- Paired interface area (counted once): {pairedInterfaceAreaM2:F2} m²");
            text.AppendLine($"- Automatic interstorey pairs: {boundaries.Where(x => x.ZoneAutomatic && x.Condition == BoundaryConditionKind.AdjacentZone && Math.Abs(x.Profile.MeanNormal.Z) >= 0.90).Select(x => x.PairId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Count()}");
            text.AppendLine($"- Unpaired automatic horizontal interior sides: {boundaries.Count(x => x.ZoneAutomatic && x.Condition == BoundaryConditionKind.InteriorUnmodelledSpace && Math.Abs(x.Profile.MeanNormal.Z) >= 0.90)}");
            text.AppendLine($"- Openings: {openings.Count} ({openings.Count(x => x.Manual)} manual, {openings.Count(x => !x.Manual)} automatic), {openings.Sum(x => x.AreaM2):F2} m²");
            text.AppendLine($"  - Windows: {openings.Count(x => x.Kind == SurfaceElementKind.Window)}, {openings.Where(x => x.Kind == SurfaceElementKind.Window).Sum(x => x.AreaM2):F2} m²");
            text.AppendLine($"  - Rooflights: {openings.Count(x => x.Kind == SurfaceElementKind.Rooflight)}, {openings.Where(x => x.Kind == SurfaceElementKind.Rooflight).Sum(x => x.AreaM2):F2} m²");
            text.AppendLine($"  - ManualProjected: {openings.Count(x => x.Representation == OpeningRepresentationKind.ManualProjected)}");
            text.AppendLine($"  - PlanarExact2D: {openings.Count(x => x.Representation == OpeningRepresentationKind.PlanarExact2D)}");
            text.AppendLine($"  - CurvedAdaptiveMask: {openings.Count(x => x.Representation == OpeningRepresentationKind.CurvedAdaptiveMask)}");
            text.AppendLine($"- Surface domains: {model.SurfaceDomains.Count} ({model.SurfaceDomains.Count(x => x.Kind == SurfaceDomainKind.PlanarExact2D)} planar exact 2D, {model.SurfaceDomains.Count(x => x.Kind == SurfaceDomainKind.CurvedAdaptive)} curved adaptive)");
            text.AppendLine($"- Cached curved computational cells: {model.SurfaceDomains.Where(x => x.Kind == SurfaceDomainKind.CurvedAdaptive).Sum(x => x.ComputationalCellCount)}");
            text.AppendLine($"- Multi-role analytical domains: {model.SurfaceDomains.Count(x => x.RolePartitions.Count > 1)}");
            text.AppendLine($"- Role partitions: wall {model.SurfaceDomains.SelectMany(x => x.RolePartitions).Count(x => x.Role == BoundaryRole.Wall)}, roof {model.SurfaceDomains.SelectMany(x => x.RolePartitions).Count(x => x.Role == BoundaryRole.Roof)}, floor {model.SurfaceDomains.SelectMany(x => x.RolePartitions).Count(x => x.Role == BoundaryRole.Floor)}");
            text.AppendLine($"- Surface elements: {surfaceBuild.Elements.Count}");
            text.AppendLine($"- Solar targets: {surfaceBuild.Elements.Count(x => x.Condition == BoundaryConditionKind.Outdoors && surfaceBuild.SolarGeometry.ContainsKey(x.SurfaceElementId))}");
            text.AppendLine($"- Unzoned volumes: {model.UnzonedVolumes.Count}");
            text.AppendLine($"- Topology cache: {(model.TimingsSeconds.ContainsKey("Topology cache restore") ? "HIT" : "MISS")}");
            text.AppendLine();
            text.AppendLine("ENVELOPE AREA SUMMARY [m²]");
            text.AppendLine($"- External walls: gross {externalWallGrossM2:F2} | openings {externalWallOpeningM2:F2} | net opaque {externalWallNetM2:F2}");
            text.AppendLine($"- Roofs: gross {roofGrossM2:F2} | rooflights {roofOpeningM2:F2} | net opaque {roofNetM2:F2}");
            text.AppendLine($"- External floors / soffits: gross {soffitGrossM2:F2} | net opaque {soffitNetM2:F2}");
            text.AppendLine($"- Ground / foundation: gross {groundGrossM2:F2} | openings {groundOpeningM2:F2} | net opaque {groundNetM2:F2}");
            text.AppendLine($"- Windows: {totalWindowM2:F2}");
            text.AppendLine($"- Rooflights: {totalRooflightM2:F2}");
            text.AppendLine($"- Total external envelope: gross {totalExternalGrossM2:F2} | transparent {totalExternalTransparentM2:F2} | net opaque {totalExternalNetOpaqueM2:F2}");
            text.AppendLine($"- Overall vertical glazing ratio (windows / gross external walls): {overallVerticalWwr:P2}");
            text.AppendLine("- Note: 'zone floor area' is usable storey area; 'external floors / soffits' are downward-facing envelope surfaces and are a different quantity.");
            text.AppendLine();
            text.AppendLine("FACADE GLAZING BY ORIENTATION [m²]");
            text.AppendLine("- Orientation | Gross wall | Windows | Net opaque | WWR");
            foreach (OrientationSector sector in facadeSectors)
            {
                double gross = facadeGrossByOrientationM2[sector];
                double window = facadeWindowByOrientationM2[sector];
                if (gross <= 1.0e-9 && window <= 1.0e-9) continue;
                double net = Math.Max(0.0, gross - window);
                double wwr = gross > 1.0e-12 ? Math.Max(0.0, Math.Min(1.0, window / gross)) : 0.0;
                text.AppendLine($"- {sector,-3} | {gross,10:F2} | {window,10:F2} | {net,10:F2} | {wwr,7:P2}");
            }
            if (automaticPreviewlessWindows.Length > 0)
            {
                text.AppendLine();
                text.AppendLine("WINDOW PREVIEW COVERAGE");
                text.AppendLine($"- Automatic analytical glazing without preview geometry: {automaticPreviewlessWindowAreaM2:F2} m² ({automaticPreviewlessWindowShare:P2} of total window area)");
                text.AppendLine($"- Preview-less automatic window fragments: {automaticPreviewlessWindows.Length}");
                text.AppendLine($"- Largest preview-less fragment: {largestAutomaticPreviewlessWindowM2:F2} m²");
                text.AppendLine("- Note: these areas remain part of the analytical window model; this section reports only preview-geometry coverage and does not alter window generation.");
            }
            text.AppendLine();
            text.AppendLine("FLOOR AREA BY STOREY [m²]");
            foreach (IGrouping<int, MutableZone> level in zones.GroupBy(x => x.LevelIndex).OrderBy(x => x.Key))
                text.AppendLine($"- Level {level.Key + 1:00}: {level.Sum(x => Math.Max(0.0, x.FloorAreaM2)):F2}");
            text.AppendLine();
            text.AppendLine("SETTINGS");
            text.AppendLine($"- Zone mode: {request.Settings.ZoneMode}");
            text.AppendLine($"- Storey heights [m]: {string.Join(" / ", request.StoreyHeightsM.Select(x => x.ToString("F2", CultureInfo.InvariantCulture)))}");
            text.AppendLine($"- Minimum zone height: {request.Settings.MinimumZoneHeightM:F2} m");
            text.AppendLine($"- Maximum top extension: {request.Settings.MaximumTopStoreyExtensionM:F2} m");
            text.AppendLine($"- Ground elevation: {request.GroundElevationModel * request.ModelToMetres:F3} m");
            text.AppendLine($"- Window mode: {request.Settings.WindowMode}");
            bool facadeWwrMode = request.Settings.WindowMode is WindowCreationMode.FacadeWWR or WindowCreationMode.ManualAndFacadeWWR;
            text.AppendLine(facadeWwrMode
                ? $"- Glazing ratio: {request.Settings.GlazingRatio:P1} [ignored in FacadeWWR]"
                : $"- Glazing-to-floor ratio: {request.Settings.GlazingRatio:P1} of zone floor area");
            text.AppendLine($"- Maximum facade glazing: {request.Settings.MaximumFacadeGlazing:P1}");
            text.AppendLine($"- WWR authoring bands: {request.Settings.OrientationBandCount}; local computational bands: {request.Settings.ComputationalBandCount} ({360.0 / request.Settings.ComputationalBandCount:0.###}° each)");
            text.AppendLine($"- Minimum wall tilt from horizontal: {request.Settings.MinimumWallTiltDegrees:0.###}° (upward shallower surfaces=roof; downward=external floor/soffit)");
            text.AppendLine(facadeWwrMode
                ? "- Orientation values: direct directional facade WWR targets; manual windows count toward each target and only missing glazing is generated"
                : "- Orientation values: normalized directional allocation shares; manual windows are deducted from the total floor-area-derived glazing target before automatic allocation");
            text.AppendLine($"- North angle: {request.Settings.NorthAngleDegrees:F1}°");
            text.AppendLine($"- General workers: {request.Settings.Parallelism.ResolveWorkerCount(Math.Max(1, zones.Count))}");
            text.AppendLine($"- Geometry workers: {request.Settings.Parallelism.ResolveGeometryWorkerCount(Math.Max(1, zones.Count))}");
            text.AppendLine($"- Split automatic windows: {(request.Settings.SplitAutomaticWindows ? "ON" : "OFF")} (dynamic architectural module layout)");
            text.AppendLine($"- Maximum automatic window modules per facade: {request.Settings.MaximumAutomaticWindowModulesPerFacade}");
            text.AppendLine($"- Maximum automatic storeys: {request.Settings.MaximumAutomaticStoreys}");
            text.AppendLine($"- Legacy SolarTargets preview/reference geometry: {(request.GenerateSolarTargets ? "ON where unambiguous" : "LAZY / not requested")}");
            text.AppendLine("- Exact CAD-cut opaque/window Breps: DISABLED in Phase 6.13 hot path");
            text.AppendLine();
            text.AppendLine("SURFACE IDENTITY");
            text.AppendLine("- Each boundary owns one stable SurfaceDomainId/DomainRevision; planar and curved domains share the same analytical contract.");
            text.AppendLine("- Boundary.Role is a dominant/UI summary only; thermal compilation uses local Wall/Roof/Floor role partitions.");
            text.AppendLine("- Curved computational cells are cached once with area/centroid/normal/local-role/directional-band and reused by automatic opening masks.");
            text.AppendLine("- OpeningId follows LayoutRevision, not preview tessellation. Preview geometry may change without changing thermal/solar ownership.");
            text.AppendLine("- Automatic-opening viewport stand-off is resolved locally at each opening against the owning zone solid; the boundary-wide outward vector is fallback only. Analytical opening and solar geometry remain coincident with the host SurfaceDomain.");
            text.AppendLine("- Net opaque orientation areas are computed as gross sector area minus actual opening sector area; no uniform orientation scaling is used.");
            text.AppendLine("- SolarGridIdentitySeed is stable and spatial grid materialization is lazy; future external irradiance can bind by domain/grid identity.");
            text.AppendLine("- Manual transparent openings are fragmented into zone-owned wall/roof masks sharing SourceOpeningId; wall fragments compile as Window and roof fragments as Rooflight.");
            text.AppendLine();
            text.AppendLine("TIMINGS [s]");
            foreach (KeyValuePair<string, double> timing in model.TimingsSeconds)
                text.AppendLine($"- {timing.Key}: {timing.Value:F3}");
            if (validation.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("VALIDATION SUMMARY");
                text.AppendLine($"- Errors: {validation.Count(x => x.Severity == ValidationSeverity.Error)}");
                text.AppendLine($"- Warnings: {validation.Count(x => x.Severity == ValidationSeverity.Warning)}");
                text.AppendLine($"- Info: {validation.Count(x => x.Severity == ValidationSeverity.Info)}");
                foreach (IGrouping<string, ValidationMessage> group in validation
                    .GroupBy(x => x.Code, StringComparer.Ordinal)
                    .OrderByDescending(x => x.Max(y => y.Severity))
                    .ThenByDescending(x => x.Count())
                    .ThenBy(x => x.Key, StringComparer.Ordinal))
                {
                    ValidationSeverity severity = group.Max(x => x.Severity);
                    text.AppendLine($"  - [{severity}] {group.Key}: {group.Count()} instance(s)");
                }

                text.AppendLine();
                text.AppendLine("VALIDATION DETAILS");
                ValidationMessage[] previewPartial = validation
                    .Where(x => string.Equals(x.Code, "BC_WINDOW_PREVIEW_PARTIAL", StringComparison.Ordinal))
                    .ToArray();
                foreach (ValidationMessage message in validation
                    .Where(x => !string.Equals(x.Code, "BC_WINDOW_PREVIEW_PARTIAL", StringComparison.Ordinal)))
                {
                    text.AppendLine($"- [{message.Severity}] {message.Code}: {message.Text}" + (string.IsNullOrWhiteSpace(message.EntityId) ? string.Empty : " | " + message.EntityId));
                }
                if (previewPartial.Length > 0)
                {
                    text.AppendLine($"- [Info] BC_WINDOW_PREVIEW_PARTIAL: {previewPartial.Length} repetitive instance(s) omitted from detailed listing; see WINDOW PREVIEW COVERAGE and VALIDATION SUMMARY above.");
                }
            }
            return text.ToString();
        }

        private static double Get(IReadOnlyDictionary<string, double> values, string key)
        {
            double value;
            return values != null && values.TryGetValue(key, out value) ? value : 0.0;
        }

        private static MutableBoundary CloneTopologyBoundary(MutableBoundary source)
        {
            return new MutableBoundary
            {
                Id = source.Id,
                BuildingId = source.BuildingId,
                StoreyId = source.StoreyId,
                ZoneId = source.ZoneId,
                GeometryRevision = source.GeometryRevision,
                Geometry = source.Geometry,
                Box = source.Box,
                SourceFaceIndex = source.SourceFaceIndex,
                ZoneLevelIndex = source.ZoneLevelIndex,
                ZoneAutomatic = source.ZoneAutomatic,
                ZoneBottomZ = source.ZoneBottomZ,
                ZoneTopZ = source.ZoneTopZ,
                OutwardReferenceNormal = source.OutwardReferenceNormal,
                OutwardOrientationConfidence = source.OutwardOrientationConfidence,
                OwnerZoneGeometry = source.OwnerZoneGeometry,
                Role = source.Role,
                Condition = source.Condition,
                ThermalTreatment = source.ThermalTreatment,
                AdjacentZoneId = source.AdjacentZoneId,
                AdjacentBuildingId = source.AdjacentBuildingId,
                PairId = source.PairId,
                Profile = source.Profile,
                GrossAreaM2 = source.GrossAreaM2,
                GrossWallLikeAreaM2 = source.GrossWallLikeAreaM2,
                GrossRoofLikeAreaM2 = source.GrossRoofLikeAreaM2,
                GrossFloorLikeAreaM2 = source.GrossFloorLikeAreaM2,
                WallTiltDegrees = source.WallTiltDegrees,
                WallAzimuthDegrees = source.WallAzimuthDegrees,
                RoofTiltDegrees = source.RoofTiltDegrees,
                RoofAzimuthDegrees = source.RoofAzimuthDegrees,
                FloorTiltDegrees = source.FloorTiltDegrees,
                FloorAzimuthDegrees = source.FloorAzimuthDegrees,
                SurfaceDomainId = source.SurfaceDomainId,
                SurfaceDomainRevision = source.SurfaceDomainRevision,
                SurfaceDomainKind = source.SurfaceDomainKind,
                GrossAreaByOrientationM2 = new Dictionary<OrientationSector, double>(source.GrossAreaByOrientationM2),
                GrossWallAreaByOrientationM2 = new Dictionary<OrientationSector, double>(source.GrossWallAreaByOrientationM2),
                GrossAreaByDirectionalBandM2 = new Dictionary<int, double>(source.GrossAreaByDirectionalBandM2)
            };
        }

        private sealed class TopologyCacheState
        {
            public List<MutableBuilding> Buildings { get; set; } = new List<MutableBuilding>();
            public List<MutableZone> Zones { get; set; } = new List<MutableZone>();
            public IReadOnlyList<MutableBoundary> Boundaries { get; set; } = Array.Empty<MutableBoundary>();
            public IReadOnlyList<ValidationMessage> Validation { get; set; } = Array.Empty<ValidationMessage>();
        }

        private sealed class MutableBuilding
        {
            public string Id = string.Empty;
            public string ExternalKey = string.Empty;
            public string SourceGroup = string.Empty;
            public string GeometryRevision = string.Empty;
            public Brep Geometry = null!;
            public BoundingBox Box;
            public double VolumeM3;
            public readonly List<MutableUnzoned> Unzoned = new List<MutableUnzoned>();
        }

        private sealed class MutableZone
        {
            public string Id = string.Empty;
            public string BuildingId = string.Empty;
            public string StoreyId = string.Empty;
            public string ExternalKey = string.Empty;
            public string SourceGroup = string.Empty;
            public string GeometryRevision = string.Empty;
            public Brep Geometry = null!;
            public BoundingBox Box;
            public double VolumeM3;
            public double FloorAreaM2;
            public string FloorAreaResolutionMethod = string.Empty;
            public bool FloorAreaIsApproximate;
            public int FloorAreaSupportCellCount;
            public int SourceIndex;
            public int LevelIndex;
            public int ComponentIndex;
            public bool Automatic;
        }

        private sealed class MutableBoundary
        {
            public string Id = string.Empty;
            public string BuildingId = string.Empty;
            public string StoreyId = string.Empty;
            public string ZoneId = string.Empty;
            public string GeometryRevision = string.Empty;
            public Brep Geometry = null!;
            public BoundingBox Box;
            public int SourceFaceIndex;
            public int ZoneLevelIndex;
            public bool ZoneAutomatic;
            public double ZoneBottomZ;
            public double ZoneTopZ;
            public Vector3d OutwardReferenceNormal = Vector3d.Unset;
            public double OutwardOrientationConfidence;
            public Brep? OwnerZoneGeometry;
            public BoundaryRole Role;
            public BoundaryConditionKind Condition;
            public ThermalBoundaryTreatment ThermalTreatment;
            public string AdjacentZoneId = string.Empty;
            public string AdjacentBuildingId = string.Empty;
            public string PairId = string.Empty;
            public OrientationProfile Profile = null!;
            public double GrossAreaM2;
            public double OpeningAreaM2;
            public double WallOpeningAreaM2;
            public double RoofOpeningAreaM2;
            public double NetOpaqueAreaM2;
            public double GrossWallLikeAreaM2;
            public double GrossRoofLikeAreaM2;
            public double GrossFloorLikeAreaM2;
            public double NetWallOpaqueAreaM2;
            public double NetRoofOpaqueAreaM2;
            public double NetFloorOpaqueAreaM2;
            public double WallTiltDegrees;
            public double WallAzimuthDegrees;
            public double RoofTiltDegrees;
            public double RoofAzimuthDegrees;
            public double FloorTiltDegrees;
            public double FloorAzimuthDegrees;
            public string SurfaceDomainId = string.Empty;
            public string SurfaceDomainRevision = string.Empty;
            public SurfaceDomainKind SurfaceDomainKind;
            public Dictionary<OrientationSector, double> GrossAreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<OrientationSector, double> GrossWallAreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<OrientationSector, double> OpeningAreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<OrientationSector, double> NetOpaqueAreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<OrientationSector, double> NetWallAreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<int, double> GrossAreaByDirectionalBandM2 = new Dictionary<int, double>();
            public Dictionary<int, double> OpeningAreaByDirectionalBandM2 = new Dictionary<int, double>();
            public Dictionary<int, double> NetOpaqueAreaByDirectionalBandM2 = new Dictionary<int, double>();
            public List<string> OpeningIds = new List<string>();
            public List<string> SurfaceElementIds = new List<string>();
        }

        private sealed class MutableOpening
        {
            public string Id = string.Empty;
            public string SourceId = string.Empty;
            public double SourceAreaM2;
            public int FragmentIndex;
            public string BuildingId = string.Empty;
            public string StoreyId = string.Empty;
            public string ZoneId = string.Empty;
            public string HostBoundaryId = string.Empty;
            public string SurfaceElementId = string.Empty;
            public string GeometryRevision = string.Empty;
            public string LayoutRevision = string.Empty;
            public string SurfaceDomainId = string.Empty;
            public OpeningRepresentationKind Representation;
            public SurfaceElementKind Kind = SurfaceElementKind.Window;
            public Brep? Geometry;
            public Mesh? PreviewMesh;
            public Vector3d PreviewNormal = Vector3d.Unset;
            public double AreaM2;
            public double TiltDegrees;
            public double AzimuthDegrees;
            public Dictionary<OrientationSector, double> AreaByOrientationM2 = new Dictionary<OrientationSector, double>();
            public Dictionary<int, double> AreaByDirectionalBandM2 = new Dictionary<int, double>();
            public bool Manual;
        }

        private sealed class MutableUnzoned
        {
            public string Id = string.Empty;
            public string BuildingId = string.Empty;
            public string GeometryRevision = string.Empty;
            public Brep Geometry = null!;
            public string Reason = string.Empty;
            public double VolumeM3;
        }

        private sealed class ZoneAssignment
        {
            public string BuildingId = string.Empty;
            public double ContainmentFraction;
            public bool Ambiguous;
        }

        private sealed class AutoBuildingResult
        {
            public string BuildingId = string.Empty;
            public readonly List<MutableZone> Zones = new List<MutableZone>();
            public readonly List<MutableUnzoned> Unzoned = new List<MutableUnzoned>();
            public readonly List<ValidationMessage> Validation = new List<ValidationMessage>();
        }

        private sealed class ContactPlan
        {
            public MutableBoundary A = null!;
            public MutableBoundary B = null!;
            public bool Whole;
            public Brep? ProfileA;
            public Brep? ProfileB;
            public double Score;
            public bool ExplicitHorizontal;
            public IReadOnlyList<BoundaryPiece>? ExactPiecesA;
            public IReadOnlyList<BoundaryPiece>? ExactPiecesB;
        }

        private sealed class SurfaceBuildResult
        {
            public readonly List<SurfaceElementRecord> Elements = new List<SurfaceElementRecord>();
            // Preview/display geometry may be gross when exact opening subtraction is unavailable.
            public readonly Dictionary<string, Brep> Geometry = new Dictionary<string, Brep>(StringComparer.Ordinal);
            // Solar geometry is present only when the opaque/opening topology is exact enough to
            // prevent double counting. Windows always use their exact opening geometry.
            public readonly Dictionary<string, Brep> SolarGeometry = new Dictionary<string, Brep>(StringComparer.Ordinal);
        }
    }
}
