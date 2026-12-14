using System.Reflection;
using System.Collections;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;

var count=0;
void Check(bool success,string name){count++;if(!success)throw new Exception($"Stage4A FAILURE #{count}: {name}");}
void Reject(Action a,string token){bool matched=false;try{a();}catch(InvalidOperationException e){matched=e.Message.Contains(token,StringComparison.Ordinal);}Check(matched,"reject "+token);}
var zones=new[]{"Z01","Z02"};
var off=new EawEn15316Part2EmissionAuthoring();
Check(off.Mode=="OFF","opt-out by default");
Check(off.MissingFields(zones).Count==0,"OFF no required fields");
Check(off.Freeze("HEATING",zones,"TEST") is null,"OFF never frozen");
var pending=off with {Mode="PREPARE"};
Check(pending.Freeze("HEATING",zones,"TEST") is null,"partial cannot freeze");
Check(pending.MissingFields(zones).Contains("AuthorityReference"),"authority required");
Check(pending.MissingFields(zones).Contains("RoomHeightByZone[Z01]"),"height for first zone required");
Check(pending.MissingFields(zones).Contains("RoomHeightByZone[Z02]"),"height for second zone required");
Check(pending.MissingFields(zones).Contains("AuxiliaryOwnership"),"aux ownership required");
EawEn15316Part2EmissionAuthoring Complete()=> new(){
 Mode="PREPARE",Method="HOURLY",Applicability="LOW_HEIGHT",DataBasis="ANNEX_B_INFORMATIVE",
 AuthorityReference="BS EN 15316-2:2017 Annex B INFORMATIVE user-selected",EmitterCategory="radiator",
 ControllerCategory="pi_controller",AutomationCategory="standalone",HydraulicCategory="two_pipe_dynamic_per_emitter",
 RoomHeightByZone="Z01|3.0;Z02|4.0",AuxiliaryOwnership="NONE"};
