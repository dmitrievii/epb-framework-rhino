using IVANCALC.BuildingCreator.Core;
using IVANCALC.Analysis.Contracts;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Canonical Stage-C AT2025 authoring adapter. It maps the same BuildingCreator / Construction
/// Assignment / Indoor Conditions / Systems ownership used by the hourly route into the existing
/// certified Austrian monthly calculation graph. No AT monthly climate is synthesized into an
/// hourly dataset and no normative equation is duplicated here; this class is mapping/ownership only.
/// </summary>
public static class At2025AuthoringRuntime
{
    public const string ProfileId = "AT2025-STAGE-C-CANONICAL-AUTHORING-v1";

    public sealed record Materialization(
        EawModel? Model,
        IReadOnlyList<EawDiagnosticEntry> Diagnostics,
        bool IsReady);

    public static Materialization Materialize(
        BuildingModelSnapshot buildingModel,
        EawConstructionAssignment construction,
        EawClimateContextDefinition climate,
        IReadOnlyDictionary<string, EawUseContextDefinition> useByZoneId,
        EawHourlySystemOwnershipSet systemOwnership,
        EawBuildingSystems systems,
        AssessmentType assessment = AssessmentType.NewBuilding,
        EnvelopeDeclarations? envelopeDeclarations = null)
    {
        ArgumentNullException.ThrowIfNull(buildingModel);
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(useByZoneId);
        ArgumentNullException.ThrowIfNull(systemOwnership);
        ArgumentNullException.ThrowIfNull(systems);

        var diagnostics = new List<EawDiagnosticEntry>();
        try
        {
            if (assessment is not (AssessmentType.NewBuilding or AssessmentType.MajorRenovation))
                throw new ArgumentOutOfRangeException(nameof(assessment), "Only the existing new-building and major-renovation assessment routes are selectable.");
            if (!buildingModel.IsValid)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AustrianAuthoringBuildingInvalid,
                    "BuildingCreator IsValid=false. The AT and EPW routes now both require a valid Building Model; inspect upstream Building Model validation.", buildingModel.ModelId));
                foreach (var entry in buildingModel.Validation
                    .Where(x => string.Equals(x.Severity.ToString(), "Error", StringComparison.Ordinal))
                    .OrderBy(x => x.EntityId, StringComparer.Ordinal).ThenBy(x => x.Code, StringComparer.Ordinal))
                    diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AustrianAuthoringBuildingValidation,
                        $"entity={entry.EntityId}; code={entry.Code}; {entry.Text}", entry.EntityId));
            }
            if (climate.Mode != EawClimateModeKind.AtNormative || !climate.HasNormativeComparisonPair || climate.Site is null)
                throw new InvalidOperationException("AT2025 Stage-C materialization requires unified Climate in AT_NORMATIVE mode with both Reference and Site monthly datasets and a resolved physical site.");
            if (construction.BuildingModel is null || !string.Equals(construction.BuildingModel.ModelId, buildingModel.ModelId, StringComparison.Ordinal))
                throw new InvalidOperationException("Construction Context must belong to the supplied Building Model.");

            var zoneIds = buildingModel.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
            if (zoneIds.Count == 0) throw new InvalidOperationException("AT2025 EPB Model requires at least one zone.");
            if (!zoneIds.SetEquals(useByZoneId.Keys))
                throw new InvalidOperationException($"Indoor Conditions ownership must cover Building Model zones exactly. Expected=[{string.Join(',', zoneIds.OrderBy(x => x, StringComparer.Ordinal))}]; actual=[{string.Join(',', useByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal))}].");
            if (!systemOwnership.Covers(zoneIds))
                throw new InvalidOperationException("System ownership does not cover all Building Model zones.");

            envelopeDeclarations?.Validate(buildingModel);
            var capacities = EawResolvedEpbModelMaterializer.ResolveZoneThermalCapacity(buildingModel, construction, out var capacityDiagnostics);
            foreach (var d in envelopeDeclarations is null ? capacityDiagnostics : capacities.Values.Where(c => !envelopeDeclarations.MassClasses.ContainsKey(c.ZoneId)).SelectMany(c => c.Diagnostics).ToArray())
                diagnostics.Add(d.StartsWith("ERROR:", StringComparison.Ordinal)
                    ? EawDiagnosticsFactory.Error(DiagnosticCodes.AustrianAuthoringCapacity, d)
                    : EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringCapacity, d));

            var zones = BuildZones(buildingModel, useByZoneId, systemOwnership, capacities, diagnostics, envelopeDeclarations);
            var zonesWithoutInstalledHeating = zones.Count(z => !systemOwnership.ByZoneId[z.Id.Value].HeatingSystemInstalled);
            if (zonesWithoutInstalledHeating > 0)
                diagnostics.Add(EawDiagnosticsFactory.Info(
                    DiagnosticCodes.AustrianHeatingNotInstalledDemand,
                    $"{zonesWithoutInstalledHeating} AT2025 zone(s) have no installed heating system. Their B 8110 useful heating-need balance remains active from the use-profile heating criterion; H 5056 delivered-system calculation is not materialized for those zones."));
            var opaque = BuildOpaque(buildingModel, construction, diagnostics, envelopeDeclarations);
            var windows = BuildWindows(buildingModel, construction, diagnostics);
            var (linear, point) = BuildThermalBridges(buildingModel, construction, diagnostics);

            var ventilation = systems.Ventilation.Where(x => !x.IsPlaceholder && x.CoreVentilation is not null).Select(x => x.CoreVentilation!).ToArray();
            var air = systems.Ventilation.Where(x => !x.IsPlaceholder && x.AirTightness is not null).Select(x => x.AirTightness!).ToArray();
            if (ventilation.SelectMany(x => x.ZoneIds).Select(x => x.Value).Any(x => !zoneIds.Contains(x)) ||
                air.SelectMany(x => x.ZoneIds).Select(x => x.Value).Any(x => !zoneIds.Contains(x)))
                throw new InvalidOperationException("Ventilation/air-tightness ownership references a zone outside the Building Model.");

            var groups = useByZoneId.Values.Select(x => x.Profile?.Group).Where(x => x.HasValue).Select(x => x!.Value).Distinct().OrderBy(x => x).ToArray();
            if (groups.Length == 0)
                throw new InvalidOperationException("AT_NORMATIVE calculation requires Austrian B 8110 use-profile evidence. Select AT2025 as Indoor Conditions Source for the AT workflow.");
            if (useByZoneId.Values.Any(x => x.Profile is null))
                throw new InvalidOperationException("AT_NORMATIVE calculation cannot mix non-AT Indoor Conditions with Austrian B 8110 use profiles.");

            var inferredDwellings = InferDwellingUnits(useByZoneId.Values.Select(x => x.ProfileId));
            var category = groups.Contains(UsageProfileGroup.NonResidential)
                ? BuildingCategory.NonResidentialBuilding
                : inferredDwellings is > 1 ? BuildingCategory.MultiFamilyHouse : BuildingCategory.SingleFamilyHouse;
            var gfa = zones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
            var volume = zones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
            var envelopeArea = opaque.Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding).Sum(x => x.AreaSquareMetres)
                + windows.Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding).Sum(x => x.GrossAreaSquareMetres);
            var storeys = Math.Max(1, buildingModel.Storeys.Select(x => x.StoreyId).Distinct(StringComparer.Ordinal).Count());
            var building = new BuildingDefinition(
                buildingModel.ModelId,
                gfa,
                volume,
                Math.Max(envelopeArea, 1e-9),
                storeys,
                Provenance(EvidenceType.DesignValue, "StageC/BuildingCreator geometry"),
                ReferenceFloorAreaBasis.GrossFloorAreaFactor,
                null,
                inferredDwellings);

            var bundesland = climate.SiteMonthlyAt2025?.Location.FederalStateCode
                ?? climate.ReferenceMonthlyAt2025?.Location.FederalStateCode
                ?? "AT";
            var project = new EawProject(
                EawProjectSchema.Current,
                new ProjectId("STAGEC-AT-" + EawFingerprint.Short(new { buildingModel.ModelId, climate.CadastralCommunityNumber, climate.ElevationMetres, zones = zones.Select(x => x.Id.Value).ToArray() })),
                new ProjectMetadata(buildingModel.ModelId, null, "IVANCALC Stage-C", new DateTimeOffset(2025, 10, 15, 0, 0, 0, TimeSpan.Zero), notes: "Canonical Stage-C AT2025 authoring route."),
                new RegulatoryContext("AT", bundesland, At2025NormativeProfile.Id, "2025-10", new DateOnly(2025, 10, 15), assessment, category),
                climate.Site,
                building,
                zones,
                opaque,
                windows,
                linear,
                point,
                air,
                ventilation,
                ExternalBalanceTransfers.Empty);

            var lighting = systems.Lighting.Where(x => !x.IsPlaceholder && x.Definition is not null).Select(x => x.Definition!).ToArray();
            var systemDefinitions = BuildingModelComponentRuntime.MaterializeModelDefinitions(systems, ventilation, zones, diagnostics, groups.Length > 1);
            var opaqueSolar = BuildOpaqueSolarInputs(opaque, construction, buildingModel, diagnostics);
            var partitions = ConstructionComponentRuntime.BuildRegulatoryPartitions(
                project, groups, opaqueSolar, lighting, systemDefinitions.HeatingDhw, systemDefinitions.Rlt, systemDefinitions.Cooling, diagnostics);
            var partitionByZone = new Dictionary<string, EawRegulatoryPartition>(StringComparer.Ordinal);
            foreach (var partition in partitions)
                foreach (var id in partition.ZoneIds)
                    if (!partitionByZone.TryAdd(id, partition))
                        throw new InvalidOperationException($"Regulatory partition overlap for zone '{id}'.");
            if (partitionByZone.Count != zones.Count)
                throw new InvalidOperationException("Regulatory partitions do not cover all zones exactly once.");

            var ownership = zones.ToDictionary(
                z => z.Id.Value,
                z =>
                {
                    var use = useByZoneId[z.Id.Value];
                    var partition = partitionByZone[z.Id.Value];
                    return new EawZoneUseOwnershipData(z.Id.Value, z.UsageProfileId.Value, use.Profile!.Group.ToString(), partition.PartitionId, partition.BuildingCategory.ToString());
                },
                StringComparer.Ordinal);

            var hasExplicitBridges = linear.Count > 0 || point.Count > 0;
            var bridgeMethod = systems.RequestedThermalBridgePolicy switch
            {
                EawThermalBridgePolicy.Detailed => ThermalBridgeCalculationMethod.ExplicitValues,
                EawThermalBridgePolicy.NormativeSimplified => ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
                _ => hasExplicitBridges ? ThermalBridgeCalculationMethod.ExplicitValues : ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            };
            if (systems.RequestedThermalBridgePolicy == EawThermalBridgePolicy.Detailed && !hasExplicitBridges)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AustrianAuthoringBridgeEvidenceMissing, "Thermal Bridge Policy is Detailed but no explicit ψ/χ bridge evidence is available."));

            var surfaceClasses = buildingModel.Boundaries
                .Where(x => x.NetOpaqueAreaM2 > 1e-9)
                .ToDictionary(x => x.BoundaryId, SurfaceClass, StringComparer.Ordinal);
            var envelopeOrientationAreas = BuildEnvelopeOrientationAreas(buildingModel);
            var (horizontalUpArea, horizontalDownArea) = BuildExactHorizontalEnvelopeAreas(buildingModel);
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.AustrianExactEnvelopeOrientation,
                $"Retained exact BuildingCreator local-normal orientation ownership for {envelopeOrientationAreas.Count} envelope element(s); horizontal up={horizontalUpArea:0.###} m², down={horizontalDownArea:0.###} m². Curved-facade diagnostic charts do not collapse these areas to one mean azimuth."));
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringNormativeClimatePair, "AT_NORMATIVE Climate retained as the mandatory Reference+Site pair. The Austrian calculation graph resolves both climate states from the physical site identity; no monthly-to-hourly conversion is performed."));
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringProductionRoute, "Canonical EPB Model uses the existing AT2025 B 8110/H505x/H5050 production graph; this adapter owns only stable-ID mapping and authoring ownership."));

            // The EPB Model fingerprint is also the deterministic calculation-cache boundary.
            // It must therefore own every calculation-affecting value, not merely stable object ids.
            // In particular, BuildingCreator keeps ModelId stable while openings can be resized; omitting
            // the materialized project geometry here caused native MONTHLY to return a stale cached result.
            var fingerprint = EawFingerprint.Of(new
            {
                ProfileId,
                Project = project,
                Climate = climate,
                Systems = systems.ValueFingerprint,
                OpaqueSolar = opaqueSolar,
                Lighting = lighting,
                HeatingDhw = systemDefinitions.HeatingDhw,
                Rlt = systemDefinitions.Rlt,
                Cooling = systemDefinitions.Cooling,
                SolarThermal = systemDefinitions.SolarThermal,
                Photovoltaic = systemDefinitions.Photovoltaic,
                Battery = systemDefinitions.Battery,
                Chp = systemDefinitions.Chp,
                ThermalBridgeMethod = bridgeMethod,
                SurfaceClasses = surfaceClasses.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray(),
                EnvelopeOrientationAreas = envelopeOrientationAreas
                    .OrderBy(x => x.Key, StringComparer.Ordinal)
                    .Select(x => new { x.Key, Areas = x.Value.OrderBy(y => y.Key, StringComparer.Ordinal).ToArray() })
                    .ToArray(),
                EnvelopeHorizontalUpArea = horizontalUpArea,
                EnvelopeHorizontalDownArea = horizontalDownArea,
                Partitions = partitions,
                Ownership = ownership.OrderBy(x => x.Key, StringComparer.Ordinal).ToArray(),
            });
            var model = new EawModel($"AT2025 EPB Model {buildingModel.ModelId}; zones={zones.Count}; partitions={partitions.Count}", fingerprint, false)
            {
                CoreProject = project,
                Systems = systems,
                ClimateBasis = ClimateBasis.Site,
                ClimateContext = climate,
                AuthoringRoute = "AT_NORMATIVE",
                OpaqueSolarInputs = opaqueSolar,
                LightingDefinitions = lighting,
                HeatingDhwDefinitions = systemDefinitions.HeatingDhw,
                RltDefinitions = systemDefinitions.Rlt,
                CoolingDefinitions = systemDefinitions.Cooling,
                SolarThermalDefinitions = systemDefinitions.SolarThermal,
                PhotovoltaicDefinitions = systemDefinitions.Photovoltaic,
                BatteryDefinitions = systemDefinitions.Battery,
                ChpDefinitions = systemDefinitions.Chp,
                ThermalBridgeMethod = bridgeMethod,
                SystemPresetManifest = systems.PresetManifest is null ? null : systems.PresetManifest with { ThermalBridgeMethod = bridgeMethod },
                OpaqueSurfaceClasses = surfaceClasses,
                EnvelopeOrientationAreasM2ByElementId = envelopeOrientationAreas,
                EnvelopeHorizontalUpAreaSquareMetres = horizontalUpArea,
                EnvelopeHorizontalDownAreaSquareMetres = horizontalDownArea,
                RegulatoryPartitions = partitions,
                UseOwnershipByZoneId = ownership,
                AuthoringDiagnostics = diagnostics.ToArray(),
            };

            var ready = !diagnostics.Any(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
            return new Materialization(model, diagnostics, ready);
        }
        catch (Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.AustrianAuthoringFailed, ex.Message));
            return new Materialization(null, diagnostics, false);
        }
    }

    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, double>> BuildEnvelopeOrientationAreas(
        BuildingModelSnapshot model)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal);

        // Stage-C currently materializes one opaque core element per BoundaryId. Preserve the
        // BuildingCreator local-normal area ownership under that same core id so curved facades
        // remain distributed over N/NE/E/SE/S/SW/W/NW instead of being collapsed to the
        // boundary's area-weighted mean azimuth. Horizontal ownership is retained in the map but
        // ignored by the orientation rose, which reports it separately.
        foreach (BoundaryRecord boundary in model.Boundaries)
        {
            if (boundary.Condition is not (BoundaryConditionKind.Outdoors or BoundaryConditionKind.Ground) ||
                !(boundary.NetOpaqueAreaM2 > 1.0e-9)) continue;
            var areas = boundary.NetOpaqueAreaByOrientationM2
                .Where(x => x.Value > 1.0e-12)
                .ToDictionary(x => x.Key.ToString(), x => x.Value, StringComparer.Ordinal);
            if (areas.Count > 0) result[boundary.BoundaryId] = areas;
        }

        var boundaries = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        foreach (OpeningRecord opening in model.Openings)
        {
            if (!(opening.AreaM2 > 1.0e-9) ||
                !boundaries.TryGetValue(opening.HostBoundaryId, out BoundaryRecord? host) ||
                host.Condition != BoundaryConditionKind.Outdoors) continue;
            var areas = opening.AreaByOrientationM2
                .Where(x => x.Value > 1.0e-12)
                .ToDictionary(x => x.Key.ToString(), x => x.Value, StringComparer.Ordinal);
            if (areas.Count > 0) result[opening.OpeningId] = areas;
        }
        return result;
    }

    internal static (double Up, double Down) BuildExactHorizontalEnvelopeAreas(BuildingModelSnapshot model)
    {
        double up = model.SurfaceElements
            .Where(x => x.Condition == BoundaryConditionKind.Outdoors &&
                        x.Kind is SurfaceElementKind.OpaqueRoof or SurfaceElementKind.Rooflight)
            .Sum(x => x.AreaM2);
        double down = model.SurfaceElements
            .Where(x => x.Condition == BoundaryConditionKind.Outdoors &&
                        x.Kind == SurfaceElementKind.OpaqueFloor)
            .Sum(x => x.AreaM2);
        return (Math.Max(0.0, up), Math.Max(0.0, down));
    }

    private static IReadOnlyList<EawUseZone> BuildZones(
        BuildingModelSnapshot model,
        IReadOnlyDictionary<string, EawUseContextDefinition> useByZoneId,
        EawHourlySystemOwnershipSet systemOwnership,
        IReadOnlyDictionary<string, EawZoneThermalCapacityResolution> capacities,
        List<EawDiagnosticEntry> diagnostics, EnvelopeDeclarations? declarations = null)
    {
        var result = new List<EawUseZone>();
        foreach (var zone in model.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
        {
            if (!useByZoneId.TryGetValue(zone.ZoneId, out var use))
                throw new InvalidOperationException($"No Indoor Conditions owner exists for zone '{zone.ZoneId}'.");
            if (!systemOwnership.ByZoneId.TryGetValue(zone.ZoneId, out var system))
                throw new InvalidOperationException($"No system owner exists for zone '{zone.ZoneId}'.");
            var mass = declarations?.MassClasses.GetValueOrDefault(zone.ZoneId)?.MassClass ?? ConstructionMassClass.ExplicitHeatCapacity;
            capacities.TryGetValue(zone.ZoneId, out var capacity);
            if (mass == ConstructionMassClass.ExplicitHeatCapacity && (capacity is null || !(capacity.OpaqueEffectiveHeatCapacityJoulesPerKelvin > 0d)))
                throw new InvalidOperationException($"Zone '{zone.ZoneId}' has no positive resolved effective heat capacity. A U-only construction therefore requires an explicit C Class / mass contract rather than invented layers.");
            var name = !string.IsNullOrWhiteSpace(zone.ExternalKey) ? zone.ExternalKey : !string.IsNullOrWhiteSpace(zone.SourceGroup) ? $"{zone.SourceGroup} {zone.ComponentIndex + 1}" : zone.ZoneId;
            result.Add(new EawUseZone(
                new ZoneId(zone.ZoneId),
                name,
                new UsageProfileId(use.ProfileId),
                zone.FloorAreaM2,
                zone.VolumeM3,
                mass,
                mass == ConstructionMassClass.ExplicitHeatCapacity ? capacity!.OpaqueEffectiveHeatCapacityJoulesPerKelvin / 1000d : null,
                IsHeated: true,
                IsCooled: system.CoolingSystemInstalled,
                Provenance: Provenance(EvidenceType.DesignValue, declarations?.MassClasses.GetValueOrDefault(zone.ZoneId)?.Source ?? "StageC/CanonicalAuthoring"))
            {
                ResidentialCoolingInternalGainsWattsPerSquareMetre=use.ResidentialCoolingInternalGainsWattsPerSquareMetre,
                // Carry only explicit project overrides. UsageProfileId remains the sole profile identity;
                // downstream calculation resolves the source profile and applies these values on demand.
                ProfileOverrides=use.ProfileOverrides,
            });
            if (use.Diagnostics?.Any(x => x.Contains("ZONE_MANAGER_PROJECT_PROFILE_OVERRIDE", StringComparison.Ordinal)) == true && use.Profile is { } sourceProfile)
            {
                var resolvedProfile = UsageProfileOverrideResolution.Apply(sourceProfile, use.ProfileOverrides);
                diagnostics.Add(EawDiagnosticsFactory.Info(
                    DiagnosticCodes.AustrianProfileOverride,
                    $"Zone '{zone.ZoneId}' applies project overrides on source profile={sourceProfile.Id.Value}: thetaH={resolvedProfile.HeatingSetpointCelsius:0.###} °C; thetaC={(resolvedProfile.CoolingSetpointCelsius?.ToString("0.###") ?? "N/A")} °C; nHyg={resolvedProfile.HygienicAirChangePerHour:0.###} 1/h; nRLT={(resolvedProfile.RltAirChangePerHour?.ToString("0.###") ?? "N/A")} 1/h; nNight={(resolvedProfile.NightAirChangePerHour?.ToString("0.###") ?? "N/A")} 1/h; qiH={resolvedProfile.InternalGainsHeatingWattsPerSquareMetre:0.###} W/m²; qiC={(resolvedProfile.InternalGainsCoolingWattsPerSquareMetre?.ToString("0.###") ?? "N/A")} W/m²; DHW={resolvedProfile.DailyDhwHeatDemandWhPerSquareMetre:0.###} Wh/(m²·d). Source identity remains {sourceProfile.Id.Value}.",
                    zone.ZoneId));
            }
        }
        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringZonesMapped, $"Mapped {result.Count} stable Building Model zone(s) to AT2025 use/system ownership."));
        return result;
    }

    private static IReadOnlyList<OpaqueEnvelopeElement> BuildOpaque(BuildingModelSnapshot model, EawConstructionAssignment construction, List<EawDiagnosticEntry> diagnostics, EnvelopeDeclarations? declarations = null)
    {
        var result = new List<OpaqueEnvelopeElement>();
        foreach (var boundary in model.Boundaries.OrderBy(x => x.BoundaryId, StringComparer.Ordinal))
        {
            if (!(boundary.NetOpaqueAreaM2 > 1e-9)) continue;
            var declared = declarations?.Boundaries.GetValueOrDefault(boundary.BoundaryId);
            if (boundary.Condition is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding || (boundary.Condition == BoundaryConditionKind.InteriorUnmodelledSpace && declared is null)) continue;
            if (boundary.Condition == BoundaryConditionKind.Unresolved)
                throw new InvalidOperationException($"Boundary '{boundary.BoundaryId}' remains unresolved and cannot enter the AT2025 calculation model.");
            if (boundary.Condition is not (BoundaryConditionKind.Outdoors or BoundaryConditionKind.Ground or BoundaryConditionKind.InteriorUnmodelledSpace)) continue;
            var role = EawResolvedEpbModelMaterializer.ResolveRole(boundary);
            var assigned = construction.ResolveOpaque(role, boundary.BoundaryId);
            var u = assigned.ThermalPerformance.For(ConstructionAssignmentMaterializer.DirectionFor(role)).ThermalTransmittanceWattsPerSquareMetreKelvin;
            var type = declared is not null ? BoundaryType.UnconditionedSpace : boundary.Condition == BoundaryConditionKind.Ground ? BoundaryType.Ground : BoundaryType.OutdoorAir;
            var fH = declared?.HeatingFactor ?? 1d; var fC = declared?.CoolingFactor ?? 1d; double? cap = null;
            if (type == BoundaryType.Ground)
            {
                var correction = B8110GroundTemperatureCorrectionCatalog.Resolve(role == EawConstructionRole.GroundWall, boundary.MinimumElevationM, boundary.MaximumElevationM, model.GroundElevationM);
                fH = correction.HeatingFactor; fC = correction.CoolingFactor; cap = correction.MaximumCorrectedTransmittanceWattsPerSquareMetreKelvin;
            }
            result.Add(new OpaqueEnvelopeElement(
                new ElementId(boundary.BoundaryId),
                new ZoneId(boundary.ZoneId),
                boundary.BoundaryId,
                type,
                boundary.NetOpaqueAreaM2,
                u,
                fH,
                fC,
                SurfaceOrientation.NormalizeAzimuth(boundary.AzimuthDegrees),
                Math.Clamp(boundary.TiltDegrees, 0d, 90d),
                Provenance(EvidenceType.DesignValue, $"StageC/{assigned.ShortName}/{assigned.ThermalPerformance.StandardId}" + (declared is null ? "" : $"; unconditioned={declared.Source}")),
                cap,
                cap) { SolarAbsorptance=assigned.SolarAbsorptance });
        }
        if (result.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AustrianAuthoringOpaqueEnvelopeMissing, "AT2025 model contains no opaque external/ground elements."));
        return result;
    }

    private static IReadOnlyList<TransparentEnvelopeElement> BuildWindows(BuildingModelSnapshot model, EawConstructionAssignment construction, List<EawDiagnosticEntry> diagnostics)
    {
        var byBoundary = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var result = new List<TransparentEnvelopeElement>();
        foreach (var opening in model.Openings.OrderBy(x => x.OpeningId, StringComparer.Ordinal))
        {
            if (!(opening.AreaM2 > 1e-9)) continue;
            if (!byBoundary.TryGetValue(opening.HostBoundaryId, out var host))
                throw new InvalidOperationException($"Opening '{opening.OpeningId}' references missing host boundary '{opening.HostBoundaryId}'.");
            if (host.Condition != BoundaryConditionKind.Outdoors)
            {
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringNonOutdoorOpeningExcluded, $"Opening '{opening.OpeningId}' is not outdoors and is excluded from the AT2025 external-envelope spine.", opening.OpeningId));
                continue;
            }
            var window = construction.ResolveWindow(opening.OpeningId);
            var ov = construction.WindowOverride(opening.OpeningId);
            var fixedShading = FixedShadingMonthlyRuntime.Resolve(model, opening, ov);
            var fsH = fixedShading.HeatingFactor;
            var fsC = fixedShading.CoolingFactor;
            if (fixedShading.ReMaterialized)
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-FIXED-SHADING-REMATERIALIZED", $"Opening '{opening.OpeningId}': monthly Fs,h/Fs,c were restored from retained parametric fixed-shading geometry ({fixedShading.Source}).", opening.OpeningId));
            var gTot = ov?.ActivatedSolarEnergyTransmittance;
            var control = ResolveShadingControl(ov?.SolarProtectionControl, gTot);
            result.Add(new TransparentEnvelopeElement(
                new ElementId(opening.OpeningId),
                new ZoneId(opening.ZoneId),
                opening.OpeningId,
                BoundaryType.OutdoorAir,
                opening.AreaM2,
                window.EffectiveGlazingFraction,
                window.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin,
                window.SolarEnergyTransmittance,
                SurfaceOrientation.NormalizeAzimuth(opening.AzimuthDegrees),
                Math.Clamp(opening.TiltDegrees, 0d, 90d),
                new SolarShadingDefinition(control, fsH, fsC, gTot, null, string.IsNullOrWhiteSpace(ov?.SolarProtectionLowGtotJustification)?null:ov.SolarProtectionLowGtotJustification),
                Provenance(EvidenceType.DesignValue, $"StageC/{window.ShortName}/{window.ThermalPerformance.StandardId}; override={ov?.Source ?? "none"}")));
        }
        return result;
    }

    internal static ShadingControlMode ResolveShadingControl(string? control, double? activatedG)
    {
        if (!activatedG.HasValue) return ShadingControlMode.None;
        var key = (control ?? string.Empty).Trim().ToUpperInvariant();
        if (key is "PRECAUTIONARY_MANUAL" or "NORMATIVEPRECAUTIONARYMANUAL") return ShadingControlMode.NormativePrecautionaryManual;
        if (key.Contains("AUTO", StringComparison.Ordinal) || key.Contains("IRRADIANCE", StringComparison.Ordinal) || key.Contains("TEMP", StringComparison.Ordinal)) return ShadingControlMode.NormativeAutomatic;
        if (key.Contains("MANUAL", StringComparison.Ordinal)) return ShadingControlMode.NormativeReactiveManual;
        return ShadingControlMode.NormativeAutomatic;
    }

    private static (IReadOnlyList<LinearThermalBridge> Linear, IReadOnlyList<PointThermalBridge> Point) BuildThermalBridges(
        BuildingModelSnapshot model, EawConstructionAssignment construction, List<EawDiagnosticEntry> diagnostics)
    {
        var zones = model.Zones.Select(x => x.ZoneId).ToHashSet(StringComparer.Ordinal);
        var linear = new List<LinearThermalBridge>();
        var point = new List<PointThermalBridge>();
        foreach (var b in construction.LinearThermalBridges)
        {
            var allocations = Allocations(b.ResolvedZoneAllocations, b.ResolvedZoneIds, b.Performance.ConductanceWattsPerKelvin, zones);
            foreach (var a in allocations)
                linear.Add(new LinearThermalBridge(new ElementId($"TB-L-{b.JunctionId ?? b.Performance.BridgeId}-{a.ZoneId}"), new ZoneId(a.ZoneId), b.JunctionId ?? b.Performance.BridgeId, 1d, a.ConductanceWattsPerKelvin, Provenance(EvidenceType.DesignValue, "StageC/stable-zone conductance allocation")));
        }
        foreach (var b in construction.PointThermalBridges)
        {
            var allocations = Allocations(b.ResolvedZoneAllocations, b.ResolvedZoneIds, b.Performance.PointThermalTransmittanceWattsPerKelvin, zones);
            foreach (var a in allocations)
                point.Add(new PointThermalBridge(new ElementId($"TB-P-{b.Performance.BridgeId}-{a.ZoneId}"), new ZoneId(a.ZoneId), b.Performance.BridgeId, 1, a.ConductanceWattsPerKelvin, Provenance(EvidenceType.DesignValue, "StageC/stable-zone conductance allocation")));
        }
        if (linear.Count + point.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringBridgesAllocated, $"Retained {linear.Count} linear and {point.Count} point stable-zone thermal-bridge conductance allocations."));
        return (linear, point);

        static IReadOnlyList<EawThermalBridgeZoneAllocation> Allocations(IReadOnlyList<EawThermalBridgeZoneAllocation> explicitAllocations, IReadOnlyList<string> declared, double conductance, IReadOnlySet<string> known)
        {
            if (explicitAllocations.Count > 0) return explicitAllocations;
            if (declared.Count == 1 && known.Contains(declared[0])) return new[] { new EawThermalBridgeZoneAllocation(declared[0], conductance) };
            if (declared.Count == 0 && known.Count == 1) return new[] { new EawThermalBridgeZoneAllocation(known.Single(), conductance) };
            throw new InvalidOperationException("A thermal bridge with multi-zone or absent ownership requires explicit ZoneAllocations before AT2025 materialization.");
        }
    }

    private static IReadOnlyList<OpaqueSolarGainInput> BuildOpaqueSolarInputs(
        IReadOnlyList<OpaqueEnvelopeElement> opaque,
        EawConstructionAssignment construction,
        BuildingModelSnapshot model,
        List<EawDiagnosticEntry> diagnostics)
    {
        var catalog = new B8110SolarFactorCatalog();
        var boundaries = model.Boundaries.ToDictionary(x => x.BoundaryId, StringComparer.Ordinal);
        var result = new List<OpaqueSolarGainInput>();
        foreach (var element in opaque.Where(x => x.BoundaryType == BoundaryType.OutdoorAir))
        {
            try
            {
                if (!boundaries.TryGetValue(element.Id.Value, out var boundary)) continue;
                var role = EawResolvedEpbModelMaterializer.ResolveRole(boundary);
                var assigned = construction.ResolveOpaque(role, boundary.BoundaryId);
                var colour = assigned.SurfaceColourClass switch
                {
                    EawSurfaceColourClass.Light => OpaqueSurfaceColour.White,
                    EawSurfaceColourClass.Dark => OpaqueSurfaceColour.Black,
                    _ => OpaqueSurfaceColour.Grey,
                };
                var category = element.TiltDegrees switch
                {
                    <= 15d => OpaqueSurfaceSolarCategory.HorizontalOrLowSlope,
                    >= 75d => OpaqueSurfaceSolarCategory.VerticalOrNearVertical,
                    _ => OpaqueSurfaceSolarCategory.Inclined,
                };
                double zon;
                string table16Provenance;
                try
                {
                    zon = catalog.ResolveOpaqueOrientationTiltFactorExact(element.TiltDegrees, element.AzimuthDegrees);
                    table16Provenance = "Table16Exact";
                }
                catch (ArgumentException)
                {
                    zon = catalog.ResolveOpaqueOrientationTiltFactorPrepared(element.TiltDegrees, element.AzimuthDegrees);
                    table16Provenance = "Table16PreparedInterpolated";
                    diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.AustrianAuthoringOpaqueSolarInterpolated, $"Opaque monthly solar term for '{element.Id.Value}' uses documented cyclic-azimuth / adjacent-tilt preparation from B 8110-6-1 Table 16 nodes (tilt={element.TiltDegrees:0.###}°, azimuth={element.AzimuthDegrees:0.###}°).", element.Id.Value));
                }
                result.Add(new OpaqueSolarGainInput(
                    element.Id, zon,
                    catalog.ResolveOpaqueIrradiationCorrectionExact(category, colour),
                    $"StageC/B8110-6-1/{table16Provenance}-Table17/{category}/{colour}"));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AustrianAuthoringOpaqueSolarUnavailable, $"Opaque monthly solar term for '{element.Id.Value}' could not be prepared from B 8110-6-1 Tables 16-17: {ex.Message}", element.Id.Value));
            }
        }
        return result;
    }

    internal static int? InferDwellingUnits(IEnumerable<string> profileIds)
    {
        var ids = profileIds.Select(x => (x ?? string.Empty).Trim().ToUpperInvariant()).ToArray();
        if (ids.Any(x => x == "WG_10_PLUS")) return 10;
        if (ids.Any(x => x == "WG_3_9")) return 3;
        if (ids.Any(x => x == "WG_1_2")) return 1;
        return null;
    }

    internal static string SurfaceClass(BoundaryRecord boundary) => boundary.Condition switch
    {
        BoundaryConditionKind.Ground => "Ground / foundation",
        BoundaryConditionKind.Outdoors when boundary.Role == BoundaryRole.Roof => "Roof",
        BoundaryConditionKind.Outdoors when boundary.Role == BoundaryRole.Floor => "Floor over outdoor",
        BoundaryConditionKind.Outdoors when boundary.Role == BoundaryRole.Wall => "Wall",
        _ => "Other opaque",
    };

    private static ValueProvenance Provenance(EvidenceType evidence, string source) => new(evidence, source);
}
