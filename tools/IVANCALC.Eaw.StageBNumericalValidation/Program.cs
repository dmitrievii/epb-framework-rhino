using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

var checks=0; var fails=new List<string>();
void Check(bool ok,string name,string detail="") { checks++; Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}{(detail.Length>0?": "+detail:"")}"); if(!ok) fails.Add(name); }

var building=new BuildingModelSnapshot { ModelId="P7238", IsValid=true, Zones=new[]{new ZoneRecord{ZoneId="Z01",BuildingId="B1",StoreyId="S1",LevelIndex=0,ComponentIndex=0,ExternalKey="Office",SourceGroup="Office",FloorAreaM2=50,VolumeM3=150}}};
var repo=new At2025ClimateDataRepository(); var svc=new At2025UsageProfileService(repo); var p=svc.Resolve(new UsageProfileId("OFFICE"));
var use=new EawUseContextDefinition(p.Id.Value,p.HeatingSetpointCelsius,p.CoolingSetpointCelsius,"P7238"){Profile=p};
var selections=new EawSystemsSelectionSet(
 new("Heating",EawSubsystemAuthoringMode.PresetReference,"DISTRICT_HEATING",null,null,"P7238"),
 new("Cooling",EawSubsystemAuthoringMode.PresetReference,"AIR_COOLED_ROOM_COMPRESSION",null,null,"P7238"),
 new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"MECHANICAL_AIR_RENEWAL",null,null,"P7238"),
 new("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"P7238"));
var defaults=new EawBuildingSystems("defaults","p7238",false){TechnicalSystemSelections=selections};
var light=new EawLightingDefinitionTemplate(H5059LightingMethod.FastTrack,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,"STANDARD",null,null,"P7238");
var resolved=ZoneAssignmentRuntime.Resolve(building,use,defaults,light,Array.Empty<EawZoneOverride>());
Check(resolved.Ready,"preset Stage-G fixture ready",string.Join(" | ",resolved.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>x.Message)));
var preset=resolved.Plan.CanonicalH505xNumericalAdapter; var canonical=resolved.Plan.CanonicalTechnicalSystems; var authoring=resolved.Plan.H505xCompleteAuthoring;
Check(preset is not null && canonical is not null && authoring is not null,"7.23.3/4/6 artifacts attached");
if(preset is null||canonical is null||authoring is null) Environment.Exit(2);
Check(preset.IsCalculationReady,"preset adapter calculation-ready");

// Re-author the same physical graph as a distinct canonical authoring instance.  Node IDs and typed provider
// payload identity are deliberately preserved: physical equivalence, not UI/preset provenance, is the invariant.
var manualCanonical=canonical with { SourceId="P7238/MANUAL-EQUIVALENT", CanonicalModel=canonical.CanonicalModel with { SourceId="P7238/MANUAL-EQUIVALENT" } };
var manual=CanonicalH505xNumericalAdapterRuntime.Resolve(manualCanonical,authoring);
Check(manual.IsCalculationReady,"manual-equivalent canonical graph calculation-ready");
Check(EawFingerprint.Of(preset.HeatingDhwDefinitions)==EawFingerprint.Of(manual.HeatingDhwDefinitions),"H5056 compiled numerical input equivalence");
Check(EawFingerprint.Of(preset.RltDefinitions)==EawFingerprint.Of(manual.RltDefinitions),"H5057 compiled numerical input equivalence");
Check(EawFingerprint.Of(preset.CoolingDefinitions)==EawFingerprint.Of(manual.CoolingDefinitions),"H5058 compiled numerical input equivalence");
Check(EawFingerprint.Of(preset.Capabilities.Select(x=>new{x.ProviderFamily,x.PayloadFingerprint,x.State,x.CanonicalNodeIds,x.ZoneIds}))==EawFingerprint.Of(manual.Capabilities.Select(x=>new{x.ProviderFamily,x.PayloadFingerprint,x.State,x.CanonicalNodeIds,x.ZoneIds})),"capability projection equivalence");

