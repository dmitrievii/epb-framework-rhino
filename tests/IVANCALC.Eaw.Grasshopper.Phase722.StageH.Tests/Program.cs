using Grasshopper.Kernel;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Enums;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

var failures = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} | {name}{(detail.Length > 0 ? " | " + detail : "")}");
    if (!ok) failures.Add(name + (detail.Length > 0 ? ": " + detail : ""));
}

// A Grasshopper Panel must never attempt to render thousands of per-element diagnostics.
// The typed diagnostic payload must nevertheless retain every entry for audits/exports.
var panelDiagnostics = EawDiagnosticsFactory.Build("Large fixture", Enumerable.Range(0, 4000)
    .Select(i => i == 0 ? EawDiagnosticsFactory.Error("PANEL-ERROR", "Critical diagnostic")
        : i == 1 ? EawDiagnosticsFactory.Warning("PANEL-WARN", "Important warning")
        : EawDiagnosticsFactory.Info("PANEL-INFO", $"Element {i} trace")));
var panelGoo = new EawDiagnosticsGoo(panelDiagnostics);
var panelText = panelGoo.ToString();
Check(panelDiagnostics.Entries.Count == 4000, "Full typed diagnostics remain lossless");
Check(panelText.Length < 14000 && panelText.Contains("PANEL-ERROR", StringComparison.Ordinal)
    && panelText.Contains("PANEL-WARN", StringComparison.Ordinal)
    && panelText.Contains("omitted from Panel preview", StringComparison.Ordinal),
    "Panel diagnostics preview is bounded and prioritizes errors/warnings", $"previewChars={panelText.Length}");

var source = new EpbSourceReference("STAGE_H_FIXTURE", "1", EvidenceStatus: EpbSourceEvidenceStatus.ValidationFixture, Note: "Stage-H hourly-to-AT-monthly bridge regression fixture");
var buildingModel = BuildModel();
var construction = BuildConstruction(buildingModel, source);
var climate = BuildFullYearClimate(source);

var repo = new At2025ClimateDataRepository();
var profile = new At2025UsageProfileService(repo).Resolve(new UsageProfileId("OFFICE"));
if (!EawHourlyOperatingProfileResolver.TryResolveDefault(profile.Id.Value, out var operating, out var operatingSource)) throw new InvalidOperationException("No hourly operating-profile bridge for OFFICE fixture.");
var use = new EawUseContextDefinition(profile.Id.Value, profile.HeatingSetpointCelsius, profile.CoolingSetpointCelsius, "STAGE_H_TEST", Array.Empty<string>(), operating, operatingSource) { Profile = profile };

var selections = new EawSystemsSelectionSet(
    new("Heating", EawSubsystemAuthoringMode.PresetReference, "GAS_CONDENSING_BOILER", null, null, "TEST"),
    new("Cooling", EawSubsystemAuthoringMode.PresetReference, "AIR_COOLED_ROOM_COMPRESSION", null, null, "TEST"),
    new("Ventilation", EawSubsystemAuthoringMode.PresetReference, "MECHANICAL_AIR_RENEWAL", null, null, "TEST"),
    new("DHW", EawSubsystemAuthoringMode.PresetReference, "SHARED_HEATING_GENERATOR", null, null, "TEST"));
var defaults = new EawBuildingSystems("stage-h defaults", "stage-h-defaults", false) { TechnicalSystemSelections = selections };
var lighting = new EawLightingDefinitionTemplate(
    H5059LightingMethod.FastTrack,
    H5059LuminaireType.RasterPrismatic,
    H5059LampType.LedUnspecified,
    H5059OccupancyControl.ManualOnOff,
    H5059ConstantLightSystem.NonDimmable,
    false, 8.0, "STANDARD", null, null, "STAGE_H_LIGHTING");
var assignment = ZoneAssignmentRuntime.Resolve(buildingModel, use, defaults, lighting, Array.Empty<EawZoneOverride>());
Check(assignment.Ready, "Stage-G systems authoring resolves for bridge", string.Join(" | ", assignment.Diagnostics.Where(x => x.Severity == "Error").Select(x => x.Message)));
Check(assignment.Systems.Heating.Count == 1 && assignment.Systems.Cooling.Count == 1 && assignment.Systems.Ventilation.Count == 1 && assignment.Systems.Rlt.Count == 1 && assignment.Systems.Lighting.Count == 1,
    "typed Heating/Cooling/Ventilation/RLT/Lighting systems are present");
Check(assignment.Systems.Ventilation[0].AirTightness is not null && assignment.Systems.Ventilation[0].CoreVentilation is not null,
    "ventilation carries B8110 air-tightness and airflow definitions");

var autoLightingAssignment = ZoneAssignmentRuntime.Resolve(buildingModel, use, defaults, null, Array.Empty<EawZoneOverride>());
Check(autoLightingAssignment.Ready, "non-residential assignment remains ready without explicit Lighting", string.Join(" | ", autoLightingAssignment.Diagnostics.Where(x => x.Severity == "Error").Select(x => x.Message)));
Check(autoLightingAssignment.Systems.Lighting.Count == 1, "canonical Systems supplies automatic H5059 lighting for non-residential zone");

var modelDa = new GH_TestDataAccess()
    .WithInput(0, buildingModel)
    .WithInput(1, construction)
    .WithInput(2, climate)
    .WithInput(3, assignment.IndoorConditions.Cast<object>().ToArray())
    .WithInput(4, assignment.Systems);
new EpbModelComponent().TestSolve(modelDa);
Check(modelDa.Data.TryGetValue(0, out var modelRaw) && modelRaw is EawModelGoo, "EPB Model accepts typed systems");

// Hotfix25 migration regression: an already-updated canvas may still retain the historical visible
// order Building Model -> Constructions -> Climate while its fourth wire is the new Assignment Plan.
// This must migrate in-memory instead of surfacing the misleading BuildingModelSnapshot error.
var migratedOrderDa = new GH_TestDataAccess()
    .WithInput(0, buildingModel)
    .WithInput(1, construction)
    .WithInput(2, climate)
    .WithInput(3, assignment.Plan);
new EpbModelComponent().TestSolve(migratedOrderDa);
Check(migratedOrderDa.Data.TryGetValue(0, out var migratedRaw) && migratedRaw is EawModelGoo,
    "EPB Model migrates historical 4-wire order with Assignment Plan");
Check(migratedOrderDa.Data.TryGetValue(2, out var migratedDiagRaw) && migratedDiagRaw is EawDiagnosticsGoo migratedDiagnostics
      && migratedDiagnostics.Value.Entries.Any(x=>x.Code=="EAW-STAGEC-MODEL-MIGRATION-001"),
    "EPB Model reports explicit Hotfix25 wire-order migration diagnostic");
