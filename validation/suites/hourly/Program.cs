using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Analysis.Contracts;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.En16798;
using IVANCALC.Epb.Core.Building;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Occupancy;
using System.Reflection;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Roster=IVANCALC.Eaw.Grasshopper.Runtime.AhuSourceRegistry;
using Rlt=IVANCALC.Eaw.Grasshopper.Runtime.AhuOnlyCoolingBinding;
using Settle=IVANCALC.Eaw.Grasshopper.Runtime.AhuEnergySettlement;
using IVANCALC.Epb.Iso52016;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using E=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
using VC=IVANCALC.Eaw.BuildingIntegration.AhuVavControl;
using C=IVANCALC.Eaw.BuildingIntegration.CavCalendar;
using Group=IVANCALC.Eaw.Grasshopper.Runtime.AhuGroup;
const int annual=8760,init=744;const string source="MODEL:HF7HF4:independent mixed AHU fixture";
var opt=new JsonSerializerOptions();opt.Converters.Add(new JsonStringEnumConverter());
var raw=JsonSerializer.Deserialize<J.FrozenNetwork>(File.ReadAllText(args[0]),opt)!;
var cav=raw with{AhuId="CAV",Ducts=raw.Ducts.Select(d=>d.Id=="REC"?d with{DesignOpening=0}:d.Id=="VAV2"?d with{ResistancePaPerM3sSquared=6000}:d).ToArray()};
var vav=raw with{AhuId="VAV",Nodes=raw.Nodes.Where(x=>x.ZoneId!="Z2").Select(x=>x.ZoneId=="Z1"?x with{ZoneId="Z3"}:x).ToArray(),Ducts=raw.Ducts.Where(d=>d.From!="Z2N"&&d.To!="Z2N").Select(d=>d.Id=="REC"?d with{DesignOpening=0}:d).ToArray()};
var networks=new[]{cav,vav};var ids=new[]{"Z1","Z2","Z3"};var byAhu=new Dictionary<string,string[]>{{"CAV",new[]{"Z1","Z2"}},{"VAV",new[]{"Z3"}}};
var owner=byAhu.SelectMany(a=>a.Value.Select(z=>(z,a.Key))).ToDictionary(t=>t.z,t=>t.Key);
bool Summer(int h)=>h/24>=182; double Outdoor(int h)=>Summer(h)?20:5;double OutdoorX(int h)=>Summer(h)?.010:.003;double Prior(int h,string z)=>Summer(h)?(z=="Z3"?26:25):20;
IReadOnlyList<IReadOnlyList<H5057CavOperatingInterval>> Months(int start,int end)=>Enumerable.Range(1,12).Select(m=>(IReadOnlyList<H5057CavOperatingInterval>)Enumerable.Range(0,DateTime.DaysInMonth(2001,m)).Select(d=>new H5057CavOperatingInterval(d*24+start,d*24+end)).ToArray()).ToArray();
var cc=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z1",Months(6,14)),new H5057CavBranchCalendar("Z2",Months(10,18))});
var vc=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z3",Months(8,16))});
var cm=C.Compile(cc,byAhu["CAV"],annual);var vm=C.Compile(vc,byAhu["VAV"],annual);
var control=new VC.Control(300,4,.008,.004,source);
var demand=new Dictionary<string,IReadOnlyList<J.Demand>>{{"CAV",Enumerable.Range(0,annual).Select(h=>new J.Demand("SITE",h,1,cm[h].Count(b=>b)*200,1,byAhu["CAV"].Select((z,i)=>(z,i)).ToDictionary(t=>t.z,t=>cm[h][t.i]?200d:0),null,source){FixedCavCalendar=true,MaximumContinuityResidualM3H=1e-7}).ToArray()},{"VAV",Enumerable.Range(0,annual).Select(h=>new J.Demand("SITE",h,1,150,1,new Dictionary<string,double>{{"Z3",150}},null,source){PhysicalVav=new Dictionary<string,VC.ZoneCommand>{{"Z3",new(control,20,24)}},VavAvailability=new Dictionary<string,bool>{{"Z3",vm[h][0]}},MaximumContinuityResidualM3H=1e-7}).ToArray()}};
var frozen=networks.Select(n=>new H.FrozenAhu(new G.Plant(n.AhuId,n.EquipmentSource,byAhu[n.AhuId],1.2,.000279,.68,500,300,.7,.65,.8,1){RecoveryLiquidDrainVerified=true},H.DemandMode.SourceVerified,1000,800,1,-3,H.FrostStrategy.SourceVerified,source)).ToArray();
var passports=ids.Select(z=>new I.ZonePassport(z,150,1.2,600,source)).ToArray();
var sources=networks.ToDictionary(n=>n.AhuId,n=>(IReadOnlyList<J2.HourSource>)Enumerable.Range(0,annual).Select(h=>new J2.HourSource("SITE",h,420,Outdoor(h),OutdoorX(h),101325,Outdoor(h),OutdoorX(h),n.AhuId=="VAV"?.73:.5,n.AhuId=="VAV"?.5:0,G.HeatRecoveryControl.Uncontrolled,20,Outdoor(h),Outdoor(h),OutdoorX(h),OutdoorX(h),false,0,0,0,0,byAhu[n.AhuId].Select(z=>new I.ZoneCo2Source(z,.015,source)).ToArray(),byAhu[n.AhuId].ToDictionary(z=>z,z=>.02),Array.Empty<I.InterzoneTransfer>(),source){PassiveAirTreatment=true,FullMoistAirChain=true,PhysicalNight=n.AhuId=="VAV"?new(h%24<6,200,18,24,true,true,source):null}).ToArray());
V.Input Exterior(string zone,int step)=>new(zone,"SITE",step,1.2,Prior((step-init+annual)%annual,zone)+273.15,Outdoor((step-init+annual)%annual)+273.15,293.15,1.2,1.2,4,new[]{new V.PressurePath(zone+":L1",V.PathCategory.Leakage,1,.6,100,.65,source),new V.PressurePath(zone+":L2",V.PathCategory.Leakage,2,-.4,100,.65,source)},Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120);
var j2=new J2(frozen,passports,ids.ToDictionary(z=>z,z=>.004),sources,init,annual);
var bridge=new VentilationHourlyCouplingAdapter(networks,demand,ids.ToDictionary(z=>z,z=>(IReadOnlyList<V.Input>)Enumerable.Range(0,annual+init).Select(h=>Exterior(z,h)).ToArray()),ids,init,annual,j2);
int checks=0;void Check(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);checks++;}

 // Independent cross-timebase qualification must not change the assertion
 // rosters of the rebind, transaction, manager or other hourly probes.
 if(args.Contains("--thermal-balance-probe"))
 {
     var first=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.BeforeFinalInventory(10,new[]{3d,7d},new[]{4d},1);
     var second=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.BeforeFinalInventory(first,new[]{5d},new[]{6d,2d},2);
     var residual=IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.StorageResidual(10,new[]{3d,7d,5d},new[]{4d,6d,2d},3,second);
     Check(second==10&&residual==0,"common storage first law: interval and aggregate parity");
     Check(IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{12d,3d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{15d,3d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.PartitionCloses(15,new[]{16d,-1d},1e-8)&&
         !IVANCALC.Eaw.Core.TechnicalSystems.EawThermalServiceBalance.WithinTolerance(double.NaN,1e-8),
         "common storage service partition rejects duplicate, negative and nonfinite energy");
     Console.WriteLine($"THERMAL BALANCE PROBE PASS {checks}/{checks}");return;
 }

void Hold(Action a,string s){bool failed=false;try{a();}catch(InvalidOperationException){failed=true;}Check(failed,s);}
// Opt-in ledger projection: the identical accepted purchases retain their hash and count.
if(args.Contains("--transaction-probe")){
    var dev=new AcceptedDeviceEnergyTransaction.Device("D","B","MechanicalFan","Electricity","MODEL:probe");
    var ledger=new AcceptedDeviceEnergyTransaction(new[]{dev},8762);var plain=new AcceptedDeviceEnergyTransaction(new[]{dev},8762);
    var monthAxis=new[]{12,12}.Concat(Enumerable.Range(0,8760).Select(h=>new DateTime(2001,1,1).AddHours(h).Month)).ToArray();
    Hold(()=>ledger.EnableCalendarProjection(2,new int[8762]),"invalid month axis rejected");
    ledger.EnableCalendarProjection(2,monthAxis);
    Hold(()=>ledger.EnableCalendarProjection(2,monthAxis),"repeated projection rejected");
    Hold(()=>ledger.AcceptedCalendarProjection(),"incomplete projection rejected");
    for(int h=0;h<8762;h++){var rows=new[]{new AcceptedDeviceEnergyTransaction.Purchase("D","B","MechanicalFan","Electricity",h<2?100d:1d)};ledger.Commit(ledger.Prepare(h,rows));plain.Commit(plain.Prepare(h,rows));}
    var proof=ledger.AcceptedCalendarProjection();Check(proof.Devices.Single().MonthsKwh.SequenceEqual(Enumerable.Range(1,12).Select(m=>24d*DateTime.DaysInMonth(2001,m))),"warmup excluded, exact calendar totals");
    Check(proof.AcceptedChainSha256==plain.LastCommitStamp&&proof.DeviceHourReceipts==8762,"projection preserves purchase chain");
    var failed=new AcceptedDeviceEnergyTransaction(new[]{dev},8762);failed.EnableCalendarProjection(2,monthAxis);failed.FailNestedCommit(failed.Prepare(0,new[]{new AcceptedDeviceEnergyTransaction.Purchase("D","B","MechanicalFan","Electricity",1)}));
    Hold(()=>failed.AcceptedCalendarProjection(),"faulted ledger cannot publish");
    Console.WriteLine($"TRANSACTION PROBE PASS {checks}/{checks}");return;
}
// Authoring passport validates the actual independent source roster (no duplicate zone ownership).
var air=networks.Select(n=>new ProfileBoundaries.AirUnit(n.AhuId,1,420,101325,1.2,n.AhuId=="VAV"?.73:.5,n.AhuId=="VAV"?.5:0,20,0,0,false,true,byAhu[n.AhuId].Select(z=>new ProfileBoundaries.AirZone(z,n.AhuId=="VAV"?150:200,.004,Exterior(z,0),1,source){Vav=n.AhuId=="VAV"?control:null,NightControl=n.AhuId=="VAV"?new(Enumerable.Range(0,24).Select(h=>h<6).ToArray(),18,24,source):null}).ToArray(),source){CommonCavCalendar=n.AhuId=="CAV"?cc:null,VavCalendar=n.AhuId=="VAV"?vc:null,NightPath=n.AhuId=="VAV"?new(200,true,true,source):null}).ToArray();
var passport=new ProfileBoundaries.Passport(air);ProfileBoundaries.ValidateAuthoring(passport,ids,frozen,[]);Check(true,"mixed CAV/VAV exact passport ownership");var saved=ProfileBoundaries.Save(passport);Check(ProfileBoundaries.Save(ProfileBoundaries.Parse(saved)!)==saved,"mixed passport roundtrip");
Hold(()=>ProfileBoundaries.ValidateAuthoring(new(new[]{air[0],air[1] with{Zones=new[]{air[1].Zones[0] with{ZoneId="Z1"}}}}),ids,frozen,[]),"duplicate zone passport rejected");
var water=new VentilationWaterSide.Parameters(150,200,.001163);
var branches=networks.Select(n=>{var h=new HeatingCoil.Binding(n.AhuId,n.AhuId+":H","DISTRICT",21,1.2,2,source);var c=new CoolingCoil.Binding(n.AhuId,n.AhuId+":C","CHILLER",22,1.2,7,2,source){MoistCoil=new(water,10,.15,.008){HeatingChangeover=true}};var d=new AhuHydronicCoilDraft{Enabled=true,SupplyUaWPerK=.6,ReturnUaWPerK=.6,ExternalAmbientCelsius=25,WaterDensityKgM3=1000,DesignFlowM3h=.2,DesignPressurePa=20000,PumpEfficiency=.5,MotorLossFractionToFluid=.5,MinimumGeneratorCelsius=0,MaximumGeneratorCelsius=90,ColdPipesProtected=true,HeaderEvidence=source};return new Group.Branch(n.AhuId,byAhu[n.AhuId],h,c with{Hydronic=d.Build(c.CoilId,water,true)});}).ToArray();
var plant=new Group.Plant("DISTRICT","CHILLER",.5,50,1.2,3);Group.Validate(branches,plant,ids,frozen);Check(true,"one shared heating and cooling owner");
Hold(()=>Group.Validate(new[]{branches[0],branches[1] with{ZoneIds=new[]{"Z1"}}},plant,ids,frozen),"overlapping zone rejected");Hold(()=>Group.Validate(new[]{branches[0],branches[1] with{Heating=branches[1].Heating with{CoilId=branches[0].Heating.CoilId}}},plant,ids,frozen),"duplicate coil ID rejected");Hold(()=>Group.Validate(new[]{branches[0],branches[1] with{Cooling=branches[1].Cooling with{GeneratorId="OTHER"}}},plant,ids,frozen),"competing generator rejected");Hold(()=>Group.Validate(branches,plant with{HeatingAvailableKwh=-1},ids,frozen),"negative available heat rejected");Hold(()=>Group.Validate(branches,plant with{CoolingNominalKw=0},ids,frozen),"invalid chiller rating rejected");
Hold(()=>Group.Validate(new[]{branches[0] with{ZoneIds=new[]{"Z1","Z3"}},branches[1] with{ZoneIds=new[]{"Z2"}}},plant,ids,frozen),"wrong frozen owner rejected despite exact building roster");
// Use the SAME persisted air passport, without repeating the AHU or zone identity.
var draftHydro=new AhuHydronicCoilDraft{Enabled=true,SupplyUaWPerK=.6,ReturnUaWPerK=.6,ExternalAmbientCelsius=25,WaterDensityKgM3=1000,DesignFlowM3h=.2,DesignPressurePa=20000,PumpEfficiency=.5,MotorLossFractionToFluid=.5,MinimumGeneratorCelsius=0,MaximumGeneratorCelsius=90,ColdPipesProtected=true,HeaderEvidence=source};
var activeAir=air.Select(a=>a with{ActiveSections=new(new("DISTRICT",21,1.2,2),new("CHILLER",22,1.2,7,2,150,200,.001163,10,.15,.008){Hydraulics=draftHydro})}).ToArray();
var authored=new ProfileBoundaries.Passport(activeAir);
ProfileBoundaries.ValidateAuthoring(authored,ids,frozen,[]);
var json=ProfileBoundaries.Save(authored);var reloaded=ProfileBoundaries.Parse(json)!;
Check(ProfileBoundaries.Save(reloaded)==json,"activeAir owner-keyed source passport roundtrip");
Check(!saved.Contains("ActiveSections"),"legacy absent contract unchanged");
var roster=Roster.Resolve(reloaded,ids,frozen);
Check(roster.Count==2&&roster.All(b=>b.Heating.CoilId==b.AhuId+":HeatingCoil"&&b.Cooling.CoilId==b.AhuId+":CoolingCoil"&&b.ZoneIds.SequenceEqual(byAhu[b.AhuId])),"derived exact AHU and zone source identities");
Check(JsonSerializer.Serialize(roster)==JsonSerializer.Serialize(Roster.Resolve(new(activeAir.Reverse().ToArray()),ids,frozen)),"canonical source order deterministic");
Hold(()=>Roster.Resolve(new(new[]{activeAir[0],activeAir[1] with{ActiveSections=null}}),ids,frozen),"partially declared group rejected");
Hold(()=>Roster.Resolve(new(new[]{activeAir[0],activeAir[1] with{ActiveSections=activeAir[1].ActiveSections! with{Heating=activeAir[1].ActiveSections!.Heating with{GeneratorId=""}}}}),ids,frozen),"missing generator ID rejected");
Hold(()=>Roster.Resolve(new(new[]{activeAir[0],activeAir[1] with{ActiveSections=activeAir[1].ActiveSections! with{Cooling=activeAir[1].ActiveSections!.Cooling with{GeneratorId="OTHER"}}}}),ids,frozen),"competing generator rejected in authoring");
Hold(()=>Roster.Resolve(new(new[]{activeAir[0],activeAir[1] with{ActiveSections=activeAir[1].ActiveSections! with{Heating=activeAir[1].ActiveSections!.Heating with{TargetSupplyCelsius=25}}}}),ids,frozen),"invalid section changeover rejected");
Hold(()=>Roster.RequireExecutionReady(reloaded),"new ordinary execution remains explicitly held");
Roster.RequireExecutionReady(passport);Check(true,"legacy no new execution guard");
if(args.Contains("--independent-rebind-probe")){
    int begin=checks;
    var inv=new AhuWorkspace.Inventory(string.Join(";",networks.Select(n=>n.AhuId+"|"+n.EquipmentSource+"|"+string.Join(",",byAhu[n.AhuId])+"|1.2|.000279|.68|500|300|.7|.65|.8|1|false|SOURCE_VERIFIED|1000|800|1|-3|SOURCE_VERIFIED|"+source+"|true")),JsonSerializer.Serialize(networks),string.Join(";",ids.Select(z=>z+"|150|1.2|600|"+source)),json);
    string[] heats=["DISTRICT","H2"],colds=["CHILLER","C2"];
    var splitHeat=AhuWorkspace.RebindPlantGroup(inv,ids,heats,colds,["VAV"],true,"H2");
    var h=Roster.ResolveTopology(ProfileBoundaries.Parse(splitHeat.Profiles),ids,frozen);
    Check(h.Single(x=>x.AhuId=="VAV").Heating.GeneratorId=="H2"&&h.Single(x=>x.AhuId=="CAV").Heating.GeneratorId=="DISTRICT","independent heating owners");
    Check(h.All(x=>x.Cooling.GeneratorId=="CHILLER"),"common cooling retained");
    Check(AhuWorkspace.PlantGroups(splitHeat,heats,colds).Length==3,"partially shared source groups");
    var splitBoth=AhuWorkspace.RebindPlantGroup(splitHeat,ids,heats,colds,["CAV"],false,"C2");
    var b=Roster.ResolveTopology(ProfileBoundaries.Parse(splitBoth.Profiles),ids,frozen);
    Check(b.Select(x=>x.Heating.GeneratorId).Distinct().Count()==2&&b.Select(x=>x.Cooling.GeneratorId).Distinct().Count()==2,"independent heating and cooling");
    Check(AhuWorkspace.PlantGroups(splitBoth,heats,colds).Length==4,"four groups visible");
    Check(splitBoth.Ahus==inv.Ahus&&splitBoth.Networks==inv.Networks&&splitBoth.Co2==inv.Co2&&splitBoth.Environment==inv.Environment,"only source links edited");
    ProfileBoundaries.ValidateAuthoring(ProfileBoundaries.Parse(splitBoth.Profiles)!,ids,frozen,[]);Check(true,"general authoring accepted");
    Check(ProfileBoundaries.Save(ProfileBoundaries.Parse(splitBoth.Profiles)!)==ProfileBoundaries.Save(ProfileBoundaries.Parse(ProfileBoundaries.Save(ProfileBoundaries.Parse(splitBoth.Profiles)!))!),"passport roundtrip");
    Hold(()=>Roster.Resolve(ProfileBoundaries.Parse(splitBoth.Profiles),ids,frozen),"old common-pair execution remains held");
    Check(AhuWorkspace.RebindPlantGroup(splitBoth,ids,heats,colds,["CAV"],false,"C2")==splitBoth,"exact no-op");
    var mergeHeat=AhuWorkspace.RebindPlantGroup(splitBoth,ids,heats,colds,["CAV","VAV"],true,"DISTRICT");
    var merged=AhuWorkspace.RebindPlantGroup(mergeHeat,ids,heats,colds,["CAV","VAV"],false,"CHILLER");
    Check(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(merged.Profiles!),System.Text.Json.Nodes.JsonNode.Parse(inv.Profiles!)),"reverse all edits preserves all properties");
    Hold(()=>AhuWorkspace.RebindPlantGroup(inv,ids,heats,colds,[],true,"H2"),"empty selection rejected");
    Hold(()=>AhuWorkspace.RebindPlantGroup(inv,ids,heats,colds,["CAV","CAV"],true,"H2"),"duplicate selection rejected");
    Hold(()=>AhuWorkspace.RebindPlantGroup(inv,ids,heats,colds,["UNKNOWN"],true,"H2"),"unknown owner rejected");
    Hold(()=>AhuWorkspace.RebindPlantGroup(inv,ids,heats,colds,["CAV"],true,"UNKNOWN"),"unknown source rejected");
    Hold(()=>AhuWorkspace.RebindPlantGroup(inv,ids,["CHILLER"],colds,["CAV"],true,"CHILLER"),"cross-service identity rejected");
    Console.WriteLine($"ALPHA45 INDEPENDENT REBIND PASS {checks-begin}/{checks-begin}");return;
}
if(args.Contains("--rebind-probe")){
    var inv=new AhuWorkspace.Inventory(string.Join(";",networks.Select(n=>n.AhuId+"|"+n.EquipmentSource+"|"+string.Join(",",byAhu[n.AhuId])+"|1.2|.000279|.68|500|300|.7|.65|.8|1|false|SOURCE_VERIFIED|1000|800|1|-3|SOURCE_VERIFIED|"+source+"|true")),JsonSerializer.Serialize(networks),string.Join(";",ids.Select(z=>z+"|150|1.2|600|"+source)),json);
    string[] heats=["DISTRICT","H2"],colds=["CHILLER","C2"];
    var g=AhuWorkspace.PlantGroups(inv,heats,colds);
    Check(g.Length==2&&g.All(x=>x.AhuIds.Length==2&&x.Resolved),"common source groups resolved");
    Check(AhuWorkspace.PlantGroups(inv,[],colds).Count(x=>!x.Resolved)==1,"unresolved heating ID visible");
    Check(AhuWorkspace.RebindCommonPlant(inv,ids,heats,colds,"DISTRICT","CHILLER")==inv,"no-op raw inventory exact");
    var next=AhuWorkspace.RebindCommonPlant(inv,ids,heats,colds,"H2","C2");
    Check(next.Ahus==inv.Ahus&&next.Networks==inv.Networks&&next.Co2==inv.Co2&&next.Environment==inv.Environment,"only profile edited");
    Check(AhuWorkspace.PlantGroups(next,heats,colds).All(x=>x.Resolved&&x.GeneratorId is "H2" or "C2"),"all owner links rebound");
    var reversed=AhuWorkspace.RebindCommonPlant(next,ids,heats,colds,"DISTRICT","CHILLER");
    Check(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(reversed.Profiles!),System.Text.Json.Nodes.JsonNode.Parse(inv.Profiles!)),"reverse rebind preserves all other properties");
    Hold(()=>AhuWorkspace.RebindCommonPlant(inv,ids,heats,colds,"UNKNOWN","C2"),"unknown heating ID rejected");
    Hold(()=>AhuWorkspace.RebindCommonPlant(inv,ids,heats,colds,"H2","UNKNOWN"),"unknown cooling ID rejected");
    Hold(()=>AhuWorkspace.RebindCommonPlant(inv,ids,["X"],["X"],"X","X"),"colliding pair rejected");
    Hold(()=>AhuWorkspace.RebindCommonPlant(inv with{Profiles=saved},ids,heats,colds,"H2","C2"),"absent active roster rejected");
    var mixed=inv with{Profiles=ProfileBoundaries.Save(new(new[]{activeAir[0],activeAir[1] with{ActiveSections=activeAir[1].ActiveSections! with{Heating=activeAir[1].ActiveSections!.Heating with{GeneratorId="H2"}}}}))};
    Check(AhuWorkspace.PlantGroups(mixed,heats,colds).Length==3,"distinct groups diagnosed");
    Hold(()=>AhuWorkspace.RebindCommonPlant(mixed,ids,heats,colds,"H2","C2"),"mixed source roster remains held");
    Console.WriteLine($"REBIND PROBE PASS {checks}/{checks}");return;
}
File.WriteAllText(Path.Combine(args[1],"canonical-passport.json"),json);
branches=roster.ToArray();
// The production generator operator is the sole source of accepted heat and carrier energy.
var heatGen=new EawUniversalGenerator("DISTRICT",H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,1.4,null,null,null,null,1,null,null,null,null,true,true,source);
var heatPlant=new EawUniversalGenerationPlant(new[]{heatGen},new("Single",heatGen.Id,null,null,null),source);
var coldSource=new Rlt.Source("CHILLER",1.2,3,ids);
var heatData=new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,1.4,true,"DISTRICT_HEATING",null,null,null,null,null,null,null,null,new(),false,source);
var zoneIds=ids.Select(z=>new ZoneId(z)).ToArray();
var coolKind=H5058CoolingSystemKind.WaterCooledCentralCompression;
var machine=new H5058GeneratorMachineDefinition("CHILLER",1.2,coolKind);
var coldData=new EawCoolingSystemData(zoneIds,"None",null,null,new(coolKind,H5050EnergyCarrier.Electricity,1.2,null,null,machine,false,source),null,new(zoneIds,coolKind,source,CoolingTopology:H5058CoolingTopology.RltOnly,NominalCoolingCapacityKilowatts:1.2),false,source){RltOnlyCompressorEer=3};
var system=new EawBuildingSystems("fixture","fixture",false){PhysicalProfileSources=reloaded,NativeAhus=frozen,NativeAirNetworks=networks,NativeCo2Zones=passports,Heating=new[]{new EawHeatingSystem("fixture","fixture",false){Data=new(zoneIds,null,null,null,heatData,null,[],default,false,source){ResolvedGenerationPlant=heatPlant}}},Cooling=new[]{new EawCoolingSystem("fixture","fixture",false){Data=coldData}}};
var resolved=Roster.ValidateResolved(system,ids);Check(resolved is {Branches.Count:2,Cooling.NominalKw:1.2,Cooling.Eer:3}&&resolved.HeatingGeneratorId==heatGen.Id,"resolved existing Building source identities and ratings");
Hold(()=>Roster.ValidateResolved(system with{Cooling=[]},ids),"missing existing cooling generator rejected");
Hold(()=>Roster.ValidateResolved(system with{HeatingCoil=branches[0].Heating},ids),"competing singleton rejected");
Hold(()=>Roster.ValidateResolved(system with{NativeAirNetworks=new[]{networks[0]}},ids),"missing physical pressure network rejected");
if(args.Contains("--roster")){Console.WriteLine($"ROSTER PASS {checks}/{checks}");return;}
var split=AhuGroup.AllocateHeating(1.0,1.0,new Dictionary<string,double>{{"Z1",.5},{"Z2",.5},{"Z3",0}});
Check(split.AhuBudgetKwh==.5&&split.RoomBudgetKwh["Z1"]==.25&&split.RoomBudgetKwh["Z2"]==.25&&split.RoomBudgetKwh["Z3"]==0,"equal fraction under shared shortage");
var ample=AhuGroup.AllocateHeating(2,0.5,new Dictionary<string,double>{{"Z1",.2},{"Z2",.1}});
Check(ample.AhuBudgetKwh==.5&&ample.RoomBudgetKwh["Z1"]==.2&&ample.RoomBudgetKwh["Z2"]==.1,"no artificial limit when capacity sufficient");
var none=AhuGroup.AllocateHeating(0,1,new Dictionary<string,double>{{"Z1",1}});
Check(none.AhuBudgetKwh==0&&none.RoomBudgetKwh["Z1"]==0,"zero capacity");
Hold(()=>AhuGroup.AllocateHeating(1,double.NaN,new Dictionary<string,double>{{"Z1",1}}),"nonfinite demand rejected");
Hold(()=>AhuGroup.AllocateHeating(1,1,new Dictionary<string,double>{{"Z1",-1}}),"negative room demand rejected");
if(args.Contains("--matrix"))
{
    // Real global ISO matrix, with one physical interzone wall crossing AHU ownership.
    // This is a solver-level fixture, not a Zone Manager/Calculate production route.
    bool combined=args.Contains("--fan-coils");bool nightFcOff=args.Contains("--night-fc-off");double coldRating=combined?2.4:1.2;double fcRating=combined?.6:0;
    if(combined)
    {
        var kind=H5058CoolingSystemKind.RltPlusFanCoilCompression;
        var data=new EawCoolingSystemData(zoneIds,"FanCoil",null,null,new(kind,H5050EnergyCarrier.Electricity,coldRating,3,null,new H5058GeneratorMachineDefinition("CHILLER",coldRating,kind),false,source),null,new(zoneIds,kind,source,CoolingTopology:H5058CoolingTopology.CombinedRltAndStatic,NominalCoolingCapacityKilowatts:coldRating,StaticCoolingSystem:H5058StaticCoolingSystemKind.FanCoil8_14),false,source);
        var fc=new FanCoilAuthoring.Group("B","CHILLER",coldRating,3,ids.Select(z=>new FanCoil.Definition(z,"FC-"+z,"FC-FAN-"+z,"CHILLER",fcRating,35,300,1006d/3600000,7,1,10,.2,new(180,240,.001163))).ToArray());
        system=system with{Cooling=new[]{system.Cooling.Single() with{Data=data}},PhysicalFanCoils=fc};
        Check(Roster.ValidateResolved(system,ids)?.Cooling.NominalKw==coldRating,"combined chiller resolved from exact Building rating and FC roster");
        Hold(()=>Roster.ValidateResolved(system with{PhysicalFanCoils=fc with{NominalKw=coldRating+1}},ids),"competing FC chiller rating rejected");
        Hold(()=>Roster.ValidateResolved(system with{PhysicalFanCoils=fc with{Terminals=fc.Terminals.Select((t,i)=>i==0?t with{FanId="CHILLER"}:t).ToArray()}},ids),"FC fan/chiller identity collision rejected");
    }
    int count=annual+init;int YearHour(int step)=>(step-init+annual)%annual;
    double[] Series(double value)=>Enumerable.Repeat(value,count).ToArray();
    var outdoor=Enumerable.Range(0,count).Select(h=>Outdoor(YearHour(h))).ToArray();
    var gain=Enumerable.Range(0,count).Select(h=>Summer(YearHour(h))?650d:250d).ToArray();
    var month=Enumerable.Range(0,count).Select(h=>new DateOnly(2001,1,1).AddDays(YearHour(h)/24).Month).ToArray();
    var faceA=new Iso52016ElementInput("IZ-Z2",Iso52016ElementKind.OpaqueInterzone,10,1,null,150000,Iso52016MassDistributionClass.D,0,0,4,4,16,4,.5,"IZ");
    var faceB=faceA with{ElementId="IZ-Z3"};
    var wall=new Iso52016SharedInterzoneNetwork.Wall("W23","Z2","Z3",10,1,150000);
    var input=ids.Select(z=>{
        var ext=new Iso52016ElementInput("EXT-"+z,Iso52016ElementKind.OpaqueExterior,20,2,null,300000,Iso52016MassDistributionClass.D,0,0,4,4,16,4,.5,"S");
        var win=new Iso52016ElementInput("WIN-"+z,Iso52016ElementKind.TransparentExterior,1,null,1.2,0,Iso52016MassDistributionClass.D,0,.5,4,4,16,4,.5,"S");
        var elements=z=="Z2"?new[]{ext,win,faceA}:z=="Z3"?new[]{ext,win,faceB}:new[]{ext,win};
        var adj=elements.Where(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone).ToDictionary(e=>e.ElementId,e=>(IReadOnlyList<double>)Series(20));
        var b=new Iso52016HourlyBoundaryInput(Series(3600),outdoor,outdoor,Series(0),gain,Series(20),Series(24),new Dictionary<string,IReadOnlyList<double>>{{"S",Series(0)}},month,adj);
        return new Iso52016HourlySolverInput(new Iso52016ZoneInput(z,50,100000,3,.4,.1,1,1,200,1000*fcRating,0),elements,b,init,annual,20,Iso52016Standard.Source("6.5/Annex D"));
    }).ToArray();
    var building=new BuildingModelSnapshot{ModelId="HF2B-fixture",IsValid=true,Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=450,ZoneIds=ids}},Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=ids}},Zones=ids.Select(z=>new ZoneRecord{ZoneId=z,BuildingId="B",StoreyId="S",GeometryRevision=z,FloorAreaM2=50,VolumeM3=150}).ToArray(),Boundaries=ids.Select(z=>new BoundaryRecord{BoundaryId="EXT-"+z,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision="EXT-"+z+"G",Role=BoundaryRole.Wall,Condition=BoundaryConditionKind.Outdoors,ThermalTreatment=ThermalBoundaryTreatment.External,GrossAreaM2=20,NetOpaqueAreaM2=20,TiltDegrees=90,AzimuthDegrees=180,MinimumElevationM=0,MaximumElevationM=3}).ToArray(),SurfaceElements=ids.Select(z=>new SurfaceElementRecord{SurfaceElementId="SE-EXT-"+z,ParentBoundaryId="EXT-"+z,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision="EXT-"+z+"G",SurfaceDomainId="SD-EXT-"+z,Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180}).ToArray(),Validation=Array.Empty<ValidationMessage>()};
    var uses=ids.ToDictionary(z=>z,z=>new EawUseContextDefinition("FIXTURE",20,24,source));
    var ownership=ids.ToDictionary(z=>z,z=>new EawHourlyZoneSystemOwnership(z,true,combined,false,true,.04,.5,false,source,[],MaximumHeatingPowerWatts:200,MaximumCoolingPowerWatts:1000*fcRating));
    var operating=ids.ToDictionary(z=>z,z=>new EawResolvedZoneOperatingContext(z,uses[z],null!,ownership[z],source,[]));
    var construction=new EawConstructionAssignment(building,new Dictionary<EawConstructionRole,EawAssignedOpaqueConstruction>(),null,[],[],null,[],[],[]);
    // Inputs already explicitly materialized by this synthetic fixture. Climate/profile are not read by WP21.
    var resolvedModel=new EawResolvedEpbModel("HF2B-fixture",building,null!,uses,construction,null,new(ownership,[]),operating,[],ids,[]);
    var clocks=ids.ToDictionary(z=>z,z=>(IReadOnlyList<EpbHourlyOperatingState>)Enumerable.Range(0,count).Select(step=>new EpbHourlyOperatingState(new DateOnly(2001,1,1).AddDays(YearHour(step)/24),YearHour(step)%24+1,default,0,0,0,null,null,null,null,null,null,null,null)).ToArray());
    var mat=new EawIso52016HourlyMaterialization(resolvedModel,input.ToDictionary(i=>i.Zone.ZoneId),clocks,Series(0),[]);
    Check(mat.IsReady,"typed synthetic materialization ready");
    var dhw=new DhwTankSource.DirectDemand(new(10,55,Enumerable.Range(0,24).Select(h=>h is 8 or 12 or 19?.3/(.001163*45):0).ToArray(),source),1,.001163);
    system=system with{Heating=new[]{system.Heating.Single() with{Data=system.Heating.Single().Data! with{ResolvedHourlyHeatingCircuit=new(20,-10,18,55,45,1,0,20,source)}}},Dhw=new[]{new EawDhwSystem("fixture","fixture",false){Data=new(zoneIds,null,null,heatData,false,false,source){ResolvedHourlyDirectDhw=dhw}}},HourlySourceCouplingLinks=new[]{new EawSourceLink(0,ids.ToDictionary(z=>z,z=>1d/3),source)},HourlyEmitterAvailableCapacities=ids.Select(z=>new EawHourlyEmitterCapacitySchedule(z,source,Series(200),Enumerable.Range(0,count).Select(h=>nightFcOff&&z=="Z3"&&YearHour(h)%24<6?0d:1000*fcRating).ToArray())).ToArray()};
    system=system with{PhysicalDeviceNodes=networks.SelectMany(n=>n.Fans.Select(f=>new EawERealDevice(n.AhuId+"|"+f.Id,"VENTILATION",n.AhuId+"|"+f.Id,n.AhuId,byAhu[n.AhuId],1,"","","ZONE_MANAGER:HF2B:FIXTURE_FAN"))).ToArray()};
    Check(Roster.ValidateResolved(system,ids) is {Branches.Count:2},"exact fan roster does not conflict with plant IDs");
    Hold(()=>Roster.ValidateResolved(system with{PhysicalDeviceNodes=system.PhysicalDeviceNodes.Select((d,i)=>i==0?d with{DeviceId="CHILLER"}:d).ToArray()},ids),"fan/generator duplicate rejected");
    // Use real ordinary air materialization from the persisted physical passport.
    // The full EPB Model upstream geometry/authoring chain remains a separate gate.
    var rltRows=activeAir.Select(a=>new EawRltSystem("fixture",a.AhuId,false){Data=new EawRltSystemData(a.Zones.Select(z=>new ZoneId(z.ZoneId)).ToArray(),"fixture",a.AhuId=="VAV"?H5057SystemKind.VariableVolumeProcess:H5057SystemKind.ConstantVolumeProcess,H5057ConditioningKind.HeatingHumidificationCooling,a.AhuId=="VAV"?300:400,a.AhuId=="VAV"?H5057HeatRecoveryKind.HeatAndMoisture:H5057HeatRecoveryKind.Heat,a.SensibleRecoveryEfficiency,a.MoistureRecoveryEfficiency,null,null,null,null,null,true,null,false,source){CanonicalSharedProcessProjection=a.Zones.Count>1,CommonCavCalendar=a.CommonCavCalendar}}).ToArray();
    var ventRows=activeAir.SelectMany(a=>a.Zones.Select(z=>new EawVentilation("fixture",z.ZoneId,false){CoreVentilation=new VentilationDefinition(new VentilationId("VENT-"+z.ZoneId),new[]{new ZoneId(z.ZoneId)},VentilationMode.Mechanical,1,a.AhuId=="VAV"?300:200,a.SensibleRecoveryEfficiency,a.AhuId=="VAV",a.AhuId=="VAV",EvidenceType.UserDeclared,heatRecoveryMoistureEfficiency:a.MoistureRecoveryEfficiency)})).ToArray();
    var rawVent=ventRows[0] with {CoreVentilation=ventRows[0].CoreVentilation! with{ZoneIds=zoneIds,MechanicalAirFlowCubicMetresPerHour=999},AirTightness=new AirTightnessDefinition(new AirTightnessId("BASE"),zoneIds,1.5,450,EvidenceType.UserDeclared)};
    var rawRlt=rltRows[0] with{Data=rltRows[0].Data! with{ZoneIds=zoneIds,DesignAirFlowCubicMetresPerHour=999,CanonicalSharedProcessProjection=false,CommonCavCalendar=null}};
    var baseSys=system with{Rlt=new[]{rawRlt},Ventilation=new[]{rawVent}};
    var volumes=ids.ToDictionary(z=>z,z=>150d);
    var projected=AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys,volumes);
    Check(projected.Rlt.Count==2&&projected.Ventilation.Count==3,"owner authoring splits one building preset into two RLT and three branches");
    Check(projected.Ventilation.Sum(v=>v.CoreVentilation!.MechanicalAirFlowCubicMetresPerHour)==700,"owner authoring exact physical design flow");
    Check(projected.Ventilation.Sum(v=>v.AirTightness!.ReferenceVolumeCubicMetres)==450&&projected.Ventilation.All(v=>v.AirTightness!.ReferenceVolumeCubicMetres==150),"airtightness reference volume conserved");
    Check(projected.Rlt.All(r=>!r.Data!.SourceInputsClosed),"owner authoring does not assert statutory closure");
    Hold(()=>AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys,new Dictionary<string,double>{{"Z1",150}}),"missing volume rejected");
    Hold(()=>AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys with{Ventilation=new[]{rawVent,rawVent}},volumes),"duplicate template ownership rejected");
    Hold(()=>AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys with{Ventilation=new[]{rawVent with{AirTightness=rawVent.AirTightness! with{ZoneIds=new[]{zoneIds[0]}}}}},volumes),"inconsistent airtightness ownership rejected");
    var legacy=baseSys with{PhysicalProfileSources=passport};Check(ReferenceEquals(legacy,AhuNormativeProjection.MaterializeOrdinaryOwners(legacy,volumes)),"legacy authoring object unchanged");
    if(args.Contains("--manager-probe"))
    {
        var manager=new ZoneManagerComponent();
        object? Edit(string name,params object?[] values){var method=typeof(ZoneManagerComponent).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)??throw new Exception(name);return method.Invoke(manager,values);}
        EawZoneAssignmentPlan Solve(string phase){var da=new GH_TestDataAccess().WithInput(0,building);manager.TestSolve(da);var plan=da.Data.GetValueOrDefault(0) as EawZoneAssignmentPlan??throw new Exception("No authoring plan: "+da.Data.GetValueOrDefault(5));var diag=(da.Data.GetValueOrDefault(9) as EawDiagnosticsGoo)?.Value.Entries;File.WriteAllText(Path.Combine(args[1],phase+".json"),JsonSerializer.Serialize(new{plan.Summary,plan.IsPlaceholder,Heating=plan.Systems?.Heating,Rlt=plan.Systems?.Rlt,Cooling=plan.Systems?.Cooling,Ventilation=plan.Systems?.Ventilation,StaticRlt=plan.Systems?.ZoneManagerFinalDefinitions?.Rlt,Diagnostics=diag},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(phase+": "+plan.Summary+" Placeholder="+plan.IsPlaceholder);return plan;}
        _=Solve("initial");Edit("ActivateSet","Default");Edit("SetProfile","OFFICE");Edit("SetMode","Systems");Edit("ActivateSet","Default");Edit("SetSystemService","Heating","GAS_STANDARD_BOILER");Edit("SetSystemService","Cooling","RLT_PLUS_FANCOIL_COMPRESSION");Edit("SetSystemService","Ventilation","MECHANICAL_AIR_RENEWAL");Edit("SetDefaultDhw","NOT_INSTALLED");Edit("SetPhysicalServiceView","Heating");
        _=Solve("presets");foreach(var (key,value) in new[]{("HeatingCurveIndoor",20d),("HeatingCurveOutdoorDesign",-12d),("HeatingCurveLimit",24d),("HeatingExternalPipeAmbient",0d)})Edit("SetHeatingCircuitNumeric",key,value);
        Edit("SetHeatingPipeLocation","HeatingDistributionLocation","Conditioned");Edit("SetHeatingPipeLocation","HeatingRiserLocation","Conditioned");Edit("SetHeatingNumeric","HeatingGeneratorNominal",1.4d);Edit("SetHeatingNumeric","HeatingGeneratorMaxAvailable",1.4d);Edit("SetHeatingNumeric","HeatingGeneratorEfficiency",.9d);_=Solve("heat");
        foreach(var z in ids){Edit("SetZoneCapacityOverride",z,"Heating","Rated",200d);Edit("SetZoneCapacityOverride",z,"Cooling","Rated",600d);}
        _=Solve("ratings");var bp=Solve("base");Check(!bp.IsPlaceholder,"ordinary Zone Manager base plan");
        var hId=bp.Systems!.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators).Single().Id;
        var draft=(NormativeVentilationDraft)Edit("BuildingAhuDraft")!;draft.SystemKind=H5057SystemKind.ConstantVolumeProcess;draft.AirTreatmentMode=NormativeVentilationDraft.AirTreatmentModeChoice.HEATING_HUMIDIFICATION_COOLING;draft.AirflowMode=NormativeVentilationDraft.AirflowModeChoice.CUSTOM;draft.DesignAirFlowCubicMetresPerHour=700;draft.HeatRecoveryMode=NormativeVentilationDraft.HeatRecoveryModeChoice.SENSIBLE;draft.HeatRecoveryTemperatureEfficiency=.5;draft.HeatRecoveryMoistureEfficiency=0;Edit("SaveBuildingAhu",draft);_=Solve("air-template");
        Edit("SetCoolingPhysicalEquipment",new EawCoolingPhysicalEquipment(2.4));var rated=Solve("cold-rating");var cId=rated.Systems!.Cooling.Single().Data!.Generator.Machine.Id;
        var eer=rated.Systems.Cooling.Single().Data!.Generator.DeclaredEerOrCop??3;
        var fcp=new FanCoilAuthoring.Input(cId,2.4,eer,ids.Select(z=>new FanCoilAuthoring.Terminal(z,35,300,1006d/3600000,7,1,10,.2,180,240,.001163)).ToArray());
        var cd=(CoolingDraft)Edit("BuildingCoolingDraft")!;cd.SharedHydronicJson=FanCoilAuthoring.Serialize(fcp);Edit("SaveBuildingCooling",cd);_=Solve("fc");
        var originalAirInventory=(AhuWorkspace.Inventory)Edit("ReadAhuInventory")!;
        var inventory=originalAirInventory with{Ahus=string.Join(";",networks.Select(n=>n.AhuId+"|"+n.EquipmentSource+"|"+string.Join(",",byAhu[n.AhuId])+"|1.2|.000279|.68|500|300|.7|.65|.8|1|false|SOURCE_VERIFIED|1000|800|1|-3|SOURCE_VERIFIED|"+source+"|true")),Networks=JsonSerializer.Serialize(networks),Co2=string.Join(";",ids.Select(z=>z+"|150|1.2|600|"+source))};
        var physical=reloaded with{Air=activeAir.Select(a=>a with{ActiveSections=a.ActiveSections! with{Heating=a.ActiveSections!.Heating with{GeneratorId=hId},Cooling=a.ActiveSections!.Cooling with{GeneratorId=cId}}}).ToArray()};
        var heatChoices=(string[])Edit("AhuGeneratorChoices",true)!;var coldChoices=(string[])Edit("AhuGeneratorChoices",false)!;
        Check(heatChoices.Contains(hId)&&coldChoices.Contains(cId),"actual Zone Manager source choices include installed physical generators");
        inventory=AhuWorkspace.RebindCommonPlant(inventory with{Profiles=ProfileBoundaries.Save(reloaded)},ids,heatChoices,coldChoices,hId,cId);
        Check(ProfileBoundaries.Save(ProfileBoundaries.Parse(inventory.Profiles)!)==ProfileBoundaries.Save(physical),"rebind matches typed physical declarations");
        Check(AhuWorkspace.PlantGroups(inventory,heatChoices,coldChoices).All(x=>x.Resolved),"all chosen links resolved in current source choices");
        Edit("SaveAhuInventory",originalAirInventory,inventory);
        var committed=(AhuWorkspace.Inventory)Edit("ReadAhuInventory")!;
        var explicitSwap=new Dictionary<string,string>{{"Z1","Z1"},{"Z2","Z3"},{"Z3","Z2"}};
        var swapped=AhuWorkspace.ReassignTerminals(committed,ids,explicitSwap);
        Check(AhuWorkspace.Read(swapped.Ahus,swapped.Networks,swapped.Co2,ids).Connections.Single(x=>x.ZoneId=="Z2").AhuId=="VAV","two complete physical graphs reassigned explicitly");
        Check(swapped.Profiles==committed.Profiles&&swapped.Co2==committed.Co2&&swapped.Environment==committed.Environment,"zone and owner passports unchanged by terminal mapping");
        bool held=false;try{Edit("SaveAhuInventory",committed,swapped);}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){held=true;}
        Check(held,"incompatible source roster blocks reassignment commit");
        Check((AhuWorkspace.Inventory)Edit("ReadAhuInventory")! == committed,"rejected reassignment preserves five declarations");
        var reversed=AhuWorkspace.ReassignTerminals(swapped,ids,explicitSwap);
        Check(reversed.Ahus==committed.Ahus&&System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(reversed.Networks!),System.Text.Json.Nodes.JsonNode.Parse(committed.Networks!)),"reverse terminal mapping restores original two graphs");
        Check(AhuWorkspace.Sections(committed,"CAV").Any(x=>x.Kind=="Heating coil")&&AhuWorkspace.Sections(committed,"VAV").Any(x=>x.Kind=="Night ventilation"),"independent declared section projection");
        var root=System.Text.Json.Nodes.JsonNode.Parse(committed.Profiles!)!.AsObject();
        var selected=root["Air"]!.AsArray().Single(x=>x!["AhuId"]!.GetValue<string>()=="CAV")!.AsObject();
        var replacement=(System.Text.Json.Nodes.JsonObject)selected.DeepClone();replacement["SensibleRecoveryEfficiency"]=.55;
        var changed=AhuWorkspace.ReplaceProfile(committed.Profiles,"CAV",replacement);
        var oldProfile=ProfileBoundaries.Parse(committed.Profiles)!;var newProfile=ProfileBoundaries.Parse(changed)!;
        Check(ProfileBoundaries.Save(new(new[]{oldProfile.Air!.Single(x=>x.AhuId=="VAV")}))==ProfileBoundaries.Save(new(new[]{newProfile.Air!.Single(x=>x.AhuId=="VAV")})),"selected edit preserves other AHU exactly");
        replacement["AhuId"]="VAV";Hold(()=>AhuWorkspace.ReplaceProfile(committed.Profiles,"CAV",replacement),"section editor cannot rename owner");
        Edit("SaveAhuInventory",committed,committed with{Profiles=changed});
        var changedCommit=(AhuWorkspace.Inventory)Edit("ReadAhuInventory")!;
        Check(ProfileBoundaries.Parse(changedCommit.Profiles)!.Air!.Single(x=>x.AhuId=="CAV").SensibleRecoveryEfficiency==.55,"selected section value committed");
        if(!args.Contains("--changed"))Edit("SaveAhuInventory",changedCommit,committed);
        if(args.Contains("--variable-branches")){
            // Explicitly remove Z2 supply/return from CAV, add to VAV.
            // Night-purge is deliberately disabled in the new multi-zone VAV passport:
            // current physical operator requires a single zone for this section.
            var small=cav with{Nodes=cav.Nodes.Where(n=>n.ZoneId!="Z2").ToArray(),Ducts=cav.Ducts.Where(d=>d.From!="Z2N"&&d.To!="Z2N").ToArray()};
            var large=vav with{Nodes=vav.Nodes.Concat(cav.Nodes.Where(n=>n.ZoneId=="Z2")).ToArray(),Ducts=vav.Ducts.Concat(cav.Ducts.Where(d=>d.From=="Z2N"||d.To=="Z2N")).ToArray()};
            var topology=AhuWorkspace.BindEditedNetworks(committed,JsonSerializer.Serialize(new[]{small,large}),ids);
            bool incompatible=false;try{Edit("SaveAhuInventory",committed,topology);}catch(TargetInvocationException ex) when(ex.InnerException is InvalidOperationException){incompatible=true;}
            Check(incompatible&&(AhuWorkspace.Inventory)Edit("ReadAhuInventory")! == committed,"variable topology with stale passport blocked atomically");
            var oldC=physical.Air!.Single(a=>a.AhuId=="CAV");var oldV=physical.Air!.Single(a=>a.AhuId=="VAV");
            var movedZone=oldC.Zones.Single(z=>z.ZoneId=="Z2") with{Vav=control,MinimumSupplyM3H=150};
            var nextC=oldC with{Zones=oldC.Zones.Where(z=>z.ZoneId!="Z2").ToArray(),CommonCavCalendar=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z1",Months(6,14))})};
            var nextV=oldV with{Zones=oldV.Zones.Select(z=>z with{NightControl=null}).Append(movedZone).ToArray(),NightPath=null,VavCalendar=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z3",Months(8,16)),new H5057CavBranchCalendar("Z2",Months(10,18))})};
            physical=physical with{Air=new[]{nextC,nextV}};
            topology=topology with{Profiles=ProfileBoundaries.Save(physical)};
            Edit("SaveAhuInventory",committed,topology);
            var actual=(AhuWorkspace.Inventory)Edit("ReadAhuInventory")!;
            Check(AhuWorkspace.Read(actual.Ahus,actual.Networks,actual.Co2,ids).Issues.Length==0,"variable graph topology committed with complete explicit new profile");
            Check(ProfileBoundaries.Parse(actual.Profiles)!.Air!.Single(a=>a.AhuId=="VAV").Zones.Count==2,"two-zone VAV profile published");
            byAhu["CAV"]=new[]{"Z1"};byAhu["VAV"]=new[]{"Z2","Z3"};
            File.WriteAllText(Path.Combine(args[1],"variable-topology.json"),JsonSerializer.Serialize(actual,new JsonSerializerOptions{WriteIndented=true}));
        }
        if(args.Contains("--three-owners")){
            // Physically distinct third unit; explicitly authored test nameplate,
            // source identity, graph, generator and calendar (not inferred in production).
            var small=cav with{Nodes=cav.Nodes.Where(n=>n.ZoneId!="Z2").ToArray(),Ducts=cav.Ducts.Where(d=>d.From!="Z2N"&&d.To!="Z2N").ToArray()};
            var third=cav with{AhuId="CAV2",EquipmentSource="MODEL:HF3_THIRD_AHU",Nodes=cav.Nodes.Where(n=>n.ZoneId!="Z1").ToArray(),Ducts=cav.Ducts.Where(d=>d.From!="Z1N"&&d.To!="Z1N").ToArray()};
            var fields=committed.Ahus!.Split(';').Single(r=>r.StartsWith("CAV|",StringComparison.Ordinal)).Split('|');
            fields[2]="Z1";var newRow=string.Join("|",fields);fields[0]="CAV2";fields[1]=third.EquipmentSource;fields[2]="Z2";var thirdRow=string.Join("|",fields);
            var draftRows=string.Join(";",committed.Ahus.Split(';').Select(r=>r.StartsWith("CAV|",StringComparison.Ordinal)?newRow:r).Append(thirdRow));
            var topology=AhuWorkspace.BindEditedNetworks(committed with{Ahus=draftRows},JsonSerializer.Serialize(new[]{small,vav,third}),ids);
            var oldC=physical.Air!.Single(a=>a.AhuId=="CAV");var oldV=physical.Air!.Single(a=>a.AhuId=="VAV");
            var nextC=oldC with{Zones=oldC.Zones.Where(z=>z.ZoneId=="Z1").ToArray(),CommonCavCalendar=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z1",Months(6,14))})};
            var next3=oldC with{AhuId="CAV2",Zones=oldC.Zones.Where(z=>z.ZoneId=="Z2").ToArray(),CommonCavCalendar=new H5057CommonCavCalendar(source,new[]{new H5057CavBranchCalendar("Z2",Months(10,18))})};
            physical=physical with{Air=new[]{nextC,oldV,next3}};
            topology=topology with{Profiles=ProfileBoundaries.Save(physical)};
            Edit("SaveAhuInventory",committed,topology);
            var actual=(AhuWorkspace.Inventory)Edit("ReadAhuInventory")!;
            Check(AhuWorkspace.Read(actual.Ahus,actual.Networks,actual.Co2,ids).Issues.Length==0,"three complete independent owner graphs and explicit source passports");
            byAhu["CAV"]=new[]{"Z1"};byAhu["CAV2"]=new[]{"Z2"};
            File.WriteAllText(Path.Combine(args[1],"three-owner-topology.json"),JsonSerializer.Serialize(actual,new JsonSerializerOptions{WriteIndented=true}));
        }
        var ownerCount=byAhu.Count;var deviceCount=2+3+3*ownerCount;
        var gp=Solve("group");
        Check(!gp.IsPlaceholder,"ordinary Zone Manager group plan ready");
        var links=AhuWorkspace.SectionConnections((AhuWorkspace.Inventory)Edit("ReadAhuInventory")!);
        Check(links.Length==2*ownerCount&&links.Where(x=>x.TargetKind=="Heating generator").All(x=>x.TargetId==hId)&&links.Where(x=>x.TargetKind=="Cooling generator").All(x=>x.TargetId==cId)&&links.Select(x=>x.AhuId).ToHashSet().SetEquals(byAhu.Keys),"section connection table uses actual owner-specific generator IDs");
        Check(((string[])Edit("AhuGeneratorChoices",true)!).Contains(hId)&&((string[])Edit("AhuGeneratorChoices",false)!).Contains(cId),"existing resolved generation IDs available for source editor");

        Check((bool)Edit("CanEditEquipmentProperty","Generation","HeatingGeneratorNominal")!,"shared generator rating property editable");
        Edit("EditEquipmentProperty","Generation","HeatingGeneratorNominal",1.4d);gp=Solve("group-nameplate");
        foreach(var z in ids){Check((bool)Edit("CanEditEquipmentProperty","Generation","HeatingAllocation:"+z)!,"shared heating weight editable "+z);Edit("EditEquipmentProperty","Generation","HeatingAllocation:"+z,1d);gp=Solve("group-weight-"+z);}
        Check(!gp.IsPlaceholder,"rated ordinary group plan ready");
        Check(gp.Systems!.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().RatedThermalPowerKilowatts==1.4,"declared shared generator nameplate frozen");
        Check(gp.Systems.HourlySourceCouplingLinks.Single().AllocationWeights.Values.All(w=>Math.Abs(w-1d/3)<1e-12),"dispatch weights normalized");
        bool withDhw=args.Contains("--dhw");
        if(withDhw){
            // Switch the existing shared building source, not a second generator.
            Edit("SetSystemService","Heating","DISTRICT_HEATING");Edit("SetHeatingNumeric","HeatingGeneratorEfficiency",1d);Edit("SetDefaultDhw","SAME_AS_HEATING");
            Edit("SetDhw","10;45;0.998;0.001163;"+string.Join(",",Enumerable.Range(0,24).Select(h=>h==8||h==18?6:0)));
            gp=Solve("group-dhw");
            Check(!gp.IsPlaceholder,"public group DHW plan ready");
            Check(gp.Systems!.PhysicalAhuDhwConnections is {} group && group.ZoneIds.ToHashSet().SetEquals(ids)&&group.GeneratorId==gp.Systems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().Id,"one shared district and potable owner");
        }
        var chunk=new GH_Chunk();AhuSharedHeating.WriteDeclaration(chunk,0,1.4,ids.ToDictionary(z=>z,z=>1d));var persisted=AhuSharedHeating.ReadDeclaration(chunk,0);
        Check(persisted.Item1==1.4&&persisted.Item2.Count==3&&persisted.Item2.Values.All(w=>w==1),"shared heating declaration persistence helper");
        var groupSaved=ProfileBoundaries.Save(gp.Systems.PhysicalProfileSources!);Check(groupSaved==ProfileBoundaries.Save(ProfileBoundaries.Parse(groupSaved)!),"physical passport roundtrip");
        Check(gp.Systems!.Rlt.Count==ownerCount&&gp.Systems.Ventilation.Count==3,"ordinary Zone Manager component projects physical group owners");
        Check(AhuNormativeProjection.BindOrdinaryOwners(gp.Systems).Count==ownerCount,"ordinary Zone Manager group owner binding exact");
        var src=new EpbSourceReference("HF2C-HF2-HF2-public-fixture","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
        var publicConstruction=BuildConstruction(building,src);
        var climate=BuildFullYearClimate(src,args.Contains("--warm"));
        var epb=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,building).WithInput(2,publicConstruction).WithInput(3,gp);
        new EpbModelComponent().TestSolve(epb);
        var publicModel=(epb.Data.GetValueOrDefault(0) as EawModelGoo)?.Value;
        var epbDiag=(epb.Data.GetValueOrDefault(2) as EawDiagnosticsGoo)?.Value.Entries;
        File.WriteAllText(Path.Combine(args[1],"epb-publicModel.json"),JsonSerializer.Serialize(new{Summary=epb.Data.GetValueOrDefault(1),Diagnostics=epbDiag,Resolved=publicModel?.ResolvedEpbModel?.IsResolved,CanonicalHeating=publicModel?.CanonicalHeating,Methods=publicModel is null?null:EawCalculateCompleteComponent.AvailableCalculationModels(publicModel)},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("EPB MODEL: "+epb.Data.GetValueOrDefault(1)); foreach(var d in epbDiag??[])Console.WriteLine(d.Code+": "+d.Message);
        Check(publicModel?.CanonicalHeating==true&&publicModel.ResolvedEpbModel?.IsResolved==true,"ordinary EPB publicModel resolved directly from manager plan");
        Check(EawCalculateCompleteComponent.AvailableCalculationModels(publicModel!).SequenceEqual(new[]{"ISO52016"}),"public Calculate offers only ISO52016");
        bool throughComponent=args.Contains("--component");
        EawCalculationResultData? data; string executionStatus;
        if(throughComponent){
            foreach(var method in new[]{"MONTHLY","ISO13790"}){
                var invalid=new GH_TestDataAccess().WithInput(0,new EawModelGoo(publicModel!)).WithInput(1,true).WithInput(2,method).WithInput(7,"OFF");
                new EawCalculateCompleteComponent().TestSolve(invalid);
                Check((invalid.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data?.Status!="Completed","unsupported group method fails closed: "+method);
            }
            var calc=new GH_TestDataAccess().WithInput(0,new EawModelGoo(publicModel!)).WithInput(1,true).WithInput(2,"ISO52016").WithInput(7,"OFF");
            Console.WriteLine("CALLING PUBLIC COMPONENT");
            new EawCalculateCompleteComponent().TestSolve(calc);
            data=(calc.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
            executionStatus=data?.Status??"MissingResult";
            Console.WriteLine("PUBLIC COMPONENT STATUS: "+executionStatus+" / "+calc.Data.GetValueOrDefault(1));
        } else {
            var run=BuildingEnergyCalculationCoordinator.Execute(publicModel!,null,null,null);
            data=run.Result.Data; executionStatus=run.Status.ToString();
        }
        File.WriteAllText(Path.Combine(args[1],"public-calculate.json"),JsonSerializer.Serialize(new{Status=executionStatus,Entries=data?.Diagnostics,Complete=data?.IsComplete,PlantHours=data?.SameHourGeneratorSourceEvidence?.Count,SharedCoolingHours=data?.SharedPhysicalCoolingHours?.Count,AhuHours=data?.PhysicalAhuHours?.Count,AirflowHours=data?.PhysicalAirflowHours?.Count,Audit=data?.SameHourGeneratorSourceAudit,ThroughComponent=throughComponent},new JsonSerializerOptions{WriteIndented=true}));
        foreach(var d in data?.Diagnostics??[]) Console.WriteLine(d.Code+": "+d.Message);
        Check(executionStatus=="Completed"&&data?.SameHourGeneratorSourceEvidence?.Count==9504&&data.SharedPhysicalCoolingHours?.Count==9504&&data.PhysicalAhuHours?.Count==9504&&data.PhysicalAirflowHours?.Count==28512,"public year contains all accepted group receipts");
        Check(data!.IsComplete==false,"no unsupported national certification");
        var owned=gp.Systems.PhysicalDeviceNodes;
        Check(owned.Count==2*ownerCount&&owned.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()==2*ownerCount,"two fan identities per AHU derived once from pressure graph");
        Check(owned.All(f=>byAhu[f.EquipmentNodeId.Split('|')[0]].ToHashSet().SetEquals(f.ZoneIds)),"exact fan-zone authority");
        Check(ReferenceEquals(gp.Systems,Roster.BindFanOwners(gp.Systems,ids,owned[0].SystemSetId)),"existing exact fan roster retained without regeneration");
        Hold(()=>Roster.BindFanOwners(gp.Systems with{PhysicalDeviceNodes=owned.Take(3).ToArray()},ids,owned[0].SystemSetId),"partial fan inventory rejected");
        Hold(()=>Roster.BindFanOwners(gp.Systems with{PhysicalDeviceNodes=owned.Select((f,i)=>i==0?f with{ZoneIds=new[]{"Z3"}}:f).ToArray()},ids,owned[0].SystemSetId),"wrong fan ownership rejected");
        var malformed=BuildingEnergyCalculationCoordinator.Execute(publicModel! with{Systems=publicModel.Systems! with{PhysicalDeviceNodes=owned.Take(3).ToArray()}},null,null,null);
        Check(malformed.Status.ToString()=="Failed","public incomplete fan roster fails closed");
        var wrongRoute=BuildingEnergyCalculationCoordinator.Execute(publicModel! with{CanonicalHeating=false},null,null,null);
        Check(wrongRoute.Status.ToString()=="Failed","public missing canonical heating fails closed");
        var componentResult=data!;
        var sharedSeries=componentResult.EnergySeries(EawEnergyBasis.HourlyGroup);
var projection=componentResult.GroupPhysicalDeviceMonths??throw new Exception("missing group physical month projection");
        if(sharedSeries.Count!=projection.Devices.Count||sharedSeries.Where((row,index)=>{
    var d=projection.Devices[index];
    return row.DeviceId!=d.Device.DeviceId||row.Owner!=d.Device.Owner||row.Service!=d.Device.Service||
        row.Carrier!=d.Device.Carrier||row.Scenario is not null||row.IsExport||!row.MonthsKwh.SequenceEqual(d.MonthsKwh);
}).Any())throw new InvalidOperationException("Accepted device energy series changed.");
Console.WriteLine("ENERGY_SERIES_MATCH "+sharedSeries.Count);
Check(projection.AnnualHours==8760&&projection.InitializationHours==744&&projection.AcceptedDeviceHourReceipts==9504*deviceCount&&projection.Devices.Count==deviceCount,"complete accepted device month roster");
        Check(projection.PhysicalMonthConserved&&!projection.NationalPostingAdmitted&&componentResult.ActualPairValidatedProduction is null&&componentResult.SixStateProduction is null,"physical publication without national claims");
        Check(projection.Devices.All(x=>x.MonthsKwh.Count==12&&x.MonthsKwh.All(v=>double.IsFinite(v)&&v>=0)),"12 finite nonnegative accepted months per device");
        Check(projection.Devices.Count(x=>x.H5057Owner is not null)==2*ownerCount&&projection.Devices.Where(x=>x.H5057Owner is not null).All(x=>!x.H5057Owner!.NativeComponentBound&&byAhu[x.H5057Owner.AhuId].ToHashSet().SetEquals(x.H5057Owner.ZoneIds)),"exact H5057 physical fan owners without native component fabrication");
        Check(projection.Devices.Single(x=>x.Device.Service==(withDhw?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator")).H5050CarrierClassification==(withDhw?(H5050EnergyCarrier?)null:H5050EnergyCarrier.GaseousFossil),"carrier candidate classification does not guess district supplier");
        Check(projection.Devices.Where(x=>x.Device.Carrier=="Electricity").All(x=>x.H5050CarrierClassification==H5050EnergyCarrier.Electricity),"electrical carrier classification");
        var monthJson=new JsonSerializerOptions{WriteIndented=true};monthJson.Converters.Add(new JsonStringEnumConverter());
        File.WriteAllText(Path.Combine(args[1],"device-months.json"),JsonSerializer.Serialize(projection,monthJson));

        var ph=componentResult.SameHourGeneratorSourceEvidence!;var pc=componentResult.SharedPhysicalCoolingHours!;var pa=componentResult.PhysicalAhuHours!;var th=componentResult.ThermalBalance!.Zones.ToDictionary(z=>z.ZoneId,z=>z.Hourly!);
        File.WriteAllText(Path.Combine(args[1],"source-provenance.json"),JsonSerializer.Serialize(new{publicModel!.ValueFingerprint,ClimateId=climate.Id,ClimateProvenance=climate.Provenance,ClimateMetadata=climate.Metadata,FullHeatingReceiptSha256=EawFingerprint.OfStreaming(ph),FullCoolingReceiptSha256=EawFingerprint.OfStreaming(pc),FullAhuReceiptSha256=EawFingerprint.OfStreaming(pa)},new JsonSerializerOptions{WriteIndented=true}));
        Check(ph.Count==9504&&pc.Count==9504&&pa.Count==9504&&componentResult.PhysicalAirflowHours?.Count==28512,"public runtime publishes complete group calendars");
        var dhwLines=new List<string>{"prepared_hour,year_hour,required_kwh,delivered_kwh,unmet_kwh,draw_litres,shared_carrier_kwh"};
        var summaryLines=new List<string>{"prepared_hour,year_hour,room_heat_kwh,heat_ahu_kwh,heat_loss_kwh,generated_heat_kwh,heating_carrier_kwh,ahu_cooling_kwh,ahu_cold_gen_kwh,fc_net_kwh,fc_cold_gen_kwh,chiller_kwh,compressor_kwh,rejection_kwh,ahu_fan_kwh,fc_fan_kwh,pump_kwh,ahu_reserved_kw,fc_peak_kw,humidity_residual_kg,co2_residual_kg"};
        var deviceLines=new List<string>{"prepared_hour,device_id,kind,kwh"};
        var airLines=new List<string>{"prepared_hour,year_hour,ahu,heat_kwh,cool_kwh,cold_gen_kwh,condensate_kg,pump_kwh,supply_c,supply_x,off,moist_energy_residual_kwh,moist_vapor_residual_kg"};
        var zoneLines=new List<string>{"prepared_hour,year_hour,zone,air_c,load_w,humidity_kgkg,co2_ppm,fc_net_kwh,fc_coil_kwh,fc_fan_kwh,fc_gross_kwh,fc_latent_kwh,fc_condensate_kg,j2_condensate_kg"};
        for(int h=0;h<ph.Count;h++){
            var g=ph[h];var c=pc[h];var a=pa[h];var fc=c.FanCoils!;var hs=g.AhuHeatingCoils!;var cs=c.AhuCoolingCoils!;
            if(g.PreparedHour!=h||c.PreparedHour!=h||a.PreparedStep!=h)throw new Exception("nonsequential public receipt");
            summaryLines.Add(FormattableString.Invariant($"{h},{a.YearHour},{g.RoomHeatKwhByZone.Values.Sum():R},{hs.Sum(x=>x.GeneratorKwh):R},{g.NonRecoverableDistributionKwh:R},{g.GeneratedHeatKwh:R},{g.CarrierInputKwh:R},{cs.Sum(x=>x.DeliveredKwh):R},{cs.Sum(x=>x.GeneratorKwh):R},{fc.Terminals.Sum(x=>x.NetSensibleKwh):R},{fc.Terminals.Sum(x=>x.GeneratorKwh):R},{c.GeneratorCoolingKwh:R},{c.CompressorElectricityKwh:R},{c.RejectionKwh:R},{a.FanElectricKwh:R},{fc.Terminals.Sum(x=>x.FanElectricKwh):R},{cs.Sum(x=>x.Distribution?.PumpElectricKwh??0):R},{fc.AhuReservedKw:R},{fc.Terminals.Sum(x=>x.GeneratorPeakKw):R},{a.MaximumHumidityResidualKg:R},{a.MaximumCo2ResidualKg:R}"));
            if(withDhw){var d=g.DirectDhw??throw new Exception("missing accepted DHW");dhwLines.Add(FormattableString.Invariant($"{h},{a.YearHour},{d.RequiredDhwKwh:R},{d.DeliveredDhwKwh:R},{d.UnmetDhwKwh:R},{d.DrawLitres:R},{g.CarrierInputKwh:R}"));}
            foreach(var gen in g.Generators)deviceLines.Add(FormattableString.Invariant($"{h},{gen.GeneratorId},{(withDhw?"district_heat":"gas")},{gen.CarrierInputKilowattHours:R}"));
            deviceLines.Add(FormattableString.Invariant($"{h},{c.GeneratorId},compressor,{c.CompressorElectricityKwh:R}"));
            foreach(var f in owned)deviceLines.Add(FormattableString.Invariant($"{h},{f.DeviceId},ahu_fan,{a.FanElectricityByDeviceKwh[f.EquipmentNodeId]:R}"));
            foreach(var t in fc.Terminals){deviceLines.Add(FormattableString.Invariant($"{h},{t.FanId},fc_fan,{t.FanElectricKwh:R}"));var z=th[t.ZoneId];zoneLines.Add(FormattableString.Invariant($"{h},{a.YearHour},{t.ZoneId},{z.AirTemperatureCelsius[h]:R},{z.SignedLoadWatts[h]:R},{a.EndHumidityRatio[t.ZoneId]:R},{a.EndCo2Ppm[t.ZoneId]:R},{t.NetSensibleKwh:R},{t.CoilKwh:R},{t.FanElectricKwh:R},{t.GrossSensibleKwh:R},{t.LatentKwh:R},{t.CondensateKg:R},{a.FanCoilCondensateByZoneKg![t.ZoneId]:R}"));}
            foreach(var q in cs){var b=hs.Single(x=>x.AhuId==q.AhuId);var sp=a.SupplyByAhu[q.AhuId];var m=a.MoistAirByAhu.GetValueOrDefault(q.AhuId);var pumpBinding=physical.Air!.Single(x=>x.AhuId==q.AhuId).ActiveSections!.Cooling!;var pumpId=pumpBinding!.Hydraulics!.Build(q.CoilId,new(pumpBinding.UaWPerK,pumpBinding.WaterMassFlowKgH,pumpBinding.WaterSpecificHeatKwhKgK),true)!.Distribution!.Circulator!.Id;deviceLines.Add(FormattableString.Invariant($"{h},{pumpId},pump,{q.Distribution?.PumpElectricKwh??0:R}"));airLines.Add(FormattableString.Invariant($"{h},{a.YearHour},{q.AhuId},{b.DeliveredKwh:R},{q.DeliveredKwh:R},{q.GeneratorKwh:R},{q.MoistCoil!.CondensateKg:R},{q.Distribution?.PumpElectricKwh??0:R},{sp.SupplyC:R},{sp.SupplyX:R},{(sp.CalendarOff?1:0)},{m?.EnergyResidualKwh??0:R},{m?.VaporResidualKg??0:R}"));}
        }
        File.WriteAllLines(Path.Combine(args[1],"public-plant.csv"),summaryLines);File.WriteAllLines(Path.Combine(args[1],"public-devices.csv"),deviceLines);File.WriteAllLines(Path.Combine(args[1],"public-ahu.csv"),airLines);File.WriteAllLines(Path.Combine(args[1],"public-zones.csv"),zoneLines);
        File.WriteAllText(Path.Combine(args[1],"public-runtime-export.json"),JsonSerializer.Serialize(new{componentResult.Status,componentResult.IsComplete,WP21R2SameHourSourceAudit = componentResult.SameHourGeneratorSourceAudit,componentResult.Diagnostics,PlantHours=ph.Count,SharedCoolingHours=pc.Count,AhuHours=pa.Count,AirflowHours=componentResult.PhysicalAirflowHours?.Count,HeatingNameplate=1.4,ColdNameplate=2.4,ChillerEer=eer,Fans=owned.Select(x=>new{x.DeviceId,x.EquipmentNodeId,x.ZoneIds}),DirectRuntimeDigest=data.SameHourGeneratorSourceAudit?.AcceptedHourVectorSha256,ComponentExecutionQualified=throughComponent},new JsonSerializerOptions{WriteIndented=true}));
        if(withDhw){
            File.WriteAllLines(Path.Combine(args[1],"public-dhw.csv"),dhwLines);
            File.WriteAllText(Path.Combine(args[1],"dhw-receipt.json"),JsonSerializer.Serialize(componentResult.PhysicalDhwServiceReceipt,new JsonSerializerOptions{WriteIndented=true}));
            Check(componentResult.PhysicalDhwServiceReceipt is {Status:"SHARED_DIRECT_OUTLET_ACCEPTED"},"public DHW receipt accepted");
            Check(ph.Skip(744).Any(g=>g.DirectDhw!.DeliveredDhwKwh>0&&g.RoomHeatKwhByZone.Values.Sum()>0&&g.AhuHeatingCoils!.Sum(t=>t.DeliveredKwh)>0),"simultaneous room AHU DHW");
            Check(ph.All(g=>g.GeneratedHeatKwh<=1.4+1e-8 && Math.Abs(g.CarrierInputKwh-g.GeneratedHeatKwh)<1e-8 && Math.Abs(g.GeneratedHeatKwh-g.RoomHeatKwhByZone.Values.Sum()-g.AhuHeatingCoils!.Sum(t=>t.GeneratorKwh)-g.NonRecoverableDistributionKwh-g.DirectDhw!.DeliveredDhwKwh)<1e-8),"shared district first law and power every hour");
            Check(ph.All(g=>g.DirectDhw!.UnmetDhwKwh<1e-8),"direct potable draw delivered");
        }
        if(args.Contains("--warm"))Check(pc.Skip(744).Any(c=>c.FanCoils!.AhuKwh>1e-8&&c.FanCoils.Terminals.Any(t=>t.CoilKwh>1e-8)),"actual simultaneous AHU/FC cooling in warm public runtime");
        else Check(pc.Skip(744).All(c=>c.FanCoils!.Terminals.All(t=>t.CoilKwh<=1e-8)),"mild fixture FC remains inactive; no shared-load qualification claimed");
        Check(ph.Skip(744).Any(g=>g.RoomHeatKwhByZone.Values.Sum()>0&&g.AhuHeatingCoils!.Sum(t=>t.DeliveredKwh)>0),"actual simultaneous room and AHU heat in public runtime");
        Console.WriteLine("MANAGER READY="+!gp.IsPlaceholder+"; STATIC RLT="+gp.Systems.ZoneManagerFinalDefinitions?.Rlt.Count);
        Console.WriteLine($"MANAGER PROBE PASS {checks}/{checks}");return;
    }
    if(args.Contains("--stageg-probe"))
    {
        var atUse=IndoorConditionsProviders.Resolve("AT2025","OFFICE",null,out _,out _);
        var stageG=ZoneAssignmentRuntime.Resolve(building,atUse,baseSys,null,Array.Empty<EawZoneOverride>());
        File.WriteAllText(Path.Combine(args[1],"stageg-probe.json"),JsonSerializer.Serialize(new{stageG.Ready,stageG.Plan.IsPlaceholder,stageG.Systems.Rlt,stageG.Systems.Ventilation,stageG.Diagnostics,StaticDefinitions=stageG.Systems.ZoneManagerFinalDefinitions?.Rlt.Count},new JsonSerializerOptions{WriteIndented=true}));
        Check(stageG.Systems.Rlt.Count==2&&stageG.Systems.Ventilation.Count==3,"actual Stage G Resolve calls owner projection");
        Check(AhuNormativeProjection.BindOrdinaryOwners(stageG.Systems).Count==2,"actual Stage G resolved owner projection exact");
        Console.WriteLine("STAGE G READY="+stageG.Ready+"; STATIC RLT="+stageG.Systems.ZoneManagerFinalDefinitions?.Rlt.Count);
        Console.WriteLine($"PROBE PASS {checks}/{checks}");return;
    }
    system=projected;rltRows=system.Rlt.ToArray();ventRows=system.Ventilation.ToArray();
    File.WriteAllText(Path.Combine(args[1],"owner-projection.json"),JsonSerializer.Serialize(new{system.Rlt,system.Ventilation},new JsonSerializerOptions{WriteIndented=true}));
    var binding=AhuNormativeProjection.BindOrdinaryOwners(system);
    Check(binding.Count==2&&binding["CAV"].HeatRecoveryFraction==.5&&binding["VAV"].HeatRecoveryFraction==.73&&binding["VAV"].MoistureRecoveryFraction==.5,"ordinary resolved H5057 owner binding, no recovery averaging");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Rlt=new[]{rltRows[0]}}),"missing RLT owner rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Rlt=new[]{rltRows[0],rltRows[1] with{Data=rltRows[1].Data! with{HeatRecoveryFraction=.5}}}}),"mismatched RLT recovery rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Rlt=new[]{rltRows[0],rltRows[1] with{Data=rltRows[1].Data! with{ZoneIds=new[]{new ZoneId("Z1")}}}}}),"cross-owner zone rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Rlt=new[]{rltRows[0] with{Data=rltRows[0].Data! with{CommonCavCalendar=null}},rltRows[1]}}),"missing CAV calendar rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Ventilation=ventRows.Select(v=>v.CoreVentilation!.ZoneIds[0].Value=="Z3"?v with{CoreVentilation=v.CoreVentilation with{NightVentilationAvailable=false}}:v).ToArray()}),"missing normative night authority rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(system with{Rlt=new[]{rltRows[0],rltRows[1] with{Data=rltRows[1].Data! with{DesignAirFlowCubicMetresPerHour=299}}}}),"mismatched VAV design flow rejected");
    var profile=En16798Schedules.Get("office_single");
    var weather=Enumerable.Range(0,count).Select(h=>new EpbWeatherSample(new DateTimeOffset(2001,1,1,0,0,0,TimeSpan.Zero).AddHours(YearHour(h)),Outdoor(YearHour(h)),null,0,0,0,4,MoistureMixingRatioKgKg:OutdoorX(YearHour(h))){AtmosphericPressurePa=101325}).ToArray();
    mat=mat with{ResolvedModel=resolvedModel with{Climate=new EpbClimateDataset("fixture","FIXTURE",0,0,0,weather.Skip(init).ToArray(),profile.Provenance),OperatingContextByZoneId=operating.ToDictionary(x=>x.Key,x=>x.Value with{OperatingProfile=profile})},OperatingStatesByZoneId=clocks.ToDictionary(x=>x.Key,x=>(IReadOnlyList<EpbHourlyOperatingState>)x.Value.Select(q=>q with{MoistureProductionGm2h=.4,Co2ProductionLm2h=.25,MinOperativeTemperatureC=20,MaxOperativeTemperatureC=24}).ToArray()),PreparedWeatherSamples=weather,ScheduledVentilationAirflowCubicMetresPerSecondByZoneId=ids.ToDictionary(z=>z,z=>(IReadOnlyList<double>)Series((z=="Z3"?150d:200d)/3600))};
    var model=new EawModel("fixture","MODEL:HF2C-HF2",false){Systems=system,ResolvedEpbModel=mat.ResolvedModel,CanonicalHeating=true};
    var bound=AhuProfileSources.Bind(model,mat);
    Check(bound.NativeEn16798Part51AirNetworkDemandsByAhuId.Count==2&&bound.NativeEn16798Part51AirNetworkHourSourcesByAhuId.Values.All(x=>x.Count==annual)&&bound.NativeEn16798Part7PhysicalAirflowByZoneId.Values.All(x=>x.Count==count),"ordinary source materialization exact owner/year/init rosters");
    Hold(()=>AhuProfileSources.Bind(bound,mat),"duplicate materialized sources rejected");
    Check(Enumerable.Range(0,annual).All(h=>{var c=bound.NativeEn16798Part51AirNetworkDemandsByAhuId["CAV"][h];var v=bound.NativeEn16798Part51AirNetworkDemandsByAhuId["VAV"][h];var a=bound.NativeEn16798Part51AirNetworkHourSourcesByAhuId["VAV"][h];return c.FixedCavCalendar&&c.ZoneMinimumSupplyM3H["Z1"]==(cm[h][0]?200:0)&&c.ZoneMinimumSupplyM3H["Z2"]==(cm[h][1]?200:0)&&v.VavAvailability!["Z3"]==vm[h][0]&&a.PhysicalNight!.Available==(h%24<6)&&a.OutdoorAmbientC==Outdoor(h)&&Math.Abs(a.OutdoorAmbientX-OutdoorX(h))<1e-12;}),"every CAV/VAV calendar, night availability and physical weather matched");
    var vcType=typeof(SameHourPlantSource).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.Coupling.VentilationPhysicalSourceCoordinator")!;
    var prepared=vcType.GetMethod("Materialize",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object[]{bound,mat,networks,frozen,true})!;
    bridge=(VentilationHourlyCouplingAdapter)prepared.GetType().GetProperty("Driver")!.GetValue(prepared)!;
    j2=(J2)prepared.GetType().GetProperty("ClosedLoop")!.GetValue(prepared)!;
    Check(j2 is not null,"existing Stage C ventilation source coordinator used");
    var transaction=new EawIso52016MultizoneTransaction(bridge,mat);
    var type=typeof(PassiveAhu).GetNestedType("CausalPreview",BindingFlags.NonPublic)!;
    var causal=(IIso52016IterativeMultizoneHourSource)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{transaction},null)!;
    Hold(()=>new SameHourPlantSource(causal,system,mat),"public WP21 guard remains closed");
    var ct=typeof(SameHourPlantSource).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.CoupledPlantHourCoordinator")!;
    var coordinator=ct.GetMethod("CreateCanonicalHeatingAware",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object?[]{system,mat,true,bridge})!;
    var decorator=(Func<IIso52016MultizoneHourSource,IIso52016MultizoneHourSource>)ct.GetProperty("Decorator")!.GetValue(coordinator)!;
    var native=(SameHourPlantSource)decorator(transaction);
    Check(ReferenceEquals(native,ct.GetProperty("Plant")!.GetValue(coordinator)),"existing CoupledPlantHourCoordinator selects group WP21");
    var result=Iso52016UnifiedMultizoneMatrix.CalculateAdaptive(input,new[]{wall},faceOwnership:new[]{new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership("W23","IZ-Z2","IZ-Z3")},physicalHourlySource:native);
    var ledger=(AcceptedDeviceEnergyTransaction)typeof(SameHourPlantSource).GetProperty("Ownership",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(native)!;
    ledger.RequireComplete();Check(ledger.AcceptedHours==count&&ledger.AcceptedDeviceHourReceipts==(combined?7L:4L)*count,"native WP21 plant ledger complete");
    ct.GetMethod("VerifyAcceptedCalendar")!.Invoke(coordinator,new object[]{init,annual});
    var crossCount=(long)ct.GetProperty("CrossServiceAcceptedDeviceHours")!.GetValue(coordinator)!;
    Check(crossCount==4L*count,"native cross-service fan audit complete (4 devices)");
    Check(result.Hours.Count==count&&native.AcceptedHours.Count==count&&native.AcceptedSharedCooling!.Count==count&&j2!.CompletedAnnualHours==annual,"native WP21 accepted full year and initialization");
    var zoneResults=ids.Select(z=>{
        var hourly=new EpbThermalBalanceHourlyResult(result.Hours.Select(r=>r.DeliveredHvacWatts[z]).ToArray(),result.Hours.Select(r=>r.OperativeTemperatureCelsius[z]).ToArray(),result.Hours.Select(r=>r.AirTemperatureCelsius[z]).ToArray(),result.Hours.Select(r=>r.MeanRadiantTemperatureCelsius[z]).ToArray(),result.Hours.Select(r=>r.SolarGainsWatts[z]).ToArray(),init,annual);
        var months=Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,Enumerable.Range(init,annual).Where(h=>month[h]==m).Sum(h=>Math.Max(0,hourly.SignedLoadWatts[h])/1000),Enumerable.Range(init,annual).Where(h=>month[h]==m).Sum(h=>Math.Max(0,-hourly.SignedLoadWatts[h])/1000),null,null,null,null,null,null,null,null,null,null)).ToArray();
        return new EpbThermalBalanceZoneResult(z,months,months.Sum(m=>m.HeatingNeedKilowattHours),months.Sum(m=>m.CoolingNeedKilowattHours),Hourly:hourly);
    }).ToArray();
    var thermal=new EpbThermalBalanceResult("HF2B-fixture",EpbThermalBalanceMethod.Hourly,"hourly","ISO52016",zoneResults,zoneResults.Sum(z=>z.AnnualHeatingNeedKilowattHours),zoneResults.Sum(z=>z.AnnualCoolingNeedKilowattHours),[],[]);
    thermal.Validate();
    var stageCAudit=PassiveAhu.Verify(bound,mat,thermal,native,j2,crossCount,transaction.AcceptedAirflow);
    Check(stageCAudit.Count==count*ids.Length,"Stage C group accepted-hour air/plant audit, exact terminal roster");
    Hold(()=>PassiveAhu.Verify(bound,mat,thermal,native,j2,crossCount-1,transaction.AcceptedAirflow),"Stage C audit rejects missing fan receipt");
    Hold(()=>PassiveAhu.Verify(bound,mat,thermal,native,j2,crossCount,transaction.AcceptedAirflow.Where(x=>x.Key!="Z3").ToDictionary(x=>x.Key,x=>x.Value)),"Stage C audit rejects missing zone air receipts");
    var proof=AcceptedHourPlantAudit.Verify(native.AcceptedHours,thermal,mat,"MODEL:HF2B:FIXTURE");
    Check(proof.PreparedHours==count&&proof.AnnualHours==annual&&proof.PlantCount==1&&Math.Abs(proof.AnnualRoomHeatKwh-thermal.AnnualHeatingNeedKilowattHours)<1e-7,"group WP21 accepted-hour audit against actual matrix load vectors");
    var bad=native.AcceptedHours.ToArray();var original=bad[0];bad[0]=original with{AhuHeatingCoils=new[]{original.AhuHeatingCoils![0],original.AhuHeatingCoils[0]}};
    Hold(()=>AcceptedHourPlantAudit.Verify(bad,thermal,mat,"MODEL:HF2B:FIXTURE"),"group audit rejects duplicate AHU identity");
    File.WriteAllText(Path.Combine(args[1],"native-plant-audit.json"),JsonSerializer.Serialize(proof,new JsonSerializerOptions{WriteIndented=true}));
    using var file=new StreamWriter(Path.Combine(args[1],"native-wp21.csv"));
    file.WriteLine("step,year_hour,room,ahu_heat,dhw,heat_import,ahu_cooling,chiller,compressor,pump,fan,heat_capacity,cold_capacity,enthalpy_residual,moisture_residual,co2_residual,matrix_residual,fc_sensible,fc_generator,fc_fan,fc_condensate");
    using var devicesFile=new StreamWriter(Path.Combine(args[1],"native-devices.csv"));
    devicesFile.WriteLine("step,device,service,carrier,kwh");
    using var branchesFile=new StreamWriter(Path.Combine(args[1],"native-branches.csv"));
    branchesFile.WriteLine("step,ahu,off,night,heating,cooling,generated_cooling,pump,condensate");
    using var fcFile=new StreamWriter(Path.Combine(args[1],"native-fancoils.csv"));
    fcFile.WriteLine("step,zone,net_sensible,generator,fan,condensate,peak,ahu_reserved,gross_sensible,latent,coil,committed_condensate");
    using var nightFile=new StreamWriter(Path.Combine(args[1],"night-authority.csv"));
    nightFile.WriteLine("step,year_hour,available,base_on,previous_air,outdoor,heating_criterion,cooling_criterion,expected,actual,fc_sensible");
    int jointCooling=0,fcHours=0,fcOnlyHours=0,ahuOnlyHours=0,eligibleHours=0,blockedByTemperature=0;
    int joint=0, heatHours=0,coldHours=0,night=0;double maxHeat=0,maxCool=0,maxE=0,maxM=0,maxCo=0,maxMatrix=0;
    for(int h=0;h<count;h++){
      var hr=native.AcceptedHours[h];var cr=native.AcceptedSharedCooling![h];var ar=j2!.Completed[h];var mr=result.Hours[h];
      var hs=hr.AhuHeatingCoils!;var cs=cr.AhuCoolingCoils!;
      if(hs.Count!=2||cs.Count!=2||hr.AhuHeatingCoil is not null||cr.AhuCoolingCoil is not null||!hs.Select(x=>x.AhuId).ToHashSet().SetEquals(byAhu.Keys)||!cs.Select(x=>x.AhuId).ToHashSet().SetEquals(byAhu.Keys))throw new Exception("invalid group receipts");
      devicesFile.WriteLine(FormattableString.Invariant($"{h},DISTRICT,SharedHeatingDhwGenerator,DistrictHeat,{hr.CarrierInputKwh:R}"));
      devicesFile.WriteLine(FormattableString.Invariant($"{h},CHILLER,HydronicCoolingCompressor,Electricity,{cr.CompressorElectricityKwh:R}"));
      foreach(var fan in ar.FanElectricityByDeviceKwh)devicesFile.WriteLine(FormattableString.Invariant($"{h},{fan.Key},MechanicalFan,Electricity,{fan.Value:R}"));
      foreach(var sc in cs){var branch=branches.Single(b=>b.AhuId==sc.AhuId);devicesFile.WriteLine(FormattableString.Invariant($"{h},{branch.Cooling.Hydronic!.Distribution!.Circulator!.Id},AhuCoolingCirculationPump,Electricity,{sc.Distribution?.PumpElectricKwh??0:R}"));}
      var room=hr.RoomHeatKwhByZone.Values.Sum();var ah=hs.Sum(x=>x.GeneratorKwh);var ac=cs.Sum(x=>x.GeneratorKwh);var dh=hr.DirectDhw!.DeliveredDhwKwh;
      var fcSensible=0d;var fcGenerator=0d;var fcFan=0d;var fcCondensate=0d;
      if(combined)
      {
        var fc=cr.FanCoils??throw new Exception("missing combined FC settlement");
        if(fc.Terminals.Count!=ids.Length||Math.Abs(fc.AhuKwh-ac)>1e-8||fc.AhuReservedKw+fc.Terminals.Sum(t=>t.GeneratorPeakKw)>coldRating+1e-8)throw new Exception("combined coincident peak mismatch");
        foreach(var t in fc.Terminals)
        {
          if(Math.Abs(t.NetSensibleKwh-Math.Max(0,-mr.DeliveredHvacWatts[t.ZoneId])/1000)>1e-8||Math.Abs(t.GeneratorKwh-t.GrossSensibleKwh-t.LatentKwh)>1e-8||Math.Abs(t.NetSensibleKwh-t.GrossSensibleKwh+t.FanElectricKwh)>1e-8)throw new Exception("FC accepted delivery or balance mismatch");
          devicesFile.WriteLine(FormattableString.Invariant($"{h},{t.FanId},FanCoilFan,Electricity,{t.FanElectricKwh:R}"));
          fcFile.WriteLine(FormattableString.Invariant($"{h},{t.ZoneId},{t.NetSensibleKwh:R},{t.GeneratorKwh:R},{t.FanElectricKwh:R},{t.CondensateKg:R},{t.GeneratorPeakKw:R},{fc.AhuReservedKw:R},{t.GrossSensibleKwh:R},{t.LatentKwh:R},{t.CoilKwh:R},{ar.FanCoilCondensateByZoneKg![t.ZoneId]:R}"));
        }
        fcSensible=fc.Terminals.Sum(t=>t.NetSensibleKwh);fcGenerator=fc.Terminals.Sum(t=>t.GeneratorKwh);fcFan=fc.Terminals.Sum(t=>t.FanElectricKwh);fcCondensate=fc.Terminals.Sum(t=>t.CondensateKg);
        if(h>=init&&fcGenerator>0){fcHours++;if(ac>0)jointCooling++;else fcOnlyHours++;} if(h>=init&&ac>0&&fcGenerator==0)ahuOnlyHours++;
      }
      maxHeat=Math.Max(maxHeat,Math.Abs(hr.CarrierInputKwh-room-ah-dh));maxCool=Math.Max(maxCool,Math.Abs(cr.GeneratorCoolingKwh-ac-fcGenerator));
      if(hr.CarrierInputKwh>1.4+1e-8||cr.GeneratorCoolingKwh>coldRating+1e-8||Math.Abs(cr.CompressorElectricityKwh-(ac+fcGenerator)/3)>1e-8||hr.DirectDhw.UnmetDhwKwh>1e-8||Math.Abs(room-mr.DeliveredHvacWatts.Values.Sum(q=>Math.Max(0,q))/1000)>1e-8)throw new Exception("plant power or delivery mismatch");
      foreach(var z in ids)if(mr.DeliveredHvacWatts[z]<-1000*fcRating-1e-8||mr.DeliveredHvacWatts[z]>200+1e-8)throw new Exception("zone capacity");
      var priorAir=h==0?20:result.Hours[h-1].AirTemperatureCelsius["Z3"];
      bool avail=YearHour(h)%24<6, baseOn=vm[YearHour(h)][0];double ambient=Outdoor(YearHour(h));
      bool eligible=avail&&!baseOn&&priorAir>=24-1e-6&&ambient<priorAir&&ambient>=18;
      bool actualNight=ar.SupplyByAhu["VAV"].PhysicalNightPurge;
      if(eligible!=actualNight)throw new Exception($"night authority mismatch {h} {priorAir:R} {ambient:R} {eligible} {actualNight}");
      if(h>=init&&eligible)eligibleHours++;if(h>=init&&avail&&!baseOn&&ambient>=18&&priorAir<24-1e-6)blockedByTemperature++;
      nightFile.WriteLine(FormattableString.Invariant($"{h},{YearHour(h)},{(avail?1:0)},{(baseOn?1:0)},{priorAir:R},{ambient:R},18,24,{(eligible?1:0)},{(actualNight?1:0)},{(combined?cr.FanCoils!.Terminals.Single(t=>t.ZoneId=="Z3").NetSensibleKwh:0):R}"));
      if(h>=init){if(room>0&&ah>0&&dh>0)joint++;if(ah>0)heatHours++;if(ac>0)coldHours++;if(ar.SupplyByAhu["VAV"].PhysicalNightPurge)night++;}
      foreach(var b in byAhu.Keys){var sh=hs.Single(x=>x.AhuId==b);var sc=cs.Single(x=>x.AhuId==b);var sa=ar.SupplyByAhu[b];var ta=ar.ThermalByAhu[b];if(Math.Abs(ta.HeatingUsefulKwh-sh.DeliveredKwh)>1e-8||Math.Abs(ta.CoolingUsefulKwh-sc.DeliveredKwh)>1e-8||Math.Abs(ta.CoolingCondensateKg-sc.MoistCoil!.CondensateKg)>1e-8||(sa.CalendarOff||sa.PhysicalNightPurge)&&(sh.DeliveredKwh!=0||sc.DeliveredKwh!=0))throw new Exception("accepted air/coil mismatch");
       branchesFile.WriteLine(FormattableString.Invariant($"{h},{b},{(sa.CalendarOff?1:0)},{(sa.PhysicalNightPurge?1:0)},{sh.DeliveredKwh:R},{sc.DeliveredKwh:R},{sc.GeneratorKwh:R},{sc.Distribution?.PumpElectricKwh??0:R},{sc.MoistCoil!.CondensateKg:R}"));}
      var ent=ar.MoistAirByAhu.Values.Select(b=>Math.Abs(b.EnergyResidualKwh)).DefaultIfEmpty().Max();maxE=Math.Max(maxE,ent);maxM=Math.Max(maxM,ar.MaximumHumidityResidualKg);maxCo=Math.Max(maxCo,ar.MaximumCo2ResidualKg);maxMatrix=Math.Max(maxMatrix,Math.Abs(mr.HourEnergyBalanceResidualJoules));
      file.WriteLine(FormattableString.Invariant($"{h},{YearHour(h)},{room:R},{ah:R},{dh:R},{hr.CarrierInputKwh:R},{cs.Sum(x=>x.DeliveredKwh):R},{cr.GeneratorCoolingKwh:R},{cr.CompressorElectricityKwh:R},{cs.Sum(x=>x.Distribution?.PumpElectricKwh??0):R},{ar.FanElectricKwh:R},1.4,{coldRating:R},{ent:R},{ar.MaximumHumidityResidualKg:R},{ar.MaximumCo2ResidualKg:R},{mr.HourEnergyBalanceResidualJoules:R},{fcSensible:R},{fcGenerator:R},{fcFan:R},{fcCondensate:R}"));
    }
    Check(maxHeat<1e-8&&maxCool<1e-8&&maxE<1e-7&&maxM<1e-8&&maxCo<1e-8&&maxMatrix<1e-5,"annual independent receipt balance and physical residuals");
    Check(joint>0&&heatHours>0&&coldHours>0,"active room/AHU/DHW and cooling calendars");
    Check(eligibleHours==night,"independent causal night authority for every hour");
    if(!combined||nightFcOff)Check(night>0,"positive night ventilation in appropriate operating scenario");
    else Check(night>0||blockedByTemperature>0,"night availability evaluated under continuous FC cooling");
    Console.WriteLine($"NIGHT: eligible={eligibleHours}, blocked by temperature={blockedByTemperature}, nightFCOff={nightFcOff}");
    if(combined){Check(jointCooling>0&&fcHours>0,"simultaneous actual AHU and fan coil cooling");Check(fcOnlyHours>0,"FC-only operating hours within shared topology");Check(ahuOnlyHours>0,"AHU-only operating hours within shared topology");Console.WriteLine($"COMBINED: FC hours={fcHours}, joint={jointCooling}, FC-only={fcOnlyHours}, AHU-only={ahuOnlyHours}");}
    File.WriteAllText(Path.Combine(args[1],"native-commit-digests.json"),JsonSerializer.Serialize(new{PlantHours=ledger.AcceptedHours,PlantReceipts=ledger.AcceptedDeviceHourReceipts,PlantStamp=ledger.LastCommitStamp,FanReceipts=crossCount,FanStamp=ct.GetProperty("CrossServiceAuditStamp")!.GetValue(coordinator)},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"NATIVE WP21 PASS: hours={count}, plant receipts={ledger.AcceptedDeviceHourReceipts}, fan receipts={crossCount}, joint={joint}, heat={heatHours}, cold={coldHours}, night={night}; residuals {maxHeat:R} {maxCool:R} {maxE:R} {maxM:R} {maxCo:R} {maxMatrix:R}");
    Console.WriteLine($"PASS {checks}/{checks}");return;
}

static EawConstructionAssignment BuildConstruction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=Performance(0.5,source);
    var external=new EawAssignedOpaqueConstruction(EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new EawAssignedOpaqueConstruction(EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,EawLayerAuthoringDirection.ExteriorToInterior,EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,
        1.2,null,null,1.1,1.3,.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,
        source,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
    var win=new EawAssignedWindowConstruction(EawConstructionRole.Window,"WIN",fperf,
        .55,.70,.80,"Outdoors",source);
    var ov=new EawWindowEnvelopeOverride("O1",ActivatedSolarEnergyTransmittance:.12,
        SolarProtectionType:"EXTERNAL",SolarProtectionHourlyControl:"ISO_REFERENCE_IRRADIANCE")
        {ActivatedDaylightTransmittance=.10};
    return ConstructionAssignmentMaterializer.Create(model,new[]{external,inter},win);
}

static EpbConstructionThermalPerformance Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset BuildFullYearClimate(EpbSourceReference source,bool warm=false)
{
    var fixedFixture=Environment.GetEnvironmentVariable("REF18E_HF4_HF2_FIXED_EPW") == "1";
    var path=Path.Combine(Path.GetTempPath(),fixedFixture?(warm?"REF18E_HF4_HF2_SYNTHETIC_WARM.epw":"REF18E_HF4_HF2_SYNTHETIC_MILD.epw"):"HF2DB-"+Guid.NewGuid().ToString("N")+".epw");
    var rows=new List<string>{"LOCATION,HF2DB,AT,AT,SYNTHETIC,0,47,15,0,350","DESIGN CONDITIONS,0","TYPICAL/EXTREME PERIODS,0","GROUND TEMPERATURES,0","HOLIDAYS/DAYLIGHT SAVINGS,No,0,0,0","COMMENTS 1,synthetic","COMMENTS 2,source adapter fixture","DATA PERIODS,1,1,Data,Wednesday,1/1,12/31"};
    var start=new DateTime(2025,1,1);
    for(int h=0;h<8760;h++){
        var t=start.AddHours(h);var temp=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI)+3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        if(warm)temp+=14*Math.Max(0,Math.Sin((t.DayOfYear-80)/365d*2*Math.PI));
        var p=98000+200*Math.Sin(h/24d);var fields=new string[35];Array.Fill(fields,"0");
        fields[0]="2025";fields[1]=t.Month.ToString();fields[2]=t.Day.ToString();fields[3]=(t.Hour+1).ToString();fields[4]="60";fields[5]="fixture";fields[6]=temp.ToString("R",System.Globalization.CultureInfo.InvariantCulture);fields[7]="0";fields[8]="65";fields[9]=p.ToString("R",System.Globalization.CultureInfo.InvariantCulture);fields[21]="2";rows.Add(string.Join(",",fields));
    }
    using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var writer=new StreamWriter(stream))foreach(var row in rows)writer.WriteLine(row);
    try{return new IVANCALC.Epb.Iso52010.Iso52010EpwProvider().Load(path);}finally{File.Delete(path);}
}
