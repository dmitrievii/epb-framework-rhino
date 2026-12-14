using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

var fails=new List<string>(); var checks=0;
void Check(bool ok,string name,string detail="") { checks++; if(!ok) fails.Add($"FAIL {name}: {detail}"); else Console.WriteLine($"PASS {name}"); }
void Component(GH_Component c,string name,string panel,int inputCount,int outputCount,GH_Exposure exposure=GH_Exposure.primary)
{
    Check(c.Name==name,$"{name} name",c.Name);
    Check(c.Category=="EAW"&&c.SubCategory==panel,$"{name} palette",$"{c.Category}/{c.SubCategory}");
    Check(c.Exposure==exposure,$"{name} exposure",c.Exposure.ToString());
    Check(c.Params.Input.Count==inputCount,$"{name} input contract",c.Params.Input.Count.ToString());
    Check(c.Params.Output.Count==outputCount,$"{name} output contract",c.Params.Output.Count.ToString());
}

Component(new ExplicitZoneGroupComponent(),"Explicit Zone Group","02 Geometry",3,3);
Component(new ZoneSetComponent(),"Zone Set","03 Assignments",6,5,GH_Exposure.septenary);
Component(new ZoneOverrideComponent(),"Zone Override","03 Assignments",8,2,GH_Exposure.septenary);
Component(new ZoneAssignmentsComponent(),"Zone Assignments","03 Assignments",7,5,GH_Exposure.secondary);
// Updated in Stage 6E / V3.1: trailing District Energy Networks input and output are frozen public slots.
Component(new ZoneManagerComponent(),"Zone Manager","03 Assignments",6,13);
var zaContract=new ZoneAssignmentsComponent();
Check(zaContract.Params.Input[1].Name=="Use Bindings","Zone Assignments Use Bindings is second input",zaContract.Params.Input[1].Name);
Check(zaContract.Params.Input[2].Name=="Default Indoor Conditions"&&zaContract.Params.Input[2].Optional,"Default Indoor Conditions is optional fallback",$"{zaContract.Params.Input[2].Name}; optional={zaContract.Params.Input[2].Optional}");
Check(zaContract.Params.Input[5].Name=="System Bindings","Zone Assignments exposes System Bindings layer",zaContract.Params.Input[5].Name);

var model=new BuildingModelSnapshot
{
    ModelId="STAGE-G-10-ZONES",
    IsValid=true,
    Zones=Enumerable.Range(1,10).Select(i=>new ZoneRecord
    {
        ZoneId=$"Z{i:00}", BuildingId="B1", StoreyId="S1", LevelIndex=0, ComponentIndex=i-1,
        ExternalKey=i<=7?$"Office {i:00}":i<=9?$"Corridor {i-7:00}":"Stair 01",
        SourceGroup=i<=7?"Offices":i<=9?"Corridors":"Stairs",
        FloorAreaM2=i<=7?20:12, VolumeM3=i<=7?60:36
    }).ToArray()
};

// Zone Set component accepts semantic groups and keeps stable ZoneIds.
var setDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,"OFFICES").WithInput(3,"Offices");
new ZoneSetComponent().TestSolve(setDa);
var officeSet=(EawZoneSet)setDa.Data[0]!;
Check(officeSet.ZoneIds.Count==7,"source-group Zone Set resolves seven offices",string.Join(",",officeSet.ZoneIds));
Check(officeSet.ZoneIds.SequenceEqual(new[]{"Z01","Z02","Z03","Z04","Z05","Z06","Z07"}),"source-group Zone Set deterministic membership");

var repo=new At2025ClimateDataRepository();
var profileSvc=new At2025UsageProfileService(repo);
EawUseContextDefinition Use(string id)
{
    var p=profileSvc.Resolve(new UsageProfileId(id));
    return new EawUseContextDefinition(p.Id.Value,p.HeatingSetpointCelsius,p.CoolingSetpointCelsius,"STAGE_G_TEST"){Profile=p};
}
var officeUse=Use("OFFICE");
var corridorUse=Use("RETAIL"); // distinct source-resolved fixture; Stage G does not invent corridor/stair normative profiles.
var stairUse=Use("EVENT");