if (modelRaw is not EawModelGoo modelGoo)
{
    Console.Error.WriteLine("Cannot continue Stage-H test without EPB model.");
    return 1;
}
var model = modelGoo.Value;
Check(model.ResolvedEpbModel?.IsResolved == true, "generic hourly EPB Model is resolved", string.Join(" | ", model.ResolvedEpbModel?.Diagnostics ?? Array.Empty<string>()));
Check(model.Systems is not null, "typed EawBuildingSystems retained for downstream bridge");
// EPW carries typed authoring ownership, not a prematurely released monthly H505x model.
// Build a synthetic FINAL/early divergence using real provider definitions from this fixture,
// so the regression executes even when old Stage-D authoring has no canonical adapter.
{
    var baselineBridge = HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(model);
    Check(baselineBridge.IsReady && baselineBridge.AtSystemsModel is not null,
        "EPW baseline monthly bridge resolves for frozen owner regression");
    if (baselineBridge.AtSystemsModel is { } baselineMonthly)
    {
        var frozenAdapter = new EawCanonicalH505xNumericalAdapterResult(
            EawCanonicalH505xNumericalAdapterResult.CurrentSchemaVersion,
            baselineMonthly.HeatingDhwDefinitions.Take(0).ToArray(),
            baselineMonthly.RltDefinitions.Take(0).ToArray(),
            baselineMonthly.CoolingDefinitions.Take(0).ToArray(),
            Array.Empty<EawCanonicalH505xCapability>(), true, "FROZEN_EPW_REGRESSION")
        {
            FinalHeatingDhwDefinitions = baselineMonthly.HeatingDhwDefinitions,
            FinalRltDefinitions = baselineMonthly.RltDefinitions,
            FinalCoolingDefinitions = baselineMonthly.CoolingDefinitions,
            LightingDefinitions = baselineMonthly.LightingDefinitions.Take(0).ToArray(),
            FinalLightingDefinitions = baselineMonthly.LightingDefinitions,
            LightingProviderBound = baselineMonthly.LightingDefinitions.Count > 0,
            NumericalBindingStatus = "ZONE_MANAGER_STATIC_FINAL"
        };
        var frozenEpw = model with
        {
            CanonicalH505xNumericalAdapter = frozenAdapter,
            StaticPhysicalSystemSnapshot = null
        };
        var authoringAllowed = true;
        try { CanonicalH505xCalculateRuntime.AssertCalculatePayload(frozenEpw); }
        catch (InvalidOperationException) { authoringAllowed = false; }
        Check(authoringAllowed, "EPW ownership guard accepts authoring-only model with frozen H505x adapter");
        var rejectedEarlyRelease = false;
        try
        {
            CanonicalH505xCalculateRuntime.AssertCalculatePayload(frozenEpw with
            { HeatingDhwDefinitions = baselineMonthly.HeatingDhwDefinitions });
        }
        catch (InvalidOperationException) { rejectedEarlyRelease = true; }
        Check(rejectedEarlyRelease, "EPW ownership guard rejects premature H505x numerical release");
        var frozenBridge = HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(frozenEpw);
        Check(frozenBridge.IsReady && frozenBridge.AtSystemsModel is not null,
            "EPW bridge accepts frozen final definitions", string.Join("; ", frozenBridge.Diagnostics.Where(x => x.Severity == "Error").Select(x => x.Message)));
        if (frozenBridge.AtSystemsModel is { } bridged)
        {
            Check(EawFingerprint.Of(bridged.HeatingDhwDefinitions) == EawFingerprint.Of(baselineMonthly.HeatingDhwDefinitions),
                "EPW bridge transfers final H5056 definitions, not empty early snapshot");
            Check(EawFingerprint.Of(bridged.RltDefinitions) == EawFingerprint.Of(baselineMonthly.RltDefinitions),
                "EPW bridge transfers final H5057 definitions");
            Check(EawFingerprint.Of(bridged.CoolingDefinitions) == EawFingerprint.Of(baselineMonthly.CoolingDefinitions),
                "EPW bridge transfers final H5058 definitions");
            Check(EawFingerprint.Of(bridged.LightingDefinitions) == EawFingerprint.Of(baselineMonthly.LightingDefinitions),
                "EPW bridge transfers final H5059 lighting definitions");
            var monthlyFrozenAllowed = true;
            try { CanonicalH505xCalculateRuntime.AssertCalculatePayload(bridged); }
            catch (InvalidOperationException) { monthlyFrozenAllowed = false; }
            Check(monthlyFrozenAllowed, "bridged monthly model passes strict final H505x equality check");
            var tamperedMonthlyRejected = false;
            try
            {
                CanonicalH505xCalculateRuntime.AssertCalculatePayload(bridged with
                { HeatingDhwDefinitions = bridged.HeatingDhwDefinitions.Take(0).ToArray() });
            }
            catch (InvalidOperationException) { tamperedMonthlyRejected = true; }
            Check(tamperedMonthlyRejected, "bridged monthly model rejects modified H5056 payload");
        }
    }
}
var fullModelChoices=EawCalculateCompleteComponent.AvailableCalculationModels(model);
Check(fullModelChoices.SequenceEqual(new[]{"MONTHLY","ISO52016","ISO13790"}),
    "HOURLY_EPW with canonical Systems exposes monthly plus both hourly calculation models", string.Join(",",fullModelChoices));

// Repair17 regression: an AT/B 8110 profile does not automatically own a clock-positioned
// 24 h schedule. Connecting EPW must still keep the legitimate MONTHLY bridge available and
// must not turn that absence into an EPB Model error. Hourly ISO models stay hidden until an
// explicit/bridged EpbOccupancyOperatingProfile exists. HOTEL is the Zone Manager default and
// intentionally has no Annex-C bridge in EawHourlyOperatingProfileResolver.
{
    var hotelUse=IndoorConditionsProviders.Resolve("AT2025","HOTEL",null,out _,out _);
    Check(hotelUse.Profile is not null && hotelUse.OperatingProfile is null,
        "AT HOTEL retains source profile without invented 24 h schedule");
    var hotelAssignment=ZoneAssignmentRuntime.Resolve(buildingModel,hotelUse,defaults,null,Array.Empty<EawZoneOverride>());
    Check(hotelAssignment.Ready,"AT HOTEL assignment remains calculation-ready before route selection",
        string.Join(" | ",hotelAssignment.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>x.Message)));
    var hotelDa=new GH_TestDataAccess()
        .WithInput(0,climate)
        .WithInput(1,buildingModel)
        .WithInput(2,construction)
        .WithInput(3,hotelAssignment.Plan);
    new EpbModelComponent().TestSolve(hotelDa);
    Check(hotelDa.Data.TryGetValue(0,out var hotelRaw) && hotelRaw is EawModelGoo,
        "EPB Model accepts HOURLY_EPW + AT HOTEL without an hourly schedule");
    Check(hotelDa.Data.TryGetValue(2,out var hotelDiagRaw) && hotelDiagRaw is EawDiagnosticsGoo hotelDiagnostics && !hotelDiagnostics.Value.HasErrors,
        "HOURLY_EPW + AT HOTEL produces no EPB Model error",
        hotelDiagRaw is EawDiagnosticsGoo hd?hd.Value.Summary:"no diagnostics");
    if(hotelRaw is EawModelGoo hotelGoo)
    {
        Check(hotelGoo.Value.ResolvedEpbModel?.MonthlyAtBridgeReady==true && hotelGoo.Value.ResolvedEpbModel?.IsResolved==false,
            "AT HOTEL model is MONTHLY-ready while hourly resolution remains pending");
        var hotelChoices=EawCalculateCompleteComponent.AvailableCalculationModels(hotelGoo.Value);
        Check(hotelChoices.SequenceEqual(new[]{"MONTHLY"}),
            "HOURLY_EPW + AT HOTEL exposes MONTHLY only; hourly solvers remain fail-closed",string.Join(",",hotelChoices));
    }
    Check(hotelDa.Data.TryGetValue(1,out var hotelStatus) && hotelStatus?.ToString()?.Contains("MONTHLY Ready",StringComparison.Ordinal)==true,
        "EPB Model status distinguishes MONTHLY readiness from hourly profile availability",hotelStatus?.ToString()??"missing");
}
// Repair18 regression: a SIA use-profile ventilation requirement is requirement evidence, not
// automatically actual airflow. The explicit NATURAL system preset is the owner that converts it
// into zone airflow. This must keep the EPW->MONTHLY route calculation-ready without inventing a fan.
{
    var siaUse=IndoorConditionsProviders.Resolve("SIA2024","SIA2024:3.01","Standard",out _,out _);
    var naturalSelections=new EawSystemsSelectionSet(
        new("Heating",EawSubsystemAuthoringMode.PresetReference,"GAS_CONDENSING_BOILER",null,null,"REPAIR18"),
        new("Cooling",EawSubsystemAuthoringMode.PresetReference,"AIR_COOLED_ROOM_COMPRESSION",null,null,"REPAIR18"),
        new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"NATURAL",null,null,"REPAIR18"),
        new("DHW",EawSubsystemAuthoringMode.PresetReference,"SHARED_HEATING_GENERATOR",null,null,"REPAIR18"));
    var naturalDefaults=new EawBuildingSystems("repair18 natural defaults","repair18-natural",false){TechnicalSystemSelections=naturalSelections};
    var siaNaturalAssignment=ZoneAssignmentRuntime.Resolve(buildingModel,siaUse,naturalDefaults,null,Array.Empty<EawZoneOverride>());
    Check(siaNaturalAssignment.Ready,"SIA + explicit NATURAL ventilation assignment resolves",
        string.Join(" | ",siaNaturalAssignment.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>x.Message)));
    var siaNaturalDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,buildingModel).WithInput(2,construction).WithInput(3,siaNaturalAssignment.Plan);
    new EpbModelComponent().TestSolve(siaNaturalDa);
    Check(siaNaturalDa.Data.TryGetValue(0,out var siaNaturalRaw)&&siaNaturalRaw is EawModelGoo,"EPB Model accepts HOURLY_EPW + SIA + NATURAL airflow owner");
    if(siaNaturalRaw is EawModelGoo siaNaturalGoo)
    {
        Check(siaNaturalGoo.Value.ResolvedEpbModel?.SystemOwnership.ByZoneId.Values.All(x=>x.Diagnostics.Any(d=>d.StartsWith("NATURAL_REQUIREMENT_AIRFLOW_OWNER:",StringComparison.Ordinal)))==true,
            "explicit NATURAL preset records use-profile requirement airflow ownership");
        var siaMonthlyDa=new GH_TestDataAccess().WithInput(0,siaNaturalGoo).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(siaMonthlyDa);
        Check(siaMonthlyDa.Data.TryGetValue(0,out var siaMonthlyRaw)&&siaMonthlyRaw is EawResultGoo siaMonthlyResult&&siaMonthlyResult.Value.Data is not null,
            "EPW + SIA + NATURAL executes monthly aggregation without missing-airflow-owner failure");
        Check(!(siaMonthlyDa.Data.TryGetValue(2,out var siaCalcDiagRaw)&&siaCalcDiagRaw is EawDiagnosticsGoo siaCalcDiag&&siaCalcDiag.Value.Entries.Any(x=>x.Code=="EAW-STAGEC-CALC-FAIL")),
            "SIA NATURAL monthly calculation emits no EAW-STAGEC-CALC-FAIL");
    }
}

