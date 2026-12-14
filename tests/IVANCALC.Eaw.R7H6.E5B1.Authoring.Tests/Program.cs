using System.Reflection;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
var n=0;
void Check(bool condition,string title){if(!condition)throw new Exception("FAIL: "+title);n++;Console.WriteLine("PASS: "+title);}
void Reject(Action a,string title){try{a();}catch(InvalidOperationException e) when(e.Message.Contains("HOLD")){Check(true,title);return;}throw new Exception("FAIL: "+title);}
const string evidence="MODEL:E5B1_FIXTURE";
string Row(string id,string zones)=>$"{id}|{evidence}|{zones}|1.2|0.000279|0.68|500|400|0.6|0.65|0.8|0.3|true|CO2_HYSTERESIS|1000|800|0.7|-3|VERIFIED_BYPASS|{evidence}";
var frost="|true|0.4|0.1|0.3|0.5|MODEL:DEFROST_TEST";
var a=Row("AHU-A","Z1,Z2");var b=Row("AHU-B","Z3,Z4");
Check(!H.ParseZoneManager(a)[0].Plant.RecoveryLiquidDrainVerified,"legacy 20 fields unchanged");
Check(H.ParseZoneManager(a+"|true")[0].Plant.RecoveryLiquidDrainVerified,"drainage explicitly authored");
Check(H.ParseZoneManager(a+"|false")[0].Plant.PredictiveFrost is null,"no inferred frost");
var ahuText=a+frost+";"+b+"|true";var ahus=H.ParseZoneManager(ahuText);
Check(ahus.Count==2&&ahus[0].Plant.PredictiveFrost?.ElectricDefrostKw==.5&&ahus[1].Plant.PredictiveFrost is null,"two independent recovery passports");
Reject(()=>H.ParseZoneManager(a+frost.Replace("|true|","|false|")),"predictive frost without drain");
Reject(()=>H.ParseZoneManager(a+frost.Replace("|0.3|","|0.05|")),"ice capacity below trigger");
Reject(()=>H.ParseZoneManager(a+frost.Replace("MODEL:DEFROST_TEST","UNVERIFIED")),"unsupported frost provenance");
Reject(()=>H.ParseZoneManager(a+"|true|0.4"),"incomplete frost passport");
Reject(()=>H.ParseZoneManager(a+"|maybe"),"invalid drain flag");
Reject(()=>H.ParseZoneManager(a+";"+a),"duplicate AHU ID");
Reject(()=>H.ParseZoneManager(a+";"+Row("AHU-B","Z2,Z3")),"overlapping zone owners");
J.FrozenNetwork Net(string id,string z1,string z2)=>new(id,evidence,
    new J.Node[]{new("O",J.NodeKind.OutsideReference),new("MIX",J.NodeKind.Duct),new("SUP",J.NodeKind.Duct),new("Z1N",J.NodeKind.Zone,z1),new("Z2N",J.NodeKind.Zone,z2),new("RET",J.NodeKind.Duct),new("EXH",J.NodeKind.Duct)},
    new J.Duct[]{new("OA","O","MIX",J.PathKind.OutsideIntake,4000,1,evidence),new("REC","RET","MIX",J.PathKind.Recirculation,2500,.7,evidence),new("VAV1","SUP","Z1N",J.PathKind.TerminalVav,6000,1,evidence),new("VAV2","SUP","Z2N",J.PathKind.TerminalVav,8000,1,evidence),new("RETURN1","Z1N","RET",J.PathKind.Return,5000,1,evidence),new("RETURN2","Z2N","RET",J.PathKind.Return,5000,1,evidence),new("EXHAUST","EXH","O",J.PathKind.Exhaust,3000,1,evidence)},
    new J.Fan[]{new("SUPF","MIX","SUP",J.FanMode.FanCurve,500,800,800,.70,.20,1,1400,evidence),new("EXF","RET","EXH",J.FanMode.FanCurve,300,800,800,.65,.20,1,1400,evidence)},"OA","REC","SUPF","EXF",evidence);
