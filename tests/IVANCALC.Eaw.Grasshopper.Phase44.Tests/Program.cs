using System.Text.Json;
using System.IO.Compression;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

var failures = new List<string>();
EawRhinoUnitContext.SetTestOverride(0.001, "Millimeters");

Check(BuildingModelComponentRuntime.ImplementedContractIds.Count == 18, "Phase 4.3 component count", $"Expected 18, got {BuildingModelComponentRuntime.ImplementedContractIds.Count}.");
Check(ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count == 35,
    "Functional component total", $"Expected 35/51, got {ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count}/51.");

var project = Solve<EawProjectMetadataGoo>(new EawProjectMetadataComponent(), new GH_TestDataAccess()
    .WithInput(0, "Phase 4.4 Test"));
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

// Phase 6.8: standard heating-generator selection is independent from the H5056-2
// service-topology fixture, including for OFFICE/NWG zones.
var officeGenericHeatingIds = new[]
{
    "DIRECT_ELECTRIC", "AIR_WATER_HEAT_PUMP", "GROUNDWATER_HEAT_PUMP", "GAS_HEAT_PUMP",
    "GAS_STANDARD_BOILER", "GAS_LOW_TEMPERATURE_BOILER", "GAS_CONDENSING_BOILER", "GAS_COMBINATION_BOILER",
    "OIL_STANDARD_BOILER", "OIL_LOW_TEMPERATURE_BOILER", "OIL_CONDENSING_BOILER",
    "LOG_WOOD_BOILER", "PELLET_BOILER", "PELLET_CONDENSING_BOILER", "WOOD_CHIP_BOILER"
};
foreach (var heatingId in officeGenericHeatingIds)
{
    var genericPackage = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { officeZone }).WithInput(1, heatingId)
        .WithInput(2, "NONE").WithInput(3, "NATURAL"));
    var genericHeating = genericPackage.Value.Heating.SingleOrDefault();
    Check(genericHeating?.Data?.ResolvedPreset == H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        $"Office generic service topology {heatingId}", genericHeating?.Summary ?? genericPackage.Value.Summary);
    Check(genericHeating?.Data?.CoreDefinitions.Single().GeneratorClassification is { IndependentProductionGenerator: true },
        $"Office independent generator {heatingId}", genericHeating?.Data?.CoreDefinitions.Single().GeneratorClassification?.ToString() ?? "null");
}

// Execute representative OFFICE generic generators through the H5056 production stage.
foreach (var heatingId in new[] { "DIRECT_ELECTRIC", "GAS_CONDENSING_BOILER", "OIL_CONDENSING_BOILER", "AIR_WATER_HEAT_PUMP", "GROUNDWATER_HEAT_PUMP", "PELLET_BOILER" })
{
    var genericPackage = Solve<EawBuildingSystemsGoo>(new EawSystemPresetsComponent(), new GH_TestDataAccess()
        .WithInput(0, new object[] { officeZone }).WithInput(1, heatingId)
        .WithInput(2, "NONE").WithInput(3, "NATURAL"));
    var genericModel = Solve<EawModelGoo>(new EawProjectModelComponent(), new GH_TestDataAccess()
        .WithInput(0, location).WithInput(1, building).WithInput(2, genericPackage).WithInput(3, project));
    EnergyAssessmentWorker.ClearCache();
    var genericResult = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), new GH_TestDataAccess().WithInput(0, genericModel.Value).WithInput(1, true));
    var genericDiagnostics = genericResult.Value.Data?.Diagnostics ?? Array.Empty<EawDiagnosticEntry>();
    Check(!genericDiagnostics.Any(x => x.Code.Contains("H5056-PRE", StringComparison.Ordinal) || x.Code.Contains("H5056-POST", StringComparison.Ordinal)),
        $"Office generic H5056 execution {heatingId}", string.Join(" | ", genericDiagnostics.Where(x => x.Code.Contains("H5056", StringComparison.Ordinal)).Select(x => $"{x.Code}:{x.Message}")));
}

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
var airHp = Solve<EawHeatGeneratorGoo>(new EawSystemAdvancedHeatPumpComponent(), new GH_TestDataAccess()
    .WithInput(0, "OutdoorAir").WithInput(1, "Water35").WithInput(2, 8.0).WithInput(3, "From2005To2016").WithInput(4, "BivalentAlternative")
    .WithInput(5, -2.0).WithInput(6, hStorage).WithInput(7, true));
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
Check(chp.Value.Data?.SourceInputsClosed == false, "Hydrogen fuel-cell Table58 modulation remains fail-closed", chp.Value.Summary);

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