// The same cache-boundary rule applies to the country-neutral hourly model.
{
    var smallWindowModel=BuildWindowSensitivityModel(2.0);
    var largeWindowModel=BuildWindowSensitivityModel(12.0);
    var smallConstruction=BuildWindowSensitivityConstruction(smallWindowModel,source);
    var largeConstruction=BuildWindowSensitivityConstruction(largeWindowModel,source);
    var smallAssignment=ZoneAssignmentRuntime.Resolve(smallWindowModel,use,defaults,lighting,Array.Empty<EawZoneOverride>());
    var largeAssignment=ZoneAssignmentRuntime.Resolve(largeWindowModel,use,defaults,lighting,Array.Empty<EawZoneOverride>());
    EawModel BuildHourlyModel(BuildingModelSnapshot bm,EawConstructionAssignment ca,ZoneAssignmentRuntime.Resolution za)
    {
        var da=new GH_TestDataAccess().WithInput(0,bm).WithInput(1,ca).WithInput(2,climate).WithInput(3,za.IndoorConditions.Cast<object>().ToArray()).WithInput(4,za.Systems);
        new EpbModelComponent().TestSolve(da);
        if(!da.Data.TryGetValue(0,out var raw)||raw is not EawModelGoo goo)throw new InvalidOperationException("Window sensitivity hourly model materialization failed.");
        return goo.Value;
    }
    var smallHourly=BuildHourlyModel(smallWindowModel,smallConstruction,smallAssignment);
    var largeHourly=BuildHourlyModel(largeWindowModel,largeConstruction,largeAssignment);
    Check(!string.Equals(smallHourly.ValueFingerprint,largeHourly.ValueFingerprint,StringComparison.Ordinal),
        "HOURLY_EPW EPB Model fingerprint changes when only opening area changes",$"small={smallHourly.ValueFingerprint[..16]}; large={largeHourly.ValueFingerprint[..16]}");
}
if(model.ResolvedEpbModel is not null)
{
    var noHourlyUses=model.ResolvedEpbModel.UseByZoneId.ToDictionary(x=>x.Key,x=>x.Value with { OperatingProfile=null, OperatingProfileSource=null },StringComparer.Ordinal);
    var noHourlyResolved=model.ResolvedEpbModel with { UseByZoneId=noHourlyUses, OperatingContextByZoneId=new Dictionary<string,EawResolvedZoneOperatingContext>(StringComparer.Ordinal) };
    var noHourlyModel=model with { ResolvedEpbModel=noHourlyResolved };
    var noHourlyChoices=EawCalculateCompleteComponent.AvailableCalculationModels(noHourlyModel);
    Check(noHourlyChoices.SequenceEqual(new[]{"MONTHLY"}),
        "HOURLY_EPW without hourly operating profiles retains MONTHLY but hides ISO52016/ISO13790", string.Join(",",noHourlyChoices));
}
var monthlyTraceRoot=Path.Combine(Path.GetTempPath(),"IVANCALC_Eaw","alpha40-stageh-monthly",Guid.NewGuid().ToString("N"));
var monthlyTraceSettings=new EawHourlyTraceSettings
{
    Mode=EawHourlyTraceMode.FullValidation,StorageMode=EawHourlyTraceStorageMode.Memory,OutputDirectory=monthlyTraceRoot
};
var monthlyEpwDa=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(6,monthlyTraceSettings);
new EawCalculateCompleteComponent().TestSolve(monthlyEpwDa);
Check(monthlyEpwDa.Data.TryGetValue(0,out var monthlyEpwRaw) && monthlyEpwRaw is EawResultGoo monthlyEpwGoo && monthlyEpwGoo.Value.Data is not null,
    "MONTHLY calculation executes directly from HOURLY_EPW without a Solar Irradiation component");

// EPW/AT Construction Rose regression: changing the climate carrier must not erase
// BuildingCreator's exact directional opaque/window area. The legacy Stage-H model
// kept only mean azimuth and dropped both the sector map and semantic wall class.
{
    var roseGeometry = BuildWindowSensitivityModel(12.0);
    roseGeometry.Boundaries.Single().NetOpaqueAreaByOrientationM2 =
        new Dictionary<OrientationSector,double>{{OrientationSector.S,20.0},{OrientationSector.SW,28.0}};
    roseGeometry.Openings.Single().AreaByOrientationM2 =
        new Dictionary<OrientationSector,double>{{OrientationSector.SE,5.0},{OrientationSector.W,7.0}};
    var roseConstruction = BuildWindowSensitivityConstruction(roseGeometry,source);
    var roseAssignment = ZoneAssignmentRuntime.Resolve(roseGeometry,use,defaults,lighting,Array.Empty<EawZoneOverride>());
    var roseDa = new GH_TestDataAccess().WithInput(0,roseGeometry).WithInput(1,roseConstruction)
        .WithInput(2,climate).WithInput(3,roseAssignment.IndoorConditions.Cast<object>().ToArray()).WithInput(4,roseAssignment.Systems);
    new EpbModelComponent().TestSolve(roseDa);
    Check(roseDa.Data.TryGetValue(0,out var roseRaw) && roseRaw is EawModelGoo,
        "EPW rose fixture resolves with exact per-sector geometry");
    if(roseRaw is EawModelGoo roseGoo)
    {
        var bridgeRose = HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(roseGoo.Value);
        var bridgeModel = bridgeRose.AtSystemsModel;
        Check(bridgeRose.IsReady && bridgeModel is not null, "EPW monthly bridge retains geometry for rose");
        if(bridgeModel is not null)
        {
            var exact = bridgeModel.EnvelopeOrientationAreasM2ByElementId;
            Check(exact.TryGetValue("EXT-S",out var os) &&
                  Math.Abs(os["S"]-20.0)<1e-9 && Math.Abs(os["SW"]-28.0)<1e-9,
                "EPW bridge preserves curved opaque S/SW area rather than mean azimuth");
            Check(exact.TryGetValue("O1",out var ws) &&
                  Math.Abs(ws["SE"]-5.0)<1e-9 && Math.Abs(ws["W"]-7.0)<1e-9,
                "EPW bridge preserves transparent SE/W area rather than mean azimuth");
            Check(bridgeModel.OpaqueSurfaceClasses.TryGetValue("EXT-S",out var sc)&&sc=="Wall",
                "EPW bridge retains actual opaque wall semantic classification");
            var calcRose = AustrianEnergyAssessmentCoordinator.ExecuteComplete(bridgeModel);
            var physical = calcRose.Result.Data?.PhysicalAnalysis;
            Check(physical?.OrientationBuckets is {Count:8} &&
                Math.Abs(physical.OrientationBuckets.Single(x=>x.Direction=="S").OpaqueAreaSquareMetres-20.0)<1e-8 &&
                Math.Abs(physical.OrientationBuckets.Single(x=>x.Direction=="SW").OpaqueAreaSquareMetres-28.0)<1e-8 &&
                Math.Abs(physical.OrientationBuckets.Single(x=>x.Direction=="SE").TransparentAreaSquareMetres-5.0)<1e-8 &&
                Math.Abs(physical.OrientationBuckets.Single(x=>x.Direction=="W").TransparentAreaSquareMetres-7.0)<1e-8,
                "EPW calculated Construction Rose has exact opaque/window sector values");
        }
    }
}

// Repair6 regression: external per-surface raytracing is a valid source for the AT MONTHLY bridge.
// The external field is keyed by SurfaceElementId while the monthly core uses OpeningId/BoundaryId;
// the bridge must preserve that identity mapping and aggregate physical opaque sub-surfaces by area.
var solarClimate=BuildSolarFullYearClimate(source);
var rayModelSnapshot=BuildWindowSensitivityModel(12.0);
var rayBaseConstruction=BuildWindowSensitivityConstruction(rayModelSnapshot,source);
var rayConstruction=rayBaseConstruction with
{
    WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
    {
        ["O1"]=new EawWindowEnvelopeOverride("O1",FixedShadingFactorHeating:1d,FixedShadingFactorCooling:1d,Source:"REPAIR6_EXTERNAL_FIXED_SHADING")
        {
            FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("OH-R6","Overhang",string.Empty,2.0,0.0,null,null,null,null,"REPAIR6")}
        }
    }
};
var rayAssignment=ZoneAssignmentRuntime.Resolve(rayModelSnapshot,use,defaults,lighting,Array.Empty<EawZoneOverride>());
var rayModelDa=new GH_TestDataAccess().WithInput(0,rayModelSnapshot).WithInput(1,rayConstruction).WithInput(2,solarClimate).WithInput(3,rayAssignment.IndoorConditions.Cast<object>().ToArray()).WithInput(4,rayAssignment.Systems);
new EpbModelComponent().TestSolve(rayModelDa);
Check(rayModelDa.Data.TryGetValue(0,out var rayModelRaw)&&rayModelRaw is EawModelGoo rayModelGoo&&rayModelGoo.Value.ResolvedEpbModel?.IsResolved==true,
    "Repair6 external-MONTHLY EPW model resolves");