var seed=new EawModel("P7238","seed",false);
var presetModel=CanonicalH505xCalculateRuntime.ApplyToModel(seed,preset);
var manualModel=CanonicalH505xCalculateRuntime.ApplyToModel(seed,manual);
CanonicalH505xCalculateRuntime.AssertCalculatePayload(presetModel); CanonicalH505xCalculateRuntime.AssertCalculatePayload(manualModel);
Check(EawFingerprint.Of(new{presetModel.HeatingDhwDefinitions,presetModel.RltDefinitions,presetModel.CoolingDefinitions})==EawFingerprint.Of(new{manualModel.HeatingDhwDefinitions,manualModel.RltDefinitions,manualModel.CoolingDefinitions}),"Calculate-consumed H505x payload equivalence");

var blocked=false; try { CanonicalH505xCalculateRuntime.AssertCalculatePayload(presetModel with { HeatingDhwDefinitions=Array.Empty<IVANCALC.Eaw.Normative.At2025.H5056_1.H5056HeatingDhwDefinition>() }); } catch(InvalidOperationException){ blocked=true; }
Check(blocked,"Calculate divergence fails closed");


// Stage B invariant: Phase43's finalized numerical payload is not overwritten by StageG's
// earlier authoring snapshot. Independent DHW tank is represented by a real typed topology.
var heatingBase = preset.HeatingDhwDefinitions.Single();
var dhwTank = new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056StorageTopologyDescriptor(
    IVANCALC.Eaw.Normative.At2025.H5056_1.H5056StorageServiceRole.DomesticHotWater,
    "TEST_DHW_STORAGE", 250, "CONDITIONED", "STAGEB_TEST");
var heatingFinal = heatingBase with {
    StorageTopology = heatingBase.StorageTopology.Concat(new[] {dhwTank}).ToArray(),
    Overrides = (heatingBase.Overrides ?? new IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SystemOverrides()) with
    { NominalDhwPowerKilowatts = 17.5 }
};
var finalized = seed with {
    HeatingDhwDefinitions = new[] { heatingFinal },
    CoolingDefinitions = preset.CoolingDefinitions,
    RltDefinitions = preset.RltDefinitions,
    LightingDefinitions = preset.LightingDefinitions
};
var finalModel = CanonicalH505xCalculateRuntime.ApplyToModel(finalized, preset);
Check(EawFingerprint.Of(finalModel.HeatingDhwDefinitions)==EawFingerprint.Of(new[]{heatingFinal}),
    "final H5056 DHW storage/power preserved after numerical release");
Check(finalModel.HeatingDhwDefinitions.Single().StorageTopology.Any(x=>x.StorageTypeId=="TEST_DHW_STORAGE"),
    "independent DHW storage topology survives StageG boundary");
Check(finalModel.CanonicalH505xNumericalAdapter?.NumericalBindingStatus=="FINAL_PROVIDER_PAYLOAD_OWNER_VALIDATED",
    "final numerical authority state recorded");
Check(finalModel.CanonicalH505xNumericalAdapter?.FinalHeatingDhwDefinitions is not null,
    "final numerical snapshot stored for strict Calculate integrity check");
CanonicalH505xCalculateRuntime.AssertCalculatePayload(finalModel);
Check(true,"final validated H5056/H5057/H5058/H5059 payload accepted by Calculate guard");

bool Blocks(Action a) { try { a(); return false; } catch(InvalidOperationException) { return true; } }
Check(Blocks(()=>CanonicalH505xCalculateRuntime.ApplyToModel(finalized with {
    HeatingDhwDefinitions=new[]{heatingFinal with {ZoneId=new ZoneId("OTHER")}}}, preset)),
    "H5056 wrong zone owner fails closed");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.ApplyToModel(finalized with {
    CoolingDefinitions = preset.CoolingDefinitions.Select(c=>c with {ZoneIds=new[]{new ZoneId("OTHER")}}).ToArray()},preset)),
    "H5058 unowned zone fails closed");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.ApplyToModel(finalized with {
    RltDefinitions = preset.RltDefinitions.Select(r=>r with {VentilationId=new IVANCALC.Eaw.Core.Primitives.VentilationId("OTHER")}).ToArray()},preset)),
    "H5057 wrong ventilation owner fails closed");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.ApplyToModel(finalized with {
    AuthoringRoute = "AT_NORMATIVE",
    LightingDefinitions = Array.Empty<IVANCALC.Eaw.Orchestration.EawLightingSystemDefinition>()},preset)),
    "H5059 missing lighting segment fails closed");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.AssertCalculatePayload(finalModel with {
    LightingDefinitions = Array.Empty<IVANCALC.Eaw.Orchestration.EawLightingSystemDefinition>()})),
    "Calculate rejects H5059 modification after release");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.AssertCalculatePayload(finalModel with {
    HeatingDhwDefinitions = preset.HeatingDhwDefinitions })),
    "Calculate rejects rollback of finalized H5056 storage override");

