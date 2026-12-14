using System.Text.Json;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

Check(BuildingModelComponentRuntime.ImplementedContractIds.Count == 18, "Phase 4.3 component count", $"Expected 18, got {BuildingModelComponentRuntime.ImplementedContractIds.Count}.");
Check(ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count == 35,
    "Functional component total", $"Expected 35/51, got {ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count}/51.");

var project = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess()
    .WithInput(0, "Phase 4.3 Test"));
var location = Solve<EawLocationGoo>(new EawProjectLocationComponent(), new GH_TestDataAccess()
    .WithInput(0, "Schladming").WithInput(1, 67612).WithInput(2, 750.0).WithInput(3, "Site"));
var officeUse = Solve<EawZoneUseGoo>(new EawProfileZoneUseComponent(), new GH_TestDataAccess()
    .WithInput(0, "OFFICE"));
var officeZone = Solve<EawZoneGoo>(new EawGeometryZoneComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { new ZoneGeometryProxy(120_000_000, 300_000_000_000, 50_000_000, 1, "OFFICE-ZONE") })
    .WithInput(1, "Office Zone").WithInput(2, officeUse).WithInput(3, true).WithInput(4, true).WithInput(5, true).WithInput(6, "Medium"));
Check(officeZone.Value.CoreZone?.IsCooled == true, "Cooling-active authoring", officeZone.Value.Summary);

var declaredLayer = EawMaterialLayerLibrary.CreateDeclared("LAYER", "Layer", 0.20, 2.0, 2400, 1000, "Phase43Test");
var construction = Solve<EawOpaqueConstructionGoo>(new EawGeometryOpaqueConstructionComponent(), new GH_TestDataAccess()
    .WithInput(0, "External Wall").WithInput(1, "Wall").WithInput(2, new object[] { new EawMaterialLayerGoo(declaredLayer) }).WithInput(3, 0.25));
var opaque = Solve<EawOpaqueSurfaceGoo>(new EawGeometryOpaqueSurfaceComponent(), new GH_TestDataAccess()
    .WithInput(0, new SurfaceGeometryProxy(50_000_000, 0, -1, 0, "WALL"))
    .WithInput(1, officeZone).WithInput(2, construction).WithInput(3, "OutdoorAir").WithInput(5, "Grey").WithInput(6, "Automatic"));
var building = Solve<EawBuildingGoo>(new EawGeometryBuildingComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, new object[] { opaque }).WithInput(2, Array.Empty<object>()).WithInput(3, Array.Empty<object>()));
var ventilation = Solve<EawVentilationGoo>(new EawProfileVentilationComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "Mechanical").WithInput(2, 1.0)
    .WithInput(3, 1000.0).WithInput(4, "PLATE_NO_MOISTURE").WithInput(5, "BEFORE_2016")
    .WithInput(8, 1.0).WithInput(9, false).WithInput(10, true).WithInput(11, "NONE"));
var lighting = Solve<EawLightingSystemGoo>(new EawProfileLightingComponent(), new GH_TestDataAccess()
    .WithInput(0, officeZone).WithInput(1, "FastTrack").WithInput(2, 100.0)
    .WithInput(3, "RasterPrismatic").WithInput(4, "LedUnspecified").WithInput(5, "ManualOnOff")
    .WithInput(6, "NonDimmable").WithInput(7, false).WithInput(9, "Standard").WithInput(10, "CeilingVoid").WithInput(11, 0.2));

// Simple system authoring.
var presetPackage = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "DISTRICT_HEATING")
    .WithInput(2, "AIR_COOLED_ROOM_COMPRESSION").WithInput(3, "MECHANICAL_AIR_RENEWAL"));
var heatingPreset = new EawHeatingSystemGoo(presetPackage.Value.Heating.Single());
var rltPreset = new EawRltSystemGoo(presetPackage.Value.Rlt.Single());
var coolingPreset = new EawCoolingSystemGoo(presetPackage.Value.Cooling.Single());
Check(heatingPreset.Value.Data?.CoreDefinitions.Count == 1, "Heating preset materialization", heatingPreset.Value.Summary);
Check(rltPreset.Value.Data?.ZoneIds.Count == 1, "RLT preset", rltPreset.Value.Summary);
Check(coolingPreset.Value.Data?.CoreDefinition.SystemKind == H5058CoolingSystemKind.AirCooledRoomCompression, "Cooling preset", coolingPreset.Value.Summary);

// Advanced heating authoring.
var emission = Solve<EawHeatEmissionGoo>(new EawSystemAdvancedHeatEmissionComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "LOW_TEMPERATURE_RADIATOR").WithInput(2, "ROOM_CONTROL")
    .WithInput(3, 60.0).WithInput(4, 35.0));
