using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

var failures = new List<string>();
void Check(bool ok, string name, string detail="") { if (!ok) failures.Add(name + ": " + detail); }

// Physics Override is a separate optional payload and does not require changing the preset component.
var overrideDa = new GH_TestDataAccess()
    .WithInput(0, 0.22)
    .WithInput(5, "B03")
    .WithInput(6, 0.85)
    .WithInput(7, 0.42)
    .WithInput(8, 0.68)
    .WithInput(9, 0.73);
new PhysicsOverrideComponent().TestSolve(overrideDa);
Check(overrideDa.Data.TryGetValue(0, out var ovRaw) && ovRaw is BuildingPhysicsOverrides ov &&
      Math.Abs((ov.OutdoorWallU ?? 0)-0.22)<1e-12 && ov.GlazingTypeId == "B03" &&
      Math.Abs((ov.WindowU ?? 0)-0.85)<1e-12 && Math.Abs((ov.WindowG ?? 0)-0.42)<1e-12 &&
      Math.Abs((ov.WindowVisibleTransmittance ?? 0)-0.68)<1e-12 && Math.Abs((ov.EffectiveGlazingFraction ?? 0)-0.73)<1e-12,
      "Physics Override payload", ovRaw?.ToString() ?? "null");
Check(overrideDa.Data.TryGetValue(1, out var ovReport) &&
      ovReport?.ToString()?.Contains("glazing type: B03", StringComparison.Ordinal)==true &&
      ovReport?.ToString()?.Contains("g window: 0.42", StringComparison.Ordinal)==true,
      "Physics Override invariant report", ovReport?.ToString() ?? "null");

// Phase 7.1: Opaque Construction calculated by EN ISO 6946 can feed Physics Override directly.
var p71LayerDa = new GH_TestDataAccess()
    .WithInput(0, "Phase71 concrete")
    .WithInput(1, 0.20)
    .WithInput(2, 2.0)
    .WithInput(3, 2400.0)
    .WithInput(4, 1000.0);
new EawGeometryMaterialLayerComponent().TestSolve(p71LayerDa);
var p71Layer = (EawMaterialLayerGoo)p71LayerDa.Data[0]!;
var p71ConstructionDa = new GH_TestDataAccess()
    .WithInput(0, "Phase71 ISO6946 Wall")
    .WithInput(1, "Wall")
    .WithInput(2, new object[] { p71Layer });
new EawGeometryOpaqueConstructionComponent().TestSolve(p71ConstructionDa);
var p71Construction = (EawOpaqueConstructionGoo)p71ConstructionDa.Data[0]!;
Check(p71Construction.Value.Data?.EpbThermalPerformance?.StandardId == "EN_ISO_6946",
      "Phase7.1 Opaque Construction produces ISO6946 performance", p71Construction.Value.Summary);
var p71OverrideDa = new GH_TestDataAccess().WithInput(10, p71Construction);
new PhysicsOverrideComponent().TestSolve(p71OverrideDa);
Check(p71OverrideDa.Data.TryGetValue(0, out var p71OvRaw) && p71OvRaw is BuildingPhysicsOverrides p71Ov &&
      p71Ov.OutdoorWallU is null && p71Ov.OutdoorWallConstruction?.StandardId == "EN_ISO_6946" &&
      Math.Abs((p71Ov.OutdoorWallConstruction?.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin ?? 0.0) - 1.0/0.27) < 1e-12,
      "Physics Override accepts ISO6946 construction", p71OvRaw?.ToString() ?? "null");
Check(p71OverrideDa.Data.TryGetValue(1, out var p71OvReport) &&
      p71OvReport?.ToString()?.Contains("wall construction", StringComparison.OrdinalIgnoreCase)==true &&
      p71OvReport?.ToString()?.Contains("EN_ISO_6946", StringComparison.Ordinal)==true,
      "Physics Override ISO6946 report", p71OvReport?.ToString() ?? "null");

// Phase 7.2: simplified EN ISO 10077-1 Window Construction resolves selectable defaults and feeds Physics Override.
var p72WindowDa = new GH_TestDataAccess()
    .WithInput(1, "DOUBLE")
    .WithInput(2, "LE_010")
    .WithInput(3, 16.0)
    .WithInput(4, "ARGON")
    .WithInput(5, "PVC_3_CHAMBER")
    .WithInput(6, "WOOD_OR_PVC")
    .WithInput(7, "THERMALLY_IMPROVED")
    .WithInput(8, 30.0)
    .WithInput(9, "NONE")
    .WithInput(10, "AVERAGE")
    .WithInput(15, "B01")
    .WithInput(17, 0.70);