if(rayModelRaw is EawModelGoo rayModel && rayModel.Value.ResolvedEpbModel is { } rayResolved)
{
    EawIncidentSolarField ExternalField(double scale,bool fixedShadingIncluded)
    {
        var values=solarClimate.Samples.Select(x=>x.GlobalHorizontalIrradianceWm2 is >0 ? scale : 0d).ToArray();
        var map=new Dictionary<string,EawIncidentSolarElementSeries>(StringComparer.Ordinal)
        {
            ["SE-OPAQUE"]=new("SE-OPAQUE",48.0,values),
            ["SE-WIN"]=new("SE-WIN",12.0,values),
        };
        return new EawIncidentSolarField(EawSolarIrradianceMethod.ExternalRaytracing,rayResolved.ModelId,"REPAIR6_GEOMETRY",
            EawExternalSolarIrradianceImporter.ClimateFingerprint(solarClimate),solarClimate.Samples.Count,1.0,map,fixedShadingIncluded,new[]{"REPAIR6_EXTERNAL_MONTHLY_FIXTURE"});
    }
    var lowField=ExternalField(80.0,true);
    var highField=ExternalField(500.0,true);
    var materialized=HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(rayModel.Value,highField);
    Check(materialized.IsReady&&materialized.Diagnostics.Any(x=>x.Code=="EAW-EXTERNAL-SOLAR-FIXED-SHADING-OWNERSHIP"),
        "external MONTHLY raytracing owns fixed shading and disables duplicate Fs application",
        string.Join(" | ",materialized.Diagnostics.Select(x=>x.Message)));
    EawCalculationResultData? RunMonthly(EawIncidentSolarField field)
    {
        var da=new GH_TestDataAccess().WithInput(0,rayModel).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(5,field);
        new EawCalculateCompleteComponent().TestSolve(da);
        return da.Data.TryGetValue(0,out var raw)&&raw is EawResultGoo goo?goo.Value.Data:null;
    }
    var lowExternal=RunMonthly(lowField);
    var highExternal=RunMonthly(highField);
    Check(lowExternal is not null&&highExternal is not null,
        "MONTHLY + EPW accepts external per-surface hourly raytracing without EAW-GH-CALC-SOLAR-UNSUPPORTED");
    if(lowExternal?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } lowZone && highExternal?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } highZone)
    {
        Check(highZone.SolarGainsCooling.Sum()>lowZone.SolarGainsCooling.Sum()+1e-6,
            "external MONTHLY incident field changes native monthly solar gains",
            $"solarC {lowZone.SolarGainsCooling.Sum():R} -> {highZone.SolarGainsCooling.Sum():R}");
    }
    else Check(false,"external MONTHLY calculation exposes physical-analysis zones");
}

// Repair6 regression: EPW + MONTHLY must retain the same three ordinary shading owners when no external
// raytracing field is connected: optical Solar Protection, Overhang and Side Fin.
EawCalculationResultData? RunBuiltInSolarMonthly(EawConstructionAssignment c)
{
    var daModel=new GH_TestDataAccess().WithInput(0,rayModelSnapshot).WithInput(1,c).WithInput(2,solarClimate).WithInput(3,rayAssignment.IndoorConditions.Cast<object>().ToArray()).WithInput(4,rayAssignment.Systems);
    new EpbModelComponent().TestSolve(daModel);
    if(!daModel.Data.TryGetValue(0,out var rawModel)||rawModel is not EawModelGoo goo)return null;
    var daCalc=new GH_TestDataAccess().WithInput(0,goo).WithInput(1,true).WithInput(2,"MONTHLY");
    new EawCalculateCompleteComponent().TestSolve(daCalc);
    return daCalc.Data.TryGetValue(0,out var raw)&&raw is EawResultGoo result?result.Value.Data:null;
}
var epwBaseMonthly=RunBuiltInSolarMonthly(rayBaseConstruction);
var epwProtectionConstruction=rayBaseConstruction with
{
    WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
    {
        ["O1"]=new EawWindowEnvelopeOverride("O1",ActivatedSolarEnergyTransmittance:0.20,SolarProtectionControl:"AUTOMATIC",SolarProtectionType:"CUSTOM",Source:"REPAIR6_EPW_MONTHLY_PROTECTION")
    }
};
var epwProtectionMonthly=RunBuiltInSolarMonthly(epwProtectionConstruction);
var epwOverhangMonthly=RunBuiltInSolarMonthly(rayConstruction);
var epwFinConstruction=rayBaseConstruction with
{
    WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
    {
        ["O1"]=new EawWindowEnvelopeOverride("O1",FixedShadingFactorHeating:1d,FixedShadingFactorCooling:1d,Source:"REPAIR6_EPW_MONTHLY_FIN")
        {
            FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-R6","SideFin","LEFT+RIGHT",2.0,0.0,0.5,0.5,null,null,"REPAIR6")}
        }
    }
};
var epwFinMonthly=RunBuiltInSolarMonthly(epwFinConstruction);
if(epwBaseMonthly?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } epwBaseZone &&
   epwProtectionMonthly?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } epwProtectionZone &&
   epwOverhangMonthly?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } epwOverhangZone &&
   epwFinMonthly?.PhysicalAnalysis?.Zones.SingleOrDefault() is { } epwFinZone)
{
    Check(epwProtectionZone.SolarGainsCooling.Sum()<epwBaseZone.SolarGainsCooling.Sum()-1e-6,
        "EPW + MONTHLY Solar Protection changes monthly solar gains",$"{epwBaseZone.SolarGainsCooling.Sum():R} -> {epwProtectionZone.SolarGainsCooling.Sum():R}");
    Check(epwOverhangZone.SolarGainsCooling.Sum()<epwBaseZone.SolarGainsCooling.Sum()-1e-6,
        "EPW + MONTHLY Overhang changes monthly solar gains",$"{epwBaseZone.SolarGainsCooling.Sum():R} -> {epwOverhangZone.SolarGainsCooling.Sum():R}");
    Check(epwFinZone.SolarGainsCooling.Sum()<epwBaseZone.SolarGainsCooling.Sum()-1e-6,
        "EPW + MONTHLY Side Fin changes monthly solar gains",$"{epwBaseZone.SolarGainsCooling.Sum():R} -> {epwFinZone.SolarGainsCooling.Sum():R}");
}
else Check(false,"EPW + MONTHLY shading regressions expose physical-analysis zones");

if(monthlyEpwRaw is EawResultGoo monthlyEpwResult && monthlyEpwResult.Value.Data is not null)
{
    if(monthlyEpwResult.Value.Data.Scenarios.Count==0) foreach(var d in monthlyEpwResult.Value.Data.Diagnostics) Console.WriteLine($"MONTHLY-EPW-DIAG | {d.Severity} | {d.Code} | {d.Message}");
    Check(monthlyEpwResult.Value.Data.Scenarios.Count>0,"MONTHLY + EPW reaches Austrian H505x/H5050 scenario graph",$"count={monthlyEpwResult.Value.Data.Scenarios.Count}");
    Check(!monthlyEpwResult.Value.Data.Diagnostics.Any(x=>x.Code=="EAW-GH-CALC-SOLAR-UNSUPPORTED"),"MONTHLY + EPW internal ISO52010 solar does not emit EAW-GH-CALC-SOLAR-UNSUPPORTED");
}
Check(monthlyEpwDa.Data.TryGetValue(3,out var monthlyTraceRaw) && monthlyTraceRaw is EawHourlyTraceHandle { TemporalBasis:EawValidationTraceTemporalBasis.Monthly } monthlyTrace,
    "native MONTHLY Calculate produces a monthly validation trace rather than rejecting trace instrumentation");
if(monthlyTraceRaw is EawHourlyTraceHandle nativeMonthlyTrace)
{
    Check(nativeMonthlyTrace.CalculationMethod=="AT2025_NATIVE_MONTHLY","native MONTHLY trace records calculation-method ownership",nativeMonthlyTrace.CalculationMethod);
    var needs=EawHourlyTraceReader.Read(nativeMonthlyTrace,new EawHourlyTraceQuery{Quantity="monthly.heating_need_kwh"}).Records;
    Check(needs.Count>=12 && needs.All(x=>!string.IsNullOrWhiteSpace(x.PeriodLabel)),"native MONTHLY trace exposes labelled calculation periods",$"records={needs.Count}");
    Check(nativeMonthlyTrace.AvailableQuantities.Any(x=>x.StartsWith("monthly_physics.",StringComparison.Ordinal)),
        "native MONTHLY trace retains physical decomposition from exact monthly result");
}