// Phase 6.8 regression: the source-backed mechanical-air-renewal preset with heat recovery
// must execute through Complete Calculation for a non-residential office model, not only author successfully.
EnergyAssessmentWorker.ClearCache();
var officeMechanicalDa = new GH_TestDataAccess().WithInput(0, model.Value).WithInput(1, true);
var officeMechanicalResult = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), officeMechanicalDa);
var officeMechanicalDiagnostics = officeMechanicalResult.Value.Data?.Diagnostics ?? Array.Empty<EawDiagnosticEntry>();
Check(!officeMechanicalDiagnostics.Any(x => x.Message.Contains("EAW-H5057-XSTD-015", StringComparison.Ordinal)),
    "Office mechanical ventilation quantity-specific H5057→H5056 eligibility",
    officeMechanicalResult.Value.Data is null ? officeMechanicalResult.Value.Summary : string.Join(" | ", officeMechanicalDiagnostics.Select(x => $"{x.Code}:{x.Message}")));
var officeCoolingScenario=officeMechanicalResult.Value.Data?.Scenarios.FirstOrDefault(x=>x.ScenarioId=="Real_SK");
var officeNativeComponents=officeCoolingScenario?.CarrierLedger
    .SelectMany(row=>row.NativeAuxiliaryComponents.Select(part=>(row,part))).ToArray()
    ?? Array.Empty<(EawCarrierLedgerRowData row,H5050NativeAuxiliaryComponent part)>();
Check(officeNativeComponents.Length>0,"Stage5D actual H505x native auxiliary component paths",
    $"components={officeNativeComponents.Length}");
Check(officeNativeComponents.All(x=>!string.IsNullOrWhiteSpace(x.part.SourceComponentPath)&&
    x.row.Values.Count==12&&!x.part.IsSingleDeviceVerified),
    "Stage5D native components preserve source and do not fabricate exclusive devices",
    $"components={officeNativeComponents.Length}");
foreach(var grouped in officeNativeComponents.GroupBy(x=>x.row.Path))
{
    var parent=grouped.First().row;
    Check(Enumerable.Range(0,12).All(month=>Math.Abs(parent.Values[month]-
        grouped.Sum(x=>x.part.MonthlyKilowattHours[month]))<1e-7*Math.Max(1,parent.Values[month])),
        "Stage5D native disaggregation closes every normative month: "+parent.Path,parent.SourceId);
}

Check(officeCoolingScenario?.Metrics.ContainsKey("SYS.COOLING.USEFUL")==true&&officeCoolingScenario.Metrics.ContainsKey("SYS.COOLING.FINAL"),
    "Cooling system-flow ledger exposes useful and final states", officeMechanicalResult.Value.Summary);
var coolingFlowDa=new GH_TestDataAccess().WithInput(0,officeMechanicalResult).WithInput(1,"Cooling System Flow").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(coolingFlowDa);
var coolingFlowNames=coolingFlowDa.Data.TryGetValue(1,out var coolingFlowRaw)&&coolingFlowRaw is System.Collections.IEnumerable coolingFlowEnumerable
    ? coolingFlowEnumerable.Cast<object?>().Select(x=>x?.ToString()??string.Empty).ToArray():Array.Empty<string>();
Check(coolingFlowNames.Contains("Useful cooling")&&coolingFlowNames.Contains("Final cooling energy"),
    "Cooling System Flow chart exposes the useful→final chain", string.Join(" | ",coolingFlowNames));