// Provider-neutral manager bindings resolve AT2025/SIA2024 to the same canonical Indoor Conditions contract.
var atResolved=IndoorConditionsProviders.Resolve("AT2025","OFFICE",null,out var atProv,out var atCaps);
Check(atResolved.ProfileId=="OFFICE"&&atResolved.Profile is not null,"AT2025 provider resolves canonical Indoor Conditions",atProv);
var siaOption=IndoorConditionsProviders.Profiles("SIA2024").First();
var siaResolved=IndoorConditionsProviders.Resolve("SIA2024",siaOption.Id,"Standard",out var siaProv,out var siaCaps);
Check(siaResolved.ProfileId==siaOption.Id&&siaResolved.Profile is null&&siaResolved.OperatingProfile is not null,"SIA2024 provider resolves canonical Indoor Conditions",siaProv);
Check(atCaps.Count>0&&siaCaps.Count>0,"provider capabilities are explicit");

EawZoneSet Set(string name,params string[] ids)=>new($"{name}: {ids.Length}",EawFingerprint.Of(new{name,ids}),false)
{
    ModelId=model.ModelId, Name=name, ZoneIds=ids, Zones=model.Zones.Where(z=>ids.Contains(z.ZoneId)).Select(z=>EawZoneReference.From(model,z)).ToArray(), Source="TEST"
};
var corridors=Set("CORRIDORS","Z08","Z09");
var stairs=Set("STAIRS","Z10");
var cooled=Set("COOLED","Z01","Z02","Z04","Z07","Z08");
var mechVent=Set("MECH_VENT","Z01","Z03","Z04","Z05","Z07","Z08");
var oldLighting=Set("OLD_LIGHTING","Z03");

