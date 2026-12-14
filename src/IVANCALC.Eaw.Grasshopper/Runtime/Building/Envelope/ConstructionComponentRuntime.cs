using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso6946;
using IVANCALC.Epb.Iso10077;
using IVANCALC.Epb.Iso52022;
using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using CoreBoundary = IVANCALC.Eaw.Core.Model.BoundaryType;
using CoreBuildingCategory = IVANCALC.Eaw.Core.Model.BuildingCategory;
using CoreClimateBasis = IVANCALC.Eaw.Core.Model.ClimateBasis;
using CoreClimateRegion = IVANCALC.Eaw.Core.Model.ClimateRegion;
using CoreMass = IVANCALC.Eaw.Core.Model.ConstructionMassClass;
using CoreVentilationMode = IVANCALC.Eaw.Core.Model.VentilationMode;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Functional Phase 4.2 project/location/profile/geometry dispatch. The structural systems aggregate
/// also accepts the typed Phase 4.3 engineering-system contracts without reimplementing calculations.
/// </summary>
public static class ConstructionComponentRuntime
{
    private static readonly At2025ClimateDataRepository Repository = new();
    private static readonly At2025UsageProfileService UsageProfiles = new(Repository);
    private static readonly At2025ClimateService ClimateService = new(Repository);
    private static readonly B8110SolarFactorCatalog SolarFactors = new();
    private static readonly B8110LightingRoomLoadFactorCatalog LightingRoomLoads = new();

    private static readonly IReadOnlySet<string> Implemented = new HashSet<string>(StringComparer.Ordinal)
    {
        "eaw.project.metadata", "eaw.project.location", "eaw.project.model",
        "eaw.geometry.zone", "eaw.geometry.material-layer", "eaw.geometry.opaque-construction", "eaw.geometry.window-construction",
        "eaw.geometry.fixed-shading", "eaw.geometry.solar-protection", "eaw.geometry.opaque-surface",
        "eaw.geometry.window", "eaw.geometry.thermal-bridge", "eaw.geometry.building",
        "eaw.profile.zone-use", "eaw.profile.ventilation", "eaw.profile.lighting",
        "eaw.system.building-systems",
    };

    public static IReadOnlySet<string> ImplementedContractIds => Implemented;

    public static bool TrySolve(string contractId, IGH_DataAccess da)
    {
        if (!Implemented.Contains(contractId)) return false;
        try
        {
            switch (contractId)
            {
                case "eaw.project.metadata": SolveProjectMetadata(da); break;
                case "eaw.project.location": SolveLocation(da); break;
                case "eaw.project.model": SolveModel(da); break;
                case "eaw.geometry.zone": SolveZone(da); break;
                case "eaw.geometry.material-layer": SolveMaterialLayer(da); break;
                case "eaw.geometry.opaque-construction": SolveOpaqueConstruction(da); break;
                case "eaw.geometry.window-construction": SolveWindowConstruction(da); break;
                case "eaw.geometry.fixed-shading": SolveFixedShading(da); break;
                case "eaw.geometry.solar-protection": SolveSolarProtection(da); break;
                case "eaw.geometry.opaque-surface": SolveOpaqueSurface(da); break;
                case "eaw.geometry.window": SolveWindow(da); break;
                case "eaw.geometry.thermal-bridge": SolveThermalBridge(da); break;
                case "eaw.geometry.building": SolveBuilding(da); break;
                case "eaw.profile.zone-use": SolveZoneUse(da); break;
                case "eaw.profile.ventilation": SolveVentilation(da); break;
                case "eaw.profile.lighting": SolveLighting(da); break;
                case "eaw.system.building-systems": SolveBuildingSystems(da); break;
                default: return false;
            }
        }
        catch (Exception ex)
        {
            EmitFailure(contractId, da, ex);
        }
        return true;
    }