Check(coolingFlowDa.Data.TryGetValue(4,out var coolingFlowReportRaw) &&
      coolingFlowReportRaw?.ToString()?.Contains("Left bar:",StringComparison.Ordinal)==true &&
      coolingFlowReportRaw?.ToString()?.Contains("Endenergie",StringComparison.Ordinal)==true &&
      coolingFlowReportRaw?.ToString()?.Contains("residual",StringComparison.OrdinalIgnoreCase)!=true,
    "Cooling System Flow explains Need → generator conversion → Endenergie without user-facing residual noise",coolingFlowReportRaw?.ToString()??string.Empty);
var finalEnergyDa=new GH_TestDataAccess().WithInput(0,officeMechanicalResult).WithInput(1,"Energy Balance").WithInput(2,"Monthly").WithInput(3,"Real_SK").WithInput(4,"All").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(finalEnergyDa);
var finalEnergyNames=finalEnergyDa.Data.TryGetValue(1,out var finalEnergyRaw)&&finalEnergyRaw is System.Collections.IEnumerable finalEnergyEnumerable
    ? finalEnergyEnumerable.Cast<object?>().Select(x=>x?.ToString()??string.Empty).ToArray():Array.Empty<string>();
Check(finalEnergyNames.Contains("Cooling")&&finalEnergyNames.Contains("Cooling auxiliaries")&&finalEnergyNames.Contains("Cooling air transport") &&
      !finalEnergyNames.Any(x=>x.Contains("—",StringComparison.Ordinal) && x.StartsWith("Cooling",StringComparison.Ordinal)),
    "Final Energy Balance restores concise blue Cooling label and separates auxiliaries/air transport without dash-heavy names",string.Join(" | ",finalEnergyNames));
Check(finalEnergyDa.Data.TryGetValue(4,out var finalEnergyReportRaw)&&finalEnergyReportRaw?.ToString()?.Contains("Cooling-system reconciliation",StringComparison.Ordinal)==true,
    "Final Energy Balance reports H5058↔H5050 cooling reconciliation",finalEnergyReportRaw?.ToString()??string.Empty);

// All new components emit a non-placeholder typed object.
var objects = new EawContractValue[]
{
    heatingPreset.Value, rltPreset.Value, coolingPreset.Value, emission.Value, hDistribution.Value, hStorage.Value,
    dhw.Value, boiler.Value, groundwaterHp.Value, district.Value, electric.Value, bivalent.Value, detailedHeating.Value,
    advancedRlt.Value, cDistribution.Value, cGenerator.Value, detailedCooling.Value, solar.Value, pv.Value, battery.Value, chp.Value,
};
Check(objects.Length == 21 && objects.All(x => !x.IsPlaceholder), "All Phase 4.3 runtime objects", $"count={objects.Length}; placeholders={objects.Count(x => x.IsPlaceholder)}; placeholder summaries={string.Join(" | ", objects.Where(x => x.IsPlaceholder).Select(x => x.Summary))}");

// Phase 4.4 complete calculation, deterministic cache and result views.
var repositoryRootForCalculation = FindRepositoryRoot();
var calculationProject = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(repositoryRootForCalculation,
    "validation", "B8110_6_2_2025", "execution", "projects", "B8110_6_2_EFH_V2", "heating-3.json")));