var execution = BuildingEnergyCalculationCoordinator.Execute(model);
if (execution.Status != CalculationStatus.Completed)
{
    foreach (var d in execution.Diagnostics.Entries)
        Console.WriteLine($"DIAG | {d.Severity} | {d.Code} | {d.Message}");
}
Check(execution.Status == CalculationStatus.Completed, "hourly Calculate completes with Stage-H bridge", execution.Status.ToString());
Check(execution.Result.Data is not null, "Calculate returns data");
if (execution.Result.Data is not null)
{
    var data = execution.Result.Data;
    Check(data.ThermalBalance?.Method == EpbThermalBalanceMethod.Hourly, "common result retains native ISO52016 hourly thermal balance");
    Check(data.ThermalBalance?.Zones.Count == 1 && data.ThermalBalance.Zones[0].Months.Count == 12, "hourly thermal result aggregates to 12 calendar months");
    Check(data.CalculationProfileId.Contains(HourlyAtMonthlyBridgeRuntime.ProfileId, StringComparison.Ordinal), "result profile declares Stage-H bridge", data.CalculationProfileId);
    Check(data.SourceClosure.Modules.Any(x => x.Module == "StageH-HourlyToATMonthlyBridge" && x.ClosureLevel == "TemporaryBridge"), "source closure records non-certifying temporary bridge");
    Check(!data.IsComplete && data.SourceClosure.Status == "OperationalTemporaryBridge", "bridge result cannot masquerade as complete certification", $"IsComplete={data.IsComplete}; closure={data.SourceClosure.Status}");
    Check(data.Scenarios.Count > 0, "downstream AT H505x/H5050 calculation produced scenario rows", $"count={data.Scenarios.Count}");
    Check(data.Scenarios.All(x => !x.AutomaticCompliance), "bridge disables automatic compliance verdicts");
    Check(data.NationalSourceProof is not null,
        "WP21 Stage B physical-to-original-H5050 proof attached to real Stage-C bridge");
    Check(data.NationalSourceProof is { WholeAcCertified:false, LightingCertified:false },
        "WP21 Stage B never overcertifies live lighting or full AC in temporary national bridge");
    Check(data.NationalSourceProof is { NationalCarrierMonthAxisValid:true } &&
        data.NationalSourceProof.OriginalH5050RealSiteAcKwh>=0,
        "WP21 Stage B reads valid original H5050 site AC months without certifying missing device sources");
}
Check(execution.Diagnostics.Entries.Any(x => x.Code == "EAW-STAGEH-BRIDGE-100"), "temporary bridge warning emitted");
Check(execution.Diagnostics.Entries.Any(x => x.Code == "EAW-STAGEH-BRIDGE-200"), "downstream H505x execution diagnostic emitted");
Check(execution.Diagnostics.Entries.Any(x => x.Code == "STAGEH/EAW-ORCH-DEMAND-OVERRIDE" || x.Code.Contains("DEMAND-OVERRIDE", StringComparison.Ordinal)), "orchestrator confirms monthly QH/QC override consumption");

// Hotfix8: legacy ISO 13790 simple-hourly thermal balance must use the same method-neutral monthly systems bridge
// instead of being rejected because the bridge was hard-coded to ISO 52016.
var legacyDa = new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"ISO13790");
new EawCalculateCompleteComponent().TestSolve(legacyDa);
Check(legacyDa.Data.TryGetValue(0,out var legacyRaw) && legacyRaw is EawResultGoo legacyGoo && legacyGoo.Value.Data is not null,
    "ISO13790 Calculate returns a common result through Stage-H systems bridge");
if(legacyRaw is EawResultGoo legacyResult && legacyResult.Value.Data is not null)
{
    var ld=legacyResult.Value.Data;
    Check(ld.ThermalBalance?.Method==EpbThermalBalanceMethod.Legacy5R1C,"ISO13790 common result retains Legacy5R1C thermal owner",ld.ThermalBalance?.Method.ToString()??"null");
    Check(ld.Scenarios.Count>0,"ISO13790 -> monthly systems bridge produces H505x scenario rows",$"count={ld.Scenarios.Count}");
    Check(ld.CalculationProfileId.Contains(HourlyAtMonthlyBridgeRuntime.LegacyProfileId,StringComparison.Ordinal),"ISO13790 result declares legacy method-neutral Stage-H profile",ld.CalculationProfileId);
    Check(!ld.Diagnostics.Any(x=>x.Message.Contains("expects an hourly ISO 52016",StringComparison.OrdinalIgnoreCase)),"ISO13790 no longer hits ISO52016-only Stage-H guard");
    EpbThermalBalanceZoneMetadata? legacyMeta=null;
    var legacyMetaOk=ld.ThermalBalance is { } lt && lt.ZoneMetadataByZoneId.TryGetValue("Z1",out legacyMeta) && Math.Abs(legacyMeta.FloorAreaSquareMetres-100d)<1e-9;
    Check(legacyMetaOk,"ISO13790 common thermal result retains resolved zone floor-area metadata for chart normalization",$"area={legacyMeta?.FloorAreaSquareMetres}");
    if(ld.ThermalBalance is { } legacyThermal)
    {
        var chartDa=new GH_TestDataAccess().WithInput(0,legacyThermal).WithInput(1,"Thermal Need").WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(5,true).WithInput(6,false);
        new EnergyChartsComponent().TestSolve(chartDa);
        Check(chartDa.Data.TryGetValue(2,out var normalizedSeries)&&normalizedSeries is not null,
            "ISO13790 Thermal Need chart normalizes without missing-floor-area exception");
    }
}

// The same canonical EPB Model must also accept the native Austrian monthly Climate context.
var atClimateDa = new GH_TestDataAccess().WithInput(0, "AT_NORMATIVE").WithInput(2, 67612).WithInput(3, 750.0);
new ClimateComponent().TestSolve(atClimateDa);
Check(atClimateDa.Data.TryGetValue(0, out var atClimateRaw) && atClimateRaw is EawClimateContextDefinition atClimate && atClimate.HasNormativeComparisonPair,
    "AT Climate retains mandatory Reference+Site pair");

// Repair18 regression: climate provider and use-profile provider are independent authoring choices.
// SIA + AT_NORMATIVE must no longer throw an AT/B8110 materialization exception. It remains
// deliberately fail-closed for calculation because neither B8110 AT use evidence nor hourly weather exists.
if(atClimateRaw is EawClimateContextDefinition repair18AtClimate)
{
    var siaAtUse=IndoorConditionsProviders.Resolve("SIA2024","SIA2024:3.01","Standard",out _,out _);
    var siaAtAssignment=ZoneAssignmentRuntime.Resolve(buildingModel,siaAtUse,defaults,null,Array.Empty<EawZoneOverride>());
    Check(siaAtAssignment.Ready,"SIA assignment is valid independently of AT climate route");
    var siaAtDa=new GH_TestDataAccess().WithInput(0,repair18AtClimate).WithInput(1,buildingModel).WithInput(2,construction).WithInput(3,siaAtAssignment.Plan);
    new EpbModelComponent().TestSolve(siaAtDa);
    Check(siaAtDa.Data.TryGetValue(0,out var siaAtRaw)&&siaAtRaw is EawModelGoo,"SIA + AT_NORMATIVE EPB Model no longer throws B8110-profile exception");
    if(siaAtRaw is EawModelGoo siaAtGoo)
    {
        Check(siaAtGoo.Value.AuthoringRoute=="AT_NORMATIVE_NONAT_PROFILE","SIA + AT_NORMATIVE retains explicit pending authoring route");
        Check(EawCalculateCompleteComponent.AvailableCalculationModels(siaAtGoo.Value).Count==0,"SIA + AT_NORMATIVE advertises no fabricated calculation route");
    }
    Check(siaAtDa.Data.TryGetValue(2,out var siaAtDiagRaw)&&siaAtDiagRaw is EawDiagnosticsGoo siaAtDiag&&!siaAtDiag.Value.HasErrors&&siaAtDiag.Value.Entries.Any(x=>x.Code=="EAW-STAGEC-AT-NONAT-110"),
        "SIA + AT_NORMATIVE reports route limitation as warning, not error");
}

