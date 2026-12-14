using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

Check(EawCanonicalComponentRegistry.ComponentTypes.Count == 61, "Canonical component count", $"count={EawCanonicalComponentRegistry.ComponentTypes.Count}");
Check(ResultPresentationComponentRuntime.ImplementedContractIds.SetEquals(new[] { "eaw.system.presets", "eaw.utility.unpack" }), "Phase 4.6 runtime IDs", string.Join(",", ResultPresentationComponentRuntime.ImplementedContractIds));
Check(!EawCanonicalComponentRegistry.ComponentTypes.ContainsKey("eaw.system.heating-preset") &&
      !EawCanonicalComponentRegistry.ComponentTypes.ContainsKey("eaw.system.rlt-preset") &&
      !EawCanonicalComponentRegistry.ComponentTypes.ContainsKey("eaw.system.cooling-preset"),
      "No superseded preset components", "Clean development runtime must retain no legacy preset components.");

var project = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess()
    .WithInput(0, "Phase 4.6 Test"));
var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), new GH_TestDataAccess()
    .WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site"));
var officeUse = Solve<EawZoneUseGoo>(new EawProfileZoneUseComponent(), new GH_TestDataAccess()
    .WithInput(0, "OFFICE"));
var officeZone = Solve<EawZoneGoo>(new EawGeometryZoneComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { new ZoneGeometryProxy(120_000_000, 300_000_000_000, 50_000_000, 1, "OFFICE-ZONE") })
    .WithInput(1, "Office Zone").WithInput(2, officeUse).WithInput(3, true).WithInput(4, true).WithInput(5, true).WithInput(6, "Medium"));

var presetComponent = new EawSystemPresetsComponent();
Check(presetComponent.InputParams.Count == 6 && presetComponent.OutputParams.Count == 2, "System Presets Phase 6.7 slots", $"{presetComponent.InputParams.Count}/{presetComponent.OutputParams.Count}");
var pv = Solve<EawPhotovoltaicSystemGoo>(new EawRenewablePhotovoltaicComponent(), new GH_TestDataAccess().WithInput(0, 20.0));
var presetDa = new GH_TestDataAccess().WithInput(0, new object[] { officeZone })
    .WithInput(1, "DISTRICT_HEATING")
    .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION")
    .WithInput(3, "MECHANICAL_AIR_RENEWAL")
    .WithInput(4, new object[] { pv });
var systems = Solve<EawBuildingSystemsGoo>(presetComponent, presetDa);
Check(systems.Value.Heating.Count == 1 && systems.Value.Cooling.Count == 1 && systems.Value.Ventilation.Count == 1 && systems.Value.Rlt.Count == 1,
    "Unified system package", systems.Value.Summary);
Check(systems.Value.Lighting.Count == 1, "LED lighting auto-created", systems.Value.Summary);
Check(systems.Value.Photovoltaic.Count == 1 && systems.Value.Photovoltaic[0].Data is { IndependentTechnicalGeneration: true },
    "Independent PV carried by System Presets", systems.Value.Summary);
Check(systems.Value.Lighting[0].Definition?.H5059.LampType == H5059LampType.LedUnspecified, "LED catalog route", systems.Value.Lighting[0].Summary);
Check(systems.Value.Heating[0].Data?.ResolvedPreset == H5056HeatingDhwPreset.NwgDistrictHeating60_35, "Heating/DHW preset route", systems.Value.Heating[0].Summary);
Check(systems.Value.Heating[0].Data?.Generator.Overrides == new H5056SystemOverrides(), "No H5056 override payload", systems.Value.Heating[0].Data?.Generator.Overrides.ToString() ?? "null");
Check(systems.Value.Cooling[0].Data?.CoreDefinition.SystemKind == H5058CoolingSystemKind.AirCooledRoomCompression, "Cooling preset route", systems.Value.Cooling[0].Summary);
Check(systems.Value.Cooling[0].Data?.CoreDefinition.NominalCoolingCapacityKilowatts == 0.0, "Ordinary cooling preset is unresolved before calculation", systems.Value.Cooling[0].Summary);
Check(systems.Value.Cooling[0].Data?.CoreDefinition.CapacityResolutionMode == H5058CoolingCapacityResolutionMode.AnnexAAuto, "Ordinary cooling preset uses H5058 Annex A auto sizing", systems.Value.Cooling[0].Summary);
var validationSystems = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess().WithInput(0, new object[] { officeZone })
    .WithInput(1, "DISTRICT_HEATING")
    .WithInput(2, "H5058_VALIDATION_VARIANT_1")
    .WithInput(3, "MECHANICAL_AIR_RENEWAL"));