calculationProject = calculationProject with { Location = calculationProject.Location with { CadastralCommunityNumber = 67612 } };
var calculationZone = calculationProject.UseZones.Single();
// HOTFIX15 compiled regression: exact local-normal orientation ownership must survive into
// PhysicalAnalysis. A curved BuildingCreator element can own several compass sectors; collapsing
// it to one representative azimuth is the failure that produced false WWR=100% on cylinders.
var exactOpaqueFixture = calculationProject.OpaqueElements.First(x => x.BoundaryType == BoundaryType.OutdoorAir);
var exactTransparentFixture = calculationProject.TransparentElements.First();
var exactOrientationFixture = new Dictionary<string, IReadOnlyDictionary<string, double>>(StringComparer.Ordinal)
{
    [exactOpaqueFixture.Id.Value] = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["N"] = exactOpaqueFixture.AreaSquareMetres * 0.5,
        ["S"] = exactOpaqueFixture.AreaSquareMetres * 0.5,
    },
    [exactTransparentFixture.Id.Value] = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["E"] = exactTransparentFixture.GrossAreaSquareMetres * 0.5,
        ["W"] = exactTransparentFixture.GrossAreaSquareMetres * 0.5,
    },
};
var calculationModel = new EawModel("Phase 6.7 PV calculation fixture", EawFingerprint.Of(new { calculationProject.ProjectId, preset = "EfhGasCombination70_55", pv = pv.Value.Data }), false)
{
    CoreProject = calculationProject,
    ClimateBasis = ClimateBasis.Reference,
    HeatingDhwDefinitions = new[] { new H5056HeatingDhwDefinition(calculationZone.Id, H5056HeatingDhwPreset.EfhGasCombination70_55, "Phase 4.4 calculation runtime fixture") },
    PhotovoltaicDefinitions = new[] { pv.Value.Data! },
    EnvelopeOrientationAreasM2ByElementId = exactOrientationFixture,
    AuthoringDiagnostics = Array.Empty<EawDiagnosticEntry>(),
};
Check(AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count == 8, "Phase 4.4 synchronous result component count", $"Expected 8, got {AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count}.");
Check(ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count + AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count + ResultPresentationComponentRuntime.ImplementedContractIds.Count + 1 == 46,
    "Functional component total", $"Expected 46/51 including Phase 4.6 clean preset/unpack surface and task-capable Complete Calculation.");

var validationDa = new GH_TestDataAccess().WithInput(0, calculationModel);
new EawCalculateValidateModelComponent().TestSolve(validationDa);
Check(validationDa.Data.TryGetValue(0, out var validRaw) && validRaw is bool, "Validate Model output", DescribeData(validationDa));
Check(validationDa.Data.TryGetValue(2, out var closureRaw) && closureRaw is EawSourceClosureGoo, "Source closure output", DescribeData(validationDa));

EnergyAssessmentWorker.ClearCache();
using (var cancelledSource = new CancellationTokenSource())
{
    cancelledSource.Cancel();
    var cancelledExecution = AustrianEnergyAssessmentCoordinator.ExecuteCompleteAsync(calculationModel, cancelledSource.Token).GetAwaiter().GetResult();
    Check(cancelledExecution.Status == IVANCALC.Eaw.Grasshopper.Enums.CalculationStatus.Cancelled, "Cooperative cancellation", cancelledExecution.Diagnostics.Summary);
}
EnergyAssessmentWorker.ClearCache();
var completeDa = new GH_TestDataAccess().WithInput(0, calculationModel).WithInput(1, true);
var result = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), completeDa);
Check(result.Value.Data is not null, "Calculation result payload", result.Value.Summary);
Check(result.Value.Data?.Scenarios.Count == 6, "Six-scenario result", $"count={result.Value.Data?.Scenarios.Count}; status={result.Value.Data?.Status}");
Check(result.Value.Data?.CalculationFingerprint.Length == 64, "Calculation fingerprint", result.Value.Data?.CalculationFingerprint ?? "null");
Check(result.Value.Data?.PhysicalAnalysis is { Zones.Count: > 0, OrientationBuckets.Count: 8 }, "Phase 6.3 physical analysis payload", $"zones={result.Value.Data?.PhysicalAnalysis?.Zones.Count}; directions={result.Value.Data?.PhysicalAnalysis?.OrientationBuckets.Count}");
var hotfix15Orientation = result.Value.Data?.PhysicalAnalysis?.OrientationBuckets.ToDictionary(x => x.Direction, StringComparer.Ordinal);
Check(hotfix15Orientation is not null
      && hotfix15Orientation["N"].OpaqueAreaSquareMetres + 1e-9 >= exactOpaqueFixture.AreaSquareMetres * 0.5
      && hotfix15Orientation["S"].OpaqueAreaSquareMetres + 1e-9 >= exactOpaqueFixture.AreaSquareMetres * 0.5,
    "HOTFIX15 exact curved opaque orientation split",
    hotfix15Orientation is null ? "no physical orientation buckets" : $"N={hotfix15Orientation["N"].OpaqueAreaSquareMetres:F6}; S={hotfix15Orientation["S"].OpaqueAreaSquareMetres:F6}; source={exactOpaqueFixture.AreaSquareMetres:F6}");