// Hotfix25 Repair6: installed-system ownership is independent from the AT useful heating-need criterion.
// A zone may explicitly have Heating=NOT_INSTALLED and still participate in the B 8110 thermal balance.
if (atClimateRaw is EawClimateContextDefinition noHeatClimate)
{
    var noHeatSelections = new EawSystemsSelectionSet(
        new("Heating", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "TEST_NO_HEAT"),
        new("Cooling", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "TEST_NO_HEAT"),
        new("Ventilation", EawSubsystemAuthoringMode.PresetReference, "NATURAL", null, null, "TEST_NO_HEAT"),
        new("DHW", EawSubsystemAuthoringMode.NotInstalled, null, null, null, "TEST_NO_HEAT"));
    var noHeatDefaults = new EawBuildingSystems("no-heating defaults", "no-heating-defaults", false) { TechnicalSystemSelections = noHeatSelections };
    var noHeatAssignment = ZoneAssignmentRuntime.Resolve(buildingModel, use, noHeatDefaults, lighting, Array.Empty<EawZoneOverride>());
    Check(noHeatAssignment.Ready && noHeatAssignment.Systems.Heating.Count == 0,
        "Heating NOT_INSTALLED resolves without fabricating H5056",
        string.Join(" | ", noHeatAssignment.Diagnostics.Where(x => x.Severity == "Error").Select(x => x.Message)));
    Check(noHeatAssignment.Systems.ZoneSubsystemSelections.All(x => x.Heating?.IsExplicitNotInstalled == true),
        "Assignment Plan retains explicit per-zone Heating NOT_INSTALLED ownership");
    var noHeatModelDa = new GH_TestDataAccess()
        .WithInput(0, buildingModel)
        .WithInput(1, construction)
        .WithInput(2, noHeatClimate)
        .WithInput(3, noHeatAssignment.Plan);
    new EpbModelComponent().TestSolve(noHeatModelDa);
    Check(noHeatModelDa.Data.TryGetValue(0, out var noHeatRaw) && noHeatRaw is EawModelGoo,
        "AT EPB Model accepts Heating NOT_INSTALLED Assignment Plan");
    if (noHeatRaw is EawModelGoo noHeatModel)
    {
        var noHeatProjectZones = noHeatModel.Value.CoreProject?.UseZones ?? Array.Empty<EawUseZone>();
        Check(noHeatProjectZones.Count > 0 && noHeatProjectZones.All(x => x.IsHeated),
            "AT zone thermal conditioning remains active independently of installed heating");
        var noHeatValidation = AustrianEnergyAssessmentCoordinator.Validate(noHeatModel.Value);
        Check(!noHeatValidation.Diagnostics.Entries.Any(x => x.Code == "EAW-ZONE-008" && x.Severity == "Error"),
            "Validate Model no longer emits EAW-ZONE-008 for Heating NOT_INSTALLED",
            string.Join(" | ", noHeatValidation.Diagnostics.Entries.Where(x => x.Severity == "Error").Select(x => x.Code + ":" + x.Message)));
        Check(!noHeatValidation.Diagnostics.Entries.Any(x => x.Code == "EAW-GH-CALC-003" && x.Severity == "Error"),
            "Validate Model does not require H5056 when Heating is explicitly NOT_INSTALLED",
            string.Join(" | ", noHeatValidation.Diagnostics.Entries.Where(x => x.Severity == "Error").Select(x => x.Code + ":" + x.Message)));
        var noHeatRun = AustrianEnergyAssessmentCoordinator.ExecuteComplete(noHeatModel.Value);
        Check(noHeatRun.Status != CalculationStatus.Failed && noHeatRun.Result.Data?.Scenarios.Count > 0,
            "Calculate completes with useful heating need and no installed heating system",
            noHeatRun.Result.Summary + " | " + string.Join(" | ", noHeatRun.Diagnostics.Entries.Where(x => x.Severity == "Error").Select(x => x.Code + ":" + x.Message)));
    }
}