var hDistribution = Solve<EawHeatingDistributionGoo>(new EawSystemAdvancedHeatingDistributionComponent(), new GH_TestDataAccess()
    .WithInput(0, "CENTRAL_TWO_PIPE").WithInput(1, "CONDITIONED").WithInput(2, new[] { 20.0, 10.0 }).WithInput(3, "EQUAL_DIAMETER_2025"));
var hStorage = Solve<EawHeatingStorageGoo>(new EawSystemAdvancedHeatingStorageComponent(), new GH_TestDataAccess()
    .WithInput(0, "BUFFER").WithInput(1, 500.0).WithInput(2, "CONDITIONED"));
var boiler = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedBoilerComponent(), new GH_TestDataAccess()
    .WithInput(0, "NaturalGas").WithInput(1, "Condensing").WithInput(2, 2025).WithInput(3, 24.0).WithInput(4, true).WithInput(5, false).WithInput(6, "CONDITIONED"));
Check(boiler.Value.Data?.EnergyCarrier == H5056EnergyCarrier.NaturalGas, "Boiler carrier", boiler.Value.Summary);
var logBoiler = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedBoilerComponent(), new GH_TestDataAccess()
    .WithInput(0, "SolidBiogenic").WithInput(1, "SolidHandFed").WithInput(2, 2025).WithInput(3, 20.0).WithInput(4, false).WithInput(5, false));
Check(logBoiler.Value.Data?.EnergyCarrier == H5056EnergyCarrier.LogWood, "Logwood carrier specialization", logBoiler.Value.Summary);
var groundwaterHp = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedHeatPumpComponent(), new GH_TestDataAccess()
    .WithInput(0, "Groundwater").WithInput(1, "Water35").WithInput(2, 12.0).WithInput(3, "From2025").WithInput(4, "Monovalent")
    .WithInput(6, hStorage).WithInput(7, false));
Check(groundwaterHp.Value.Data?.PresetHint == H5056HeatingDhwPreset.EfhGroundwaterHeatPump, "Groundwater HP route", groundwaterHp.Value.Summary);
Check(groundwaterHp.Value.Data?.Overrides.HeatPumpConstructionPeriod == H5056HeatPumpConstructionPeriod.From2025, "Groundwater HP Table41 period", groundwaterHp.Value.Summary);
Check(groundwaterHp.Value.Data?.SourceInputsClosed == true, "Groundwater HP source closure", groundwaterHp.Value.Summary);
var airHp = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedHeatPumpComponent(), new GH_TestDataAccess()
    .WithInput(0, "OutdoorAir").WithInput(1, "Water35").WithInput(2, 8.0).WithInput(3, "From2005To2016").WithInput(4, "BivalentAlternative")
    .WithInput(5, -2.0).WithInput(6, hStorage).WithInput(7, true));
Check(airHp.Value.Data?.SourceInputsClosed == false, "Bivalent HP remains non-source-closed", airHp.Value.Summary);
var bivalent = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedBivalentGeneratorComponent(), new GH_TestDataAccess()
    .WithInput(0, airHp).WithInput(1, logBoiler).WithInput(2, "Alternative").WithInput(3, -2.0));
Check(bivalent.Value.Data?.PresetHint == H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, "Bivalent route", bivalent.Value.Summary);
var district = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedDistrictHeatComponent(), new GH_TestDataAccess()
    .WithInput(0, "Secondary").WithInput(1, 30.0).WithInput(2, true).WithInput(3, "NETWORK-A"));
var electric = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedElectricHeatingComponent(), new GH_TestDataAccess()
    .WithInput(0, "DIRECT_ELECTRIC").WithInput(1, 10.0).WithInput(2, true));
Check(electric.Value.Data?.PresetHint == H5056HeatingDhwPreset.EfhPvDirectElectric, "Direct-electric route", electric.Value.Summary);
var dhw = Solve<EawDhwSystemGoo>(new EawSystemAdvancedDhwSystemComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, hDistribution).WithInput(2, hStorage).WithInput(3, district).WithInput(4, true));
var detailedHeating = Solve<EawHeatingSystemGoo>(new EawSystemAdvancedHeatingSystemComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, emission).WithInput(2, hDistribution).WithInput(3, hStorage)
    .WithInput(4, district).WithInput(5, dhw));
Check(detailedHeating.Value.Data?.ResolvedPreset == H5056HeatingDhwPreset.NwgDistrictHeating60_35, "Detailed heating binding", detailedHeating.Value.Summary);

// Advanced RLT and H 5058 authoring.
var advancedRlt = Solve<EawRltSystemGoo>(new EawSystemAdvancedRltUnitComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "AirRenewal").WithInput(2, "None")
    .WithInput(3, 1000.0).WithInput(4, "None").WithInput(7, "OFFICE"));
