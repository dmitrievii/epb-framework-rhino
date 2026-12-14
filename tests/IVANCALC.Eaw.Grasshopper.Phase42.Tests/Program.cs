using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

Check(ConstructionComponentRuntime.ImplementedContractIds.Count == 17, "Implemented contract count", $"Expected 17, got {ConstructionComponentRuntime.ImplementedContractIds.Count}.");
Check(EawMaterialLayerLibrary.CatalogStatus.Contains("NO_NORMATIVE", StringComparison.Ordinal), "Material catalog boundary", EawMaterialLayerLibrary.CatalogStatus);
var layerGoo = Solve<EawMaterialLayerGoo>(new EawGeometryMaterialLayerComponent(), new GH_TestDataAccess()
    .WithInput(0, "Declared concrete")
    .WithInput(1, 0.20)
    .WithInput(2, 2.0)
    .WithInput(3, 2400.0)
    .WithInput(4, 1000.0));
var layer = layerGoo.Value;
Check(layer.Data is { IsNormativeCatalogValue: false }, "Declared material layer", "Material must remain explicitly declared, not normative catalog data.");

var project = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess()
    .WithInput(0, "Phase 4.2 Test")
    .WithInput(1, "Adapter integration test")
    .WithInput(2, "P42")
    .WithInput(3, "TU Graz"));
Check(project.Value.CoreMetadata?.ProjectName == "Phase 4.2 Test", "Project adapter", project.Value.Summary);

var locationData = new GH_TestDataAccess().WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site");
var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), locationData);
Check(location.Value.CoreLocation?.ElevationMetres == 750.0, "Location elevation", location.Value.Summary);
Check(location.Value.ResolvedClimate?.ClimateRegionCode == "ZA", "Location climate", location.Value.ClimateStatus);

var zoneUse = Solve<EawZoneUseGoo>(new EawProfileZoneUseComponent(), new GH_TestDataAccess()
    .WithInput(0, "OFFICE"));
Check(zoneUse.Value.Data?.SourceProfile.Id.Value == "OFFICE", "Zone Use direct profile resolution", zoneUse.Value.Summary);
Check(zoneUse.Value.Data?.HeatingSetpointCelsius > 0, "Zone-use adapter", zoneUse.Value.Summary);
Check(zoneUse.Value.Data?.ContainsDeclaredOverrides == false, "Normative-only overrides", zoneUse.Value.Summary);

var zoneGeometry = new ZoneGeometryProxy(120_000_000, 300_000_000_000, 50_000_000, 1, "ZONE-GEO-1");
var zoneData = new GH_TestDataAccess()
    .WithInput(0, new object[] { zoneGeometry })
    .WithInput(1, "Office Zone")
    .WithInput(2, zoneUse)
    .WithInput(3, true)
    .WithInput(4, true)
    .WithInput(5, false)
    .WithInput(6, "Medium");
var zone = Solve<EawZoneGoo>(new EawGeometryZoneComponent(), zoneData);
Check(Near(zone.Value.CoreZone?.ConditionedGrossFloorAreaSquareMetres, 120), "Zone unit conversion area", zone.Value.Summary);
Check(Near(zone.Value.CoreZone?.ConditionedGrossVolumeCubicMetres, 300), "Zone unit conversion volume", zone.Value.Summary);
Check(zone.Value.CoreZone?.IsCooled == false, "Zone cooling flag", "Cooling Active false must be retained explicitly.");
var zoneChunk = new GH_Chunk();
Check(zone.Write(zoneChunk), "Zone persistence write", zone.IsValidWhyNot);
var zoneRoundtrip = new EawZoneGoo();
Check(zoneRoundtrip.Read(zoneChunk), "Zone persistence read", zoneRoundtrip.IsValidWhyNot);
Check(zoneRoundtrip.Value.CoreZone?.Id == zone.Value.CoreZone?.Id && Near(zoneRoundtrip.Value.Geometry?.ConditionedGrossVolumeCubicMetres, 300), "Zone persistence roundtrip", zoneRoundtrip.Value.Summary);

var constructionData = new GH_TestDataAccess()
    .WithInput(0, "External Wall")
    .WithInput(1, "Wall")
    .WithInput(2, new object[] { layerGoo })
    .WithInput(3, 0.25);
var construction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), constructionData);
Check(Near(construction.Value.Data?.ThermalTransmittanceWattsPerSquareMetreKelvin, 0.25), "Opaque construction U-value", construction.Value.Summary);
Check(Near(construction.Value.Data?.LayerThermalResistanceSquareMetreKelvinPerWatt, 0.1), "Layer resistance evidence", construction.Value.Summary);
Check(construction.Value.Data?.ThermalTransmittanceSourceKind == EpbThermalTransmittanceSourceKind.ProjectOverride, "Explicit construction U source kind", construction.Value.Summary);

