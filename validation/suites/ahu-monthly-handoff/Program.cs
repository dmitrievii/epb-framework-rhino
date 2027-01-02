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
using IVANCALC.Eaw.Core.TechnicalSystems;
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
    var cavData=projected.Rlt.Single(r=>r.Data!.PhysicalAhuOwnerId=="CAV").Data!;
    var cavVent=projected.Ventilation.First(v=>v.CoreVentilation!.ZoneIds.Any(z=>z.Value=="Z1")).CoreVentilation!;
    var nativeDefinition=new H5057RltDefinition(cavVent.Id,cavData.SystemKind,cavData.Conditioning,"RC2HF3 binding probe");
    Check(ResidentialFanBinding.Apply(cavData,cavVent,nativeDefinition).SharedFanOwner is {OwnerKey:"RLT:AHU:CAV",CommonCavCalendar:null},"missing normative calendar stays absent; no physical fallback");
    // Explicit test-only source, derived from HF2 normative office duration receipts. The overlap is deliberately declared, not inferred.
    var officeHours=new double[]{322,280,322,308,322,308,322,322,308,322,308,322};
    var normative=new H5057CommonCavCalendar("VALIDATION_ONLY:RC2HF3:DECLARED_NORMATIVE_OVERLAP",byAhu["CAV"].Select(z=>new H5057CavBranchCalendar(z,officeHours.Select(h=>(IReadOnlyList<H5057CavOperatingInterval>)new[]{new H5057CavOperatingInterval(0,h)}).ToArray())).ToArray());
    var normativePassport=authored with{Air=activeAir.Select(a=>a.AhuId=="CAV"?a with{NormativeCavCalendar=normative}:a).ToArray()};
    ProfileBoundaries.ValidateAuthoring(normativePassport,ids,frozen,[]);
    var normativeSaved=ProfileBoundaries.Save(normativePassport);
    Check(normativeSaved==ProfileBoundaries.Save(ProfileBoundaries.Parse(normativeSaved)!),"independent normative declaration survives existing passport persistence");
    var heater=new H5057AirHeatingDefinition(H5057AirHeatingTopology.CentralOutdoorAirIndirect, H5057AirDistributionLossKind.InsideConditionedZone, 1,.95,SourceInputsClosed:true,SourceNote:"VALIDATION_ONLY:HF10:explicit inside-zone duct and transfer classification");
    var typedPassport=normativePassport with{Air=normativePassport.Air!.Select(a=>a with{NormativeAirHeating=heater}).ToArray()};
    ProfileBoundaries.ValidateAuthoring(typedPassport,ids,frozen,[]);
    var typedSaved=ProfileBoundaries.Save(typedPassport);
    Check(typedSaved==ProfileBoundaries.Save(ProfileBoundaries.Parse(typedSaved)!),"typed native heating survives passport persistence");
    var typedProjection=AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys with{PhysicalProfileSources=typedPassport},volumes);
    Check(typedProjection.Rlt.All(r=>r.Data!.AirHeating==heater&&!r.Data.SourceInputsClosed),"typed indirect heater bound to both physical owners without asserting whole normative closure");
    Hold(()=>AhuNormativeProjection.ValidateGroupedNormativeHeater(typedPassport.Air![0] with{NormativeAirHeating=heater with{Topology=H5057AirHeatingTopology.CentralOutdoorAirDirect}}),"direct electric declaration rejected on water coil");
    Hold(()=>AhuNormativeProjection.ValidateGroupedNormativeHeater(typedPassport.Air![0] with{NormativeAirHeating=heater with{DistributionLossKind=H5057AirDistributionLossKind.OutsideConditionedExactSurface,ExternalDuctSurfaceAreaSquareMetres=10}}),"duplicated external common duct area not admitted");
    var projectedNormative=AhuNormativeProjection.MaterializeOrdinaryOwners(baseSys with{PhysicalProfileSources=normativePassport},volumes);
    var cdNormative=projectedNormative.Rlt.Single(r=>r.Data!.PhysicalAhuOwnerId=="CAV").Data!;
    Check(cc.SameSource(cdNormative.CommonCavCalendar)&&normative.SameSource(cdNormative.NormativeCavCalendar),"physical and normative calendars stay independently bound");
    var nativeNormative=ResidentialFanBinding.Apply(cdNormative,cavVent,nativeDefinition);
    Check(nativeNormative.SharedFanOwner!.OwnerKey=="RLT:AHU:CAV"&&normative.SameSource(nativeNormative.SharedFanOwner.CommonCavCalendar),"native H5057 receives only declared normative calendar");
    Check(Enumerable.Range(0,12).All(m=>Math.Abs(normative.ResolveMonth(m,DateTime.DaysInMonth(2001,m+1),byAhu["CAV"].ToDictionary(z=>z,z=>officeHours[m]))-officeHours[m])<1e-8),"declared normative union 12/12 months");
    Check(C.Compile(cdNormative.CommonCavCalendar!,byAhu["CAV"],annual).SelectMany(x=>x).SequenceEqual(cm.SelectMany(x=>x)),"all 17520 physical branch-hour commands unchanged");
    Hold(()=>ResidentialFanBinding.Apply(cavData with{NormativeCavCalendar=cc},cavVent,nativeDefinition),"physical source cannot be relabelled normative");
    Hold(()=>ProfileBoundaries.ValidateAuthoring(authored with{Air=activeAir.Select(a=>a.AhuId=="VAV"?a with{NormativeCavCalendar=normative}:a).ToArray()},ids,frozen,[]),"CAV normative source on VAV rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(projectedNormative with{Rlt=projectedNormative.Rlt.Select(r=>r.Data!.PhysicalAhuOwnerId=="CAV"?r with{Data=r.Data with{PhysicalAhuOwnerId="OTHER"}}:r).ToArray()}),"forged physical AHU identity rejected");
    Hold(()=>AhuNormativeProjection.BindOrdinaryOwners(projectedNormative with{Rlt=projectedNormative.Rlt.Select(r=>r.Data!.PhysicalAhuOwnerId=="CAV"?r with{Data=r.Data with{NormativeCavCalendar=null}}:r).ToArray()}),"missing declared normative calendar rejected");
    var legacyCalendar=ResidentialFanBinding.Apply(cavData with{PhysicalAhuOwnerId=null,PresetId="legacy",NormativeCavCalendar=null},cavVent,nativeDefinition);
    Check(cc.SameSource(legacyCalendar.SharedFanOwner!.CommonCavCalendar),"legacy non-grouped CAV binding unchanged");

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
        Edit("SetNativeAhuInventory",string.Join(";",networks.Select(n=>n.AhuId+"|"+n.EquipmentSource+"|"+string.Join(",",byAhu[n.AhuId])+"|1.2|.000279|.68|500|300|.7|.65|.8|1|false|SOURCE_VERIFIED|1000|800|1|-3|SOURCE_VERIFIED|"+source+"|true")));
        Edit("SetNativeNetworkInventory",JsonSerializer.Serialize(networks));
        Edit("SetNativeCo2ZoneInventory",string.Join(";",ids.Select(z=>z+"|150|1.2|600|"+source)));
        var physical=reloaded with{Air=activeAir.Select(a=>a with{ActiveSections=a.ActiveSections! with{Heating=a.ActiveSections!.Heating with{GeneratorId=hId},Cooling=a.ActiveSections!.Cooling with{GeneratorId=cId}}}).ToArray()};
        if(args.Contains("--normative-cav"))physical=physical with{Air=physical.Air!.Select(a=>a.AhuId=="CAV"?a with{NormativeCavCalendar=normative}:a).ToArray()};
        if(args.Contains("--hf10-dry"))physical=physical with{Air=physical.Air!.Select(a=>a with{NormativeAirHeating=heater}).ToArray()};
        Edit("SetProfileSources",ProfileBoundaries.Save(physical));var gp=Solve("group");
        Check(!gp.IsPlaceholder,"ordinary Zone Manager group plan ready");
        Check((bool)Edit("CanEditEquipmentProperty","Generation","HeatingGeneratorNominal")!,"shared generator rating property editable");
        Edit("EditEquipmentProperty","Generation","HeatingGeneratorNominal",1.4d);gp=Solve("group-nameplate");
        foreach(var z in ids){Check((bool)Edit("CanEditEquipmentProperty","Generation","HeatingAllocation:"+z)!,"shared heating weight editable "+z);Edit("EditEquipmentProperty","Generation","HeatingAllocation:"+z,1d);gp=Solve("group-weight-"+z);}
        Check(!gp.IsPlaceholder,"rated ordinary group plan ready");
        Check(gp.Systems!.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().RatedThermalPowerKilowatts==1.4,"declared shared generator nameplate frozen");
        Check(gp.Systems.HourlySourceCouplingLinks.Single().AllocationWeights.Values.All(w=>Math.Abs(w-1d/3)<1e-12),"dispatch weights normalized");
        if(args.Contains("--independent-graph-probe"))
        {
            var before=checks;
            var graphOriginal=gp.Systems!;var hrow=graphOriginal.Heating.Single();var hd=hrow.Data!;var hp=hd.ResolvedGenerationPlant!;var hg=hp.Generators.Single();
            // Explicit test-only plant declarations. No automatic subdivision of a nameplate in production.
            var heats=byAhu.Select(kv=>{var zid=kv.Value.Select(z=>new ZoneId(z)).ToArray();var id="TEST-HEAT:"+kv.Key;var g=hg with{Id=id,RatedThermalPowerKilowatts=kv.Key=="CAV"?1.4:.9,ServesDhw=false};return hrow with{Data=hd with{ZoneIds=zid,CoreDefinitions=hd.CoreDefinitions.Where(d=>zid.Contains(d.ZoneId)).ToArray(),ResolvedGenerationPlant=hp with{Generators=new[]{g},Control=hp.Control with{PrimaryGeneratorId=id}}}};}).ToArray();
            var colds=byAhu.Select(kv=>{var zid=kv.Value.Select(z=>new ZoneId(z)).ToArray();var id="TEST-COLD:"+kv.Key;var kw=kv.Key=="CAV"?1.2:.8;var m=coldData.Generator.Machine with{Id=id,NominalCoolingCapacityKilowatts=kw};return new EawCoolingSystem("test declared plant",id,false){Data=coldData with{ZoneIds=zid,Generator=coldData.Generator with{Machine=m,RatedCapacityKilowatts=kw},CoreDefinition=coldData.CoreDefinition with{ZoneIds=zid,SourceId=id,NominalCoolingCapacityKilowatts=kw,GeneratorMachines=new[]{m}}}};}).ToArray();
            var ap=graphOriginal.PhysicalProfileSources!;
            EawBuildingSystems Case(bool independentHeat,bool independentCold)
            {
                var pass=ap with{Air=ap.Air!.Select(a=>a with{ActiveSections=a.ActiveSections! with{Heating=a.ActiveSections!.Heating with{GeneratorId=independentHeat?"TEST-HEAT:"+a.AhuId:hg.Id},Cooling=a.ActiveSections!.Cooling with{GeneratorId=independentCold?"TEST-COLD:"+a.AhuId:a.ActiveSections!.Cooling.GeneratorId}}}).ToArray()};
                return graphOriginal with{PhysicalProfileSources=pass,Heating=independentHeat?heats:graphOriginal.Heating,Cooling=independentCold?colds:graphOriginal.Cooling,PhysicalFanCoils=independentCold?null:graphOriginal.PhysicalFanCoils};
            }
            foreach(var (ih,ic) in new[]{(true,false),(false,true),(true,true)})
            {
                var candidate=Case(ih,ic);var graphSources=Roster.ValidateAuthoringResolved(candidate,ids)!;
                Check(graphSources.Heating.Count==(ih?2:1)&&graphSources.Cooling.Count==(ic?2:1),"exact owner roster "+ih+"/"+ic);
                Check(AhuNormativeProjection.BindOrdinaryOwners(candidate).Count==2,"owner materialization independent of common source pair");
                var seed=CanonicalSystemAuthoringRuntime.Resolve(building,candidate);
                var graphResult=CanonicalGroupGraph.Resolve(gp with{CanonicalTechnicalSystems=seed},candidate);
                Check(graphResult.Topology.IsTopologicallyResolved&&graphResult.CanonicalModel.GeneratorUnits.Count==(ih?2:1)+(ic?2:1),"canonical graph has one node per declared physical source");
                Check(graphResult.Topology.Paths.Where(p=>p.Service==EawTechnicalService.AirHeating||p.Service==EawTechnicalService.AirCooling).All(p=>{var a=graphSources.Branches.Single(b=>b.ZoneIds.Contains(p.ZoneId.Value));return p.IsComplete&&p.GeneratorUnitIds.SequenceEqual(new[]{p.Service==EawTechnicalService.AirHeating?a.Heating.GeneratorId:a.Cooling.GeneratorId});}),"every air path connects to its explicit source");
                Check(graphResult.Topology.Paths.Where(p=>p.Service==EawTechnicalService.SpaceHeating).All(p=>p.GeneratorUnitIds.SequenceEqual(new[]{graphSources.Heating.Single(h=>h.Value.ZoneIds.Contains(p.ZoneId)).Key})),"room heating ownership independent of air path");
                Hold(()=>Roster.ValidateResolved(candidate,ids),"paired execution remains held for independent source groups");
                Hold(()=>Roster.RequireExecutionReady(candidate.PhysicalProfileSources),"monthly admission not fabricated");
            }
            var both=Case(true,true);
            Hold(()=>Roster.ValidateAuthoringResolved(both with{Heating=both.Heating.Take(1).ToArray()},ids),"missing independent heating source rejected");
            Hold(()=>Roster.ValidateAuthoringResolved(both with{Cooling=both.Cooling.Take(1).ToArray()},ids),"missing independent cooling source rejected");
            Hold(()=>Roster.ValidateAuthoringResolved(both with{Cooling=both.Cooling.Append(both.Cooling[0]).ToArray()},ids),"duplicate cooling owner rejected");
            var badHeat=both.Heating[0];Hold(()=>Roster.ValidateAuthoringResolved(both with{Heating=new[]{badHeat with{Data=badHeat.Data! with{ZoneIds=zoneIds}},both.Heating[1]}},ids),"overlapping room owner rejected");
            Console.WriteLine($"INDEPENDENT GRAPH PASS {checks-before}/{checks-before}");return;
        }
        bool withDhw=args.Contains("--dhw");
        if(withDhw){
            // Switch the existing shared building source, not a second generator.
            Edit("SetSystemService","Heating","DISTRICT_HEATING");Edit("SetHeatingNumeric","HeatingGeneratorEfficiency",1d);Edit("SetDefaultDhw","SAME_AS_HEATING");
            Edit("SetDhw","10;45;0.998;0.001163;"+string.Join(",",Enumerable.Range(0,24).Select(h=>h==8||h==18?6:0)));
            gp=Solve("group-dhw");
            Check(!gp.IsPlaceholder,"public group DHW plan ready");
            Check(gp.Systems!.PhysicalAhuDhwConnections is {} group && group.ZoneIds.ToHashSet().SetEquals(ids)&&group.GeneratorId==gp.Systems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().Id,"one shared district and potable owner");
        }
        if(args.Contains("--hf10-authoring")){
            Check(withDhw,"authoring evidence fixture requires direct district DHW");
            // Deliberately explicit synthetic no-pipe project declarations through the existing editors.
            foreach(var key in new[]{"HeatingDistributionLength","HeatingRiserLength","HeatingBranchLength"})Edit("SetHeatingCircuitNumeric",key,0d);
            foreach(var key in new[]{"DhwDistributionLength","DhwRiserLength","DhwBranchLength","DhwCirculationDistributionLength","DhwCirculationRiserLength"})Edit("SetDhwDimension",key,0d);
            gp=Solve("hf10-explicit-lengths");
            Check(!gp.IsPlaceholder,"ordinary Zone Manager explicit geometry declaration");
            var authoredNative=En15316Part4NativeH5056Runtime.Bind(gp.Systems,gp.Systems!.ZoneManagerFinalDefinitions!.HeatingDhw).Definitions;
            Check(authoredNative.All(d=>d.HeatingDistributionAuthoring is {DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0,SharedTwoPipeDistribution:false}),"existing heating pipe editors populate native rows");
            Check(authoredNative.All(d=>d.DhwTopology?.LossInput is {DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0,CirculationDistributionLengthMetres:0,CirculationRiserLengthMetres:0}),"existing DHW pipe editors populate native rows");
            var graph=gp.CanonicalTechnicalSystems!.CanonicalModel;
            var direct=H5056CanonicalNwgCommonServices.ResolveDirectDhw(graph,authoredNative[0].NativeGeneratorIdentity!.GeneratorId);
            var evidence=new H5056CanonicalNwgNetwork.AuthoredEvidence(ids.Select(z=>new H5056CanonicalNwgNetwork.LocalEvidence(new ZoneId(z),direct.Id,"VALIDATION_ONLY:HF10:explicit no local pump:"+z,null,null,0,new double[12])).ToArray(),Array.Empty<H5056SharedNwgSecondarySettlement.CommonHeatingPump>(),"VALIDATION_ONLY:HF10:explicit normative timebase","HF10-DECLARED-EXCHANGER-AUX");
            physical=physical with{NormativeNetworkEvidence=evidence};
            var savedEvidence=ProfileBoundaries.Save(physical);Check(savedEvidence==ProfileBoundaries.Save(ProfileBoundaries.Parse(savedEvidence)!),"declared network evidence survives ordinary passport persistence");
            Edit("SetProfileSources",savedEvidence);gp=Solve("hf10-network-bound");
            Check(!gp.IsPlaceholder&&gp.CanonicalH505xNumericalAdapter?.GroupedNwgNetworkEvidence is not null,"actual Zone Manager publishes authored evidence on the frozen canonical adapter");
            var networkBound=gp.CanonicalH505xNumericalAdapter!.GroupedNwgNetworkEvidence!;
            var networkNative=En15316Part4NativeH5056Runtime.Bind(gp.Systems,gp.Systems!.ZoneManagerFinalDefinitions!.HeatingDhw).Definitions;
            var findings=H5056CanonicalNwgNetwork.InspectExecution(gp.CanonicalTechnicalSystems!.CanonicalModel,networkNative,networkBound);
            Check(findings.Count==2&&findings.All(f=>f.Code=="EAW-HF8-SHARED-CIRCUIT"),"actual managed plan retains only two AHU service-boundary holds");
            File.WriteAllText(Path.Combine(args[1],"hf10-manager-evidence.json"),JsonSerializer.Serialize(new{Evidence=networkBound,Findings=findings,Native=networkNative,Source="SYNTHETIC EXPLICIT PROJECT AUTHORING"},new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}}));
        }
        var chunk=new GH_Chunk();AhuSharedHeating.WriteDeclaration(chunk,0,1.4,ids.ToDictionary(z=>z,z=>1d));var persisted=AhuSharedHeating.ReadDeclaration(chunk,0);
        Check(persisted.Item1==1.4&&persisted.Item2.Count==3&&persisted.Item2.Values.All(w=>w==1),"shared heating declaration persistence helper");
        var groupSaved=ProfileBoundaries.Save(gp.Systems.PhysicalProfileSources!);Check(groupSaved==ProfileBoundaries.Save(ProfileBoundaries.Parse(groupSaved)!),"physical passport roundtrip");
        Check(gp.Systems!.Rlt.Count==2&&gp.Systems.Ventilation.Count==3,"ordinary Zone Manager component projects physical group owners");
        Check(AhuNormativeProjection.BindOrdinaryOwners(gp.Systems).Count==2,"ordinary Zone Manager group owner binding exact");
        if(args.Contains("--graph-probe")) {
            var canonical=gp.CanonicalTechnicalSystems??throw new InvalidOperationException("Missing canonical Zone Manager graph");
            var graph=canonical.CanonicalModel;
            Check(graph.GeneratorUnits.Count==2,"one heating and one cooling generator in actual manager plan");
            Check(canonical.Topology.IsTopologicallyResolved,"all conditioned paths structurally resolved");
            Check(graph.GeneratorUnits.Select(g=>g.Id).ToHashSet().SetEquals(new[]{gp.Systems!.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().Id, gp.Systems.Cooling.Single().Data!.Generator.Machine.Id}),"exact actual generator IDs");
            Check(graph.GeneratorUnits.All(g=>g.Capabilities.Count==1),"one rating per generator");
            Check(graph.Circuits.Count(c=>c.TechnologyId=="AHU.WATER_TO_AIR_COIL")==4,"four real AHU section IDs");
            Check(graph.Circuits.Count(c=>c.TechnologyId=="DHW.DIRECT_SERVICE_BOUNDARY")== (gp.Systems.PhysicalAhuDhwConnections is null?0:1),"single direct DHW boundary only when installed");
            Check(canonical.Topology.Paths.All(p=>p.GeneratorUnitIds.Count==1),"every conditioned path has one generator");
            Check(gp.BuildingOwnershipView is {HasOwnershipConflicts:false}&&gp.BuildingOwnershipView.BuildingEquipment.Count(e=>e.Kind=="Generator")==2,"actual building ownership has two generators");
            Check(gp.CanonicalH505xNumericalAdapter is {IsCalculationReady:true},"actual existing H505x adapter accepts rebuilt graph binding");
            Check(gp.PhysicalSystemEditor!.Generators.Count==2,"actual editor sees two actual generators");
            Check(gp.PhysicalSystemLibrary!.Equipment.Count(e=>e.Role=="Generator")==2,"actual physical library sees two generators");
            Check(canonical.ZoneServices.Where(o=>o.AuthoringService=="Heating").All(o=>o.GeneratorUnitIds.Count==1&&o.GeneratorUnitIds[0]==gp.Systems.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single().Id),"all heating service ownership has one shared generator");
            var nodes=graph.Emissions.Select(e=>e.Id).Concat(graph.Circuits.Select(c=>c.Id)).Concat(graph.GeneratorUnits.Select(g=>g.Id)).Concat(graph.Plants.Select(p=>p.Id)).ToHashSet();
            Check(gp.CanonicalH505xNumericalAdapter.Capabilities.All(c=>c.CanonicalNodeIds.All(nodes.Contains)),"no stale canonical adapter IDs");
            Check(gp.H505xCompleteAuthoring!.CanonicalBindings.All(b=>nodes.Contains(b.CanonicalNodeId)),"no stale authoring binding IDs");
            Check(gp.PhysicalSystemEditor.Connections.All(c=>nodes.Contains(c.FromNodeId)&&nodes.Contains(c.ToNodeId)),"no stale editor connections");
            File.WriteAllText(Path.Combine(args[1],"authoring-views.json"),JsonSerializer.Serialize(new{R7HBuildingOwnership = gp.BuildingOwnershipView,gp.PhysicalSystemEditor,gp.PhysicalSystemLibrary,gp.CanonicalH505xNumericalAdapter.Capabilities,gp.H505xCompleteAuthoring.CanonicalBindings},new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}}));
            File.WriteAllText(Path.Combine(args[1],"canonical-graph.json"),JsonSerializer.Serialize(new{canonical.CanonicalModel,canonical.Topology,canonical.ZoneServices,canonical.Findings,NativeGenerators=gp.Systems.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators).Select(g=>new{g.Id,g.Kind,g.Carrier,g.ServesDhw,g.RatedThermalPowerKilowatts})},new JsonSerializerOptions{WriteIndented=true,Converters={new System.Text.Json.Serialization.JsonStringEnumConverter()}}));
            Console.WriteLine("GRAPH PROBE: "+canonical.CanonicalModel.Circuits.Count+" circuits; "+canonical.CanonicalModel.GeneratorUnits.Count+" generators; resolved="+canonical.Topology.IsCalculationReady);
            return;
        }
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
        Check(publicModel!.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph is not null,"ordinary EPB Model transports frozen grouped canonical graph");
        Check(EawFingerprint.Of(publicModel.CanonicalH505xNumericalAdapter!.GroupedCanonicalGraph)==EawFingerprint.Of(gp.CanonicalTechnicalSystems!.CanonicalModel),"public graph equals actual Zone Manager graph");
        if(args.Contains("--hf10-authoring")){
            Check(publicModel.CanonicalH505xNumericalAdapter?.GroupedNwgNetworkEvidence is {} e&&EawFingerprint.Of(e)==EawFingerprint.Of(gp.CanonicalH505xNumericalAdapter!.GroupedNwgNetworkEvidence),"ordinary EPB Model carries exact authored network evidence");
            Console.WriteLine("HF10 MANAGER EVIDENCE COMPLETE");if(!args.Contains("--hf10-authoring-run"))return;
        }
        if(args.Contains("--hf12-native-only")) {
            var diag=new List<EawDiagnosticEntry>();
            var atModel=(EawModel)typeof(HourlyAtMonthlyBridgeRuntime).GetMethod("BuildAtSystemsModel",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object?[]{publicModel,publicModel.ResolvedEpbModel!,diag,HourlyAtMonthlyBridgeRuntime.ProfileId,null})!;
            var req=(IVANCALC.Eaw.Orchestration.EawCalculationRequest)typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object[]{atModel})!;
            var orchestrator=new IVANCALC.Eaw.Orchestration.At2025EawCalculationOrchestrator();
            var hf12Run=orchestrator.CalculateMonthlyBasis(req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null});
            var options=new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}};
            // The frozen receipt uses LF bytes on every platform.
            File.WriteAllText(Path.Combine(args[1],"native-reference-mixed.json"),JsonSerializer.Serialize(new{hf12Run.GroupedRltDiagnostic,hf12Run.Diagnostics,Exception=hf12Run.Exception?.Message,Final=hf12Run.H5050FinalEnergy,HasGenerator=hf12Run.GroupedNwgSettlement is not null},options).ReplaceLineEndings("\n"));
            var startOwnerChecks=checks;
            var handoff=hf12Run.AhuMonthlyHandoff??throw new InvalidOperationException("Missing owner handoff: "+hf12Run.Exception?.Message+"; "+string.Join(";",hf12Run.Diagnostics.Select(d=>d.Message)));
            var rlt=hf12Run.H5057Rlt!;
            var exactRequest=req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null};
            var ownerReceipt=hf12Run.GroupedRltDiagnostic!;
            Check(handoff.Owners.Select(o=>o.AhuId).SequenceEqual(new[]{"CAV","VAV"}),"owner roster from actual calculated mixed RLT");
            Check(handoff.Owners.Sum(o=>o.Branches.Count)==3,"one branch per actual zone");
            Check(!handoff.SourceClosed&&!handoff.StatutoryAdmission&&hf12Run.H5050FinalEnergy is null,"no source promotion or H5050 posting");
            var cavOwner=handoff.Owners.Single(o=>o.AhuId=="CAV");var vavOwner=handoff.Owners.Single(o=>o.AhuId=="VAV");
            var oldCav=ownerReceipt.Coils.Single(c=>c.AhuId=="CAV");
            Check(cavOwner.HeatingGeneratorId==oldCav.GeneratorId&&cavOwner.CoolingGeneratorId is not null,"actual physical heat and cooling source identity");
            Check(cavOwner.Branches.All(b=>b.AirHeating is {SourceClosed:false}&&b.HeatingFan is not null&&b.CoolingFan is not null&&b.UsefulCooling is not null),"actual H5056 Eq188 and H5057 vectors retained");
            Check(Enumerable.Range(0,12).All(m=>Math.Abs(cavOwner.Branches.Sum(b=>b.HeatingFan![m]+b.CoolingFan![m])-oldCav.CommonFan!.Months[m].SupplyKwh-oldCav.CommonFan.Months[m].ExtractKwh)<1e-8),"monthly fan energy conserved once per physical owner");
            Check(Enumerable.Range(0,12).All(m=>Math.Abs(cavOwner.Branches.Sum(b=>b.UsefulCooling![m])-oldCav.CommonTreatment!.Months[m].CoolingKwh)<1e-8),"monthly cooling treatment conserved");
            Check(Enumerable.Range(0,12).All(m=>Math.Abs(cavOwner.Branches.Sum(b=>b.UsefulHeating![m])-oldCav.CommonTreatment!.Months[m].HeatingKwh)<1e-8),"monthly heating treatment conserved");
            Check(cavOwner.Branches.All(b=>b.AirHeating==oldCav.IndirectHeatingCandidates.Single(c=>c.VentilationId==b.VentilationId).Candidate),"existing mixed receipt reuses one H5056 calculation per branch");
            Check(vavOwner.Branches.All(b=>b.AirHeating is null&&b.HeatingFan is null&&b.UsefulCooling is null&&!b.SourceClosed),"open independent VAV is unavailable rather than a false zero");
            IVANCALC.Eaw.Orchestration.H5057OwnerMonthlyHandoff.Receipt Bind(IVANCALC.Eaw.Orchestration.EawCalculationRequest rr,H5057RltResult zr)=>IVANCALC.Eaw.Orchestration.H5057OwnerMonthlyHandoff.Calculate(rr,zr);
            Check(JsonSerializer.Serialize(Bind(exactRequest,rlt),options)==JsonSerializer.Serialize(handoff,options),"deterministic handoff from actual result");
            Check(JsonSerializer.Serialize(Bind(exactRequest,rlt with{Zones=rlt.Zones.Reverse().ToArray()}),options)==JsonSerializer.Serialize(handoff,options),"reordered calculated branches do not change output");
            Hold(()=>Bind(exactRequest with{RltDefinitions=exactRequest.RltDefinitions.Skip(1).ToArray()},rlt),"missing definition refused");
            Hold(()=>Bind(exactRequest,rlt with{Zones=rlt.Zones.Append(rlt.Zones[0]).ToArray()}),"duplicate calculated branch refused");
            var badFan=rlt.SharedFanCandidates!.Single();var badMonths=badFan.Months.Select((m,i)=>i==0?m with{SupplyKwh=m.SupplyKwh+1}:m).ToArray();
            Hold(()=>Bind(exactRequest,rlt with{SharedFanCandidates=new[]{badFan with{Months=badMonths}}}),"nonconservative fan refused");
            var badTreatment=rlt.SharedTreatmentCandidates!.Single();
            Hold(()=>Bind(exactRequest,rlt with{SharedTreatmentCandidates=new[]{badTreatment with{Months=badTreatment.Months.Select((m,i)=>i==0?m with{HeatingKwh=m.HeatingKwh+1}:m).ToArray()}}}),"nonconservative treatment refused");
            var noCommon=Bind(exactRequest,rlt with{SharedFanCandidates=null,SharedTreatmentCandidates=null});
            Check(noCommon.Owners.Single(o=>o.AhuId=="CAV").Branches.All(b=>b.HeatingFan is null&&b.AirHeating is null&&!b.SourceClosed),"missing common receipt does not fabricate zero");
            // Topology-only rebind of the already calculated air-side vectors. No rerun or generator settlement is claimed.
            var ownerGraph=exactRequest.GroupedCanonicalGraph!;
            var coldId=vavOwner.CoolingGeneratorId!;var coldGen=ownerGraph.GeneratorUnits.Single(g=>g.Id==coldId);
            var sourcePort=coldGen.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Output).Id;
            var newColdId="TEST:INDEPENDENT:VAV:COLD";
            string NewPort(string p)=>newColdId+":"+p;
            var newCold=coldGen with{Id=newColdId,Ports=coldGen.Ports.Select(p=>p with{Id=NewPort(p.Id),OwnerId=newColdId}).ToArray(),Capabilities=coldGen.Capabilities.Select(c=>c with{OutputPortId=NewPort(c.OutputPortId)}).ToArray()};
            var coil=ownerGraph.Circuits.Single(c=>c.ScopeReferenceId=="VAV"&&c.Services.HasFlag(EawTechnicalService.AirCooling));
            var inputPort=coil.Ports.Single(p=>p.Direction==EawEnergyPortDirection.Input).Id;
            var coldPlant=ownerGraph.Plants.Single(p=>p.GeneratorUnitIds.Contains(coldId));
            var coldPolicy=ownerGraph.DispatchPolicies.Single(p=>p.Id==coldPlant.DispatchPolicyId);
            var newPolicy=coldPolicy with{Id=newColdId+":dispatch",GeneratorPriorities=coldPolicy.GeneratorPriorities.Select(p=>p with{GeneratorUnitId=newColdId}).ToArray()};
            var newPlant=coldPlant with{Id=newColdId+":plant",GeneratorUnitIds=new[]{newColdId},CircuitIds=new[]{coil.Id},DispatchPolicyId=newPolicy.Id};
            var splitGraph=ownerGraph with{GeneratorUnits=ownerGraph.GeneratorUnits.Append(newCold).ToArray(),Plants=ownerGraph.Plants.Select(p=>p.Id==coldPlant.Id?p with{CircuitIds=p.CircuitIds.Where(id=>id!=coil.Id).ToArray()}:p).Append(newPlant).ToArray(),DispatchPolicies=ownerGraph.DispatchPolicies.Append(newPolicy).ToArray(),Connections=ownerGraph.Connections.Select(c=>c.FromPortId==sourcePort&&c.ToPortId==inputPort?c with{FromPortId=NewPort(sourcePort)}:c).ToArray()};
            var splitReceipt=Bind(exactRequest with{GroupedCanonicalGraph=splitGraph},rlt);
            Check(splitReceipt.Owners.Single(o=>o.AhuId=="VAV").CoolingGeneratorId==newColdId&&splitReceipt.Owners.Single(o=>o.AhuId=="CAV").CoolingGeneratorId==cavOwner.CoolingGeneratorId,"independent cooling source bound from physical graph");
            Check(splitReceipt.Owners.Single(o=>o.AhuId=="CAV").Branches.SequenceEqual(cavOwner.Branches)||JsonSerializer.Serialize(splitReceipt.Owners.Single(o=>o.AhuId=="CAV").Branches,options)==JsonSerializer.Serialize(cavOwner.Branches,options),"air-side vectors unchanged by topology-only cold source edit");
            Check(!splitReceipt.StatutoryAdmission,"rebinding is not generator dispatch");
            File.WriteAllText(Path.Combine(args[1],"owner-handoff.json"),JsonSerializer.Serialize(handoff,options));
            Console.WriteLine($"OWNER HANDOFF PASS {checks-startOwnerChecks}/{checks-startOwnerChecks}");
            var coupled=hf12Run.GroupedRltDiagnostic?.CoupledVvs;
            Console.WriteLine("HF12 COUPLED STATE: "+coupled?.State+" STEPS="+coupled?.Iterations.Count);
            Check(coupled is not null&&hf12Run.Exception is null,"HF12 native mixed route produces an explicit coupled receipt");
            Check(!coupled!.StatutoryAdmission&&!coupled.SourceInputsClosed&&hf12Run.H5050FinalEnergy is null&&hf12Run.GroupedNwgSettlement is null,"HF12 coupled receipt never posts statutory energy");
            Check(hf12Run.GroupedRltDiagnostic!.Coils.Select(c=>c.CircuitId).SequenceEqual(new[]{"CAV:HeatingCoil","VAV:HeatingCoil"}),"HF12 retains actual mixed coil roster");
            var invalid=orchestrator.CalculateMonthlyBasis(req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null,GroupedNwgNetworkEvidence=req.GroupedNwgNetworkEvidence! with{Local=req.GroupedNwgNetworkEvidence!.Local.Take(2).ToArray()}});
            Check(invalid.GroupedRltDiagnostic is null&&invalid.H5050FinalEnergy is null,"HF12 missing distribution evidence rejected before coupling");
            var demandStageRequest=orchestrator.CalculateMonthlyBasis(req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null,StopAfterBuildingDemandStage=11});
            Check(demandStageRequest.MonthlyDemand is null&&demandStageRequest.GroupedRltDiagnostic is null,"external stage11 cannot use private mixed replay permission");
            var vd=req.RltDefinitions.Single(d=>d.SystemKind==H5057SystemKind.VariableVolumeProcess);
            var dry=vd with{HeatRecoveryKind=H5057HeatRecoveryKind.Heat,MoistureRecoveryFraction=null,HeatingSupplyTemperatureLimitCelsius=35,CoolingSupplyTemperatureLimitCelsius=24};
            var testInputs=Enumerable.Range(0,12).Select(m=>{
                var summer=m>=5&&m<=7;var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31}[m];
                return new H5057VvsMonthInput(days,20,summer?0:20,summer?20:0,14,12,104,summer?0:100,summer?50:0,10,5,20,26,35,24,1.05,300,summer?80:0,156,1200/0.7,800/0.7,.4,.4);
            }).ToArray();
            var testRows=testInputs.Select(H5057VvsMonthlyDiagnostic.Evaluate).ToArray();
            var testTreatment=testInputs.Select((x,m)=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(dry,m,x,testRows[m],m>=5&&m<=7?10:0,8,m>=5&&m<=7?24:5)).ToArray();
            File.WriteAllText(Path.Combine(args[1],"synthetic-dry-vvs-treatment.json"),JsonSerializer.Serialize(new{Definition=dry,Inputs=testInputs,Flow=testRows,Treatment=testTreatment,StatutoryAdmission=false},options));
            Console.WriteLine($"HF12 synthetic dry: heat={testTreatment.Sum(x=>x.Conditioning.HeatingEnergy):R} cool={testTreatment.Sum(x=>x.Conditioning.CoolingEnergy):R} steam={testTreatment.Sum(x=>x.Conditioning.SteamEnergy):R} cap={testRows.Count(x=>x.CapacityLimited)}");
            Check(testRows.All(x=>!x.CapacityLimited)&&testTreatment.All(x=>x.Conditioning.SteamEnergy==0)&&testTreatment.Sum(x=>x.Conditioning.HeatingEnergy)>0&&testTreatment.Sum(x=>x.Conditioning.CoolingEnergy)>0,"HF12 synthetic dry sensible-only VAV treatment 12 months");
            Check(testTreatment.Skip(5).Take(3).All(x=>x.HeatingCorrectionKwh==0),"HF12 no Eq104 heating correction outside heating periods");
            void RejectTreatment(Action a,string label){bool rejected=false;try{a();}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}Check(rejected,label);}
            RejectTreatment(()=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(vd with{HeatingSupplyTemperatureLimitCelsius=35,CoolingSupplyTemperatureLimitCelsius=24},0,testInputs[0],testRows[0],0,8,5),"HF12 actual unequal recovery cannot select fabricated catalog rows");
            RejectTreatment(()=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(dry,5,testInputs[5],testRows[5],9,8,24),"HF12 inconsistent night calendar and duty rejected");
            RejectTreatment(()=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(dry,5,testInputs[5],testRows[5] with{SupplyEnergy=testRows[5].SupplyEnergy+1},10,8,24),"HF12 forged fan receipt rejected");
            var cold=testInputs[5] with{ZoneInletCoolingTemperature=17};
            RejectTreatment(()=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(dry with{CoolingSupplyTemperatureLimitCelsius=17},5,cold,H5057VvsMonthlyDiagnostic.Evaluate(cold),10,8,24),"HF12 unsupported active cooling characteristic rejected rather than posting zero");
            if(args.Contains("--hf13-comparison")) {
                var nativeReq=req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null};
                var t=typeof(IVANCALC.Eaw.Orchestration.H5057MixedVvsCoupling);
                var compare=t.GetMethod("RunComparison",BindingFlags.NonPublic|BindingFlags.Static)!;
                var transfer=t.GetNestedType("TransferHypothesis",BindingFlags.NonPublic)!;
                var calendarType=t.GetNestedType("CalendarHypothesis",BindingFlags.NonPublic)!;
                var core=orchestrator.GetType().GetMethod("CalculateCore",BindingFlags.NonPublic|BindingFlags.Instance)!;
                Func<IVANCALC.Eaw.Orchestration.EawCalculationRequest,IVANCALC.Eaw.Orchestration.EawOrchestrationResult> hf13Replay=r=>(IVANCALC.Eaw.Orchestration.EawOrchestrationResult)core.Invoke(orchestrator,new object?[]{r,CancellationToken.None,null,false,true})!;
                foreach(var (a,b) in new[]{("PeriodWeighted","Strict"),("IndependentFullUsage","Strict"),("PeriodWeighted","Printed"),("PeriodWeighted","BoundedProse"),("IndependentFullUsage","Printed"),("IndependentFullUsage","BoundedProse"),("HygienicFullUsage","Strict"),("HygienicFullUsage","Printed"),("HygienicFullUsage","BoundedProse")}) {
                    var cr=(IVANCALC.Eaw.Orchestration.H5057MixedVvsCoupling.Receipt)compare.Invoke(null,new object[]{nativeReq,hf12Run,hf13Replay,CancellationToken.None,Enum.Parse(transfer,a),Enum.Parse(calendarType,b),80,1e-8})!;
                    File.WriteAllText(Path.Combine(args[1],$"comparison-{a}-{b}.json"),JsonSerializer.Serialize(new{Transfer=a,Calendar=b,Receipt=cr},options));
                    Console.WriteLine($"HF13 {a}/{b}: {cr.State} steps={cr.Iterations.Count} cap={cr.Iterations.LastOrDefault()?.Months.Count(x=>x.CapacityLimited)}");
                    Check(!cr.StatutoryAdmission&&!cr.SourceInputsClosed,"HF13 comparative result never posts "+a+"/"+b);
                }
                // Test independently supplied rows as an explicit synthetic contract, not actual Table-4 qualification.
                var explicitRows=H5057MonthlyProcessCharacteristicCatalog.GetYear(4).ToArray();
                var explicitUnequal=vd with{HeatingSupplyTemperatureLimitCelsius=35,CoolingSupplyTemperatureLimitCelsius=24,MonthlyProcessCharacteristics=explicitRows};
                var unequalTreatment=testInputs.Select((x,m)=>H5057VvsMonthlyDiagnostic.EvaluateMixedReferenceTreatment(explicitUnequal,m,x,testRows[m],m>=5&&m<=7?10:0,8,m>=5&&m<=7?24:5)).ToArray();
                Check(unequalTreatment.Length==12&&explicitUnequal.HeatRecoveryFraction==.73&&explicitUnequal.MoistureRecoveryFraction==.50,"HF13 explicit synthetic rows preserve separate declared recovery inputs");
                File.WriteAllText(Path.Combine(args[1],"synthetic-unequal-rows.json"),JsonSerializer.Serialize(new{Definition=explicitUnequal,RowsAreSyntheticForBindingOnly=true,Inputs=testInputs,Flow=testRows,Treatment=unequalTreatment,StatutoryAdmission=false},options));
            }
            if(args.Contains("--hf14-independent")) {
                var nativeReq=req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null};
                var profiles=new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
                var reference=IVANCALC.Eaw.Orchestration.H5050IndependentHeatingMonthDiagnostic.Calculate(hf12Run,profiles);
                File.WriteAllText(Path.Combine(args[1],"independent-period.json"),JsonSerializer.Serialize(new{Reference=reference,Actual=hf12Run.H5056HeatingPeriods,ActualDemand=hf12Run.MonthlyDemand!.Zones.Select(z=>new{Zone=z.ZoneId.Value,Heating=z.HeatingDemand.ToArray(),Cooling=z.CoolingDemand.ToArray()}),Outdoor=hf12Run.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray()},options));
                Check(reference.Zones.Count==3&&reference.Zones.All(z=>z.CalendarHeatingDays.Length==12),"HF14 independent H5050 state includes all three zones");
                foreach(var z in reference.Zones) Console.WriteLine($"HF14 reference {z.ZoneId}: demand={z.HeatingDemandKWh.Sum():R} days={z.CalendarHeatingDays.Sum():R} months={string.Join(",",z.CalendarHeatingDays.Select((d,m)=>d>0?(m+1).ToString():"-"))}");
                var t=typeof(IVANCALC.Eaw.Orchestration.H5057MixedVvsCoupling);
                var compare=t.GetMethod("RunIndependentPeriodComparison",BindingFlags.NonPublic|BindingFlags.Static)!;
                var transfer=t.GetNestedType("TransferHypothesis",BindingFlags.NonPublic)!;
                var calendarType=t.GetNestedType("CalendarHypothesis",BindingFlags.NonPublic)!;
                var core=orchestrator.GetType().GetMethod("CalculateCore",BindingFlags.NonPublic|BindingFlags.Instance)!;
                Func<IVANCALC.Eaw.Orchestration.EawCalculationRequest,IVANCALC.Eaw.Orchestration.EawOrchestrationResult> hf14Replay=r=>(IVANCALC.Eaw.Orchestration.EawOrchestrationResult)core.Invoke(orchestrator,new object?[]{r,CancellationToken.None,null,false,true})!;
                IVANCALC.Eaw.Orchestration.H5057MixedVvsCoupling.Receipt Run(string a,string b,IVANCALC.Eaw.Orchestration.H5050IndependentHeatingMonthDiagnostic.Receipt rr)=>(IVANCALC.Eaw.Orchestration.H5057MixedVvsCoupling.Receipt)compare.Invoke(null,new object[]{nativeReq,hf12Run,hf14Replay,CancellationToken.None,Enum.Parse(transfer,a),Enum.Parse(calendarType,b),rr,80,1e-8})!;
                foreach(var a in new[]{"PeriodWeighted","IndependentFullUsage","HygienicFullUsage","AllHygienicFullUsage"}) foreach(var b in new[]{"Strict","Printed","BoundedProse"}) {
                    var cr=Run(a,b,reference);
                    File.WriteAllText(Path.Combine(args[1],$"independent-{a}-{b}.json"),JsonSerializer.Serialize(new{Transfer=a,Calendar=b,Receipt=cr},options));
                    Check(!cr.StatutoryAdmission&&!cr.SourceInputsClosed&&cr.Blockers.Contains("H5050_REFERENCE_PERIOD_COMPARISON_ONLY"),"HF14 independent comparison never posts "+a+"/"+b);
                    Check(cr.Iterations.All(s=>s.AvailableDays.SequenceEqual(reference.Zones.Single(z=>z.ZoneId==cr.ZoneId).CalendarHeatingDays.Select((d,m)=>DateTime.DaysInMonth(2025,m+1)-d))),"HF14 fixed period authority "+a+"/"+b);
                    Console.WriteLine($"HF14 {a}/{b}: {cr.State} steps={cr.Iterations.Count} cap={cr.Iterations.LastOrDefault()?.Months.Count(x=>x.CapacityLimited)}");
                    if(cr.Converged) {
                        var last=cr.Iterations.Last();
                        var corrections=last.Inputs.Select((x,m)=>IVANCALC.Eaw.Orchestration.H5057ProcessHeatingComparison.Evaluate(m,x,last.Months[m],last.InputNightDays[m],8,hf12Run.Climate!.MonthlyOutdoorTemperatureCelsius[m],vd.HeatRecoveryFraction!.Value)).ToArray();
                        Check(corrections.Length==12&&corrections.All(x=>!x.StatutoryAdmission&&!x.SourceInputsClosed&&x.SensibleRecovery==.73),"HF14 independent Eq104 candidate rows preserve physical recovery "+a+"/"+b);
                        File.WriteAllText(Path.Combine(args[1],$"eq104-{a}-{b}.json"),JsonSerializer.Serialize(new{Transfer=a,Calendar=b,Rows=corrections,StatutoryAdmission=false},options));
                    }
                }
                var eqTest=Run("HygienicFullUsage","BoundedProse",reference).Iterations.Last();
                RejectTreatment(()=>IVANCALC.Eaw.Orchestration.H5057ProcessHeatingComparison.Evaluate(0,eqTest.Inputs[0],eqTest.Months[0] with{SupplyEnergy=eqTest.Months[0].SupplyEnergy+1},eqTest.InputNightDays[0],8,5,.73),"HF14 forged Eq104 flow receipt rejected");
                var forged=reference with{Zones=reference.Zones.Select(z=>z with{CalendarHeatingDays=new double[12]}).ToArray()};
                Check(Run("HygienicFullUsage","Strict",forged).State=="INDEPENDENT_REFERENCE_PERIOD_RECEIPT_MISMATCH","HF14 forged independent reference calendar rejected");
                Check(hf12Run.H5050FinalEnergy is null&&hf12Run.GroupedNwgSettlement is null,"HF14 original national result still nonposting");
            }
            Console.WriteLine("HF12 NATIVE ONLY COMPLETE");return;
        }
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
        Check(owned.Count==4&&owned.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()==4,"four fan identities derived once from pressure graph");
        Check(owned.All(f=>byAhu[f.EquipmentNodeId.Split('|')[0]].ToHashSet().SetEquals(f.ZoneIds)),"exact fan-zone authority");
        Check(ReferenceEquals(gp.Systems,Roster.BindFanOwners(gp.Systems,ids,owned[0].SystemSetId)),"existing exact fan roster retained without regeneration");
        Hold(()=>Roster.BindFanOwners(gp.Systems with{PhysicalDeviceNodes=owned.Take(3).ToArray()},ids,owned[0].SystemSetId),"partial fan inventory rejected");
        Hold(()=>Roster.BindFanOwners(gp.Systems with{PhysicalDeviceNodes=owned.Select((f,i)=>i==0?f with{ZoneIds=new[]{"Z3"}}:f).ToArray()},ids,owned[0].SystemSetId),"wrong fan ownership rejected");
        var malformed=BuildingEnergyCalculationCoordinator.Execute(publicModel! with{Systems=publicModel.Systems! with{PhysicalDeviceNodes=owned.Take(3).ToArray()}},null,null,null);
        Check(malformed.Status.ToString()=="Failed","public incomplete fan roster fails closed");
        var wrongRoute=BuildingEnergyCalculationCoordinator.Execute(publicModel! with{CanonicalHeating=false},null,null,null);
        Check(wrongRoute.Status.ToString()=="Failed","public missing canonical heating fails closed");
        var componentResult=data!;
        var projection=componentResult.GroupPhysicalDeviceMonths??throw new Exception("missing group physical month projection");
        Check(projection.AnnualHours==8760&&projection.InitializationHours==744&&projection.AcceptedDeviceHourReceipts==104544&&projection.Devices.Count==11,"complete accepted device month roster");
        Check(projection.PhysicalMonthConserved&&!projection.NationalPostingAdmitted&&componentResult.ActualPairValidatedProduction is null&&componentResult.SixStateProduction is null,"physical publication without national claims");
        Check(projection.Devices.All(x=>x.MonthsKwh.Count==12&&x.MonthsKwh.All(v=>double.IsFinite(v)&&v>=0)),"12 finite nonnegative accepted months per device");
        Check(projection.Devices.Count(x=>x.H5057Owner is not null)==4&&projection.Devices.Where(x=>x.H5057Owner is not null).All(x=>!x.H5057Owner!.NativeComponentBound&&byAhu[x.H5057Owner.AhuId].ToHashSet().SetEquals(x.H5057Owner.ZoneIds)),"exact H5057 physical fan owners without native component fabrication");
        Check(projection.Devices.Single(x=>x.Device.Service==(withDhw?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator")).H5050CarrierClassification==(withDhw?(H5050EnergyCarrier?)null:H5050EnergyCarrier.GaseousFossil),"carrier candidate classification does not guess district supplier");
        Check(projection.Devices.Where(x=>x.Device.Carrier=="Electricity").All(x=>x.H5050CarrierClassification==H5050EnergyCarrier.Electricity),"electrical carrier classification");
        var settlement=projection.ComponentSettlement??throw new Exception("missing original accepted component settlement");
        Check(settlement.PhysicalComponentConserved&&!settlement.NationalPostingAdmitted&&settlement.ComparedDeviceMonths==84&&settlement.MaximumDeviceMonthResidualKwh<1e-8,"source-exact cooling/heating component purchase replay");
        Check(settlement.Components.Count==(withDhw?12:11)&&settlement.Components.Count(c=>c.AttributedCompressorKwh is not null)==5,"explicit thermal component roster, one shared compressor");
        Check(settlement.HeatingCarrierUses.Count==(withDhw?2:1)&&Math.Abs(settlement.HeatingCarrierUses.Sum(x=>x.CarrierKwh.Sum())-projection.Devices.Single(x=>x.Device.Service==(withDhw?"SharedHeatingDhwGenerator":"SpaceHeatingGenerator")).AnnualKwh)<1e-8,"physical heating and DHW uses conserve source carrier");
        Check(Enumerable.Range(0,12).All(m=>Math.Abs(settlement.Components.Where(x=>x.AttributedCompressorKwh is not null).Sum(x=>x.AttributedCompressorKwh![m])-projection.Devices.Single(x=>x.Device.Service=="HydronicCoolingCompressor").MonthsKwh[m])<1e-8),"monthly compressor attribution never duplicates purchase");
        var replayMat=EawIso52016HourlyMaterializer.Materialize(publicModel!.ResolvedEpbModel!);
        var heatingReceipts=componentResult.SameHourGeneratorSourceEvidence!;var coolingReceipts=componentResult.SharedPhysicalCoolingHours!;
        var replay=GroupComponentSettlement.Verify(publicModel.Systems!,replayMat,heatingReceipts,coolingReceipts,projection.Devices);
        Check(JsonSerializer.Serialize(replay)==JsonSerializer.Serialize(settlement),"independent invocation of source replay deterministic");
        Hold(()=>GroupComponentSettlement.Verify(publicModel.Systems!,replayMat,heatingReceipts.Take(9503).ToArray(),coolingReceipts,projection.Devices),"missing accepted hour blocked");
        Hold(()=>GroupComponentSettlement.Verify(publicModel.Systems!,replayMat,heatingReceipts,coolingReceipts.Select((r,i)=>i==0?r with{AhuCoolingCoils=r.AhuCoolingCoils!.Select((x,j)=>j==0?x with{CoilId="forged"}:x).ToArray()}:r).ToArray(),projection.Devices),"forged coil owner blocked");
        Hold(()=>GroupComponentSettlement.Verify(publicModel.Systems!,replayMat,heatingReceipts,coolingReceipts,projection.Devices.Select(x=>x.Device.Service=="HydronicCoolingCompressor"?x with{MonthsKwh=x.MonthsKwh.Select((q,i)=>i==0?q+1:q).ToArray()}:x).ToArray()),"forged compressor purchase month blocked");
        Hold(()=>GroupComponentSettlement.Verify(publicModel.Systems!,replayMat,heatingReceipts,coolingReceipts,projection.Devices.Concat(new[]{projection.Devices[0]}).ToArray()),"duplicate purchase identity blocked");
        var monthJson=new JsonSerializerOptions{WriteIndented=true};monthJson.Converters.Add(new JsonStringEnumConverter());
        File.WriteAllText(Path.Combine(args[1],"device-months.json"),JsonSerializer.Serialize(projection,monthJson));

        var ph=componentResult.SameHourGeneratorSourceEvidence!;var pc=componentResult.SharedPhysicalCoolingHours!;var pa=componentResult.PhysicalAhuHours!;var th=componentResult.ThermalBalance!.Zones.ToDictionary(z=>z.ZoneId,z=>z.Hourly!);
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
            foreach(var q in cs){var b=hs.Single(x=>x.AhuId==q.AhuId);var sp=a.SupplyByAhu[q.AhuId];var m=a.MoistAirByAhu.GetValueOrDefault(q.AhuId);var pumpBinding=physical.Air!.Single(x=>x.AhuId==q.AhuId).ActiveSections!.Cooling;var pumpId=pumpBinding.Hydraulics!.Build(q.CoilId,new(pumpBinding.UaWPerK,pumpBinding.WaterMassFlowKgH,pumpBinding.WaterSpecificHeatKwhKgK),true).Distribution.Circulator.Id;deviceLines.Add(FormattableString.Invariant($"{h},{pumpId},pump,{q.Distribution?.PumpElectricKwh??0:R}"));airLines.Add(FormattableString.Invariant($"{h},{a.YearHour},{q.AhuId},{b.DeliveredKwh:R},{q.DeliveredKwh:R},{q.GeneratorKwh:R},{q.MoistCoil!.CondensateKg:R},{q.Distribution?.PumpElectricKwh??0:R},{sp.SupplyC:R},{sp.SupplyX:R},{(sp.CalendarOff?1:0)},{m?.EnergyResidualKwh??0:R},{m?.VaporResidualKg??0:R}"));}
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
        if(args.Contains("--national-preflight"))
        {
            // Deliberately separate, non-certifying call to the original temporary AT bridge.
            // Neither the physical Result nor any statutory admission flags are modified.
            var nationalMat=replayMat with {InputsByZoneId=replayMat.InputsByZoneId.ToDictionary(x=>x.Key,x=>x.Value with{Zone=x.Value.Zone with{CoolingEmissionConvectiveFraction=1}},StringComparer.Ordinal)};
            var bridgeModel=publicModel! with{Systems=CanonicalHeating.Bind(publicModel.Systems!,nationalMat)};
            bridgeModel=AhuProfileSources.Bind(bridgeModel,nationalMat);
            var bridgeType=typeof(HourlyAtMonthlyBridgeRuntime);
            var bridgeZones=(IReadOnlyList<EawUseZone>)bridgeType.GetMethod("BuildZones",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object[]{publicModel!.ResolvedEpbModel!})!;
            var sys=publicModel.Systems!;
            var vent=sys.Ventilation.Where(x=>!x.IsPlaceholder&&x.CoreVentilation is not null).Select(x=>x.CoreVentilation!).ToArray();
            var mixed=publicModel.ResolvedEpbModel!.UseByZoneId.Values.Select(x=>x.Profile!.Group).Distinct().Count()>1;
            var sig=BuildingModelComponentRuntime.StaticContextSignature(sys,vent,bridgeZones,mixed);
            var gpSig=BuildingModelComponentRuntime.StaticContextSignature(gp.Systems!,vent,bridgeZones,mixed);
            var debug=new{Frozen=sys.ZoneManagerFinalDefinitionsSignature,OriginalSignature=sig,BoundSignature=BuildingModelComponentRuntime.StaticContextSignature(bridgeModel.Systems!,vent,bridgeZones,mixed),ManagerSignature=gpSig,ManagerFrozen=gp.Systems!.ZoneManagerFinalDefinitionsSignature,OriginalFingerprint=sys.ValueFingerprint,ManagerFingerprint=gp.Systems.ValueFingerprint,BoundFingerprint=bridgeModel.Systems!.ValueFingerprint,Zones=bridgeZones.Select(z=>new{z.Id,z.UsageProfileId,z.IsHeated,z.IsCooled}),ManagerCooling=gp.Systems.Cooling.Select(x=>x.Data!.ZoneIds),Vent=vent,Mixed=mixed};
            File.WriteAllText(Path.Combine(args[1],"static-context.json"),JsonSerializer.Serialize(debug,new JsonSerializerOptions{WriteIndented=true}));
            var nationalBridge=HourlyAtMonthlyBridgeRuntime.Materialize(publicModel,componentResult.ThermalBalance!);
            object? downstream=null;
            if(nationalBridge.IsReady&&nationalBridge.AtSystemsModel is not null)
            {
                try{
                    var nativeAssessment=AustrianEnergyAssessmentCoordinator.ExecuteComplete(nationalBridge.AtSystemsModel);
                    downstream=new{Status=nativeAssessment.Status.ToString(),Complete=nativeAssessment.Result.Data?.IsComplete,Scenarios=nativeAssessment.Result.Data?.Scenarios.Count,Diagnostics=nativeAssessment.Diagnostics.Entries};
                    if(args.Contains("--native-source-audit")) {
                        var req=(IVANCALC.Eaw.Orchestration.EawCalculationRequest)typeof(EnergyAssessmentWorker).GetMethod("PrepareNativeRequest",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object[]{nationalBridge.AtSystemsModel})!;
                        var orchestrator=new IVANCALC.Eaw.Orchestration.At2025EawCalculationOrchestrator();
                        var run=orchestrator.CalculateMonthlyBasis(req);
                        var audit=new {request=new {req.Project.RegulatoryContext,req.HeatingDhwDefinitions,req.RltDefinitions,req.CoolingDefinitions,req.SharedMonthlyPlan,req.IndependentMonthlyPlantGroups,HasClimateOverride=req.ClimateOverride is not null,HasDemandOverride=req.MonthlyEnergyNeedOverride is not null},diagnostics=run.Diagnostics,exception=run.Exception?.Message,prebalance=run.H5056DhwPreBalance,period=run.H5056HeatingPeriods,rlt=run.H5057Rlt,shared=run.SharedServiceHandoff,mixedRlt=run.GroupedRltDiagnostic,finalEnergy=run.H5050FinalEnergy};
                        File.WriteAllText(Path.Combine(args[1],"native-source-audit.json"),JsonSerializer.Serialize(audit,monthJson));
                        Check(run.H5050FinalEnergy is null,"unclosed native source cannot post H5050");
                        Check(req.SharedMonthlyPlan is null&&req.IndependentMonthlyPlantGroups is null,"no fabricated shared monthly plan");
                        var physicalGenerator=sys.Heating.Single().Data!.ResolvedGenerationPlant!.Generators.Single();
                        Check(sys.Heating.Single().Data!.ZoneIds.Count==3&&physicalGenerator.RatedThermalPowerKilowatts==1.4,"one physical rated generator serves three zones");
                        Check(req.HeatingDhwDefinitions.Count==3&&req.HeatingDhwDefinitions.All(d=>d.NativeGeneratorIdentity is {} n&&n.GeneratorId==physicalGenerator.Id&&n.ZoneId==d.ZoneId&&n.Kind==physicalGenerator.Kind&&n.Carrier==physicalGenerator.Carrier&&n.ServesHeating&&n.ServesDhw==physicalGenerator.ServesDhw),"native H5056 identities bind the one frozen generator, all three owners");
                        Check(req.HeatingDhwDefinitions.Select(d=>d.NativeGeneratorIdentity!.SystemId).Distinct().Count()==1,"one generator system identity");
                        Check(req.HeatingDhwDefinitions.All(d=>d.Overrides?.NominalHeatingPowerKilowatts is null&&d.GeneratorClassification?.NominalPowerKilowatts is null),"shared nameplate not copied to exclusive zone definitions");
                        Check(req.GroupedCanonicalGraph is not null&&EawFingerprint.Of(req.GroupedCanonicalGraph)==EawFingerprint.Of(gp.CanonicalTechnicalSystems!.CanonicalModel),"original national request retains exact frozen graph");
                        var hasAuthoredEvidence=args.Contains("--hf10-authoring");
                        Check(hasAuthoredEvidence ? req.GroupedNwgNetworkEvidence is not null && EawFingerprint.Of(req.GroupedNwgNetworkEvidence)==EawFingerprint.Of(gp.CanonicalH505xNumericalAdapter!.GroupedNwgNetworkEvidence) : req.GroupedNwgNetworkEvidence is null,"national request preserves exact hasAuthoredEvidence evidence or its absence");
                        var hf8Findings=hasAuthoredEvidence ? H5056CanonicalNwgNetwork.InspectExecution(req.GroupedCanonicalGraph!,req.HeatingDhwDefinitions,req.GroupedNwgNetworkEvidence!) : H5056CanonicalNwgNetwork.Inspect(req.GroupedCanonicalGraph!,req.HeatingDhwDefinitions);
                        Check(hf8Findings.Count>0&&hf8Findings.All(f=>run.Diagnostics.Any(d=>d.Code==f.Code&&d.Message==f.Detail&&d.ObjectId==f.ZoneId)),"original national execution exposes every actual distribution evidence blocker");
                        Check(run.GroupedNwgSettlement is null&&run.H5050FinalEnergy is null,"no unsupported shared generation or H5050 posting");
                        File.WriteAllText(Path.Combine(args[1],"hf8-network-findings.json"),JsonSerializer.Serialize(hf8Findings,monthJson));
                        Hold(()=>H5056HeatingDhwCalculator.RequireExclusivePhysicalOwners(req.HeatingDhwDefinitions),"shared owner rejected by exclusive monthly generator gate");
                        if(hasAuthoredEvidence){
                            Check(run.Exception is null&&run.H5056DhwPreBalance is {IsCalculated:true}&&run.H5057Rlt is not null&&run.H5056HeatingPeriods is not null&&run.MonthlyDemand is not null,"actual native grouped prebalance and RLT execute without exclusive generator evaluation");
                            var mixedReceipt=run.GroupedRltDiagnostic??throw new InvalidOperationException("HF11 missing mixed RLT receipt");
                            Check(!mixedReceipt.SourceInputsClosed&&!mixedReceipt.StatutoryAdmission&&mixedReceipt.ClimateOverride&&mixedReceipt.DemandOverride,"bridge receipts remain diagnostic only");
                            Check(mixedReceipt.Coils.Select(c=>c.CircuitId).SequenceEqual(new[]{"CAV:HeatingCoil","VAV:HeatingCoil"})&&mixedReceipt.Coils.All(c=>c.GeneratorId==physicalGenerator.Id),"both actual AHU coils mapped to one generator");
                            var mixedCav=mixedReceipt.Coils.Single(c=>c.AhuId=="CAV");var mixedVav=mixedReceipt.Coils.Single(c=>c.AhuId=="VAV");
                            Check(mixedCav.CommonFan is {SourceInputsClosed:false,Months.Count:12}&&mixedCav.CommonTreatment is {SourceInputsClosed:false,Months.Count:12}&&mixedCav.IndirectHeatingCandidates.Count==2&&mixedCav.IndirectHeatingCandidates.All(x=>!x.Candidate.SourceClosed),"native common CAV candidate and indirect heat handoff evaluated without statutory promotion");
                            Check(mixedVav.Night.Count==1&&mixedVav.Night[0].ZoneId=="Z3"&&mixedVav.Night[0].CoolingDemand.Count==12&&mixedVav.IndirectHeatingCandidates.Count==0&&mixedVav.Blockers.Contains("VVS_LOAD_DEPENDENT_FLOW_EQ23_24_OPEN"),"actual VAV night evidence retained and source-open VAV not handed to generator");
                            Check(run.Diagnostics.Any(d=>d.Code=="EAW-HF11-MIXED-RLT-HOLD")&&run.H5056HeatingDhw is null&&run.GroupedNwgSettlement is null&&run.H5050FinalEnergy is null,"no national shared or exclusive generator posting");
                            var incomplete=orchestrator.CalculateMonthlyBasis(req with{GroupedNwgNetworkEvidence=req.GroupedNwgNetworkEvidence! with{Local=req.GroupedNwgNetworkEvidence!.Local.Take(2).ToArray()}});
                            Check(incomplete.GroupedRltDiagnostic is null&&incomplete.H5056DhwPreBalance is null&&incomplete.GroupedNwgSettlement is null&&incomplete.H5050FinalEnergy is null,"incomplete local network evidence still rejected before thermal execution");
                            File.WriteAllText(Path.Combine(args[1],"mixed-rlt-receipt.json"),JsonSerializer.Serialize(mixedReceipt,monthJson));
                            // Run the same authored equipment through an independent native reference climate/demand test.
                            var nativeReference=orchestrator.CalculateMonthlyBasis(req with{ClimateBasis=ClimateBasis.Reference,ClimateOverride=null,MonthlyEnergyNeedOverride=null});
                            File.WriteAllText(Path.Combine(args[1],"native-reference-mixed.json"),JsonSerializer.Serialize(new{nativeReference.GroupedRltDiagnostic,nativeReference.Diagnostics,Exception=nativeReference.Exception?.Message,Final=nativeReference.H5050FinalEnergy,HasGenerator=nativeReference.GroupedNwgSettlement is not null},monthJson).ReplaceLineEndings("\n"));
                            Check(nativeReference.GroupedRltDiagnostic is {ClimateOverride:false,DemandOverride:false,StatutoryAdmission:false}&&nativeReference.H5050FinalEnergy is null&&nativeReference.GroupedNwgSettlement is null,"native reference-climate mixed diagnostic retained independently of bridge");
                        }else Check(run.H5056DhwPreBalance is {IsCalculated:false}&&run.Diagnostics.Any(d=>d.Code=="EAW-H5056-REF9I-OWNER"),"original monthly solver holds before duplicate purchases");
                        if(withDhw)Check(req.HeatingDhwDefinitions.All(d=>d.DhwTopology is {} w&&w.GeneratorPhysicalId==physicalGenerator.Id&&w.GeneratorConnection==H5056DhwGeneratorConnection.SharedHeatingGenerator&&w.LossInput.StorageType==H5056DhwStorageType.None),"DHW uses the same canonical generator identity, no fictitious storage");
                        else Check(req.HeatingDhwDefinitions.All(d=>d.DhwTopology is null),"no invented DHW topology");
                        var nativeOwners=req.RltDefinitions.Where(d=>d.SharedFanOwner is not null).Select(d=>d.SharedFanOwner!).ToArray();
                        Check(nativeOwners.Length==2&&nativeOwners.All(o=>o.OwnerKey=="RLT:AHU:CAV"&&o.ZoneIds.ToHashSet().SetEquals(byAhu["CAV"])&&o.DesignFlow==400),"two normative branches of one physical CAV owner");
                        Check(nativeOwners.All(o=>args.Contains("--normative-cav")?normative.SameSource(o.CommonCavCalendar):o.CommonCavCalendar is null),"native request has correct independent normative authority, no fallback");
                        Check(req.RltDefinitions.Single(d=>d.SystemKind==H5057SystemKind.VariableVolumeProcess).MonthlyNightVentilationDays is null,"no physical night days substituted for Eq104");
                        var originalDefs=nationalBridge.AtSystemsModel.HeatingDhwDefinitions;
                        Hold(()=>En15316Part4NativeH5056Runtime.Bind(sys,originalDefs.Select((d,i)=>i==0?d with{GeneratorClassification=d.GeneratorClassification! with{Fuel=H5056EnergyCarrier.HeatingOil}}:d).ToArray()),"forged normative fuel rejected");
                        Hold(()=>En15316Part4NativeH5056Runtime.Bind(sys,originalDefs.Take(2).ToArray()),"partial shared generator roster rejected");
                        Hold(()=>En15316Part4NativeH5056Runtime.Bind(sys,originalDefs.Select((d,i)=>i==0?d with{NativeGeneratorIdentity=req.HeatingDhwDefinitions[0].NativeGeneratorIdentity}:d).ToArray()),"pre-injected generator identity rejected");
                        if(withDhw)Hold(()=>En15316Part4NativeH5056Runtime.Bind(sys,originalDefs.Select((d,i)=>i==0?d with{DhwTopology=d.DhwTopology! with{GeneratorPhysicalId="FORGED"}}:d).ToArray()),"forged shared DHW link rejected");
                        // Test-only replay to observe the H5057 period operator behind the expected shared-H5056 guard.
                        // No altered request is sent to the public Calculate or national carrier materializer.
                        object? isolated=null;
                        if(!withDhw){
                            var diagRun=orchestrator.CalculateMonthlyBasis(req with{HeatingDhwDefinitions=originalDefs,GroupedCanonicalGraph=null});
                            var isolatedRlt=diagRun.H5057Rlt??throw new InvalidOperationException("Missing isolated diagnostic RLT receipts");
                            var owners=req.RltDefinitions.Where(d=>d.SharedFanOwner is not null).ToArray();
                            var sharedOwner=owners[0].SharedFanOwner!;
                            var period=isolatedRlt.OperatingPeriods.ToDictionary(p=>p.ZoneId.Value);
                            double Expected(string zone,int m){var p=period[zone].Months[m];var z=isolatedRlt.Zones.Single(z=>z.ZoneId.Value==zone);return z.DailyRltRuntimeHours[m]*(p.UsageDaysHeating!.Value+p.UsageDaysCooling!.Value);}
                            Check(byAhu["CAV"].All(z=>Enumerable.Range(0,12).All(m=>Math.Abs(Expected(z,m)-officeHours[m])<1e-8)),"12-month normative profile hours independently confirmed per branch");
                            if(args.Contains("--normative-cav")){
                                var candidate=isolatedRlt.SharedFanCandidates.Single();
                                Check(candidate.OwnerKey=="RLT:AHU:CAV"&&candidate.ClosedCavCalendarSource==normative.SourceId&&!candidate.SourceInputsClosed&&candidate.Months.Count==12,"existing common fan operator consumes declared normative source 12/12 months");
                                Check(candidate.Months.All(m=>Math.Abs(m.SupplyKwh+m.ExtractKwh-m.Branches.Sum(b=>b.HeatingKwh+b.CoolingKwh))<1e-8),"common fan branch allocation conserves energy");
                            }else Check(isolatedRlt.SharedFanCandidates.Count==0&&isolatedRlt.Diagnostics.Any(d=>d.Code=="HF2A_HF1_COMMON_FAN_INPUT_HOLD"),"missing normative source holds common fan rather than borrowing physical calendar");
                            if(args.Contains("--hf10-dry")){
                                Check(req.RltDefinitions.All(d=>d.AirHeating==heater),"actual native request has both explicit typed heater classifications");
                                var dry=isolatedRlt.SharedTreatmentCandidates?.SingleOrDefault();
                                Check(dry is not null&&dry.Months.Count==12&&!dry.SourceInputsClosed&&dry.AnnualSteamUsefulKwh==0,"actual native H5057 dry common treatment candidate across twelve months");
                                Check(dry!.Months.All(m=>m.Branches.Count==2&&Math.Abs(m.HeatingKwh-m.Branches.Sum(b=>b.HeatingKwh))<1e-8),"dry candidate conserves native branch heat");
                            }
                            Check(diagRun.H5050FinalEnergy is null,"isolated diagnostic cannot publish national energy");
                            isolated=new{isolatedRlt.SharedFanCandidates,isolatedRlt.SharedTreatmentCandidates,isolatedRlt.Diagnostics,Source="ISOLATED_TEST_ONLY_ORIGINAL_UNBOUND_HEATING_DEFINITIONS"};
                        }
                        File.WriteAllText(Path.Combine(args[1],"owner-authority-audit.json"),JsonSerializer.Serialize(new{physicalGenerator.Id,physicalGenerator.RatedThermalPowerKilowatts,Native=req.HeatingDhwDefinitions.Select(d=>new{d.ZoneId,d.NativeGeneratorIdentity,d.DhwTopology,d.GeneratorClassification}),NativeRlt=req.RltDefinitions,isolated,NationalPostingAdmitted=false},monthJson));

                    }

                }catch(Exception ex){if(args.Contains("--native-source-audit"))throw;downstream=new{Status="Exception",Message=ex.Message};}
            }
            File.WriteAllText(Path.Combine(args[1],"national-preflight.json"),JsonSerializer.Serialize(new{Status="NONCERTIFYING_ORIGINAL_MATERIALIZER_PREFLIGHT",nationalBridge.IsReady,BridgeDiagnostics=nationalBridge.Diagnostics,Downstream=downstream,PhysicalResultUnchanged=componentResult.Status=="Completed"&&!componentResult.IsComplete,NationalPostingAdmitted=false},new JsonSerializerOptions{WriteIndented=true}));
            if(args.Contains("--require-static-context"))
            {
                Check(sys.ZoneManagerFinalDefinitionsSignature==sig&&sig==gpSig&&sig==debug.BoundSignature,"final authoring seal equals public and hourly-bound context");
                Check(!nationalBridge.Diagnostics.Any(d=>d.Message.Contains("EAW-STATIC-FINAL-901",StringComparison.Ordinal)),"original bridge no longer rejects immutable context");
                Hold(()=>BuildingModelComponentRuntime.MaterializeModelDefinitions(sys with{ValueFingerprint="forged"},vent,bridgeZones,new List<EawDiagnosticEntry>(),mixed),"changed system fingerprint fails closed");
                Hold(()=>BuildingModelComponentRuntime.MaterializeModelDefinitions(sys,vent,bridgeZones.Select((z,i)=>i==0?z with{IsCooled=!z.IsCooled}:z).ToArray(),new List<EawDiagnosticEntry>(),mixed),"changed zone state fails closed");
                Hold(()=>BuildingModelComponentRuntime.MaterializeModelDefinitions(sys,vent.Skip(1).ToArray(),bridgeZones,new List<EawDiagnosticEntry>(),mixed),"missing ventilation branch fails closed");
            }
            Console.WriteLine("ORIGINAL NATIONAL BRIDGE PREFLIGHT: "+nationalBridge.IsReady);
            foreach(var d in nationalBridge.Diagnostics)Console.WriteLine(d.Code+": "+d.Message);
        }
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
    Check(result.Hours.Count==count&&native.AcceptedHours.Count==count&&native.AcceptedSharedCooling.Count==count&&j2.CompletedAnnualHours==annual,"native WP21 accepted full year and initialization");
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
      var hr=native.AcceptedHours[h];var cr=native.AcceptedSharedCooling[h];var ar=j2.Completed[h];var mr=result.Hours[h];
      var hs=hr.AhuHeatingCoils!;var cs=cr.AhuCoolingCoils!;
      if(hs.Count!=2||cs.Count!=2||hr.AhuHeatingCoil is not null||cr.AhuCoolingCoil is not null||!hs.Select(x=>x.AhuId).ToHashSet().SetEquals(byAhu.Keys)||!cs.Select(x=>x.AhuId).ToHashSet().SetEquals(byAhu.Keys))throw new Exception("invalid group receipts");
      devicesFile.WriteLine(FormattableString.Invariant($"{h},DISTRICT,SharedHeatingDhwGenerator,DistrictHeat,{hr.CarrierInputKwh:R}"));
      devicesFile.WriteLine(FormattableString.Invariant($"{h},CHILLER,HydronicCoolingCompressor,Electricity,{cr.CompressorElectricityKwh:R}"));
      foreach(var fan in ar.FanElectricityByDeviceKwh)devicesFile.WriteLine(FormattableString.Invariant($"{h},{fan.Key},MechanicalFan,Electricity,{fan.Value:R}"));
      foreach(var sc in cs){var branch=branches.Single(b=>b.AhuId==sc.AhuId);devicesFile.WriteLine(FormattableString.Invariant($"{h},{branch.Cooling.Hydronic!.Distribution.Circulator.Id},AhuCoolingCirculationPump,Electricity,{sc.Distribution?.PumpElectricKwh??0:R}"));}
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
    var path=Path.Combine(Path.GetTempPath(),"HF2DB-"+Guid.NewGuid().ToString("N")+".epw");
    var rows=new List<string>{"LOCATION,HF2DB,AT,AT,SYNTHETIC,0,47,15,0,350","DESIGN CONDITIONS,0","TYPICAL/EXTREME PERIODS,0","GROUND TEMPERATURES,0","HOLIDAYS/DAYLIGHT SAVINGS,No,0,0,0","COMMENTS 1,synthetic","COMMENTS 2,source adapter fixture","DATA PERIODS,1,1,Data,Wednesday,1/1,12/31"};
    var start=new DateTime(2025,1,1);
    for(int h=0;h<8760;h++){
        var t=start.AddHours(h);var temp=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI)+3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        if(warm)temp+=14*Math.Max(0,Math.Sin((t.DayOfYear-80)/365d*2*Math.PI));
        var p=98000+200*Math.Sin(h/24d);var fields=new string[35];Array.Fill(fields,"0");
        fields[0]="2025";fields[1]=t.Month.ToString();fields[2]=t.Day.ToString();fields[3]=(t.Hour+1).ToString();fields[4]="60";fields[5]="fixture";fields[6]=temp.ToString("R",System.Globalization.CultureInfo.InvariantCulture);fields[7]="0";fields[8]="65";fields[9]=p.ToString("R",System.Globalization.CultureInfo.InvariantCulture);fields[21]="2";rows.Add(string.Join(",",fields));
    }
    File.WriteAllLines(path,rows);try{return new IVANCALC.Epb.Iso52010.Iso52010EpwProvider().Load(path);}finally{File.Delete(path);}
}