var cDistribution = Solve<EawCoolingDistributionGoo>(new EawSystemAdvancedCoolingDistributionComponent(), new GH_TestDataAccess()
    .WithInput(0, "DIRECT_EXPANSION").WithInput(1, 0.95));
var cGenerator = Solve<EawCoolingGeneratorGoo>(new EawSystemAdvancedCoolingGeneratorComponent(), new GH_TestDataAccess()
    .WithInput(0, "CompressionAirCooled").WithInput(1, "Electricity").WithInput(2, 20.0).WithInput(3, 3.2));
var detailedCooling = Solve<EawCoolingSystemGoo>(new EawSystemAdvancedCoolingSystemComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { officeZone }).WithInput(1, "DIRECT_EXPANSION").WithInput(2, cDistribution).WithInput(4, cGenerator));
Check(detailedCooling.Value.Data?.CoreDefinition.ZoneIds.Single() == officeZone.Value.CoreZone?.Id, "Detailed H5058 binding", detailedCooling.Value.Summary);

// Renewables and declared storage boundary.
var south45 = new SurfaceGeometryProxy(6_250_000, 0, -0.7071067811865476, 0.7071067811865476, "SOUTH45");
var solar = Solve<EawSolarThermalSystemGoo>(new EawRenewableSolarThermalComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { south45 }).WithInput(1, "Combined")
    .WithInput(3, 10.0));
Check(solar.Value.Data?.SourceInputsClosed == true, "Solar thermal exact route", solar.Value.Summary);
var pv = Solve<EawPhotovoltaicSystemGoo>(new EawRenewablePhotovoltaicComponent(), new GH_TestDataAccess()
    .WithInput(0, 20.0));
Check(pv.Value.Data is { SourceInputsClosed: true, IndependentTechnicalGeneration: true },
    "Phase 6.7 independent PV source closure", pv.Value.Summary);
Check(Math.Abs((pv.Value.Data?.TotalAreaSquareMetres ?? 0.0) - 20.0) < 1e-12
      && Math.Abs((pv.Value.Data?.TotalPeakPowerKilowatts ?? 0.0) - 3.0) < 1e-12
      && Math.Abs((pv.Value.Data?.ModuleEfficiency ?? 0.0) - 0.15) < 1e-12
      && Math.Abs((pv.Value.Data?.SystemPerformanceFactor ?? 0.0) - 0.80) < 1e-12,
    "Phase 6.7 numeric-area PV defaults", pv.Value.Summary);
Check(pv.Value.Data?.PeakPowerPartition.TotalPeakPowerKilowatts == 0.0,
    "Phase 6.7 does not invent legal SolG/Komp/Opt partition", pv.Value.Summary);
var pvSurface = Solve<EawPhotovoltaicSystemGoo>(new EawRenewablePhotovoltaicComponent(), new GH_TestDataAccess()
    .WithInput(1, new object[] { south45 }));
Check(pvSurface.Value.Data is { IndependentTechnicalGeneration: true }
      && pvSurface.Value.Data.PvSurfaces.Count == 1
      && Math.Abs(pvSurface.Value.Data.PvSurfaces[0].TiltDegrees - 45.0) < 1e-6,
    "Phase 6.7 surface-derived PV orientation", pvSurface.Value.Summary);
var battery = Solve<EawBatterySystemGoo>(new EawRenewableBatteryComponent(), new GH_TestDataAccess()
    .WithInput(0, 10.0).WithInput(1, 0.95).WithInput(2, 0.95).WithInput(3, 5.0).WithInput(4, 5.0)
    .WithInput(5, "SelfConsumptionPriority"));
Check(battery.Value.Data is { SourceInputsClosed: false }, "Battery source gap retained", battery.Value.Summary);
var chp = Solve<EawChpSystemGoo>(new EawRenewableChpFuelCellComponent(), new GH_TestDataAccess()
    .WithInput(0, "HydrogenFuelCell").WithInput(1, "Hydrogen").WithInput(2, 1.2).WithInput(3, 0.7)
    .WithInput(4, boiler).WithInput(5, "Modulating").WithInput(6, "HeatLed"));
Check(chp.Value.Data is { SourceInputsClosed: false, LoadControl: "Modulating" }, "Hydrogen fuel-cell Table58 modulation source gap retained after Phase 5.8", chp.Value.Summary);

// Aggregate and model materialization: exactly one H 5056/H 5057/H 5058 definition.
var systems = Solve<EawBuildingSystemsGoo>(new EawSystemBuildingSystemsComponent(), new GH_TestDataAccess()
    .WithInput(0, new object[] { heatingPreset }).WithInput(1, new object[] { ventilation })
    .WithInput(2, new object[] { rltPreset }).WithInput(3, new object[] { coolingPreset }).WithInput(4, new object[] { lighting }));