// Phase 7.1: if U is omitted but physical material layers are present, Opaque Construction calculates
// the direction-independent construction U via EN ISO 6946 M2-5 using the horizontal Table-7 boundary convention.
var calculatedConstructionDa = new GH_TestDataAccess()
    .WithInput(0, "ISO 6946 Wall")
    .WithInput(1, "Wall")
    .WithInput(2, new object[] { layerGoo });
var calculatedConstruction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), calculatedConstructionDa);
Check(Near(calculatedConstruction.Value.Data?.ThermalTransmittanceWattsPerSquareMetreKelvin, 1.0 / 0.27, 1e-12), "ISO 6946 layer-based construction U", calculatedConstruction.Value.Summary);
Check(calculatedConstruction.Value.Data?.ThermalTransmittanceSourceKind == EpbThermalTransmittanceSourceKind.CalculatedByStandard, "ISO 6946 construction source kind", calculatedConstruction.Value.Summary);
Check(calculatedConstruction.Value.Data?.EpbThermalPerformance?.StandardId == "EN_ISO_6946", "ISO 6946 provenance retained", calculatedConstruction.Value.Summary);
Check(!OutputDiagnostics(calculatedConstructionDa, 1).Value.HasErrors, "ISO 6946 layer-based construction diagnostics", OutputDiagnostics(calculatedConstructionDa, 1).Value.Summary);

var unresolvedConstructionDa = new GH_TestDataAccess().WithInput(0, "No U").WithInput(1, "Wall");
var unresolvedConstruction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), unresolvedConstructionDa);
var unresolvedDiagnostics = OutputDiagnostics(unresolvedConstructionDa, 1);
Check(unresolvedConstruction.Value.IsPlaceholder && unresolvedDiagnostics.Value.HasErrors, "Construction fail closed", unresolvedDiagnostics.Value.Summary);

var surface = new SurfaceGeometryProxy(50_000_000, 0, -1, 0, "SURFACE-1");
var opaque = Solve<EawOpaqueSurfaceGoo>(new EawGeometryOpaqueSurfaceComponent(), new GH_TestDataAccess()
    .WithInput(0, surface)
    .WithInput(1, zone)
    .WithInput(2, construction)
    .WithInput(3, "OutdoorAir")
    .WithInput(5, "Grey")
    .WithInput(6, "Automatic"));
Check(Near(opaque.Value.CoreElement?.AreaSquareMetres, 50), "Surface unit conversion", opaque.Value.Summary);
Check(Near(opaque.Value.CoreElement?.AzimuthDegrees, 180), "Surface azimuth", opaque.Value.Summary);
Check(Near(opaque.Value.CoreElement?.TiltDegrees, 90), "Surface tilt", opaque.Value.Summary);

var buildingData = new GH_TestDataAccess()
    .WithInput(0, new object[] { zone })
    .WithInput(1, new object[] { opaque })
    .WithInput(2, Array.Empty<object>())
    .WithInput(3, Array.Empty<object>());
var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), buildingData);
Check(building.Value.EnvelopeCompleteness?.IsComplete == true, "Envelope completeness", building.Value.Summary);
Check(Near(building.Value.CoreBuilding?.ConditionedGrossFloorAreaSquareMetres, 120), "Building aggregation", building.Value.Summary);

var ventilation = Solve<EawVentilationGoo>(new EawProfileVentilationComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { zone })
    .WithInput(1, "Natural")
    .WithInput(2, 1.0)
    .WithInput(4, "NONE")
    .WithInput(5, "2018_PLUS")
    .WithInput(8, 1.0)
    .WithInput(9, false)
    .WithInput(10, true)
    .WithInput(11, "NONE"));
Check(ventilation.Value.CoreVentilation?.ZoneIds.Count == 1, "Ventilation zone assignment", ventilation.Value.Summary);
Check(Near(ventilation.Value.CoreVentilation?.HygienicAirChangeRatePerHour, zone.Value.ZoneUseData?.HygienicAirChangePerHour), "Ventilation profile transfer", ventilation.Value.Summary);

var lighting = Solve<EawLightingSystemGoo>(new EawProfileLightingComponent(), new GH_TestDataAccess()
    .WithInput(0, zone)
    .WithInput(1, "FastTrack")
    .WithInput(2, 100.0)
    .WithInput(3, "RasterPrismatic")
    .WithInput(4, "LedUnspecified")
    .WithInput(5, "ManualOnOff")
    .WithInput(6, "NonDimmable")
    .WithInput(7, false)
    .WithInput(9, "Standard")
    .WithInput(10, "CeilingVoid")
    .WithInput(11, 0.2));