Check(hotfix15Orientation is not null
      && hotfix15Orientation["E"].TransparentAreaSquareMetres + 1e-9 >= exactTransparentFixture.GrossAreaSquareMetres * 0.5
      && hotfix15Orientation["W"].TransparentAreaSquareMetres + 1e-9 >= exactTransparentFixture.GrossAreaSquareMetres * 0.5,
    "HOTFIX15 exact curved window orientation split",
    hotfix15Orientation is null ? "no physical orientation buckets" : $"E={hotfix15Orientation["E"].TransparentAreaSquareMetres:F6}; W={hotfix15Orientation["W"].TransparentAreaSquareMetres:F6}; source={exactTransparentFixture.GrossAreaSquareMetres:F6}");
Check(completeDa.Data.TryGetValue(1, out var statusRaw) && statusRaw is string, "Calculation status output", DescribeData(completeDa));

var secondDa = new GH_TestDataAccess().WithInput(0, calculationModel).WithInput(1, true);
var second = Solve<EawResultGoo>(new EawCalculateCompleteComponent(), secondDa);
Check(second.Value.Data?.WasCacheHit == true, "Deterministic cache hit", second.Value.Summary);
Check(second.Value.Data?.CalculationFingerprint == result.Value.Data?.CalculationFingerprint, "Cache fingerprint identity", second.Value.Summary);

var resultChunk = new GH_Chunk();
Check(result.Write(resultChunk), "Result persistence write", result.IsValidWhyNot);
var resultRoundtrip = new EawResultGoo();
Check(resultRoundtrip.Read(resultChunk), "Result persistence read", resultRoundtrip.IsValidWhyNot);
Check(resultRoundtrip.Value.Data?.Scenarios.Count == 6 && resultRoundtrip.Value.Data?.CalculationFingerprint == result.Value.Data?.CalculationFingerprint,
    "Result persistence roundtrip", resultRoundtrip.Value.Summary);

var scenario = Solve<EawScenarioResultGoo>(new EawResultScenarioSelectorComponent(), new GH_TestDataAccess()
    .WithInput(0, result).WithInput(1, "Real_SK"));
Check(scenario.Value.Data?.ScenarioId == "Real_SK", "Scenario selector", scenario.Value.Summary);
Check(scenario.Value.Data?.Metrics.TryGetValue("PVGeneration", out var pvGenerationMetric) == true && pvGenerationMetric.Values.Sum() > 0.0,
    "Phase 6.7 end-to-end PV generation metric", scenario.Value.Summary);
Check(scenario.Value.Data?.Metrics.TryGetValue("GridElectricityImport", out var gridImportMetric) == true && gridImportMetric.Values.All(x => x >= 0.0),
    "Phase 6.7 end-to-end grid import metric", scenario.Value.Summary);
Check(scenario.Value.Data?.Metrics.ContainsKey("CO2eqTechnical") == true,
    "Phase 6.7 operational CO2 metric", scenario.Value.Summary);

var summaryDa = new GH_TestDataAccess().WithInput(0, scenario);
var summary = Solve<EawResultSummaryGoo>(new EawResultSummaryComponent(), summaryDa);
Check(summary.Value.Data is not null, "Summary payload", summary.Value.Summary);
Check(summaryDa.Data.ContainsKey(1) && summaryDa.Data.ContainsKey(15) && summaryDa.Data.ContainsKey(21), "Summary scalar outputs", DescribeData(summaryDa));
Check(summary.Value.Data?.PvGeneration > 0.0 && summary.Value.Data?.GridElectricityImport >= 0.0,
    "Phase 6.7 PV summary outputs", summary.Value.Summary);