Check(validationSystems.Value.Cooling[0].Data?.CoreDefinition.NominalCoolingCapacityKilowatts == 200.0, "Validation cooling preset retains fixed 200 kW", validationSystems.Value.Cooling[0].Summary);
Check(validationSystems.Value.Cooling[0].Data?.CoreDefinition.CapacityResolutionMode == H5058CoolingCapacityResolutionMode.ValidationFixed, "Validation cooling preset uses explicit validation-fixed sizing", validationSystems.Value.Cooling[0].Summary);
Check(Math.Abs((systems.Value.Rlt[0].Data?.HeatRecoveryFraction ?? 0.0) - 0.73) < 1e-12,
    "Non-residential mechanical preset heat recovery", systems.Value.Rlt[0].Summary);
Check(Math.Abs((systems.Value.Ventilation[0].CoreVentilation?.HeatRecoveryTemperatureEfficiency ?? 0.0) - 0.73) < 1e-12,
    "Ventilation definition receives heat recovery", systems.Value.Ventilation[0].Summary);
Check(systems.Value.PresetManifest is { UserOverridesAllowed: false }, "Overrides prohibited in manifest", systems.Value.PresetManifest?.SourceNote ?? "missing");
Check(systems.Value.PreferredThermalBridgeMethod == ThermalBridgeCalculationMethod.TemporaryPercentageDefault, "Simplified thermal bridge policy", systems.Value.PreferredThermalBridgeMethod.ToString());

var chunk = new GH_Chunk();
Check(systems.Write(chunk), "Preset systems persistence write", systems.IsValidWhyNot);
var systemsRoundtrip = new EawBuildingSystemsGoo();
Check(systemsRoundtrip.Read(chunk), "Preset systems persistence read", systemsRoundtrip.IsValidWhyNot);
Check(systemsRoundtrip.Value.PresetManifest?.LightingTechnology.Contains("LedUnspecified", StringComparison.Ordinal) == true, "Preset manifest persistence", systemsRoundtrip.Value.Summary);

var unpackComponent = new EawUniversalUnpackComponent();
Check(unpackComponent.InputParams.Count == 2 && unpackComponent.OutputParams.Count == 6, "Universal unpack slots", $"{unpackComponent.InputParams.Count}/{unpackComponent.OutputParams.Count}");
var unpackDa = new GH_TestDataAccess().WithInput(0, systems).WithInput(1, "Cooling");
unpackComponent.TestSolve(unpackDa);
var names = unpackDa.Data.TryGetValue(0, out var namesRaw) ? AsStrings(namesRaw) : Array.Empty<string>();
Check(names.Any(x => x.StartsWith("Heating[", StringComparison.Ordinal)) && names.Any(x => x.StartsWith("Cooling[", StringComparison.Ordinal)) && names.Any(x => x.StartsWith("Lighting[", StringComparison.Ordinal)),
    "Universal unpack named children", string.Join(",", names));
Check(unpackDa.Data.TryGetValue(2, out var selected) && selected is EawCoolingSystemGoo, "Universal unpack typed selection", selected?.GetType().Name ?? "null");
Check(unpackDa.Data.TryGetValue(3, out var selectedName) && (selectedName as string)?.StartsWith("Cooling[", StringComparison.Ordinal) == true, "Universal unpack selected name", selectedName?.ToString() ?? "null");
var info = unpackDa.Data.TryGetValue(4, out var infoRaw) ? AsStrings(infoRaw) : Array.Empty<string>();
Check(info.Any(x => x.Contains("UserOverridesAllowed=False", StringComparison.Ordinal)), "Unpack exposes preset assumptions", string.Join(" | ", info));

var declaredLayer = EawMaterialLayerLibrary.CreateDeclared("LAYER", "Layer", 0.20, 2.0, 2400, 1000, "Phase46Test");
var construction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), new GH_TestDataAccess()
    .WithInput(0, "External Wall").WithInput(1, "Wall").WithInput(2, new object[] { new EawMaterialLayerGoo(declaredLayer) }).WithInput(3, 0.25));