var good=Complete();
Check(good.MissingFields(zones).Count==0,"all static authoring fields present");
var frozen=good.Freeze("HEATING",zones,"ZONE_MANAGER:TEST")!;
Check(frozen is not null,"frozen snapshot created");
Check(frozen!.Service=="HEATING","heating service");
Check(frozen.Method=="HOURLY","hourly method retained");
Check(frozen.Applicability=="LOW_HEIGHT","low-height branch");
Check(frozen.DataBasis=="ANNEX_B_INFORMATIVE","Annex B opt-in informative");
Check(frozen.AuthorityReference.Contains("2017"),"edition/provenance retained");
Check(frozen.EmitterCategory=="radiator","emitter identity");
Check(frozen.ControllerCategory=="pi_controller","controller identity");
Check(frozen.AutomationCategory=="standalone","automation identity");
Check(frozen.HydraulicCategory.StartsWith("two_pipe"),"hydraulic category retained");
Check(frozen.ZoneHeights.Count==2,"2 zone heights");
Check(frozen.ZoneHeights[1].ZoneId=="Z02"&&frozen.ZoneHeights[1].HeightMetres==4,"4 m exact boundary requires selected low branch");
Check(frozen.CoolingSignStatus=="NOT_APPLICABLE","heating has no cooling ambiguity");
Check(frozen.Readiness.StartsWith("STATIC_FROZEN_ONLY"),"not ready for numeric dispatch");
Check(frozen.PhysicalEnergyLedgerOwnership=="EN15316_1_STAGE3C_UNCHANGED","ownership of physical energy");
Check(frozen.NormativeEnergyLedgerOwnership=="EN15316_2_STAGE4B_NOT_EXECUTABLE","numerical energy ledger not enabled");
Check(frozen.Source.StartsWith("ZONE_MANAGER"),"provenance from Zone Manager");
Check(!frozen.GetType().GetProperties().Any(p=>p.Name is "EmissionLossKwh" or "HeatingInputKwh"),"no fake numerical loss outputs");
var cooling=(good with {DataBasis="PRODUCT",AuthorityReference="MANUFACTURER TEST 42",Method="MONTHLY_YEARLY"}).Freeze("COOLING",zones,"ZONE_MANAGER:TEST")!;
Check(cooling.Service=="COOLING","cooling service freeze");
Check(cooling.CoolingSignStatus.StartsWith("UNRESOLVED"),"cooling sign adjudication required");
Check(cooling.Method=="MONTHLY_YEARLY","monthly method supported for static frozen");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|4.1"}).Freeze("HEATING",zones,"TEST"),"4A-007");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|3.9",Applicability="LARGE_ROOM"}).Freeze("HEATING",zones,"TEST"),"4A-007");
Reject(()=> (good with {Applicability="LARGE_ROOM"}).Freeze("HEATING",zones,"TEST"),"4A-007");
Reject(()=> (good with {RoomHeightByZone="Z01|4;Z02|4",Applicability="LARGE_ROOM"}).Freeze("INVALID",zones,"TEST"),"4A-004");
Check((good with {RoomHeightByZone="Z01|4;Z02|4",Applicability="LARGE_ROOM"}).Freeze("HEATING",zones,"TEST")!.Applicability=="LARGE_ROOM","4m large-room choice valid");
Check((good with {DataBasis="UNDECLARED"}).Freeze("HEATING",zones,"TEST") is null,"no automatic basis");
Check((good with {AuthorityReference=""}).Freeze("HEATING",zones,"TEST") is null,"no automatic source reference");
Check((good with {AuxiliaryOwnership="UNDECLARED"}).Freeze("HEATING",zones,"TEST") is null,"no automatic auxiliary owner");
Check((good with {AuxiliaryOwnership="EN15316_2"}).Freeze("HEATING",zones,"TEST") is null,"auxiliary device ID mandatory");
Check((good with {AuxiliaryOwnership="EN15316_2",AuxiliaryDeviceId="MOTOR-1"}).Freeze("HEATING",zones,"TEST")!.AuxiliaryDeviceId=="MOTOR-1","unique emission motor identity");
Check((good with {DataBasis="NATIONAL_REGIONAL",AuthorityReference="OENORM AUSTRIA"}).Freeze("HEATING",zones,"TEST") is null,"national basis without jurisdiction unresolved");
Check((good with {DataBasis="NATIONAL_REGIONAL",AuthorityReference="OENORM AUSTRIA",Jurisdiction="AT"}).Freeze("HEATING",zones,"TEST")!.Jurisdiction=="AT","national provenance and jurisdiction");
Reject(()=> (good with {DataBasis="ANNEX_B_INFORMATIVE",AuthorityReference="Annex B"}).Freeze("HEATING",zones,"TEST"),"4A-008");
Check((good with {EmitterCategory=""}).Freeze("HEATING",zones,"TEST") is null,"emitter not guessed from H5056");
Check((good with {ControllerCategory=""}).Freeze("HEATING",zones,"TEST") is null,"controller not guessed from C4");
Check((good with {AutomationCategory=""}).Freeze("HEATING",zones,"TEST") is null,"automation not guessed from functional schedules");
Check((good with {HydraulicCategory=""}).Freeze("HEATING",zones,"TEST") is null,"hydraulic class not guessed from pipe topology");
Check((good with {RoomHeightByZone="Z01|3"}).Freeze("HEATING",zones,"TEST") is null,"per-zone height missing");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|4;Z03|3"}).Freeze("HEATING",zones,"TEST"),"4A-003");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z01|3;Z02|4"}).Freeze("HEATING",zones,"TEST"),"4A-010");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|NaN"}).Freeze("HEATING",zones,"TEST"),"4A-010");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|0"}).Freeze("HEATING",zones,"TEST"),"4A-010");
Reject(()=> (good with {RoomHeightByZone="Z01|3;Z02|3,5"}).Freeze("HEATING",zones,"TEST"),"4A-010");
Reject(()=> (good with {DeclaredTemperatureVariationK=-1,VariationSourceReference="P"}).Freeze("HEATING",zones,"TEST"),"4A-006");
Reject(()=> (good with {DeclaredTemperatureVariationK=double.NaN,VariationSourceReference="P"}).Freeze("HEATING",zones,"TEST"),"4A-006");
Check((good with {DeclaredTemperatureVariationK=0.6}).Freeze("HEATING",zones,"TEST") is null,"variation requires provenance");
Check((good with {DeclaredTemperatureVariationK=0.6,VariationSourceReference="PRODUCT SPEC"}).Freeze("HEATING",zones,"TEST")!.DeclaredTemperatureVariationK==0.6,"source-declared variation frozen separately");
Reject(()=> (good with {Method="DAILY"}).Freeze("HEATING",zones,"TEST"),"4A-005");
Reject(()=> (good with {DataBasis="MADE_UP"}).Freeze("HEATING",zones,"TEST"),"4A-005");
Reject(()=> (good with {AuxiliaryOwnership="MIXED"}).Freeze("HEATING",zones,"TEST"),"4A-005");
Reject(()=> (good with {Mode="UNKNOWN"}).Freeze("HEATING",zones,"TEST"),"4A-001");
Reject(()=> good.Freeze("HEATING",Array.Empty<string>(),"TEST"),"4A-002");
Reject(()=> good.Freeze("HEATING",zones,""),"4A-009");
Check((good with {RoomHeightByZone="Z01|3;Z02|4"}).Fingerprint != (good with {RoomHeightByZone="Z01|3;Z02|3.9"}).Fingerprint,"height invalidates fingerprint");
Check(good.Fingerprint!=(good with {Method="MONTHLY_YEARLY"}).Fingerprint,"method invalidates fingerprint");
Check(good.Fingerprint!=(good with {DataBasis="PRODUCT"}).Fingerprint,"normative basis invalidates fingerprint");
Check(good.Fingerprint!=(good with {EmitterCategory="ceiling"}).Fingerprint,"emission category invalidates fingerprint");
var collisionA=good with {EmitterCategory="A|B",ControllerCategory="C"};
var collisionB=good with {EmitterCategory="A",ControllerCategory="B|C"};
Check(collisionA.Fingerprint!=collisionB.Fingerprint,"length-prefixed fingerprint is unambiguous across user-controlled delimiters");
Check(good.Fingerprint!=(good with {AuthorityReference="another edition"}).Fingerprint,"source reference invalidates fingerprint");
Check(good.Fingerprint!=(good with {AuxiliaryOwnership="EXTERNAL"}).Fingerprint,"auxiliary owner invalidates fingerprint");
var json=JsonSerializer.Serialize(good);
var roundtrip=JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>(json)!;
Check(roundtrip.Fingerprint==good.Fingerprint,"GH JSON static snapshot round trip");
Check(JsonSerializer.Deserialize<EawEn15316Part2EmissionAuthoring>("{}")!.Mode=="OFF","legacy GH defaults to OFF");
var initial=new EawPhysicalServiceCustomization("Heating",null,null,null,"TEST");
Check(!initial.HasOverrides,"old physical customization remains opt out");
Check(!(initial with {En15316Part2Authoring=off}).HasOverrides,"OFF unchanged");
Check((initial with {En15316Part2Authoring=good}).HasOverrides,"PREPARE triggers assignment freeze");
Check(initial.Fingerprint != (initial with {En15316Part2Authoring=good}).Fingerprint,"frozen customization fingerprint");
Check((initial with {En15316Part2Authoring=good}).Fingerprint != (initial with {En15316Part2Authoring=good with {Method="MONTHLY_YEARLY"}}).Fingerprint,"configuration cache invalidation");
// Verify actual Zone Manager -> assignment plan, without changing C4 or H505x paths.
var model=new BuildingModelSnapshot {ModelId="EN2-4A",IsValid=true,Zones=new[]{
 new ZoneRecord {ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=95,VolumeM3=285,ExternalKey="Z01"},
 new ZoneRecord {ZoneId="Z02",BuildingId="B",StoreyId="S",FloorAreaM2=90,VolumeM3=360,ExternalKey="Z02"}}};