var monthlyDa = new GH_TestDataAccess().WithInput(0, scenario).WithInput(1, "HWB");
var monthly = Solve<EawMonthlySeriesGoo>(new EawResultMonthlyComponent(), monthlyDa);
Check(monthly.Value.Data?.Values.Count == 12, "Monthly result length", monthly.Value.Summary);
Check(monthlyDa.Data.TryGetValue(2, out var annualRaw) && annualRaw is double, "Monthly annual output", DescribeData(monthlyDa));

var ledgerDa = new GH_TestDataAccess().WithInput(0, scenario);
var ledger = Solve<EawCarrierLedgerGoo>(new EawResultCarrierLedgerComponent(), ledgerDa);
Check(ledger.Value.Data is not null, "Carrier ledger payload", ledger.Value.Summary);
Check(ledger.Value.Data?.Rows.All(x => x.Values.Count == 12) == true, "Carrier ledger monthly vectors", ledger.Value.Summary);
Check(ledger.Value.Data?.Rows.Any(x => x.Use == H5050EnergyUse.SpaceHeating && x.Values.Sum() > 0.0) == true,
    "Carrier ledger service split — heating", ledger.Value.Summary);
Check(ledger.Value.Data?.Rows.Any(x => x.Use == H5050EnergyUse.DomesticHotWater && x.Values.Sum() > 0.0) == true,
    "Carrier ledger service split — DHW", ledger.Value.Summary);

var complianceDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Automatic");
var compliance = Solve<EawComplianceResultGoo>(new EawResultComplianceComponent(), complianceDa);
Check(compliance.Value.Data is not null, "Compliance payload", compliance.Value.Summary);

var comparisonDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, second).WithInput(2, "Real_SK").WithInput(3, "Summary");
var comparison = Solve<EawComparisonResultGoo>(new EawResultComparisonComponent(), comparisonDa);
Check(comparison.Value.Data?.AnnualDeltas.Values.All(x => Math.Abs(x) <= 1e-12) == true, "Self comparison zero deltas", comparison.Value.Summary);

var exportDirectory = Path.Combine(Path.GetTempPath(), "ivancalc-eaw-phase44-" + Guid.NewGuid().ToString("N"));
var exportDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "ZipEvidenceBundle").WithInput(2, exportDirectory)
    .WithInput(3, true).WithInput(4, true);
new EawResultExportComponent().TestSolve(exportDa);
var zipPath = Path.Combine(exportDirectory, "eaw-evidence-bundle.zip");
Check(File.Exists(zipPath), "Evidence ZIP export", zipPath);
if (File.Exists(zipPath))
{
    using var archive = ZipFile.OpenRead(zipPath);
    var expected = new[] { "result.json", "scenario-summary.csv", "monthly-metrics.csv", "carrier-ledger.csv", "compliance.csv", "manifest.json" };
    Check(expected.All(x => archive.GetEntry(x) is not null), "Evidence ZIP contents", string.Join(",", archive.Entries.Select(x => x.FullName)));
    Check(archive.GetEntry("visualization/manifest.json") is not null &&
        archive.GetEntry("visualization/monthly-thermal.csv") is not null &&
        archive.GetEntry("visualization/zones.csv") is not null &&
        archive.GetEntry("visualization/data-quality.json") is not null &&
        archive.GetEntry("visualization/signal-catalog.csv") is not null,
        "V3.0 additive visualization ZIP contract", string.Join(",", archive.Entries.Select(x => x.FullName)));
    using (var vmStream = archive.GetEntry("visualization/manifest.json")!.Open())
    using (var vm = JsonDocument.Parse(vmStream))
        Check(vm.RootElement.GetProperty("schema_version").GetInt32() == 1 &&
              vm.RootElement.GetProperty("extension_version").GetInt32() == 2,
              "V3.0 Streamlit V2 manifest compatibility", vm.RootElement.ToString());
}
// V3.0: test frozen-model provenance, backward-compatible opt-out and atomic failure.
var v3Da = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "ZipEvidenceBundle")
    .WithInput(2, exportDirectory).WithInput(3, true).WithInput(4, true)
    .WithInput(6, model).WithInput(7, "BUILDING_TEST").WithInput(8, "CASE_A").WithInput(9, true);