var model = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
    .WithInput(0, location).WithInput(1, building).WithInput(2, systems).WithInput(3, project));
Check(model.Value.HeatingDhwDefinitions.Count == 1, "Model H5056 transfer", model.Value.Summary);
Check(model.Value.RltDefinitions.Count == 1, "Model H5057 transfer", model.Value.Summary);
Check(model.Value.CoolingDefinitions.Count == 1, "Model H5058 transfer", model.Value.Summary);
Check(model.Value.IsAuthoringReady, "Model authoring readiness", string.Join(" | ", model.Value.AuthoringDiagnostics.Select(x => $"{x.Code}:{x.Message}")));
Check(model.Value.ValueFingerprint.Length == 64, "Model fingerprint", model.Value.ValueFingerprint);
var modelChunk = new GH_Chunk();
Check(model.Write(modelChunk), "Model persistence write", model.IsValidWhyNot);
var modelRoundtrip = new EawModelGoo();
Check(modelRoundtrip.Read(modelChunk), "Model persistence read", modelRoundtrip.IsValidWhyNot);
Check(modelRoundtrip.Value.HeatingDhwDefinitions.Count == 1 && modelRoundtrip.Value.RltDefinitions.Count == 1 && modelRoundtrip.Value.CoolingDefinitions.Count == 1,
    "System-definition persistence roundtrip", modelRoundtrip.Value.Summary);
Check(modelRoundtrip.Value.ValueFingerprint == model.Value.ValueFingerprint, "Model persistence fingerprint", modelRoundtrip.Value.ValueFingerprint);

// All new components emit a non-placeholder typed object.
var objects = new EawContractValue[]
{
    heatingPreset.Value, rltPreset.Value, coolingPreset.Value, emission.Value, hDistribution.Value, hStorage.Value,
    dhw.Value, boiler.Value, groundwaterHp.Value, district.Value, electric.Value, bivalent.Value, detailedHeating.Value,
    advancedRlt.Value, cDistribution.Value, cGenerator.Value, detailedCooling.Value, solar.Value, pv.Value, battery.Value, chp.Value,
};
Check(objects.Length == 21 && objects.All(x => !x.IsPlaceholder), "All Phase 4.3 runtime objects", $"count={objects.Length}; placeholders={objects.Count(x => x.IsPlaceholder)}; placeholder_summaries={string.Join(" || ", objects.Where(x => x.IsPlaceholder).Select(x => x.Summary))}");

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.3 GRASSHOPPER SYSTEM AUTHORING TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_COMPLETE_SYSTEM_AUTHORING_RUNTIME",
    phase43Components = BuildingModelComponentRuntime.ImplementedContractIds.Count,
    functionalComponents = ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count,
    canonicalComponents = EawCanonicalComponentRegistry.ComponentTypes.Count,
    modelDefinitions = new { h5056 = model.Value.HeatingDhwDefinitions.Count, h5057 = model.Value.RltDefinitions.Count, h5058 = model.Value.CoolingDefinitions.Count },
    renewableRoutes = new { solarThermal = solar.Value.Data?.SourceInputsClosed, photovoltaic = pv.Value.Data?.SourceInputsClosed, battery = battery.Value.Data?.SourceInputsClosed, fuelCell = chp.Value.Data?.SourceInputsClosed },
    modelFingerprint = model.Value.ValueFingerprint,
    legacyComponents = 0,
    windowsRhinoRuntimeGate = "NOT_RUN_IN_LINUX_ENVIRONMENT",
};
var root = FindRepositoryRoot();
var output = Path.Combine(root, "artifacts", "phase4.3-complete-system-authoring");
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "FORMAL_PHASE4_3_COMPLETE_SYSTEM_AUTHORING_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine("PHASE 4.3 GRASSHOPPER SYSTEM AUTHORING TESTS PASS");
Console.WriteLine($"Functional components: {marker.functionalComponents}/51; H5056/H5057/H5058={marker.modelDefinitions.h5056}/{marker.modelDefinitions.h5057}/{marker.modelDefinitions.h5058}");
return 0;

T Solve<T>(GH_Component component, GH_TestDataAccess data) where T : class
{
    component.TestSolve(data);
    if (!data.Data.TryGetValue(0, out var raw) || raw is not T typed)
        throw new InvalidOperationException($"{component.Name} did not emit {typeof(T).Name}. Diagnostics: {DescribeData(data)}");
    return typed;
}

string DescribeData(GH_TestDataAccess data) => string.Join(", ", data.Data.Select(x =>
{
    if (x.Value is EawDiagnosticsGoo d) return $"{x.Key}:{x.Value.GetType().Name}:{d.Value.Summary}:{string.Join("|", d.Value.Entries.Select(e => e.Code+":"+e.Message))}";
    return $"{x.Key}:{x.Value?.GetType().Name ?? "null"}";
}));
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