    private static void SolveProjectMetadata(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var name = EawDataAccess.Text(da, 0, "Project");
        if (string.IsNullOrWhiteSpace(name)) name = "Project";
        var description = EawDataAccess.Text(da, 1);
        var number = EawDataAccess.Text(da, 2);
        var author = EawDataAccess.Text(da, 3);
        var core = new ProjectMetadata(name, EmptyToNull(number), EmptyToNull(author), DateTimeOffset.UnixEpoch, notes: EmptyToNull(description));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-PROJ-010", "Project Metadata is optional report metadata; building category and regulatory context are inferred by Model from physical zone inputs."));
        var seed = new { core.ProjectName, core.ProjectNumber, core.PreparedBy, core.Notes };
        var value = new EawProjectMetadata(core.ProjectName, EawFingerprint.Of(seed), false)
        {
            CoreMetadata = core,
            BuildingCategory = Gh.BuildingCategory.Automatic.ToString(),
            Description = description,
        };
        da.SetData(0, new EawProjectMetadataGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Project Metadata", diagnostics)));
    }

    private static void SolveLocation(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var place = EawDataAccess.Text(da, 0);
        var kgnr = EawDataAccess.Integer(da, 1, 0);
        var elevationOverride = EawDataAccess.NullableNumber(da, 2);
        var ghBasis = EawDataAccess.EnumValue(da, 3, Gh.ClimateBasis.Site);
        var basis = ghBasis == Gh.ClimateBasis.Reference ? CoreClimateBasis.Reference : CoreClimateBasis.Site;
        LocationClimateRecord? record;
        if (kgnr > 0)
        {
            record = Repository.GetLocationByCadastralCommunityNumber(kgnr);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(place))
                throw new ArgumentException("Supply an Austrian Place name (for example Schladming) or an exact KGNR.");
            var matches = Repository.FindLocationsByName(place);
            if (matches.Count != 1)
                throw new InvalidOperationException(matches.Count == 0
                    ? $"No AT2025 climate location matches '{place}'."
                    : $"Location '{place}' is ambiguous ({matches.Count} records); supply KGNR.");
            record = matches[0];
        }
        var elevation = elevationOverride ?? 0.5 * (record.ElevationMinimumMetres + record.ElevationMaximumMetres);
        if (!elevationOverride.HasValue && record.ElevationMinimumMetres != record.ElevationMaximumMetres)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-LOC-012", $"Elevation was not supplied; cadastral-range midpoint {elevation:0.##} m is used and reported. Connect Elevation when the project elevation is known."));
        if (elevation < record.ElevationMinimumMetres || elevation > record.ElevationMaximumMetres)
            throw new ArgumentOutOfRangeException(nameof(elevationOverride), elevation, $"Elevation must lie within {record.ElevationMinimumMetres}..{record.ElevationMaximumMetres} m for KGNR {record.CadastralCommunityNumber}.");
        var climate = ClimateService.Resolve(new ClimateServiceRequest(basis, record.CadastralCommunityNumber, elevation));
        var core = new ClimateLocation(record.Name, null, elevation, ParseClimateRegion(record.ClimateRegionCode), record.CadastralCommunityNumber);
        var status = basis == CoreClimateBasis.Site
            ? $"Site: {record.Name} (KGNR {record.CadastralCommunityNumber}), {elevation:0.##} m, region {record.ClimateRegionCode}"
            : $"Reference climate; physical site retained: {record.Name} (KGNR {record.CadastralCommunityNumber}), {elevation:0.##} m";
        var value = new EawLocation(status, EawFingerprint.Of(new { core, basis, climate.Provenance }), false)
        {
            CoreLocation = core, ResolvedClimate = climate, ClimateBasis = basis,
            FederalStateCode = record.FederalStateCode, ClimateStatus = status,
        };
        da.SetData(0, new EawLocationGoo(value));
        da.SetData(1, status);
        da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Location", diagnostics)));
    }


    private static void SolveZoneUse(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var profileId = EawDataAccess.Text(da, 0, "OFFICE");
        var p = UsageProfiles.Resolve(new UsageProfileId(profileId));
        var h = EawDataAccess.NullableNumber(da, 1);
        var c = EawDataAccess.NullableNumber(da, 2);
        var n = EawDataAccess.NullableNumber(da, 3);
        var qh = EawDataAccess.NullableNumber(da, 4);
        var qc = EawDataAccess.NullableNumber(da, 5);
        var anyOverrides = new double?[] { h, c, n, qh, qc }.Any(x => x.HasValue);
        if (anyOverrides)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-ZUSE-010", "Connected project values override only their corresponding normative use-profile defaults; absent values remain normative."));
        var data = new EawZoneUseData(
            p, anyOverrides ? "ConnectedProjectOverrides" : "NormativeProfile",
            h ?? p.HeatingSetpointCelsius, c ?? p.CoolingSetpointCelsius,
            n ?? p.HygienicAirChangePerHour, qh ?? p.InternalGainsHeatingWattsPerSquareMetre,
            qc ?? p.InternalGainsCoolingWattsPerSquareMetre, anyOverrides);
        ValidateZoneUse(data, diagnostics);
        var value = new EawZoneUse(
            $"{p.Id.Value}; θH={data.HeatingSetpointCelsius:0.##} °C; θC={(data.CoolingSetpointCelsius.HasValue ? data.CoolingSetpointCelsius.Value.ToString("0.##") : "n/a")} °C; n={data.HygienicAirChangePerHour:0.###} 1/h; qiH={data.InternalGainsHeatingWattsPerSquareMetre:0.###} W/m²; qiC={(data.InternalGainsCoolingWattsPerSquareMetre.HasValue ? data.InternalGainsCoolingWattsPerSquareMetre.Value.ToString("0.###") : "n/a")} W/m²",
            EawFingerprint.Of(data), false) { Data = data };
        da.SetData(0, new EawZoneUseGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Zone Use", diagnostics)));
    }

    private static void SolveZone(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var geometryObjects = EawDataAccess.ObjectList(da, 0);
        var name = EawDataAccess.Text(da, 1, string.Empty);
        if (!EawDataAccess.Contract<EawZoneUse>(da, 2, out var zoneUse) || zoneUse.Data is null)
            throw new ArgumentException("A valid EAW Zone Use is required.");
        var conditioned = EawDataAccess.Boolean(da, 3, true);
        var heating = EawDataAccess.Boolean(da, 4, true);
        var cooling = EawDataAccess.Boolean(da, 5, false);
        var mass = EawDataAccess.EnumValue(da, 6, Gh.ThermalMassClass.Automatic);
        var dwellings = EawDataAccess.NullableInteger(da, 7);
        var ngf = EawDataAccess.NullableNumber(da, 8);
        var geometry = EawGeometryAdapter.ResolveZone(geometryObjects);
        if (string.IsNullOrWhiteSpace(name))
            name = "Zone-" + EawFingerprint.Short(new { geometry.GeometrySignature, profile = zoneUse.Data.SourceProfile.Id });
        if (geometry.FloorAreaResolutionMethod.Contains("VolumeOverBoundingBoxHeight", StringComparison.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ZONE-015", "Gross floor area was inferred as closed-volume divided by bounding-box height. This is exact only for prismatic single-storey zone solids; use one closed Brep per thermal zone and review the reported BGF."));
        if (!conditioned)
        {
            if (heating || cooling) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ZONE-010", "Heating and cooling are disabled because Conditioned is false."));
            heating = cooling = false;
        }
        if (conditioned && !heating && !cooling)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ZONE-011", "Conditioned zone has neither heating nor cooling active."));
        if (mass == Gh.ThermalMassClass.Automatic)
        {
            mass = Gh.ThermalMassClass.Medium;
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ZONE-012", "ThermalMassClass.Automatic resolves to Medium because no construction-based mass classifier is part of the frozen Phase 4.2 inputs."));
        }
        if (dwellings is <= 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZONE-013", "Dwelling Units must be > 0 when supplied."));
        if (ngf is <= 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZONE-014", "Conditioned net floor area override must be > 0 m² when supplied."));
        // M2 ownership invariant: ZoneId represents the physical/analytical zone identity.
        // Changing Use must not change the stable key used by constructions, systems or results.
        var id = new ZoneId("ZONE-" + EawFingerprint.Short(new { name, geometry.GeometrySignature }));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-ZONE-016", $"Stable ZoneId '{id.Value}' is derived from zone identity/geometry only; UsageProfileId '{zoneUse.Data.SourceProfile.Id.Value}' is mutable ownership data and does not participate in the ID."));
        var core = new EawUseZone(
            id, name, zoneUse.Data.SourceProfile.Id,
            geometry.ConditionedGrossFloorAreaSquareMetres,
            geometry.ConditionedGrossVolumeCubicMetres,
            ParseMass(mass), null, heating, cooling,
            Provenance(EvidenceType.DesignValue, "GrasshopperPhase4.2/ZoneGeometry"), ngf);
        var value = new EawZone(
            $"{name}: BGF={geometry.ConditionedGrossFloorAreaSquareMetres:0.###} m², V={geometry.ConditionedGrossVolumeCubicMetres:0.###} m³, H={heating}, C={cooling}",
            EawFingerprint.Of(new { core, geometry, zoneUse.Data, dwellings }), false)
        {
            CoreZone = core,
            Geometry = geometry,
            ZoneUseData = zoneUse.Data,
            NumberOfDwellingUnits = dwellings,
        };
        da.SetData(0, new EawZoneGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Zone", diagnostics)));
    }

    private static void SolveMaterialLayer(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var material = EawDataAccess.Text(da, 0, "Material");
        if (string.IsNullOrWhiteSpace(material)) material = "Material";
        var thickness = EawDataAccess.Number(da, 1, 0.18);
        var lambda = EawDataAccess.Number(da, 2, 0.035);
        var density = EawDataAccess.NullableNumber(da, 3);
        var heatCapacity = EawDataAccess.NullableNumber(da, 4);
        var layer = EawMaterialLayerLibrary.CreateDeclared(material, material, thickness, lambda, density, heatCapacity);
        if (layer.Data is not null) diagnostics.AddRange(EawMaterialLayerLibrary.Validate(layer.Data));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MAT-010", "Material properties are declared project/product data; no undocumented material-property defaults are promoted as normative values."));
        da.SetData(0, new EawMaterialLayerGoo(layer));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Material Layer", diagnostics)));
    }

    private static void SolveOpaqueConstruction(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var name = EawDataAccess.Text(da, 0, string.Empty);
        var type = EawDataAccess.EnumValue(da, 1, Gh.OpaqueConstructionType.Wall);
        if (string.IsNullOrWhiteSpace(name)) name = $"{type} Construction";
        var layers = EawDataAccess.ContractList<EawMaterialLayer>(da, 2).Where(x => x.Data is not null).Select(x => x.Data!).ToArray();
        foreach (var layer in layers) diagnostics.AddRange(EawMaterialLayerLibrary.Validate(layer));
        var declaredU = EawDataAccess.NullableNumber(da, 3);
        var massDistributionRequested = EawDataAccess.Text(da, 4, "AUTO");
        var surfaceColourRequested = EawDataAccess.Text(da, 5, "INTERMEDIATE");
        if (declaredU.HasValue && (!double.IsFinite(declaredU.Value) || declaredU.Value <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-002", "U-value override must be finite and > 0 W/(m²·K)."));

        var resistance = layers.Sum(x => x.ThicknessMetres / x.ThermalConductivityWattsPerMetreKelvin);
        EpbConstructionThermalPerformance? epbPerformance = null;
        double resolvedU;
        string valueSource;
        EpbThermalTransmittanceSourceKind sourceKind;

        if (declaredU is { } explicitU && double.IsFinite(explicitU) && explicitU > 0)
        {
            // An explicit U remains authoritative project/product input. Layers stay attached as evidence and
            // are not silently used to overwrite a declared or externally calculated value.
            resolvedU = explicitU;
            valueSource = "ProjectDeclaredUOverride";
            sourceKind = EpbThermalTransmittanceSourceKind.ProjectOverride;
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-OCON-011", "Connected U-value is used as the physical construction U override. Material layers remain authoring/provenance data and are not used to replace the override."));
        }
        else if (layers.Length > 0 && !diagnostics.Any(IsError))
        {
            var epbLayers = layers.Select((layer, index) =>
            {
                var epb = new EpbMaterialLayer(
                    $"{name}-L{index + 1}",
                    layer.Name,
                    layer.ThicknessMetres,
                    new EpbMaterialThermalProperty(
                        layer.ThermalConductivityWattsPerMetreKelvin,
                        null,
                        new EpbSourceReference(
                            layer.SourceId,
                            null,
                            EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData,
                            Note: "Grasshopper declared project/product design thermal conductivity; future ISO 10456 provider may replace this upstream source.")),
                    new EpbSourceReference(
                        layer.SourceId,
                        null,
                        EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData,
                        Note: "Grasshopper material-layer input"));
                if (layer.DensityKilogramsPerCubicMetre is { } rho && layer.SpecificHeatCapacityJoulesPerKilogramKelvin is { } c)
                    epb = epb with { DynamicProperty = new EpbMaterialDynamicProperty(rho, c, new EpbSourceReference(layer.SourceId, null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Grasshopper declared density/specific heat for EN ISO 13786 dynamic material calculation.")) };
                return (IEpbConstructionLayer)epb;
            }).ToArray();
            var epbConstruction = new EpbOpaqueConstruction(
                "CONSTR-" + EawFingerprint.Short(new { name, type, layers }),
                name,
                epbLayers,
                new EpbSourceReference("PROJECT_CONSTRUCTION", null, EvidenceStatus: EpbSourceEvidenceStatus.Derived, Note: "Construction assembled from connected Grasshopper material layers."));
            try
            {
                epbPerformance = Iso6946Calculator.CalculateOpaqueConstruction(epbConstruction, Iso6946ChoiceSet.InformativeAnnexB);
                // EN ISO 6946 §6.8 requires horizontal-flow surface resistances when a direction-independent
                // component U-value is requested. Directional values are retained in EpbThermalPerformance.
                resolvedU = epbPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin;
                valueSource = "EN ISO 6946:2017 M2-5 / Annex-B informative choices";
                sourceKind = EpbThermalTransmittanceSourceKind.CalculatedByStandard;
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-OCON-012", $"U={resolvedU:0.###} W/(m²·K) calculated from connected layers by EN ISO 6946 M2-5. Directional U: up={epbPerformance.Upward.ThermalTransmittanceWattsPerSquareMetreKelvin:0.###}, horizontal={resolvedU:0.###}, down={epbPerformance.Downward.ThermalTransmittanceWattsPerSquareMetreKelvin:0.###}. Raw values are retained without reporting-rounding."));
            }
            catch (Iso6946DetailedMethodRequiredException ex)
            {
                resolvedU = double.NaN;
                valueSource = "EN ISO 6946 unresolved";
                sourceKind = EpbThermalTransmittanceSourceKind.CalculatedByStandard;
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-6946-10211", $"EN ISO 6946 simplified route is not applicable: {ex.Message} Required dependency: {ex.RequiredStandardId}."));
            }
            catch (Iso6946DependencyRequiredException ex)
            {
                resolvedU = double.NaN;
                valueSource = "EN ISO 6946 unresolved";
                sourceKind = EpbThermalTransmittanceSourceKind.CalculatedByStandard;
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-6946-DEP", $"EN ISO 6946 requires {ex.RequiredStandardId}: {ex.Message}"));
            }
        }
        else
        {
            resolvedU = double.NaN;
            valueSource = "Unresolved";
            sourceKind = EpbThermalTransmittanceSourceKind.ProjectOverride;
            if (!diagnostics.Any(IsError))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-001", "Provide either a finite positive U-value override or at least one valid material layer. Layer-based constructions are calculated by EN ISO 6946 M2-5."));
        }

        var retainedConstruction = layers.Length > 0 ? new EpbOpaqueConstruction(
            "CONSTR-" + EawFingerprint.Short(new { name, type, layers }),
            name,
            layers.Select((layer, index) =>
            {
                var epb = new EpbMaterialLayer(
                    $"{name}-L{index + 1}", layer.Name, layer.ThicknessMetres,
                    new EpbMaterialThermalProperty(layer.ThermalConductivityWattsPerMetreKelvin, null, new EpbSourceReference(layer.SourceId, null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData)),
                    new EpbSourceReference(layer.SourceId, null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData));
                return (IEpbConstructionLayer)(layer.DensityKilogramsPerCubicMetre is { } rho && layer.SpecificHeatCapacityJoulesPerKilogramKelvin is { } c
                    ? epb with { DynamicProperty = new EpbMaterialDynamicProperty(rho, c, new EpbSourceReference(layer.SourceId, null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData)) }
                    : epb);
            }).ToArray(),
            new EpbSourceReference("PROJECT_CONSTRUCTION", null, EvidenceStatus: EpbSourceEvidenceStatus.Derived, Note: "Construction retained for downstream generic EPB component-property standards.")) : null;

        EawMassDistributionResolution? massResolution = null;
        if (retainedConstruction is not null)
        {
            try
            {
                massResolution = EawConstructionAuthoringProperties.ResolveMassDistribution(retainedConstruction, massDistributionRequested);
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-OCON-MASS-010", $"Mass Distribution {massDistributionRequested.Trim().ToUpperInvariant()} -> {massResolution.ResolvedClass}; source={massResolution.Source}; confidence={massResolution.Confidence:0.##}. {massResolution.Reason}"));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-MASS-001", ex.Message));
            }
        }
        else
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OCON-MASS-002", "Mass Distribution requires retained physical material layers. A U-only construction cannot resolve ISO 52016 dynamic mass placement."));
        }

        var colourResolution = EawConstructionAuthoringProperties.ResolveSurfaceColour(surfaceColourRequested);
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-OCON-SOLAR-010", $"Surface Colour {colourResolution.Colour} -> αsol={colourResolution.SolarAbsorptance:0.00}; owner=Opaque Construction."));

        var data = new EawOpaqueConstructionData(name, type.ToString(), layers, resolvedU, valueSource, resistance)
        {
            EpbConstruction = retainedConstruction,
            EpbThermalPerformance = epbPerformance,
            ThermalTransmittanceSourceKind = sourceKind,
            MassDistribution = massResolution,
            SurfaceColourClass = colourResolution.Colour,
            SolarAbsorptance = colourResolution.SolarAbsorptance,
            SolarAbsorptanceSource = colourResolution.Source,
        };
        var value = new EawOpaqueConstruction(
            $"{name} [{type}]: U={(double.IsFinite(resolvedU) ? resolvedU.ToString("0.###") : "unresolved")} W/(m²·K); layers={layers.Length}; mass={(massResolution is null ? "UNRESOLVED" : massResolution.ResolvedClass.ToString())}; αsol={colourResolution.SolarAbsorptance:0.00}; source={valueSource}",
            EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawOpaqueConstructionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Opaque Construction", diagnostics)));
    }

    private static void SolveWindowConstruction(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var name = EawDataAccess.Text(da, 0, string.Empty).Trim();
        var thermalGlazingUi = EawDataAccess.Text(da, 1, "DOUBLE").Trim().ToUpperInvariant();
        var emissivityUi = EawDataAccess.Text(da, 2, "LE_010").Trim().ToUpperInvariant();
        var gasGapMm = EawDataAccess.Number(da, 3, 16.0);
        var gasUi = EawDataAccess.Text(da, 4, "ARGON").Trim().ToUpperInvariant();
        var frameUi = EawDataAccess.Text(da, 5, "PVC_3_CHAMBER").Trim().ToUpperInvariant();
        var frameFamilyUi = EawDataAccess.Text(da, 6, "WOOD_OR_PVC").Trim().ToUpperInvariant();
        var spacerUi = EawDataAccess.Text(da, 7, "THERMALLY_IMPROVED").Trim().ToUpperInvariant();
        var frameFractionPercent = EawDataAccess.Number(da, 8, 30.0);
        var shutterUi = EawDataAccess.Text(da, 9, "NONE").Trim().ToUpperInvariant();
        var shutterPermeabilityUi = EawDataAccess.Text(da, 10, "AVERAGE").Trim().ToUpperInvariant();
        var wholeUwOverride = EawDataAccess.NullableNumber(da, 11);
        var ugOverride = EawDataAccess.NullableNumber(da, 12);
        var ufOverride = EawDataAccess.NullableNumber(da, 13);
        var psiGOverride = EawDataAccess.NullableNumber(da, 14);
        var solarTypeId = EawDataAccess.Text(da, 15, "B01").Trim();
        var declaredG = EawDataAccess.NullableNumber(da, 16);
        var fg = EawDataAccess.Number(da, 17, SolarFactors.DefaultGlazingFraction);
        var declaredTv = EawDataAccess.NullableNumber(da, 18);
        var tauEFront = EawDataAccess.NullableNumber(da, 19);
        var tauEBack = EawDataAccess.NullableNumber(da, 20);
        var rhoEFront = EawDataAccess.NullableNumber(da, 21);
        var rhoEBack = EawDataAccess.NullableNumber(da, 22);
        var tauVBack = EawDataAccess.NullableNumber(da, 23);
        var rhoVFront = EawDataAccess.NullableNumber(da, 24);
        var rhoVBack = EawDataAccess.NullableNumber(da, 25);

        B8110WindowDefault? solarRow = null;
        if (!solarTypeId.Equals("CUSTOM", StringComparison.OrdinalIgnoreCase) && !B8110PublicWindowCatalog.TryResolve(solarTypeId, out solarRow!))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-001", $"Unknown AT2025 solar glazing type '{solarTypeId}'. Select a B 8110-6-1 Table-15 type or CUSTOM."));

        var g = declaredG ?? solarRow?.SolarEnergyTransmittance;
        var tv = declaredTv ?? solarRow?.VisibleTransmittance;
        if (!g.HasValue || !double.IsFinite(g.Value) || g.Value is <= 0 or > 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-003", "A g-value within (0,1] is required. ISO 10077 is thermal-only; CUSTOM solar glazing has no automatic g-value."));
        if (!double.IsFinite(fg) || fg is <= 0 or > 1)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-004", "Effective solar glazing fraction must be within (0,1]."));
        if (tv.HasValue && (!double.IsFinite(tv.Value) || tv.Value is < 0 or > 1))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-005", "Visible transmittance must be within [0,1]."));

        EpbFenestrationThermalPerformance? epbPerformance = null;
        try
        {
            var request = new Iso10077SimplifiedWindowRequest(
                GlazingType: thermalGlazingUi switch
                {
                    "SINGLE" => "single_glazing",
                    "DOUBLE" => "double_glazing",
                    "TRIPLE" => "triple_glazing",
                    _ => throw new ArgumentOutOfRangeException("Thermal Glazing", thermalGlazingUi, "Use SINGLE, DOUBLE or TRIPLE."),
                },
                EmissivityGroup: emissivityUi switch
                {
                    "UNCOATED_089" => "0.89",
                    "LE_020" => "<=0.20",
                    "LE_015" => "<=0.15",
                    "LE_010" => "<=0.10",
                    "LE_005" => "<=0.05",
                    _ => throw new ArgumentOutOfRangeException("Emissivity Group", emissivityUi, "Use UNCOATED_089, LE_020, LE_015, LE_010 or LE_005."),
                },
                GasGapMillimetres: gasGapMm,
                Gas: gasUi.ToLowerInvariant(),
                FramePreset: frameUi switch
                {
                    "PVC_2_CHAMBER" => "pvc_hollow_profile_two_chambers",
                    "PVC_3_CHAMBER" => "pvc_hollow_profile_three_chambers",
                    "PUR_METAL_CORE_GE5MM" => "pur_metal_core_thickness_ge_5mm",
                    "CUSTOM" => "custom",
                    _ => throw new ArgumentOutOfRangeException("Frame Preset", frameUi, "Use PVC_2_CHAMBER, PVC_3_CHAMBER, PUR_METAL_CORE_GE5MM or CUSTOM."),
                },
                FrameFamily: frameFamilyUi switch
                {
                    "WOOD_OR_PVC" => "wood_or_pvc",
                    "METAL_WITH_THERMAL_BREAK" => "metal_with_thermal_break",
                    "METAL_WITHOUT_THERMAL_BREAK" => "metal_without_thermal_break",
                    _ => throw new ArgumentOutOfRangeException("Frame Family", frameFamilyUi, "Use WOOD_OR_PVC, METAL_WITH_THERMAL_BREAK or METAL_WITHOUT_THERMAL_BREAK."),
                },
                SpacerType: spacerUi switch
                {
                    "USUAL_ALUMINIUM_OR_STEEL" => "usual_aluminium_or_steel",
                    "THERMALLY_IMPROVED" => "thermally_improved",
                    _ => throw new ArgumentOutOfRangeException("Spacer", spacerUi, "Use USUAL_ALUMINIUM_OR_STEEL or THERMALLY_IMPROVED."),
                },
                FrameAreaFractionPercent: frameFractionPercent,
                WholeWindowUOverride: wholeUwOverride,
                GlazingUOverride: ugOverride,
                FrameUOverride: ufOverride,
                PsiGOverride: psiGOverride,
                ShutterType: shutterUi switch
                {
                    "NONE" => "none",
                    "ALUMINIUM_ROLLER" => "roller_shutters_aluminium",
                    "WOOD_PLASTIC_ROLLER" => "roller_shutters_wood_plastic_without_foam",
                    "FOAM_PLASTIC_ROLLER" => "roller_shutters_plastic_with_foam",
                    "WOOD_SHUTTER_25_30" => "wood_shutters_25_to_30_mm",
                    _ => throw new ArgumentOutOfRangeException("Closed Shutter", shutterUi, "Unknown shutter preset."),
                },
                ShutterPermeabilityClass: shutterPermeabilityUi.ToLowerInvariant());
            epbPerformance = Iso10077Calculator.CalculateSimplifiedWindow(request);
            foreach (var note in epbPerformance.Diagnostics)
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WCON-ISO10077", note));
        }
        catch (Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-10077", ex.Message));
        }

        if (solarRow is not null)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WCON-010", $"Solar/daylight properties remain AT2025-owned: {solarRow.Id} / {solarRow.SourceReference}: g={solarRow.SolarEnergyTransmittance:0.###}, Tv={solarRow.VisibleTransmittance:0.###}. ISO 10077 does not calculate g or Tv."));
        if (string.IsNullOrWhiteSpace(name))
            name = $"ISO10077 {thermalGlazingUi} / {frameUi}";

        var resolvedU = epbPerformance?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? wholeUwOverride ?? double.NaN;
        var sourceKind = epbPerformance?.SourceKind ?? (wholeUwOverride.HasValue ? EpbThermalTransmittanceSourceKind.ProjectOverride : EpbThermalTransmittanceSourceKind.CalculatedByStandard);
        var source = epbPerformance is null ? "Unresolved EN ISO 10077-1" : $"{epbPerformance.StandardId}: {epbPerformance.Source.Clause ?? epbPerformance.Source.Table ?? "simplified route"}";

        EpbGlazingOpticalProperties? genericOptics = null;
        var genericOpticalInputs = new[] { tauEFront, tauEBack, rhoEFront, rhoEBack, tauVBack, rhoVFront, rhoVBack };
        if (genericOpticalInputs.Any(x => x.HasValue))
        {
            if (genericOpticalInputs.Any(x => !x.HasValue) || !g.HasValue || !tv.HasValue)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-52022-001", "Generic EN ISO 52022 glazing optics are all-or-none: provide τe front/back, ρe front/back, Tv back, ρv front/back, plus a resolved g and front Tv."));
            }
            else
            {
                try
                {
                    var genericSource = new EpbSourceReference(
                        "PROJECT_GLAZING_OPTICS", "Declared/project glazing optical data",
                        EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData,
                        Note: solarTypeId.Equals("CUSTOM", StringComparison.OrdinalIgnoreCase)
                            ? "Complete generic glazing optical set supplied by the project."
                            : $"Composite optical set: g/Tv front originate from AT2025 glazing row {solarTypeId} or explicit override; bidirectional direct optical values are project-declared. No EN 410 ownership is claimed.");
                    genericOptics = new EpbGlazingOpticalProperties(
                        $"GLAZING-{EawFingerprint.Short(new { name, solarTypeId, tauEFront, tauEBack, rhoEFront, rhoEBack, tv, tauVBack, rhoVFront, rhoVBack })}",
                        g!.Value,
                        new EpbBidirectionalOpticalProperties(tauEFront!.Value, tauEBack!.Value, rhoEFront!.Value, rhoEBack!.Value),
                        new EpbBidirectionalOpticalProperties(tv!.Value, tauVBack!.Value, rhoVFront!.Value, rhoVBack!.Value),
                        epbPerformance?.GlazingThermalTransmittanceWattsPerSquareMetreKelvin ?? ugOverride, genericSource,
                        new[] { "Country-neutral EN ISO 52022 input state; thermal window Uw remains EN ISO 10077-owned.", "Fixed geometric shading is not included in these product properties." });
                    genericOptics.Validate();
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WCON-52022-010", "Complete bidirectional glazing optical state is available for the parallel EN ISO 52022 M2-8 route."));
                }
                catch (Exception ex)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WCON-52022-002", ex.Message));
                }
            }
        }

        var data = new EawWindowConstructionData(name, solarTypeId, resolvedU, g ?? double.NaN, fg, tv, source)
        {
            EpbThermalPerformance = epbPerformance,
            ThermalTransmittanceSourceKind = sourceKind,
            EpbSolarOpticalProperties = genericOptics,
        };
        var summary = $"{name}: Uw={(double.IsFinite(resolvedU) ? resolvedU.ToString("0.###") : "unresolved")}, Ug={(epbPerformance?.GlazingThermalTransmittanceWattsPerSquareMetreKelvin?.ToString("0.###") ?? "n/a")}, Uf={(epbPerformance?.FrameThermalTransmittanceWattsPerSquareMetreKelvin?.ToString("0.###") ?? "n/a")}, ψg={(epbPerformance?.GlassFrameLinearThermalTransmittanceWattsPerMetreKelvin?.ToString("0.###") ?? "n/a")}, Uws={(epbPerformance?.ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin?.ToString("0.###") ?? "n/a")}, g={(g?.ToString("0.###") ?? "unresolved")}, Tv={(tv?.ToString("0.###") ?? "n/a")}";
        var value = new EawWindowConstruction(summary, EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawWindowConstructionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Window Construction / EN ISO 10077-1", diagnostics)));
    }

    private static void SolveFixedShading(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var source = EawDataAccess.EnumValue(da, 0, Gh.FixedShadingSource.GeometryAngles);
        var horizon = EawDataAccess.Number(da, 1, 0);
        var overhang = EawDataAccess.Number(da, 2, 0);
        var sideFin = EawDataAccess.Number(da, 3, 0);
        var declaredH = EawDataAccess.NullableNumber(da, 4);
        var declaredC = EawDataAccess.NullableNumber(da, 5);
        foreach (var (angleValue, name) in new[] { (horizon, "Horizon"), (overhang, "Overhang"), (sideFin, "Side-Fin") })
            if (!double.IsFinite(angleValue) || angleValue is < 0 or > 80)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SHADE-001", $"{name} angle must be within 0..80°."));
        double fsH = 1, fsC = 1;
        if (source == Gh.FixedShadingSource.Declared)
        {
            if (!ValidFraction(declaredH) || !ValidFraction(declaredC))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SHADE-002", "Declared fixed-shading factors Fs,H and Fs,C are both required within [0,1]."));
            else { fsH = declaredH!.Value; fsC = declaredC!.Value; }
        }
        else if (source == Gh.FixedShadingSource.GeometryAngles)
        {
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SHADE-010", "Angle-based factors are resolved at EAW Window after surface tilt and azimuth are known."));
        }
        var data = new EawFixedShadingData(source.ToString(), horizon, overhang, sideFin, fsH, fsC);
        var value = new EawFixedShading($"{source}: horizon={horizon:0.#}°, overhang={overhang:0.#}°, side-fin={sideFin:0.#}°", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawFixedShadingGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Fixed Shading", diagnostics)));
    }

    private static void SolveSolarProtection(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var control = EawDataAccess.EnumValue(da, 0, Gh.SolarProtectionControl.None);
        var type = EawDataAccess.Text(da, 1, "NONE").Trim();
        var declaredGTot = EawDataAccess.NullableNumber(da, 2);
        var positionUi = EawDataAccess.Text(da, 3, "EXTERNAL").Trim().ToUpperInvariant();
        var methodUi = EawDataAccess.Text(da, 4, "AUTO").Trim().ToUpperInvariant();
        var tauEFront = EawDataAccess.NullableNumber(da, 5);
        var tauEBack = EawDataAccess.NullableNumber(da, 6);
        var rhoEFront = EawDataAccess.NullableNumber(da, 7);
        var rhoEBack = EawDataAccess.NullableNumber(da, 8);
        var tauVFront = EawDataAccess.NullableNumber(da, 9);
        var tauVBack = EawDataAccess.NullableNumber(da, 10);
        var rhoVFront = EawDataAccess.NullableNumber(da, 11);
        var rhoVBack = EawDataAccess.NullableNumber(da, 12);
        var tauTh = EawDataAccess.NullableNumber(da, 13);
        var epsFront = EawDataAccess.NullableNumber(da, 14);
        var epsBack = EawDataAccess.NullableNumber(da, 15);
        var coreControl = control switch
        {
            Gh.SolarProtectionControl.None => ShadingControlMode.None,
            Gh.SolarProtectionControl.Manual => ShadingControlMode.NormativeReactiveManual,
            Gh.SolarProtectionControl.IrradianceControlled or Gh.SolarProtectionControl.TemperatureControlled => ShadingControlMode.NormativeAutomatic,
            _ => ShadingControlMode.None,
        };
        if (control == Gh.SolarProtectionControl.ScheduleControlled)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-001", "Schedule-controlled protection is not exposed as a production route until a typed activation schedule exists."));
        if (declaredGTot.HasValue && !ValidFraction(declaredGTot, allowZero: false))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-002", "Declared gTot must be within (0,1]."));
        if (control == Gh.SolarProtectionControl.None && !type.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-SPROT-010", "Protection type is retained as authoring data but has no AT2025 thermal effect while Control=None."));
        if (type.Equals("CUSTOM", StringComparison.OrdinalIgnoreCase) && control != Gh.SolarProtectionControl.None && !declaredGTot.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-003", "CUSTOM AT2025 solar protection requires a declared gTot. Generic EN ISO 52022 optical state is independent of this national scalar."));

        EpbSolarProtectionPosition position;
        try
        {
            position = positionUi switch
            {
                "EXTERNAL" => EpbSolarProtectionPosition.External,
                "INTERNAL" => EpbSolarProtectionPosition.Internal,
                "BETWEEN_GLAZING" or "BETWEEN_GLASS" => EpbSolarProtectionPosition.BetweenGlazing,
                _ => throw new ArgumentOutOfRangeException("Position", positionUi, "Use EXTERNAL, INTERNAL or BETWEEN_GLAZING."),
            };
        }
        catch (Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-52022-001", ex.Message));
            position = EpbSolarProtectionPosition.External;
        }
        EpbSolarDaylightMethodKind? requestedMethod = methodUi switch
        {
            "AUTO" => null,
            "PART1_SIMPLIFIED" => EpbSolarDaylightMethodKind.Iso52022Part1Simplified,
            "PART3_DETAILED" => EpbSolarDaylightMethodKind.Iso52022Part3Detailed,
            "DECLARED_PRODUCT" => EpbSolarDaylightMethodKind.DeclaredProductValue,
            _ => null,
        };
        if (methodUi is not ("AUTO" or "PART1_SIMPLIFIED" or "PART3_DETAILED" or "DECLARED_PRODUCT"))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-52022-002", $"Unknown M2-8 method '{methodUi}'."));

        EpbSolarProtectionOpticalState? opticalState = null;
        var opticalInputs = new[] { tauEFront, tauEBack, rhoEFront, rhoEBack, tauVFront, tauVBack, rhoVFront, rhoVBack, tauTh, epsFront, epsBack };
        if (opticalInputs.Any(x => x.HasValue))
        {
            if (opticalInputs.Any(x => !x.HasValue))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-52022-003", "Generic EN ISO 52022 protection state is all-or-none: provide all bidirectional solar/visible properties plus τth and both emissivities."));
            else
            {
                try
                {
                    opticalState = new EpbSolarProtectionOpticalState(
                        $"PROTECTION-{EawFingerprint.Short(new { type, position, tauEFront, tauEBack, rhoEFront, rhoEBack, tauVFront, tauVBack, rhoVFront, rhoVBack, tauTh, epsFront, epsBack })}",
                        position,
                        new EpbBidirectionalOpticalProperties(tauEFront!.Value, tauEBack!.Value, rhoEFront!.Value, rhoEBack!.Value),
                        new EpbBidirectionalOpticalProperties(tauVFront!.Value, tauVBack!.Value, rhoVFront!.Value, rhoVBack!.Value),
                        tauTh!.Value, epsFront!.Value, epsBack!.Value,
                        new EpbSourceReference("PROJECT_SOLAR_PROTECTION_OPTICS", "Declared/project solar-protection optical data", EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData,
                            Note: "Physical optical state only; activation control/schedule is intentionally separate."));
                    opticalState.Validate();
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SPROT-52022-010", "Complete physical optical/IR state is available for EN ISO 52022; control semantics remain separate."));
                }
                catch (Exception ex)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SPROT-52022-004", ex.Message));
                }
            }
        }
        if (requestedMethod == EpbSolarDaylightMethodKind.Iso52022Part3Detailed)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SPROT-52022-011", "PART3_DETAILED is a full C# layer/gap solver route. The simple Window component cannot infer a detailed glazing stack from aggregate Uw/g/Tv data and therefore fails closed instead of fabricating layers."));

        var data = new EawSolarProtectionData(control.ToString(), type, string.Empty, string.Empty, declaredGTot, coreControl)
        {
            EpbOpticalState = opticalState,
            RequestedGenericMethod = requestedMethod,
        };
        var value = new EawSolarProtection($"{control}/{type}; gTot={(declaredGTot.HasValue ? declaredGTot.Value.ToString("0.###") : "auto at Window")}; M2-8={(opticalState is null ? "no optical state" : methodUi)}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawSolarProtectionGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Solar Protection / EN ISO 52022 physical state", diagnostics)));
    }

    private static void SolveOpaqueSurface(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var surface = EawDataAccess.Object(da, 0) ?? throw new ArgumentException("Surface geometry is required.");
        if (!EawDataAccess.Contract<EawZone>(da, 1, out var zone) || zone.CoreZone is null)
            throw new ArgumentException("A valid EAW Zone is required.");
        if (!EawDataAccess.Contract<EawOpaqueConstruction>(da, 2, out var construction) || construction.Data is null || construction.IsPlaceholder)
            throw new ArgumentException("A valid EAW Opaque Construction with resolved U-value is required.");
        var boundary = EawDataAccess.EnumValue(da, 3, Gh.BoundaryType.OutdoorAir);
        EawDataAccess.Contract<EawZone>(da, 4, out var adjacent);
        var colour = construction.Data.SurfaceColourClass.ToString();
        var solarSource = construction.Data.SolarAbsorptanceSource;
        var geometry = EawGeometryAdapter.ResolveSurface(surface);
        if (boundary == Gh.BoundaryType.AdjacentConditionedZone && adjacent?.CoreZone is null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OSURF-001", "Adjacent Zone is required for AdjacentConditionedZone boundary."));
        if (boundary != Gh.BoundaryType.AdjacentConditionedZone && adjacent?.CoreZone is not null)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-OSURF-010", "Adjacent Zone input is ignored for the selected boundary type."));
        var coreBoundary = ParseBoundary(boundary);
        var f = 1.0;
        if (coreBoundary != CoreBoundary.OutdoorAir)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-OSURF-011", "Non-outdoor opaque boundaries require a dedicated B 8110 temperature-correction materializer. The Phase 6.2 public component fails closed instead of silently using a neutral factor."));
        var name = $"{construction.Data.ConstructionType} {zone.CoreZone.Name}";
        var id = new ElementId("OPAQUE-" + EawFingerprint.Short(new { zone.CoreZone.Id, geometry.GeometrySignature, construction.ValueFingerprint, boundary }));
        var core = new OpaqueEnvelopeElement(
            id, zone.CoreZone.Id, name, coreBoundary, geometry.AreaSquareMetres,
            construction.Data.ThermalTransmittanceWattsPerSquareMetreKelvin,
            f, f, geometry.AzimuthDegrees, geometry.TiltDegrees,
            Provenance(EvidenceType.DesignValue, "GrasshopperPhase4.2/OpaqueSurface", $"ConstructionColour={colour}; alpha_sol={construction.Data.SolarAbsorptance:0.###}; source={solarSource}"))
        { SolarAbsorptance=construction.Data.SolarAbsorptance };
        var value = new EawOpaqueSurface($"{name}: A={geometry.AreaSquareMetres:0.###} m², U={construction.Data.ThermalTransmittanceWattsPerSquareMetreKelvin:0.###}, {coreBoundary}", EawFingerprint.Of(core), diagnostics.Any(IsError))
        {
            CoreElement = core,
            Geometry = geometry,
            ConstructionFingerprint = construction.ValueFingerprint,
            AdjacentZoneId = adjacent?.CoreZone?.Id.Value,
            TemperatureCorrectionSourceClosed = coreBoundary == CoreBoundary.OutdoorAir,
            OpaqueSolarColour = colour,
            OpaqueSolarSource = solarSource,
        };
        da.SetData(0, new EawOpaqueSurfaceGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Opaque Surface", diagnostics)));
    }

    private static void SolveWindow(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var surface = EawDataAccess.Object(da, 0) ?? throw new ArgumentException("Window surface geometry is required.");
        if (!EawDataAccess.Contract<EawZone>(da, 1, out var zone) || zone.CoreZone is null)
            throw new ArgumentException("A valid Zone is required.");
        if (!EawDataAccess.Contract<EawWindowConstruction>(da, 2, out var construction) || construction.Data is null || construction.IsPlaceholder)
            throw new ArgumentException("A valid Window Construction is required.");
        EawDataAccess.Contract<EawFixedShading>(da, 3, out var fixedShading);
        EawDataAccess.Contract<EawSolarProtection>(da, 4, out var solarProtection);
        var geometry = EawGeometryAdapter.ResolveSurface(surface);
        const CoreBoundary coreBoundary = CoreBoundary.OutdoorAir;
        var (fsH, fsC) = ResolveFixedShading(fixedShading?.Data, geometry, diagnostics);
        var protection = solarProtection?.Data;
        var control = protection?.CoreControlMode ?? ShadingControlMode.None;
        double? gTot = null;
        string? lowGtotJustification = null;
        if (protection is not null && control != ShadingControlMode.None)
        {
            if (protection.TotalSolarEnergyTransmittanceActivated.HasValue)
            {
                gTot = protection.TotalSolarEnergyTransmittanceActivated;
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WIN-011", "Solar-protection gTot uses connected declared product data."));
            }
            else if (SolarProtectionRuntime.TryResolve(protection, construction.Data, out var resolved, out var reason))
            {
                gTot = resolved.TotalSolarEnergyTransmittance;
                if(gTot.Value<0.10d && resolved.Source.Contains("B 8110-6-1",StringComparison.OrdinalIgnoreCase))
                    lowGtotJustification=$"Normative tabulated g_tot from {resolved.Source}.{(string.IsNullOrWhiteSpace(resolved.Note)?string.Empty:" "+resolved.Note)}";
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WIN-012", $"Solar-protection gTot={gTot:0.###} resolved from {resolved.Source}.{(string.IsNullOrWhiteSpace(resolved.Note)?string.Empty:" "+resolved.Note)}"));
            }
            else diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WIN-013", reason ?? "Solar-protection gTot could not be resolved."));
        }
        EpbSolarDaylightPerformance? genericSolarDaylight = null;
        if (protection?.EpbOpticalState is { } opticalState)
        {
            var requested = protection.RequestedGenericMethod;
            if (requested == EpbSolarDaylightMethodKind.Iso52022Part3Detailed)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WIN-52022-003", "PART3_DETAILED requires an explicit ISO 52022 detailed layer/gap system. Aggregate Window Construction data are intentionally not expanded into invented glass/gap layers."));
            }
            else if (requested == EpbSolarDaylightMethodKind.DeclaredProductValue)
            {
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WIN-52022-004", "DECLARED_PRODUCT leaves the generic combined M2-8 result unresolved in this component; connect a complete declared combined product result through the generic API when available."));
            }
            else if (construction.Data.EpbSolarOpticalProperties is not { } glazingOptics)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WIN-52022-001", "Solar Protection contains a generic optical state, but Window Construction does not contain the complete bidirectional glazing optical data required by EN ISO 52022."));
            }
            else
            {
                try
                {
                    genericSolarDaylight = Iso52022Part1Calculator.Calculate(glazingOptics, opticalState);
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-WIN-52022-010", $"Parallel generic M2-8 result: EN ISO 52022-1 gTot={genericSolarDaylight.TotalSolarEnergyTransmittance:0.###}, τe,tot={genericSolarDaylight.DirectSolarTransmittance:0.###}, τv,tot={genericSolarDaylight.TotalVisibleTransmittance:0.###}. The thermal gTot may also be used by the AT2025 shading scalar through the explicit B8110/ISO52022 resolution hierarchy."));
                }
                catch (Exception ex)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WIN-52022-002", ex.Message));
                }
            }
        }

        var shading = new SolarShadingDefinition(control, fsH, fsC, gTot, null, lowGtotJustification);
        var id = new ElementId("WINDOW-" + EawFingerprint.Short(new { zone.CoreZone.Id, geometry.GeometrySignature, construction.ValueFingerprint, shading, genericSolarDaylight }));
        var core = new TransparentEnvelopeElement(
            id, zone.CoreZone.Id, $"Window {zone.CoreZone.Name}", coreBoundary,
            geometry.AreaSquareMetres, construction.Data.EffectiveGlazingFraction,
            construction.Data.ThermalTransmittanceWattsPerSquareMetreKelvin,
            construction.Data.SolarEnergyTransmittance,
            geometry.AzimuthDegrees, geometry.TiltDegrees, shading,
            Provenance(EvidenceType.DesignValue, "GrasshopperPhase6.2/Window"));
        var value = new EawWindow($"Window {zone.CoreZone.Name}: A={geometry.AreaSquareMetres:0.###} m², U={construction.Data.ThermalTransmittanceWattsPerSquareMetreKelvin:0.###}, g={construction.Data.SolarEnergyTransmittance:0.###}", EawFingerprint.Of(core), diagnostics.Any(IsError))
        {
            CoreElement = core, Geometry = geometry, ConstructionFingerprint = construction.ValueFingerprint,
            TemperatureCorrectionSourceClosed = true, GenericSolarDaylightPerformance = genericSolarDaylight,
        };
        da.SetData(0, new EawWindowGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Window", diagnostics)));
    }

    private static void SolveThermalBridge(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!EawDataAccess.Contract<EawZone>(da, 0, out var zone) || zone.CoreZone is null)
            throw new ArgumentException("A valid Zone is required.");
        var kind = EawDataAccess.EnumValue(da, 1, Gh.ThermalBridgeKind.Linear);
        var name = EawDataAccess.Text(da, 2, string.Empty);
        var length = EawDataAccess.Number(da, 3, 10.0);
        var count = EawDataAccess.Integer(da, 4, 1);
        var valueInput = EawDataAccess.NullableNumber(da, 5);
        if (!valueInput.HasValue || !double.IsFinite(valueInput.Value))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-TB-002", "Calculated Value is required and must be finite."));
        if (kind == Gh.ThermalBridgeKind.Linear && (!double.IsFinite(length) || length < 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-TB-003", "Linear bridge length must be finite and >= 0 m."));
        if (kind == Gh.ThermalBridgeKind.Point && count < 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-TB-004", "Point bridge count must be >= 0."));
        if ((kind == Gh.ThermalBridgeKind.Linear && length == 0) || (kind == Gh.ThermalBridgeKind.Point && count == 0))
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-TB-010", "Zero-contribution thermal bridge should normally be omitted from the model."));
        var resolvedName = string.IsNullOrWhiteSpace(name) ? $"{kind} thermal bridge" : name;
        var id = new ElementId("TB-" + EawFingerprint.Short(new { zone.CoreZone.Id, kind, resolvedName, length, count, valueInput }));
        LinearThermalBridge? linear = null;
        PointThermalBridge? point = null;
        if (kind == Gh.ThermalBridgeKind.Linear)
            linear = new LinearThermalBridge(id, zone.CoreZone.Id, resolvedName, length, valueInput ?? double.NaN, Provenance(EvidenceType.DesignValue, "GrasshopperPhase6.2/ThermalBridge"));
        else
            point = new PointThermalBridge(id, zone.CoreZone.Id, resolvedName, count, valueInput ?? double.NaN, Provenance(EvidenceType.DesignValue, "GrasshopperPhase6.2/ThermalBridge"));
        var output = new EawThermalBridge($"{resolvedName}: {(kind == Gh.ThermalBridgeKind.Linear ? $"L={length:0.###} m; ψ={valueInput:0.###}" : $"n={count}; χ={valueInput:0.###}")}", EawFingerprint.Of(new { linear, point }), diagnostics.Any(IsError))
        {
            Linear = linear,
            Point = point,
            ValueSource = "CalculatedOrDeclared",
        };
        da.SetData(0, new EawThermalBridgeGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Thermal Bridge", diagnostics)));
    }

    private static void SolveBuilding(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zoneValues = EawDataAccess.ContractList<EawZone>(da, 0).Where(x => x.CoreZone is not null && x.Geometry is not null).ToArray();
        var opaqueValues = EawDataAccess.ContractList<EawOpaqueSurface>(da, 1).Where(x => x.CoreElement is not null).ToArray();
        var windowValues = EawDataAccess.ContractList<EawWindow>(da, 2).Where(x => x.CoreElement is not null).ToArray();
        var bridgeValues = EawDataAccess.ContractList<EawThermalBridge>(da, 3).ToArray();
        if (zoneValues.Length == 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-001", "At least one valid zone is required."));
        if (opaqueValues.Length == 0 && windowValues.Length == 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-002", "At least one envelope element is required."));
        var zones = zoneValues.Select(x => x.CoreZone!).ToArray();
        var zoneIds = zones.Select(x => x.Id).ToHashSet();
        foreach (var element in opaqueValues.Where(x => !zoneIds.Contains(x.CoreElement!.ZoneId)))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-003", $"Opaque element {element.CoreElement!.Id} references a zone not present in the building."));
        foreach (var element in windowValues.Where(x => !zoneIds.Contains(x.CoreElement!.ZoneId)))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-004", $"Window {element.CoreElement!.Id} references a zone not present in the building."));
        var duplicateIds = opaqueValues.Select(x => x.CoreElement!.Id.Value)
            .Concat(windowValues.Select(x => x.CoreElement!.Id.Value))
            .Concat(bridgeValues.SelectMany(x => new[] { x.Linear?.Id.Value, x.Point?.Id.Value }).Where(x => x is not null)!)
            .GroupBy(x => x!, StringComparer.Ordinal).Where(x => x.Count() > 1).Select(x => x.Key).ToArray();
        foreach (var duplicate in duplicateIds) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-005", $"Duplicate envelope identifier '{duplicate}'."));
        var closedArea = zoneValues.Sum(x => x.Geometry!.ClosedBoundaryAreaSquareMetres);
        var opaqueArea = opaqueValues.Sum(x => x.CoreElement!.AreaSquareMetres);
        var windowArea = windowValues.Sum(x => x.CoreElement!.GrossAreaSquareMetres);
        var assigned = opaqueArea + windowArea;
        var residual = closedArea - assigned;
        var relative = closedArea > 0 ? Math.Abs(residual) / closedArea : 1.0;
        var complete = Math.Abs(residual) <= Math.Max(0.5, 0.01 * closedArea) && duplicateIds.Length == 0;
        if (!complete)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-BLD-010", $"Envelope completeness residual is {residual:0.###} m² ({relative:P2}). Opaque surfaces are expected to be net of window openings."));
        var uncovered = zoneValues
            .Where(z => opaqueValues.All(x => x.CoreElement!.ZoneId != z.CoreZone!.Id) && windowValues.All(x => x.CoreElement!.ZoneId != z.CoreZone!.Id))
            .Select(x => x.CoreZone!.Id.Value).ToArray();
        foreach (var id in uncovered) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-BLD-006", $"Zone {id} has no assigned envelope elements."));
        var completeness = new EawEnvelopeCompleteness(closedArea, opaqueArea, windowArea, assigned, residual, relative, complete, uncovered, duplicateIds);
        var gfa = zones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
        var volume = zones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
        var externalEnvelope = opaqueValues.Where(x => IsThermalEnvelopeBoundary(x.CoreElement!.BoundaryType)).Sum(x => x.CoreElement!.AreaSquareMetres)
            + windowValues.Where(x => IsThermalEnvelopeBoundary(x.CoreElement!.BoundaryType)).Sum(x => x.CoreElement!.GrossAreaSquareMetres);
        var storeys = zoneValues.Max(x => x.Geometry!.InferredConditionedStoreys);
        var dwellings = zoneValues.Where(x => x.NumberOfDwellingUnits.HasValue).Sum(x => x.NumberOfDwellingUnits!.Value);
        var building = new BuildingDefinition("EAW Building", gfa, volume, externalEnvelope, Math.Max(1, storeys),
            Provenance(EvidenceType.DesignValue, "GrasshopperPhase4.2/Building"),
            ReferenceFloorAreaBasis.GrossFloorAreaFactor,
            zones.All(x => x.ConditionedNetFloorAreaSquareMetres.HasValue) ? zones.Sum(x => x.ConditionedNetFloorAreaSquareMetres!.Value) : null,
            dwellings > 0 ? dwellings : null);
        var output = new EawBuilding($"Zones={zones.Length}; BGF={gfa:0.###} m²; V={volume:0.###} m³; envelope={externalEnvelope:0.###} m²; completeness={(complete ? "PASS" : "OPEN")}", EawFingerprint.Of(new { building, zones, opaqueValues, windowValues, bridgeValues, completeness }), diagnostics.Any(IsError))
        {
            CoreBuilding = building,
            Zones = zones,
            OpaqueSurfaces = opaqueValues,
            OpaqueElements = opaqueValues.Select(x => x.CoreElement!).ToArray(),
            TransparentElements = windowValues.Select(x => x.CoreElement!).ToArray(),
            LinearThermalBridges = bridgeValues.Where(x => x.Linear is not null && !x.IsPlaceholder).Select(x => x.Linear!).ToArray(),
            PointThermalBridges = bridgeValues.Where(x => x.Point is not null && !x.IsPlaceholder).Select(x => x.Point!).ToArray(),
            EnvelopeCompleteness = completeness,
        };
        da.SetData(0, new EawBuildingGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Building", diagnostics)));
    }

    private static void SolveVentilation(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var zoneValues = EawDataAccess.ContractList<EawZone>(da, 0).Where(x => x.CoreZone is not null).ToArray();
        if (zoneValues.Length == 0) throw new ArgumentException("At least one valid Zone is required.");
        var groups = zoneValues.Select(x => x.ZoneUseData?.SourceProfile.Group).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        if (groups.Length != 1) throw new InvalidOperationException("Ventilation zones must resolve to one residential/non-residential usage-profile group.");
        var group = groups[0];
        var mode = EawDataAccess.EnumValue(da, 1, Gh.VentilationMode.Natural);
        var n50 = EawDataAccess.Number(da, 2, 1.0);
        var airflow = EawDataAccess.NullableNumber(da, 3);
        var heatRecoveryType = EawDataAccess.Text(da, 4, "NONE").Trim();
        var installationPeriod = EawDataAccess.Text(da, 5, "2018_PLUS").Trim();
        var declaredEtaT = EawDataAccess.NullableNumber(da, 6);
        var declaredEtaX = EawDataAccess.NullableNumber(da, 7);
        var mechanicalFraction = EawDataAccess.Number(da, 8, 1.0);
        var night = EawDataAccess.Boolean(da, 9, false);
        var bypass = EawDataAccess.Boolean(da, 10, true);
        var groundHxType = EawDataAccess.Text(da, 11, "NONE").Trim();
        var declaredEwtH = EawDataAccess.NullableNumber(da, 12);
        var declaredEwtC = EawDataAccess.NullableNumber(da, 13);
        if (!double.IsFinite(n50) || n50 <= 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-001", "n50 must be finite and > 0 1/h."));
        if (n50 < 0.6 || n50 > 1.5) diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-VENT-010", "n50 lies outside the normal 0.6..1.5 1/h authoring slider; it is preserved as declared input."));
        if (mode != Gh.VentilationMode.Natural && (!airflow.HasValue || airflow.Value <= 0 || !double.IsFinite(airflow.Value)))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-002", "Mechanical Air Flow is required and must be > 0 m³/h for Mechanical or Mixed ventilation."));
        if (!ValidFraction(mechanicalFraction)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-004", "Mechanical volume fraction must be within [0,1]."));
        double? etaT = null, etaX = null;
        if (!heatRecoveryType.Equals("NONE", StringComparison.OrdinalIgnoreCase) && mode == Gh.VentilationMode.Natural)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-VENT-013", "Heat recovery is ignored for Natural ventilation."));
        else if (heatRecoveryType.Equals("CUSTOM", StringComparison.OrdinalIgnoreCase))
        {
            if (!ValidFraction(declaredEtaT)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-003", "CUSTOM heat recovery requires Temperature Efficiency within [0,1]."));
            else etaT = declaredEtaT;
            if (declaredEtaX.HasValue && !ValidFraction(declaredEtaX)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-005", "Moisture Efficiency must be within [0,1]."));
            else etaX = declaredEtaX;
        }
        else if (!heatRecoveryType.Equals("NONE", StringComparison.OrdinalIgnoreCase) && mode != Gh.VentilationMode.Natural)
        {
            try
            {
                var hr = B8110PublicVentilationCatalog.ResolveHeatRecovery(group, heatRecoveryType, installationPeriod);
                etaT = hr.TemperatureEfficiency; etaX = hr.MoistureEfficiency;
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-VENT-014", $"Heat recovery resolved from {hr.SourceReference}: ηT={etaT:0.###}, ηx={(etaX.HasValue ? etaX.Value.ToString("0.###") : "n/a")}."));
            }
            catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-006", ex.Message)); }
        }
        double ewtH = 0.0, ewtC = 0.0;
        if (mode == Gh.VentilationMode.Natural && !groundHxType.Equals("NONE", StringComparison.OrdinalIgnoreCase))
        {
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-VENT-016", "Ground heat exchanger is ignored for Natural ventilation because the B 8110 EWT defaults apply to mechanical supply-air systems."));
        }
        else if (groundHxType.Equals("CUSTOM", StringComparison.OrdinalIgnoreCase))
        {
            if (!declaredEwtH.HasValue || !double.IsFinite(declaredEwtH.Value)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-007", "CUSTOM ground heat exchanger requires EWT Heating Efficiency."));
            else ewtH = declaredEwtH.Value;
            if (group == UsageProfileGroup.NonResidential)
            {
                if (!declaredEwtC.HasValue || !double.IsFinite(declaredEwtC.Value)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-008", "Non-residential CUSTOM ground heat exchanger requires EWT Cooling Efficiency."));
                else ewtC = declaredEwtC.Value;
            }
            else ewtC = declaredEwtC ?? 0.0;
        }
        else
        {
            try
            {
                var ewt = B8110PublicVentilationCatalog.ResolveGroundHeatExchanger(group, groundHxType);
                ewtH = ewt.HeatingTemperatureChangeRatio; ewtC = ewt.CoolingTemperatureChangeRatio;
                diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-VENT-015", $"Ground heat exchanger resolved from {ewt.SourceReference}: ηEWT,H={ewtH:0.###}, ηEWT,C={ewtC:0.###}."));
            }
            catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-VENT-009", ex.Message)); }
        }
        var totalVolume = zoneValues.Sum(x => x.CoreZone!.ConditionedGrossVolumeCubicMetres);
        var hygienic = WeightedAverage(zoneValues, x => x.ZoneUseData?.HygienicAirChangePerHour ?? 0.0);
        var zoneIds = zoneValues.Select(x => x.CoreZone!.Id).ToArray();
        var signature = EawFingerprint.Short(new { zoneIds, mode, n50, airflow, heatRecoveryType, installationPeriod, etaT, etaX, mechanicalFraction, night, bypass, groundHxType, ewtH, ewtC });
        var air = new AirTightnessDefinition(new AirTightnessId("AIR-" + signature), zoneIds, n50, totalVolume, EvidenceType.DesignValue, Provenance(EvidenceType.DesignValue, "GrasshopperPhase6.2/AirTightness"));
        var core = new VentilationDefinition(
            new VentilationId("VENT-" + signature), zoneIds, ParseVentilationMode(mode), hygienic,
            mode == Gh.VentilationMode.Natural ? null : airflow,
            mode == Gh.VentilationMode.Natural ? null : etaT,
            night, mode == Gh.VentilationMode.Natural ? false : bypass, EvidenceType.DesignValue, Provenance(EvidenceType.DesignValue, "GrasshopperPhase6.2/Ventilation"),
            heatRecoveryMoistureEfficiency: mode == Gh.VentilationMode.Natural ? null : etaX,
            heatRecoveryDuctCorrectionFactor: 1.0,
            mechanicalVentilatedVolumeFraction: mode == Gh.VentilationMode.Natural ? 0.0 : mechanicalFraction,
            groundHeatExchangerEfficiencyHeating: ewtH,
            groundHeatExchangerEfficiencyCooling: ewtC);
        var output = new EawVentilation($"{mode}: zones={zoneIds.Length}; n50={n50:0.###} 1/h; HR={heatRecoveryType}; EWT={groundHxType}", EawFingerprint.Of(new { air, core }), diagnostics.Any(IsError))
        { AirTightness = air, CoreVentilation = core };
        da.SetData(0, new EawVentilationGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Ventilation", diagnostics)));
    }

    private static void SolveLighting(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!EawDataAccess.Contract<EawZone>(da, 0, out var zone) || zone.CoreZone is null)
            throw new ArgumentException("A valid EAW Zone is required.");
        var mode = EawDataAccess.EnumValue(da, 1, Gh.LightingCalculationMode.FastTrack);
        var areaSharePercent = EawDataAccess.Number(da, 2, 100.0);
        var luminaireId = EawDataAccess.Text(da, 3, "RasterPrismatic");
        var lampId = EawDataAccess.Text(da, 4, "LedUnspecified");
        var occupancyId = EawDataAccess.Text(da, 5, "ManualOnOff");
        var constantId = EawDataAccess.Text(da, 6, "NonDimmable");
        var emergency = EawDataAccess.Boolean(da, 7, false);
        var specificPower = EawDataAccess.NullableNumber(da, 8);
        var roomLoadTreatment = EawDataAccess.EnumValue(da, 9, Gh.RoomLoadTreatment.Standard);
        var airPathId = EawDataAccess.Text(da, 10, "CeilingVoid");
        var specificAirflow = EawDataAccess.Number(da, 11, 0.2);
        if (!double.IsFinite(areaSharePercent) || areaSharePercent is <= 0 or > 100)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-LIGHT-001", "Area Share must be within (0,100] %."));
        var method = mode switch
        {
            Gh.LightingCalculationMode.FastTrack => H5059LightingMethod.FastTrack,
            Gh.LightingCalculationMode.Benchmark => H5059LightingMethod.Benchmark,
            _ => H5059LightingMethod.FastTrack,
        };
        if (mode == Gh.LightingCalculationMode.DeclaredValidation)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-LIGHT-002", "DeclaredValidation is an internal validation mode and is not available through the public production component."));
        if (specificPower.HasValue && (!double.IsFinite(specificPower.Value) || specificPower.Value <= 0))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-LIGHT-003", "Specific connected power override must be finite and > 0 W/m²."));
        var roomLoad = 1.0;
        var roomSelection = "B8110-6-1 Table 11 standard room-load factor μL=1";
        if (roomLoadTreatment == Gh.RoomLoadTreatment.ExhaustLuminaire)
        {
            if (!Enum.TryParse<ExhaustLuminaireAirPath>(airPathId, false, out var path))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-LIGHT-004", $"Unknown exhaust-luminaire air path '{airPathId}'."));
            else
            {
                try
                {
                    roomLoad = LightingRoomLoads.ResolveExact(path, specificAirflow);
                    roomSelection = $"B8110-6-1 Table 11 {path}/{specificAirflow:0.00} m³/(h·W)";
                }
                catch (Exception ex)
                {
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-LIGHT-005", ex.Message));
                }
            }
        }
        var definition = new H5059LightingDefinition(
            zone.CoreZone.Id, method, areaSharePercent / 100.0,
            ParseCatalogEnum<H5059LuminaireType>(luminaireId, "luminaire"),
            ParseCatalogEnum<H5059LampType>(lampId, "lamp"),
            ParseCatalogEnum<H5059OccupancyControl>(occupancyId, "occupancy control"),
            ParseCatalogEnum<H5059ConstantLightSystem>(constantId, "constant-light system"),
            emergency, specificPower, null, $"GrasshopperPhase6.2/{mode}");
        var system = new EawLightingSystemDefinition(definition, roomLoad, roomSelection).Validate();
        var output = new EawLightingSystem($"{mode}: zone={zone.CoreZone.Id}; share={areaSharePercent:0.##}%; μL={roomLoad:0.###}", EawFingerprint.Of(system), diagnostics.Any(IsError)) { Definition = system };
        da.SetData(0, new EawLightingSystemGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Lighting", diagnostics)));
    }

    private static void SolveBuildingSystems(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var heating = EawDataAccess.ContractList<EawHeatingSystem>(da, 0);
        var ventilation = EawDataAccess.ContractList<EawVentilation>(da, 1);
        var rlt = EawDataAccess.ContractList<EawRltSystem>(da, 2);
        var cooling = EawDataAccess.ContractList<EawCoolingSystem>(da, 3);
        var lighting = EawDataAccess.ContractList<EawLightingSystem>(da, 4);
        var solar = EawDataAccess.ContractList<EawSolarThermalSystem>(da, 5);
        var pv = EawDataAccess.ContractList<EawPhotovoltaicSystem>(da, 6);
        var battery = EawDataAccess.ContractList<EawBatterySystem>(da, 7);
        var chp = EawDataAccess.ContractList<EawChpSystem>(da, 8);
        var technicalContractPlaceholderCount = heating.Concat<EawContractValue>(rlt).Concat(cooling).Concat(solar).Concat(pv).Concat(battery).Concat(chp).Count(x => x.IsPlaceholder);
        if (technicalContractPlaceholderCount > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-SYS-010", $"{technicalContractPlaceholderCount} connected technical-system object(s) are placeholders and cannot be materialized."));
        if (ventilation.Count == 0) diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SYS-011", "No B 8110 ventilation definition is connected."));
        if (lighting.Count == 0) diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-SYS-012", "No H 5059 lighting definition is connected."));
        var output = new EawBuildingSystems(
            $"Heating={heating.Count}; Ventilation={ventilation.Count}; RLT={rlt.Count}; Cooling={cooling.Count}; Lighting={lighting.Count}; Renewables={solar.Count + pv.Count + battery.Count + chp.Count}",
            EawFingerprint.Of(new { heating, ventilation, rlt, cooling, lighting, solar, pv, battery, chp }), false)
        {
            Heating = heating,
            Ventilation = ventilation,
            Rlt = rlt,
            Cooling = cooling,
            Lighting = lighting,
            SolarThermal = solar,
            Photovoltaic = pv,
            Battery = battery,
            Chp = chp,
        };
        da.SetData(0, new EawBuildingSystemsGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Building Systems", diagnostics)));
    }

    private static void SolveModel(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!EawDataAccess.Contract<EawLocation>(da, 0, out var location) || location.CoreLocation is null || location.ResolvedClimate is null)
            throw new ArgumentException("A valid Location is required.");
        if (!EawDataAccess.Contract<EawBuilding>(da, 1, out var building) || building.CoreBuilding is null)
            throw new ArgumentException("A valid Building is required.");
        if (!EawDataAccess.Contract<EawBuildingSystems>(da, 2, out var systems))
            throw new ArgumentException("A valid Building Systems aggregate is required.");
        EawDataAccess.Contract<EawProjectMetadata>(da, 3, out var suppliedMetadata);
        var coreMetadata = suppliedMetadata?.CoreMetadata ?? new ProjectMetadata("Project", null, null, DateTimeOffset.UnixEpoch, notes: null);
        if (suppliedMetadata?.CoreMetadata is null)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MODEL-000", "Project Metadata was not supplied; deterministic report metadata was generated automatically."));
        var profilesByZoneId = building.Zones.ToDictionary(z => z.Id.Value, z => z.ResolveUsageProfile(UsageProfiles), StringComparer.Ordinal);
        var usageProfileIds = building.Zones.Select(z => z.UsageProfileId.Value).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        var groups = profilesByZoneId.Values.Select(x => x.Group).Distinct().OrderBy(x => x).ToArray();
        var physicalMixedUse = usageProfileIds.Length > 1;
        var mixedRegulatoryUse = groups.Length > 1;
        var inferred = groups.Length == 1 ? groups[0] : UsageProfileGroup.NonResidential;
        // EawProject has a single historical category field. Only cross-group AT2025 mixed use needs
        // regulatory partitioning; profile-level mixed use inside one group stays in one physical project.
        var category = inferred == UsageProfileGroup.NonResidential ? CoreBuildingCategory.NonResidentialBuilding : CoreBuildingCategory.SingleFamilyHouse;
        if (!mixedRegulatoryUse && inferred == UsageProfileGroup.Residential)
        {
            var dwellings = building.CoreBuilding.NumberOfDwellingUnits;
            category = dwellings is > 1 ? CoreBuildingCategory.MultiFamilyHouse : CoreBuildingCategory.SingleFamilyHouse;
            if (!dwellings.HasValue)
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-MODEL-010", "Residential subtype defaults to SingleFamilyHouse because no positive dwelling-unit total was supplied."));
        }
        if (physicalMixedUse)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MIXED-090", $"Physical mixed use detected by stable ZoneId: {string.Join(", ", building.Zones.OrderBy(z => z.Id.Value, StringComparer.Ordinal).Select(z => $"{z.Id.Value}={z.UsageProfileId.Value}"))}. Each zone retains its own UsageProfileId through M2 materialization and result ownership."));
        if (mixedRegulatoryUse)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MIXED-100", $"Mixed residential/non-residential regulatory use detected ({string.Join(" + ", groups)}). AT2025 calculation is partitioned by stable ZoneId and regulatory usage group; the parent project category is not used as a calculation shortcut."));
        var air = systems.Ventilation.Where(x => x.AirTightness is not null && !x.IsPlaceholder).Select(x => x.AirTightness!).ToArray();
        var ventilation = systems.Ventilation.Where(x => x.CoreVentilation is not null && !x.IsPlaceholder).Select(x => x.CoreVentilation!).ToArray();
        var coolingZoneIds = systems.Cooling.Where(x => x.Data is not null && !x.IsPlaceholder)
            .SelectMany(x => x.Data!.ZoneIds).Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
        var contractByZoneId = building.ZoneContracts.Where(x => x.CoreZone is not null)
            .ToDictionary(x => x.CoreZone!.Id.Value, StringComparer.Ordinal);
        var effectiveZones = building.Zones.Select(z =>
        {
            var mode = contractByZoneId.TryGetValue(z.Id.Value, out var authored) ? authored.CoolingAvailabilityMode : EawCoolingAvailabilityMode.Auto;
            var assigned = coolingZoneIds.Contains(z.Id.Value);
            var resolved = mode switch
            {
                EawCoolingAvailabilityMode.Available => true,
                EawCoolingAvailabilityMode.Unavailable => false,
                _ => assigned,
            };
            if (mode == EawCoolingAvailabilityMode.Unavailable && assigned)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-COOL-003", $"Zone '{z.Id.Value}' explicitly declares cooling unavailable but is assigned to an H 5058 cooling system.", z.Id.Value));
            if (mode == EawCoolingAvailabilityMode.Available && !assigned)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-COOL-005", $"Zone '{z.Id.Value}' explicitly declares installed cooling available but no H 5058 system serves the zone.", z.Id.Value));
            var criterion = contractByZoneId.TryGetValue(z.Id.Value, out var profileZone) ? profileZone.ZoneUseData?.CoolingSetpointCelsius : null;
            if (resolved && !criterion.HasValue)
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-COOL-004", $"Zone '{z.Id.Value}' has installed cooling but its national use profile has no cooling comfort criterion; installation and criterion remain separate states.", z.Id.Value));
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-COOL-100", $"Zone '{z.Id.Value}' cooling availability resolved {mode} -> {(resolved ? "AVAILABLE" : "UNAVAILABLE")} from H 5058 ownership={assigned}; profile cooling criterion={(criterion.HasValue ? criterion.Value.ToString("0.###") + " °C" : "n/a")}.", z.Id.Value));
            return z with { IsCooled = resolved };
        }).ToArray();
        var projectId = new ProjectId("PROJECT-" + EawFingerprint.Short(new { Metadata = coreMetadata, Location = location.ValueFingerprint, Building = building.ValueFingerprint, Systems = systems.ValueFingerprint }));
        var project = new EawProject(
            EawProjectSchema.Current, projectId, coreMetadata,
            new RegulatoryContext("AT", location.FederalStateCode, At2025NormativeProfile.Id, "2025-10", new DateOnly(2025, 10, 15), AssessmentType.NewBuilding, category),
            location.CoreLocation, building.CoreBuilding,
            effectiveZones, building.OpaqueElements, building.TransparentElements,
            building.LinearThermalBridges, building.PointThermalBridges,
            air, ventilation, ExternalBalanceTransfers.Empty);
        var prepared = mixedRegulatoryUse ? null : EawProjectPreparationService.Prepare(project);
        if (prepared is not null)
            diagnostics.AddRange(prepared.Validation.Diagnostics.Select(EawDiagnosticsFactory.FromCore));
        if (building.OpaqueElements.Any(x => x.BoundaryType is not (CoreBoundary.OutdoorAir or CoreBoundary.Ground)))
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-MODEL-004", "The model contains non-outdoor/non-ground opaque elements that require a dedicated B 8110 temperature-correction route; public Window is fixed to OutdoorAir."));
        var lighting = systems.Lighting.Where(x => x.Definition is not null && !x.IsPlaceholder).Select(x => x.Definition!).ToArray();
        var opaqueSolarInputs = ResolveOpaqueSolarInputs(building.OpaqueSurfaces, diagnostics);
        var systemDefinitions = BuildingModelComponentRuntime.MaterializeModelDefinitions(systems, ventilation, effectiveZones, diagnostics, mixedRegulatoryUse);
        var regulatoryPartitions = BuildRegulatoryPartitions(
            project, groups, opaqueSolarInputs, lighting, systemDefinitions.HeatingDhw, systemDefinitions.Rlt, systemDefinitions.Cooling, diagnostics);
        if (mixedRegulatoryUse)
        {
            foreach (var partition in regulatoryPartitions)
            {
                var pp = EawProjectPreparationService.Prepare(partition.Project);
                diagnostics.AddRange(pp.Validation.Diagnostics.Select(x => PrefixPartitionDiagnostic(partition.PartitionId, EawDiagnosticsFactory.FromCore(x))));
            }
        }
        var partitionByZoneId = new Dictionary<string,EawRegulatoryPartition>(StringComparer.Ordinal);
        foreach (var partition in regulatoryPartitions)
        {
            foreach (var zoneId in partition.ZoneIds)
            {
                if (!partitionByZoneId.TryAdd(zoneId, partition))
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-110", $"Zone '{zoneId}' belongs to more than one regulatory partition; M2 ownership must be one-to-one.", zoneId));
            }
        }
        foreach (var zone in effectiveZones)
            if (!partitionByZoneId.ContainsKey(zone.Id.Value))
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-111", $"Zone '{zone.Id.Value}' has no regulatory partition owner.", zone.Id.Value));
        foreach (var zoneId in partitionByZoneId.Keys.Where(x => effectiveZones.All(z => z.Id.Value != x)))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-112", $"Regulatory partition references unknown zone '{zoneId}'.", zoneId));
        var useOwnershipByZoneId = effectiveZones.OrderBy(z => z.Id.Value, StringComparer.Ordinal).ToDictionary(
            z => z.Id.Value,
            z =>
            {
                var profile = profilesByZoneId[z.Id.Value];
                var partition = partitionByZoneId[z.Id.Value];
                return new EawZoneUseOwnershipData(z.Id.Value, z.UsageProfileId.Value, profile.Group.ToString(), partition.PartitionId, partition.BuildingCategory.ToString());
            },
            StringComparer.Ordinal);
        var hasExplicitBridges = building.LinearThermalBridges.Count > 0 || building.PointThermalBridges.Count > 0;
        var resolvedBridgeMethod = systems.RequestedThermalBridgePolicy switch
        {
            EawThermalBridgePolicy.Automatic => hasExplicitBridges ? ThermalBridgeCalculationMethod.ExplicitValues : ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            EawThermalBridgePolicy.NormativeSimplified => ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
            EawThermalBridgePolicy.Detailed => ThermalBridgeCalculationMethod.ExplicitValues,
            _ => systems.PreferredThermalBridgeMethod,
        };
        if (systems.RequestedThermalBridgePolicy == EawThermalBridgePolicy.Detailed && !hasExplicitBridges)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MODEL-050", "Thermal Bridge Policy is Detailed but no explicit linear ψ or point χ bridge evidence is connected."));
        if (systems.RequestedThermalBridgePolicy == EawThermalBridgePolicy.NormativeSimplified && hasExplicitBridges)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MODEL-049", "Explicit ψ/χ evidence is connected but excluded from calculation because the user explicitly selected Normative Simplified. Evidence remains attached to the Building."));
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MODEL-047", $"Thermal-bridge calculation policy: requested={systems.RequestedThermalBridgePolicy}; explicit evidence={hasExplicitBridges}; resolved={resolvedBridgeMethod}."));
        if (systems.PresetManifest is not null)
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MODEL-048", $"System preset mode: H={systems.PresetManifest.HeatingPresetId}; C={systems.PresetManifest.CoolingPresetId}; V={systems.PresetManifest.VentilationPresetId}; lighting=LED; overrides=disabled."));
        var fingerprint = EawFingerprint.Of(new
        {
            project = prepared?.Project ?? project, regulatoryPartitions, useOwnershipByZoneId, location.ClimateBasis, opaqueSolarInputs, lighting, systems,
            resolvedBridgeMethod, systems.RequestedThermalBridgePolicy, systems.PresetManifest,
            systemDefinitions.HeatingDhw, systemDefinitions.Rlt, systemDefinitions.Cooling,
            systemDefinitions.SolarThermal, systemDefinitions.Photovoltaic, systemDefinitions.Battery, systemDefinitions.Chp,
        });
        var output = new EawModel($"{coreMetadata.ProjectName}: zones={building.Zones.Count}; uses={usageProfileIds.Length}; category={(mixedRegulatoryUse ? "Mixed" : category.ToString())}; partitions={regulatoryPartitions.Count}; core-valid={(prepared?.Validation.IsValid ?? regulatoryPartitions.All(x => EawProjectPreparationService.Prepare(x.Project).Validation.IsValid))}; systems-ready={!diagnostics.Any(IsError)}; fingerprint={fingerprint[..16]}", fingerprint, false)
        {
            CoreProject = prepared?.Project ?? project, Systems = systems, ClimateBasis = location.ClimateBasis,
            OpaqueSolarInputs = opaqueSolarInputs, LightingDefinitions = lighting,
            HeatingDhwDefinitions = systemDefinitions.HeatingDhw, RltDefinitions = systemDefinitions.Rlt,
            CoolingDefinitions = systemDefinitions.Cooling, SolarThermalDefinitions = systemDefinitions.SolarThermal,
            PhotovoltaicDefinitions = systemDefinitions.Photovoltaic, BatteryDefinitions = systemDefinitions.Battery,
            ChpDefinitions = systemDefinitions.Chp, ThermalBridgeMethod = resolvedBridgeMethod,
            SystemPresetManifest = systems.PresetManifest is null ? null : systems.PresetManifest with { ThermalBridgeMethod = resolvedBridgeMethod },
            OpaqueSurfaceClasses = building.OpaqueSurfaces
                .Where(x => x.CoreElement is not null && !string.IsNullOrWhiteSpace(x.SurfaceClass))
                .GroupBy(x => x.CoreElement!.Id.Value, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.First().SurfaceClass, StringComparer.Ordinal),
            RegulatoryPartitions = regulatoryPartitions,
            UseOwnershipByZoneId = useOwnershipByZoneId,
            AuthoringDiagnostics = diagnostics.ToArray(),
        };
        da.SetData(0, new EawModelGoo(output));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Model", diagnostics)));
    }

    internal static IReadOnlyList<EawRegulatoryPartition> BuildRegulatoryPartitions(
        EawProject hostProject,
        IReadOnlyList<UsageProfileGroup> groups,
        IReadOnlyList<OpaqueSolarGainInput> opaqueSolarInputs,
        IReadOnlyList<EawLightingSystemDefinition> lighting,
        IReadOnlyList<H5056HeatingDhwDefinition> heating,
        IReadOnlyList<H5057RltDefinition> rlt,
        IReadOnlyList<H5058CoolingDefinition> cooling,
        List<EawDiagnosticEntry> diagnostics)
    {
        var profiles = new At2025UsageProfileService(Repository);
        var zonesById = hostProject.UseZones.ToDictionary(x => x.Id.Value, StringComparer.Ordinal);
        var result = new List<EawRegulatoryPartition>();
        foreach (var group in groups.OrderBy(x => x))
        {
            var zones = hostProject.UseZones.Where(z => z.ResolveUsageProfile(profiles).Group == group).ToArray();
            if (zones.Length == 0) continue;
            var zoneIds = zones.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
            var category = group == UsageProfileGroup.NonResidential
                ? CoreBuildingCategory.NonResidentialBuilding
                : hostProject.Building.NumberOfDwellingUnits is > 1 ? CoreBuildingCategory.MultiFamilyHouse : CoreBuildingCategory.SingleFamilyHouse;
            if (group == UsageProfileGroup.Residential && !hostProject.Building.NumberOfDwellingUnits.HasValue)
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-MIXED-RES-010", "Residential regulatory partition defaults to SingleFamilyHouse because no positive dwelling-unit total was supplied."));

            var opaque = hostProject.OpaqueElements.Where(x => zoneIds.Contains(x.ZoneId.Value)).ToArray();
            var transparent = hostProject.TransparentElements.Where(x => zoneIds.Contains(x.ZoneId.Value)).ToArray();
            var linear = hostProject.LinearThermalBridges.Where(x => zoneIds.Contains(x.ZoneId.Value)).ToArray();
            var point = hostProject.PointThermalBridges.Where(x => zoneIds.Contains(x.ZoneId.Value)).ToArray();
            var envelopeArea = opaque.Where(x => x.BoundaryType is not CoreBoundary.ConditionedAdjacentZone and not CoreBoundary.ConditionedAdjacentBuilding).Sum(x => x.AreaSquareMetres)
                + transparent.Where(x => x.BoundaryType is not CoreBoundary.ConditionedAdjacentZone and not CoreBoundary.ConditionedAdjacentBuilding).Sum(x => x.GrossAreaSquareMetres);
            var grossArea = zones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
            var volume = zones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
            var netComplete = group == UsageProfileGroup.NonResidential && zones.All(x => x.ConditionedNetFloorAreaSquareMetres is > 0.0);
            var netArea = netComplete ? zones.Sum(x => x.ConditionedNetFloorAreaSquareMetres!.Value) : (double?)null;
            var basis = group == UsageProfileGroup.NonResidential && hostProject.Building.ReferenceFloorAreaBasis == ReferenceFloorAreaBasis.ConditionedNetFloorArea && netComplete
                ? ReferenceFloorAreaBasis.ConditionedNetFloorArea
                : ReferenceFloorAreaBasis.GrossFloorAreaFactor;
            var building = hostProject.Building with
            {
                Name = $"{hostProject.Building.Name} [{group}]",
                ConditionedGrossFloorAreaSquareMetres = grossArea,
                ConditionedGrossVolumeCubicMetres = volume,
                ThermalEnvelopeAreaSquareMetres = Math.Max(envelopeArea, 1e-9),
                ReferenceFloorAreaBasis = basis,
                ConditionedNetFloorAreaSquareMetres = basis == ReferenceFloorAreaBasis.ConditionedNetFloorArea ? netArea : null,
                NumberOfDwellingUnits = group == UsageProfileGroup.Residential ? hostProject.Building.NumberOfDwellingUnits : null,
            };

            var air = hostProject.AirTightnessDefinitions.Select(x => SplitAirTightness(x, zoneIds, zonesById)).Where(x => x is not null).Cast<AirTightnessDefinition>().ToArray();
            var ventilationSplits = hostProject.VentilationDefinitions.Select(x => SplitVentilation(x, zoneIds, zonesById)).Where(x => x.Definition is not null).ToArray();
            var ventilation = ventilationSplits.Select(x => x.Definition!).ToArray();
            var ventilationRatios = ventilationSplits.ToDictionary(x => x.Definition!.Id, x => x.Fraction);
            var regulatory = hostProject.RegulatoryContext with { BuildingCategory = category };
            var partitionProject = new EawProject(
                hostProject.SchemaVersion,
                new ProjectId($"{hostProject.ProjectId.Value}-{(group == UsageProfileGroup.Residential ? "RES" : "NWG")}"),
                hostProject.Metadata,
                regulatory,
                hostProject.Location,
                building,
                zones,
                opaque,
                transparent,
                linear,
                point,
                air,
                ventilation,
                ExternalBalanceTransfers.Empty);

            var opaqueIds = opaque.Select(x => x.Id).ToHashSet();
            var pLighting = lighting.Where(x => zoneIds.Contains(x.H5059.ZoneId.Value)).ToArray();
            var pHeating = heating.Where(x => zoneIds.Contains(x.ZoneId.Value)).ToArray();
            var pRlt = rlt.Where(x => ventilationRatios.ContainsKey(x.VentilationId))
                .Select(x => x.MaximumVolumeFlowCubicMetresPerHour is { } q && ventilationRatios.TryGetValue(x.VentilationId, out var f)
                    ? x with { MaximumVolumeFlowCubicMetresPerHour = q * f }
                    : x)
                .ToArray();
            var pCooling = cooling.Select(x => SplitCooling(x, zoneIds, zonesById)).Where(x => x is not null).Cast<H5058CoolingDefinition>().ToArray();
            var pSolar = opaqueSolarInputs.Where(x => opaqueIds.Contains(x.ElementId)).ToArray();
            var partitionId = group == UsageProfileGroup.Residential ? "AT2025-RES" : "AT2025-NWG";
            result.Add(new EawRegulatoryPartition(
                partitionId,
                group.ToString(),
                category,
                zones.Select(x => x.Id.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                partitionProject,
                pSolar,
                pLighting,
                pHeating,
                pRlt,
                pCooling)
            {
                UsageProfileIdByZoneId = zones.OrderBy(x => x.Id.Value, StringComparer.Ordinal)
                    .ToDictionary(x => x.Id.Value, x => x.UsageProfileId.Value, StringComparer.Ordinal),
            });
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MIXED-101", $"Regulatory partition {partitionId}: category={category}; zones={zones.Length}; BGF={grossArea:0.###} m²; H5056={pHeating.Length}; H5057={pRlt.Length}; H5058={pCooling.Length}; H5059={pLighting.Length}."));
        }
        return result;
    }

    private static AirTightnessDefinition? SplitAirTightness(AirTightnessDefinition source, IReadOnlySet<string> partitionZoneIds, IReadOnlyDictionary<string,EawUseZone> zonesById)
    {
        var subset = source.ZoneIds.Where(x => partitionZoneIds.Contains(x.Value)).ToArray();
        if (subset.Length == 0) return null;
        var fraction = AssignedVolumeFraction(source.ZoneIds, subset, zonesById);
        return source with { ZoneIds = subset, ReferenceVolumeCubicMetres = source.ReferenceVolumeCubicMetres * fraction };
    }

    private static (VentilationDefinition? Definition, double Fraction) SplitVentilation(VentilationDefinition source, IReadOnlySet<string> partitionZoneIds, IReadOnlyDictionary<string,EawUseZone> zonesById)
    {
        var subset = source.ZoneIds.Where(x => partitionZoneIds.Contains(x.Value)).ToArray();
        if (subset.Length == 0) return (null, 0.0);
        var fraction = AssignedVolumeFraction(source.ZoneIds, subset, zonesById);
        return (source with
        {
            ZoneIds = subset,
            MechanicalAirFlowCubicMetresPerHour = source.MechanicalAirFlowCubicMetresPerHour is { } q ? q * fraction : null,
        }, fraction);
    }

    private static H5058CoolingDefinition? SplitCooling(H5058CoolingDefinition source, IReadOnlySet<string> partitionZoneIds, IReadOnlyDictionary<string,EawUseZone> zonesById)
    {
        var subset = source.ZoneIds.Where(x => partitionZoneIds.Contains(x.Value)).ToArray();
        if (subset.Length == 0) return null;
        var totalArea = source.ZoneIds.Where(x => zonesById.ContainsKey(x.Value)).Sum(x => zonesById[x.Value].ConditionedGrossFloorAreaSquareMetres);
        var subsetArea = subset.Sum(x => zonesById[x.Value].ConditionedGrossFloorAreaSquareMetres);
        var fraction = totalArea > 0.0 ? subsetArea / totalArea : 1.0;
        return source with
        {
            ZoneIds = subset,
            NominalCoolingCapacityKilowatts = source.NominalCoolingCapacityKilowatts * fraction,
            GeneratorMachines = source.GeneratorMachines?.Select(x => x with { NominalCoolingCapacityKilowatts = x.NominalCoolingCapacityKilowatts * fraction }).ToArray(),
        };
    }

    private static double AssignedVolumeFraction(IReadOnlyList<ZoneId> original, IReadOnlyList<ZoneId> subset, IReadOnlyDictionary<string,EawUseZone> zonesById)
    {
        var total = original.Where(x => zonesById.ContainsKey(x.Value)).Sum(x => zonesById[x.Value].ConditionedGrossVolumeCubicMetres);
        var part = subset.Where(x => zonesById.ContainsKey(x.Value)).Sum(x => zonesById[x.Value].ConditionedGrossVolumeCubicMetres);
        return total > 0.0 ? part / total : 1.0;
    }

    private static EawDiagnosticEntry PrefixPartitionDiagnostic(string partitionId, EawDiagnosticEntry diagnostic) => diagnostic with
    {
        Message = $"[{partitionId}] {diagnostic.Message}",
        Path = string.IsNullOrWhiteSpace(diagnostic.Path) ? partitionId : $"{partitionId}/{diagnostic.Path}",
    };

    private static IReadOnlyList<OpaqueSolarGainInput> ResolveOpaqueSolarInputs(
        IReadOnlyList<EawOpaqueSurface> surfaces,
        List<EawDiagnosticEntry> diagnostics)
    {
        var result = new List<OpaqueSolarGainInput>();
        foreach (var surface in surfaces.Where(x => x.CoreElement is not null && x.Geometry is not null
                                                    && x.CoreElement.BoundaryType == CoreBoundary.OutdoorAir))
        {
            if (string.Equals(surface.OpaqueSolarSource, "None", StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                var geometry = surface.Geometry!;
                var category = geometry.TiltDegrees switch
                {
                    <= 30.0 => OpaqueSurfaceSolarCategory.HorizontalOrLowSlope,
                    < 75.0 => OpaqueSurfaceSolarCategory.Inclined,
                    _ => OpaqueSurfaceSolarCategory.VerticalOrNearVertical,
                };
                var colour = Enum.TryParse<OpaqueSurfaceColour>(surface.OpaqueSolarColour, true, out var parsedColour)
                    ? parsedColour
                    : OpaqueSurfaceColour.Grey;
                if (!Enum.TryParse<OpaqueSurfaceColour>(surface.OpaqueSolarColour, true, out _))
                    diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-OSOLAR-010",
                        $"Opaque colour '{surface.OpaqueSolarColour}' is not a Table 17 catalog value; Grey is used.",
                        surface.CoreElement!.Id.Value));
                double zon;
                string table16Provenance;
                try
                {
                    zon = SolarFactors.ResolveOpaqueOrientationTiltFactorExact(geometry.TiltDegrees, geometry.AzimuthDegrees);
                    table16Provenance = "Table16Exact";
                }
                catch (ArgumentException)
                {
                    zon = SolarFactors.ResolveOpaqueOrientationTiltFactorPrepared(geometry.TiltDegrees, geometry.AzimuthDegrees);
                    table16Provenance = "Table16PreparedInterpolated";
                    diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-OSOLAR-110",
                        $"Opaque solar input for '{surface.CoreElement!.Id.Value}' uses cyclic-azimuth / adjacent-tilt interpolation of B 8110-6-1 Table 16 source nodes.", surface.CoreElement.Id.Value));
                }
                var fop = SolarFactors.ResolveOpaqueIrradiationCorrectionExact(category, colour);
                result.Add(new OpaqueSolarGainInput(surface.CoreElement!.Id, zon, fop,
                    $"GrasshopperPhase4.4/{table16Provenance}-Table17/{category}/{colour}"));
            }
            catch (Exception ex)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-OSOLAR-011",
                    $"Opaque solar input for '{surface.CoreElement!.Id.Value}' could not be prepared from Tables 16-17: {ex.Message}",
                    surface.CoreElement.Id.Value));
            }
        }
        return result;
    }

    private static (double Heating, double Cooling) ResolveFixedShading(EawFixedShadingData? data, EawSurfaceGeometryDescriptor surface, List<EawDiagnosticEntry> diagnostics)
    {
        if (data is null || string.Equals(data.Source, Gh.FixedShadingSource.None.ToString(), StringComparison.Ordinal)) return (1.0, 1.0);
        if (string.Equals(data.Source, Gh.FixedShadingSource.Declared.ToString(), StringComparison.Ordinal))
            return (data.FixedShadingFactorHeating, data.FixedShadingFactorCooling);
        try
        {
            var winter = ProductFactors(SolarShadingSeason.Winter);
            var summer = ProductFactors(SolarShadingSeason.Summer);
            return (winter, summer);
        }
        catch (Exception ex)
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-WIN-002", $"Angle-based fixed shading could not be resolved: {ex.Message}"));
            return (1.0, 1.0);
        }

        double ProductFactors(SolarShadingSeason season)
        {
            var factors = new[]
            {
                SolarFactors.ResolveDetailed(SolarShadingComponent.Horizon, season, surface.TiltDegrees, Math.Clamp(data.HorizonAngleDegrees,0d,80d), surface.AzimuthDegrees),
                SolarFactors.ResolveDetailed(SolarShadingComponent.Overhang, season, surface.TiltDegrees, data.OverhangAngleDegrees>30d?Math.Clamp(data.OverhangAngleDegrees,0d,80d):0d, surface.AzimuthDegrees),
                SolarFactors.ResolveDetailed(SolarShadingComponent.SideFin, season, surface.TiltDegrees, data.SideFinAngleDegrees>30d?Math.Clamp(data.SideFinAngleDegrees,0d,80d):0d, surface.AzimuthDegrees),
            };
            return factors.Aggregate(1.0, (a, b) => a * b);
        }
    }

    private static void EmitFailure(string contractId, IGH_DataAccess da, Exception ex)
    {
        var contract = EawContractRuntime.Component(contractId);
        var diagnosticsIndex = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
        if (diagnosticsIndex >= 0)
        {
            var diagnostics = EawDiagnosticsFactory.Build(contractId, new[]
            {
                EawDiagnosticsFactory.Error("EAW-GH-P42-EXCEPTION", ex.Message, path: ex.GetType().Name),
            });
            da.SetData(diagnosticsIndex, new EawDiagnosticsGoo(diagnostics));
        }
    }

    private static void ValidateZoneUse(EawZoneUseData data, List<EawDiagnosticEntry> diagnostics)
    {
        if (!double.IsFinite(data.HeatingSetpointCelsius)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZUSE-001", "Heating setpoint must be finite."));
        if (data.CoolingSetpointCelsius is { } c && !double.IsFinite(c)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZUSE-002", "Cooling setpoint must be finite when supplied."));
        if (data.CoolingSetpointCelsius is { } cooling && cooling <= data.HeatingSetpointCelsius)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-ZUSE-010", "Cooling setpoint is not above heating setpoint."));
        if (!double.IsFinite(data.HygienicAirChangePerHour) || data.HygienicAirChangePerHour < 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZUSE-003", "Hygienic air change must be finite and >= 0 1/h."));
        if (!double.IsFinite(data.InternalGainsHeatingWattsPerSquareMetre) || data.InternalGainsHeatingWattsPerSquareMetre < 0) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZUSE-004", "Heating internal gains must be finite and >= 0 W/m²."));
        if (data.InternalGainsCoolingWattsPerSquareMetre is { } q && (!double.IsFinite(q) || q < 0)) diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-ZUSE-005", "Cooling internal gains must be finite and >= 0 W/m²."));
    }

    private static T ParseCatalogEnum<T>(string value, string label) where T : struct, Enum =>
        Enum.TryParse<T>(value, false, out var parsed)
            ? parsed
            : throw new ArgumentException($"Unknown H 5059 {label} catalog ID '{value}'.");

    private static CoreBoundary ParseBoundary(Gh.BoundaryType value) => value switch
    {
        Gh.BoundaryType.OutdoorAir => CoreBoundary.OutdoorAir,
        Gh.BoundaryType.Ground => CoreBoundary.Ground,
        Gh.BoundaryType.UnconditionedSpace => CoreBoundary.UnconditionedSpace,
        Gh.BoundaryType.AdjacentConditionedZone => CoreBoundary.ConditionedAdjacentZone,
        Gh.BoundaryType.AdjacentBuilding => CoreBoundary.ConditionedAdjacentBuilding,
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static CoreMass ParseMass(Gh.ThermalMassClass value) => value switch
    {
        Gh.ThermalMassClass.Light => CoreMass.Light,
        Gh.ThermalMassClass.Medium => CoreMass.Medium,
        Gh.ThermalMassClass.Heavy => CoreMass.Heavy,
        _ => CoreMass.Medium,
    };

    private static CoreVentilationMode ParseVentilationMode(Gh.VentilationMode value) => value switch
    {
        Gh.VentilationMode.Natural => CoreVentilationMode.Natural,
        Gh.VentilationMode.Mechanical => CoreVentilationMode.Mechanical,
        Gh.VentilationMode.Mixed => CoreVentilationMode.Mixed,
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static CoreClimateRegion ParseClimateRegion(string code) => code.ToUpperInvariant() switch
    {
        "W" => CoreClimateRegion.West,
        "NF" => CoreClimateRegion.NorthFoehn,
        "N" => CoreClimateRegion.North,
        "ZA" => CoreClimateRegion.AlpineCentral,
        "SB" => CoreClimateRegion.SouthernBasins,
        "S/SO" or "SSO" => CoreClimateRegion.SouthEastSouth,
        "N/SO" or "NSO" => CoreClimateRegion.SouthEastNorth,
        _ => throw new InvalidDataException($"Unknown AT2025 climate region code '{code}'."),
    };

    private static double WeightedAverage(IReadOnlyList<EawZone> zones, Func<EawZone, double> selector)
    {
        var denominator = zones.Sum(x => x.CoreZone!.ConditionedGrossVolumeCubicMetres);
        if (!(denominator > 0)) return 0;
        return zones.Sum(x => selector(x) * x.CoreZone!.ConditionedGrossVolumeCubicMetres) / denominator;
    }

    private static bool IsThermalEnvelopeBoundary(CoreBoundary boundary) => boundary is CoreBoundary.OutdoorAir or CoreBoundary.Ground or CoreBoundary.UnconditionedSpace or CoreBoundary.ConditionedAdjacentBuilding;
    private static bool IsError(EawDiagnosticEntry d) => string.Equals(d.Severity, "Error", StringComparison.OrdinalIgnoreCase);
    private static bool ValidFraction(double? value, bool allowZero = true) => value.HasValue && double.IsFinite(value.Value) && (allowZero ? value.Value >= 0 : value.Value > 0) && value.Value <= 1;
    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static ValueProvenance Provenance(EvidenceType type, string sourceId, string? note = null) => new(type, sourceId, Note: note);
}