new EawResultExportComponent().TestSolve(v3Da);
Check(File.Exists(zipPath), "V3.0 provenance-checked ZIP", zipPath);
if (File.Exists(zipPath))
{
    using var archive = ZipFile.OpenRead(zipPath);
    Check(archive.GetEntry("visualization/opening-inventory.csv") is not null &&
          archive.GetEntry("visualization/surface-inventory.csv") is not null,
          "V3.0 geometry inventories", "missing geometry dataset");
}
// V3.3: EPW monthly uses a different Stage-H execution model than the
// original authoring EPB Model. The source fingerprint is explicitly signed
// off by Calculate, so export must not reject the original Model.
var exportV2 = new EawResultExportV2Component();
Check(exportV2.Params.Input[0].Name == "Result" && exportV2.Params.Input[1].Name == "Model"
    && exportV2.Params.Input[2].Name == "Format" && exportV2.Params.Input[5].Name == "Run",
    "V3.3 Model is the second port", string.Join(",", exportV2.Params.Input.Select(x => x.Name)));
Check(exportV2.ComponentGuid != new EawResultExportComponent().ComponentGuid,
    "V3.3 new GUID preserves legacy saved wire mapping", "two separate component GUIDs");
Check(new EawResultExportComponent().Exposure == GH_Exposure.hidden && exportV2.Exposure != GH_Exposure.hidden,
    "V3.3 legacy export hidden, new export visible", "preserve older .gh components");
var bridgeResult = new EawResultGoo(result.Value with
{
    Data = result.Value.Data! with
    {
        ModelFingerprint = "EXECUTION_MODEL_EPWMONTHLY_DERIVED",
        SourceModelFingerprint = model.Value.ValueFingerprint,
    }
});
var bridgedExportDa = new GH_TestDataAccess().WithInput(0, bridgeResult)
    .WithInput(1, model.Value).WithInput(2, "ZipEvidenceBundle")
    .WithInput(3, exportDirectory).WithInput(4, true).WithInput(5, true)
    .WithInput(7, "BUILDING_TEST").WithInput(8, "EPW_MONTHLY");
exportV2.TestSolve(bridgedExportDa);
Check(File.Exists(zipPath), "V3.3 EPW bridge Result ZIP created", zipPath);
if (File.Exists(zipPath))
{
    using var archive = ZipFile.OpenRead(zipPath);
    using var manifestStream = archive.GetEntry("visualization/manifest.json")!.Open();
    using var doc = JsonDocument.Parse(manifestStream);
    Check(doc.RootElement.GetProperty("model_fingerprint").GetString() == "EXECUTION_MODEL_EPWMONTHLY_DERIVED"
        && doc.RootElement.GetProperty("source_model_fingerprint").GetString() == model.Value.ValueFingerprint,
        "V3.3 separate execution/source model provenance", doc.RootElement.ToString());
}
var verifiedV33Zip = File.Exists(zipPath) ? File.ReadAllBytes(zipPath) : Array.Empty<byte>();
var wrongV33Model = model.Value with { ValueFingerprint = "UNRELATED_STALE_MODEL" };
var wrongV33ExportDa = new GH_TestDataAccess().WithInput(0, bridgeResult)
    .WithInput(1, wrongV33Model).WithInput(2, "ZipEvidenceBundle")
    .WithInput(3, exportDirectory).WithInput(4, true).WithInput(5, true);
exportV2.TestSolve(wrongV33ExportDa);
Check(verifiedV33Zip.SequenceEqual(File.ReadAllBytes(zipPath)),
    "V3.3 unrelated Model fails without overwriting old ZIP", "previous ZIP checksum retained");