var realLighting=resolved.Systems.Lighting.First(x=>x.Definition is not null);
var led=realLighting.Definition!.H5059;
var light1=led with {AreaFraction=0.60};
var light2=led with {AreaFraction=0.40, LampType=H5059LampType.HalogenIncandescent};
var segments = resolved.Systems with {Lighting=new[] {
    realLighting with {Definition=new IVANCALC.Eaw.Orchestration.EawLightingSystemDefinition(light1,1,"TEST")},
    realLighting with {Definition=new IVANCALC.Eaw.Orchestration.EawLightingSystemDefinition(light2,1,"TEST"),ValueFingerprint="second"}
}};
var multiAdapter = CanonicalH505xNumericalAdapterRuntime.Resolve(canonical,authoring,segments);
Check(multiAdapter.IsCalculationReady && multiAdapter.LightingDefinitions.Count==2,
    "two independent H5059 area segments released");
var multiModel=CanonicalH505xCalculateRuntime.ApplyToModel(seed with {
    LightingDefinitions=multiAdapter.LightingDefinitions },multiAdapter);
Check(multiModel.LightingDefinitions.Count==2,"H5059 segments retained by Calculate");
CanonicalH505xCalculateRuntime.AssertCalculatePayload(multiModel);
Check(true,"two-segment H5059 calculation payload integrity");
var overallocated=segments with {Lighting=segments.Lighting.Select(x=>x with {
    Definition=x.Definition! with {H5059=x.Definition.H5059 with {AreaFraction=0.8}}}).ToArray()};
var invalidLightAdapter=CanonicalH505xNumericalAdapterRuntime.Resolve(canonical,authoring,overallocated);
Check(!invalidLightAdapter.IsCalculationReady,"H5059 area shares >100 percent fail closed");
Check(Blocks(()=>CanonicalH505xCalculateRuntime.ApplyToModel(seed,invalidLightAdapter)),
    "H5059 overallocated adapter not released");
var underallocated=segments with {Lighting=segments.Lighting.Select(x=>x with {
    Definition=x.Definition! with {H5059=x.Definition.H5059 with {AreaFraction=0.3}}}).ToArray()};
var incompleteLightAdapter=CanonicalH505xNumericalAdapterRuntime.Resolve(canonical,authoring,underallocated);
Check(!incompleteLightAdapter.IsCalculationReady,"H5059 area shares below 100 percent fail closed");

var originalRlt=authoring.RltCoreDefinitions.FirstOrDefault();
if(originalRlt is not null)
{
    var orphanRlt=originalRlt with {VentilationId=new IVANCALC.Eaw.Core.Primitives.VentilationId("VENT_WITHOUT_CANONICAL_CIRCUIT")};
    var orphanAuthoring=authoring with {RltCoreDefinitions=authoring.RltCoreDefinitions.Append(orphanRlt).ToArray()};
    var orphanAdapter=CanonicalH505xNumericalAdapterRuntime.Resolve(canonical,orphanAuthoring);
    Check(!orphanAdapter.IsCalculationReady,"unbound H5057 VentilationId fails closed");
    Check(orphanAdapter.RltDefinitions.All(x=>x.VentilationId!=orphanRlt.VentilationId),
        "unbound H5057 definition excluded from released numerical payload");
}
else Check(false,"fixture needs RLT to exercise orphan guard");

Console.WriteLine($"STAGE_B_NUMERICAL_VALIDATION {checks-fails.Count}/{checks} PASS");
if(fails.Count>0) Environment.Exit(1);