var selections=new EawSystemsSelectionSet(
    new("Heating",EawSubsystemAuthoringMode.PresetReference,"DISTRICT_HEATING",null,null,"TEST"),
    new("Cooling",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"),
    new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"NATURAL",null,null,"TEST"),
    new("DHW",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"));
var defaults=new EawBuildingSystems("building defaults","stage-g-defaults",false){TechnicalSystemSelections=selections};
var newLights=new EawLightingDefinitionTemplate(H5059LightingMethod.FastTrack,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,"STANDARD",null,null,"TEST_NEW_LIGHT");
var oldLights=new EawLightingDefinitionTemplate(H5059LightingMethod.FastTrack,H5059LuminaireType.RasterPrismatic,H5059LampType.StandardIncandescent,H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false,null,"STANDARD",null,null,"TEST_OLD_LIGHT");

EawZoneOverride O(EawZoneSet target,EawUseContextDefinition? use=null,EawZoneServiceSelection? heating=null,EawZoneServiceSelection? cooling=null,EawZoneServiceSelection? ventilation=null,EawLightingDefinitionTemplate? lighting=null,int priority=0)
    =>new(target.Name,EawFingerprint.Of(new{target.ValueFingerprint,use=use?.ProfileId,heat=heating?.Signature,cool=cooling?.Signature,vent=ventilation?.Signature,light=lighting?.Lamp,priority}),false)
    {Target=target,IndoorConditions=use,Heating=heating,Cooling=cooling,Ventilation=ventilation,Lighting=lighting,Priority=priority,Enabled=true};
EawZoneServiceSelection Preset(string service,string id)=>new(service,EawSubsystemAuthoringMode.PresetReference,id,null,"TEST");

var overrides=new[]
{
    O(officeSet,use:officeUse),
    O(corridors,use:corridorUse),
    O(stairs,use:stairUse),
    O(cooled,cooling:Preset("Cooling","AIR_COOLED_ROOM_COMPRESSION")),
    O(mechVent,ventilation:Preset("Ventilation","MECHANICAL_AIR_RENEWAL")),
    O(oldLighting,lighting:oldLights)
};
var bindingSet=Set("BINDING_TEST","Z01");
var binding=new EawZoneUseBinding("binding",EawFingerprint.Of(new{bindingSet.ValueFingerprint,atResolved.ProfileId}),false){ZoneSet=bindingSet,FunctionalLabel="BINDING_TEST",ProviderId="AT2025",ProfileId=atResolved.ProfileId,IndoorConditions=atResolved,Provenance=atProv,Capabilities=atCaps};
var bindingOnly=ZoneAssignmentRuntime.Resolve(model,corridorUse,defaults,newLights,Array.Empty<EawZoneOverride>(),new[]{binding});
Check(!bindingOnly.Ready && bindingOnly.Plan.Rows.Single(x=>x.ZoneId=="Z01").UseProfileId=="OFFICE" && bindingOnly.Diagnostics.Any(x=>x.Code=="EAW-STAGED-H5056-006"),"Use Binding overrides the functional profile; Heating without materialized DHW fails early in Zone Manager");

// Full functional coverage makes Default Indoor Conditions genuinely optional.
var allSet=Set("ALL_FUNCTIONAL",model.Zones.Select(x=>x.ZoneId).ToArray());
var fullBinding=new EawZoneUseBinding("all",EawFingerprint.Of(new{allSet.ValueFingerprint,atResolved.ProfileId}),false){ZoneSet=allSet,FunctionalLabel="ALL_FUNCTIONAL",ProviderId="AT2025",ProfileId=atResolved.ProfileId,IndoorConditions=atResolved,Provenance=atProv,Capabilities=atCaps};
var noDefault=ZoneAssignmentRuntime.Resolve(model,null,defaults,newLights,Array.Empty<EawZoneOverride>(),new[]{fullBinding});
Check(!noDefault.Ready && noDefault.Plan.Rows.Count==10 && noDefault.Diagnostics.Any(x=>x.Code=="EAW-STAGED-H5056-006"),"Full functional binding needs no default use, but unsupported Heating-without-DHW combination must fail early",string.Join(" | ",noDefault.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(noDefault.IndoorConditions.Count==10,"full bindings produce all ten explicit Indoor Conditions without default");
var uncoveredWithoutDefault=ZoneAssignmentRuntime.Resolve(model,null,defaults,newLights,Array.Empty<EawZoneOverride>(),new[]{binding});
Check(!uncoveredWithoutDefault.Ready&&uncoveredWithoutDefault.Diagnostics.Any(x=>x.Code=="EAW-STAGEG-ASSIGN-010"),"missing Default fails closed only for uncovered zones");

EawZoneSystemBinding SB(EawZoneSet target,string name,EawZoneServiceSelection? heating=null,EawZoneServiceSelection? cooling=null,EawZoneServiceSelection? ventilation=null,int priority=10)
    =>new(name,EawFingerprint.Of(new{target.ValueFingerprint,name,H=heating?.Signature,C=cooling?.Signature,V=ventilation?.Signature,priority}),false)
    {ZoneSet=target,SystemLabel=name,Heating=heating,Cooling=cooling,Ventilation=ventilation,Priority=priority,Provenance="TEST"};

// System Sets are overlapping sparse overlays: different properties combine without conflict.
var sysHeat=Set("SYS_HEAT","Z01","Z02");
var sysVent=Set("SYS_VENT","Z01","Z03");
var systemOverlay=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,Array.Empty<EawZoneOverride>(),null,new[]{
    SB(sysHeat,"SYS_HEAT",heating:Preset("Heating","DIRECT_ELECTRIC"),priority:10),
    SB(sysVent,"SYS_VENT",ventilation:Preset("Ventilation","MECHANICAL_AIR_RENEWAL"),priority:10)
});
Check(systemOverlay.Ready,"overlapping System Sets combine different properties",string.Join(" | ",systemOverlay.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(systemOverlay.Plan.Rows.Single(x=>x.ZoneId=="Z01").Heating=="Direct electric heating"&&systemOverlay.Plan.Rows.Single(x=>x.ZoneId=="Z01").Ventilation=="Mechanical ventilation with heat recovery","combined system-set zone receives both sparse properties");
Check(systemOverlay.Plan.Rows.Single(x=>x.ZoneId=="Z03").Heating=="District heating"&&systemOverlay.Plan.Rows.Single(x=>x.ZoneId=="Z03").Ventilation=="Mechanical ventilation with heat recovery","INHERIT leaves unrelated system property at building default");

// Same-property disagreement at equal System-Set priority is fail-closed.
var sysConflict=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,Array.Empty<EawZoneOverride>(),null,new[]{
    SB(Set("SV1","Z01"),"SV1",ventilation:Preset("Ventilation","NATURAL"),priority:10),
    SB(Set("SV2","Z01"),"SV2",ventilation:Preset("Ventilation","MECHANICAL_AIR_RENEWAL"),priority:10)
});
Check(!sysConflict.Ready&&sysConflict.Diagnostics.Any(x=>x.Code=="EAW-STAGEG-ASSIGN-040"),"equal-priority contradictory System Sets fail closed");

// Explicit Zone Override is always a higher authoring layer than System Sets, irrespective of numeric priority.
var explicitOverSystem=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,new[]{O(Set("EXPLICIT","Z01"),ventilation:Preset("Ventilation","NATURAL"),priority:-100)},null,new[]{
    SB(Set("MANAGER","Z01"),"MANAGER",ventilation:Preset("Ventilation","MECHANICAL_AIR_RENEWAL"),priority:100)
});
Check(explicitOverSystem.Ready&&explicitOverSystem.Plan.Rows.Single(x=>x.ZoneId=="Z01").Ventilation=="Natural ventilation","explicit Zone Override outranks System Set layer regardless of numeric priority");

// SIA/non-AT zones retain HVAC preset identity for hourly ownership without fabricating an AT usage profile.
var siaAllBinding=new EawZoneUseBinding("sia-all",EawFingerprint.Of(new{allSet.ValueFingerprint,siaResolved.ProfileId}),false){ZoneSet=allSet,FunctionalLabel="SIA_ALL",ProviderId="SIA2024",ProfileId=siaResolved.ProfileId,ScenarioId="Standard",IndoorConditions=siaResolved,Provenance=siaProv,Capabilities=siaCaps};
var siaMech=ZoneAssignmentRuntime.Resolve(model,null,defaults,newLights,Array.Empty<EawZoneOverride>(),new[]{siaAllBinding},new[]{SB(allSet,"SIA_MECH",ventilation:Preset("Ventilation","MECHANICAL_AIR_RENEWAL"),priority:10)});
Check(siaMech.Ready,"SIA HVAC System Binding resolves without AT profile fabrication",string.Join(" | ",siaMech.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(siaMech.Systems.Rlt.Count==0&&siaMech.Systems.ZoneSubsystemSelections.All(x=>x.Ventilation?.PresetId=="MECHANICAL_AIR_RENEWAL"),"SIA HVAC keeps hourly preset ownership while skipping AT H5057 typed materialization");
Check(!siaMech.Diagnostics.Any(x=>x.Code=="EAW-STAGEG-ASSIGN-060"),"SIA HVAC no longer emits EAW-STAGEG-ASSIGN-060");

// Mixed AT/SIA functional ownership is partitioned source-safely instead of failing the old global mixed-use gate.
var atHalf=Set("AT_HALF","Z01","Z02","Z03","Z04","Z05");
var siaHalf=Set("SIA_HALF","Z06","Z07","Z08","Z09","Z10");
var atHalfBinding=new EawZoneUseBinding("at-half",EawFingerprint.Of(new{atHalf.ValueFingerprint,atResolved.ProfileId}),false){ZoneSet=atHalf,FunctionalLabel="AT_HALF",ProviderId="AT2025",ProfileId=atResolved.ProfileId,IndoorConditions=atResolved,Provenance=atProv,Capabilities=atCaps};
var siaHalfBinding=new EawZoneUseBinding("sia-half",EawFingerprint.Of(new{siaHalf.ValueFingerprint,siaResolved.ProfileId}),false){ZoneSet=siaHalf,FunctionalLabel="SIA_HALF",ProviderId="SIA2024",ProfileId=siaResolved.ProfileId,ScenarioId="Standard",IndoorConditions=siaResolved,Provenance=siaProv,Capabilities=siaCaps};
var mixed=ZoneAssignmentRuntime.Resolve(model,null,defaults,newLights,Array.Empty<EawZoneOverride>(),new[]{atHalfBinding,siaHalfBinding});
Check(mixed.Ready,"mixed AT2025/SIA2024 functional ownership resolves source-safely",string.Join(" | ",mixed.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(!mixed.Diagnostics.Any(x=>x.Code=="EAW-STAGED-RESOLVE-MIXED-USE-003"),"old global mixed-use blocker removed in favour of provider partitioning");
Check(mixed.Diagnostics.Any(x=>x.Code=="EAW-STAGED-RESOLVE-MIXED-USE-103"),"mixed provider partition diagnostic emitted");

var r=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,overrides);
Check(r.Ready,"overlapping use/cooling/ventilation/lighting assignments resolve",string.Join(" | ",r.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>$"{x.Code}:{x.Message}")));
Check(r.IndoorConditions.Count==10,"explicit use assignments cover all ten zones");
Check(r.Plan.Rows.Count==10,"assignment plan covers all ten zones");
Check(r.Plan.Systems is not null&&!r.Plan.Systems.IsPlaceholder,"assignment plan carries calculation-ready resolved systems");
Check(r.Plan.Rows.Single(x=>x.ZoneId=="Z08").UseProfileId=="RETAIL","corridor function overridden independently");
Check(r.Plan.Rows.Single(x=>x.ZoneId=="Z10").UseProfileId=="EVENT","stair function overridden independently");
Check(r.Plan.Rows.Count(x=>x.Cooling=="Air-cooled room compression")==5,"four offices plus one corridor receive cooling");
Check(r.Plan.Rows.Count(x=>x.Ventilation=="Mechanical ventilation with heat recovery")==6,"five offices plus one corridor receive mechanical ventilation");
Check(r.Plan.Rows.Single(x=>x.ZoneId=="Z03").Cooling=="Not installed"&&r.Plan.Rows.Single(x=>x.ZoneId=="Z03").Ventilation=="Mechanical ventilation with heat recovery","overlapping sets remain property-independent");
Check(r.Plan.Rows.Single(x=>x.ZoneId=="Z02").Cooling=="Air-cooled room compression"&&r.Plan.Rows.Single(x=>x.ZoneId=="Z02").Ventilation=="Natural ventilation","cooled office may remain naturally ventilated");
Check(r.Plan.Rows.Single(x=>x.ZoneId=="Z03").Lighting.Contains("StandardIncandescent"),"one office receives old-light override",r.Plan.Rows.Single(x=>x.ZoneId=="Z03").Lighting);
Check(r.Plan.Rows.Where(x=>x.ZoneId!="Z03").All(x=>x.Lighting.Contains("LedUnspecified")),"all remaining zones inherit new lighting");
Check(r.Plan.Rows.All(x=>x.Heating=="District heating"),"building-wide heating inherited by every zone");
Check(r.Systems.Heating.Count>0&&r.Systems.Heating.SelectMany(x=>x.Data?.ZoneIds??Array.Empty<ZoneId>()).Select(x=>x.Value).Distinct().Count()==10,"heating materialization owns all ten zones");
Check(r.Systems.Cooling.SelectMany(x=>x.Data?.ZoneIds??Array.Empty<ZoneId>()).Select(x=>x.Value).OrderBy(x=>x).SequenceEqual(cooled.ZoneIds.OrderBy(x=>x)),"cooling physical ownership matches COOLED set");
var mechanicalIds=r.Systems.Rlt.SelectMany(x=>x.Data?.ZoneIds??Array.Empty<ZoneId>()).Select(x=>x.Value).Distinct().OrderBy(x=>x).ToArray();
Check(mechanicalIds.SequenceEqual(mechVent.ZoneIds.OrderBy(x=>x)),"RLT physical ownership matches MECH_VENT set",string.Join(",",mechanicalIds));
Check(r.Systems.Lighting.Count==10,"lighting materialized per zone");
Check(r.Systems.Lighting.Single(x=>x.Definition!.H5059.ZoneId.Value=="Z03").Definition!.H5059.LampType==H5059LampType.StandardIncandescent,"old lamp bound to selected analytical zone");

// Same-property equal-priority disagreement is deliberately fail-closed.
var a=Set("A","Z01"); var b=Set("B","Z01");
var conflict=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,new[]{O(a,cooling:Preset("Cooling","AIR_COOLED_ROOM_COMPRESSION"),priority:10),O(b,cooling:Preset("Cooling","DISTRICT_COOLING"),priority:10)});
Check(!conflict.Ready,"same-property equal-priority conflict fails closed");
Check(conflict.Diagnostics.Any(x=>x.Code=="EAW-STAGEG-ASSIGN-040"),"conflict diagnostic code emitted");

// Higher priority deliberately resolves same-property overlap.
var priority=ZoneAssignmentRuntime.Resolve(model,officeUse,defaults,newLights,new[]{O(a,cooling:Preset("Cooling","AIR_COOLED_ROOM_COMPRESSION"),priority:1),O(b,cooling:Preset("Cooling","DISTRICT_COOLING"),priority:2)});
Check(priority.Ready,"higher-priority same-property override resolves deterministically",string.Join(" | ",priority.Diagnostics.Where(x=>x.Severity=="Error").Select(x=>x.Message)));
Check(priority.Plan.Rows.Single(x=>x.ZoneId=="Z01").Cooling=="District cooling","higher priority wins");

// Hotfix24/Repair11 Zone Manager is self-contained: mandatory defaults exist computationally,
// but a fresh editor starts with no active row. Default remains explicitly selectable/editable.
var manager=new ZoneManagerComponent();
var managerDa=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(managerDa);
var freshManagerSet=(EawZoneSet)managerDa.Data[3]!;
Check(freshManagerSet.Name=="NONE"&&((System.Collections.IEnumerable)managerDa.Data[2]!).Cast<object?>().Count()==0,"Zone Manager starts with no editor-active set");
Check(((string)managerDa.Data[4]!).Contains("Office 01")&&((string)managerDa.Data[4]!).Contains("Corridor 01"),"Zone Manager table exposes human-readable zones");
var managerPlan=(EawZoneAssignmentPlan)managerDa.Data[0]!;
Check(!managerPlan.IsPlaceholder&&managerPlan.Systems is not null&&!managerPlan.Systems.IsPlaceholder,"Zone Manager directly emits calculation-ready Assignment Plan");
Check(managerPlan.Rows.All(x=>x.UseProfileId=="HOTEL"),"Functional > Default uses canonical AT2025 HOTEL fallback while editor selection is inactive");
Check(managerPlan.Rows.All(x=>x.Heating=="District heating"&&x.Cooling=="Air-cooled room compression"&&x.Ventilation=="Natural ventilation"),"Systems > Default resolves canonical H/C/V baseline");

var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
typeof(ZoneManagerComponent).GetMethod("ActivateSet",flags)!.Invoke(manager,new object[]{"Default"});
var activeDefaultDa=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(activeDefaultDa);
var activeDefaultSet=(EawZoneSet)activeDefaultDa.Data[3]!;
Check(activeDefaultSet.Name=="Default"&&activeDefaultSet.ZoneIds.Count==10,"Functional Default can be explicitly activated after starting inactive");

typeof(ZoneManagerComponent).GetMethod("SetProfile",flags)!.Invoke(manager,new object[]{"WG_3_9"});
var editedDefaultDa=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(editedDefaultDa);
Check(((EawZoneAssignmentPlan)editedDefaultDa.Data[0]!).Rows.All(x=>x.UseProfileId=="WG_3_9"),"explicitly active Functional Default profile is editable");
typeof(ZoneManagerComponent).GetMethod("SetProfile",flags)!.Invoke(manager,new object[]{"HOTEL"});

// Default can be deactivated as an editor selection without removing fallback ownership.
typeof(ZoneManagerComponent).GetMethod("DeactivateActiveSet",flags)!.Invoke(manager,null);
var deactivatedDa=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(deactivatedDa);
var deactivatedSet=(EawZoneSet)deactivatedDa.Data[3]!;
Check(deactivatedSet.Name=="NONE"&&((System.Collections.IEnumerable)deactivatedDa.Data[2]!).Cast<object?>().Count()==0,"Deactivate active set keeps Functional Default unselected instead of immediately reactivating it");
Check(((EawZoneAssignmentPlan)deactivatedDa.Data[0]!).Rows.All(x=>x.UseProfileId=="HOTEL"),"deactivating Default does not remove HOTEL fallback functional ownership");

// Systems Default follows the same editor semantics: inactive initially in Systems mode, but
// explicitly selectable and its building-wide service templates remain editable.
typeof(ZoneManagerComponent).GetMethod("SetMode",flags)!.Invoke(manager,new object[]{"Systems"});
typeof(ZoneManagerComponent).GetMethod("ActivateSet",flags)!.Invoke(manager,new object[]{"Default"});
typeof(ZoneManagerComponent).GetMethod("SetSystemService",flags)!.Invoke(manager,new object[]{"Heating","NOT_INSTALLED"});
var noHeatDa=new GH_TestDataAccess().WithInput(0,model);
manager.TestSolve(noHeatDa);
var noHeatPlan=(EawZoneAssignmentPlan)noHeatDa.Data[0]!;
Check(!noHeatPlan.IsPlaceholder&&noHeatPlan.Systems is not null&&!noHeatPlan.Systems.IsPlaceholder,"Heating NOT_INSTALLED remains calculation-ready in Zone Manager",string.Join(" | ",((EawDiagnosticsGoo)noHeatDa.Data[9]!).Value.Entries.Where(x=>x.Severity=="Error").Select(x=>x.Message)));
Check(noHeatPlan.Rows.All(x=>x.Heating=="Not installed")&&noHeatPlan.Systems!.Dhw.Count==0,"Heating NOT_INSTALLED cascades Default DHW away from SAME_AS_HEATING");
Check(((string)noHeatDa.Data[5]!).Contains("DHW: Not installed")||((string)noHeatDa.Data[5]!).Contains("DHW=Not installed")||((string)noHeatDa.Data[5]!).Contains("DHW:NOT_INSTALLED")||((string)noHeatDa.Data[5]!).Contains("DHW=NOT_INSTALLED"),"Zone Manager report exposes cascaded DHW state",(string)noHeatDa.Data[5]!);

// Hotfix25: renewables are building-level Zone Manager inputs and are preserved by Assignment Plan Systems.
var st=new EawSolarThermalSystem("test solar","st-fp",false);
var pv=new EawPhotovoltaicSystem("test pv","pv-fp",false);
var renewDa=new GH_TestDataAccess().WithInput(0,model).WithInput(1,new[]{st}).WithInput(2,new[]{pv});
manager.TestSolve(renewDa);
var renewPlan=(EawZoneAssignmentPlan)renewDa.Data[0]!;
Check(renewPlan.Systems!.SolarThermal.Count==1&&renewPlan.Systems.Photovoltaic.Count==1,"Zone Manager Assignment Plan carries Solar Thermal and Photovoltaic inputs");

// Automatic split storeys may legitimately contain more than one analytical zone sharing the same level ExternalKey.
// Zone Manager must not assume that ExternalKey/display text is globally unique.
var duplicateExternalModel=new BuildingModelSnapshot
{
    ModelId="STAGE-G-DUPLICATE-EXTERNAL-KEY",
    IsValid=true,
    Zones=new[]
    {
        new ZoneRecord{ZoneId="DZ01",BuildingId="B1",StoreyId="S09",LevelIndex=9,ComponentIndex=0,ExternalKey="BLD_TEST_L09",FloorAreaM2=100,VolumeM3=300},
        new ZoneRecord{ZoneId="DZ02",BuildingId="B1",StoreyId="S09",LevelIndex=9,ComponentIndex=1,ExternalKey="BLD_TEST_L09",FloorAreaM2=80,VolumeM3=240}
    }
};
var duplicateRefs=duplicateExternalModel.Zones.Select(z=>EawZoneReference.From(duplicateExternalModel,z)).ToArray();
Check(duplicateRefs.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==2,"duplicate automatic-storey ExternalKeys receive unique display names",string.Join(" | ",duplicateRefs.Select(x=>x.Name)));
var duplicateManagerDa=new GH_TestDataAccess().WithInput(0,duplicateExternalModel);
new ZoneManagerComponent().TestSolve(duplicateManagerDa);
Check(((System.Collections.IEnumerable)duplicateManagerDa.Data[1]!).Cast<object?>().Count()==2,"Zone Manager accepts duplicate level ExternalKeys without dictionary collision");
Check(((string)duplicateManagerDa.Data[4]!).Contains("BLD_TEST_L09 · Zone 01")&&((string)duplicateManagerDa.Data[4]!).Contains("BLD_TEST_L09 · Zone 02"),"Zone Manager table disambiguates split-storey zone names",(string)duplicateManagerDa.Data[4]!);

if(fails.Count>0){foreach(var f in fails)Console.Error.WriteLine(f);Environment.Exit(1);} 
Console.WriteLine($"STAGE G G1 ZONE AUTHORING / ASSIGNMENTS TESTS PASS: {checks} checks");