Check(wrongV33ExportDa.Data.TryGetValue(1, out var v33DiagObj) && v33DiagObj is EawDiagnosticsGoo d33
    && d33.Value.Entries.Any(e => e.Message.Contains("V3_EXPORT_MODEL_MISMATCH", StringComparison.Ordinal)),
    "V3.3 wrong model explicitly diagnosed", "expected V3_EXPORT_MODEL_MISMATCH");
var originalArchive = File.Exists(zipPath) ? File.ReadAllBytes(zipPath) : Array.Empty<byte>();
var staleModel = model.Value with { ValueFingerprint = "WRONG_MODEL_FINGERPRINT" };
var mismatched = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "ZipEvidenceBundle")
    .WithInput(2, exportDirectory).WithInput(3, true).WithInput(4, true).WithInput(6, new EawModelGoo(staleModel));
new EawResultExportComponent().TestSolve(mismatched);
Check(originalArchive.SequenceEqual(File.ReadAllBytes(zipPath)), "V3.0 mismatched Model preserves previous ZIP", "Archive was changed after failed provenance check.");
var legacyOnly = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "ZipEvidenceBundle")
    .WithInput(2, exportDirectory).WithInput(3, true).WithInput(4, true).WithInput(9, false);
new EawResultExportComponent().TestSolve(legacyOnly);
if (File.Exists(zipPath))
{
    using var archive = ZipFile.OpenRead(zipPath);
    Check(archive.GetEntry("result.json") is not null && archive.GetEntry("visualization/manifest.json") is null,
        "V3.0 visualization opt-out preserves legacy ZIP", "Unexpected visualization entry after opt-out.");
}
try { if (Directory.Exists(exportDirectory)) Directory.Delete(exportDirectory, true); } catch { }

EawRhinoUnitContext.SetTestOverride(null);
if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 4.4 GRASSHOPPER CALCULATION/RESULT TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

var marker = new
{
    release = EawGrasshopperRuntimeInfo.Release,
    status = "PASS_COMPLETE_CALCULATION_RESULTS_RUNTIME",
    phase43Components = BuildingModelComponentRuntime.ImplementedContractIds.Count,
    phase44ResultComponents = AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count,
    taskCapableCalculationComponents = 1,
    functionalComponents = ConstructionComponentRuntime.ImplementedContractIds.Count + BuildingModelComponentRuntime.ImplementedContractIds.Count + AustrianEnergyAssessmentCoordinator.ImplementedContractIds.Count + 1,
    canonicalComponents = EawCanonicalComponentRegistry.ComponentTypes.Count,
    modelDefinitions = new { h5056 = model.Value.HeatingDhwDefinitions.Count, h5057 = model.Value.RltDefinitions.Count, h5058 = model.Value.CoolingDefinitions.Count },
    calculation = new { scenarios = result.Value.Data?.Scenarios.Count, complete = result.Value.Data?.IsComplete, status = result.Value.Data?.Status, cacheHit = second.Value.Data?.WasCacheHit },
    resultViews = new { summary = summary.Value.Data is not null, monthly = monthly.Value.Data?.Values.Count, ledgerRows = ledger.Value.Data?.Rows.Count, compliance = compliance.Value.Data is not null, comparison = comparison.Value.Data is not null },
    renewableRoutes = new { solarThermal = solar.Value.Data?.SourceInputsClosed, photovoltaic = pv.Value.Data?.SourceInputsClosed, battery = battery.Value.Data?.SourceInputsClosed, fuelCell = chp.Value.Data?.SourceInputsClosed },
    modelFingerprint = model.Value.ValueFingerprint,
    legacyComponents = 0,
    windowsRhinoRuntimeGate = "NOT_RUN_IN_LINUX_ENVIRONMENT",
};
var root = FindRepositoryRoot();
var output = Path.Combine(root, "artifacts", "phase4.4-complete-calculation-results-runtime");
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "FORMAL_PHASE4_4_COMPLETE_CALCULATION_RESULTS_PASS.json"), JsonSerializer.Serialize(marker, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine("PHASE 4.4 GRASSHOPPER CALCULATION/RESULT TESTS PASS");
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