Check(lighting.Value.Definition?.H5059.ZoneId == zone.Value.CoreZone?.Id, "Lighting zone assignment", lighting.Value.Summary);
Check(Near(lighting.Value.Definition?.B8110RoomLoadFactor, 1.0), "Lighting room-load factor", lighting.Value.Summary);

var systems = Solve<EawBuildingSystemsGoo>(new EawSystemBuildingSystemsComponent(), new GH_TestDataAccess()
    .WithInput(1, new object[] { ventilation })
    .WithInput(4, new object[] { lighting }));
Check(systems.Value.Ventilation.Count == 1 && systems.Value.Lighting.Count == 1, "Systems aggregate", systems.Value.Summary);

var modelData = new GH_TestDataAccess()
    .WithInput(0, location)
    .WithInput(1, building)
    .WithInput(2, systems)
    .WithInput(3, project);
var model = Solve<EawModelGoo>(new EawProjectModelComponent(), modelData);
Check(model.Value.CoreProject is not null, "Model materialization", model.Value.Summary);
Check(model.Value.CoreProject?.UseZones.Single().IsCooled == false, "Model cooling flag transfer", model.Value.Summary);
Check(model.Value.LightingDefinitions.Count == 1, "Model lighting transfer", model.Value.Summary);
Check(model.Value.CoreProject?.VentilationDefinitions.Count == 1, "Model ventilation transfer", model.Value.Summary);
Check(model.Value.ValueFingerprint.Length == 64, "Model fingerprint", model.Value.ValueFingerprint);

var model2 = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
    .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, project));
Check(model2.Value.ValueFingerprint == model.Value.ValueFingerprint, "Deterministic fingerprint", $"{model.Value.ValueFingerprint} != {model2.Value.ValueFingerprint}");

EawRhinoUnitContext.SetTestOverride(null);

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.2 GRASSHOPPER ADAPTER TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_PROJECT_GEOMETRY_PROFILE_ADAPTERS",
    functionalComponents = ConstructionComponentRuntime.ImplementedContractIds.Count,
    canonicalComponents = EawCanonicalComponentRegistry.ComponentTypes.Count,
    unitConversion = "millimetres_to_SI_PASS",
    locationClimate = "Schladming_67612_750m_ZA_PASS",
    modelFingerprint = model.Value.ValueFingerprint,
    envelopeCompleteness = building.Value.EnvelopeCompleteness,
    legacyComponents = 0,
    windowsRhinoRuntimeGate = "NOT_RUN_IN_LINUX_ENVIRONMENT"
};
var root = FindRepositoryRoot();
var output = Path.Combine(root, "artifacts", "phase4.2-project-geometry-profile-adapters");
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "FORMAL_PHASE4_2_PROJECT_GEOMETRY_PROFILE_ADAPTERS_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine("PHASE 4.2 GRASSHOPPER ADAPTER TESTS PASS");
Console.WriteLine($"Functional components: {ConstructionComponentRuntime.ImplementedContractIds.Count}/52; model fingerprint: {model.Value.ValueFingerprint}");
return 0;

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}. Diagnostics: {DescribeData(data)}");
    return typed;
}

EawDiagnosticsGoo OutputDiagnostics(GH_TestDataAccess data, int index) =>
    data.Data.TryGetValue(index, out var raw) && raw is EawDiagnosticsGoo typed
        ? typed
        : throw new InvalidOperationException($"Missing diagnostics at output {index}: {DescribeData(data)}");

string DescribeData(GH_TestDataAccess data) => string.Join(", ", data.Data.Select(x =>
{
    if (x.Value is EawDiagnosticsGoo d) return $"{x.Key}:{x.Value.GetType().Name}:{d.Value.Summary}:{string.Join("|", d.Value.Entries.Select(e => e.Code+":"+e.Message))}";
    return $"{x.Key}:{x.Value?.GetType().Name ?? "null"}";
}));
bool Near(double? a, double? b, double tolerance = 1e-9) => a.HasValue && b.HasValue && Math.Abs(a.Value - b.Value) <= tolerance;
void Check(bool condition, string name, string detail) { if (!condition) failures.Add($"FAIL {name}: {detail}"); }
string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}

sealed record ZoneGeometryProxy(
    double GrossFloorAreaDocumentUnitsSquared,
    double VolumeDocumentUnitsCubed,
    double BoundaryAreaDocumentUnitsSquared,
    int ConditionedStoreys,
    string GeometrySignature) : IEawZoneGeometryProxy;

sealed record SurfaceGeometryProxy(
    double AreaDocumentUnitsSquared,
    double NormalX,
    double NormalY,
    double NormalZ,
    string GeometrySignature) : IEawSurfaceGeometryProxy;