var manager=new ZoneManagerComponent();
manager.TestSolve(new GH_TestDataAccess().WithInput(0,model));
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
void Call(string n,params object?[] arguments)=>typeof(ZoneManagerComponent).GetMethod(n,flags)!.Invoke(manager,arguments);
Call("SetMode","Systems");Call("ActivateSet","Default");
var sets=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(manager)!;
var selected=sets.Cast<object>().Single(x=>(string)x.GetType().GetProperty("Name")!.GetValue(x)! == "Default");
EawPhysicalServiceCustomization? Customization(string svc)=>(EawPhysicalServiceCustomization?)
 typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(manager,new object[]{selected,svc});
Check(Customization("Heating")?.En15316Part2Authoring?.Mode is not "PREPARE","default GH has EN2 OFF");
Check(Customization("Cooling")?.En15316Part2Authoring?.Mode is not "PREPARE","default cooling EN2 OFF");
Call("SetEn2Field","Heating","Mode","PREPARE");
Check(Customization("Heating")?.En15316Part2Authoring?.Mode=="PREPARE","Zone Manager UI opt in");
var empty=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(empty);
var emptyPlan=(EawZoneAssignmentPlan)empty.Data[0]!;
Check(emptyPlan.Systems!.Heating.All(h=>h.Data?.Emission?.FrozenEn15316Part2Emission is null),"partial data never freezes actual assignment");
var paramRows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(manager,new object[]{"Heating","Emission"})!;
var keys=paramRows.Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToHashSet();
foreach(var key in new[]{"Mode","Method","Applicability","DataBasis","AuthorityReference","Jurisdiction",
 "EmitterCategory","ControllerCategory","AutomationCategory","HydraulicCategory","RoomHeightByZone",
 "AuxiliaryOwnership","AuxiliaryDeviceId","DeclaredTemperatureVariationK","VariationSourceReference","Readiness"})
 Check(keys.Contains("HeatingEn2"+key),"Zone Manager exposes field "+key);
