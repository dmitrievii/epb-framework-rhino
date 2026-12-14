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

Console.WriteLine($"RESULT {checks-fails.Count}/{checks} PASS"); if(fails.Count>0) Environment.Exit(1);