// Regression: changing window area on the same Building Model identity must invalidate the AT model/calculation fingerprint
// and must change both transparent transmission and thermal need. This specifically guards the native MONTHLY cache boundary.
if (atClimateRaw is EawClimateContextDefinition sensitivityClimate)
{
    EnergyAssessmentWorker.ClearCache();
    var smallWindowModel=BuildWindowSensitivityModel(2.0);
    var largeWindowModel=BuildWindowSensitivityModel(12.0);
    var smallConstruction=BuildWindowSensitivityConstruction(smallWindowModel,source);
    var largeConstruction=BuildWindowSensitivityConstruction(largeWindowModel,source);
    var smallAssignment=ZoneAssignmentRuntime.Resolve(smallWindowModel,use,defaults,lighting,Array.Empty<EawZoneOverride>());
    var largeAssignment=ZoneAssignmentRuntime.Resolve(largeWindowModel,use,defaults,lighting,Array.Empty<EawZoneOverride>());
    EawModel BuildAtModel(BuildingModelSnapshot bm,EawConstructionAssignment ca,ZoneAssignmentRuntime.Resolution za)
    {
        var da=new GH_TestDataAccess().WithInput(0,bm).WithInput(1,ca).WithInput(2,sensitivityClimate).WithInput(3,za.IndoorConditions.Cast<object>().ToArray()).WithInput(4,za.Systems);
        new EpbModelComponent().TestSolve(da);
        if(!da.Data.TryGetValue(0,out var raw)||raw is not EawModelGoo goo)throw new InvalidOperationException("Window sensitivity AT model materialization failed.");
        return goo.Value;
    }
    var smallAt=BuildAtModel(smallWindowModel,smallConstruction,smallAssignment);
    var largeAt=BuildAtModel(largeWindowModel,largeConstruction,largeAssignment);
    Check(smallAt.CoreProject?.TransparentElements.Single().GrossAreaSquareMetres==2.0 && largeAt.CoreProject?.TransparentElements.Single().GrossAreaSquareMetres==12.0,
        "AT materializer retains changed opening area",$"small={smallAt.CoreProject?.TransparentElements.Single().GrossAreaSquareMetres}; large={largeAt.CoreProject?.TransparentElements.Single().GrossAreaSquareMetres}");
    Check(!string.Equals(smallAt.ValueFingerprint,largeAt.ValueFingerprint,StringComparison.Ordinal),
        "AT EPB Model fingerprint changes when only opening area changes",$"small={smallAt.ValueFingerprint[..16]}; large={largeAt.ValueFingerprint[..16]}");
    var smallRun=AustrianEnergyAssessmentCoordinator.ExecuteComplete(smallAt);
    var largeRun=AustrianEnergyAssessmentCoordinator.ExecuteComplete(largeAt);
    Check(!largeRun.WasCacheHit,"changed opening area cannot reuse previous native MONTHLY cache entry");
    var sz=smallRun.Result.Data?.PhysicalAnalysis?.Zones.Single();
    var lz=largeRun.Result.Data?.PhysicalAnalysis?.Zones.Single();
    if(sz is not null && lz is not null)
    {
        var smallWindowTransmission=sz.TransparentTransmissionHeating.Sum();
        var largeWindowTransmission=lz.TransparentTransmissionHeating.Sum();
        var smallHeating=sz.HeatingDemand.Sum();
        var largeHeating=lz.HeatingDemand.Sum();
        var smallCooling=sz.CoolingDemand.Sum();
        var largeCooling=lz.CoolingDemand.Sum();
        Check(Math.Abs(smallWindowTransmission-largeWindowTransmission)>1e-6,
            "native MONTHLY transparent transmission changes with opening area",$"small={smallWindowTransmission:R}; large={largeWindowTransmission:R}");
        Check(Math.Abs(smallHeating-largeHeating)>1e-6,
            "native MONTHLY heating need changes with opening area",$"small={smallHeating:R}; large={largeHeating:R}");
        Check(Math.Abs(smallCooling-largeCooling)>1e-6,
            "native MONTHLY cooling need changes with opening area",$"small={smallCooling:R}; large={largeCooling:R}");
    }
    else Check(false,"native MONTHLY window sensitivity exposes physical-analysis zones");

    // Hotfix5 regression: a source-backed Solar Protection type must propagate gTot into the native
    // B8110 monthly chain and change both solar gains and cooling demand.
    Check(B8110PublicSolarProtectionCatalog.TryResolve("INTERNAL_TEXTILE_CLASS1_OR_FILM_TV_LE_3",
            largeConstruction.WindowConstruction!.SolarEnergyTransmittance,out var protectionPreset,out var protectionReason),
        "B8110 Solar Protection preset resolves for monthly sensitivity",protectionReason??string.Empty);
    var protectedConstruction=largeConstruction with
    {
        WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
        {
            ["O1"]=new EawWindowEnvelopeOverride("O1",ActivatedSolarEnergyTransmittance:protectionPreset.TotalSolarEnergyTransmittance,
                SolarProtectionControl:"AUTOMATIC",SolarProtectionType:protectionPreset.TypeId,Source:"HOTFIX5_B8110_SOLAR_PROTECTION")
        }
    };
    var protectedAt=BuildAtModel(largeWindowModel,protectedConstruction,largeAssignment);
    var protectedRun=AustrianEnergyAssessmentCoordinator.ExecuteComplete(protectedAt);
    var pz=protectedRun.Result.Data?.PhysicalAnalysis?.Zones.Single();
    if(lz is not null && pz is not null)
    {
        var baseSolar=lz.SolarGainsCooling.Sum();
        var protectedSolar=pz.SolarGainsCooling.Sum();
        var baseCooling=lz.CoolingDemand.Sum();
        var protectedCooling=pz.CoolingDemand.Sum();
        Check(protectedSolar<baseSolar-1e-6,
            "native MONTHLY Solar Protection reduces window/zone solar gains",$"solar {baseSolar:R} -> {protectedSolar:R}; gTot={protectionPreset.TotalSolarEnergyTransmittance:R}");
        Check(protectedCooling<baseCooling-1e-6,
            "native MONTHLY Solar Protection changes/reduces cooling need",$"cooling {baseCooling:R} -> {protectedCooling:R}");
    }
    else Check(false,"native MONTHLY Solar Protection sensitivity exposes physical-analysis zones");

    // Hotfix9 regression: physical fixed shading must survive the authoring/materialization boundary and alter
    // the native B8110 monthly solar chain. Use a deep overhang so the source >30° applicability gate is crossed.
    var opening=largeWindowModel.Openings.Single();
    var windowRef=EawWindowReference.From(largeWindowModel,opening);
    var fixedData=new EawFixedShadingData("HOTFIX9_PHYSICAL_OVERHANG",0,0,0,1,1)
    {
        PhysicalElements=new[]{new EawFixedShadingElementData("OH-HF9",EawFixedShadingElementKind.Overhang,string.Empty,2.0,0.0,null,null,null,null,"HF9","HOTFIX9")},
        NormativeFactorResolutionReady=false,
        FactorResolutionStatus="RESOLVE_PER_OPENING_B8110_TABLE12_14"
    };
    var fixedResolved=FixedShadingFactorResolver.Resolve(fixedData,windowRef);
    Check(fixedResolved.FixedShadingFactorHeating<0.999 || fixedResolved.FixedShadingFactorCooling<0.999,
        "physical overhang resolves a non-unity B8110 monthly factor",$"Fs,h={fixedResolved.FixedShadingFactorHeating:R}; Fs,c={fixedResolved.FixedShadingFactorCooling:R}");
    var shadedConstruction=largeConstruction with
    {
        WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
        {
            ["O1"]=new EawWindowEnvelopeOverride("O1",FixedShadingFactorHeating:1d,FixedShadingFactorCooling:1d,Source:"HOTFIX10_PHYSICAL_OVERHANG_STALE_CACHE")
            {
                FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("OH-HF10","Overhang",string.Empty,2.0,0.0,null,null,null,null,"HOTFIX10")}
            }
        }
    };
    var shadedAt=BuildAtModel(largeWindowModel,shadedConstruction,largeAssignment);
    var shadedRun=AustrianEnergyAssessmentCoordinator.ExecuteComplete(shadedAt);
    var fz=shadedRun.Result.Data?.PhysicalAnalysis?.Zones.Single();
    if(lz is not null && fz is not null)
    {
        Check(fz.SolarGainsHeating.Sum()<lz.SolarGainsHeating.Sum()-1e-6,
            "native MONTHLY fixed shading reduces heating-period solar gains",$"solarH {lz.SolarGainsHeating.Sum():R} -> {fz.SolarGainsHeating.Sum():R}");
        Check(Math.Abs(fz.HeatingDemand.Sum()-lz.HeatingDemand.Sum())>1e-6 || Math.Abs(fz.CoolingDemand.Sum()-lz.CoolingDemand.Sum())>1e-6,
            "native MONTHLY fixed shading changes thermal need",$"H {lz.HeatingDemand.Sum():R}->{fz.HeatingDemand.Sum():R}; C {lz.CoolingDemand.Sum():R}->{fz.CoolingDemand.Sum():R}");
    }
    else Check(false,"native MONTHLY fixed-shading sensitivity exposes physical-analysis zones");

    // Hotfix10: Side Fin follows the same current-geometry-over-stale-cache policy.
    var finData=new EawFixedShadingData("HOTFIX10_PHYSICAL_SIDE_FIN",0,0,0,1,1)
    {
        PhysicalElements=new[]{new EawFixedShadingElementData("FIN-HF10",EawFixedShadingElementKind.SideFin,"LEFT+RIGHT",2.0,0.0,0.5,0.5,null,null,"HF10","HOTFIX10")},
        NormativeFactorResolutionReady=false,
        FactorResolutionStatus="RESOLVE_PER_OPENING_B8110_TABLE12_14"
    };
    var finResolved=FixedShadingFactorResolver.Resolve(finData,windowRef);
    Check(finResolved.FixedShadingFactorHeating<0.999 || finResolved.FixedShadingFactorCooling<0.999,
        "physical Side Fin resolves a non-unity B8110 monthly factor",$"Fs,h={finResolved.FixedShadingFactorHeating:R}; Fs,c={finResolved.FixedShadingFactorCooling:R}");
    var finConstruction=largeConstruction with
    {
        WindowOverridesByOpeningId=new Dictionary<string,EawWindowEnvelopeOverride>(StringComparer.Ordinal)
        {
            ["O1"]=new EawWindowEnvelopeOverride("O1",FixedShadingFactorHeating:1d,FixedShadingFactorCooling:1d,Source:"HOTFIX10_PHYSICAL_SIDE_FIN_STALE_CACHE")
            {
                FixedShadingGeometry=new[]{new EawWindowFixedShadingGeometry("FIN-HF10","SideFin","LEFT+RIGHT",2.0,0.0,0.5,0.5,null,null,"HOTFIX10")}
            }
        }
    };
    var finRun=AustrianEnergyAssessmentCoordinator.ExecuteComplete(BuildAtModel(largeWindowModel,finConstruction,largeAssignment));
    var finZone=finRun.Result.Data?.PhysicalAnalysis?.Zones.Single();
    if(lz is not null && finZone is not null)
        Check(Math.Abs(finZone.HeatingDemand.Sum()-lz.HeatingDemand.Sum())>1e-6 || Math.Abs(finZone.CoolingDemand.Sum()-lz.CoolingDemand.Sum())>1e-6,
            "native MONTHLY Side Fin changes thermal need even when stale cached Fs=1/1 exists",$"H {lz.HeatingDemand.Sum():R}->{finZone.HeatingDemand.Sum():R}; C {lz.CoolingDemand.Sum():R}->{finZone.CoolingDemand.Sum():R}");
    else Check(false,"native MONTHLY Side Fin sensitivity exposes physical-analysis zones");
}
var atModelDa = new GH_TestDataAccess()
    .WithInput(0, buildingModel)
    .WithInput(1, construction)
    .WithInput(2, atClimateRaw!)
    .WithInput(3, assignment.IndoorConditions.Cast<object>().ToArray())
    .WithInput(4, assignment.Systems);
new EpbModelComponent().TestSolve(atModelDa);
Check(atModelDa.Data.TryGetValue(0, out var atModelRaw) && atModelRaw is EawModelGoo, "EPB Model accepts AT_NORMATIVE Climate");
var autoAtModelDa = new GH_TestDataAccess()
    .WithInput(0, buildingModel)
    .WithInput(1, construction)
    .WithInput(2, atClimateRaw!)
    .WithInput(3, autoLightingAssignment.IndoorConditions.Cast<object>().ToArray())
    .WithInput(4, autoLightingAssignment.Systems);
new EpbModelComponent().TestSolve(autoAtModelDa);
Check(autoAtModelDa.Data.TryGetValue(0, out var autoAtModelRaw) && autoAtModelRaw is EawModelGoo, "AT EPB Model accepts non-residential Systems without explicit Lighting input");
if(autoAtModelRaw is EawModelGoo autoAtModelGoo)
{
    var autoValidation=AustrianEnergyAssessmentCoordinator.Validate(autoAtModelGoo.Value);
    Check(!autoValidation.Diagnostics.Entries.Any(x=>x.Code=="EAW-GH-CALC-005"), "Validate Model no longer emits EAW-GH-CALC-005 for non-residential default Systems");
    var autoCalcDa=new GH_TestDataAccess().WithInput(0,autoAtModelGoo).WithInput(1,true);
    new EawCalculateCompleteComponent().TestSolve(autoCalcDa);
    Check(autoCalcDa.Data.TryGetValue(0,out var autoCalcRaw)&&autoCalcRaw is EawResultGoo,"Calculate completes non-residential AT route with automatic H5059 lighting");
}

if (atModelRaw is EawModelGoo atModelGoo)
{
    var atModel = atModelGoo.Value;
    Check(atModel.AuthoringRoute == "AT_NORMATIVE" && atModel.ClimateContext?.HasNormativeComparisonPair == true, "AT route identity retained in EPB Model");
    Check(atModel.ResolvedEpbModel is null && atModel.CoreProject is not null, "AT EPB Model does not synthesize an hourly payload");
    Check(atModel.IsEpbModelRegistered, "AT canonical EPB Model is registered without hourly resolution");
    Check(atModelDa.Data.TryGetValue(1, out var atStatusRaw) && atStatusRaw?.ToString()?.StartsWith("Accepted · AT_NORMATIVE", StringComparison.Ordinal) == true, "AT EPB Model status declares normative route");
    var atCalcDa = new GH_TestDataAccess().WithInput(0, atModelGoo).WithInput(1, true);
    new EawCalculateCompleteComponent().TestSolve(atCalcDa);
    Check(atCalcDa.Data.TryGetValue(0, out var atResultRaw) && atResultRaw is EawResultGoo, "canonical Calculate consumes AT EPB Model");
    if (atResultRaw is EawResultGoo atResultGoo)
        Check(atResultGoo.Value.Data is not null && atResultGoo.Value.Data.Scenarios.Count > 0, "AT EPB Model reaches existing Austrian production calculation graph");
}