var netA=Net("AHU-A","Z1","Z2");var netB=Net("AHU-B","Z3","Z4");
var networkText=JsonSerializer.Serialize(new[]{netA,netB});var nets=J.ParseZoneManagerInventory(networkText);
Check(J.ParseZoneManagerInventory(null).Count==0,"absent network inventory");
Check(J.ParseZoneManagerInventory(JsonSerializer.Serialize(netA)).Single().AhuId=="AHU-A","legacy single object");
Check(nets.Count==2,"two independently persisted graphs");
Reject(()=>J.ParseZoneManagerInventory(JsonSerializer.Serialize(new[]{netA,netA})),"duplicate graph owner");
Reject(()=>J.ParseZoneManagerInventory(JsonSerializer.Serialize(new[]{netA,Net("AHU-B","Z2","Z3")})),"overlapping network zone");
Reject(()=>J.ParseZoneManagerInventory("["),"invalid JSON");
Reject(()=>J.ParseZoneManagerInventory("null"),"invalid root");
var zones=new[]{"Z1","Z2","Z3","Z4"};var co2Text=string.Join(";",zones.Select(z=>$"{z}|250|1.2|800|{evidence}"));var co2=I.ParseZoneManagerZones(co2Text);
Check(J.InspectZoneManagerInventory(ahus,nets,co2,zones).Count==0,"complete static AHU graph");
Check(J.InspectZoneManagerInventory(ahus,[netA],co2,zones).Any(x=>x.Contains("AHU-B")),"missing graph diagnosed");
Check(J.InspectZoneManagerInventory(ahus,[netA,netB with {EquipmentSource="MODEL:OTHER"}],co2,zones).Any(x=>x.Contains("identity")),"foreign equipment source diagnosed");
Check(J.InspectZoneManagerInventory(ahus,nets,co2.Take(3).ToArray(),zones).Any(x=>x.Contains("Missing CO2")),"missing zone mass diagnosed");
Check(J.InspectZoneManagerInventory(ahus,nets,co2,zones.Append("Z5").ToArray()).Any(x=>x.Contains("Z5")),"incomplete D9 roster diagnosed");
Check(J.InspectZoneManagerInventory([],nets,co2,zones).Any(x=>x.Contains("no AHU owner")),"orphan networks diagnosed");
var model=new BuildingModelSnapshot {ModelId="E5B1",IsValid=true,Zones=zones.Select((z,i)=>new ZoneRecord{ZoneId=z,BuildingId="B",StoreyId="S",LevelIndex=0,ComponentIndex=i,ExternalKey=z,SourceGroup="TEST",FloorAreaM2=100,VolumeM3=250}).ToArray()};
EawZoneAssignmentPlan Solve(ZoneManagerComponent c){var da=new GH_TestDataAccess().WithInput(0,model);c.TestSolve(da);return (EawZoneAssignmentPlan)da.Data[0]!;}
void Call(ZoneManagerComponent c,string method,object? value)=>typeof(ZoneManagerComponent).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(c,new[]{value});
var manager=new ZoneManagerComponent();_=Solve(manager);Call(manager,"SetNativeAhuInventory",ahuText);Call(manager,"SetNativeNetworkInventory",networkText);Call(manager,"SetNativeCo2ZoneInventory",co2Text);
var plan=Solve(manager);Check(plan.Systems?.NativeAhus.Count==2&&plan.Systems.NativeAirNetworks.Count==2&&plan.Systems.NativeCo2Zones.Count==4,"Zone Manager exports full typed roster");
Check(plan.Systems?.NativeAhus[0].Plant.PredictiveFrost?.ElectricDefrostKw==.5,"frost contract reaches assignment plan");
var restored=new ZoneManagerComponent();_=Solve(restored);Call(restored,"SetNativeAhuInventory",ahuText);Call(restored,"SetNativeNetworkInventory",networkText);Call(restored,"SetNativeCo2ZoneInventory",co2Text);var replay=Solve(restored);
Check(replay.Systems?.NativeAirNetworks.Count==2&&replay.Systems.NativeAhus[0].Plant.PredictiveFrost?.ElectricDefrostKw==.5,"typed multi-AHU and frost source replay");
Check(plan.Systems?.ValueFingerprint==replay.Systems?.ValueFingerprint,"static systems fingerprint survives source replay");
Call(restored,"SetNativeAhuInventory",ahuText.Replace("|0.5|MODEL:DEFROST_TEST","|0.6|MODEL:DEFROST_TEST"));
var modified=Solve(restored);Check(modified.Systems?.ValueFingerprint!=replay.Systems?.ValueFingerprint,"frost rating change invalidates systems fingerprint");
try {Call(restored,"SetNativeNetworkInventory",JsonSerializer.Serialize(netA with {EquipmentSource="MODEL:FOREIGN"}));throw new Exception("accepted invalid network");}
catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException e&&e.Message.Contains("HOLD")){Check(true,"wrong network owner rejected transactionally");}
Check(Solve(restored).Systems?.NativeAirNetworks.Count==2,"rejected edit preserves previous network inventory");
Call(restored,"SetPumpInventory","P1|HYDRAULIC_PUMP:P1|C1|Heating|Z1|0.0001|10000|0.02|SOURCE_EXPLICIT|H5056/P1|ZONE_MANAGER:PHYSICAL:P1|FROZEN:E5B1");
Call(restored,"SetHydraulicInventory","PUMP|P1|2|H5056:FIXTURE|HYDRAULIC_NETWORK:FIXTURE|FLUID|VARIABLE_SPEED_QUADRATIC_FULL_HOUR_WHEN_DEMANDED|FROZEN:E5B1;CIRCUIT|P1|C1|10|998|4186|ZONE_MANAGER:FIXTURE");
Call(restored,"SetPumpRoutingInventory","P1|HYDRAULIC_NETWORK:FIXTURE|");
var pumpPlan=Solve(restored);Check(pumpPlan.Systems?.FrozenPumps.Single().PumpId=="P1"&&pumpPlan.Systems.PumpControls.Count==1&&pumpPlan.Systems.CircuitControls.Count==1&&pumpPlan.Systems.PumpRoutings.Count==1,"frozen pump, control, circuit physics and routing survive Stage D/G");
Check(pumpPlan.Systems?.ValueFingerprint!=modified.Systems?.ValueFingerprint,"pump roster bound to systems fingerprint");
Console.WriteLine($"E5B1 authoring: {n}/{n} PASS");