new EawGeometryWindowConstructionComponent().TestSolve(p72WindowDa);
var p72Window = (EawWindowConstructionGoo)p72WindowDa.Data[0]!;
Check(p72Window.Value.Data?.EpbThermalPerformance?.StandardId == "EN_ISO_10077_1" &&
      Math.Abs((p72Window.Value.Data?.EpbThermalPerformance?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? 0.0)-1.7)<1e-12 &&
      Math.Abs((p72Window.Value.Data?.EpbThermalPerformance?.GlazingThermalTransmittanceWattsPerSquareMetreKelvin ?? 0.0)-1.4)<1e-12 &&
      Math.Abs((p72Window.Value.Data?.EpbThermalPerformance?.FrameThermalTransmittanceWattsPerSquareMetreKelvin ?? 0.0)-2.0)<1e-12,
      "Phase7.2 Window Construction ISO10077 defaults", p72Window.Value.Summary);
var p72OverrideDa = new GH_TestDataAccess().WithInput(13, p72Window);
new PhysicsOverrideComponent().TestSolve(p72OverrideDa);
Check(p72OverrideDa.Data.TryGetValue(0, out var p72OvRaw) && p72OvRaw is BuildingPhysicsOverrides p72Ov &&
      p72Ov.WindowU is null && p72Ov.WindowConstruction?.StandardId == "EN_ISO_10077_1" &&
      Math.Abs((p72Ov.WindowConstruction?.ThermalTransmittanceWattsPerSquareMetreKelvin ?? 0.0)-1.7)<1e-12,
      "Physics Override accepts ISO10077 window construction", p72OvRaw?.ToString() ?? "null");
Check(p72OverrideDa.Data.TryGetValue(1, out var p72OvReport) &&
      p72OvReport?.ToString()?.Contains("window construction", StringComparison.OrdinalIgnoreCase)==true &&
      p72OvReport?.ToString()?.Contains("EN_ISO_10077_1", StringComparison.Ordinal)==true,
      "Physics Override ISO10077 report", p72OvReport?.ToString() ?? "null");

// Zone Use resolves the normative profile directly; the redundant Use Profile component is removed.
var useDa = new GH_TestDataAccess().WithInput(0, "OFFICE");
new EawProfileZoneUseComponent().TestSolve(useDa);
var useGoo = (EawZoneUseGoo)useDa.Data[0]!;
Check(useGoo.ToString().Contains("qiH=", StringComparison.Ordinal) && useGoo.ToString().Contains("qiC=", StringComparison.Ordinal),
      "Zone Use qiH/qiC summary", useGoo.ToString());

// System Presets must remain a typed object on an ineligible resource instead of collapsing to null.
var officeCore = new EawUseZone(new ZoneId("Z-OFFICE"), "Office", new UsageProfileId("OFFICE"), 100, 300,
    ConstructionMassClass.Medium, null, true, true, new ValueProvenance(EvidenceType.DesignValue, "test"));
var officeZone = new EawZone("Office", "z", false) { CoreZone = officeCore };
var presetBlockedDa = new GH_TestDataAccess()
    .WithInput(0, new[] { new EawZoneGoo(officeZone) })
    .WithInput(1, "HYDROGEN_FUEL_CELL")
    .WithInput(2, "NONE")
    .WithInput(3, "NATURAL");
new EawSystemPresetsComponent().TestSolve(presetBlockedDa);
Check(presetBlockedDa.Data.TryGetValue(0, out var blockedSystems) && blockedSystems is EawBuildingSystemsGoo,
      "System Presets non-null fail-closed output", blockedSystems?.ToString() ?? "null");
Check(presetBlockedDa.Data.TryGetValue(1, out var blockedDiag) && blockedDiag is EawDiagnosticsGoo dg &&
      dg.Value.Entries.Any(x => x.Code == "EAW-GH-PRESET-011"),
      "System Presets source-eligibility diagnostic", blockedDiag?.ToString() ?? "null");

var presetOkDa = new GH_TestDataAccess()
    .WithInput(0, new[] { new EawZoneGoo(officeZone) })
    .WithInput(1, "DISTRICT_HEATING")
    .WithInput(2, "NONE")
    .WithInput(3, "NATURAL");
new EawSystemPresetsComponent().TestSolve(presetOkDa);
Check(presetOkDa.Data.TryGetValue(0, out var okSystems) && okSystems is EawBuildingSystemsGoo osg && !osg.Value.IsPlaceholder && osg.Value.Heating.Count == 1,
      "System Presets NWG district heating", okSystems?.ToString() ?? "null");

Check(IVANCALC.Eaw.Normative.At2025.OibRl6_2025.OibEnvelopePresetCatalog.All.Count == 2 &&
      IVANCALC.Eaw.Normative.At2025.OibRl6_2025.OibEnvelopePresetCatalog.All.All(x => !x.Id.Contains("KLIMAAKTIV", StringComparison.OrdinalIgnoreCase)),
      "klimaaktiv is not an envelope U preset");