// Native monthly route must remain free of Stage-H override state.
var nativeModel = model with { ResolvedEpbModel = null, CalculationClimateOverride = null, MonthlyEnergyNeedOverride = null };
Check(nativeModel.CalculationClimateOverride is null && nativeModel.MonthlyEnergyNeedOverride is null, "native monthly model has no bridge climate or demand override");

if (failures.Count > 0)
{
    Console.Error.WriteLine("STAGE H TESTS FAILED:\n" + string.Join("\n", failures));
    return 1;
}
Console.WriteLine($"STAGE H HOURLY -> AT MONTHLY SYSTEMS BRIDGE PASS: {checks} checks");
return 0;

static BuildingModelSnapshot BuildModel()
{
    return new BuildingModelSnapshot
    {
        ModelId = "STAGE_H_ONE_ZONE",
        GroundElevationM = 0,
        IsValid = true,
        Buildings = new[] { new BuildingRecord { BuildingId = "B", GeometryRevision = "G", VolumeM3 = 300, ZoneIds = new[] { "Z1" } } },
        Storeys = new[] { new StoreyRecord { StoreyId = "S", BuildingId = "B", LevelIndex = 0, BottomElevationM = 0, TopElevationM = 3, ZoneIds = new[] { "Z1" } } },
        Zones = new[] { new ZoneRecord { ZoneId = "Z1", BuildingId = "B", StoreyId = "S", GeometryRevision = "ZG", LevelIndex = 0, ComponentIndex = 0, ExternalKey = "Office 01", VolumeM3 = 300, FloorAreaM2 = 100 } },
        Boundaries = new[]
        {
            new BoundaryRecord
            {
                BoundaryId = "EXT-S", BuildingId = "B", StoreyId = "S", ZoneId = "Z1", GeometryRevision = "EXT-S-G",
                Role = BoundaryRole.Wall, Condition = BoundaryConditionKind.Outdoors, ThermalTreatment = ThermalBoundaryTreatment.External,
                GrossAreaM2 = 60, NetOpaqueAreaM2 = 60, TiltDegrees = 90, AzimuthDegrees = 180, MinimumElevationM = 0, MaximumElevationM = 3,
            }
        },
        SurfaceElements = Array.Empty<SurfaceElementRecord>(),
        Openings = Array.Empty<OpeningRecord>(),
        Validation = Array.Empty<ValidationMessage>()
    };
}

static BuildingModelSnapshot BuildWindowSensitivityModel(double openingAreaM2)
{
    const double gross=60.0;
    var side=Math.Sqrt(openingAreaM2);
    return new BuildingModelSnapshot
    {
        ModelId="STAGE_H_WINDOW_SENSITIVITY",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=300,ZoneIds=new[]{"Z1"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1"}}},
        Zones=new[]{new ZoneRecord{ZoneId="Z1",BuildingId="B",StoreyId="S",GeometryRevision="ZG",LevelIndex=0,ComponentIndex=0,ExternalKey="Office 01",VolumeM3=300,FloorAreaM2=100}},
        Boundaries=new[]{new BoundaryRecord
        {
            BoundaryId="EXT-S",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="EXT-S-G",Role=BoundaryRole.Wall,
            Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=gross,OpeningAreaM2=openingAreaM2,NetOpaqueAreaM2=gross-openingAreaM2,
            WallLikeAreaM2=gross,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3,OpeningIds=new[]{"O1"}
        }},
        SurfaceElements=new[]{new SurfaceElementRecord{SurfaceElementId="SE-OPAQUE",ParentBoundaryId="EXT-S",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="EXT-S-G",SurfaceDomainId="SD",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=gross-openingAreaM2,TiltDegrees=90,AzimuthDegrees=180}},
        Openings=new[]{new OpeningRecord{OpeningId="O1",SourceOpeningId="O1",SourceAreaM2=openingAreaM2,BuildingId="B",StoreyId="S",ZoneId="Z1",HostBoundaryId="EXT-S",SurfaceElementId="SE-WIN",GeometryRevision="OG",AreaM2=openingAreaM2,WidthM=side,HeightM=side,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D}},
        Validation=Array.Empty<ValidationMessage>()
    };
}

static EawConstructionAssignment BuildWindowSensitivityConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source){DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source,ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin:0.20*1800*900,HeatCapacitySource:"WINDOW_SENSITIVITY");
    var fperf=new EpbFenestrationThermalPerformance("WIN",EpbFenestrationProductKind.Window,1.2,null,null,1.1,1.3,0.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var window=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,0.60,0.70,0.8,"Outdoors",source);
    return ConstructionAssignmentMaterializer.Create(model,new[]{external},window);
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model, EpbSourceReference source)
{
    var layer = new EpbMaterialLayer("L", "massive", 0.20, new EpbMaterialThermalProperty(0.20, null, source), source)
    { DynamicProperty = new EpbMaterialDynamicProperty(1800, 900, source) };
    var c = new EpbOpaqueConstruction("C", "fixture wall", new IEpbConstructionLayer[] { layer }, source);
    var perf = Performance(0.5, source);
    var external = new EawAssignedOpaqueConstruction(
        EawConstructionRole.ExternalWall, "EXT", c, perf, Iso52016MassDistributionClass.D,
        EawLayerAuthoringDirection.ExteriorToInterior, EawSurfaceColourClass.Intermediate, 0.6, "Outdoors", source,
        ResolvedArealHeatCapacityJoulesPerSquareMetreKelvin: 0.20 * 1800 * 900,
        HeatCapacitySource: "STAGE_H_FIXTURE");
    return ConstructionAssignmentMaterializer.Create(model, new[] { external });
}

static EpbConstructionThermalPerformance Performance(double u, EpbSourceReference source)
{
    var d = new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal, 0.13, 0.04, 1.0 / u - 0.17, 1.0 / u, u, 0, u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946", d with { HeatFlowDirection = EpbHeatFlowDirection.Upward }, d, d with { HeatFlowDirection = EpbHeatFlowDirection.Downward }, EpbThermalTransmittanceSourceKind.CalculatedByStandard, source, Array.Empty<string>());
}


static EpbClimateDataset BuildSolarFullYearClimate(EpbSourceReference source)
{
    var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
    var count = 365 * 24;
    var samples = Enumerable.Range(0, count).Select(i =>
    {
        var t = start.AddHours(i);
        var seasonal = 8.0 + 10.0 * Math.Sin((t.DayOfYear - 80) / 365.0 * 2.0 * Math.PI);
        var daylight=t.Hour is >=7 and <=17;
        var seasonalSolar=Math.Max(0d,Math.Sin((t.DayOfYear-20)/365.0*Math.PI));
        var ghi=daylight?500d*seasonalSolar:0d;
        return new EpbWeatherSample(t, seasonal, 0.60, daylight?400d*seasonalSolar:0d, ghi, daylight?100d*seasonalSolar:0d, 2, DayOfYear: t.DayOfYear, ClockHour: t.Hour + 1);
    }).ToArray();
    return new EpbClimateDataset(
        "STAGE_H_SOLAR_EPW_FIXTURE", "CUSTOM", 47.07, 15.44, 350, samples, source,
        new EpbWeatherDatasetMetadata("Stage-H solar full-year fixture", "Graz fixture", EpbWeatherSourceKind.CustomHourly, EpbClimateDataConstructionKind.Synthetic,
            0, 1, 1, DayOfWeek.Wednesday, EpbDaylightSavingTreatment.NotApplicable, false, EpbWeatherTimestampMeaning.IntervalStart, "Regression", "Full 8760 Stage-H solar bridge fixture"));
}

static EpbClimateDataset BuildFullYearClimate(EpbSourceReference source)
{
    var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
    var count = 365 * 24;
    var samples = Enumerable.Range(0, count).Select(i =>
    {
        var t = start.AddHours(i);
        var seasonal = 8.0 + 10.0 * Math.Sin((t.DayOfYear - 80) / 365.0 * 2.0 * Math.PI);
        return new EpbWeatherSample(t, seasonal, 0.60, 0, 0, 0, 2, DayOfYear: t.DayOfYear, ClockHour: t.Hour + 1);
    }).ToArray();
    return new EpbClimateDataset(
        "STAGE_H_EPW_FIXTURE", "CUSTOM", 47.07, 15.44, 350, samples, source,
        new EpbWeatherDatasetMetadata("Stage-H full-year fixture", "Graz fixture", EpbWeatherSourceKind.CustomHourly, EpbClimateDataConstructionKind.Synthetic,
            0, 1, 1, DayOfWeek.Wednesday, EpbDaylightSavingTreatment.NotApplicable, false, EpbWeatherTimestampMeaning.IntervalStart, "Regression", "Full 8760 Stage-H bridge fixture"));
}