foreach(var prop in typeof(EawEn15316Part2EmissionAuthoring).GetProperties())
{
 if(prop.Name is "Fingerprint" or "Mode" or "DeclaredTemperatureVariationK")continue;
 if(prop.PropertyType!=typeof(string))continue;
 var val=(string)prop.GetValue(good)!;
 Call("SetEn2Field","Heating",prop.Name,val);
}
var complete=Customization("Heating")!;
Check(complete.En15316Part2Authoring!.MissingFields(zones).Count==0,"UI authoring complete");
var run=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(run);
var plan=(EawZoneAssignmentPlan)run.Data[0]!;
var snapshot=plan.Systems!.Heating.Select(x=>x.Data?.Emission?.FrozenEn15316Part2Emission).FirstOrDefault(x=>x is not null);
Check(snapshot is not null,"Zone Manager -> Heating emission frozen in live assignment");
Check(snapshot!.ZoneHeights.Count==2,"both zone heights in real system");
Check(snapshot!.CoolingSignStatus=="NOT_APPLICABLE","no signed cooling logic attached to heating");
Check(plan.Systems.Heating.All(h=>h.Data?.Emission?.FrozenEn15316C4Emission is null),"C4 remains OFF");
Call("SetEn2Field","Heating","EmitterCategory","new_radiator_test");
var run2=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(run2);
var plan2=(EawZoneAssignmentPlan)run2.Data[0]!;
var changed=plan2.Systems!.Heating.Select(x=>x.Data?.Emission?.FrozenEn15316Part2Emission).First(x=>x is not null)!;
Check(changed.EmitterCategory=="new_radiator_test","editing invalidates freeze");
Check(snapshot.EmitterCategory=="radiator","old snapshot remains unchanged");
Call("SetEn2Field","Heating","Mode","OFF");
var run3=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(run3);
var offPlan=(EawZoneAssignmentPlan)run3.Data[0]!;
Check(offPlan.Systems!.Heating.All(x=>x.Data?.Emission?.FrozenEn15316Part2Emission is null),"disabled contract does not survive in active assignment");
Check(offPlan.Systems.Heating.Count>0,"legacy H5056 remains configured");
// Confirm UI cooling independent, no shared heating mutation.
Call("SetEn2Field","Cooling","Mode","PREPARE");
Check(Customization("Heating")?.En15316Part2Authoring?.Mode is not "PREPARE","cooling opt-in does not activate heating");
Check(Customization("Cooling")?.En15316Part2Authoring?.Mode=="PREPARE","cooling per-service separate authoring");
var coolRows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(manager,new object[]{"Cooling","Emission"})!;
Check(coolRows.Cast<object>().Any(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)! == "CoolingEn2Readiness"),"cooling editor exposes readiness");
// Independent cooling path must freeze without activating an executable cooling formula.
Call("SetSystemService","Cooling","WATER_COOLED_CENTRAL_COMPRESSION");
var coolingDraft=good with {DataBasis="PRODUCT",AuthorityReference="Manufacturer declaration / 2017 edition",Method="MONTHLY_YEARLY"};
foreach(var p in typeof(EawEn15316Part2EmissionAuthoring).GetProperties())
{
 if(p.Name is "Fingerprint" or "Mode" or "DeclaredTemperatureVariationK")continue;
 if(p.PropertyType==typeof(string))Call("SetEn2Field","Cooling",p.Name,(string)p.GetValue(coolingDraft)!);
}
var coldRun=new GH_TestDataAccess().WithInput(0,model);manager.TestSolve(coldRun);
var coldPlan=(EawZoneAssignmentPlan)coldRun.Data[0]!;
Check(coldPlan.Systems!.Cooling.Count>0,"installed cooling system produced");
var cooled=coldPlan.Systems.Cooling.Select(c=>c.Data?.FrozenEn15316Part2Emission).FirstOrDefault(x=>x is not null);
Check(cooled is not null,"Zone Manager -> cooling data frozen");
Check(cooled!.Service=="COOLING","cooling service not relabeled heating");
Check(cooled.CoolingSignStatus.StartsWith("UNRESOLVED"),"cooling sign must not execute");
Check(coldPlan.Systems.Heating.All(h=>h.Data?.Emission?.FrozenEn15316Part2Emission is null),"cooling independent of heating");
Console.WriteLine($"EN15316-2 Stage 4A Frozen Emission PASS: {count}/{count}");