Check(presetOkDa.Data.TryGetValue(0, out var okSystems2) && okSystems2 is EawBuildingSystemsGoo naturalSystems &&
      naturalSystems.Value.Ventilation.All(v => v.CoreVentilation is null || !v.CoreVentilation.SummerBypassAvailable),
      "natural preset ventilation has no mechanical summer bypass");

// All construction authoring lives in one visible 03 Building Physics panel.
foreach (var id in new[] { "eaw.geometry.material-layer", "eaw.geometry.opaque-construction", "eaw.geometry.window-construction" })
{
    var c = EawContractRuntime.Component(id);
    Check(c.Subcategory == "03 Building Physics" && c.PanelId == "03", "Building Physics panel alignment " + id, c.Subcategory + "/" + c.PanelId);
}

// Task workflows replace Standard/Advanced. Phase 6.10/6.11 later simplified the quick AT graph:
// Scenario selection, Summary Indicators and compliance presentation are owned by Energy Charts.
var atDoc = new GH_Document();
var atDef = EawWorkflowBuilder.Resolve("AT2025_ENERGIEAUSWEIS");
Check(EawWorkflowBuilder.Create(atDef, atDoc, new System.Drawing.PointF(0,0)) == atDef.Nodes.Count, "AT2025 workflow count");
Check(!atDoc.Objects.OfType<EawResultScenarioSelectorComponent>().Any(), "AT2025 workflow omits standalone Scenario Selector");
Check(!atDoc.Objects.OfType<EawResultComplianceComponent>().Any(), "AT2025 workflow omits standalone Compliance");
Check(!atDoc.Objects.OfType<EawResultSummaryComponent>().Any(), "AT2025 workflow omits standalone Result Summary");
var atCharts = atDoc.Objects.OfType<EnergyChartsComponent>().SingleOrDefault();
Check(atCharts is not null && atCharts.Params.Input.Any(x=>x.Name=="Scenario") && atCharts.Params.Input.Single(x=>x.Name=="Result").Sources.Count==1,
      "AT2025 workflow routes result/scenario presentation through Energy Charts");
Check(!atDoc.Objects.OfType<EawProjectLocationComponent>().Any() && !atDoc.Objects.OfType<EawProjectModelComponent>().Any(), "AT2025 workflow excludes deprecated project components");
var atPv = atDoc.Objects.OfType<PhotovoltaicComponent>().SingleOrDefault();
var atManager = atDoc.Objects.OfType<ZoneManagerComponent>().SingleOrDefault();
Check(atPv is not null && atPv.Params.Input.Single(x=>x.Name=="PV Surfaces").Sources.SingleOrDefault()?.Name=="Roof", "AT2025 workflow routes Zones.Roof into PV");
Check(atManager is not null && atManager.Params.Input.Single(x=>x.Name=="Photovoltaic").Sources.SingleOrDefault()?.Name=="Photovoltaic", "AT2025 workflow routes PV into Zone Manager");
var systemsDoc = new GH_Document();
var systemsDef = EawWorkflowBuilder.Resolve("SYSTEMS_RENEWABLES");
var systemsCount = EawWorkflowBuilder.Create(systemsDef, systemsDoc, new System.Drawing.PointF(0,0));
Check(systemsCount == systemsDef.Nodes.Count, "Systems & Renewables workflow count", systemsCount.ToString());
Check(systemsDoc.Objects.OfType<ZoneManagerComponent>().Count()==1, "Systems workflow contains one canonical Zone Manager");
Check(!systemsDoc.Objects.OfType<SystemsComponent>().Any(), "Systems workflow uses Zone Manager Systems > Default instead of duplicate standalone Systems");
Check(systemsDoc.Objects.OfType<PhotovoltaicComponent>().Count()==1 && systemsDoc.Objects.OfType<SolarThermalComponent>().Count()==1, "Systems workflow contains connected renewables");
Check(!systemsDoc.Objects.OfType<PhysicsOverrideComponent>().Any(), "Systems workflow has no disconnected Physics Override shelf");

if (failures.Count > 0)
{
    Console.Error.WriteLine("PHASE 6.5 TESTS FAILED\n" + string.Join("\n", failures));
    return 1;
}
Console.WriteLine("PHASE 6.5 ZONE / PHYSICS / SYSTEM PRESET INTEGRATION REPAIR TESTS PASS");
Console.WriteLine("PhysicsOverride=PASS; qiH/qiC=PASS; preset fail-closed object=PASS; panel03=PASS; advanced workflow=PASS");
return 0;