var opaque = Solve<EawOpaqueSurfaceGoo>(new EawGeometryOpaqueSurfaceComponent(), new GH_TestDataAccess()
    .WithInput(0, new SurfaceGeometryProxy(50_000_000, 0, -1, 0, "WALL")).WithInput(1, officeZone).WithInput(2, construction)
    .WithInput(3, "OutdoorAir").WithInput(5, "Grey").WithInput(6, "Automatic"));
var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, new object[] { opaque }).WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
var model = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
    .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, project));
Check(model.Value.ThermalBridgeMethod == ThermalBridgeCalculationMethod.TemporaryPercentageDefault, "Model carries simplified bridge policy", model.Value.ThermalBridgeMethod.ToString());
Check(model.Value.SystemPresetManifest?.LightingTechnology.Contains("LedUnspecified", StringComparison.Ordinal) == true, "Model carries preset report metadata", model.Value.Summary);
Check(model.Value.LightingDefinitions.Count == 1 && model.Value.HeatingDhwDefinitions.Count == 1 && model.Value.CoolingDefinitions.Count == 1, "Model materializes H5059/H5056/H5058", $"{model.Value.LightingDefinitions.Count}/{model.Value.HeatingDhwDefinitions.Count}/{model.Value.CoolingDefinitions.Count}");
Check(model.Value.PhotovoltaicDefinitions.Count == 1, "Model carries independent Phase 6.7 PV", $"PV={model.Value.PhotovoltaicDefinitions.Count}");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.6 SYSTEM PRESET / UNIVERSAL UNPACK TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var root = FindRepositoryRoot();
var artifactDir = Path.Combine(root, "artifacts", "phase4.6-system-preset-unpack");
Directory.CreateDirectory(artifactDir);
var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_SYSTEM_PRESET_UNIVERSAL_UNPACK",
    canonicalComponents = 61,
    phase46Components = 2,
    systemPreset = new
    {
        inputs = 6,
        overridesAllowed = systems.Value.PresetManifest?.UserOverridesAllowed,
        heating = systems.Value.PresetManifest?.HeatingPresetId,
        cooling = systems.Value.PresetManifest?.CoolingPresetId,
        ventilation = systems.Value.PresetManifest?.VentilationPresetId,
        lighting = systems.Value.PresetManifest?.LightingTechnology,
        thermalBridgeMethod = systems.Value.PreferredThermalBridgeMethod.ToString(),
    },
    unpack = new { universal = true, outputSlots = 6, selectedTypedGoo = selected?.GetType().Name, childCount = names.Count },
    legacyComponents = 0,
    windowsRhinoRuntimeCertification = "NOT_RUN_IN_LINUX_ENVIRONMENT",
};
File.WriteAllText(Path.Combine(artifactDir, "FORMAL_PHASE4_6_SYSTEM_PRESET_UNPACK_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
Console.WriteLine("PHASE 4.6 SYSTEM PRESET / UNIVERSAL UNPACK TESTS PASS");
Console.WriteLine($"Canonical components: 61; System Presets: H={systems.Value.PresetManifest?.HeatingPresetId}, C={systems.Value.PresetManifest?.CoolingPresetId}, V={systems.Value.PresetManifest?.VentilationPresetId}; unpack children={names.Count}");
return 0;

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}. Diagnostics: {Describe(data)}");
    return typed;
}
IReadOnlyList<string> AsStrings(object? value) => value is IEnumerable<string> strings ? strings.ToArray() : value is string text ? new[] { text } : Array.Empty<string>();
string Describe(GH_TestDataAccess data) => string.Join(", ", data.Data.Select(x => $"{x.Key}:{x.Value?.GetType().Name ?? "null"}"));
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

sealed record ZoneGeometryProxy(double GrossFloorAreaDocumentUnitsSquared, double VolumeDocumentUnitsCubed,
    double BoundaryAreaDocumentUnitsSquared, int ConditionedStoreys, string GeometrySignature) : IEawZoneGeometryProxy;
sealed record SurfaceGeometryProxy(double AreaDocumentUnitsSquared, double NormalX, double NormalY, double NormalZ,
    string GeometrySignature) : IEawSurfaceGeometryProxy;
