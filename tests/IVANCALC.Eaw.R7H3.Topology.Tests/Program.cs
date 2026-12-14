using Installed=IVANCALC.Eaw.Grasshopper.Runtime.Generation.InstalledEquipmentContracts;
using NN=IVANCALC.Eaw.Normative.At2025.H5056_1;
using ATB=IVANCALC.Eaw.Grasshopper.Runtime.Generation.NationalReporting;
using IVANCALC.Eaw.Core.Primitives;
using AT=IVANCALC.Eaw.Grasshopper.Runtime.Generation.AustrianReporting;
using AT0=IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;
using Native=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalHourlyCalculationCoordinator;
using Environmental=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnvironmentalMaterializer;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Climate;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;
using Env=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledEnvelopeEvaluation;
using IVANCALC.Epb.Iso52016Part3;
using Light=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingLightingRuntime;
using Energy=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger;
using Ivancalc.Epb.En15193;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using BI=IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Iso52016;
using H6=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlySolver;
using Canon=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using Store=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageResearchHour;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StorageCoupler;
using Cooling = IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoolingCoupler;
using System;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
var n=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine($"PASS {++n}: {label}");}
PhysicalGenerator Unit(string id,params string[] links)=>new(id,GeneratorTechnology.HeatPump,GeneratorService.Heating,new(GeneratorPerformanceMethod.Constant,10,4,null,GeneratorEnergyBoundary.CompressorOnly,"Test"),null){HeatingCircuitIds=links};
PhysicalGenerationPlant Plant(GeneratorArrangement a,params PhysicalGenerator[] units)=>new(units,a,GeneratorDispatchStrategy.CapacityBased,"Test");
var graph=new MultiEmitterAuthoring.Graph([new("H1","H1","Heating",35,25),new("H2","H2","Heating",55,45)],[]);
EquipmentAdmission.Snapshot Inspect(params EquipmentAdmission.SetPlant[] plants)=>EquipmentAdmission.Inspect(graph,new([],[]),plants,null,[],[],"accepted");
var multi=Inspect(new EquipmentAdmission.SetPlant("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1","H2"))));
Check(multi.Connections.Count(x=>x.OwnerId=="A"&&x.Resolved)==2,"one generator has two resolved links");
Check(multi.CanonicalDraft?.Model is not null,"canonical draft available");
Check(!multi.CanUseAcceptedCalculation,"new draft stays excluded from accepted calculation");
var separate=Inspect(new EquipmentAdmission.SetPlant("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1"))),new EquipmentAdmission.SetPlant("P2",Plant(GeneratorArrangement.Independent,Unit("B","H2"))));
Check(!separate.Issues.Any(x=>x.Contains("R7H3:")),"separate responsibilities allowed");
var conflict=Inspect(new EquipmentAdmission.SetPlant("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1"))),new EquipmentAdmission.SetPlant("P2",Plant(GeneratorArrangement.Independent,Unit("B","H1"))));
Check(conflict.Issues.Any(x=>x.Contains("common coordinated plant policy")),"cross-plant overlap diagnosed");
var bivalent=Plant(GeneratorArrangement.BivalentAlternative,Unit("A","H1","H2"),Unit("B","H1","H2")) with {PrimaryGeneratorId="A",BivalenceOutdoorCelsius=-5};
Check(!Inspect(new EquipmentAdmission.SetPlant("P1",bivalent)).Issues.Any(x=>x.Contains("R7H3:")),"shared bivalent links allowed");
var incomplete=bivalent with {Generators=[Unit("A","H1","H2"),Unit("B","H1")]};
Check(Inspect(new EquipmentAdmission.SetPlant("P1",incomplete)).Issues.Any(x=>x.Contains("H2 lacks an enabled primary or backup")),"missing backup diagnosed");
var dispatch=EquipmentAdmission.DispatchDraft(multi,1,5,[new("H1",GeneratorService.Heating,6,35),new("H2",GeneratorService.Heating,8,35)]);
Check(Math.Abs(dispatch.Circuits.Sum(x=>x.UnmetKwh)-4)<1e-6,"canonical draft dispatch shares capacity");
void Reject(Action a,string label){try{a();throw new Exception("Not rejected: "+label);}catch(InvalidOperationException){Check(true,label);}}
Reject(()=>EquipmentAdmission.DispatchDraft(conflict,1,5,[new("H1",GeneratorService.Heating,2,35)]),"canonical topology conflict blocks numerical execution");
Reject(()=>EquipmentAdmission.DispatchDraft(multi,1,5,[new("UNKNOWN",GeneratorService.Heating,2,35)]),"unknown draft target rejected");
Reject(()=>EquipmentAdmission.DispatchDraft(multi,1,5,[new("H1",GeneratorService.Cooling,2,35)]),"wrong draft target service rejected");
Check(!multi.CanUseAcceptedCalculation,"research dispatch did not promote accepted Calculate");
Console.WriteLine($"R7H3 TOPOLOGY: {n}/{n} PASS");

var input4 = new En15316AnnexC4EmitterRuntime.Inputs(8,1,1,20,35,10,50,20,1.3,1.163,75,1,false);
var c1 = new IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Circuit("H1",35,true,[new("T1",input4)]);
var c2 = c1 with {Id="H2",BranchSupplyCelsius=55,Terminals=[new("T2",input4)]};
var coupled=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Step(multi,1,5,[c1,c2]);
Check(coupled.Circuits.All(c=>c.HeaderCelsius==55),"R7H4 common header");
Check(coupled.Circuits[0].Terminals[0].EmitterLimitedKwh<coupled.Circuits[1].Terminals[0].EmitterLimitedKwh,"R7H4 temperature dependent emitter power");
Check(Math.Abs(coupled.Circuits.Sum(c=>c.Terminals.Sum(t=>t.DeliveredKwh))-coupled.Generation.Plants.Sum(p=>p.Generation.Units.Sum(u=>u.HeatingKwh)))<1e-8,"R7H4 generator room closure");
Check(coupled.Circuits.SelectMany(c=>c.Terminals).All(t=>Math.Abs(t.HeaderHeatKwh-t.DeliveredKwh)<1e-8),"R7H4 header heat closure");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Step(multi,1,5,[c1 with {HeaderMixerPresent=false},c2]),"R7H4 undeclared mixing rejected");
var independentHour=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Step(separate,1,5,[c1 with {HeaderMixerPresent=false},c2]);
Check(independentHour.Circuits[0].HeaderCelsius==35&&independentHour.Circuits[1].HeaderCelsius==55,"R7H4 independent temperatures");
Console.WriteLine($"R7H4 COUPLED TOPOLOGY: {n}/{n} PASS");
var mapped4=Unit("A","H1","H2") with {HeatingPerformance=new(GeneratorPerformanceMethod.ManufacturerMap,null,null,[new(0,35,10,4,"A"),new(0,55,3,2,"B"),new(10,35,10,4,"C"),new(10,55,3,2,"D")],GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Test grid")};
var mapSnapshot=Inspect(new EquipmentAdmission.SetPlant("P1",Plant(GeneratorArrangement.Independent,mapped4)));
var mapHour=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Step(mapSnapshot,1,5,[c1,c2]);
Check(Math.Abs(mapHour.Generation.Plants.Single().Generation.TotalCarrierInputKwh-1.5)<1e-8,"R7H4 COP evaluated at common 55 C header");
Check(Math.Abs(mapHour.Circuits.Sum(c=>c.Terminals.Sum(t=>t.DeliveredKwh))-3)<1e-8,"R7H4 manufacturer capacity limits terminal delivery");
Check(Math.Abs(mapHour.Circuits.Sum(c=>c.Terminals.Sum(t=>t.UnmetKwh))-13)<1e-8,"R7H4 original room demand closure");
var zero4=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.Step(multi,1,5,[c1 with {Terminals=[new("T1",input4 with {RequiredRoomHeatKwh=0})]},c2]);
Check(zero4.Circuits[0].HeaderReturnCelsius is null&&zero4.Circuits[0].Terminals[0].HeaderVolumeM3==0,"R7H4 idle branch has no return flow");
Console.WriteLine($"R7H4 FINAL TOPOLOGY: {n}/{n} PASS");
var optimizedHeat=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.StepDemandOptimised(separate,1,5,[new(c1 with {Terminals=[new("T1",input4 with {RequiredRoomHeatKwh=2})]},25,75)]);
Check(optimizedHeat.Circuits[0].BranchCelsius<75&&Math.Abs(optimizedHeat.Circuits[0].Terminals[0].DeliveredKwh-2)<1e-7,"R7H4B minimum heating setpoint meets demand");
var coolingGraph=new MultiEmitterAuthoring.Graph([new("C1","C1","Cooling",12,17),new("C2","C2","Cooling",18,23)],[]);
var coolUnit=new PhysicalGenerator("CH",GeneratorTechnology.HeatPump,GeneratorService.Cooling,null,new(GeneratorPerformanceMethod.Constant,10,4,null,GeneratorEnergyBoundary.CompressorOnly,"Test")){CoolingCircuitIds=["C1","C2"]};
EquipmentAdmission.Snapshot CoolInspect(PhysicalGenerator unit)=>EquipmentAdmission.Inspect(coolingGraph,new([],[]),[new EquipmentAdmission.SetPlant("PC",Plant(GeneratorArrangement.Independent,unit))],null,[],[],"accepted");
var csnap=CoolInspect(coolUnit);
var ct=new Cooling.Terminal("CT",2,26,10,2,5,10,5,1.1,1.163,1);
var cc=new Cooling.Circuit("C1",7,25,GeneratorSupplyMethod.DemandOptimised,null,true,true,[ct]);
var opt=Cooling.Step(csnap,1,30,[cc]);
var cr=opt.Thermal.Circuits[0];
Check(cr.BranchCelsius>12&&cr.BranchCelsius<26,"R7H4B warmest feasible cooling setpoint");
Check(Math.Abs(cr.Terminals[0].DeliveredKwh-2)<1e-7,"R7H4B inverse cooling meets demand");
Check(cr.Terminals[0].ReturnCelsius>cr.Terminals[0].InletCelsius&&cr.Terminals[0].ReturnCelsius<26,"R7H4B cooling return direction");
Check(Math.Abs(cr.Terminals[0].HeaderHeatKwh-2)<1e-7&&Math.Abs(opt.Thermal.Generation.Plants.Single().Generation.TotalCarrierInputKwh-0.5)<1e-7,"R7H4B cooling energy closure and EER");
var humid=cc with {Terminals=[ct with {DewPointCelsius=22,DemandKwh=8}]};
var h=Cooling.Step(csnap,1,30,[humid]);
Check(h.Controls[0].DewPointLimited&&h.Controls[0].DemandLimited&&h.Thermal.Circuits[0].BranchCelsius==24&&h.Thermal.Circuits[0].Terminals[0].UnmetKwh>0,"R7H4B dew point curtails demand");
var locked=Cooling.Step(csnap,1,30,[humid with {MaximumSupplyCelsius=20}]);
Check(locked.Thermal.Circuits[0].Terminals[0].DeliveredKwh==0&&locked.Thermal.Circuits[0].HeaderReturnCelsius is null,"R7H4B infeasible safety envelope closes branch");
var fixedCold=cc with {Method=GeneratorSupplyMethod.Fixed,FixedOrWeatherCelsius=8};
Check(Cooling.Step(csnap,1,30,[fixedCold]).Controls[0].SelectedCelsius==12,"R7H4B unsafe fixed supply limited by dew point");
var warm=cc with {Id="C2",Method=GeneratorSupplyMethod.Fixed,FixedOrWeatherCelsius=20,Terminals=[ct with {Id="CT2",DewPointCelsius=17}]};
var common=Cooling.Step(csnap,1,30,[fixedCold,warm]);
Check(common.Thermal.Circuits.All(x=>x.HeaderCelsius==12)&&common.Thermal.Circuits[1].BranchCelsius==20,"R7H4B coldest common header, mixed branch");
Reject(()=>Cooling.Step(csnap,1,30,[fixedCold,warm with {ColdHeaderCondensationProtected=false}]),"R7H4B unprotected cold header rejected");
Reject(()=>Cooling.Step(csnap,1,30,[fixedCold,warm with {HeaderMixerPresent=false}]),"R7H4B undeclared mixing rejected");
Reject(()=>Cooling.Step(csnap,1,30,[cc with {Terminals=[ct with {DewPointCelsius=double.NaN}]}]),"R7H4B missing humidity boundary rejected");
var coolMap=coolUnit with {CoolingPerformance=new(GeneratorPerformanceMethod.ManufacturerMap,null,null,[new(25,12,3,2,"A"),new(25,20,10,4,"B"),new(35,12,3,2,"C"),new(35,20,10,4,"D")],GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Test map")};
var mapped=Cooling.Step(CoolInspect(coolMap),1,30,[fixedCold with {Terminals=[ct with {DemandKwh=5}]},warm]);
Check(Math.Abs(mapped.Thermal.Generation.Plants.Single().Generation.TotalCarrierInputKwh-1.5)<1e-7&&Math.Abs(mapped.Thermal.Circuits.Sum(x=>x.Terminals.Sum(t=>t.DeliveredKwh))-3)<1e-7,"R7H4B capacity and EER evaluated at 12 C common header");
Console.WriteLine($"R7H4B FINAL: {n}/{n} PASS");
var jointGraph=new MultiEmitterAuthoring.Graph([graph.Circuits[0],coolingGraph.Circuits[0]],[]);
var reversible=Unit("REV","H1") with {Services=GeneratorService.Heating|GeneratorService.Cooling,CoolingPerformance=coolUnit.CoolingPerformance,CoolingCircuitIds=["C1"]};
EquipmentAdmission.Snapshot JointSnap(PhysicalGenerationPlant p)=>EquipmentAdmission.Inspect(jointGraph,new([],[]),[new("PJ",p)],null,[],[],"accepted");
var jointPlant=Plant(GeneratorArrangement.Independent,reversible);
var joint=IVANCALC.Eaw.Grasshopper.Runtime.Generation.JointCoupler.Step(JointSnap(jointPlant),1,20,[c1],[cc]);
Check(joint.Generation.Plants.Single().Generation.Units.Count==1&&joint.HeatingCircuits.Single().Terminals.Single().DeliveredKwh>0&&joint.CoolingCircuits.Single().Terminals.Single().DeliveredKwh==0,"R7H4C one physical reversible unit, heating priority");
var coolPriority=jointPlant with {Priority=[GeneratorService.Cooling,GeneratorService.Heating,GeneratorService.Dhw]};
var jointCool=IVANCALC.Eaw.Grasshopper.Runtime.Generation.JointCoupler.Step(JointSnap(coolPriority),1,20,[c1],[cc]);
Check(jointCool.CoolingCircuits.Single().Terminals.Single().DeliveredKwh>0&&jointCool.HeatingCircuits.Single().Terminals.Single().DeliveredKwh==0,"R7H4C cooling priority reverses mode");
var authoredGraph=new MultiEmitterAuthoring.Graph([graph.Circuits[0]],[new("RAD","S1","Heating","RADIATOR","H1",2000,75,65,20,1.3,.7,Hysteresis:1)]);
var authoredProjection=MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1")]);
var authoredSnapshot=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted");
var authoredBoundary=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.TerminalBoundary("RAD/Z1",.2,20,1,1.163);
var authoredPolicy=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.CircuitBoundary("H1",GeneratorSupplyMethod.Fixed,25,75,false);
var canonical=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[authoredBoundary],[authoredPolicy]);
Check(canonical.HeatingCircuits.Single().BranchCelsius==35&&Math.Abs(canonical.HeatingCircuits.Single().Terminals.Single().DeliveredKwh-.2)<1e-7,"R7H4C authored circuit and terminal rating materialized");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[],[authoredPolicy]),"R7H4C missing authored terminal boundary rejected");
Console.WriteLine($"R7H4C FINAL: {n}/{n} PASS");
var plan=new IVANCALC.Eaw.Grasshopper.Goo.EawZoneAssignmentPlan(IsPlaceholder:false){EquipmentAdmissionSnapshot=authoredSnapshot};
Check(Math.Abs(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(plan,1,5,[authoredBoundary],[authoredPolicy]).HeatingCircuits.Single().Terminals.Single().DeliveredKwh-.2)<1e-7,"R7H4C Zone Manager plan overload");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(plan with {EquipmentAdmissionSnapshot=null},1,5,[authoredBoundary],[authoredPolicy]),"R7H4C missing plan admission fails closed");
var curveGraph=authoredGraph with {Circuits=[authoredGraph.Circuits[0] with {SupplyCurve=[new(0,50),new(10,40)]}]};
var curveSnapshot=EquipmentAdmission.Inspect(curveGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted");
Check(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(curveSnapshot,1,5,[authoredBoundary],[authoredPolicy with {Method=GeneratorSupplyMethod.WeatherCompensated}]).HeatingCircuits.Single().BranchCelsius==45,"R7H4C authored weather curve materialized");
var authoredCoolGraph=new MultiEmitterAuthoring.Graph([coolingGraph.Circuits[0]],[new("CEIL","S2","Cooling","COOLING_CEILING","C1",5000,12,17,26,ConvectiveFraction:.5,Hysteresis:1,DewPointProtection:true)]);
var authoredCoolProjection=MultiEmitterAuthoring.Resolve(authoredCoolGraph,[new("Z2","Cooling","S2")]);
var authoredCoolSnapshot=EquipmentAdmission.Inspect(authoredCoolGraph,authoredCoolProjection,[new("PC",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=["C1"]}))],null,[],[],"accepted");
var authoredCoolBoundary=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.TerminalBoundary("CEIL/Z2",.2,26,1,1.163,1.1,14,2);
var authoredCoolPolicy=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.CircuitBoundary("C1",GeneratorSupplyMethod.Fixed,7,25,false,true);
var canonicalCool=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredCoolSnapshot,1,30,[authoredCoolBoundary],[authoredCoolPolicy]);
Check(canonicalCool.CoolingCircuits.Single().BranchCelsius==16&&Math.Abs(canonicalCool.CoolingCircuits.Single().Terminals.Single().DeliveredKwh-.2)<1e-7,"R7H4C authored cooling rating and verified humidity floor");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredCoolSnapshot,1,30,[authoredCoolBoundary with {DewPointCelsius=null}],[authoredCoolPolicy]),"R7H4C missing cooling humidity boundary rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[authoredBoundary with {ExponentOverride=1.5}],[authoredPolicy]),"R7H4C conflicting authored exponent rejected");
Check(!authoredSnapshot.CanUseAcceptedCalculation&&!authoredCoolSnapshot.CanUseAcceptedCalculation,"R7H4C research execution does not promote Calculate");
Console.WriteLine($"R7H4C CANONICAL FINAL: {n}/{n} PASS");

var tank=new PhysicalStorageUnit("ST",StorageKind.HeatingBuffer,StorageService.Heating,500,1,.001163,0,20,10,90,40,55,3,30,30,"Test") {ChargingGeneratorIds=["A"],DischargeCircuitIds=["H1"],ChargeControl=StorageChargeControl.ExternalRequest};
var tankGraph=new MultiEmitterAuthoring.Graph([graph.Circuits[0]],[]);
var tankSnap=EquipmentAdmission.Inspect(tankGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([tank],"Test"),[],[],"accepted");
var prior=new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(40)}};
var stored=H5.Step(tankSnap,1,5,[c1],[],prior,[new("ST",55,4)]);
var sr=stored.Storage["ST"];
Check(Math.Abs(sr.ChargedKwh-4)<1e-8,"R7H5 actual generator charge receipt");
Check(Math.Abs(sr.DeliveredKwh-stored.HeatingCircuits.Single().Terminals.Single().DeliveredKwh)<1e-8,"R7H5 storage terminal closure");
Check(Math.Abs(sr.DeltaStoredKwh-sr.ChargedKwh+sr.DeliveredKwh)<1e-8,"R7H5 heating inventory closure");
Check(prior["ST"].MeanCelsius==40,"R7H5 prior state immutable");
var second=H5.Step(tankSnap,1,5,[c1],[],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",sr.End}},[new("ST",55,0)]);
Check(Math.Abs(second.Storage["ST"].DeltaStoredKwh+second.Storage["ST"].DeliveredKwh)<1e-8,"R7H5 consecutive state continuity");
var low=H5.Step(tankSnap,1,5,[c1],[],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(30)}},[new("ST",55,0)]);
Check(low.Storage["ST"].DeliveredKwh==0&&low.HeatingCircuits.Single().Terminals.Single().UnmetKwh>0,"R7H5 temperature limited discharge");
Reject(()=>H5.Step(tankSnap,1,5,[c1],[],new System.Collections.Generic.Dictionary<string,Store.State>(),[new("ST",55,0)]),"R7H5 missing state rejected");
var coldTank=tank with {Kind=StorageKind.CoolingBuffer,Services=StorageService.Cooling,ChargingGeneratorIds=["CH"],DischargeCircuitIds=["C1"],MinimumCelsius=2,MaximumCelsius=25,InitialCelsius=15,ChargeTargetCelsius=8,VapourTightCondensationProtectionDeclared=true,CondensationProtectionEvidence="Test"};
var coldSnap=EquipmentAdmission.Inspect(new([coolingGraph.Circuits[0]],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=[]}))],new([coldTank],"Test"),[],[],"accepted");
var coldStored=H5.Step(coldSnap,1,30,[],[fixedCold],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(15)}},[new("ST",8,4)]);
var csr=coldStored.Storage["ST"];
Check(Math.Abs(csr.DeltaStoredKwh+csr.ChargedKwh-csr.DeliveredKwh)<1e-8,"R7H5 signed cooling inventory closure");
Check(Math.Abs(csr.DeliveredKwh-coldStored.CoolingCircuits.Single().Terminals.Single().DeliveredKwh)<1e-8,"R7H5 cooling terminal closure");
Console.WriteLine($"R7H5 FINAL: {n}/{n} PASS");

var tank2=tank with {Id="ST2",DischargeCircuitIds=["H2"]};
var fleetSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([tank,tank2],"Test"),[],[],"accepted");
var states=new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(40)},{"ST2",new(40)}};
var fleet=H5.Step(fleetSnap,1,5,[c1,c2 with {BranchSupplyCelsius=35}],[],states,[new("ST",55,8),new("ST2",55,8)]);
Check(Math.Abs(fleet.Storage.Values.Sum(x=>x.ChargedKwh)-10)<1e-8,"R7H5 two tanks share 10 kWh generator budget");
var mixedSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A","H2")))],new([tank],"Test"),[],[],"accepted");
var mixed=H5.Step(mixedSnap,1,5,[c1,c2],[],prior,[new("ST",55,8)]);
Check(Math.Abs(mixed.Storage["ST"].ChargedKwh+mixed.HeatingCircuits.Single(x=>x.Id=="H2").Terminals.Sum(t=>t.DeliveredKwh)-10)<1e-8,"R7H5 direct circuit and tank share capacity");
Reject(()=>H5.Step(mixedSnap,1,5,[c1,c2],[],prior,[new("ST",60,8)]),"R7H5 incompatible charging and direct outlets rejected");
var full=H5.Step(tankSnap,1,5,[c1],[],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(55)}},[new("ST",55,10)]);
Check(full.Storage["ST"].ChargedKwh==0,"R7H5 full tank prevents charging request");
var idleTank=tank with {StandbyUaWPerK=2};
var idleSnap=EquipmentAdmission.Inspect(tankGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([idleTank],"Test"),[],[],"accepted");
var idle=H5.Step(idleSnap,1,5,[c1 with {Terminals=[new("T1",input4 with {RequiredRoomHeatKwh=0})]}],[],prior,[new("ST",55,0)]);
Check(Math.Abs(idle.Storage["ST"].End.MeanCelsius-(20+20*Math.Exp(-.002/tank.CapacityKwhPerK)))<1e-8,"R7H5 idle analytical standby loss");
Console.WriteLine($"R7H5 EXTENDED: {n}/{n} PASS");

Reject(()=>H5.Step(tankSnap,1,5,[c1],[],new System.Collections.Generic.Dictionary<string,Store.State>{{"WRONG",new(40)}},[new("ST",55,0)]),"R7H5 wrong state identity rejected");
var revStore=tank with {ChargingGeneratorIds=["REV"]};
var revSnap=EquipmentAdmission.Inspect(jointGraph,new([],[]),[new("PJ",jointPlant with {Generators=[reversible with {HeatingCircuitIds=[]}]})],new([revStore],"Test"),[],[],"accepted");
var revHour=H5.Step(revSnap,1,20,[c1],[cc],prior,[new("ST",55,4)]);
Check(revHour.Storage["ST"].ChargedKwh>0&&revHour.CoolingCircuits.Single().Terminals.Single().DeliveredKwh==0,"R7H5 reversible unit interlock includes charging");
var revCoolSnap=EquipmentAdmission.Inspect(jointGraph,new([],[]),[new("PJ",coolPriority with {Generators=[reversible with {HeatingCircuitIds=[]}]})],new([revStore],"Test"),[],[],"accepted");
var revCoolHour=H5.Step(revCoolSnap,1,20,[c1],[cc],prior,[new("ST",55,4)]);
Check(revCoolHour.Storage["ST"].ChargedKwh==0&&revCoolHour.CoolingCircuits.Single().Terminals.Single().DeliveredKwh>0,"R7H5 cooling priority prevents simultaneous heating charge");
Console.WriteLine($"R7H5 FINAL QUALIFICATION: {n}/{n} PASS");

var sharedTank=tank with {DischargeCircuitIds=["H1","H2"],MaxDischargeKw=5};
var sharedTankSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([sharedTank],"Test"),[],[],"accepted");
var hotPrior=new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(65)}};
var sharedHour=H5.Step(sharedTankSnap,1,5,[c1,c2 with {Priority=-1}],[],hotPrior,[new("ST",75,0)]);
Check(Math.Abs(sharedHour.Storage["ST"].DeliveredKwh-5)<1e-8,"R7H5B aggregate discharge power");
Check(sharedHour.Storage["ST"].BranchDeliveryKwh["H2"]==5&&sharedHour.Storage["ST"].BranchDeliveryKwh["H1"]==0,"R7H5B priority allocation");
Check(Math.Abs(sharedHour.HeatingCircuits.Sum(x=>x.Terminals.Sum(t=>t.DeliveredKwh))-5)<1e-8,"R7H5B multibranch terminal closure");
var reverseOrder=H5.Step(sharedTankSnap,1,5,[c2 with {Priority=-1},c1],[],hotPrior,[new("ST",75,0)]);
Check(reverseOrder.Storage["ST"].BranchDeliveryKwh["H2"]==5,"R7H5B order-independent request enumeration");
var tempShared=H5.Step(sharedTankSnap,1,5,[c1,c2 with {Priority=-1}],[],prior,[new("ST",75,0)]);
Check(tempShared.Storage["ST"].BranchDeliveryKwh["H2"]==0&&tempShared.Storage["ST"].BranchDeliveryKwh["H1"]>0,"R7H5B temperature-limited high branch leaves low branch available");
var dhwTank=tank with {Id="D1",Kind=StorageKind.DhwCylinder,Services=StorageService.Dhw,DischargeCircuitIds=[],InitialCelsius=60,ChargeTargetCelsius=65};
var dhwGen=Unit("A") with {Services=GeneratorService.Dhw};
var dhwSnap=EquipmentAdmission.Inspect(new([],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,dhwGen))],new([dhwTank],"Test"),[],[],"accepted");
var dhwPrior=new System.Collections.Generic.Dictionary<string,Store.State>{{"D1",new(60)}};
var dhwHour=H5.Step(dhwSnap,1,5,[],[],dhwPrior,[new("D1",65,2)],[new("D1",100,10,45)]);
Check(Math.Abs(dhwHour.Storage["D1"].ChargedKwh-2)<1e-8,"R7H5B actual DHW generation receipt");
Check(Math.Abs(dhwHour.DhwDeliveredLitres["D1"]-100)<1e-8,"R7H5B DHW tap volume");
Check(Math.Abs(dhwHour.Storage["D1"].DeliveredKwh-4.0705)<1e-8,"R7H5B DHW useful enthalpy");
Check(Math.Abs(dhwHour.Storage["D1"].DeltaStoredKwh-2+4.0705)<1e-8,"R7H5B DHW inventory closure");
Reject(()=>H5.Step(dhwSnap,1,5,[],[],dhwPrior,[new("D1",65,2)]),"R7H5B missing potable water boundary");
Console.WriteLine($"R7H5B FINAL: {n}/{n} PASS");
var dhwGenOnly=EquipmentAdmission.Inspect(new([],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,dhwGen with {DhwStorageId="D1"}))],new([dhwTank with {ChargingGeneratorIds=[]}],"Test"),[],[],"accepted");
Check(Math.Abs(H5.Step(dhwGenOnly,1,5,[],[],dhwPrior,[new("D1",65,2)],[new("D1",100,10,45)]).Storage["D1"].ChargedKwh-2)<1e-8,"R7H5B canonical generator-side DHW link");
var coldDraw=H5.Step(dhwSnap,1,5,[],[],new System.Collections.Generic.Dictionary<string,Store.State>{{"D1",new(40)}},[new("D1",65,0)],[new("D1",100,10,45)]);
Check(coldDraw.DhwDeliveredLitres["D1"]==0&&Math.Abs(coldDraw.Storage["D1"].UnmetDeliveryKwh-4.0705)<1e-8,"R7H5B DHW below delivery temperature");
var sharedCold=coldTank with {DischargeCircuitIds=["C1","C2"],MaxDischargeKw=1};
var sharedColdSnap=EquipmentAdmission.Inspect(coolingGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=[]}))],new([sharedCold],"Test"),[],[],"accepted");
var sharedColdHour=H5.Step(sharedColdSnap,1,30,[],[fixedCold,warm with {Priority=-1}],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(8)}},[new("ST",6,0)]);
Check(Math.Abs(sharedColdHour.Storage["ST"].DeliveredKwh-1)<1e-8&&sharedColdHour.Storage["ST"].BranchDeliveryKwh["C2"]==1,"R7H5B cooling branches share discharge power");
Check(Math.Abs(sharedColdHour.Storage["ST"].DeltaStoredKwh-1)<1e-8,"R7H5B shared cooling signed closure");
var unsupportedSnap=EquipmentAdmission.Inspect(tankGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([tank with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer}],"Test"),[],[],"accepted");
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1],[],prior,[new("ST",55,0)]),"R7H5B unqualified four-port hydraulics rejected");
Console.WriteLine($"R7H5B FINAL QUALIFICATION: {n}/{n} PASS");
Reject(()=>H5.Step(sharedTankSnap,1,5,[c1 with {HeaderMixerPresent=false},c2 with {BranchSupplyCelsius=35}],[],hotPrior,[new("ST",75,0)]),"R7H5B missing hot storage branch mixer rejected");
Reject(()=>H5.Step(sharedColdSnap,1,30,[],[fixedCold,warm with {Priority=-1,ColdHeaderCondensationProtected=false}],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(8)}},[new("ST",6,0)]),"R7H5B unprotected storage cold header rejected");
Console.WriteLine($"R7H5B FINAL SAFETY QUALIFICATION: {n}/{n} PASS");

// R7H5B2: explicit mass-flow / time boundary and finite-UA primary coil.
var fourTank=tank with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer};
var four=Store.FourPortFixedFlows(fourTank,40,1,200,60,100,25);
var expectedFourEq=(200*60d+100*25)/300;
Check(Math.Abs(four.EndCelsius-(expectedFourEq+(40-expectedFourEq)*Math.Exp(-300d/500)))<1e-10,"R7H5B2 simultaneous unequal four-port flows analytical temperature");
Check(Math.Abs(four.PrimaryKwh-four.SecondaryKwh+four.AmbientKwh-fourTank.CapacityKwhPerK*(four.EndCelsius-40))<1e-10,"R7H5B2 simultaneous four-port first law");
var eqFour=Store.FourPortFixedFlows(fourTank,40,1,200,50,200,30);
Check(Math.Abs(eqFour.EndCelsius-40)<1e-10&&Math.Abs(eqFour.PrimaryKwh-eqFour.SecondaryKwh)<1e-10,"R7H5B2 equal-flow stationary inventory");
var fourIdle=Store.FourPortFixedFlows(fourTank with {StandbyUaWPerK=2},40,1,0,55,0,25);
Check(Math.Abs(fourIdle.EndCelsius-(20+20*Math.Exp(-.002/fourTank.CapacityKwhPerK)))<1e-10,"R7H5B2 fixed-flow idle ambient limit");
var fourCold=Store.FourPortFixedFlows(coldTank with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer},15,1,200,6,100,20);
Check(fourCold.PrimaryKwh>0&&fourCold.SecondaryKwh>0&&Math.Abs(-fourCold.PrimaryKwh+fourCold.SecondaryKwh+fourCold.AmbientKwh-coldTank.CapacityKwhPerK*(fourCold.EndCelsius-15))<1e-8,"R7H5B2 simultaneous cooling signed closure");
var fourSchedule=new Store.FlowSchedule(200,.4,[new("H1",.6,2000)]);
var fourBoundary=new H5.Boundary("ST",55,8){HydraulicSchedule=fourSchedule};
var fourHour=H5.Step(unsupportedSnap,1,5,[c1],[],prior,[fourBoundary]);
var fr=fourHour.Storage["ST"];var fp=fr.Hydraulics!.Primary;var fs=fr.Hydraulics.Secondary["H1"];
Check(Math.Abs(fr.ChargedKwh-fourTank.CapacityKwhPerK*15*(1-Math.Exp(-200d*.4/500)))<1e-9,"R7H5B2 finite primary flow limits actual dispatched charging");
Check(Math.Abs(fr.ChargedKwh-fp.MassKg*tank.WaterHeatCapacityKwhPerKgK*(fp.InletCelsius-fp.OutletCelsius))<1e-9&&fp.Hours<=.4+1e-9,"R7H5B2 primary mass enthalpy and time closure");
Check(fr.DeliveredKwh>0&&Math.Abs(fr.DeliveredKwh-fs.TankMassKg*tank.WaterHeatCapacityKwhPerKgK*(fs.MeanTankOutletCelsius-fs.ReturnCelsius))<1e-9,"R7H5B2 secondary tank-side enthalpy closure");
Check(Math.Abs(fs.BranchMassKg-fs.TankMassKg-fs.RecirculatedMassKg)<1e-9&&Math.Abs(fr.DeliveredKwh-fs.BranchMassKg*tank.WaterHeatCapacityKwhPerKgK*(35-fs.ReturnCelsius))<1e-9,"R7H5B2 branch mixing mass and enthalpy closure");
Check(Math.Abs(fr.DeliveredKwh-fourHour.HeatingCircuits.Single().Terminals.Single().DeliveredKwh)<1e-9&&Math.Abs(fr.ResidualKwh)<1e-9,"R7H5B2 generator tank terminal ledger closure");
Check(fs.Hours<=.6+1e-9&&fs.PeakTankMassFlowKgPerHour<=2000&&Math.Abs(fs.Hours-fourHour.HeatingCircuits.Single().Terminals.Single().OnHours)<1e-9,"R7H5B2 physical terminal duty and flow window");
var zeroSecondary=H5.Step(unsupportedSnap,1,5,[c1],[],prior,[fourBoundary with {HydraulicSchedule=fourSchedule with {Branches=[new("H1",.6,0)]}}]);
Check(zeroSecondary.Storage["ST"].DeliveredKwh==0&&zeroSecondary.HeatingCircuits.Single().Terminals.Single().UnmetKwh>0,"R7H5B2 zero secondary flow prevents fictitious heat");
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1],[],prior,[fourBoundary with {HydraulicSchedule=fourSchedule with {ChargeHours=.5}}]),"R7H5B2 overlapping charge/discharge windows rejected");
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1],[],prior,[fourBoundary with {HydraulicSchedule=fourSchedule with {Branches=[new("wrong",.6,2000)]}}]),"R7H5B2 missing physical branch window rejected");
var hxTank=dhwTank with {HydraulicTopology=StorageHydraulicTopology.IndirectHeatExchanger,HeatExchangerUaWPerK=300,MinimumExchangerApproachK=2};
var hxSnap=EquipmentAdmission.Inspect(new([],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,dhwGen))],new([hxTank],"Test"),[],[],"accepted");
var hxBoundary=new H5.Boundary("D1",75,8){HydraulicSchedule=new(200,.5,[new("D1",.5,0)])};
var hxHour=H5.Step(hxSnap,1,5,[],[],dhwPrior,[hxBoundary],[new("D1",100,10,45)]);
var hx=hxHour.Storage["D1"];var hxP=hx.Hydraulics!.Primary;var conductance=200*.001163*(1-Math.Exp(-.3/(200*.001163)));
Check(Math.Abs(hx.ChargedKwh-hxTank.CapacityKwhPerK*15*(1-Math.Exp(-conductance*.5/hxTank.CapacityKwhPerK)))<1e-9,"R7H5B2 finite-UA indirect coil analytic transient");
Check(Math.Abs(hx.ChargedKwh-hxP.MassKg*tank.WaterHeatCapacityKwhPerKgK*(75-hxP.OutletCelsius))<1e-9&&hxP.OutletCelsius>60&&hxP.OutletCelsius<75,"R7H5B2 indirect primary mass and enthalpy receipt");
Check(Math.Abs(hxHour.DhwDeliveredLitres["D1"]-100)<1e-9&&Math.Abs(hx.DeltaStoredKwh-hx.ChargedKwh+hx.DeliveredKwh)<1e-9,"R7H5B2 indirect DHW inventory and draw closure");
var pinchSnap=EquipmentAdmission.Inspect(new([],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,dhwGen))],new([hxTank with {MinimumExchangerApproachK=10}],"Test"),[],[],"accepted");
var pinch=H5.Step(pinchSnap,1,5,[],[],dhwPrior,[hxBoundary],[new("D1",0,10,45)]);
Check(pinch.Storage["D1"].ChargedKwh==0&&pinch.Storage["D1"].Hydraulics!.Primary.MassKg==0,"R7H5B2 exchanger pinch prevents impossible charging");
var highFlow=fourBoundary with {HydraulicSchedule=fourSchedule with {PrimaryMassFlowKgPerHour=1000}};
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1],[],prior,[highFlow]),"R7H5B2 instantaneous generator overload rejected even if hourly energy fits");
Console.WriteLine($"R7H5B2 FINAL: {n}/{n} PASS");
var advancedCold=coldTank with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer};
var advancedColdSnap=EquipmentAdmission.Inspect(new([coolingGraph.Circuits[0]],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=[]}))],new([advancedCold],"Test"),[],[],"accepted");
var advancedColdHour=H5.Step(advancedColdSnap,1,30,[],[fixedCold],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(8)}},[new("ST",6,4){HydraulicSchedule=new(200,.3,[new("C1",.7,2000)])}]);
var ac=advancedColdHour.Storage["ST"];var acs=ac.Hydraulics!.Secondary["C1"];
Check(ac.ChargedKwh>0&&ac.DeliveredKwh>0&&Math.Abs(ac.DeltaStoredKwh+ac.ChargedKwh-ac.DeliveredKwh)<1e-9,"R7H5B2 integrated cold four-port inventory closure");
Check(Math.Abs(ac.DeliveredKwh-acs.TankMassKg*tank.WaterHeatCapacityKwhPerKgK*(acs.ReturnCelsius-acs.MeanTankOutletCelsius))<1e-9,"R7H5B2 cold secondary signed flow closure");
var advancedMulti=sharedTank with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer,MaxDischargeKw=30};
var advancedMultiSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([advancedMulti],"Test"),[],[],"accepted");
var advancedMultiHour=H5.Step(advancedMultiSnap,1,5,[c1,c2],[],hotPrior,[new("ST",75,0){HydraulicSchedule=new(0,0,[new("H1",.5,2000),new("H2",.5,2000)])}]);
Check(advancedMultiHour.Storage["ST"].Hydraulics!.Secondary.Count==2&&Math.Abs(advancedMultiHour.Storage["ST"].ResidualKwh)<1e-9,"R7H5B2 two regulated branches use one physical inventory and disjoint windows");
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1 with {Terminals=[new("T1",input4),new("T2",input4)]}],[],prior,[fourBoundary]),"R7H5B2 unresolved concurrent active terminals rejected");
Reject(()=>H5.Step(tankSnap,1,5,[c1],[],prior,[fourBoundary]),"R7H5B2 direct topology cannot silently adopt advanced flow schedule");
Reject(()=>H5.Step(unsupportedSnap,1,5,[c1 with {Terminals=[new("T1",input4 with {WaterVolumetricHeatCapacityKwhPerM3K=1.0})]}],[],prior,[fourBoundary]),"R7H5B2 incompatible loop fluid heat capacity rejected");
Console.WriteLine($"R7H5B2 FINAL SAFETY: {n}/{n} PASS");
var coldHx=advancedCold with {HydraulicTopology=StorageHydraulicTopology.IndirectHeatExchanger,HeatExchangerUaWPerK=200,MinimumExchangerApproachK=.5};
var coldHxSnap=EquipmentAdmission.Inspect(new([coolingGraph.Circuits[0]],[]),new([],[]),[new("P",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=[]}))],new([coldHx],"Test"),[],[],"accepted");
var coldHxHour=H5.Step(coldHxSnap,1,30,[],[fixedCold],new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(8)}},[new("ST",4,4){HydraulicSchedule=new(200,.3,[new("C1",.7,2000)])}]);
var cx=coldHxHour.Storage["ST"];var cxp=cx.Hydraulics!.Primary;
Check(cx.ChargedKwh>0&&cx.DeliveredKwh>0&&Math.Abs(cx.ChargedKwh-cxp.MassKg*tank.WaterHeatCapacityKwhPerKgK*(cxp.OutletCelsius-cxp.InletCelsius))<1e-9&&Math.Abs(cx.ResidualKwh)<1e-9,"R7H5B2 indirect chilled-water charging signed enthalpy closure");
var withUa=Store.FourPortFixedFlows(fourTank with {StandbyUaWPerK=2},40,1,200,60,100,25);
var halfUa=Store.FourPortFixedFlows(fourTank with {StandbyUaWPerK=2},40,.5,200,60,100,25);
var secondUa=Store.FourPortFixedFlows(fourTank with {StandbyUaWPerK=2},halfUa.EndCelsius,.5,200,60,100,25);
Check(Math.Abs(withUa.EndCelsius-secondUa.EndCelsius)<1e-10&&Math.Abs(withUa.PrimaryKwh-halfUa.PrimaryKwh-secondUa.PrimaryKwh)<1e-10&&Math.Abs(withUa.AmbientKwh-halfUa.AmbientKwh-secondUa.AmbientKwh)<1e-10,"R7H5B2 simultaneous fixed-flow timestep subdivision invariance");
Console.WriteLine($"R7H5B2 FINAL EXTENDED: {n}/{n} PASS");

// R7H5B3: simultaneous constant-power variable-flow research path.
var b3Boundary=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Boundary("ST",55,4,1000,[new("H1",2000)]);
var b3Step=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Substep(.25,5,[c1 with {Terminals=[new("T1",input4 with {RequiredRoomHeatKwh=2,StepHours=.25,AvailableOnHours=.25})]}],[],[b3Boundary]);
var b3=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(unsupportedSnap,prior,b3Step);
var b3r=b3.Storage["ST"];
Check(b3r.ChargedKwh>0&&b3r.DeliveredKwh>0,"R7H5B3 simultaneous positive charge and discharge in same substep");
Check(Math.Abs(b3r.ChargedKwh-1)<1e-9&&Math.Abs(b3r.DeltaStoredKwh-b3r.ChargedKwh+b3r.DeliveredKwh)<1e-9,"R7H5B3 actual generation receipt and hot first law");
Check(b3r.PeakPrimaryKgPerHour<=1000&&b3r.Branches.Single().PeakTankKgPerHour<=2000&&b3r.Branches.Single().PeakTankKgPerHour<=b3r.Branches.Single().PeakBranchKgPerHour,"R7H5B3 peak flow and mixing constraints");
Check(Math.Abs(b3r.DeliveredKwh-b3.Heating.Single().Terminals.Single().DeliveredKwh)<1e-9,"R7H5B3 terminal energy receipt");
var b3run=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Run(unsupportedSnap,prior,[b3Step,b3Step]);
Check(Math.Abs(tank.CapacityKwhPerK*(b3run.End["ST"].MeanCelsius-40)-b3run.Steps.Sum(s=>s.Storage["ST"].DeltaStoredKwh))<1e-9&&prior["ST"].MeanCelsius==40,"R7H5B3 transactional multi-substep state continuity");
var b3zero=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(unsupportedSnap,prior,b3Step with {Storage=[b3Boundary with {MaxPrimaryKgPerHour=0,Branches=[new("H1",0)]}]});
Check(b3zero.Storage["ST"].ChargedKwh==0&&b3zero.Storage["ST"].DeliveredKwh==0&&b3zero.Storage["ST"].End.MeanCelsius==40,"R7H5B3 zero hydraulic flows prevent fictitious energy");
var b3coldStep=b3Step with {OutdoorCelsius=30,Heating=[],Cooling=[fixedCold with {Terminals=[ct with {DemandKwh=.5,AvailableOnHours=.25}]}],Storage=[new("ST",6,2,1000,[new("C1",2000)])]};
var b3cold=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(advancedColdSnap,new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(10)}},b3coldStep).Storage["ST"];
Check(b3cold.ChargedKwh>0&&b3cold.DeliveredKwh>0&&Math.Abs(b3cold.DeltaStoredKwh+b3cold.ChargedKwh-b3cold.DeliveredKwh)<1e-9,"R7H5B3 simultaneous cold signed inventory");
var b3mixedSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A","H2")))],new([fourTank],"Test"),[],[],"accepted");
var directInput=input4 with {RequiredRoomHeatKwh=10,StepHours=.25,AvailableOnHours=.25};
var b3mixedStep=b3Step with {Heating=[b3Step.Heating[0],c2 with {Priority=-1,Terminals=[new("T2",directInput)]}],Storage=[b3Boundary with {RequestedChargeKw=10}]};
var b3mixed=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3mixedSnap,prior,b3mixedStep);
Check(b3mixed.Storage["ST"].ChargedKwh>0&&b3mixed.Heating.Single(c=>c.Id=="H2").Terminals.Single().DeliveredKwh>0&&Math.Abs(b3mixed.Generation.Plants.Sum(p=>p.Generation.Units.Sum(u=>u.HeatingKwh))-2.5)<1e-8,"R7H5B3 direct and simultaneous storage share instantaneous capacity");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3mixedSnap,prior,b3mixedStep with {Storage=[b3Boundary with {ChargeOutletCelsius=60}]}),"R7H5B3 incompatible shared outlet rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(tankSnap,prior,b3Step),"R7H5B3 incompatible topology rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(unsupportedSnap,prior,b3Step with {Heating=[b3Step.Heating[0] with {HeaderMixerPresent=false}]}),"R7H5B3 undeclared variable supply mixer rejected");
var b3uaSnap=EquipmentAdmission.Inspect(tankGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([fourTank with {StandbyUaWPerK=2}],"Test"),[],[],"accepted");
var b3ua=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3uaSnap,prior,b3Step).Storage["ST"];
Check(b3ua.AmbientGainKwh<0&&Math.Abs(b3ua.ResidualKwh)<1e-9,"R7H5B3 exact ambient exchange independently closed");
Console.WriteLine($"R7H5B3 FINAL: {n}/{n} PASS");
var b3Unit=Unit("A");var b3Mod=b3Unit with {HeatingPerformance=b3Unit.HeatingPerformance! with {MinimumModulationFraction=.3,PartLoadFactors=[new(.3,.8),new(1,1)],AuxiliaryKw=.2,AuxiliaryDeviceId="AUX"}};
var b3FleetSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,b3Mod))],new([fourTank,fourTank with {Id="ST2",DischargeCircuitIds=["H2"]}],"Test"),[],[],"accepted");
var fleetStep=b3Step with {Heating=[b3Step.Heating[0],b3Step.Heating[0] with {Id="H2",Terminals=[new("T2",b3Step.Heating[0].Terminals[0].Input)]}],Storage=[b3Boundary with {RequestedChargeKw=2},new("ST2",55,2,1000,[new("H2",2000)])]};
var b3fleet=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3FleetSnap,states,fleetStep);
Check(b3fleet.Storage.Values.All(r=>Math.Abs(r.ChargedKwh-.5)<1e-9&&r.DeliveredKwh>0),"R7H5B3 two simultaneous buffers aggregate minimum modulation");
Check(Math.Abs(b3fleet.Generation.Plants.Single().Generation.TotalCarrierInputKwh-(1/(4*(.8+.2*.1/.7))+.2*.25))<1e-8,"R7H5B3 aggregate COP and auxiliary energy once per substep");
var b3revSnap=EquipmentAdmission.Inspect(jointGraph,new([],[]),[new("PJ",jointPlant with {Generators=[reversible with {HeatingCircuitIds=[]}]})],new([fourTank with {ChargingGeneratorIds=["REV"]}],"Test"),[],[],"accepted");
var coolDirect=cc with {Terminals=[ct with {DemandKwh=10,AvailableOnHours=.25}]};
var b3revStep=b3Step with {Cooling=[coolDirect]};
var b3rev=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3revSnap,prior,b3revStep);
Check(b3rev.Storage["ST"].ChargedKwh>0&&b3rev.Cooling.Single().Terminals.Single().DeliveredKwh==0,"R7H5B3 reversible mode interlock includes simultaneous charging");
var b3change=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Run(b3revSnap,prior,[b3revStep,b3revStep with {Storage=[b3Boundary with {RequestedChargeKw=0}]}]);
Check(b3change.Steps[1].Storage["ST"].ChargedKwh==0&&b3change.Steps[1].Cooling.Single().Terminals.Single().DeliveredKwh>0,"R7H5B3 reversible changeover between explicit substeps");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3revSnap,prior,b3revStep with {Cooling=[coolDirect with {Terminals=[ct with {DemandKwh=.01,AvailableOnHours=.25}]}],Storage=[b3Boundary with {RequestedChargeKw=0}]}),"R7H5B3 direct cycling requires explicit time schedule");
var b3multiStep=b3Step with {Heating=[b3Step.Heating[0],c2 with {Terminals=[new("T2",directInput)]}],Storage=[new("ST",75,3,1000,[new("H1",2000),new("H2",2000)])]};
var b3multiSnap=EquipmentAdmission.Inspect(graph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([advancedMulti with {ChargeTargetCelsius=75}],"Test"),[],[],"accepted");
var b3multi=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(b3multiSnap,hotPrior,b3multiStep).Storage["ST"];
Check(b3multi.ChargedKwh>0&&b3multi.Branches.Count==2&&Math.Abs(b3multi.Branches.Sum(b=>b.DeliveredKwh)-b3multi.DeliveredKwh)<1e-9,"R7H5B3 multiple simultaneous regulated secondary branches");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(advancedColdSnap,new System.Collections.Generic.Dictionary<string,Store.State>{{"ST",new(10)}},b3coldStep with {Cooling=[b3coldStep.Cooling[0] with {ColdHeaderCondensationProtected=false}]}),"R7H5B3 cold buffer header condensation protection required");
var b3idle=b3Step with {Heating=[b3Step.Heating[0] with {Terminals=[new("T1",b3Step.Heating[0].Terminals[0].Input with {RequiredRoomHeatKwh=0})]}],Storage=[b3Boundary with {RequestedChargeKw=0}]};
var b3idleR=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Run(b3uaSnap,prior,[b3idle,b3idle,b3idle,b3idle]);
Check(Math.Abs(b3idleR.End["ST"].MeanCelsius-(20+20*Math.Exp(-.002/tank.CapacityKwhPerK)))<1e-9,"R7H5B3 exact standby subdivision invariance");
Console.WriteLine($"R7H5B3 EXTENDED: {n}/{n} PASS");
var lowPeakSnap=EquipmentAdmission.Inspect(tankGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([fourTank with {MaxDischargeKw=.1}],"Test"),[],[],"accepted");
var lowPeak=IVANCALC.Eaw.Grasshopper.Runtime.Generation.SubhourCoupler.Step(lowPeakSnap,prior,b3Step);
Check(lowPeak.Storage["ST"].DeliveredKwh==0&&lowPeak.Heating.Single().Terminals.Single().UnmetKwh>0,"R7H5B3 insufficient instantaneous discharge power cannot be hidden by duty averaging");
Console.WriteLine(FormattableString.Invariant($"R7H5B3 HOT EXAMPLE charge={b3r.ChargedKwh:F9} discharge={b3r.DeliveredKwh:F9} endC={b3r.End.MeanCelsius:F9} peakPrimaryKgH={b3r.PeakPrimaryKgPerHour:F9} peakSecondaryKgH={b3r.Branches.Single().PeakTankKgPerHour:F9} residual={b3r.ResidualKwh:G17}"));
Console.WriteLine($"R7H5B3 FINAL QUALIFICATION: {n}/{n} PASS");
// R7H5C canonical hourly transaction: one immutable state and opposite-signed ambient receipt.
var cTank=fourTank with {StandbyUaWPerK=2,ChargeControl=StorageChargeControl.TemperatureHysteresis};
var cSnap=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P",Plant(GeneratorArrangement.Independent,Unit("A")))],new([cTank],"Test"),[],[],"accepted");
var cInitial=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Initialize(cSnap);
var cStep=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Substep(.25,5,[authoredBoundary with {DemandKwh=0,AvailableOnHours=.25}],[authoredPolicy with {HeaderMixerPresent=true}],[new("ST",55,0,MaxPrimaryKgPerHour:1000,Branches:[new("H1",2000)])],new System.Collections.Generic.Dictionary<string,double>{{"Z1",22}},[new("ST","Z1",null,"Test location")],IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Execution.SimultaneousFourPort);
var cTrial=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cStep,cStep,cStep,cStep]);
var expectedC=22+18*Math.Exp(-.002/cTank.CapacityKwhPerK);
Check(Math.Abs(cTrial.Next.Tanks["ST"].MeanCelsius-expectedC)<1e-9,"R7H5C zone ambient replaces authored fixed temperature and integrates four substeps");
Check(Math.Abs(cTrial.ZoneHeatKwh["Z1"]-cTank.CapacityKwhPerK*(40-expectedC))<1e-9&&cTrial.ExternalHeatKwh==0,"R7H5C recovered zone gain closes storage loss exactly once");
Check(cInitial.Tanks["ST"].MeanCelsius==40&&cInitial.NextHour==0&&cTrial.Next.NextHour==1,"R7H5C trial immutable predecessor and next hour");
var cRetry=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cStep,cStep,cStep,cStep]);
Check(cRetry.Next.Tanks["ST"]==cTrial.Next.Tanks["ST"]&&cRetry.ZoneHeatKwh["Z1"]==cTrial.ZoneHeatKwh["Z1"],"R7H5C deterministic repeated trial");
var cNext=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cTrial.Next,1,[cStep,cStep,cStep,cStep]);
Check(Math.Abs(cNext.Next.Tanks["ST"].MeanCelsius-(22+18*Math.Exp(-.004/cTank.CapacityKwhPerK)))<1e-9,"R7H5C consecutive canonical hour continuity");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cTrial.Next,0,[cStep,cStep,cStep,cStep]),"R7H5C stale hour rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cStep]),"R7H5C incomplete hourly schedule rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cStep,cStep,cStep,cStep with {AmbientBoundaries=[new("ST","missing",null,"Test")]}]),"R7H5C failed last substep rejects entire trial");
Check(cInitial.Tanks["ST"].MeanCelsius==40,"R7H5C failed trial leaves predecessor unchanged");
var cExternal=cStep with {AmbientBoundaries=[new("ST",null,22,"Outside thermal domain")]};
var cExt=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cExternal,cExternal,cExternal,cExternal]);
Check(cExt.ZoneHeatKwh.Count==0&&Math.Abs(cExt.ExternalHeatKwh-cTrial.ZoneHeatKwh["Z1"])<1e-10,"R7H5C external heat separately routed");
var cAuto=cStep with {Controls=[cStep.Controls[0] with {RequestedChargeKw=null}]};
var cAutoR=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cInitial,0,[cAuto,cAuto,cAuto,cAuto]);
Check(cAutoR.Steps.Sum(s=>s.Simultaneous!.Storage["ST"].ChargedKwh)>0,"R7H5C authored hysteresis automatically requests available charge");
var cDhwStep=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Substep(1,5,[],[],[new("D1",65,2)],new System.Collections.Generic.Dictionary<string,double>(),[new("D1",null,20,"Test")],IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Execution.Sequential,[new("D1",100,10,45)]);
var cDhwInitial=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Initialize(dhwSnap);
var cDhw=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(dhwSnap,cDhwInitial,0,[cDhwStep]);
Check(Math.Abs(cDhw.Steps.Single().Sequential!.DhwDeliveredLitres["D1"]-100)<1e-9,"R7H5C sequential DHW canonical state integration");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(dhwSnap,cDhwInitial,0,[cDhwStep with {Controls=[new("D1",65)]}]),"R7H5C external request cannot be inferred");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cSnap,cDhwInitial,0,[cStep,cStep,cStep,cStep]),"R7H5C mismatched model state rejected");
var cColdTank=coldTank with {StandbyUaWPerK=2,HydraulicTopology=StorageHydraulicTopology.FourPortBuffer,InitialCelsius=10};
var cColdSnap=EquipmentAdmission.Inspect(authoredCoolGraph,authoredCoolProjection,[new("PC",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=[]}))],new([cColdTank],"Test"),[],[],"accepted");
var cColdStep=cStep with {OutdoorCelsius=30,Terminals=[authoredCoolBoundary with {DemandKwh=0,AvailableOnHours=.25}],Circuits=[authoredCoolPolicy with {HeaderMixerPresent=true}],Controls=[new("ST",6,0,MaxPrimaryKgPerHour:1000,Branches:[new("C1",2000)])],ZoneCelsius=new System.Collections.Generic.Dictionary<string,double>{{"Z2",26}},AmbientBoundaries=[new("ST","Z2",null,"Test location")]};
var cCold=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Evaluate(cColdSnap,IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour.Initialize(cColdSnap),0,[cColdStep,cColdStep,cColdStep,cColdStep]);
Check(cCold.ZoneHeatKwh["Z2"]<0&&Math.Abs(cCold.ZoneHeatKwh["Z2"]+cColdTank.CapacityKwhPerK*(cCold.Next.Tanks["ST"].MeanCelsius-10))<1e-9,"R7H5C chilled tank heat absorption is negative zone gain");
Console.WriteLine($"R7H5C FINAL: {n}/{n} PASS");

// R7H6A end-to-end actual ISO matrix, two zones and one physically unique interzone wall.
Iso52016HourlySolverInput H6Zone(string id,double maxHeat)
{
    var iz=new Iso52016ElementInput("IZ-"+id,Iso52016ElementKind.OpaqueInterzone,15,1,null,300000,Iso52016MassDistributionClass.D,0,0,4,4,16,4,.5,"IZ");
    var ext=iz with {ElementId="EXT-"+id,Kind=Iso52016ElementKind.OpaqueExterior,AreaSquareMetres=20,SolarOrientationId="S"};
    var boundary=new Iso52016HourlyBoundaryInput([3600d,3600d],[5d,5d],[5d,5d],[20d,20d],[0d,0d],[20d,20d],[26d,26d],
        new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{0d,0d}}},[1,1],new Dictionary<string,IReadOnlyList<double>>{{iz.ElementId,new[]{20d,20d}}});
    return new(new Iso52016ZoneInput(id,100,100000,6,.4,.1,.7,.5,maxHeat,0,0),[ext,iz],boundary,0,2,20,Iso52016Standard.Source("6.5/Annex D"));
}
var h6zones=new[]{H6Zone("Z1",2000),H6Zone("Z2",0)};
var h6walls=new[]{new Iso52016SharedInterzoneNetwork.Wall("W12","Z1","Z2",15,1,300000)};
IReadOnlyList<IReadOnlyList<Canon.Substep>> h6schedule=new IReadOnlyList<Canon.Substep>[] {new[]{cStep,cStep,cStep,cStep},new[]{cStep,cStep,cStep,cStep}};
var h6weights=new Dictionary<string,double>{{"RAD/Z1",1}};var h6fractions=new Dictionary<string,double>{{"ST",.6}};
var h6=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions);
Check(h6.Thermal.Hours.Count==2&&h6.Hours.Count==2&&h6.FinalState.NextHour==2,"R7H6A actual matrix and plant accept exactly two hours");
Check(h6.Thermal.CoupledIterationsByHour.All(x=>x>1)&&h6.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"R7H6A global convergence and envelope first law");
for(int hourIndex=0;hourIndex<2;hourIndex++)
{
    var thermal=h6.Thermal.Hours[hourIndex];var physical=h6.Hours[hourIndex];
    var actual=physical.Steps.Sum(s=>s.Simultaneous!.Heating.SelectMany(c=>c.Terminals).Sum(t=>t.DeliveredKwh))*1000;
    Check(actual>0&&Math.Abs(actual-thermal.DeliveredHvacWatts["Z1"])<1e-9&&thermal.DeliveredHvacWatts["Z2"]==0,"R7H6A actual terminal heat replaces ideal load "+hourIndex);
    Check(physical.ZoneHeatKwh["Z1"]>0&&Math.Abs(physical.Steps[0].Ambient.Single().AmbientCelsius-thermal.AirTemperatureCelsius["Z1"])<1e-4,"R7H6A signed loss and converged indoor ambient "+hourIndex);
}
Check(ReferenceEquals(h6.Hours[0].Next,h6.Hours[1].Previous)&&cInitial.NextHour==0&&cInitial.Tanks["ST"].MeanCelsius==40,"R7H6A immutable previous state and accepted continuity");
var h6repeat=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions);
Check(h6repeat.FinalState.Tanks["ST"]==h6.FinalState.Tanks["ST"]&&h6repeat.Thermal.Hours[1].AirTemperatureCelsius["Z2"]==h6.Thermal.Hours[1].AirTemperatureCelsius["Z2"],"R7H6A deterministic repeated run");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12)),"R7H6A nonconvergence rejects entire run");
Check(cInitial.NextHour==0&&cInitial.Tanks["ST"].MeanCelsius==40,"R7H6A rejected run leaves input unchanged");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,new Dictionary<string,double>{{"RAD/Z1",.5}},h6fractions),"R7H6A invalid allocation rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,new Dictionary<string,double>()),"R7H6A missing gain partition rejected");
Console.WriteLine($"R7H6A FINAL: {n}/{n} PASS");

var h6Active=H6.Calculate(cSnap,cInitial,h6zones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{cAuto,cAuto,cAuto,cAuto},new[]{cAuto,cAuto,cAuto,cAuto}},h6weights,h6fractions);
Check(h6Active.Hours.SelectMany(x=>x.Steps).Sum(x=>x.Simultaneous!.Storage["ST"].ChargedKwh)>0&&h6Active.Hours.SelectMany(x=>x.Steps).Sum(x=>x.Simultaneous!.Generation.Plants.Sum(p=>p.Generation.TotalCarrierInputKwh))>0,"R7H6A active generation and storage charging retained in accepted receipts");
Check(h6Active.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3&&h6Active.Hours.SelectMany(x=>x.Steps).All(x=>Math.Abs(x.Simultaneous!.Storage["ST"].ResidualKwh)<1e-9),"R7H6A active plant and envelope first laws");
Check(h6.Thermal.Hours.Any(x=>x.RequestedPhysicalHvacWatts!["Z1"]-x.DeliveredHvacWatts["Z1"]>1)&&h6.Thermal.Hours.Any(x=>x.UnmetHeatingSetpointKelvin["Z1"]>0),"R7H6A constrained plant retains unmet thermal demand");
var h6CoolZones=h6zones.Select(z=>z with {Zone=z.Zone with {MaximumHeatingPowerWatts=0,MaximumCoolingPowerWatts=z.Zone.ZoneId=="Z2"?5000:0},Boundary=z.Boundary with {OutdoorAirTemperatureCelsius=[30d,30d],SupplyAirTemperatureCelsius=[30d,30d],InternalHeatGainsWatts=[2000d,2000d]},InitialStateTemperatureCelsius=26}).ToArray();
var h6Cold=H6.Calculate(cColdSnap,Canon.Initialize(cColdSnap),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{cColdStep,cColdStep,cColdStep,cColdStep},new[]{cColdStep,cColdStep,cColdStep,cColdStep}},new Dictionary<string,double>{{"CEIL/Z2",1}},h6fractions);
Check(h6Cold.Thermal.Hours[0].DeliveredHvacWatts["Z2"]<0&&h6Cold.Hours[0].ZoneHeatKwh["Z2"]<0,"R7H6A chilled tank and actual cooling enter ISO matrix with correct negative signs");
Check(Math.Abs(h6Cold.Thermal.Hours[0].DeliveredHvacWatts["Z2"]+1000*h6Cold.Hours[0].Steps.Sum(s=>s.Simultaneous!.Cooling.SelectMany(c=>c.Terminals).Sum(t=>t.DeliveredKwh)))<1e-9&&h6Cold.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"R7H6A cooling receipt and envelope closure");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,new Dictionary<string,double>{{"ST",1.1}}),"R7H6A invalid gain fraction rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones.Select(z=>z with {Boundary=z.Boundary with {OutdoorAirTemperatureCelsius=[6d,6d]}}).ToArray(),h6walls,h6schedule,h6weights,h6fractions),"R7H6A inconsistent weather boundary rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones.Select(z=>z with {Boundary=z.Boundary with {AdditionalSystemConvectiveHeatWatts=[10d,10d]}}).ToArray(),h6walls,h6schedule,h6weights,h6fractions),"R7H6A competing preposted system heat rejected");
Console.WriteLine(FormattableString.Invariant($"R7H6A example: hours={h6.Thermal.Hours.Count}; first iterations={h6.Thermal.CoupledIterationsByHour[0]}; air={h6.Thermal.Hours[0].AirTemperatureCelsius["Z1"]:F6}; request={h6.Thermal.Hours[0].RequestedPhysicalHvacWatts!["Z1"]:F6}; delivered={h6.Thermal.Hours[0].DeliveredHvacWatts["Z1"]:F6}; loss={h6.Hours[0].ZoneHeatKwh["Z1"]:F9}; maxResidualJ={h6.Thermal.MaxAbsoluteHourlyResidualJoules:G17}"));
Console.WriteLine($"R7H6A EXTENDED FINAL: {n}/{n} PASS");

// R7H6B direct distribution: explicit hydraulic and ambient boundaries.
var loc=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Ambient(null,20);
var pipes=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Boundary(new("PS",2,loc),new("PR",2,loc),new("PUMP",.5,50000,.4,.5,loc),5,90,true);
var d=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Evaluate("H1",pipes,false,40,35,.2,1.163,.5);
Check(d.GeneratorSupplyCelsius>40&&d.GeneratorReturnCelsius<35&&d.GeneratorKwh>d.TerminalKwh,"R7H6B supply compensation and return heat loss");
Check(Math.Abs(d.ResidualKwh(false))<1e-10&&d.PumpElectricKwh>0&&d.PumpFluidKwh>0,"R7H6B heating distribution and pump first law");
Check(Math.Abs(d.PressurePa-8000)<1e-8&&Math.Abs(d.PumpElectricKwh-8000*.2/3600/1000/.4*.5)<1e-12,"R7H6B quadratic pressure and hydraulic electricity");
var dc=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Evaluate("C1",pipes,true,12,17,.2,1.163,.5);
Check(dc.GeneratorSupplyCelsius<12&&dc.GeneratorKwh>dc.TerminalKwh&&Math.Abs(dc.ResidualKwh(true))<1e-10&&dc.AmbientHeat[0].SignedKwh<0&&dc.AmbientHeat[2].SignedKwh>0,"R7H6B cooling and positive motor heat sign");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Evaluate("C1",pipes with {ColdPipesProtected=false},true,12,17,.2,1.163,.5),"R7H6B cold pipe protection required");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Evaluate("H1",pipes,false,40,35,.6,1.163,.5),"R7H6B maximum flow enforced");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime.Evaluate("H1",pipes with {MaximumGeneratorCelsius=40},false,40,35,.2,1.163,.5),"R7H6B generator supply limit enforced");
var distPolicy=authoredPolicy with {Distribution=pipes};
var dh=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[authoredBoundary],[distPolicy]);
var dr=dh.HeatingCircuits.Single().Distribution!;
Check(dr.GeneratorKwh>dr.TerminalKwh&&Math.Abs(dr.GeneratorKwh-dh.Generation.Circuits.Single().Generators.Sum(g=>g.DeliveredKwh))<1e-9,"R7H6B gross thermal request in generator budget");
Check(Math.Abs(dr.TerminalKwh-dh.HeatingCircuits.Single().Terminals.Single().DeliveredKwh)<1e-9&&Math.Abs(dr.GeneratorSupplyCelsius-dh.Generation.OperatingPoints.Single().OutletCelsius)<1e-9,"R7H6B terminal and generator temperature receipts");
var distSnap=authoredSnapshot;
var distInit=Canon.Initialize(distSnap);
var zloc=loc with {ZoneId="Z1",ExternalCelsius=null,ConvectiveFraction=.6};
var zoned=pipes with {Supply=pipes.Supply with {Location=zloc},Return=pipes.Return with {Location=zloc},Circulator=pipes.Circulator with {Location=zloc}};
var distStep=new Canon.Substep(1,5,[authoredBoundary],[authoredPolicy with {Distribution=zoned}],[],new Dictionary<string,double>{{"Z1",20},{"Z2",20}},[],Canon.Execution.Sequential);
var distHour=Canon.Evaluate(distSnap,distInit,0,[distStep]);
Check(Math.Abs(distHour.ZoneHeatKwh["Z1"]-distHour.Steps.Single().Distribution.Single().AmbientHeat.Sum(h=>h.SignedKwh))<1e-9,"R7H6B canonical ambient gain exactly once");
var distRun=H6.Calculate(distSnap,distInit,h6zones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{distStep},new[]{distStep}},h6weights,new Dictionary<string,double>());
Check(distRun.Hours.Count==2&&distRun.Hours.All(h=>h.Steps.Single().Distribution.Single().PumpElectricKwh>0)&&distRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"R7H6B actual matrix feedback and accepted pump receipts");
Check(distRun.Hours.All(h=>h.ZoneHeatKwh["Z1"]>0)&&distInit.NextHour==0,"R7H6B signed distribution zone feedback and immutable state");
Console.WriteLine($"R7H6B FINAL: {n}/{n} PASS");

var zeroDist=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[authoredBoundary with {DemandKwh=0}],[distPolicy]);
Check(zeroDist.HeatingCircuits.Single().Distribution is null&&zeroDist.Generation.Plants.Single().Generation.TotalCarrierInputKwh==0,"R7H6B idle circuit no pump or heat consumption");
Reject(()=>Canon.Evaluate(distSnap,distInit,0,[distStep with {ZoneCelsius=new Dictionary<string,double>()}]),"R7H6B missing distribution ambient zone rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(authoredSnapshot,1,5,[authoredBoundary],[distPolicy with {Distribution=pipes with {Circulator=pipes.Circulator with {Id="A"}}}]),"R7H6B conflicting physical pump identity rejected");
Reject(()=>H6.Calculate(distSnap,distInit,h6zones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{distStep},new[]{distStep with {Circuits=[authoredPolicy]}}},h6weights,new Dictionary<string,double>()),"R7H6B distribution identity cannot disappear across hours");
var tiny=Unit("A","H1") with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=.01}};
var tinySnap=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,tiny))],null,[],[],"accepted");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalInputs.Step(tinySnap,1,5,[authoredBoundary],[distPolicy]),"R7H6B hourly allocation cannot hide instantaneous generator overload");
Reject(()=>Canon.Evaluate(cSnap,cInitial,0,[cStep with {Hours=1,Mode=Canon.Execution.Sequential,Terminals=[authoredBoundary],Circuits=[distPolicy],Controls=[new("ST",55,0)]}]),"R7H6B storage-fed branch with distribution not qualified");
var coolLoc=zloc with {ZoneId="Z2"};
var coolPipes=pipes with {Circulator=pipes.Circulator with {DesignFlowM3h=2,Location=coolLoc},Supply=pipes.Supply with {Location=coolLoc},Return=pipes.Return with {Location=coolLoc}};
var coolDistStep=distStep with {OutdoorCelsius=30,Terminals=[authoredCoolBoundary],Circuits=[authoredCoolPolicy with {Distribution=coolPipes}],ZoneCelsius=new Dictionary<string,double>{{"Z1",26},{"Z2",26}}};
var coolDistRun=H6.Calculate(authoredCoolSnapshot,Canon.Initialize(authoredCoolSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{coolDistStep},new[]{coolDistStep}},new Dictionary<string,double>{{"CEIL/Z2",1}},new Dictionary<string,double>());
Check(coolDistRun.Hours.All(h=>h.ZoneHeatKwh["Z2"]<0)&&coolDistRun.Thermal.Hours.All(h=>h.DeliveredHvacWatts["Z2"]<0)&&coolDistRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"R7H6B coupled cooling distribution signed zone feedback");
Console.WriteLine(FormattableString.Invariant($"R7H6B example: generatorKwh={dr.GeneratorKwh:F9}; roomKwh={dr.TerminalKwh:F9}; pumpKwh={dr.PumpElectricKwh:F9}; supplyC={dr.GeneratorSupplyCelsius:F6}; returnC={dr.GeneratorReturnCelsius:F6}; flowM3h={dr.FlowM3h:F6}; zoneGainKwh={distRun.Hours[0].ZoneHeatKwh["Z1"]:F9}; residualJ={distRun.Thermal.MaxAbsoluteHourlyResidualJoules:G17}"));
Console.WriteLine($"R7H6B EXTENDED FINAL: {n}/{n} PASS");

// R7H6C accepted physical ledger: use existing compiled fixtures rather than synthetic balancing plugs.
var ledger=distRun.Ledger[0];var ds=distRun.Hours[0].Steps.Single();
var electric=ds.Sequential!.Generation.Plants.Sum(p=>p.Generation.TotalCarrierInputKwh)+ds.Distribution.Sum(d=>d.PumpElectricKwh);
Check(distRun.Ledger.Count==2&&Math.Abs(ledger.FinalCarrierKwh-electric)<1e-10,"R7H6C generator and pump carrier exactly once");
Check(Math.Abs(ledger.ZoneTerminalKwh["Z1"]-distRun.Thermal.Hours[0].DeliveredHvacWatts["Z1"]/1000)<1e-10&&Math.Abs(ledger.ZoneAmbientKwh["Z1"]-distRun.Hours[0].ZoneHeatKwh["Z1"])<1e-10,"R7H6C matrix terminal and ambient receipts reconcile");
Check(ledger.Postings.Count(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.PipeAmbient)==2&&ledger.MaxNodeResidualKwh<1e-8,"R7H6C distinct supply and return pipe identities with same ambient zone");
var coolLedger=coolDistRun.Ledger[0];
Check(coolLedger.ZoneTerminalKwh["Z2"]<0&&coolLedger.ZoneAmbientKwh["Z2"]<0&&coolLedger.FinalCarrierKwh>0&&coolLedger.MaxNodeResidualKwh<1e-8,"R7H6C cooling sign and positive purchased electricity");
Check(h6.Ledger.All(l=>l.FinalCarrierKwh==0&&l.ZoneTerminalKwh["Z1"]>0),"R7H6C previously stored energy is not repurchased");
Check(h6Active.Ledger.Any(l=>l.FinalCarrierKwh>0)&&h6Active.Ledger.All(l=>l.MaxNodeResidualKwh<1e-8),"R7H6C charging and discharge share physical ledger");
var dhwLedger=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Build(dhwSnap,cDhw);
Check(Math.Abs(dhwLedger.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.DhwDelivery).Sum(p=>p.SignedKwh)-4.0705)<1e-6&&dhwLedger.MaxNodeResidualKwh<1e-8,"R7H6C DHW draw and inventory close without double counting");
Check(Math.Abs(dhwLedger.FinalCarrierKwh-cDhw.Steps.Single().Sequential!.Generation.Plants.Sum(p=>p.Generation.TotalCarrierInputKwh))<1e-10,"R7H6C DHW useful heat is not a carrier input");
var agg=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.AggregateCarriers(distRun.Ledger);
Check(Math.Abs(agg.Values.Sum()-distRun.Ledger.Sum(l=>l.FinalCarrierKwh))<1e-10,"R7H6C accepted-hour aggregation");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.AggregateCarriers([ledger,ledger]),"R7H6C duplicate hour rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Build(distSnap,distRun.Hours[0] with {Steps=[ds with {Distribution=[ds.Distribution.Single(),ds.Distribution.Single()]}]}),"R7H6C duplicate physical pump/pipe receipt rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Build(distSnap,distRun.Hours[0] with {ZoneHeatKwh=new Dictionary<string,double>{{"Z1",99}}}),"R7H6C manipulated ambient gain rejected");
var originalGen=ds.Sequential.Generation;var originalPlant=originalGen.Plants.Single();var originalUnit=originalPlant.Generation.Units.Single();
var badGen=originalGen with {Plants=[originalPlant with {Generation=originalPlant.Generation with {Units=[originalUnit with {CarrierInputKwh=originalUnit.CarrierInputKwh+1}]}}]};
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Build(distSnap,distRun.Hours[0] with {Steps=[ds with {Sequential=ds.Sequential with {Generation=badGen}}]}),"R7H6C tampered generator first law rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Build(cSnap,distRun.Hours[0]),"R7H6C foreign snapshot rejected");
Console.WriteLine(FormattableString.Invariant($"R7H6C example: electricityKwh={ledger.FinalCarrierKwh:G17}; terminalKwh={ledger.ZoneTerminalKwh["Z1"]:G17}; ambientKwh={ledger.ZoneAmbientKwh["Z1"]:G17}; maxNodeResidualKwh={ledger.MaxNodeResidualKwh:G17}; DHWcarrierKwh={dhwLedger.FinalCarrierKwh:G17}"));
Console.WriteLine($"R7H6C FINAL: {n}/{n} PASS");

// R7H6D1A native causal ventilation + physical hydronic plant, one two-zone AHU.
const string ahuId="AHU-D1";const string ahuEvidence="MODEL:R7H6D1:FIXTURE";
var ventilationNetwork=new J.FrozenNetwork(ahuId,ahuEvidence,
    new J.Node[]{new("O",J.NodeKind.OutsideReference),new("MIX",J.NodeKind.Duct),
        new("SUP",J.NodeKind.Duct),new("Z1N",J.NodeKind.Zone,"Z1"),
        new("Z2N",J.NodeKind.Zone,"Z2"),new("RET",J.NodeKind.Duct),new("EXH",J.NodeKind.Duct)},
    new J.Duct[]{new("OA","O","MIX",J.PathKind.OutsideIntake,4000,1,ahuEvidence),
        new("REC","RET","MIX",J.PathKind.Recirculation,2500,.7,ahuEvidence),
        new("VAV1","SUP","Z1N",J.PathKind.TerminalVav,6000,1,ahuEvidence),
        new("VAV2","SUP","Z2N",J.PathKind.TerminalVav,8000,1,ahuEvidence),
        new("RETURN1","Z1N","RET",J.PathKind.Return,5000,1,ahuEvidence),
        new("RETURN2","Z2N","RET",J.PathKind.Return,5000,1,ahuEvidence),
        new("EXHAUST","EXH","O",J.PathKind.Exhaust,3000,1,ahuEvidence)},
    new J.Fan[]{new("SUPF","MIX","SUP",J.FanMode.FanCurve,500,800,800,.70,.20,1,1400,ahuEvidence),
        new("EXF","RET","EXH",J.FanMode.FanCurve,300,800,800,.65,.20,1,1400,ahuEvidence)},
    "OA","REC","SUPF","EXF",ahuEvidence);

EawBuildingSystems? d3cFrozen=null; EawModel? d3cVentModel=null;
BI.VentilationHourlyCouplingAdapter VentFactory(double outdoor=5,double outdoorX=.003,double initialX=.006,bool passive=true,bool exactChain=false,double moistureRecovery=0,double? secondOutdoorX=null,double? zone2InitialX=null)
{
    var p=new G.Plant(ahuId,ahuEvidence,new[]{"Z1","Z2"},1.2,.000279,.68,500,300,.7,.65,.8,.30,true);
    var frozen=new H.FrozenAhu(p,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,-3,H.FrostStrategy.SourceVerified,ahuEvidence);
    var passports=new I.ZonePassport[]{new("Z1",100,1.2,1100,ahuEvidence),new("Z2",100,1.2,900,ahuEvidence)};
    var demand=new J.Demand("SITE",0,1,400,.8,new Dictionary<string,double>{{"Z1",100},{"Z2",100}},null,ahuEvidence);
    var demands=new Dictionary<string,IReadOnlyList<J.Demand>>{{ahuId,Enumerable.Range(0,8760).Select(h=>demand with {Hour=h}).ToArray()}};
    var exterior=new Dictionary<string,IReadOnlyList<V.Input>>();
    foreach(var z in new[]{"Z1","Z2"})exterior.Add(z,Enumerable.Range(0,8760).Select(h=>new V.Input(z,"SITE",h,1.2,293.15,outdoor+273.15,293.15,1.2,1.2,0,
        new[]{new V.PressurePath("LEAK:"+z,V.PathCategory.Leakage,1,0,100,.65,ahuEvidence)},Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray());
    var sources=Enumerable.Range(0,8760).Select(h=>new J2.HourSource("SITE",h,420,outdoor,h==0?outdoorX:secondOutdoorX??outdoorX,101325,outdoor,h==0?outdoorX:secondOutdoorX??outdoorX,.5,moistureRecovery,G.HeatRecoveryControl.Uncontrolled,15,outdoor,
        -5,.001,.001,false,0,.003,0,.002,new[]{new I.ZoneCo2Source("Z1",.03,ahuEvidence),new I.ZoneCo2Source("Z2",.01,ahuEvidence)},new Dictionary<string,double>{{"Z1",.002},{"Z2",.001}},Array.Empty<I.InterzoneTransfer>(),ahuEvidence){PassiveAirTreatment=passive,FullMoistAirChain=exactChain}).ToArray();
    d3cFrozen=new EawBuildingSystems(IsPlaceholder:false){NativeAhus=[frozen],NativeAirNetworks=[ventilationNetwork],NativeCo2Zones=passports};
    d3cVentModel=new EawModel(IsPlaceholder:false){NativeEn16798Part51InitialHumidityKgKgByZoneId=new Dictionary<string,double>{{"Z1",initialX},{"Z2",zone2InitialX??initialX}},NativeEn16798Part51AirNetworkHourSourcesByAhuId=new Dictionary<string,IReadOnlyList<J2.HourSource>>{{ahuId,sources}},NativeEn16798Part51AirNetworkDemandsByAhuId=demands,NativeEn16798Part7PhysicalAirflowByZoneId=exterior};
    var closed=new J2(new[]{frozen},passports,new Dictionary<string,double>{{"Z1",initialX},{"Z2",zone2InitialX??initialX}},new Dictionary<string,IReadOnlyList<J2.HourSource>>{{ahuId,sources}},0,8760);
    return new(new[]{ventilationNetwork},demands,exterior,new[]{"Z1","Z2"},0,8760,closed);
}
var native=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory());
Check(native.Ventilation.Count==2&&native.FinalState.NextHour==2&&native.Thermal.Hours.Count==2,"D1A joint two-hour thermal/hydronic/AHU acceptance");
Check(native.Ventilation.All(v=>v.FanElectricityByDeviceKwh.Count==2&&v.MaximumCo2ResidualKg<1e-8&&v.MaximumHumidityResidualKg<1e-8),"D1A shared physical fans and conservative CO2/humidity");
Check(native.Ventilation.All(v=>v.CoilCoolingKwh==0&&v.CoilHeatingKwh==0&&v.ThermalByAhu.Values.All(t=>t.HumidifierWaterKg==0)),"D1A passive mixing/recovery no synthetic active coil load");
Check(native.Ventilation[0].EndHumidityRatio["Z1"]!=native.Ventilation[1].EndHumidityRatio["Z1"]&&native.Ventilation[0].EndCo2Ppm["Z1"]!=native.Ventilation[1].EndCo2Ppm["Z1"],"D1A consecutive humidity and CO2 state continuity");
Check(native.Ledger.Zip(native.Ventilation).All(p=>Math.Abs(p.First.FinalCarrierKwh-p.Second.FanElectricKwh-p.Second.AuxiliaryElectricKwh)<1e-10),"D1A ventilation electricity counted once in storage-only plant ledger");
Check(native.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3&&native.Thermal.Hours[0].AirTemperatureCelsius["Z1"]!=h6.Thermal.Hours[0].AirTemperatureCelsius["Z1"],"D1A actual ventilation changes the same thermal matrix and conserves energy");
var nativeRepeat=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory());
Check(nativeRepeat.Ventilation[1].EndHumidityRatio["Z1"]==native.Ventilation[1].EndHumidityRatio["Z1"]&&nativeRepeat.FinalState.Tanks["ST"]==native.FinalState.Tanks["ST"],"D1A fresh controller deterministic retry");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(passive:false)),"D1A active air treatment rejected without generator owner");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.WithPassiveVentilation(native.Ledger[0],native.Ventilation[0]),"D1A duplicate ventilation ledger rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),ventilationFactory:()=>VentFactory()),"D1A nonconvergent joint run rejected");
Check(cInitial.NextHour==0&&cInitial.Tanks["ST"].MeanCelsius==40,"D1A failed run leaves initial hydronic state unchanged");
Check(Math.Abs(J2.DewPointCelsius(.01,101325)-14.04)<.2,"D1A pressure-aware humidity ratio dewpoint");
Console.WriteLine(FormattableString.Invariant($"D1A heating fixture: fan={native.Ventilation[0].FanElectricKwh:R}; aux={native.Ventilation[0].AuxiliaryElectricKwh:R}; total={native.Ledger[0].FinalCarrierKwh:R}; air={native.Thermal.Hours[0].AirTemperatureCelsius["Z1"]:R}; humidity={native.Ventilation[0].EndHumidityRatio["Z1"]:R}; co2={native.Ventilation[0].EndCo2Ppm["Z1"]:R}"));
Console.WriteLine($"R7H6D1A FINAL: {n}/{n} PASS");
var humidStep=coolDistStep with {Circuits=[authoredCoolPolicy]};
var humidRun=H6.Calculate(authoredCoolSnapshot,Canon.Initialize(authoredCoolSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{humidStep},new[]{humidStep}},new Dictionary<string,double>{{"CEIL/Z2",1}},new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014));
var humidBranch=humidRun.Hours[0].Steps.Single().Sequential!.CoolingCircuits.Single();
var humidityLimit=J2.DewPointCelsius(Math.Max(.014,humidRun.Ventilation[0].EndHumidityRatio["Z2"]),101325)+2;
Check(humidBranch.BranchCelsius>=humidityLimit-1e-8&&humidBranch.BranchCelsius>16,"D1A native humidity overrides prescribed cooling dew point");
Check(humidRun.Ledger.Zip(humidRun.Ventilation).All(p=>p.First.FinalCarrierKwh>=p.Second.FanElectricKwh+p.Second.AuxiliaryElectricKwh-1e-10)&&humidRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"D1A humid cooling joint purchased energy and thermal closure");
var rejectedBridge=VentFactory();
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),ventilationFactory:()=>rejectedBridge),"D1A failed thermal trial never commits native AHU state");
Check(rejectedBridge.Completed.Count==0&&rejectedBridge.ClosedLoop!.Completed.Count==0&&rejectedBridge.ClosedLoop.PreviousHumidityRatio["Z1"]==.006,"D1A failed trial leaves accepted native moisture state unchanged");
Console.WriteLine(FormattableString.Invariant($"D1A cooling fixture: dewLimit={humidityLimit:R}; branch={humidBranch.BranchCelsius:R}; delivered={humidRun.Thermal.Hours[0].DeliveredHvacWatts["Z2"]:R}"));
Console.WriteLine($"R7H6D1A EXTENDED FINAL: {n}/{n} PASS");

// D1B: dedicated authored coil branch, shared generator and actual dry air treatment.
var coilGraph=authoredGraph with {Circuits=[authoredGraph.Circuits[0],new("AH-H","AHU heating coil","Heating",35,25)]};
var coilGen=Unit("A","H1","AH-H") with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=.8}};
var coilSnap=EquipmentAdmission.Inspect(coilGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,coilGen))],null,[],[],"accepted");
var coilStep=distStep with {Circuits=[authoredPolicy,authoredPolicy with {CircuitId="AH-H"}]};
IReadOnlyList<IReadOnlyList<Canon.Substep>> coilSchedule=new IReadOnlyList<Canon.Substep>[] {new[]{coilStep},new[]{coilStep}};
var coilControl=new H6.CoilControl(ahuId,"AH-H",GeneratorService.Heating,30,35,5,-1);
var coilInitial=Canon.Initialize(coilSnap);
var activeCoil=H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[coilControl]);
Check(activeCoil.Ventilation.All(v=>v.CoilHeatingKwh>0&&v.CoilCoolingKwh==0),"D1B active dry heating coil reaches native supply state");
Check(activeCoil.Hours.All(h=>h.Steps.Single().Sequential!.Generation.Circuits.Sum(c=>c.Generators.Sum(g=>g.DeliveredKwh))<=.8+1e-9),"D1B coil and room share generator capacity");
Check(activeCoil.Ventilation[0].SupplyByAhu[ahuId].SupplyC<30,"D1B capacity-constrained actual supply temperature");
Check(activeCoil.Ledger.Zip(activeCoil.Ventilation).All(x=>Math.Abs(x.First.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.CoilAirTransfer).Sum(p=>p.SignedKwh)-x.Second.CoilHeatingKwh)<1e-9),"D1B coil ledger matches native AHU receipt");
Check(activeCoil.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3&&coilInitial.NextHour==0,"D1B active air thermal matrix closure and immutable state");
Reject(()=>H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[coilControl with {OutletCelsius=50}]),"D1B incompatible common outlet rejected");
Reject(()=>H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[coilControl with {CircuitId="H1"}]),"D1B coil cannot reuse room emitter circuit");
Console.WriteLine(FormattableString.Invariant($"D1B heat: supply={activeCoil.Ventilation[0].SupplyByAhu[ahuId].SupplyC:R}; coil={activeCoil.Ventilation[0].CoilHeatingKwh:R}; room={activeCoil.Thermal.Hours[0].DeliveredHvacWatts["Z1"]:R}; purchased={activeCoil.Ledger[0].FinalCarrierKwh:R}"));
var cg=authoredGraph with {Circuits=[new("AH-C","AHU cooling coil","Cooling",20,24)],Terminals=[]};
var cproj=MultiEmitterAuthoring.Resolve(cg,[]);
var cgen=new PhysicalGenerator("CH",GeneratorTechnology.Chiller,GeneratorService.Cooling,null,new(GeneratorPerformanceMethod.Constant,3,3,null,GeneratorEnergyBoundary.CompressorOnly,"Test")){CoolingCircuitIds=["AH-C"]};
var coilCoolingSnapshot=EquipmentAdmission.Inspect(cg,cproj,[new("P",Plant(GeneratorArrangement.Independent,cgen))],null,[],[],"accepted");
var csStep=coilStep with {OutdoorCelsius=30,Terminals=[],Circuits=[authoredPolicy with {CircuitId="AH-C"}]};
var dryCool=H6.Calculate(coilCoolingSnapshot,Canon.Initialize(coilCoolingSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[new(ahuId,"AH-C",GeneratorService.Cooling,10,20,3)]);
Check(dryCool.Ventilation.All(v=>v.CoilCoolingKwh>0&&v.ThermalByAhu.Values.All(t=>t.CoolingCondensateKg==0)),"D1B dry cooling and no latent water extraction");
Check(dryCool.Ventilation[0].SupplyByAhu[ahuId].SupplyC>19,"D1B cooling clipped by mixed-air dew point");
Check(dryCool.Ledger.Zip(dryCool.Ventilation).All(x=>Math.Abs(x.First.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.CoilAirTransfer).Sum(p=>p.SignedKwh)+x.Second.CoilCoolingKwh)<1e-9)&&dryCool.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"D1B cooling signed ledger and matrix closure");
Console.WriteLine($"R7H6D1B FINAL: {n}/{n} PASS");

var sharedCoil=H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[coilControl with {MaximumKw=.2}]);
Check(sharedCoil.Hours[0].Steps.Single().Sequential!.Generation.Circuits.All(c=>c.Generators.Sum(g=>g.DeliveredKwh)>0)&&sharedCoil.Hours[0].Steps.Single().Sequential!.Generation.Circuits.Sum(c=>c.Generators.Sum(g=>g.DeliveredKwh))<=.8+1e-9,"D1B both room and coil receive positive heat from one shared capacity budget");
var wetGraph=cg with {Circuits=[cg.Circuits[0] with {Supply=12}]};
var wetSnapshot=EquipmentAdmission.Inspect(wetGraph,cproj,[new("P",Plant(GeneratorArrangement.Independent,cgen))],null,[],[],"accepted");
Reject(()=>H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[new(ahuId,"AH-C",GeneratorService.Cooling,10,12,3)]),"D1B wet cooling water requires condensation model");
var activeRejectedBridge=VentFactory();
Reject(()=>H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),ventilationFactory:()=>activeRejectedBridge,coils:[coilControl]),"D1B rejects nonconverged active coil hour");
Check(activeRejectedBridge.Completed.Count==0&&activeRejectedBridge.ClosedLoop!.Completed.Count==0&&coilInitial.NextHour==0,"D1B failed coil trial does not commit AHU or plant state");
Console.WriteLine(FormattableString.Invariant($"D1B shared heat: coil={sharedCoil.Ventilation[0].CoilHeatingKwh:R}; room={sharedCoil.Thermal.Hours[0].DeliveredHvacWatts["Z1"]:R}; dryCoolSupply={dryCool.Ventilation[0].SupplyByAhu[ahuId].SupplyC:R}; coolingKwh={dryCool.Ventilation[0].CoilCoolingKwh:R}"));
Console.WriteLine($"R7H6D1B EXTENDED FINAL: {n}/{n} PASS");

// D1B2: finite UA and mass/enthalpy receipts, common dispatch per explicit substep.
var waterP=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.Parameters(1000,1000, .001);
var waterMax=IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.AvailableKw(waterP,1,20,40,true,1);
Check(Math.Abs(waterMax-10)<1e-10,"D1B2 balanced capacity rates analytical effectiveness NTU/(1+NTU)");
var waterResult=IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.Resolve(0,0,"HX","AH",.25,waterP,1,20,21,40,true,1,2);
Check(Math.Abs(waterResult.WaterReturnCelsius!.Value-32)<1e-10&&waterResult.WaterMassKg==250&&Math.Abs(waterResult.AirLeavingCelsius-28)<1e-10&&Math.Abs(waterResult.ResidualKwh)<1e-10,"D1B2 water and air enthalpy closure at actual curtailed power");
var waterCold=IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.Resolve(0,0,"HX","AH",.25,waterP,1,30,31,20,false,1,1);
Check(waterCold.SignedKwh==-1&&waterCold.WaterReturnCelsius==24&&waterCold.AirLeavingCelsius==26,"D1B2 cooling return and sensible heat signs");
Check(IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.AvailableKw(waterP with {UaWPerK=0},1,20,40,true,1)==0&&IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.AvailableKw(waterP with {WaterMassFlowKgPerHour=0},1,20,40,true,1)==0,"D1B2 no flow/no UA no thermal delivery");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.VentilationWaterSide.Resolve(0,0,"HX","AH",.25,waterP,1,20,21,40,true,1,3),"D1B2 rejects exceeding physical heat-transfer bound");
var physicalCoil=coilControl with {WaterSide=new(200,150),MaximumKw=.2};
var physCoilRun=H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[physicalCoil]);
Check(physCoilRun.CoilWaterSide.Count==2&&physCoilRun.CoilWaterSide.All(x=>x.SignedKwh>0&&x.WaterReturnCelsius<x.WaterSupplyCelsius&&Math.Abs(x.ResidualKwh)<1e-10),"D1B2 physical heating water receipts from accepted coupled hours");
// Storage + coil share same generator, H1 is storage-fed, coil outlet equals tank charge outlet.
var bufferGraph=coilGraph with {Circuits=[coilGraph.Circuits[0],coilGraph.Circuits[1] with {Supply=55,Return=45}]};
var bufferCoilGen=Unit("A","AH-H") with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=3}};
var bufferCoilSnap=EquipmentAdmission.Inspect(bufferGraph,authoredProjection,[new("P",Plant(GeneratorArrangement.Independent,bufferCoilGen))],new([cTank with {ChargeControl=StorageChargeControl.ExternalRequest}],"Test"),[],[],"accepted");
var bufferStep=cStep with {Circuits=[authoredPolicy with {HeaderMixerPresent=true},authoredPolicy with {CircuitId="AH-H"}],Controls=[new("ST",55,2,MaxPrimaryKgPerHour:1000,Branches:[new("H1",2000)])]};
IReadOnlyList<IReadOnlyList<Canon.Substep>> bufferSchedule=new IReadOnlyList<Canon.Substep>[] {new[]{bufferStep,bufferStep,bufferStep,bufferStep},new[]{bufferStep,bufferStep,bufferStep,bufferStep}};
var bufferCoil=physicalCoil with {OutletCelsius=55,MaximumKw=2};
var bufferRun=H6.Calculate(bufferCoilSnap,Canon.Initialize(bufferCoilSnap),h6zones,h6walls,bufferSchedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),coils:[bufferCoil]);
Check(bufferRun.Hours.SelectMany(x=>x.Steps).All(s=>s.Simultaneous!.Generation.Circuits.Sum(c=>c.Generators.Sum(g=>g.DeliveredKwh))<=3*s.Hours+1e-9),"D1B2 four-port and coil share substep generator budget");
Check(bufferRun.Hours[0].Steps.Any(s=>s.Simultaneous!.Storage["ST"].ChargedKwh>0&&s.Simultaneous.Generation.Circuits.Single(c=>c.Id=="AH-H").Generators.Sum(g=>g.DeliveredKwh)>0),"D1B2 simultaneous buffer charging and active coil");
Check(bufferRun.CoilWaterSide.Count==8&&bufferRun.CoilWaterSide.GroupBy(c=>c.Hour).All(g=>Math.Abs(g.Sum(c=>c.SignedKwh)-bufferRun.Ventilation[g.Key].CoilHeatingKwh)<1e-9),"D1B2 substep water receipts reconcile hourly AHU");
Check(bufferRun.Ledger.Zip(bufferRun.Ventilation).All(x=>Math.Abs(x.First.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.CoilAirTransfer).Sum(p=>p.SignedKwh)-x.Second.CoilHeatingKwh)<1e-9),"D1B2 substep ledger reconciles actual AHU");
// DHW with incompatible outlet explicitly scheduled in separate half-hours.
var dhwCoilGraph=coilGraph with {Circuits=[coilGraph.Circuits[1]],Terminals=[]};
var dhwCoilProjection=MultiEmitterAuthoring.Resolve(dhwCoilGraph,[]);
var dhwCoilGen=Unit("A","AH-H") with {Services=GeneratorService.Heating|GeneratorService.Dhw,DhwStorageId="D1",HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=4}};
var dhwCoilSnap=EquipmentAdmission.Inspect(dhwCoilGraph,dhwCoilProjection,[new("P",Plant(GeneratorArrangement.Independent,dhwCoilGen))],new([dhwTank],"Test"),[],[],"accepted");
var dhwHalf=cDhwStep with {Hours=.5,Circuits=[authoredPolicy with {CircuitId="AH-H"}],Controls=[new("D1",65,3)],Dhw=[new("D1",20,10,45)],EnabledCoilCircuitIds=new HashSet<string>()};
var coilHalf=dhwHalf with {Controls=[new("D1",65,0)],EnabledCoilCircuitIds=new HashSet<string>{"AH-H"}};
IReadOnlyList<IReadOnlyList<Canon.Substep>> dhwCoilSchedule=new IReadOnlyList<Canon.Substep>[] {new[]{dhwHalf,coilHalf},new[]{dhwHalf,coilHalf}};
var dhwCoilRun=H6.Calculate(dhwCoilSnap,Canon.Initialize(dhwCoilSnap),h6zones,h6walls,dhwCoilSchedule,new Dictionary<string,double>(),new Dictionary<string,double>{{"D1",1}},ventilationFactory:()=>VentFactory(),coils:[physicalCoil]);
Check(dhwCoilRun.Hours[0].Steps[0].Sequential!.Storage["D1"].ChargedKwh>0&&dhwCoilRun.CoilWaterSide[0].SignedKwh==0&&dhwCoilRun.CoilWaterSide[1].SignedKwh>0,"D1B2 explicit DHW/coil outlet changeover across substeps");
Check(dhwCoilRun.Hours.SelectMany(x=>x.Steps).All(s=>s.Sequential!.Generation.Circuits.Sum(c=>c.Generators.Sum(g=>g.DeliveredKwh))<=4*s.Hours+1e-9),"D1B2 DHW and coil one capacity budget per substep");
Check(dhwCoilRun.Hours[0].Steps.Sum(s=>s.Sequential!.DhwDeliveredLitres["D1"])==40&&dhwCoilRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"D1B2 DHW volume and thermal matrix closure");
Reject(()=>H6.Calculate(dhwCoilSnap,Canon.Initialize(dhwCoilSnap),h6zones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{dhwHalf with {EnabledCoilCircuitIds=null},coilHalf},new[]{dhwHalf,coilHalf}},new Dictionary<string,double>(),new Dictionary<string,double>{{"D1",1}},ventilationFactory:()=>VentFactory(),coils:[physicalCoil]),"D1B2 incompatible shared DHW outlet rejected without schedule");
Console.WriteLine(FormattableString.Invariant($"D1B2 water: heat={physCoilRun.CoilWaterSide[0].SignedKwh:R}, return={physCoilRun.CoilWaterSide[0].WaterReturnCelsius:R}; buffer: coil={bufferRun.Ventilation[0].CoilHeatingKwh:R}, charge={bufferRun.Hours[0].Steps.Sum(s=>s.Simultaneous!.Storage["ST"].ChargedKwh):R}; DHW: coil={dhwCoilRun.Ventilation[0].CoilHeatingKwh:R}, charge={dhwCoilRun.Hours[0].Steps.Sum(s=>s.Sequential!.Storage["D1"].ChargedKwh):R}"));
Console.WriteLine($"R7H6D1B2 FINAL: {n}/{n} PASS");
var compatibleGraph=dhwCoilGraph with {Circuits=[dhwCoilGraph.Circuits[0] with {Supply=65,Return=55}]};
var compatibleSnap=EquipmentAdmission.Inspect(compatibleGraph,MultiEmitterAuthoring.Resolve(compatibleGraph,[]),[new("P",Plant(GeneratorArrangement.Independent,dhwCoilGen))],new([dhwTank],"Test"),[],[],"accepted");
var bothHalf=dhwHalf with {EnabledCoilCircuitIds=null,Controls=[new("D1",65,2)]};
var compatibleRun=H6.Calculate(compatibleSnap,Canon.Initialize(compatibleSnap),h6zones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{bothHalf,bothHalf},new[]{bothHalf,bothHalf}},new Dictionary<string,double>(),new Dictionary<string,double>{{"D1",1}},ventilationFactory:()=>VentFactory(),coils:[physicalCoil with {OutletCelsius=65,MaximumKw=3}]);
Check(compatibleRun.Hours[0].Steps.All(s=>s.Sequential!.Storage["D1"].ChargedKwh>0&&s.Sequential.Generation.Circuits.Single(c=>c.Id=="AH-H").Generators.Sum(g=>g.DeliveredKwh)>0&&s.Sequential.Generation.Circuits.Sum(c=>c.Generators.Sum(g=>g.DeliveredKwh))<=4*s.Hours+1e-9),"D1B2 compatible DHW charging and coil compete within each substep");
var physicalCooling=H6.Calculate(coilCoolingSnapshot,Canon.Initialize(coilCoolingSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[new H6.CoilControl(ahuId,"AH-C",GeneratorService.Cooling,10,20,3){WaterSide=new(1000,200)}]);
Check(physicalCooling.CoilWaterSide.All(c=>c.SignedKwh<0&&c.WaterReturnCelsius>c.WaterSupplyCelsius&&Math.Abs(c.ResidualKwh)<1e-10)&&physicalCooling.Ventilation.All(v=>v.ThermalByAhu.Values.All(t=>t.CoolingCondensateKg==0)),"D1B2 actual physical dry cooling water receipts");
var noFlowCoil=H6.Calculate(coilSnap,coilInitial,h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[physicalCoil with {WaterSide=new(200,0)}]);
Check(noFlowCoil.CoilWaterSide.All(c=>c.SignedKwh==0&&c.WaterReturnCelsius is null&&c.WaterMassKg==0)&&noFlowCoil.Ventilation.All(v=>v.CoilHeatingKwh==0),"D1B2 zero water flow produces no coil energy or return flow");
var peakGen=coilGen with {HeatingPerformance=coilGen.HeatingPerformance! with {ConstantCapacityKw=.45}};
var peakSnap=EquipmentAdmission.Inspect(coilGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,peakGen))],null,[],[],"accepted");
Reject(()=>H6.Calculate(peakSnap,Canon.Initialize(peakSnap),h6zones,h6walls,coilSchedule,h6weights,new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(),coils:[physicalCoil]),"D1B2 coincident emitter on-power and continuous coil cannot hide peak overload");
Console.WriteLine(FormattableString.Invariant($"D1B2 compatible: coil={compatibleRun.Ventilation[0].CoilHeatingKwh:R}, charge={compatibleRun.Hours[0].Steps.Sum(s=>s.Sequential!.Storage["D1"].ChargedKwh):R}; cooling={physicalCooling.CoilWaterSide[0].SignedKwh:R}, return={physicalCooling.CoilWaterSide[0].WaterReturnCelsius:R}"));
Console.WriteLine($"R7H6D1B2 EXTENDED FINAL: {n}/{n} PASS");

// D1C: active latent coil and ideal electric steam under native Stage J2 accounting.
var wetControl=new H6.CoilControl(ahuId,"AH-C",GeneratorService.Cooling,16,12,3){WaterSide=new(1000,400),Wet=new(13,.25,.009)};
var wetRun=H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[wetControl]);
Check(wetRun.Ventilation.All(v=>v.CoilCoolingKwh>0&&v.ThermalByAhu[ahuId].CoolingCondensateKg>0&&v.SupplyByAhu[ahuId].SupplyX<v.SupplyByAhu[ahuId].MixedX),"D1C actual wet coil dehumidification");
Check(wetRun.CoilWaterSide.All(r=>r.SignedKwh<0&&r.WaterReturnCelsius>r.WaterSupplyCelsius&&Math.Abs(r.ResidualKwh)<1e-9),"D1C water-side sensible plus latent balance");
Check(wetRun.Ledger.Zip(wetRun.Ventilation).All(p=>Math.Abs(p.First.Postings.Where(r=>r.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.CoilAirTransfer).Sum(r=>r.SignedKwh)+p.Second.CoilCoolingKwh)<1e-9),"D1C total wet coil generation receipt once");
Check(wetRun.Ventilation[0].EndHumidityRatio["Z1"]<dryCool.Ventilation[0].EndHumidityRatio["Z1"]&&wetRun.Ventilation.All(v=>v.MaximumHumidityResidualKg<1e-8),"D1C native vapor state feedback and mass closure");
var steamRun=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),steam:[new(ahuId,.007,.2)]);
Check(steamRun.Ventilation.All(v=>v.ThermalByAhu[ahuId].HumidifierWaterKg>0&&v.ThermalByAhu[ahuId].SteamHumidificationUsefulKwh<=.2+1e-9&&v.MaximumHumidityResidualKg<1e-8),"D1C steam water and power limitation");
Check(steamRun.Ledger.Zip(steamRun.Ventilation).All(p=>Math.Abs(p.First.FinalCarrierKwh-p.Second.FanElectricKwh-p.Second.AuxiliaryElectricKwh-p.Second.ThermalByAhu[ahuId].SteamHumidificationUsefulKwh)<1e-9),"D1C steam electricity purchased once");
Check(steamRun.Ventilation[0].EndHumidityRatio["Z1"]>native.Ventilation[0].EndHumidityRatio["Z1"],"D1C humidifier updates native zone humidity");
Console.WriteLine(FormattableString.Invariant($"D1C wet cooling={wetRun.Ventilation[0].CoilCoolingKwh:R}; condensate={wetRun.Ventilation[0].ThermalByAhu[ahuId].CoolingCondensateKg:R}; supplyX={wetRun.Ventilation[0].SupplyByAhu[ahuId].SupplyX:R}; steam={steamRun.Ventilation[0].ThermalByAhu[ahuId].SteamHumidificationUsefulKwh:R}"));
Console.WriteLine($"R7H6D1C FINAL: {n}/{n} PASS");
var limitedWet=H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[wetControl with {MaximumKw=.5}]);
Check(limitedWet.Ventilation[0].CoilCoolingKwh<=.5+1e-9&&limitedWet.Ventilation[0].ThermalByAhu[ahuId].CoolingCondensateKg<wetRun.Ventilation[0].ThermalByAhu[ahuId].CoolingCondensateKg,"D1C curtailed wet coil reduces sensible and latent transfer");
Reject(()=>H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[wetControl with {Wet=new(12,.25,.009)}]),"D1C rejects apparatus dew point below water approach");
var failedWetBridge=VentFactory(30,.014,.014);
Reject(()=>H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),ventilationFactory:()=>failedWetBridge,coils:[wetControl]),"D1C wet coil nonconvergence rejected");
Check(failedWetBridge.Completed.Count==0&&failedWetBridge.ClosedLoop!.PreviousHumidityRatio["Z1"]==.014,"D1C rejected trial leaves humidity state unchanged");
Console.WriteLine($"R7H6D1C EXTENDED FINAL: {n}/{n} PASS");
// D1C2: explicit vapor sensible enthalpy and condensate outlet.
var exactWet=wetControl with {Wet=wetControl.Wet! with {FullEnthalpy=true}};
var exactRun=H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[exactWet]);
var exactState=exactRun.Ventilation[0].SupplyByAhu[ahuId];
var exactCond=exactRun.Ventilation[0].ThermalByAhu[ahuId].CoolingCondensateKg;
var exactMass=exactCond/(exactState.MixedX-exactState.SupplyX);
var cpExact=.000279;
// Fixture plant cp is inspected below; use independently declared fixture cp.
Check(exactCond>0&&exactState.CondensateDrainCelsius==13&&exactRun.CoilWaterSide.All(r=>Math.Abs(r.ResidualKwh)<1e-8),"D1C2 explicit drain enthalpy and water closure");
Check(Math.Abs(exactRun.Ventilation[0].CoilCoolingKwh-(exactMass*(cpExact*(exactState.MixedC-exactState.ExecutedPostCoolingC!.Value)+(2501*(exactState.MixedX-exactState.SupplyX)+1.86*(exactState.MixedX*exactState.MixedC-exactState.SupplyX*exactState.ExecutedPostCoolingC!.Value)-4.186*13*(exactState.MixedX-exactState.SupplyX))/3600)))<1e-9,"D1C2 independent moist-air enthalpy check");
var rhControl=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.MoistAirRuntime.ZoneHumidityControl("Z1",.4,1);
var rhRun=H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[exactWet with {TargetSupplyCelsius=30,Wet=exactWet.Wet! with {TargetHumidityRatio=.014,ZoneControl=rhControl}}]);
Check(rhRun.Ventilation[0].ThermalByAhu[ahuId].CoolingCondensateKg>0,"D1C2 zone relative humidity triggers cooling independently of temperature");
var reheatGraph=wetGraph with {Circuits=[wetGraph.Circuits[0],new("AH-H","AHU reheat","Heating",35,30)]};
var reheatGen=Unit("RH","AH-H");
var reheatSnap=EquipmentAdmission.Inspect(reheatGraph,MultiEmitterAuthoring.Resolve(reheatGraph,[]),[new("P",Plant(GeneratorArrangement.Independent,cgen,reheatGen))],null,[],[],"accepted");
var reheatStep=csStep with {Circuits=[csStep.Circuits[0],authoredPolicy with {CircuitId="AH-H"}]};
var reheatControl=new H6.CoilControl(ahuId,"AH-H",GeneratorService.Heating,24,35,4){WaterSide=new(1000,400),Reheat=true};
var reheatRun=H6.Calculate(reheatSnap,Canon.Initialize(reheatSnap),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{reheatStep},new[]{reheatStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),coils:[exactWet,reheatControl]);
Check(reheatRun.Ventilation.All(v=>v.CoilCoolingKwh>0&&v.CoilHeatingKwh>0),"D1C2 simultaneous dehumidification and reheat with independent generators");
Check(reheatRun.Ventilation.Zip(reheatRun.Ledger).All(p=>Math.Abs(p.Second.Postings.Where(r=>r.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.CoilAirTransfer).Sum(r=>Math.Max(0,r.SignedKwh))-p.First.CoilHeatingKwh)<1e-8),"D1C2 distinct heating and cooling ledger postings");
Console.WriteLine(FormattableString.Invariant($"D1C2 exact cooling={exactRun.Ventilation[0].CoilCoolingKwh:R}; condensate={exactCond:R}; reheat={reheatRun.Ventilation[0].CoilHeatingKwh:R}; supply={reheatRun.Ventilation[0].SupplyByAhu[ahuId].SupplyC:R}"));
Console.WriteLine($"R7H6D1C2 FINAL: {n}/{n} PASS");
var exactSteam=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),steam:[new(ahuId,.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1}]);
var es=exactSteam.Ventilation[0].ThermalByAhu[ahuId];var esState=exactSteam.Ventilation[0].SupplyByAhu[ahuId];
Check(es.HumidifierWaterKg>0&&Math.Abs(es.SteamHumidificationUsefulKwh-es.HumidifierWaterKg*(2687-41.86)/3600)<1e-9&&es.SteamHumidificationUsefulKwh<=.2+1e-9,"D1C2 exact steam feed water and electrical cap");
Check(Math.Abs(exactSteam.Ledger[0].Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.SteamToAir).Sum(p=>p.SignedKwh)-es.HumidifierWaterKg*2687/3600)<1e-9,"D1C2 steam energy includes feed-water enthalpy without extra purchased electricity");
var evapRun=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),steam:[new(ahuId,.012,0){FeedWaterCelsius=15,MaximumWaterKg=.5,Evaporative=true}]);
var ev=evapRun.Ventilation[0].ThermalByAhu[ahuId];var evState=evapRun.Ventilation[0].SupplyByAhu[ahuId];
Check(ev.HumidifierWaterKg>0&&ev.HumidifierWaterKg<=.5+1e-9&&ev.SteamHumidificationUsefulKwh==0&&ev.EvaporativeHumidityHeatKwh>0&&evState.SupplyC<evState.MixedC,"D1C2 evaporative humidification cools air and respects water budget");
Check(Math.Abs(evapRun.Ledger[0].FinalCarrierKwh-evapRun.Ventilation[0].FanElectricKwh-evapRun.Ventilation[0].AuxiliaryElectricKwh)<1e-9,"D1C2 ideal evaporative humidification no fictitious thermal carrier");
Console.WriteLine(FormattableString.Invariant($"D1C2 steam electric={es.SteamHumidificationUsefulKwh:R}; water={es.HumidifierWaterKg:R}; evap water={ev.HumidifierWaterKg:R}; evap supply={evState.SupplyC:R}"));
Console.WriteLine($"R7H6D1C2 EXTENDED FINAL: {n}/{n} PASS");

// D1C3 exact upstream mixing/recovery, independent exhaust receipt and automatic sensible/wet selection.
var exactPassive=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(exactChain:true));
Check(exactPassive.Ventilation.All(v=>v.MoistAirByAhu.Count==1&&v.MoistAirByAhu.Values.All(b=>Math.Abs(b.DryAirResidualKg)<=1e-6&&Math.Abs(b.VaporResidualKg)<1e-8&&Math.Abs(b.EnergyResidualKwh)<1e-8)),"D1C3 passive whole AHU dry air, moisture and enthalpy closure");
var balance=exactPassive.Ventilation[0].MoistAirByAhu[ahuId];
Check(Math.Abs(balance.OutdoorDryKg*(G.MoistEnthalpy(cpExact,balance.RecoveredC,balance.RecoveredX)-G.MoistEnthalpy(cpExact,balance.OutdoorC,balance.OutdoorX))-balance.ExhaustDryKg*(G.MoistEnthalpy(cpExact,balance.ReturnC,balance.ReturnX)-G.MoistEnthalpy(cpExact,balance.ExhaustC,balance.ExhaustX)))<1e-9,"D1C3 recovery enthalpy conserved between independent streams");
Check(exactPassive.Ledger.All(l=>l.AhuMoistAirBalances.Count==1)&&Math.Abs(exactPassive.Ledger[0].FinalCarrierKwh-native.Ledger[0].FinalCarrierKwh)<1e-9,"D1C3 exact air boundary attached without second carrier input");
var autoWet=H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014,exactChain:true),coils:[exactWet with {Wet=exactWet.Wet! with {AutomaticDryWet=true}}]);
Check(autoWet.Ventilation.All(v=>v.MoistAirByAhu[ahuId].CondensateKg>0&&Math.Abs(v.MoistAirByAhu[ahuId].EnergyResidualKwh)<1e-8),"D1C3 automatic wet operation and whole AHU conservation");
var autoDryControl=new H6.CoilControl(ahuId,"AH-C",GeneratorService.Cooling,10,20,3){WaterSide=new(1000,200),Wet=new(21,.25,.009){FullEnthalpy=true,AutomaticDryWet=true}};
var autoDry=H6.Calculate(coilCoolingSnapshot,Canon.Initialize(coilCoolingSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014,exactChain:true),coils:[autoDryControl]);
Check(autoDry.Ventilation.All(v=>v.CoilCoolingKwh>0&&v.MoistAirByAhu[ahuId].CondensateKg==0&&Math.Abs(v.MoistAirByAhu[ahuId].EnergyResidualKwh)<1e-8),"D1C3 automatic dry operation on safe water temperature");
var fullReheat=H6.Calculate(reheatSnap,Canon.Initialize(reheatSnap),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{reheatStep},new[]{reheatStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014,exactChain:true),coils:[exactWet,reheatControl]);
Check(fullReheat.Ventilation.All(v=>v.MoistAirByAhu[ahuId].HeatingKwh>0&&v.MoistAirByAhu[ahuId].CoolingKwh>0&&Math.Abs(v.MoistAirByAhu[ahuId].EnergyResidualKwh)<1e-8),"D1C3 exact whole AHU wet plus reheat closure");
var fullSteam=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(exactChain:true),steam:[new(ahuId,.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1}]);
Check(fullSteam.Ventilation.All(v=>v.MoistAirByAhu[ahuId].AddedWaterKg>0&&v.MoistAirByAhu[ahuId].SteamElectricKwh>0&&Math.Abs(v.MoistAirByAhu[ahuId].EnergyResidualKwh)<1e-8),"D1C3 exact whole AHU steam balance");
var fullEvap=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(exactChain:true),steam:[new(ahuId,.012,0){FeedWaterCelsius=15,MaximumWaterKg=.5,Evaporative=true}]);
Check(fullEvap.Ventilation.All(v=>v.MoistAirByAhu[ahuId].AddedWaterKg>0&&v.MoistAirByAhu[ahuId].SteamElectricKwh==0&&Math.Abs(v.MoistAirByAhu[ahuId].EnergyResidualKwh)<1e-8),"D1C3 exact whole AHU evaporative balance");
Reject(()=>H6.Calculate(wetSnapshot,Canon.Initialize(wetSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{csStep},new[]{csStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014,exactChain:true),coils:[exactWet with {Wet=exactWet.Wet! with {AutomaticDryWet=true,ApparatusDewPointCelsius=21}}]),"D1C3 unresolved below-dewpoint coil surface rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(exactChain:true),steam:[new(ahuId,.007,.2)]),"D1C3 legacy humidification rejected in exact chain");
Console.WriteLine(FormattableString.Invariant($"D1C3 passive residual={balance.EnergyResidualKwh:R}; exhaust={balance.ExhaustC:R}; wet={autoWet.Ventilation[0].CoilCoolingKwh:R}; dry={autoDry.Ventilation[0].CoilCoolingKwh:R}; reheat={fullReheat.Ventilation[0].CoilHeatingKwh:R}"));
Console.WriteLine($"R7H6D1C3 FINAL: {n}/{n} PASS");

var changeover=H6.Calculate(reheatSnap,Canon.Initialize(reheatSnap),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{reheatStep},new[]{reheatStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.003,.004,exactChain:true,secondOutdoorX:.016),coils:[exactWet with {Wet=exactWet.Wet! with {AutomaticDryWet=true}},reheatControl]);
var firstAuto=changeover.Ventilation[0].MoistAirByAhu[ahuId];var secondAuto=changeover.Ventilation[1].MoistAirByAhu[ahuId];
Check(firstAuto.CoolingKwh>0&&firstAuto.CondensateKg==0&&firstAuto.HeatingKwh==0&&secondAuto.CondensateKg>0&&secondAuto.HeatingKwh>0,"D1C3 same installed coil changes dry to wet and activates reheat only for dehumidification");
Check(Math.Abs(firstAuto.EnergyResidualKwh)<1e-8&&Math.Abs(secondAuto.EnergyResidualKwh)<1e-8,"D1C3 automatic seasonal changeover preserves whole AHU closure");
var moistureRecoveryRun=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(exactChain:true,moistureRecovery:.3,zone2InitialX:.007));
var mb=moistureRecoveryRun.Ventilation[0].MoistAirByAhu[ahuId];
Check(mb.RecoveredX>mb.OutdoorX&&mb.ExhaustX<mb.ReturnX&&Math.Abs(mb.OutdoorDryKg*(mb.RecoveredX-mb.OutdoorX)-mb.ExhaustDryKg*(mb.ReturnX-mb.ExhaustX))<1e-9,"D1C3 nonzero moisture recovery closed across both air streams");
Check(Math.Abs(mb.SupplyDryKg*G.MoistEnthalpy(cpExact,mb.MixedC,mb.MixedX)-(mb.OutdoorDryKg*G.MoistEnthalpy(cpExact,mb.RecoveredC,mb.RecoveredX)+(mb.SupplyDryKg-mb.OutdoorDryKg)*G.MoistEnthalpy(cpExact,mb.ReturnC,mb.ReturnX)))<1e-8,"D1C3 enthalpy weighted mixed air with distinct humidities");
Console.WriteLine(FormattableString.Invariant($"D1C3 changeover dry={firstAuto.CoolingKwh:R}; wet={secondAuto.CoolingKwh:R}; condensate={secondAuto.CondensateKg:R}; reheat={secondAuto.HeatingKwh:R}; recovered humidity={mb.RecoveredX:R}"));
Console.WriteLine($"R7H6D1C3 EXTENDED FINAL: {n}/{n} PASS");

// R7H6 D2A: actual accepted comfort, causal operative bands and immutable retries.
var comfortPerson=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Occupant(true,1.2,.7,.1,0,"MODEL:TEST-OCCUPANTS");
var comfortProfiles=new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Occupant>>{{"Z1",new[]{comfortPerson,comfortPerson}},{"Z2",new[]{comfortPerson with {Occupied=false},comfortPerson with {Occupied=false}}}};
var comfortCfg=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Configuration(comfortProfiles);
var comfortReport=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg);
var comfortFirst=comfortReport.Comfort.Single(x=>x.ZoneId=="Z1"&&x.Hour==0);
Check(comfortReport.Comfort.Count==4&&comfortFirst.WholeBody is not null&&comfortReport.Comfort.Where(x=>x.ZoneId=="Z2").All(x=>x.WholeBody is null),"D2A occupied PMV and unoccupied exclusion for every accepted zone/hour");
var ch=comfortReport.Thermal.Hours[0];var comfortX=comfortReport.Ventilation[0].EndHumidityRatio["Z1"];
var cpa=101325*comfortX/(.62198+comfortX);
var directPmv=Ivancalc.Epb.Iso7730.Iso7730Calculator.Calculate(new(ch.AirTemperatureCelsius["Z1"],ch.MeanRadiantTemperatureCelsius["Z1"],.1,null,cpa,1.2,.7));
Check(Math.Abs(comfortFirst.WholeBody!.Pmv-directPmv.Pmv)<1e-12&&Math.Abs(comfortFirst.WholeBody.PpdPercent-directPmv.PpdPercent)<1e-12&&Math.Abs(comfortFirst.VapourPressurePa!.Value-cpa)<1e-9,"D2A PMV PPD from accepted native humidity and actual matrix temperatures");
Check(Math.Abs(comfortFirst.OperativeCelsius-.5*(comfortFirst.AirCelsius+comfortFirst.MrtCelsius))<1e-12&&comfortFirst.MrtProvenance==Ivancalc.Epb.Iso7730.ExistingMrtComfort.MrtGap,"D2A solver operative temperature and MRT provenance");
Check(comfortReport.Ledger.Select(x=>x.FinalCarrierKwh).SequenceEqual(native.Ledger.Select(x=>x.FinalCarrierKwh))&&comfortReport.Thermal.Hours.Select(x=>x.DeliveredHvacWatts["Z1"]).SequenceEqual(native.Thermal.Hours.Select(x=>x.DeliveredHvacWatts["Z1"])),"D2A reporting only does not post duplicate energy or alter HVAC");
var comfortControlled=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Control=new(.05,1,1,.5)});
var ca0=comfortControlled.Comfort.Single(x=>x.ZoneId=="Z1"&&x.Hour==0);var ca1=comfortControlled.Comfort.Single(x=>x.ZoneId=="Z1"&&x.Hour==1);
Check(ca0.Applied==ca0.Authored&&ca0.PreviousPmv is null&&ca1.PreviousPmv==ca0.WholeBody!.Pmv&&ca1.Applied.HeatingCelsius>ca1.Authored.HeatingCelsius&&ca1.Applied.HeatingCelsius-ca1.Authored.HeatingCelsius<=1,"D2A causal cold comfort correction bounded and based on previous accepted PMV");
Check(comfortControlled.Thermal.Hours[1].RequestedPhysicalHvacWatts!["Z1"]>comfortReport.Thermal.Hours[1].RequestedPhysicalHvacWatts!["Z1"]&&Math.Abs(comfortControlled.Thermal.Hours[1].UnmetHeatingSetpointKelvin["Z1"]-Math.Max(0,ca1.Applied.HeatingCelsius-ca1.OperativeCelsius))<1e-10,"D2A applied operative band actually controls matrix demand and unmet temperature");
var comfortRepeat=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Control=new(.05,1,1,.5)});
Check(comfortRepeat.Comfort.SequenceEqual(comfortControlled.Comfort)&&cInitial.NextHour==0,"D2A deterministic fresh-run state and immutable original plant state");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,comfort:comfortCfg),"D2A missing physical humidity owner rejected");
var suppliedProfiles=comfortProfiles.ToDictionary(x=>x.Key,x=>(IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Occupant>)x.Value.Select(o=>o with {VapourPressurePa=1000,HumiditySourceId="MODEL:TEST-HUMIDITY"}).ToArray());
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Occupants=suppliedProfiles}),"D2A competing humidity owner rejected");
var suppliedRun=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,comfort:comfortCfg with {Occupants=suppliedProfiles});
Check(suppliedRun.Comfort.First(x=>x.ZoneId=="Z1").VapourPressurePa==1000,"D2A sourced humidity without Stage J2");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Control=new()}),"D2A nonconverged hour rejects comfort transaction");
Console.WriteLine(FormattableString.Invariant($"D2A PMV={comfortFirst.WholeBody.Pmv:R}; PPD={comfortFirst.WholeBody.PpdPercent:R}; Tair={comfortFirst.AirCelsius:R}; MRT={comfortFirst.MrtCelsius:R}; RH={comfortFirst.RelativeHumidityPercent:R}; correctedHeating={ca1.Applied.HeatingCelsius:R}; demand={comfortControlled.Thermal.Hours[1].RequestedPhysicalHvacWatts!["Z1"]:R}"));
Console.WriteLine($"R7H6D2A FINAL: {n}/{n} PASS");
var invalidHumidity=suppliedProfiles.ToDictionary(x=>x.Key,x=>(IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Occupant>)x.Value.Select(o=>o with {VapourPressurePa=3000}).ToArray());
var invalidComfort=H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,comfort:comfortCfg with {Occupants=invalidHumidity,Control=new()});
Check(invalidComfort.Comfort.Where(x=>x.ZoneId=="Z1").All(x=>x.Status==IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Status.OutsideApplicability&&x.WholeBody is null&&x.Applied==x.Authored),"D2A out of applicability marked explicitly and not used for control");
var warmupComfort=H6.Calculate(cSnap,cInitial,h6zones.Select(z=>z with {InitializationHours=1,AnnualHours=1}).ToArray(),h6walls,h6schedule,h6weights,h6fractions,comfort:comfortCfg with {Occupants=suppliedProfiles,Control=new()});
Check(warmupComfort.Comfort.Where(x=>x.Hour==0).All(x=>x.Status==IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Status.InitializationExcluded&&x.WholeBody is null)&&warmupComfort.Comfort.Where(x=>x.Hour==1).All(x=>x.Applied==x.Authored),"D2A initialization excluded from reporting and feedback");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Control=new(MaxCorrectionK:-1)}),"D2A invalid control settings rejected");
var narrowZones=h6zones.Select(z=>z with {Boundary=z.Boundary with {CoolingSetpointCelsius=[20.75d,20.75d]}}).ToArray();
var narrowComfort=H6.Calculate(cSnap,cInitial,narrowZones,h6walls,h6schedule,h6weights,h6fractions,ventilationFactory:()=>VentFactory(),comfort:comfortCfg with {Control=new(0,10,10,.5)});
Check(narrowComfort.Comfort.Where(x=>x.Hour==1).All(x=>x.Applied.CoolingCelsius-x.Applied.HeatingCelsius>=.5-1e-10)&&Math.Abs(narrowComfort.Comfort.Single(x=>x.Hour==1&&x.ZoneId=="Z1").Applied.HeatingCelsius-20.25)<1e-10,"D2A minimum operative band prevents contradictory setpoints");
Console.WriteLine($"R7H6D2A EXTENDED FINAL: {n}/{n} PASS");
var hotPerson=comfortPerson with {Clo=.5};
var hotProfiles=new Dictionary<string,IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyComfortEvaluation.Occupant>>{{"Z1",new[]{hotPerson with {Occupied=false},hotPerson with {Occupied=false}}},{"Z2",new[]{hotPerson,hotPerson}}};
var hotComfort=H6.Calculate(authoredCoolSnapshot,Canon.Initialize(authoredCoolSnapshot),h6CoolZones,h6walls,new IReadOnlyList<Canon.Substep>[] {new[]{humidStep},new[]{humidStep}},new Dictionary<string,double>{{"CEIL/Z2",1}},new Dictionary<string,double>(),ventilationFactory:()=>VentFactory(30,.014,.014),comfort:new(hotProfiles,new(.05,1,1,.5)));
var hotFirst=hotComfort.Comfort.Single(x=>x.ZoneId=="Z2"&&x.Hour==0);var hotSecond=hotComfort.Comfort.Single(x=>x.ZoneId=="Z2"&&x.Hour==1);
Console.WriteLine(FormattableString.Invariant($"D2A hot PMV={hotFirst.WholeBody?.Pmv:R}; correctedCooling={hotSecond.Applied.CoolingCelsius:R}; operative={hotFirst.OperativeCelsius:R}"));
Check(hotFirst.WholeBody is {Pmv:>.05}&&hotSecond.Applied.CoolingCelsius<hotSecond.Authored.CoolingCelsius&&hotSecond.Applied.HeatingCelsius==hotSecond.Authored.HeatingCelsius,"D2A warm comfort correction lowers only cooling setpoint");
Check(hotComfort.Thermal.Hours[1].RequestedPhysicalHvacWatts!["Z2"]<=humidRun.Thermal.Hours[1].RequestedPhysicalHvacWatts!["Z2"]+1e-8&&hotComfort.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"D2A warm control obeys physical cooling demand and envelope energy closure");
Console.WriteLine($"R7H6D2A COMPLETE FINAL: {n}/{n} PASS");

// R7H6 D2B physical lighting owner, native EN factors, and actual task-lux actuator.
var lightStart=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
LightingHourInput LightInput(int h,string circuit="L1",string zone="Z1")=>new(zone,circuit,"MODEL:LIGHT-RATING",lightStart.AddHours(h),1,100,1,1,1,1,0,5,2,.5,.8,.5,.6);
var lightSource=new EpbSourceReference("MODEL:LIGHT-TEST","2026",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var lightControl=new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.IlluminanceClosedLoop,500,0,"MODEL:LIGHT-ACTUATOR",lightSource){DeskIlluminanceModel=new("WIN",115,1,.02,0,"MODEL:DESK"),RatedArtificialIlluminanceLux=500,DimmingCurve=[new(0,0),new(.4,.6),new(1,1)]};
var lightCircuit=new Light.Circuit([new(LightInput(0),true,300,"MEASURED:DESK"),new(LightInput(1),true,600,"MEASURED:DESK")],lightControl,true);
var lightZones=h6zones.Select(z=>z.Zone.ZoneId=="Z1"?z with {Boundary=z.Boundary with {InternalHeatGainsWatts=[100d,100d]}}:z).ToArray();
var lightCfg=new Light.Configuration([lightCircuit],new Dictionary<string,IReadOnlyList<double>>{{"Z1",new[]{40d,40d}}},"MODEL:PROFILE-LIGHT");
var lightRun=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg);
var l0=lightRun.Lighting[0];var l1=lightRun.Lighting[1];
Check(lightRun.Lighting.Count==2&&Math.Abs(l0.PowerFraction!.Value-.6)<1e-12&&Math.Abs(l0.ArtificialLux!.Value-200)<1e-10&&l1.On==false,"D2B calibrated nonlinear dimming and sufficient daylight switch-off");
Check(Math.Abs(l0.Energy.OperationElectricalEnergyKwh-.06)<1e-12&&Math.Abs(l0.Energy.StandbyElectricalEnergyKwh-.006)<1e-12&&Math.Abs(l1.Energy.TotalElectricalEnergyKwh-.006)<1e-12,"D2B operation and standby counted separately");
Check(Math.Abs(l0.Energy.RetainedThermalEnergyWh-51)<1e-10&&Math.Abs(l0.Energy.ConvectiveHeatGainW-20.4)<1e-10&&Math.Abs(l0.Energy.RadiantHeatGainW-30.6)<1e-10,"D2B explicit retained and convective/radiant energy split");
var lightManualZones=lightZones.Select(z=>z.Zone.ZoneId=="Z1"?z with {Boundary=z.Boundary with {InternalHeatGainsWatts=[111d,63d]}}:z).ToArray();
var lightManual=H6.Calculate(cSnap,cInitial,lightManualZones,h6walls,h6schedule,h6weights,h6fractions);
Check(lightRun.Thermal.Hours.Zip(lightManual.Thermal.Hours).All(p=>Math.Abs(p.First.AirTemperatureCelsius["Z1"]-p.Second.AirTemperatureCelsius["Z1"])<1e-9&&Math.Abs(p.First.RequestedPhysicalHvacWatts!["Z1"]-p.Second.RequestedPhysicalHvacWatts!["Z1"])<1e-7),"D2B exact baseline replacement matches independent equivalent thermal input");
Check(lightRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3&&lightRun.Ledger.All(h=>h.MaxNodeResidualKwh<1e-8),"D2B accepted thermal and device energy closure");
Check(lightRun.Ledger.Zip(lightManual.Ledger).Zip(lightRun.Lighting).All(p=>Math.Abs(p.First.First.FinalCarrierKwh-p.First.Second.FinalCarrierKwh-p.Second.Energy.TotalElectricalEnergyKwh)<1e-10),"D2B purchased electricity posted once, separate from thermal gain");
Check(Math.Abs(lightRun.Ledger[0].Postings.Single(p=>p.Type==Energy.Kind.LightingExternal).SignedKwh-.015)<1e-12&&Math.Abs(lightRun.Ledger[0].LightingZoneKwh["Z1"]-.051)<1e-12,"D2B retained versus external lighting heat closure");
var factorCircuit=new Light.Circuit([new(LightInput(0) with {ConstantLightFactor=.8,OccupancyFactor=.5,DaylightFactor=.4}),new(LightInput(1) with {ConstantLightFactor=.8,OccupancyFactor=.5,DaylightFactor=.4})]);
var factorRun=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[factorCircuit]});
Check(factorRun.Lighting.All(r=>Math.Abs(r.Energy.OperationElectricalEnergyKwh-.016)<1e-12&&r.Energy.MethodId==EpbLightingBridge.HourlyRoute),"D2B native prepared-factor EN15193 energy path");
var binaryLight=lightControl with {DimmingCurve=null,SwitchOnDeficitLux=20,SwitchOffSurplusLux=20};
var binaryCircuit=new Light.Circuit([new(LightInput(0),true,450,"MODEL:DESK"),new(LightInput(1),true,490,"MODEL:DESK")],binaryLight);
var binaryRun=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[binaryCircuit]});
Check(binaryRun.Lighting.All(r=>r.On==true&&r.PowerFraction==1),"D2B causal binary hysteresis across accepted hours");
var vacantCircuit=binaryCircuit with {Hours=[binaryCircuit.Hours[0],binaryCircuit.Hours[1] with {Occupied=false}]};
var vacantRun=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[vacantCircuit]});
Check(vacantRun.Lighting[1].On==false&&vacantRun.Lighting[1].Energy.StandbyElectricalEnergyKwh>0,"D2B vacancy overrides previous on, standby preserved");
var groupControl=binaryLight with {SwitchOnDeficitLux=0,SwitchOffSurplusLux=0,SwitchingGroups=[new("A",200,.3),new("B",300,.7)]};
var groupRun=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[lightCircuit with {Control=groupControl,DimmingAvailable=false}]});
Check(Math.Abs(groupRun.Lighting[0].PowerFraction!.Value-.3)<1e-12&&groupRun.Lighting[0].ArtificialLux==200,"D2B independently switched calibrated lighting groups");
var twoLight=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[lightCircuit,new Light.Circuit([new(LightInput(0,"L2")),new(LightInput(1,"L2"))])]});
Check(twoLight.Lighting.Count==4&&Math.Abs(twoLight.Ledger[0].LightingZoneKwh["Z1"]-.134)<1e-12,"D2B multiple circuits per zone with one profile replacement");
Reject(()=>H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[lightCircuit,lightCircuit]}),"D2B duplicate physical circuit rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,h6zones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg),"D2B impossible profile replacement rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[lightCircuit with {Hours=[lightCircuit.Hours[0] with {Input=LightInput(0) with {OccupancyFactor=.5}},lightCircuit.Hours[1]]}]}),"D2B dynamic factors cannot double-derate operation");
Reject(()=>H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg with {Circuits=[lightCircuit with {Hours=[lightCircuit.Hours[0],lightCircuit.Hours[1] with {Input=LightInput(0)}]}]}),"D2B duplicated chronology rejected");
Reject(()=>Energy.WithLighting(lightRun.Ledger[0],lightRun.Ledger[0].LightingFingerprint!,[l0],lightRun.Thermal.Hours[0].PhysicalLightingGains!),"D2B duplicated ledger attachment rejected");
Reject(()=>Energy.WithLighting(lightManual.Ledger[0],lightRun.Ledger[0].LightingFingerprint!,[l0],new Dictionary<string,Iso52016UnifiedMultizoneMatrix.LightingGain>{{"Z1",new(40,0,0)}}),"D2B mismatched thermal receipt rejected");
Reject(()=>Energy.AggregateCarriers([lightRun.Ledger[0],factorRun.Ledger[1]]),"D2B incompatible lighting model fingerprint rejected");
var lightWarm=H6.Calculate(cSnap,cInitial,lightZones.Select(z=>z with {InitializationHours=1,AnnualHours=1}).ToArray(),h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg);
Check(lightWarm.Lighting[0].Initialization&&!lightWarm.Lighting[1].Initialization&&Math.Abs(Energy.AggregateReportingCarriers(lightWarm.Ledger).Values.Sum()-lightWarm.Ledger[1].FinalCarrierKwh)<1e-12,"D2B initialization gains retained but reporting carriers exclude initialization");
Reject(()=>H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),lighting:lightCfg),"D2B failed coupled hour rejected");
var lightRetry=H6.Calculate(cSnap,cInitial,lightZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg);
Check(lightRetry.Lighting.SequenceEqual(lightRun.Lighting)&&cInitial.NextHour==0,"D2B deterministic fresh retry without mutating accepted input state");
Console.WriteLine(FormattableString.Invariant($"D2B operation={l0.Energy.OperationElectricalEnergyKwh:R}; standby={l0.Energy.StandbyElectricalEnergyKwh:R}; retained={l0.Energy.RetainedThermalEnergyWh:R}; off={l1.Energy.TotalElectricalEnergyKwh:R}; matrixResidual={lightRun.Thermal.MaxAbsoluteHourlyResidualJoules:R}; actualDemand={lightRun.Thermal.Hours[0].RequestedPhysicalHvacWatts!["Z1"]:R}"));
Console.WriteLine($"R7H6D2B FINAL: {n}/{n} PASS");

// D2C: same physical optical state controls g, U and visible transmittance.
var envWindow=new Iso52016ElementInput("WIN",Iso52016ElementKind.TransparentExterior,4,null,1.4,0,Iso52016MassDistributionClass.D,0,.6,4,4,16,4,.5,"W"){DaylightTransmittance=.6};
var envZones=lightZones.Select(z=>z.Zone.ZoneId=="Z1"?z with {Elements=z.Elements.Append(envWindow).ToArray(),Boundary=z.Boundary with {IncidentSolarIrradianceByOrientationWattsPerSquareMetre=new Dictionary<string,IReadOnlyList<double>>{{"S",new[]{0d,0d}},{"W",new[]{500d,500d}}}}}:z).ToArray();
var envSignals=new[]{new Iso52016Part3HourlyControlSignal("DA","HE","RH","OCC-AW","GN","LN"),new Iso52016Part3HourlyControlSignal("DA","CO","RH","OCC-AW","GN","LN")};
var envSettings=new Iso52016Part3AdaptiveControlSettings(Iso52016Part3ControlType.Automatic,"external_or_integrated_roller_or_chromogenic","residential","ExRoChr-AUT-RES",TintFineToHighCelsius:0,TintHighToVeryHighCelsius:1);
var envBindings=Enumerable.Range(1,23).Select(i=>new Iso52016Part3AdaptiveStateBinding("WIN",i,1,new Iso52016Part3State("ENV-"+i,i==17?1.0:1.4,i==17?.1:.6,i==17?.1:.6,"Synthetic physical state"))).ToArray();
var envPlan=new Iso52016Part3AdaptiveControlPlan(envSettings,new(envBindings),envSignals);
var envCfg=new Env.Configuration([new("Z1",envPlan)],["L1"],"MODEL:ENV-TEST");
var envLight=lightCfg with {Circuits=[lightCircuit with {Hours=lightCircuit.Hours.Select(e=>e with {DeskDaylightLux=null,DaylightSourceId=null}).ToArray()}]};
var envRun=H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:envLight,envelope:envCfg);
var envA=envRun.Envelope[0];var envB=envRun.Envelope[1];
Console.WriteLine(FormattableString.Invariant($"D2C states={envA.States["WIN"].StateId},{envB.States["WIN"].StateId}; solar={envA.SolarWatts:R},{envB.SolarWatts:R}; lux={envRun.Lighting[0].DaylightLux:R},{envRun.Lighting[1].DaylightLux:R}; lighting={envRun.Lighting[0].Energy.OperationElectricalEnergyKwh:R},{envRun.Lighting[1].Energy.OperationElectricalEnergyKwh:R}; residual={envRun.Thermal.MaxAbsoluteHourlyResidualJoules:R}"));
Check(envRun.Envelope.Count==2&&envA.Control.ReferenceDecision!.StateNumber==1&&envB.Control.ReferenceDecision!.StateNumber==17,"D2C native automatic Part3 state change");
Check(envA.Control.TintInputSemantics=="Table26_AM1_current_calculated_observation"&&envA.Control.FinalOperativeTemperatureCelsius==envRun.Thermal.Hours[0].OperativeTemperatureCelsius["Z1"],"D2C native provisional observation and accepted thermal feedback");
Check(envRun.Thermal.Hours.Select((h,i)=>Math.Abs(h.SolarGainsWatts["Z1"]-envRun.Envelope[i].SolarWatts)<1e-9).All(x=>x)&&Math.Abs(envA.SolarWatts-1200)<1e-9&&Math.Abs(envB.SolarWatts-200)<1e-9,"D2C actual gTot applied to matrix");
Check(Math.Abs(envRun.Lighting[0].DaylightLux!.Value-690)<1e-9&&Math.Abs(envRun.Lighting[1].DaylightLux!.Value-115)<1e-9&&envRun.Lighting[0].On==false&&envRun.Lighting[1].On==true,"D2C same selected tauV determines daylight and lighting");
Check(envRun.Ledger.All(h=>h.EnvelopeFingerprint==envRun.Ledger[0].EnvelopeFingerprint&&h.LightingFingerprint is not null&&h.MaxNodeResidualKwh<1e-8)&&envRun.Thermal.MaxAbsoluteHourlyResidualJoules<1e-3,"D2C physical and carrier closure");
// Constant state physical reference checks U/g independently of interactive control.
var passivePlan=envPlan with {Settings=envSettings with {ControlType=Iso52016Part3ControlType.Passive,PassiveStateNumber=17},ControlSignals=envSignals};
var passiveCfg=envCfg with {Zones=[new("Z1",passivePlan)]};
var passiveRun=H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:envLight,envelope:passiveCfg);
var envStaticZones=envZones.Select(z=>z.Zone.ZoneId=="Z1"?z with {Elements=z.Elements.Select(e=>e.ElementId=="WIN"?e with {ThermalTransmittanceWattsPerSquareMetreKelvin=1,TotalSolarEnergyTransmittance=.1,DaylightTransmittance=.1}:e).ToArray()}:z).ToArray();
var staticLight=envLight with {Circuits=[lightCircuit with {Hours=lightCircuit.Hours.Select(e=>e with {DeskDaylightLux=115,DaylightSourceId="MODEL:STATIC"}).ToArray()}]};
var staticEnv=H6.Calculate(cSnap,cInitial,envStaticZones,h6walls,h6schedule,h6weights,h6fractions,lighting:staticLight);
Check(passiveRun.Thermal.Hours.Zip(staticEnv.Thermal.Hours).All(p=>Math.Abs(p.First.AirTemperatureCelsius["Z1"]-p.Second.AirTemperatureCelsius["Z1"])<1e-9&&Math.Abs(p.First.RequestedPhysicalHvacWatts!["Z1"]-p.Second.RequestedPhysicalHvacWatts!["Z1"])<1e-7),"D2C dynamic U/g and lighting match independent static reference");
var manualEnv=envCfg with {Zones=[new("Z1",envPlan with {Settings=envSettings with {ControlType=Iso52016Part3ControlType.Manual,ScenarioId="ExRoChr-MAN-RES"},ControlSignals=[envSignals[0],envSignals[1] with {OccupancyMode="UNOCC"}]})]};
var manualEnvRun=H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:envLight,envelope:manualEnv);
Check(manualEnvRun.Envelope[1].Control.ReferenceDecision!.StateNumber==manualEnvRun.Envelope[0].Control.ReferenceDecision!.StateNumber&&manualEnvRun.Envelope[1].Control.TintInputOperativeTemperatureCelsius==manualEnvRun.Thermal.Hours[0].OperativeTemperatureCelsius["Z1"],"D2C manual vacancy persistence and accepted previous TINT");
Reject(()=>H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:lightCfg,envelope:envCfg),"D2C competing prescribed daylight rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:envLight,envelope:envCfg with {Zones=[new("Z1",envPlan),new("Z1",envPlan)]}),"D2C duplicate zone envelope owner rejected");
Reject(()=>Energy.AggregateCarriers([envRun.Ledger[0],passiveRun.Ledger[1]]),"D2C mismatched envelope fingerprint rejected");
Reject(()=>H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,new(MaximumIterations:2,TemperatureToleranceKelvin:1e-12,SensibleSourceToleranceWatts:1e-12),lighting:envLight,envelope:envCfg),"D2C nonconvergent hour rejected");
var envRetry=H6.Calculate(cSnap,cInitial,envZones,h6walls,h6schedule,h6weights,h6fractions,lighting:envLight,envelope:envCfg);
Check(envRetry.Envelope.Select(e=>e.Control.DecisionId).SequenceEqual(envRun.Envelope.Select(e=>e.Control.DecisionId))&&envRetry.Lighting.SequenceEqual(envRun.Lighting)&&cInitial.NextHour==0,"D2C deterministic run-local retry");
Console.WriteLine($"R7H6D2C FINAL: {n}/{n} PASS");

// D3A: actual Assignment Plan contract instead of manually duplicated terminal IDs and weights.
var d3Plan=new IVANCALC.Eaw.Grasshopper.Goo.EawZoneAssignmentPlan(IsPlaceholder:false){ModelId="D3-building",EquipmentAdmissionSnapshot=authoredSnapshot,
 Rows=h6zones.Select(z=>new IVANCALC.Eaw.Grasshopper.Goo.EawZoneAssignmentRow(z.Zone.ZoneId,z.Zone.ZoneId,"D3-building",0,"Test","Use","Heat","None","None","None","Test","Test","Test","Test","Test")).ToArray(),
 ZoneHvacLimits=h6zones.ToDictionary(z=>z.Zone.ZoneId,z=>new IVANCALC.Eaw.Grasshopper.Goo.EawZoneHvacLimit(z.Zone.ZoneId,null,null,"Test","Test"){HeatingInstalled=z.Zone.ZoneId=="Z1",CoolingInstalled=false})};
var d3Graph=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3Plan,"D3-building");
Check(d3Graph.Terminals.Single().Id=="RAD/Z1"&&d3Graph.Terminals.Single().Weight==1&&d3Graph.PlantByEquipment["H1"]==d3Graph.PlantByEquipment["A"],"D3A canonical terminal and building-owned circuit/generator identity");
Check(d3Graph.Ownership.ZoneEmitters.Single().PathState==IVANCALC.Eaw.Core.TechnicalSystems.EawResolvedPathState.Complete,"D3A complete canonical upstream path");
var d3Step=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.StepPolicy(1,[authoredPolicy],[],[],Canon.Execution.Sequential);
IReadOnlyList<IReadOnlyList<IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.StepPolicy>> d3Calendar=[[d3Step],[d3Step]];
var d3Physics=new[]{new IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.TerminalPhysics("RAD")};
var d3Empty=new Dictionary<string,double>();
var d3=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Materialize(d3Plan,"D3-building",h6zones,d3Calendar,1.163,d3Physics);
Check(d3.Schedules.All(h=>h.Single().Terminals.Single().InstanceId=="RAD/Z1"&&h.Single().Terminals.Single().DemandKwh==0&&h.Single().OutdoorCelsius==5),"D3A automatic terminal boundary and exact weather source");
var d3Run=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Calculate(d3Plan,"D3-building",h6zones,h6walls,d3Calendar,1.163,d3Physics,d3Empty);
var d3Manual=H6.Calculate(authoredSnapshot,Canon.Initialize(authoredSnapshot),h6zones,h6walls,[[new Canon.Substep(1,5,[authoredBoundary],[authoredPolicy],[],new Dictionary<string,double>(),[],Canon.Execution.Sequential)],[new Canon.Substep(1,5,[authoredBoundary],[authoredPolicy],[],new Dictionary<string,double>(),[],Canon.Execution.Sequential)]],h6weights,d3Empty);
Check(d3Run.Thermal.Hours.Zip(d3Manual.Thermal.Hours).All(p=>Math.Abs(p.First.AirTemperatureCelsius["Z1"]-p.Second.AirTemperatureCelsius["Z1"])<1e-9&&Math.Abs(p.First.DeliveredHvacWatts["Z1"]-p.Second.DeliveredHvacWatts["Z1"])<1e-9)&&d3Run.FinalState.NextHour==2,"D3A automatically materialized direct calculation equals explicit reference");
var d3TankPlan=d3Plan with {EquipmentAdmissionSnapshot=cSnap};
var d3TankGraph=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3TankPlan,"D3-building");
Check(d3TankGraph.PlantByEquipment["ST"]==d3TankGraph.PlantByEquipment["H1"]&&d3TankGraph.Ownership.ZoneEmitters.Single().StorageIds.Contains("ST"),"D3A storage ownership follows physical charging/discharge links");
var d3TankStep=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.StepPolicy(.25,cStep.Circuits,cStep.Controls,cStep.AmbientBoundaries,cStep.Mode);
var d3TankRun=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Calculate(d3TankPlan,"D3-building",h6zones,h6walls,[[d3TankStep,d3TankStep,d3TankStep,d3TankStep],[d3TankStep,d3TankStep,d3TankStep,d3TankStep]],1.163,d3Physics,h6fractions);
Check(Math.Abs(d3TankRun.FinalState.Tanks["ST"].MeanCelsius-h6.FinalState.Tanks["ST"].MeanCelsius)<1e-9&&d3TankRun.Ledger.Count==2,"D3A automatic storage-coupled contracts equal explicit reference");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3Plan,"foreign"),"D3A foreign building rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3Plan with {ZoneHvacLimits=d3Plan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false})},"D3-building"),"D3A installed service mismatch rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Materialize(d3Plan,"D3-building",h6zones,d3Calendar,1.163,[]),"D3A missing physical policy rejected");
var d3MultiGraph=authoredGraph with {Terminals=[authoredGraph.Terminals[0],authoredGraph.Terminals[0] with {Id="RAD2",RatedWattsPerZone=1000}]};
var d3MultiSnap=EquipmentAdmission.Inspect(d3MultiGraph,MultiEmitterAuthoring.Resolve(d3MultiGraph,[new("Z1","Heating","S1")]),[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted");
var d3MultiPlan=d3Plan with {EquipmentAdmissionSnapshot=d3MultiSnap};
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3MultiPlan,"D3-building"),"D3A no implicit multi-emitter allocation");
var d3Multi=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3MultiPlan,"D3-building",ratedPowerAllocation:true);
Check(Math.Abs(d3Multi.Terminals.Single(t=>t.Id=="RAD/Z1").Weight-2d/3)<1e-12&&d3Multi.PlantByEquipment.Count==2,"D3A selected rated-power allocation without equipment duplication");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3MultiPlan,"D3-building",explicitWeights:new Dictionary<string,double>{{"RAD/Z1",.5},{"RAD2/Z1",.6}}),"D3A invalid explicit allocation rejected");
Console.WriteLine(FormattableString.Invariant($"D3A auto direct hours={d3Run.Ledger.Count}; delivery={d3Run.Thermal.Hours[0].DeliveredHvacWatts["Z1"]:R}; residual={d3Run.Thermal.MaxAbsoluteHourlyResidualJoules:R}; tank={d3TankRun.FinalState.Tanks["ST"].MeanCelsius:R}"));
Console.WriteLine($"R7H6D3A FINAL: {n}/{n} PASS");
var d3MultiRun=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Calculate(d3MultiPlan,"D3-building",h6zones,h6walls,d3Calendar,1.163,[new("RAD"),new("RAD2")],d3Empty,ratedPowerAllocation:true);
Check(d3MultiRun.Hours[0].Steps.Single().Sequential!.HeatingCircuits.Single().Terminals.Count==2&&d3MultiRun.Ledger.All(l=>l.MaxNodeResidualKwh<1e-8),"D3A multi-emitter allocation admitted only in resolved research graph");
Check(d3MultiSnap.CanonicalDraft!.Issues.Any(i=>i.StartsWith("EAW-TS-041"))&&d3Multi.ResolvedModel.ZoneEmissionAssignments.All(a=>a.LoadFraction.HasValue),"D3A original draft remains held and resolved graph contains actual fractions");
var d3SharedSnap=EquipmentAdmission.Inspect(authoredGraph,MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S1")]),[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted");
var d3SharedPlan=d3Plan with {EquipmentAdmissionSnapshot=d3SharedSnap,ZoneHvacLimits=d3Plan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=true})};
var d3Shared=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3SharedPlan,"D3-building");
Check(d3Shared.Terminals.Count==2&&d3Shared.PlantByEquipment.Count==2&&d3Shared.Ownership.BuildingEquipment.Single(e=>e.Id=="A").ServedZoneIds.Count==2,"D3A two zone instances share one generator and circuit");
var h9start=n;
var h9capacity=d3Shared.PlantCapacity.Single();
Check(h9capacity.EmitterRatedWatts==4000 && h9capacity.GeneratorRatedWatts==10000 && h9capacity.Status==IVANCALC.Eaw.Grasshopper.Runtime.Generation.PlantCapacity.State.Sufficient,"REF9H 2 distinct zone emitters sum once; shared generator rating once");
Check(d3Shared.Ownership.BuildingEquipment.All(e=>e.BuildingId=="D3-building"),"REF9H common circuit and plant have explicit building owner");
var h9Foreign=d3SharedPlan with {Rows=d3SharedPlan.Rows.Select(r=>r.ZoneId=="Z2"?r with {BuildingId="B2"}:r).ToArray()};
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(h9Foreign,"D3-building"),"REF9H cross-building shared plant fails closed");
var h9Small=Unit("A","H1") with {HeatingPerformance=Unit("A","H1").HeatingPerformance! with {ConstantCapacityKw=3}};
var h9SmallSnap=EquipmentAdmission.Inspect(authoredGraph,MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S1")]),[new("P1",Plant(GeneratorArrangement.Independent,h9Small))],null,[],[],"accepted");
var h9SmallGraph=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3SharedPlan with {EquipmentAdmissionSnapshot=h9SmallSnap},"D3-building");
Check(h9SmallGraph.PlantCapacity.Single() is {GeneratorRatedWatts:3000,EmitterRatedWatts:4000,Status:IVANCALC.Eaw.Grasshopper.Runtime.Generation.PlantCapacity.State.Undersized},"REF9H undersized shared generator flagged without automatic capacity inflation");
var h9Run=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Calculate(d3SharedPlan,"D3-building",[H6Zone("Z1",2000),H6Zone("Z2",2000)],h6walls,d3Calendar,1.163,d3Physics,d3Empty);
Check(h9Run.Hours.All(h=>h.Steps.Single().Sequential!.HeatingCircuits.Single().Terminals.Count==2)&&h9Run.Ledger.All(l=>l.MaxNodeResidualKwh<1e-8),"REF9H coupled two-zone shared-circuit calculation closes energy ledger");
Check(h9Run.Thermal.Hours.All(h=>h.DeliveredHvacWatts["Z1"]>=0&&h.DeliveredHvacWatts["Z2"]>=0)&&h9Run.Thermal.Hours.Sum(h=>h.DeliveredHvacWatts["Z1"]+h.DeliveredHvacWatts["Z2"])>0,"REF9H thermal calculation uses both zone owners");
Console.WriteLine($"REF9H SHARED checks {n-h9start}/{n-h9start}");

Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3Plan with {EquipmentAdmissionSnapshot=authoredSnapshot with {Plants=[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1") with {Enabled=false}))]}},"D3-building"),"D3A mutated physical snapshot rejected");
var d3Pending=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted",sourceSettings:[new("P1","UnresolvedPump","1")]);
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Materialize(d3Plan with {EquipmentAdmissionSnapshot=d3Pending},"D3-building",h6zones,d3Calendar,1.163,d3Physics),"D3A active unmaterialized setting cannot be silently ignored");
Console.WriteLine($"R7H6D3A EXTENDED FINAL: {n}/{n} PASS");
var d3SeparateGraph=new MultiEmitterAuthoring.Graph(graph.Circuits,[authoredGraph.Terminals[0],authoredGraph.Terminals[0] with {Id="RAD2",SetId="S2",CircuitId="H2"}]);
var d3SeparateProjection=MultiEmitterAuthoring.Resolve(d3SeparateGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S2")]);
var d3SeparateSnap=EquipmentAdmission.Inspect(d3SeparateGraph,d3SeparateProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1"))),new("P2",Plant(GeneratorArrangement.Independent,Unit("B","H2")))],null,[],[],"accepted");
var d3Separate=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3SharedPlan with {EquipmentAdmissionSnapshot=d3SeparateSnap},"D3-building");
Check(d3Separate.PlantByEquipment["H1"]==d3Separate.PlantByEquipment["A"]&&d3Separate.PlantByEquipment["H2"]==d3Separate.PlantByEquipment["B"]&&d3Separate.PlantByEquipment["H1"]!=d3Separate.PlantByEquipment["H2"],"D3A independent generator responsibilities preserved");
var h9Separate=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(h9Foreign with {EquipmentAdmissionSnapshot=d3SeparateSnap},"D3-building");
Check(h9Separate.Ownership.BuildingEquipment.Single(x=>x.Id=="A").BuildingId=="D3-building"&&h9Separate.Ownership.BuildingEquipment.Single(x=>x.Id=="B").BuildingId=="B2"&&h9Separate.PlantCapacity.Count==2,"REF9H independent plants retain distinct building owners and separate ratings");

var d3BivSnap=EquipmentAdmission.Inspect(d3SeparateGraph,d3SeparateProjection,[new("P1",bivalent)],null,[],[],"accepted");
var d3Biv=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3SharedPlan with {EquipmentAdmissionSnapshot=d3BivSnap},"D3-building");
Check(d3Biv.PlantByEquipment.Values.Distinct().Count()==1&&d3Biv.Ownership.ZoneEmitters.All(e=>e.GeneratorIds.Count==2),"D3A common bivalent group preserves both supplier links");
Check(d3Biv.PlantCapacity.Single().Status==IVANCALC.Eaw.Grasshopper.Runtime.Generation.PlantCapacity.State.Unresolved,"REF9H bivalent capacity not invented by summing incompatible ratings");

var d3Cross=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A"))),new("P2",Plant(GeneratorArrangement.Independent,Unit("B","H1")))],new([cTank],"Test"),[],[],"accepted");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Resolve(d3Plan with {EquipmentAdmissionSnapshot=d3Cross},"D3-building"),"D3A ambiguous cross-plant storage path rejected");
var d3CoolPlan=d3Plan with {EquipmentAdmissionSnapshot=authoredCoolSnapshot,ZoneHvacLimits=d3Plan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false,CoolingInstalled=p.Key=="Z2"})};
var d3CoolStep=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.StepPolicy(1,[authoredCoolPolicy],[],[],Canon.Execution.Sequential,new Dictionary<string,double>{{"Z2",14}});
var d3CoolRun=IVANCALC.Eaw.Grasshopper.Runtime.Generation.BuildingEquipmentGraph.Calculate(d3CoolPlan,"D3-building",h6CoolZones,h6walls,[[d3CoolStep],[d3CoolStep]],1.163,[new("CEIL",ExponentOverride:1.1,DewPointMargin:2)],d3Empty);
Check(d3CoolRun.Thermal.Hours.All(h=>h.DeliveredHvacWatts["Z2"]<0&&h.DeliveredHvacWatts["Z1"]==0)&&d3CoolRun.Hours.All(h=>h.Steps.Single().Sequential!.CoolingCircuits.Single().BranchCelsius==16),"D3A automatic cooling contracts preserve explicit dew-point protection");
Console.WriteLine($"R7H6D3A OWNERSHIP AND COOLING FINAL: {n}/{n} PASS");
// D3B: static passports generate all substep contracts from the authored physical graph.
var hp=new Hydro.Passport(1.163,"Water property fixture",[new("H1",25,75,false,false,"Branch limits")],[new("RAD","Rated radiator")],[],[],Canon.Execution.Sequential);
var hh=new Hydro.Hour[]{new(7,[1d]),new(8,[1d])};
var prepared=Hydro.Materialize(d3Plan,"D3-building",h6zones,hp,hh);
Check(prepared.Contracts.Schedules.All(x=>x.Single().Circuits.Single().Method==GeneratorSupplyMethod.Fixed)&&prepared.Sources.Any(s=>s.EquipmentId=="A"&&s.Parameter=="Heating/DHW performance"),"D3B fixed circuit and generator provenance automatically resolved");
var hr=Hydro.Calculate(d3Plan,"D3-building",h6zones,h6walls,hp,hh);
Check(hr.Thermal.Hours.Zip(d3Run.Thermal.Hours).All(x=>Math.Abs(x.First.DeliveredHvacWatts["Z1"]-x.Second.DeliveredHvacWatts["Z1"])<1e-9),"D3B static passport equals D3A manual calendar");
var hcSnap=EquipmentAdmission.Inspect(curveGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[new("S1","Heating",curveGraph.Circuits[0].SupplyCurve!)],[],"accepted",sourceSettings:[new("S1","HeatingSupplyControl","\"WEATHER_COMPENSATED\"")]);
var hcPlan=d3Plan with {EquipmentAdmissionSnapshot=hcSnap};
var hc=Hydro.Calculate(hcPlan,"D3-building",h6zones,h6walls,hp,hh);
Check(hc.Hours.All(h=>h.Steps.Single().Sequential!.HeatingCircuits.Single().BranchCelsius==45)&&hcSnap.UnexecutedSettings.Length==1,"D3B weather selector and authored curve executed without mutating original admission");
Reject(()=>Hydro.Materialize(hcPlan,"D3-building",h6zones,hp with {Circuits=[hp.Circuits[0] with {Method=GeneratorSupplyMethod.Fixed}]},hh),"D3B conflicting method rejected");
var hpDist=hp with {Circuits=[hp.Circuits[0] with {Distribution=new(new(zoned.Supply.Id,10,zoned.Supply.UaWPerK/10,zloc,"Supply measured length and linear UA"),new(zoned.Return.Id,10,zoned.Return.UaWPerK/10,zloc,"Return measured length and linear UA"),zoned.Circulator,zoned.MinimumGeneratorCelsius,zoned.MaximumGeneratorCelsius,zoned.ColdPipesProtected,"Pump design point")}]};
var hdSnap=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted",sourceSettings:[new("S1","HeatingPumpControl","\"VARIABLE_FLOW\"")]);
var hd=Hydro.Calculate(d3Plan with {EquipmentAdmissionSnapshot=hdSnap},"D3-building",h6zones,h6walls,hpDist,hh);
Check(hd.Hours.All(h=>h.Steps.Single().Distribution.Single().PumpElectricKwh>0)&&hd.Thermal.Hours.Zip(distRun.Thermal.Hours).All(x=>Math.Abs(x.First.AirTemperatureCelsius["Z1"]-x.Second.AirTemperatureCelsius["Z1"])<1e-9),"D3B length times linear UA and actual variable-flow pump reproduce manual thermal reference");
// REF3C: identity and role rejection tests are independent of numeric agreement.
var ref3cModel=prepared.Contracts.Graph.ResolvedModel;
var ref3cBindings=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicEquipmentContracts.Bind(ref3cModel,authoredGraph,authoredProjection.Instances,hpDist.Circuits);
Check(ReferenceEquals(ref3cBindings.Single().Circuit,authoredGraph.Circuits.Single())&&ReferenceEquals(ref3cBindings.Single().Node,ref3cModel.Circuits.Single())&&ReferenceEquals(ref3cBindings.Single().Terminals.Single(),authoredProjection.Instances.Single()),"REF3C existing equipment objects retained");
void RejectBinding(IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalSystemModel m,MultiEmitterAuthoring.Instance[] terminals,Hydro.Passport p,string label)=>Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicEquipmentContracts.Bind(m,authoredGraph,terminals,p.Circuits),label);
RejectBinding(ref3cModel,authoredProjection.Instances,hpDist with {Circuits=[hpDist.Circuits[0] with {Distribution=hpDist.Circuits[0].Distribution! with {Pump=zoned.Circulator with {Id="H1"}}} ]},"REF3C pump cannot alias circuit");
RejectBinding(ref3cModel,authoredProjection.Instances,hpDist with {Circuits=[hpDist.Circuits[0] with {Distribution=hpDist.Circuits[0].Distribution! with {Pump=zoned.Circulator with {Id="PS"}}} ]},"REF3C pump cannot alias pipe");
RejectBinding(ref3cModel,authoredProjection.Instances.Select(t=>t with {Definition=t.Definition with {Technology="FLOOR_HEATING"}}).ToArray(),hpDist,"REF3C stale terminal definition rejected");
RejectBinding(ref3cModel with {Circuits=ref3cModel.Circuits.Select(c=>c with {DesignSupplyTemperatureCelsius=75}).ToArray()},authoredProjection.Instances,hpDist,"REF3C inconsistent circuit temperature rejected");
RejectBinding(ref3cModel with {Connections=[]},authoredProjection.Instances,hpDist,"REF3C missing circuit edge rejected");
var ref3cReceipt=hd.Hours[0].Steps.Single().Distribution.Single();
var ref3cOwners=ref3cReceipt.ResolveEquipmentOwnership();
Check(ref3cOwners.Pump.DeviceId==zoned.Circulator.Id&&ref3cOwners.Supply.DeviceId==zoned.Supply.Id&&ref3cOwners.Return.DeviceId==zoned.Return.Id,"REF3C physical pump and pipe role ownership");
Check((ref3cReceipt with {AmbientHeat=ref3cReceipt.AmbientHeat.Reverse().ToArray()}).ResolveEquipmentOwnership()==ref3cOwners,"REF3C receipt order independent");
Reject(()=> (ref3cReceipt with {Owners=null}).ResolveEquipmentOwnership(),"REF3C missing role ownership rejected");
Reject(()=> (ref3cReceipt with {Owners=ref3cReceipt.Owners! with {PumpId="foreign"}}).ResolveEquipmentOwnership(),"REF3C foreign pump identity rejected");
Reject(()=>Hydro.Materialize(d3Plan with {EquipmentAdmissionSnapshot=hdSnap},"D3-building",h6zones,hp,hh),"D3B pump selector without physical pump rejected");
Reject(()=>Hydro.Materialize(d3Plan with {EquipmentAdmissionSnapshot=d3Pending},"D3-building",h6zones,hp,hh),"D3B unknown active setting stays held");
var ht=hp with {Circuits=[hp.Circuits[0] with {Mixer=true}],Mode=Canon.Execution.SimultaneousFourPort,Tanks=[new("ST",55,cStep.AmbientBoundaries.Single(),.6,"Physical charging outlet",1000,[new("H1",2000)])]};
var th=new Hydro.Hour[]{new(7,[.25,.25,.25,.25]),new(8,[.25,.25,.25,.25])};
// REF3D: native equipment binding and declared national identities are distinct from allocations.
var ref3dModel=d3TankGraph.ResolvedModel;
var ref3dBindings=Installed.Bind(cSnap,ref3dModel);
Check(ReferenceEquals(ref3dBindings.Generators.Single().Equipment,cSnap.Plants.Single().Plant.Generators.Single())&&ReferenceEquals(ref3dBindings.Storage.Single().Equipment,cTank),"REF3D existing generator and tank objects retained");
Reject(()=>Installed.Bind(cSnap,ref3dModel with {StorageUnits=ref3dModel.StorageUnits.Select(t=>t with {VolumeLitres=t.VolumeLitres+1}).ToArray()}),"REF3D stale tank volume rejected");
Reject(()=>Installed.Bind(cSnap,ref3dModel with {GeneratorUnits=ref3dModel.GeneratorUnits.Select(g=>g with {TechnologyId="Boiler"}).ToArray()}),"REF3D stale generator technology rejected");
Reject(()=>Installed.Bind(cSnap,ref3dModel with {Plants=ref3dModel.Plants.Select(p=>p with {GeneratorUnitIds=[]}).ToArray()}),"REF3D missing plant ownership rejected");
Reject(()=>Installed.Bind(cSnap,ref3dModel with {StorageUnits=[]}),"REF3D missing tank rejected");
var ref3dDef=new NN.H5056HeatingDhwDefinition(new("Z1"),NN.H5056HeatingDhwPreset.EfhGroundwaterHeatPump,"REF3D test"){
 NativeGeneratorIdentity=new("P","A",new("Z1"),NN.H5056GeneratorKind.HeatPump,NN.H5056EnergyCarrier.Electricity,true,false,"ZONE_MANAGER: explicit test identity"),
 StorageTopology=[new(NN.H5056StorageServiceRole.SpaceHeating,"buffer",cTank.VolumeLitres,"conditioned","REF3D fixture"){PhysicalStorageId="ST"}]};
var ref3dNational=Installed.CompareNational(cSnap,ref3dModel,[ref3dDef]);
Check(ref3dNational.Count==2&&ref3dNational.All(r=>r.IdentityMatched)&&ReferenceEquals(ref3dNational[0].Generator!.Equipment,ref3dBindings.Generators.Single().Equipment)&&ReferenceEquals(ref3dNational[1].Tank!.Equipment,cTank),"REF3D explicit national IDs bind original objects without posting");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {NativeGeneratorIdentity=null}])[0].IdentityMatched,"REF3D no inferred generator identity");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {NativeGeneratorIdentity=ref3dDef.NativeGeneratorIdentity! with {GeneratorId="foreign"}}])[0].IdentityMatched,"REF3D foreign national generator ID unresolved");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {NativeGeneratorIdentity=ref3dDef.NativeGeneratorIdentity! with {ServesDhw=true}}])[0].IdentityMatched,"REF3D undeclared DHW route unresolved");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {StorageTopology=[ref3dDef.StorageTopology[0] with {VolumeLitres=cTank.VolumeLitres+1}]}])[1].IdentityMatched,"REF3D national tank volume conflict detected");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {StorageTopology=[ref3dDef.StorageTopology[0] with {PhysicalStorageId=""}]}])[1].IdentityMatched,"REF3D catalog type not tank identity");
Check(!Installed.CompareNational(cSnap,ref3dModel,[ref3dDef with {StorageTopology=[ref3dDef.StorageTopology[0] with {ServiceRole=NN.H5056StorageServiceRole.DomesticHotWater}]}])[1].IdentityMatched,"REF3D tank service mismatch detected");
var ref3dBadPlant=ds.Sequential!.Generation with {Plants=ds.Sequential.Generation.Plants.Select(p=>p with {PlantId="foreign"}).ToArray()};
Reject(()=>Energy.Build(distSnap,distRun.Hours[0] with {Steps=[ds with {Sequential=ds.Sequential with {Generation=ref3dBadPlant}}]}),"REF3D receipt plant ownership mismatch rejected");
Reject(()=>Energy.Build(distSnap with {Connections=[]},distRun.Hours[0]),"REF3D energy receipt requires resolved physical connection");
Console.WriteLine("REF3D installed equipment checks completed");
var htRun=Hydro.Calculate(d3TankPlan,"D3-building",h6zones,h6walls,ht,th);
Check(Math.Abs(htRun.FinalState.Tanks["ST"].MeanCelsius-h6Active.FinalState.Tanks["ST"].MeanCelsius)<1e-9&&htRun.Hours.SelectMany(h=>h.Steps).Sum(s=>s.Simultaneous!.Storage["ST"].ChargedKwh)>0,"D3B authored hysteresis storage and automatic repeated substeps match reference");
Reject(()=>Hydro.Materialize(d3TankPlan,"D3-building",h6zones,ht,hh.Select(h=>h with {ExternalChargeKw=new Dictionary<string,double>{{"ST",1}}}).ToArray()),"D3B external override cannot replace authored hysteresis");
var hcool=hp with {Circuits=[new("C1",7,25,false,true,"Cooling limits")],Terminals=[new("CEIL","Cooling exponent and margin",1.1,2)]};
var hcoolHours=hh.Select(h=>h with {DewPoints=new Dictionary<string,double>{{"Z2",14}}}).ToArray();
var hcoolRun=Hydro.Calculate(d3CoolPlan,"D3-building",h6CoolZones,h6walls,hcool,hcoolHours);
Check(hcoolRun.Hours.All(h=>h.Steps.Single().Sequential!.CoolingCircuits.Single().BranchCelsius==16),"D3B cooling dew point and authored terminal materialized");
// Standalone DHW storage with unconditioned zones: one repeated local-hour profile, not one draw per zone.
var hDhwPlan=d3Plan with {EquipmentAdmissionSnapshot=dhwSnap,ZoneHvacLimits=d3Plan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false,CoolingInstalled=false})};
var hdProfile=Enumerable.Range(0,24).Select(i=>i==7?100d:0d).ToArray();
var hDhwPassport=hp with {Circuits=[],Terminals=[],Tanks=[new("D1",65,new("D1",null,20,"External tank"),1,"DHW generator outlet")],Dhw=[new("D1",hdProfile,10,45,"Daily draw source")]};
var hDhwHours=new Hydro.Hour[]{new(7,[.5,.5],ExternalChargeKw:new Dictionary<string,double>{{"D1",2}}),new(8,[1d],ExternalChargeKw:new Dictionary<string,double>{{"D1",0}})};
var hdPrepared=Hydro.Materialize(hDhwPlan,"D3-building",h6zones,hDhwPassport,hDhwHours);
Check(hdPrepared.Contracts.Schedules[0].Sum(s=>s.Dhw!.Single().Litres)==100&&hdPrepared.Contracts.Schedules[1].Single().Dhw!.Single().Litres==0,"D3B local-hour DHW volume conserved across substeps");
var hdRun=Hydro.Calculate(hDhwPlan,"D3-building",h6zones,h6walls,hDhwPassport,hDhwHours);
Check(Math.Abs(hdRun.Hours[0].Steps.Sum(s=>s.Sequential!.DhwDeliveredLitres["D1"])-100)<1e-9&&hdRun.Ledger.All(l=>l.MaxNodeResidualKwh<1e-8),"D3B physical DHW calendar and ledger close");
Reject(()=>Hydro.Materialize(hDhwPlan,"D3-building",h6zones,hDhwPassport,hDhwHours.Select(h=>h with {ExternalChargeKw=null}).ToArray()),"D3B external charging schedule required");
Console.WriteLine(FormattableString.Invariant($"D3B direct={hr.Thermal.Hours[0].DeliveredHvacWatts["Z1"]:R}; curve={hc.Hours[0].Steps.Single().Sequential!.HeatingCircuits.Single().BranchCelsius:R}; pump={hd.Hours[0].Steps.Single().Distribution.Single().PumpElectricKwh:R}; tank={htRun.FinalState.Tanks["ST"].MeanCelsius:R}; DHW={hdRun.Hours[0].Steps.Sum(s=>s.Sequential!.DhwDeliveredLitres["D1"]):R}"));
Console.WriteLine($"R7H6D3B FINAL: {n}/{n} PASS");

// D3C: use actual assignment plan, frozen luminaire, occupancy and weather sources.
var d3cDay=new EpbHourlyDiversityProfile(Enumerable.Repeat(1d,24).ToArray(),Enumerable.Repeat(1d,24).ToArray(),Enumerable.Repeat(1d,24).ToArray());
var d3cProfile=new EpbOccupancyOperatingProfile("Use","Test",0,24,0,7,24,8760,null,null,null,null,null,null,null,20,26,20,26,null,null,null,null,null,null,null,d3cDay,d3cDay,lightSource){HumanPhysiology=new(1.2,.7,.5,20,26,0,"MODEL:PHYSIOLOGY"),LightingRuntimeControl=lightControl};
var d3cUses=new Dictionary<string,BI.EawUseContextDefinition>{{"Z1",new("Use",20,26,"MODEL:USE",OperatingProfile:d3cProfile)},{"Z2",new("Use",20,26,"MODEL:USE",OperatingProfile:d3cProfile)}};
var d3cPlan=d3Plan with {IndoorConditionsByZoneId=d3cUses,Rows=d3Plan.Rows.Select(r=>r.ZoneId=="Z1"?r with {Lighting="Custom"}:r).ToArray(),Systems=new EawBuildingSystems(IsPlaceholder:false){FrozenLuminaires=[new("Z1","L1",100,"MODEL:LIGHT-RATING","ZONE_MANAGER:EXCLUSIVE_DEVICE:L1")]}};
var d3cWeather=Enumerable.Range(0,2).Select(h=>new EpbWeatherSample(lightStart.AddHours(h),5,null,null,null,null,null)).ToArray();
var d3cOps=d3Plan.Rows.ToDictionary(r=>r.ZoneId,r=>(IReadOnlyList<EpbHourlyOperatingState>)Enumerable.Range(0,2).Select(h=>new EpbHourlyOperatingState(new DateOnly(2026,1,1),h+1,EpbOperationalDayType.Weekday,r.ZoneId=="Z1"?1:0,1,1,null,null,null,null,null,20,26,null)).ToArray());
var d3cCalendar=new Environmental.Calendar(d3cWeather,d3cOps,new Dictionary<string,IReadOnlyList<double>>{{"Z1",new[]{40d,40d}}},"MODEL:CALENDAR");
var d3cModel=new EawModel(IsPlaceholder:false){NativeEn15193Lighting=new(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",new[]{LightInput(0),LightInput(1)}}},"MODEL:LIGHT-SOURCE")};
var d3cHours=new Hydro.Hour[]{new(0,[1d]),new(1,[1d])};
var d3cComfort=d3Plan.Rows.Select(r=>new Environmental.ComfortZone(r.ZoneId,new[]{false,true},new[]{.1,.1},"MODEL:CLOTHING-VELOCITY",new[]{800d,800d},"MEASURED:VAPOUR")).ToArray();
var d3cPassport=new Environmental.Passport(d3cComfort,[new("Z1",new[]{300d,600d},"MEASURED:DESK")],[],[],"MODEL:ENVIRONMENT");
var d3cPrepared=Environmental.Materialize(d3cPlan,"D3-building",d3cModel,lightZones,hp,d3cHours,d3cCalendar,d3cPassport);
Check(d3cPrepared.Comfort!.Occupants["Z1"][1].Clo==.5&&!d3cPrepared.Comfort.Occupants["Z2"][0].Occupied&&d3cPrepared.Lighting!.Circuits.Single().Hours[0].Occupied==true,"D3C authored physiology and common occupancy schedule materialized");
var d3cRun=Environmental.Calculate(d3cPlan,"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(d3cRun.Lighting.Count==2&&Math.Abs(d3cRun.Lighting[0].Energy.OperationElectricalEnergyKwh-.06)<1e-12&&d3cRun.Lighting[1].Energy.OperationElectricalEnergyKwh==0&&d3cRun.Comfort.Count==4,"D3C automatic lighting and comfort run with physical hydronic contracts");
var d3cReference=H6.Calculate(authoredSnapshot,Canon.Initialize(authoredSnapshot),d3cPrepared.Hydronic.Contracts.Zones,h6walls,d3cPrepared.Hydronic.Contracts.Schedules,d3cPrepared.Hydronic.Contracts.Weights,d3cPrepared.Hydronic.StorageFractions,lighting:lightCfg,comfort:d3cPrepared.Comfort);
Check(d3cRun.Thermal.Hours.Zip(d3cReference.Thermal.Hours).All(x=>Math.Abs(x.First.AirTemperatureCelsius["Z1"]-x.Second.AirTemperatureCelsius["Z1"])<1e-9),"D3C materialized lighting matches manual reference");
var d3cAdaptive=new BI.EawAdaptiveControlDefinition("SHADE","WIN",envSettings,new(envBindings),null,Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,"MODEL:SHADING");
var d3cEnvelopePassport=d3cPassport with {Daylight=[],Adaptive=[new(d3cAdaptive,envSignals,"MODEL:HC-SIGNALS")],CoupledLightingIds=["L1"]};
var d3cEnvelopeRun=Environmental.Calculate(d3cPlan,"D3-building",d3cModel,envZones,h6walls,hp,d3cHours,d3cCalendar,d3cEnvelopePassport);
Check(d3cEnvelopeRun.Envelope.Count==2&&Math.Abs(d3cEnvelopeRun.Lighting[0].DaylightLux!.Value-690)<1e-9&&Math.Abs(d3cEnvelopeRun.Lighting[1].DaylightLux!.Value-115)<1e-9,"D3C authored adaptive catalog and actual irradiance coupled to frozen luminaire");
Reject(()=>Environmental.Materialize(d3cPlan,"D3-building",d3cModel,envZones,hp,d3cHours,d3cCalendar,d3cEnvelopePassport with {Daylight=d3cPassport.Daylight}),"D3C competing daylight owner rejected");
Reject(()=>Environmental.Materialize(d3cPlan,"D3-building",d3cModel,lightZones,hp,hh,d3cCalendar,d3cPassport),"D3C local DHW and weather chronology mismatch rejected");
Reject(()=>Environmental.Materialize(d3cPlan with {Systems=d3cPlan.Systems! with {FrozenLuminaires=[new("Z1","L1",101,"MODEL:LIGHT-RATING","ZONE_MANAGER:EXCLUSIVE_DEVICE:L1")]}},"D3-building",d3cModel,lightZones,hp,d3cHours,d3cCalendar,d3cPassport),"D3C foreign luminaire rating rejected");
Reject(()=>Environmental.Materialize(d3cPlan with {IndoorConditionsByZoneId=new Dictionary<string,BI.EawUseContextDefinition>()},"D3-building",d3cModel,lightZones,hp,d3cHours,d3cCalendar,d3cPassport),"D3C missing authored physiology rejected");
// Annual AHU source materialization, independently compare first native pressure state.
_=VentFactory(exactChain:true);
var d3cAhuPlan=d3Plan with {Systems=d3cFrozen,Rows=d3Plan.Rows.Select(r=>r with {Ventilation="Custom"}).ToArray()};
var d3cAhuWeather=Enumerable.Range(0,8760).Select(h=>new EpbWeatherSample(lightStart.AddHours(h),5,null,null,null,null,null,MoistureMixingRatioKgKg:.003)).ToArray();
var d3cFactory=Environmental.Ventilation(d3cAhuPlan,d3cVentModel!,new[]{"Z1","Z2"},d3cAhuWeather,0,8760)!;
var d3cDriver=d3cFactory();var d3cPrior=new Dictionary<string,double>{{"Z1",20},{"Z2",20}};var d3cFlow=d3cDriver.ResolveHour(0,d3cPrior,1);var d3cFlowRef=VentFactory(exactChain:true).ResolveHour(0,d3cPrior,1);
Check(EawFingerprint.Of(d3cFlow)==EawFingerprint.Of(d3cFlowRef)&&d3cFactory().Completed.Count==0,"D3C frozen AHU pressure source equals manual and factory creates fresh controller");
Reject(()=>Environmental.Ventilation(d3cAhuPlan,d3cVentModel!,new[]{"Z1","Z2"},d3cAhuWeather.Select((w,h)=>h==1?w with {DryBulbTemperatureC=6}:w).ToArray(),0,8760),"D3C AHU weather drift rejected before execution");
Reject(()=>Environmental.Ventilation(d3cAhuPlan with {Systems=d3cFrozen! with {NativeAirNetworks=[]}},d3cVentModel!,new[]{"Z1","Z2"},d3cAhuWeather,0,8760),"D3C missing native pressure network rejected");
Console.WriteLine(FormattableString.Invariant($"D3C lighting={d3cRun.Lighting[0].Energy.OperationElectricalEnergyKwh:R}; comfort={d3cRun.Comfort.Count}; daylight={d3cEnvelopeRun.Lighting[0].DaylightLux:R},{d3cEnvelopeRun.Lighting[1].DaylightLux:R}; residual={d3cEnvelopeRun.Thermal.MaxAbsoluteHourlyResidualJoules:R}"));
Console.WriteLine($"R7H6D3C FINAL: {n}/{n} PASS");
// The actual materializer prepends the source year tail, not fictitious new weather.
var replayZones=lightZones.Select(z=>z with {InitializationHours=1,AnnualHours=1}).ToArray();
var replayWeather=new[]{d3cWeather[1],d3cWeather[1]};
var replayOps=d3cOps.ToDictionary(p=>p.Key,p=>(IReadOnlyList<EpbHourlyOperatingState>)new[]{p.Value[1],p.Value[1]});
var replayCalendar=d3cCalendar with {Weather=replayWeather,Operating=replayOps};
var replayModel=d3cModel with {NativeEn15193Lighting=new(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",new[]{LightInput(1),LightInput(1)}}},"MODEL:LIGHT-SOURCE")};
var replayHours=new[]{d3cHours[1],d3cHours[1]};
var replayRun=Environmental.Calculate(d3cPlan,"D3-building",replayModel,replayZones,h6walls,hp,replayHours,replayCalendar,d3cPassport);
Check(replayRun.Lighting[0].Initialization&&!replayRun.Lighting[1].Initialization&&replayRun.Lighting[0].Energy.IntervalStartUtc.AddHours(1)==replayRun.Lighting[1].Energy.IntervalStartUtc,"D3C warm-up replay source and continuous internal lighting clock");
Reject(()=>Environmental.Materialize(d3cPlan,"D3-building",replayModel,replayZones,hp,replayHours,replayCalendar with {Weather=d3cWeather},d3cPassport),"D3C nonmatching initialization replay rejected");
var endWeather=d3cWeather.Select(w=>w with {Timestamp=w.Timestamp.AddHours(1)}).ToArray();
var endCalendar=d3cCalendar with {Weather=endWeather,TimestampMeaning=EpbWeatherTimestampMeaning.IntervalEnd};
var endModel=d3cModel with {NativeEn15193Lighting=new(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",new[]{LightInput(1),LightInput(2)}}},"MODEL:LIGHT-SOURCE")};
var endPrepared=Environmental.Materialize(d3cPlan,"D3-building",endModel,lightZones,hp,d3cHours,endCalendar,d3cPassport);
Check(endPrepared.Lighting!.Circuits[0].Hours[0].Input.IntervalStartUtc==lightStart,"D3C interval-end source maps to correct calculation interval start and DHW local hour");
Console.WriteLine($"R7H6D3C COMPLETE FINAL: {n}/{n} PASS");

// D3D: one static report before any physical hour is evaluated.
var pf=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(pf.CanMaterialize&&pf.Findings.Count==0&&pf.Sources.Count>0&&pf.ResolvedFingerprint==d3cPrepared.Hydronic.Contracts.Graph.Fingerprint,"D3D valid preflight resolves identical native contracts and source provenance");
var pfRepeat=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(pfRepeat.ResolvedFingerprint==pf.ResolvedFingerprint&&pfRepeat.Sources.SequenceEqual(pf.Sources),"D3D deterministic valid preflight");
var pfBadPlan=d3cPlan with {EquipmentAdmissionSnapshot=d3Pending,IndoorConditionsByZoneId=new Dictionary<string,BI.EawUseContextDefinition>()};
var pfBadHydro=hp with {Circuits=[],Terminals=[],FluidEvidence=""};
var pfBadCalendar=d3cCalendar with {BaselineLightingWatts=new Dictionary<string,IReadOnlyList<double>>(),Weather=d3cWeather.Select(w=>w with {DryBulbTemperatureC=7}).ToArray()};
var pfBadHours=d3cHours.Select(h=>h with {StepHours=[.5]}).ToArray();
var pfBad=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(pfBadPlan,"D3-building",d3cModel,lightZones,h6walls,pfBadHydro,pfBadHours,pfBadCalendar,d3cPassport);
Check(!pfBad.CanMaterialize&&pfBad.ResolvedFingerprint is null&&pfBad.Sources.Count==0&&new[]{"D3D-001","D3D-039","D3D-043","D3D-061","D3D-064","D3D-076","D3D-082"}.All(code=>pfBad.Findings.Any(f=>f.Code==code)),"D3D independent configuration failures accumulated without native dispatch");
Check(pfBad.Findings.Single(f=>f.Code=="D3D-061").Occurrences==2&&pfBad.Findings.Single(f=>f.Code=="D3D-061").FirstHour==0&&pfBad.Findings.All(f=>!string.IsNullOrWhiteSpace(f.Action)),"D3D calendar failures bounded by first hour and count; actionable diagnostics");
var pfBad2=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(pfBadPlan,"D3-building",d3cModel,lightZones,h6walls,pfBadHydro,pfBadHours,pfBadCalendar,d3cPassport);
Check(pfBad.Findings.SequenceEqual(pfBad2.Findings)&&pfBad.Summary==pfBad2.Summary,"D3D repeat invalid preflight stable");
Reject(()=>Environmental.Calculate(pfBadPlan,"D3-building",d3cModel,lightZones,h6walls,pfBadHydro,pfBadHours,pfBadCalendar,d3cPassport),"D3D research Calculate fail closed before thermal hour");
Check(IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones,[],hp,d3cHours,d3cCalendar,d3cPassport).Findings.Any(f=>f.Code=="D3D-012"),"D3D unsupported matrix topology diagnosed before runtime");
var pfDup=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones,h6walls,hp with {Circuits=[hp.Circuits[0],hp.Circuits[0]]},d3cHours,d3cCalendar,d3cPassport);
Check(pfDup.Findings.Any(f=>f.Code=="D3D-003"&&f.Owner=="H1"),"D3D duplicate source identity diagnosed");
var pfScalarSnap=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted",sourceSettings:[new("S1","HeatingEmitterExponent","1.3"),new("S1","HeatingEmitterConvective","0.7")]);
var pfScalarPlan=d3cPlan with {EquipmentAdmissionSnapshot=pfScalarSnap};
var pfScalar=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(pfScalarPlan,"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(pfScalar.CanMaterialize&&pfScalar.Sources.Any(s=>s.Parameter=="HeatingEmitterExponent")&&pfScalar.Sources.Any(s=>s.Parameter=="HeatingEmitterConvective")&&pfScalarSnap.UnexecutedSettings.Length==2,"D3D matching authored emitter scalar settings reconciled without changing legacy draft");
var pfScalarRun=Environmental.Calculate(pfScalarPlan,"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(pfScalarRun.Thermal.Hours.Zip(d3cRun.Thermal.Hours).All(x=>Math.Abs(x.First.AirTemperatureCelsius["Z1"]-x.Second.AirTemperatureCelsius["Z1"])<1e-9),"D3D reconciled scalar physical parity");
var pfConflictSnap=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1")))],null,[],[],"accepted",sourceSettings:[new("S1","HeatingEmitterExponent","1.5"),new("S1","HeatingEmitterConvective","0.2")]);
var pfConflict=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan with {EquipmentAdmissionSnapshot=pfConflictSnap},"D3-building",d3cModel,lightZones,h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(!pfConflict.CanMaterialize&&pfConflict.Findings.Count(f=>f.Code=="D3D-035")==2,"D3D both conflicting scalar declarations identified");
var pfReplay=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",replayModel,replayZones,h6walls,hp,replayHours,replayCalendar,d3cPassport);
Check(pfReplay.CanMaterialize,"D3D initialization replay remains admitted");
Console.WriteLine($"D3D combined invalid input: {pfBad.Findings.Count} findings; codes={string.Join(",",pfBad.Findings.Select(f=>f.Code).Distinct())}");
Console.WriteLine($"R7H6D3D COMPLETE FINAL: {n}/{n} PASS");
var pfClock=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones,h6walls,hp,hh,d3cCalendar with {Weather=d3cWeather.Select((w,h)=>h==1?w with {Timestamp=w.Timestamp.AddHours(2)}:w).ToArray()},d3cPassport);
Check(pfClock.Findings.Any(f=>f.Code=="D3D-066")&&pfClock.Findings.Any(f=>f.Code=="D3D-067")&&pfClock.Findings.Any(f=>f.Code=="D3D-068"),"D3D independent weather, occupancy and local-hour mismatch diagnostics");
var pfMalformed=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones.Select(z=>z with {Boundary=z.Boundary with {OutdoorAirTemperatureCelsius=[]}}).ToArray(),h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(!pfMalformed.CanMaterialize&&pfMalformed.Findings.Any(f=>f.Code=="D3D-013"),"D3D malformed thermal vector reported without indexing it");
Console.WriteLine($"R7H6D3D EXTENDED FINAL: {n}/{n} PASS");
var pfDuration=IVANCALC.Eaw.Grasshopper.Runtime.Generation.Preflight.Check(d3cPlan,"D3-building",d3cModel,lightZones.Select(z=>z with {Boundary=z.Boundary with {DurationSeconds=[1800d,3600d]}}).ToArray(),h6walls,hp,d3cHours,d3cCalendar,d3cPassport);
Check(!pfDuration.CanMaterialize&&pfDuration.Findings.Any(f=>f.Code=="D3D-023"&&f.FirstHour==0),"D3D rejects thermal duration incompatible with one-hour plant ledger");
Console.WriteLine($"R7H6D3D FINAL: {n}/{n} PASS");

// D4A native component integration: native geometry and climate -> EPB Model -> Calculate.
var d4src=new EpbSourceReference("D4A_NATIVE_FIXTURE","1",EvidenceStatus:EpbSourceEvidenceStatus.ValidationFixture);
var d4building=D4Building();var d4construction0=D4Construction(d4building,d4src);
var d4construction=d4construction0 with {OpaqueConstructions=d4construction0.OpaqueConstructions.ToDictionary(x=>x.Key,x=>x.Value with {ThermalPerformance=D4Performance(1d/1.17d,d4src)})};
var d4climate=D4Climate(d4src);
var d4uses=d3Plan.Rows.ToDictionary(r=>r.ZoneId,r=>{if(!BI.EawHourlyOperatingProfileResolver.TryResolveDefault("OFFICE",out var op,out var source))throw new Exception("D4 missing default profile");return new BI.EawUseContextDefinition("OFFICE",20,26,"MODEL:D4A",Array.Empty<string>(),op,source,false,false);});
var d4plan=d3Plan with {IndoorConditionsByZoneId=d4uses,Systems=new EawBuildingSystems(IsPlaceholder:false)};
var d4modelDa=new GH_TestDataAccess().WithInput(0,d4climate).WithInput(1,d4building).WithInput(2,d4construction).WithInput(3,d4plan).WithInput(5,true);
new EpbModelComponent().TestSolve(d4modelDa);
var d4model=((EawModelGoo)d4modelDa.Data[0]!).Value;
Check(d4model.PhysicalResearchOnly&&d4model.PhysicalEquipmentSnapshot is not null&&d4model.ResolvedEpbModel!.IsResolved,"D4A native EPB Model captures research-only assignment snapshot");
Check(EawCalculateCompleteComponent.AvailableCalculationModels(d4model).SequenceEqual(new[]{Native.Route}),"D4A research-only model exposes only physical route");
var d4pair=d4model.ResolvedEpbModel!.AnnexDInterfaces.Single();
var d4physical=d4construction.ResolveOpaque(BI.EawConstructionRole.InternalWall,d4pair.BoundaryIdsA.Single()).Construction!;
var d4layers=BI.EawIso52016SharedInterzoneMapper.PhysicalLayersFromConstruction(d4physical,true);
var d4owners=new Dictionary<string,BI.EawIso52016SharedInterzoneMapper.PhysicalLayerOwnership>{{d4pair.PairId,new(d4pair.PairId,d4layers,"MODEL:D4A:ORIENTED_WALL")}};
var d4request=new Native.Request(d4model.PhysicalEquipmentSnapshot!.Fingerprint,hp,new Environmental.Passport([],[],[],[],"MODEL:D4A"),"MODEL:D4A",Supplemental:new Native.Sources("MODEL:D4A",SharedWalls:d4owners));
var d4component=new EawCalculateCompleteComponent();
Native.Execution D4Solve(EawModel model,string route,bool run,object? request=null,BI.EawIncidentSolarField? solar=null){var da=new GH_TestDataAccess().WithInput(0,model).WithInput(1,run).WithInput(2,route);if(request is not null)da.WithInput(8,request);if(solar is not null)da.WithInput(5,solar);d4component.TestSolve(da);var x=(Native.Execution)da.Data[6]!;if(da.Data[0] is not null)throw new Exception("D4A legacy result leaked");return x;}
var d4pf=D4Solve(d4model,Native.Route,false,d4request);
Console.WriteLine(d4pf.Summary);
Check(d4pf.State==Native.Status.PreflightReady&&d4pf.PhysicalResult is null&&d4pf.Preflight.CanMaterialize,"D4A Run=false returns resolved preflight without physical hour");
var d4run=D4Solve(d4model,Native.Route,true,d4request);
Console.WriteLine(d4run.Summary);
Check(d4run.State==Native.Status.Completed&&d4run.PhysicalResult!.Ledger.Count==24&&d4run.PhysicalResult.Thermal.Hours.Any(h=>h.DeliveredHvacWatts["Z1"]>0),"D4A native Calculate executes actual installed heating and ledger on prepared weather");
Check(d4run.ExecutionFingerprint==d4pf.ExecutionFingerprint,"D4A preflight and execution source fingerprint parity");
Check(D4Solve(d4model,"ISO52016",true,d4request).Preflight.Findings.Single().Code=="D4A-012","D4A no legacy fallback even with explicitly requested legacy model");
Check(D4Solve(d4model,Native.Route,true).Preflight.Findings.Single().Code=="D4A-004","D4A missing request holds");
Check(D4Solve(d4model,Native.Route,true,"invalid").Preflight.Findings.Single().Code=="D4A-013","D4A untyped input holds");
Check(D4Solve(d4model,Native.Route,true,d4request with {SnapshotFingerprint="stale"}).Preflight.Findings.Single().Code=="D4A-005","D4A stale supplemental request holds");
Check(D4Solve(d4model with {ValueFingerprint="changed"},Native.Route,true,d4request).Preflight.Findings.Single().Code=="D4A-003","D4A changed Model fingerprint holds");
Check(D4Solve(d4model with {PhysicalResearchOnly=false,PhysicalEquipmentSnapshot=null},Native.Route,true,d4request).Preflight.Findings.Single().Code=="D4A-002","D4A research route on ordinary model holds");
var d4bad=D4Solve(d4model,Native.Route,true,d4request with {Hydronic=hp with {Circuits=[],Terminals=[],FluidEvidence=""}});
Check(d4bad.State==Native.Status.Hold&&d4bad.PhysicalResult is null&&d4bad.Preflight.Findings.Count>=3,"D4A multiple D3D diagnostics reach native Calculate without partial result");
Check(D4Solve(d4model with {NativeSharedWallLayersByPairId=d4owners},Native.Route,true,d4request).Preflight.Findings.Single().Code=="D4A-009","D4A duplicate shared-wall source rejected");
Check(Native.Execute(d4model,d4request,true,cancellationToken:new System.Threading.CancellationToken(true)).State==Native.Status.Cancelled,"D4A cancellation before materialization returns no physical result");
Console.WriteLine($"D4A native delivered heating={d4run.PhysicalResult!.Thermal.Hours.Sum(h=>h.DeliveredHvacWatts["Z1"])/1000:R} kWh; ledger={d4run.PhysicalResult.Ledger.Count}; residual={d4run.PhysicalResult.Thermal.MaxAbsoluteHourlyResidualJoules:R}");
Console.WriteLine($"R7H6D4A FINAL: {n}/{n} PASS");
// E4E2B fault injection: real native result/export plus direct archive contract.
if(Environment.GetEnvironmentVariable("R7H6_E4E2C_RESOURCE_PROBE") is string resourceRoot)
{
    int resourceChecks=0;void CheckResource(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("E4E2C RESOURCE PASS "+(++resourceChecks)+": "+message);}
    var before=Directory.EnumerateDirectories(resourceRoot).Count();
    using(var ram=Native.ExecuteAdaptiveEvidence(d4model,d4request,true,resourceRoot,new(0,64*1024*1024,0),0,0))
        CheckResource(ram.Decision.Choice==IVANCALC.Epb.Core.EvidenceStorageChoice.CompactRam&&ram.Result.State==Native.Status.Completed&&ram.Result.AcceptedEvidenceFingerprint==d4run.AcceptedEvidenceFingerprint,"adaptive RAM path preserves fingerprint");
    using(var disk=Native.ExecuteAdaptiveEvidence(d4model,d4request,true,resourceRoot,new(long.MaxValue,64*1024*1024,0),0,0))
        CheckResource(disk.Decision.Choice==IVANCALC.Epb.Core.EvidenceStorageChoice.BinaryDisk&&disk.Result.State==Native.Status.Completed&&disk.Result.AcceptedEvidenceFingerprint==d4run.AcceptedEvidenceFingerprint,"adaptive binary disk path preserves fingerprint");
    CheckResource(Directory.EnumerateDirectories(resourceRoot).Count()==before,"adaptive result disposal cleans scratch");
    using(var held=Native.ExecuteAdaptiveEvidence(d4model,d4request,true,resourceRoot,new(long.MaxValue,64*1024*1024,long.MaxValue),0,0))
        CheckResource(held.Decision.Choice==IVANCALC.Epb.Core.EvidenceStorageChoice.Hold&&held.Result.State==Native.Status.Hold&&held.Result.PhysicalResult is null,"working budget hold publishes no result");
    using(var quota=Native.ExecuteAdaptiveEvidence(d4model,d4request,true,resourceRoot,new(long.MaxValue,64,0),0,0))
        CheckResource(quota.Decision.Choice==IVANCALC.Epb.Core.EvidenceStorageChoice.BinaryDisk&&quota.Result.State==Native.Status.Failed&&quota.Result.PhysicalResult is null,"native scratch quota failure publishes no result");
    CheckResource(Directory.EnumerateDirectories(resourceRoot).Count()==before,"quota failure cleans scratch");
    Console.WriteLine("E4E2C RESOURCE FINAL "+resourceChecks+" PASS");
}
if(Environment.GetEnvironmentVariable("R7H6_E4E2B_PROBE") is string probeRoot)
{
    int probeCount=0;
    void VerifyProbe(bool ok,string label){if(!ok)throw new Exception("E4E2B PROBE FAIL: "+label);Console.WriteLine("E4E2B PROBE PASS "+(++probeCount)+": "+label);}
    bool ThrowsProbe<T>(Action action) where T:Exception {try{action();return false;}catch(T){return true;}}
    FileStream Table(IVANCALC.Epb.Core.AcceptedEvidenceArchive a,int i)=> (FileStream)((List<IDisposable>)typeof(IVANCALC.Epb.Core.AcceptedEvidenceArchive).GetField("files",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(a)!)[i];
    void FlipLast(FileStream f){f.Flush();f.Position=f.Length-1;int b=f.ReadByte();f.Position=f.Length-1;f.WriteByte((byte)(b^1));f.Flush();}
    string probeDir;
    IReadOnlyList<double> direct;
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    {
        probeDir=a.DirectoryPath;a.Begin();var b=new IVANCALC.Epb.Core.AcceptedReceiptBuffer<double>(a);
        double[] values=[-0d,double.Epsilon,-double.Epsilon,double.MaxValue,Math.PI,double.PositiveInfinity,double.NegativeInfinity,double.NaN];b.AddRange(values);b[4]=Math.E;values[4]=Math.E;direct=b.AsReadOnly();a.Seal();
        VerifyProbe(a.IsSealed&&direct.Count==8&&values.Select(BitConverter.DoubleToInt64Bits).SequenceEqual(direct.Select(BitConverter.DoubleToInt64Bits)),"IEEE-754 finite and canonical diagnostic value round-trip, revised index");
        VerifyProbe(BitConverter.DoubleToInt64Bits(direct[0])==BitConverter.DoubleToInt64Bits(-0d)&&direct[4]==Math.E&&direct[1]==double.Epsilon,"out-of-order indexed reads");
        VerifyProbe(ThrowsProbe<InvalidOperationException>(()=>b.Add(1))&&ThrowsProbe<InvalidOperationException>(()=>b[0]=1)&&ThrowsProbe<InvalidOperationException>(a.Begin),"sealed archive rejects mutation and reuse");
        VerifyProbe(ThrowsProbe<ArgumentOutOfRangeException>(()=>_=direct[-1])&&ThrowsProbe<ArgumentOutOfRangeException>(()=>_=direct[8]),"index bounds");
        FlipLast(Table(a,0));
        VerifyProbe(ThrowsProbe<InvalidDataException>(()=>_=direct[4]),"payload corruption rejected");
        FlipLast(Table(a,0));
        VerifyProbe(direct[4]==Math.E,"restored payload reads identically");
        Table(a,0).SetLength(Table(a,0).Length-1);
        VerifyProbe(ThrowsProbe<EndOfStreamException>(()=>_=direct[4]),"truncated record rejected");
    }
    VerifyProbe(!Directory.Exists(probeDir)&&ThrowsProbe<ObjectDisposedException>(()=>_=direct[0])&&ThrowsProbe<ObjectDisposedException>(()=>_=direct.Count),"disposal removes private directory and invalidates result views");
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    {
        var diskRun=Native.ExecuteDiskBacked(a,d4model,d4request,true);
        VerifyProbe(diskRun.State==Native.Status.Completed&&a.IsSealed&&diskRun.AcceptedEvidenceFingerprint==d4run.AcceptedEvidenceFingerprint,"24-hour native result fingerprint parity");
        VerifyProbe(ThrowsProbe<InvalidOperationException>(()=>Native.ExecuteDiskBacked(a,d4model,d4request,true))&&a.IsSealed,"second native execution cannot invalidate first result");
        var diskPhysicalProbe=diskRun.PhysicalResult!;var actual=diskPhysicalProbe.Thermal.Hours[23].AirTemperatureCelsius["Z1"];
        VerifyProbe(actual==d4run.PhysicalResult!.Thermal.Hours[23].AirTemperatureCelsius["Z1"]&&diskPhysicalProbe.Ledger[0].HourIndex==0&&diskPhysicalProbe.Ledger[23].HourIndex==23&&diskPhysicalProbe.Ledger[11].HourIndex==11,"random thermal and ledger hour access");
        if(diskPhysicalProbe.Thermal.Hours[23].AirTemperatureCelsius is IDictionary<string,double> detached)detached["Z1"]=999;
        VerifyProbe(diskPhysicalProbe.Thermal.Hours[23].AirTemperatureCelsius["Z1"]==actual,"detached read cannot mutate stored evidence");
        var target=Path.Combine(probeRoot,"e4e2b-probe-"+Guid.NewGuid().ToString("N")+".zip");
        var published=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Export(diskRun,d4model,target);
        VerifyProbe(published==target&&File.Exists(target),"native export publication");
        var original=System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(target));
        VerifyProbe(ThrowsProbe<InvalidOperationException>(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Export(diskRun,d4model,target))&&original.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(target))),"existing ZIP not overwritten");File.Delete(target);
        var probePhysicalReport=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(diskRun,d4model);
        var probeAtReport=IVANCALC.Eaw.Grasshopper.Runtime.Generation.AustrianReporting.Reconcile(diskRun,d4model);
        var probeNationalReport=IVANCALC.Eaw.Grasshopper.Runtime.Generation.NationalReporting.Reconcile(diskRun,d4model);
        FlipLast(Table(a,1));var corruptTarget=Path.Combine(probeRoot,"corrupt-"+Guid.NewGuid().ToString("N")+".zip");
        VerifyProbe(ThrowsProbe<InvalidDataException>(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Export(diskRun,d4model,corruptTarget))&&!File.Exists(corruptTarget),"corrupt ledger refuses export without publishing ZIP");
        // Simulate corruption after successful reconciliation, during the ZIP writer.
        var writer=typeof(IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport).GetMethod("WriteVerified",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        bool failedInsideWrite=false;
        try{writer.Invoke(null,[diskRun,d4model,corruptTarget,"","",probePhysicalReport,probeAtReport,probeNationalReport]);}
        catch(System.Reflection.TargetInvocationException ex) when(ex.InnerException is InvalidDataException){failedInsideWrite=true;}
        VerifyProbe(failedInsideWrite&&!File.Exists(corruptTarget)&&!Directory.EnumerateFiles(probeRoot,"*.tmp").Any(),"failure during ZIP write removes temporary output");

    }
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    {
        var folder=a.DirectoryPath;var cancelled=Native.ExecuteDiskBacked(a,d4model,d4request,true,cancellationToken:new CancellationToken(true));
        VerifyProbe(cancelled.State==Native.Status.Cancelled&&cancelled.PhysicalResult is null&&!Directory.Exists(folder),"cancelled native run cleans archive");
    }
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    {
        var folder=a.DirectoryPath;var held=Native.ExecuteDiskBacked(a,d4model,d4request with{SnapshotFingerprint="stale"},true);
        VerifyProbe(held.State==Native.Status.Hold&&held.PhysicalResult is null&&!Directory.Exists(folder),"preflight hold cleans archive");
    }
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    using(var cancelSource=new CancellationTokenSource())
    {
        var folder=a.DirectoryPath;int committed=0;
        using var obs=IVANCALC.Epb.Iso52016.Iso52016RuntimeObservation.Begin(ev=>{if(ev.Phase=="hour.accepted"){committed++;cancelSource.Cancel();}});
        var cancelled=Native.ExecuteDiskBacked(a,d4model,d4request,true,cancellationToken:cancelSource.Token);
        VerifyProbe(committed==1&&obs.FailureCount==0&&cancelled.State==Native.Status.Cancelled&&cancelled.PhysicalResult is null&&!Directory.Exists(folder),"cancellation after committed hour removes incomplete archive");
    }
    using(var a=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(probeRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"))
    {
        var folder=a.DirectoryPath;bool injected=false;
        using var obs=IVANCALC.Epb.Iso52016.Iso52016RuntimeObservation.Begin(ev=>{if(ev.Phase=="hour.accepted"&&ev.Hour==0&&!injected){FlipLast(Table(a,1));injected=true;}});
        var failed=Native.ExecuteDiskBacked(a,d4model,d4request,true);
        VerifyProbe(injected&&obs.FailureCount==0&&failed.State==Native.Status.Failed&&failed.PhysicalResult is null&&!Directory.Exists(folder),"corrupted accepted ledger fails calculation reconciliation and cleans archive");
    }
    Console.WriteLine("E4E2B PROBE FINAL "+probeCount+" PASS");
}

// D4B export from the actual native accepted Calculate execution.
var d4report=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(d4run,d4model);
Check(d4report.AcceptedHours==24&&d4report.ReportingHours==24&&d4report.InitializationHours==0,"D4B accepted calendar coverage");
var d4purchased=d4run.PhysicalResult!.Ledger.SelectMany(h=>h.Postings).Where(p=>p.Type==Energy.Kind.Carrier).Sum(p=>p.SignedKwh);
Check(Math.Abs(d4report.Reporting.Sum(x=>x.Kwh)-d4purchased)<1e-10&&Math.Abs(d4report.Monthly.Sum(x=>x.Kwh)-d4purchased)<1e-10&&Math.Abs(d4report.Devices.Sum(x=>x.Kwh)-d4purchased)<1e-10,"D4B physical postings, monthly and device reporting reconcile");
Check(d4run.Calendar.Count==24&&d4run.AcceptedEvidenceFingerprint?.Length==64,"D4B accepted calendar and evidence digest bound at Calculate");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(d4pf,d4model),"D4B preflight-only result rejected");
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(d4run,d4model with {ValueFingerprint="foreign"}),"D4B stale model rejected");
var d4tampered=d4run with {PhysicalResult=d4run.PhysicalResult with {Ledger=d4run.PhysicalResult.Ledger.Select((h,i)=>i==0?h with {CarrierKwh=new Dictionary<string,double>{{"Electricity",999}}}:h).ToArray()}};
Reject(()=>IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(d4tampered,d4model),"D4B changed accepted ledger rejected");
var d4directory=Path.Combine(Path.GetTempPath(),"R7H6D4B-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(d4directory);
try{
    var d4file=Path.Combine(d4directory,"fixture.physical.zip");var d4export=new EawResultExportV3Component();
    GH_TestDataAccess D4Export(bool run,object execution,string format="ZipEvidenceBundle",object? legacy=null){var da=new GH_TestDataAccess().WithInput(1,d4model).WithInput(3,format).WithInput(4,d4file).WithInput(6,run).WithInput(10,execution);if(legacy is not null)da.WithInput(0,legacy);d4export.TestSolve(da);return da;}
    var d4preview=D4Export(false,d4run);Check(!File.Exists(d4file)&&!((IEnumerable<string>)d4preview.Data[0]!).Any(),"D4B native Run=false has no file side effect");
    Check(!((IEnumerable<string>)D4Export(true,d4pf).Data[0]!).Any()&&!File.Exists(d4file),"D4B native rejected execution writes nothing");
    Check(!((IEnumerable<string>)D4Export(true,d4run,"Csv").Data[0]!).Any()&&!File.Exists(d4file),"D4B unsupported format cannot fall back");
    Check(!((IEnumerable<string>)D4Export(true,d4run,legacy:"legacy").Data[0]!).Any()&&!File.Exists(d4file),"D4B competing legacy input rejected");
    var d4written=D4Export(true,d4run);Check(((IEnumerable<string>)d4written.Data[0]!).Single()==d4file&&File.Exists(d4file),"D4B native Result Export writes accepted physical ZIP");
    using(var zip=System.IO.Compression.ZipFile.OpenRead(d4file)){
        string Read(string name){using var reader=new StreamReader(zip.GetEntry(name)!.Open());return reader.ReadToEnd();}
        using var manifest=System.Text.Json.JsonDocument.Parse(Read("manifest.json"));
        Check(manifest.RootElement.GetProperty("schema").GetString()=="ivancalc.r7h6.physical.v1"&&manifest.RootElement.GetProperty("acceptedEvidenceFingerprint").GetString()==d4run.AcceptedEvidenceFingerprint&&manifest.RootElement.GetProperty("nationalCompliance").GetString()=="Not evaluated","D4B manifest has physical provenance and no normative claim");
        Check(Read("hourly/ledger.jsonl").Split('\n',StringSplitOptions.RemoveEmptyEntries).Length==24&&Read("hourly/calendar.csv").Split('\n',StringSplitOptions.RemoveEmptyEntries).Length==25,"D4B exported accepted rows and calendar coverage");
        using var e3doc=System.Text.Json.JsonDocument.Parse(Read("reporting/at_reference_projection.json"));Check(e3doc.RootElement.GetProperty("schema").GetString()=="ivancalc.r7h6.at-reporting.v1"&&e3doc.RootElement.GetProperty("acceptedEvidenceFingerprint").GetString()==d4run.AcceptedEvidenceFingerprint,"E3 native ZIP separate reference projection");
        using var d4summaryDoc=System.Text.Json.JsonDocument.Parse(Read("summary.json"));Check(Math.Abs(d4summaryDoc.RootElement.GetProperty("reporting").EnumerateArray().Sum(x=>x.GetProperty("kwh").GetDouble())-d4purchased)<1e-10,"D4B exported carrier summary round-trip");
    }
    var d4bytes=File.ReadAllBytes(d4file);Check(!((IEnumerable<string>)D4Export(true,d4run).Data[0]!).Any()&&d4bytes.SequenceEqual(File.ReadAllBytes(d4file))&&Directory.GetFiles(d4directory).Length==1,"D4B refuses overwrite and leaves no temporary file");
}finally{Directory.Delete(d4directory,true);}
Console.WriteLine($"D4B actual purchased carrier={d4purchased:R} kWh; hours={d4report.ReportingHours}; max ledger residual={d4report.MaximumLedgerResidualKwh:R} kWh");
Console.WriteLine($"R7H6D4B FINAL: {n}/{n} PASS");
// E3: reporting is a read-only projection of the same accepted D4 execution.
var e3at=AT.Reconcile(d4run,d4model);var e3q=d4purchased;
Check(e3at.AcceptedEvidenceFingerprint==d4run.AcceptedEvidenceFingerprint&&e3at.NationalCompliance=="Not evaluated"&&e3at.Status=="REFERENCE_PROJECTION_COMPLETE","E3 reference only, bound to accepted evidence");
Check(Math.Abs(e3at.ReportingProjection.PurchasedKwh-e3q)<1e-10&&Math.Abs(e3at.ReportingProjection.PrimaryKwh!.Value-e3q*1.43)<1e-10&&Math.Abs(e3at.ReportingProjection.NonRenewablePrimaryKwh!.Value-e3q*.43)<1e-10&&Math.Abs(e3at.ReportingProjection.RenewablePrimaryKwh!.Value-e3q)<1e-10&&Math.Abs(e3at.ReportingProjection.Co2EquivalentKg!.Value-e3q*.074)<1e-10,"E3 annual OIB reference projection and CO2 units");
Check(e3at.PhysicalMonths.Sum(m=>m.ReportingHours)==24&&Math.Abs(e3at.PhysicalMonths.Sum(m=>m.RoomHeatingKwh)-d4run.PhysicalResult!.Ledger.SelectMany(h=>h.Postings).Where(p=>p.Type==Energy.Kind.TerminalDelivery).Sum(p=>Math.Max(0,p.SignedKwh)))<1e-10,"E3 useful heating from physical postings");
Check(e3at.ConversionRows.All(r=>r.Factors?.Source==AT0.H5050ConversionFactorCatalog.Source)&&e3at.FactorSourceStatus.Contains("annual factors"),"E3 source provenance and monthly gap explicit");
var e3hold=AT.Reconcile(d4run,d4model,new(AT.FactorBasis.ExternalMonthly));
Check(e3hold.Status=="HOLD_CONVERSION_SOURCE"&&e3hold.ReportingProjection.PrimaryKwh is null&&Math.Abs(e3hold.ReportingProjection.UnconvertedKwh-e3q)<1e-10&&Math.Abs(e3hold.ReportingProjection.PurchasedKwh-e3q)<1e-10,"E3 missing monthly factors do not erase physical consumption");
var e3profile=new AT0.H5050ConversionFactorProfile(AT0.H5050EnergyCarrier.Electricity,Enumerable.Range(1,12).Select(m=>new AT0.H5050ConversionFactors(m+.5,.5,m,100+m,"synthetic fixture row "+m)).ToArray(),"Synthetic test profile only");
var e3monthly=AT.Reconcile(d4run,d4model,new(AT.FactorBasis.ExternalMonthly,MonthlyProfiles:[e3profile]));
Check(e3monthly.ConversionRows.All(r=>r.Factors!.PrimaryTotal==int.Parse(r.Period[5..])+.5)&&Math.Abs(e3monthly.ReportingProjection.PrimaryKwh!.Value-e3monthly.ConversionRows.Sum(r=>r.PurchasedKwh*(int.Parse(r.Period[5..])+.5)))<1e-10,"E3 external profile selected by local source month");
Reject(()=>AT.Reconcile(d4run,d4model,new(AT.FactorBasis.ExternalMonthly,MonthlyProfiles:[AT0.H5050MonthlyConversionFactorCatalog.Resolve(AT0.H5050EnergyCarrier.Electricity)])),"E3 known annual-as-monthly fallback rejected");
Reject(()=>AT.Reconcile(d4run,d4model,new(AT.FactorBasis.ExternalMonthly,MonthlyProfiles:[e3profile with {MonthlyFactors=e3profile.MonthlyFactors.Take(11).ToArray()}])),"E3 incomplete monthly profile rejected");
Reject(()=>AT.Reconcile(d4run,d4model,new(Bindings:[new(d4report.Devices.First().Device,"Electricity",AT0.H5050EnergyCarrier.GaseousFossil,"invalid relabelling")])),"E3 physical electricity cannot be relabelled fuel");
Reject(()=>AT.Reconcile(d4tampered,d4model),"E3 changed evidence rejected");
Check(Math.Abs(IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(d4run,d4model).Reporting.Sum(x=>x.Kwh)-e3q)<1e-10,"E3 projection leaves original physical ledger intact");
Console.WriteLine($"E3 projection: physical={e3q:R} kWh; primary={e3at.ReportingProjection.PrimaryKwh:R} kWh; CO2={e3at.ReportingProjection.Co2EquivalentKg:R} kg");
// Non-electric carrier classification on an actual separately materialized native execution.
var e3districtUnit=new PhysicalGenerator("A",GeneratorTechnology.DistrictHeat,GeneratorService.Heating,new(GeneratorPerformanceMethod.Constant,10,1,null,GeneratorEnergyBoundary.ThermalNetworkImport,"Synthetic district heating meter"),null){HeatingCircuitIds=["H1"]};
var e3districtPlan=d4plan with {EquipmentAdmissionSnapshot=EquipmentAdmission.Inspect(authoredGraph,authoredProjection,[new("P1",Plant(GeneratorArrangement.Independent,e3districtUnit))],null,[],[],"accepted")};
var e3districtDa=new GH_TestDataAccess().WithInput(0,d4climate).WithInput(1,d4building).WithInput(2,d4construction).WithInput(3,e3districtPlan).WithInput(5,true);new EpbModelComponent().TestSolve(e3districtDa);
var e3districtModel=((EawModelGoo)e3districtDa.Data[0]!).Value;
var e3districtRun=D4Solve(e3districtModel,Native.Route,true,d4request with {SnapshotFingerprint=e3districtModel.PhysicalEquipmentSnapshot!.Fingerprint});
Check(e3districtRun.State==Native.Status.Completed&&e3districtRun.PhysicalResult!.Ledger.Sum(h=>h.CarrierKwh.GetValueOrDefault("DistrictHeat"))>0,"E3 native district heating physical receipt");
var e3districtHold=AT.Reconcile(e3districtRun,e3districtModel);
Check(e3districtHold.Status=="HOLD_CONVERSION_SOURCE"&&e3districtHold.ReportingProjection.PrimaryKwh is null&&e3districtHold.ReportingProjection.UnconvertedKwh>0,"E3 district heat without supplier class retains physical energy, holds conversion");
var e3districtMapped=AT.Reconcile(e3districtRun,e3districtModel,new(Bindings:[new("generator/A","DistrictHeat",AT0.H5050EnergyCarrier.DistrictHeatRenewable,"Synthetic test supplier classification only")]));
Check(e3districtMapped.Status=="REFERENCE_PROJECTION_COMPLETE"&&Math.Abs(e3districtMapped.ReportingProjection.PrimaryKwh!.Value-e3districtMapped.ReportingProjection.PurchasedKwh*1.27)<1e-10&&Math.Abs(e3districtMapped.ReportingProjection.Co2EquivalentKg!.Value-e3districtMapped.ReportingProjection.PurchasedKwh*.025)<1e-10,"E3 explicit district heat classification uses catalog factors");
Reject(()=>AT.Reconcile(e3districtRun,e3districtModel,new(Bindings:[new("generator/A","DistrictHeat",AT0.H5050EnergyCarrier.Electricity,"invalid class")])),"E3 district heat cannot be reclassified as electricity");
Console.WriteLine($"R7H6E3 FINAL: {n}/{n} PASS");
// E3B: physical scope and independently materialized national scenario contracts.
var e3bDefault=ATB.Reconcile(d4run,d4model);
Check(e3bDefault.PhysicalTotals.EebScopeSubtotalKwh==e3q&&e3bDefault.PhysicalTotals.HumidificationExcludedKwh==0&&e3bDefault.PhysicalSpecific is null&&e3bDefault.MissingScenarios.Count==6,"E3B physical scope subtotal, no fabricated normative scenarios or annual specific indicators");
var e3bArea=new ATB.Area(d4model.CoreProject?.Building.ConditionedGrossFloorAreaSquareMetres is double bgf&&bgf>0?bgf:200,"Synthetic fixture independently declared conditioned BGF");
MonthlyValues<EnergyKWh> E3BMonth(double v)=>new(Enumerable.Repeat(v,12));
AT0.H5050MonthlyEnergyFlow E3BFlow(AT0.H5050EnergyUse use,AT0.H5050EnergyCarrier carrier,double value,string id,bool export=false)=>new(use,carrier,E3BMonth(value),id,export);
var e3bFlows=new[]{E3BFlow(AT0.H5050EnergyUse.Lighting,AT0.H5050EnergyCarrier.Electricity,100,"H5059:fixture"),E3BFlow(AT0.H5050EnergyUse.SpaceHeating,AT0.H5050EnergyCarrier.GaseousFossil,50,"H5056:fixture"),E3BFlow(AT0.H5050EnergyUse.OperationalElectricity,AT0.H5050EnergyCarrier.Electricity,20,"H5050:BSB"),E3BFlow(AT0.H5050EnergyUse.Humidification,AT0.H5050EnergyCarrier.Electricity,10,"H5057:steam")};
var e3bInput=new AT0.H5050ScenarioInput(AT0.H5050ScenarioKind.RealSiteClimate,new(e3bFlows),E3BMonth(50),E3BMonth(0),E3BMonth(100),E3BMonth(20),e3bArea.ConditionedBgfM2,false,"Synthetic independent scenario; no physical equality asserted");
ATB.Scenario E3BScenario(AT0.H5050ScenarioInput input)=>new(input,"Synthetic independent normative scenario fixture","H5056 fixture gas","H5057 fixture steam","H5058 not applicable","H5059 fixture lighting");
AT.Options E3BOptions(params AT0.H5050ScenarioInput[] inputs)=>new(){National=new(d4run.AcceptedEvidenceFingerprint!,e3bArea,inputs.Select(E3BScenario).ToArray())};
var e3bBase=ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput));var e3bResult=e3bBase.NormativeScenarios.Single().Result!;
Check(e3bResult is not null&&Math.Abs(e3bResult.FinalEnergyDemand[0]-170)<1e-10&&Math.Abs(e3bResult.PrimaryEnergyDemand[0]-(130*1.43+50*1.10))<1e-10&&Math.Abs(e3bResult.CarbonDioxideEquivalentKilograms[0]-(130*.074+50*.201))<1e-10,"E3B native EEB exclusion and PEB/CO2 inclusion of humidification");
Check(e3bBase.PhysicalTotals.PhysicalPurchasedKwh==e3q&&e3bBase.MissingScenarios.Count==5&&e3bBase.PhysicalSpecific is null&&e3bBase.NormativeScenarios.Single().FactorProfiles!.Count==2,"E3B independent scenario, retained factor provenance, no annualization of 24h physical fixture");
var e3bPv=e3bInput with {Ledger=new AT0.H5050EnergyCarrierLedger(e3bFlows.Concat(new[]{E3BFlow(AT0.H5050EnergyUse.PhotovoltaicSolargebotGeneration,AT0.H5050EnergyCarrier.Electricity,120,"PV:Sol",true),E3BFlow(AT0.H5050EnergyUse.PhotovoltaicCompensationGeneration,AT0.H5050EnergyCarrier.Electricity,30,"PV:Komp",true),E3BFlow(AT0.H5050EnergyUse.PhotovoltaicOptimizationGeneration,AT0.H5050EnergyCarrier.Electricity,50,"PV:Opt",true),E3BFlow(AT0.H5050EnergyUse.OnSiteGeneration,AT0.H5050EnergyCarrier.Electricity,15,"CHP",true)}).ToArray()){PhotovoltaicMaximumCoverageFraction=.5,PhotovoltaicAllocationSourceNote="Synthetic partition and coverage cap"}};
var e3bPvReport=ATB.Reconcile(d4run,d4model,E3BOptions(e3bPv));var e3bPvResult=e3bPvReport.NormativeScenarios.Single().Result!;
Check(Math.Abs(e3bPvResult.FinalEnergyDemand[0]-70)<1e-10&&Math.Abs(e3bPvResult.PrimaryEnergyDemand[0]-(55*1.43+25*1.10))<1e-10&&Math.Abs(e3bPvResult.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0]-85)<1e-10&&Math.Abs(e3bPvResult.PhotovoltaicExport[0]-92)<1e-10,"E3B native legal PV cap, proportional credit, CHP offset and export coefficient");
Check(e3bPvResult.TechnicalGridElectricityImport[0]==0&&e3bPvResult.TechnicalOnSiteElectricityExport[0]==85&&e3bPvResult.ChpTechnicalExport is null&&e3bPvReport.PhysicalTotals.PhysicalPurchasedKwh==e3q,"E3B monthly technical generation balance separate from legal PV and accepted physical purchases; mixed export attribution held");
var e3bTech=e3bInput with {Ledger=new(e3bFlows.Append(E3BFlow(AT0.H5050EnergyUse.PhotovoltaicTechnicalGeneration,AT0.H5050EnergyCarrier.Electricity,30,"PV:technical",true)).ToArray())};
var e3bTechResult=ATB.Reconcile(d4run,d4model,E3BOptions(e3bTech)).NormativeScenarios.Single().Result!;
Check(e3bTechResult.FinalEnergyDemand[0]==170&&e3bTechResult.TechnicalGridElectricityImport[0]==100&&e3bTechResult.PhotovoltaicAllocation is null,"E3B technical PV cannot become legal PV credit");
var e3bAll=ATB.Reconcile(d4run,d4model,E3BOptions(Enum.GetValues<AT0.H5050ScenarioKind>().Select(k=>e3bInput with {Scenario=k}).ToArray()));
Check(e3bAll.MissingScenarios.Count==0&&e3bAll.NormativeScenarios.Count==6&&e3bAll.Compliance=="Not evaluated"&&e3bAll.Status.Contains("HOLD"),"E3B six distinct scenario identities without compliance claim");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput,e3bInput)).MissingScenarios.Count==6,"E3B duplicate scenario identities held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bPv with {Ledger=e3bPv.Ledger with {PhotovoltaicMaximumCoverageFraction=null}})).NormativeScenarios.Single().Result is null,"E3B missing legal PV cap held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bPv with {Ledger=e3bPv.Ledger with {PhotovoltaicElectricalStoragePresent=true}})).NormativeScenarios.Single().Result is null,"E3B battery dispatch source gap held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput with {HouseholdOrOperationalElectricity=E3BMonth(21)})).NormativeScenarios.Single().Result is null,"E3B operational electricity duplicate or missing ownership held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput with {Ledger=new(e3bFlows.Append(e3bFlows[0]).ToArray())})).NormativeScenarios.Single().Result is null,"E3B duplicate energy flow held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput with {Ledger=new(e3bFlows.Append(E3BFlow(AT0.H5050EnergyUse.SpaceHeating,AT0.H5050EnergyCarrier.GaseousFossil,-1,"negative")).ToArray())})).NormativeScenarios.Single().Result is null,"E3B negative scenario flow held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput) with {Basis=AT.FactorBasis.ExternalMonthly,MonthlyProfiles=[e3profile]}).NormativeScenarios.Single().Result is null,"E3B missing external factor for normative gas held");
Check(ATB.Reconcile(d4run,d4model,E3BOptions(e3bInput) with {National=new("foreign",e3bArea,[E3BScenario(e3bInput)])}).NormativeScenarios.Count==0,"E3B foreign physical evidence binding held");
var e3bDir=Path.Combine(Path.GetTempPath(),"e3b-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(e3bDir);
try{var file=Path.Combine(e3bDir,"native.zip");var da=new GH_TestDataAccess().WithInput(1,d4model).WithInput(3,"ZipEvidenceBundle").WithInput(4,file).WithInput(6,true).WithInput(10,d4run).WithInput(11,E3BOptions(e3bPv));new EawResultExportV3Component().TestSolve(da);
    Check(File.Exists(file),"E3B native optional national contract export");if(Environment.GetEnvironmentVariable("R7H6_E3B_FIXTURE_OUTPUT") is string evidencePath)File.Copy(file,evidencePath,true);using var z=System.IO.Compression.ZipFile.OpenRead(file);using var stream=z.GetEntry("reporting/at_national_contract.json")!.Open();using var doc=System.Text.Json.JsonDocument.Parse(stream);
    Check(doc.RootElement.GetProperty("acceptedEvidenceFingerprint").GetString()==d4run.AcceptedEvidenceFingerprint&&doc.RootElement.GetProperty("normativeScenarios").GetArrayLength()==1&&doc.RootElement.GetProperty("compliance").GetString()=="Not evaluated","E3B national scenario round-trip separate from physical ledger");
}finally{Directory.Delete(e3bDir,true);}
Console.WriteLine($"E3B normative monthly fixture: EEB={e3bResult!.FinalEnergyDemand[0]:R}; PV+CHP EEB={e3bPvResult.FinalEnergyDemand[0]:R}; PEB={e3bPvResult.PrimaryEnergyDemand[0]:R}; technical export={e3bPvResult.TechnicalOnSiteElectricityExport[0]:R}");
Console.WriteLine($"R7H6E3B FINAL: {n}/{n} PASS");
// E5D1: source-scope separation and physical export under national reporting HOLD.
var e5dStart=n;
var e5dArea=e3bDefault.GeometricFloorArea!;
Check(e5dArea.TotalM2==200&&e5dArea.Zones.Count==2&&e5dArea.AnnualPerModelFloorArea is null&&e3bDefault.ConditionedArea is null,"E5D1 automatic geometric reference area not promoted to statutory BGF or annualized");
Check(e3bPvReport.NormativeScenarios.Single().AcceptedInput is {} e5dInput&&EawFingerprint.Of(e5dInput)==e3bPvReport.NormativeScenarios.Single().InputFingerprint,"E5D1 accepted scenario input retained with exact fingerprint");
var e5dUnconverted=ATB.Reconcile(d4run,d4model,new(AT.FactorBasis.NoConversion));
Check(e5dUnconverted.PhysicalTotals.PhysicalPurchasedKwh==e3q&&e5dUnconverted.PhysicalTotals.GrossPrimaryKwh is null&&e5dUnconverted.PhysicalTotals.GrossCo2Kg is null,"E5D1 explicit no-conversion retains purchases and withholds factors");
var e5dOptions=E3BOptions(e3bPv) with {Basis=AT.FactorBasis.NoConversion};
Check(ATB.Reconcile(d4run,d4model,e5dOptions).NormativeScenarios.Single().Result is null,"E5D1 no-conversion cannot admit normative scenarios");
var e5dDir=Path.Combine(Path.GetTempPath(),"e5d-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(e5dDir);
try{
    var e5dGood=Path.Combine(e5dDir,"reference.zip");var e5dBad=Path.Combine(e5dDir,"held.zip");
    var e5dBadOptions=E3BOptions(e3bPv) with {Basis=AT.FactorBasis.ExternalMonthly,MonthlyProfiles=[e3profile,e3profile]};
    IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Export(d4run,d4model,e5dGood,nationalOptions:E3BOptions(e3bPv));
    var e5dDa=new GH_TestDataAccess().WithInput(1,d4model).WithInput(3,"ZipEvidenceBundle").WithInput(4,e5dBad).WithInput(6,true).WithInput(10,d4run).WithInput(11,e5dBadOptions);new EawResultExportV3Component().TestSolve(e5dDa);
    Check(File.Exists(e5dBad),"E5D1 malformed typed national options do not suppress accepted physical ZIP");
    using var zg=System.IO.Compression.ZipFile.OpenRead(e5dGood);using var zb=System.IO.Compression.ZipFile.OpenRead(e5dBad);
    byte[] E5DBytes(System.IO.Compression.ZipArchive z,string name){using var st=z.GetEntry(name)!.Open();using var m=new MemoryStream();st.CopyTo(m);return m.ToArray();}
    var names=zg.Entries.Select(e=>e.FullName).Where(x=>x!="reporting/at_reference_projection.json"&&x!="reporting/at_national_contract.json").ToArray();
    Check(names.All(x=>E5DBytes(zg,x).SequenceEqual(E5DBytes(zb,x))),"E5D1 every non-national export dataset byte-identical despite rejected reporting options");
    using var held=System.Text.Json.JsonDocument.Parse(E5DBytes(zb,"reporting/at_national_contract.json"));
    Check(held.RootElement.GetProperty("holds").EnumerateArray().Any(x=>x.GetString()!.Contains("Duplicate monthly carrier profile"))&&held.RootElement.GetProperty("normativeScenarios").GetArrayLength()==0,"E5D1 national rejection diagnosed without substituting scenario");
    using var converted=System.Text.Json.JsonDocument.Parse(E5DBytes(zb,"reporting/at_reference_projection.json"));
    Check(converted.RootElement.GetProperty("basis").GetString()=="NoConversion"&&converted.RootElement.GetProperty("reportingProjection").GetProperty("unconvertedKwh").GetDouble()==e3q,"E5D1 invalid monthly request never falls back to annual factors");
    // E5D2: a renamed profile must not conceal annual source rows, and rejection
    // by the shared validator must still export the accepted physical evidence.
    var e5dHidden=Path.Combine(e5dDir,"hidden-annual.zip");
    var renamedAnnual=e3profile with {MonthlyFactors=Enumerable.Repeat(AT0.H5050ConversionFactorCatalog.Resolve(AT0.H5050EnergyCarrier.Electricity),12).ToArray()};
    IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Export(d4run,d4model,e5dHidden,nationalOptions:new(AT.FactorBasis.ExternalMonthly,MonthlyProfiles:[renamedAnnual]));
    using var zh=System.IO.Compression.ZipFile.OpenRead(e5dHidden);
    Check(names.All(x=>E5DBytes(zg,x).SequenceEqual(E5DBytes(zh,x))),"E5D2 annual row disguised as monthly preserves all physical datasets");
    using var hidden=System.Text.Json.JsonDocument.Parse(E5DBytes(zh,"reporting/at_reference_projection.json"));
    Check(hidden.RootElement.GetProperty("basis").GetString()=="NoConversion","E5D2 disguised annual row rejected without factor substitution");
    if(Environment.GetEnvironmentVariable("E5D1_EXPORT_DIR") is string dest){Directory.CreateDirectory(dest);File.Copy(e5dGood,Path.Combine(dest,"reference.zip"),true);File.Copy(e5dBad,Path.Combine(dest,"held.zip"),true);}
}finally{Directory.Delete(e5dDir,true);}
Console.WriteLine($"E5D1 TARGETED FINAL: {n-e5dStart}/{n-e5dStart} PASS");

var e4FingerprintInput=new {Text="Unicode ä Ω < > \n \"",Numbers=new[]{0d,-0d,double.NaN,double.PositiveInfinity,1e-20},Rows=d4run.PhysicalResult!.Ledger};
Check(EawFingerprint.Of(e4FingerprintInput)==EawFingerprint.OfStreaming(e4FingerprintInput),"E4 canonical streaming digest parity including escaping and named floats");
using(var e4p=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin()){
    using(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure("parent")){using(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure("child")){System.Threading.Thread.SpinWait(1000);}}
    var e4rows=e4p.Snapshot();Check(e4rows.Length==2&&e4rows.All(x=>x.Calls==1&&x.ExclusiveSeconds>=0)&&Math.Abs(e4rows.Sum(x=>x.ExclusiveSeconds)-e4rows.Single(x=>x.Name=="parent").InclusiveSeconds)<1e-9,"E4 nested exclusive time accounting");
    using(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure("export-test")){var da=new GH_TestDataAccess().WithInput(1,d4model).WithInput(3,"ZipEvidenceBundle").WithInput(6,false).WithInput(10,d4run);new EawResultExportV3Component().TestSolve(da);}
    Check(e4p.Snapshot().Single(x=>x.Name=="export_reconcile").Calls==1&&e4p.Snapshot().Single(x=>x.Name=="national_contract").Calls==1,"E4 export dry run uses one fresh reconciliation");
}
Console.WriteLine($"R7H6E4 FINAL: {n}/{n} PASS");
// E4 isolated dense thermal matrix scaling; no claim of complete plant scaling.
if(Environment.GetEnvironmentVariable("R7H6_E4_SCALE_OUTPUT") is string scaleOutput){
    const int count=168;
    double[] Series(double value)=>Enumerable.Repeat(value,count).ToArray();
    var results=new List<object>();
    foreach(int zoneCount in new[]{2,4,8,16,24,32}){
        var zz=Enumerable.Range(1,zoneCount).Select(i=>{
            var z=H6Zone("S"+i,2000);var iz=z.Elements.Single(e=>e.Kind==Iso52016ElementKind.OpaqueInterzone);
            return z with {AnnualHours=count,Boundary=new Iso52016HourlyBoundaryInput(Series(3600),Series(5),Series(5),Series(20),Series(0),Series(20),Series(26),new Dictionary<string,IReadOnlyList<double>>{{"S",Series(0)}},Enumerable.Repeat(1,count).ToArray(),new Dictionary<string,IReadOnlyList<double>>{{iz.ElementId,Series(20)}})};
        }).ToArray();
        var ww=Enumerable.Range(0,zoneCount/2).Select(i=>new Iso52016SharedInterzoneNetwork.Wall("W"+i,zz[2*i].Zone.ZoneId,zz[2*i+1].Zone.ZoneId,15,1,300000)).ToArray();
        var sw=System.Diagnostics.Stopwatch.StartNew();
        try{
            using var profile=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin();
            Iso52016UnifiedMultizoneMatrix.Result rr;
            using(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure("matrix_total"))rr=Iso52016UnifiedMultizoneMatrix.Calculate(zz,ww,phaseScope:IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure);
            results.Add(new{Zones=zoneCount,Hours=rr.Hours.Count,Status="PASS",Seconds=sw.Elapsed.TotalSeconds,Residual=rr.MaxAbsoluteHourlyResidualJoules,Profile=profile.Snapshot()});
        }catch(NotSupportedException ex){results.Add(new{Zones=zoneCount,Hours=0,Status="HOLD",Seconds=sw.Elapsed.TotalSeconds,Reason=ex.Message});}
    }
    File.WriteAllText(scaleOutput,System.Text.Json.JsonSerializer.Serialize(results));
}
// E4D1 opt-in integrated multizone plant/ledger determinism, with actual
// connected grid, dynamic matrix coefficients, one installed room terminal
// and distribution circuit. Other zones are free-floating, not ideal HVAC.
if(Environment.GetEnvironmentVariable("R7H6_E4D1_MULTIZONE_OUTPUT") is string d1Output)
{
    const int count=24, hours=24, width=6;
    string Id(int i)=>"Z"+(i+1);
    double[] Repeat(double value)=>Enumerable.Repeat(value,hours).ToArray();
    var edges=new List<(int a,int b)>();
    for(int i=0;i<count;i++) {if(i+1<count&&(i+1)%width!=0)edges.Add((i,i+1));if(i+width<count)edges.Add((i,i+width));}
    var walls=edges.Select((e,k)=>new Iso52016SharedInterzoneNetwork.Wall("D1W"+k,Id(e.a),Id(e.b),15,1,300000)).ToArray();
    var owners=walls.Select(w=>new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership(w.PhysicalWallId,w.PhysicalWallId,w.PhysicalWallId)).ToArray();
    var inputs=Enumerable.Range(0,count).Select(i=>{
        var src=H6Zone(Id(i),i==0?2000:0);
        var wallFaces=edges.Select((e,k)=>(e,k)).Where(x=>x.e.a==i||x.e.b==i).Select(x=>src.Elements[1] with {ElementId="D1W"+x.k}).ToArray();
        var win=new Iso52016ElementInput("WIN-"+i,Iso52016ElementKind.TransparentExterior,4,null,1.2,0,Iso52016MassDistributionClass.D,0,.5,4,4,16,4,.5,"S");
        var boundary=new Iso52016HourlyBoundaryInput(Repeat(3600),Repeat(5),Repeat(5),Enumerable.Range(0,hours).Select(h=>20d+((h/3+i)%3)*7).ToArray(),Repeat(0),Repeat(20),Repeat(26),
            new Dictionary<string,IReadOnlyList<double>>{{"S",Repeat(0)}},Enumerable.Repeat(1,hours).ToArray(),wallFaces.ToDictionary(f=>f.ElementId,f=>(IReadOnlyList<double>)Repeat(20)));
        return src with {Elements=[src.Elements[0],win,..wallFaces],Boundary=boundary,AnnualHours=hours};
    }).ToArray();
    var schedule=Enumerable.Range(0,hours).Select(_=>(IReadOnlyList<Canon.Substep>)new[]{distStep}).ToArray();
    using var profile=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin();
    var timer=System.Diagnostics.Stopwatch.StartNew();
    var run=H6.Calculate(distSnap,distInit,inputs,walls,schedule,h6weights,new Dictionary<string,double>(),faceOwnership:owners);
    timer.Stop();
    if(run.Thermal.Hours.Count!=hours||run.Ledger.Count!=hours||run.Thermal.MaxAbsoluteHourlyResidualJoules>1e-3||run.Ledger.Any(l=>l.MaxNodeResidualKwh>1e-8)||run.Ledger.Sum(l=>l.FinalCarrierKwh)<=0||run.Ledger.Sum(l=>l.ZoneTerminalKwh.Values.Sum())<=0)throw new Exception("E4D1 integrated coverage/conservation");
    var d1JsonOpt=new System.Text.Json.JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    string Digest<T>(T value)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value,d1JsonOpt)));
    var record=new {Status="PASS",Zones=count,Nodes=8*count+5*walls.Length,Hours=hours,ProcessorCount=Environment.ProcessorCount,Seconds=timer.Elapsed.TotalSeconds,ThermalSha256=Digest(run.Thermal),LedgerSha256=Digest(run.Ledger),PlantSha256=Digest(run.Hours),Carrier=run.Ledger.Sum(l=>l.FinalCarrierKwh),Heating=run.Ledger.Sum(l=>l.ZoneTerminalKwh.Values.Sum()),ThermalResidual=run.Thermal.MaxAbsoluteHourlyResidualJoules,LedgerResidual=run.Ledger.Max(l=>l.MaxNodeResidualKwh),Phases=profile.Snapshot()};
    File.WriteAllText(d1Output,System.Text.Json.JsonSerializer.Serialize(record));
    Console.WriteLine("E4D1 MULTIZONE PASS");
}
// E4D2 focused multicore physical qualification (explicit opt-in).
if(Environment.GetEnvironmentVariable("R7H6_E4D2_OUTPUT") is string d2Output)
{
    bool timingOnly=Environment.GetEnvironmentVariable("R7H6_E4D3_TIMING")=="1";
    int warmups=timingOnly?3:1;
    var optJson=new System.Text.Json.JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    string Digest<T>(T value)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value,optJson)));
    var scheduler=typeof(IVANCALC.Epb.Core.E4D2CpuScheduler);
    int pc=Environment.ProcessorCount;
    if(IVANCALC.Epb.Core.E4D2CpuScheduler.Recommend(1,99999,1)!=1)throw new Exception("scheduler small work");
    if(pc>1)
    {
        var active=new int[16];
        IVANCALC.Epb.Core.E4D2CpuScheduler.For(16,pc,default,i=>{
            if(IVANCALC.Epb.Core.E4D2CpuScheduler.LeasedExtraWorkers>IVANCALC.Epb.Core.E4D2CpuScheduler.ExtraWorkerBudget)throw new Exception("budget exceeded");
            if(IVANCALC.Epb.Core.E4D2CpuScheduler.TryFor(4,pc,default,_=>throw new Exception("nested admission")))throw new Exception("nested admitted");
            active[i]=i+1;
        });
        if(!active.SequenceEqual(Enumerable.Range(1,16)))throw new Exception("scheduler coverage");
        try{IVANCALC.Epb.Core.E4D2CpuScheduler.For(16,pc,default,i=>{if(i==2||i==9)throw new InvalidOperationException("INDEX:"+i);});throw new Exception("error not raised");}catch(InvalidOperationException ex) when(ex.Message=="INDEX:2"){}
        using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
        var other=Task.Run(()=>IVANCALC.Epb.Core.E4D2CpuScheduler.For(16,pc,default,i=>{entered.Set();release.Wait();}));
        if(!entered.Wait(TimeSpan.FromSeconds(10)))throw new Exception("contention test start");
        try{if(IVANCALC.Epb.Core.E4D2CpuScheduler.TryFor(8,pc,default,_=>{}))throw new Exception("contended workers admitted");}finally{release.Set();}
        other.GetAwaiter().GetResult();
    }
    using(var cancel=new CancellationTokenSource()) {cancel.Cancel();try{IVANCALC.Epb.Core.E4D2CpuScheduler.For(8,pc,cancel.Token,_=>{});throw new Exception("cancel ignored");}catch(OperationCanceledException){}}
    if(IVANCALC.Epb.Core.E4D2CpuScheduler.LeasedExtraWorkers!=0)throw new Exception("worker lease leak");
    int terminalCount=int.TryParse(Environment.GetEnvironmentVariable("R7H6_E4D3_TERMINALS"),out var nt)?nt:32;
    var H4=typeof(IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler);
    var circuits=Enumerable.Range(0,terminalCount).Select(i=>c1 with {Id="H"+(i+1),Terminals=[new("T"+i,input4 with {RequiredRoomHeatKwh=0.2+(i%5)*.25,IndoorTemperatureC=18+i%5})]}).ToArray();
    var batchGraph=new MultiEmitterAuthoring.Graph(circuits.Select(c=>new MultiEmitterAuthoring.Circuit(c.Id,c.Id,"Heating",35,25)).ToArray(),[]);
    var batchSnap=EquipmentAdmission.Inspect(batchGraph,new([],[]),[new("P",Plant(GeneratorArrangement.Independent,Unit("A",circuits.Select(c=>c.Id).ToArray()) with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=16}}))],null,[],[],"accepted");
    var demandControls=circuits.Select(c=>new IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.DemandControl(c,25,75)).ToArray();
    string? emHash=null;var emTimes=new List<double>();
    using(var profile=timingOnly?null:IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin())
    {
        for(int rep=-warmups;rep<5;rep++){
            var t=System.Diagnostics.Stopwatch.StartNew();var receipts=new List<object>();
            for(int k=0;k<30;k++)receipts.Add(IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler.StepDemandOptimised(batchSnap,1,5,demandControls));
            t.Stop();var hash=Digest(receipts);if(emHash!=null&&hash!=emHash)throw new Exception("emitter nondeterministic");emHash=hash;if(rep>=0)emTimes.Add(t.Elapsed.TotalSeconds);
        }
        File.WriteAllText(d2Output+".emitter.json",System.Text.Json.JsonSerializer.Serialize(new{ProcessorCount=pc,RequestedWorkers=Environment.GetEnvironmentVariable("IVANCALC_E4D3_WORKERS"),StopwatchFrequency=System.Diagnostics.Stopwatch.Frequency,Terminals=terminalCount,Calls=30,ResultSha256=emHash,MedianSeconds=emTimes.Order().ElementAt(2),Seconds=emTimes,Phases=profile?.Snapshot()}));
    }
    // Sixteen independent physical AHU networks, each with two served zones.
    const int units=16;string Aid(int i)=>"D2AHU"+i;string Zid(int i,int z)=>"Z"+(2*i+z);
    BI.VentilationHourlyCouplingAdapter MultiVent(double outdoor=5,double outdoorX=.003,double initialX=.006)
    {
        var networks=new List<J.FrozenNetwork>();var frozen=new List<H.FrozenAhu>();var passports=new List<I.ZonePassport>();
        var demands=new Dictionary<string,IReadOnlyList<J.Demand>>();var exterior=new Dictionary<string,IReadOnlyList<V.Input>>();var sources=new Dictionary<string,IReadOnlyList<J2.HourSource>>();var initial=new Dictionary<string,double>();
        for(int i=0;i<units;i++){
            var aid=Aid(i);string z1=Zid(i,1),z2=Zid(i,2);string N(string n)=>aid+":"+n;
            networks.Add(ventilationNetwork with {AhuId=aid,Nodes=ventilationNetwork.Nodes.Select(n=>n with {Id=N(n.Id),ZoneId=n.ZoneId=="Z1"?z1:n.ZoneId=="Z2"?z2:null}).ToArray(),Ducts=ventilationNetwork.Ducts.Select(d=>d with {Id=N(d.Id),From=N(d.From),To=N(d.To)}).ToArray(),Fans=ventilationNetwork.Fans.Select(f=>f with {Id=N(f.Id),From=N(f.From),To=N(f.To)}).ToArray(),OutsideIntakeDuctId=N(ventilationNetwork.OutsideIntakeDuctId),RecirculationDuctId=N(ventilationNetwork.RecirculationDuctId),SupplyFanId=N(ventilationNetwork.SupplyFanId),ExtractFanId=N(ventilationNetwork.ExtractFanId)});
            var p=new G.Plant(aid,ahuEvidence,new[]{z1,z2},1.2,.000279,.68,500,300,.7,.65,.8,.30,true){RecoveryLiquidDrainVerified=Environment.GetEnvironmentVariable("R7H6_E4E3C_DRAIN")=="1"};
            frozen.Add(new(p,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,-3,H.FrostStrategy.SourceVerified,ahuEvidence));
            passports.Add(new(z1,100,1.2,1100,ahuEvidence));passports.Add(new(z2,100,1.2,900,ahuEvidence));
            var demand=new J.Demand("SITE",0,1,400,.8,new Dictionary<string,double>{{z1,100},{z2,100}},null,ahuEvidence);
            demands.Add(aid,Enumerable.Range(0,8760).Select(h=>demand with {Hour=h}).ToArray());
            foreach(var z in new[]{z1,z2}){initial.Add(z,initialX);exterior.Add(z,Enumerable.Range(0,8760).Select(h=>new V.Input(z,"SITE",h,1.2,293.15,outdoor+273.15,293.15,1.2,1.2,0,new[]{new V.PressurePath("LEAK:"+z,V.PathCategory.Leakage,1,0,100,.65,ahuEvidence)},Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray());}
            var source=new J2.HourSource("SITE",0,420,outdoor,outdoorX,101325,outdoor,outdoorX,.5,0,G.HeatRecoveryControl.Uncontrolled,15,outdoor,-5,.001,.001,false,0,.003,0,.002,new[]{new I.ZoneCo2Source(z1,.03,ahuEvidence),new I.ZoneCo2Source(z2,.01,ahuEvidence)},new Dictionary<string,double>{{z1,.002},{z2,.001}},Array.Empty<I.InterzoneTransfer>(),ahuEvidence){PassiveAirTreatment=true,FullMoistAirChain=true};
            sources.Add(aid,Enumerable.Range(0,8760).Select(h=>source with {Hour=h}).ToArray());
        }
        var closed=new J2(frozen,passports,initial,sources,0,8760);
        return new(networks,demands,exterior,initial.Keys.ToArray(),0,8760,closed);
    }
    var awalls=Enumerable.Range(0,units).Select(i=>new Iso52016SharedInterzoneNetwork.Wall("D2W"+i,Zid(i,1),Zid(i,2),15,1,300000)).ToArray();
    var aowners=awalls.Select(w=>new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership(w.PhysicalWallId,w.PhysicalWallId,w.PhysicalWallId)).ToArray();
    var azones=Enumerable.Range(1,units*2).Select(i=>{var z=H6Zone("Z"+i,i==1?2000:0);string wall="D2W"+((i-1)/2);return z with {Elements=[z.Elements[0],z.Elements[1] with {ElementId=wall}],Boundary=z.Boundary with {AdjacentSurfaceTemperatureCelsiusByElementId=new Dictionary<string,IReadOnlyList<double>>{{wall,new[]{20d,20d}}}}};}).ToArray();
    var steamControls=Enumerable.Range(0,units).Select(i=>new IVANCALC.Eaw.Grasshopper.Runtime.Generation.MoistAirRuntime.SteamControl(Aid(i),.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1}).ToArray();
    var aschedule=new IReadOnlyList<Canon.Substep>[] {new[]{distStep},new[]{distStep}};
    if(!timingOnly)using(var profile=timingOnly?null:IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin()){
        var timer=System.Diagnostics.Stopwatch.StartNew();var run=H6.Calculate(distSnap,distInit,azones,awalls,aschedule,h6weights,new Dictionary<string,double>(),faceOwnership:aowners,ventilationFactory:()=>MultiVent(),steam:steamControls);timer.Stop();
        if(run.Ventilation.Count!=2||run.Ventilation.Any(v=>v.ThermalByAhu.Count!=units||v.MaximumHumidityResidualKg>1e-8)||run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.HumidifierWaterKg))<=0||run.Ledger.Any(l=>l.MaxNodeResidualKwh>1e-8))throw new Exception("multi AHU coverage/conservation");
        File.WriteAllText(d2Output+".ahu.json",System.Text.Json.JsonSerializer.Serialize(new{ProcessorCount=pc,Ahus=units,Zones=units*2,Hours=2,Seconds=timer.Elapsed.TotalSeconds,ThermalSha256=Digest(run.Thermal),LedgerSha256=Digest(run.Ledger),AhuSha256=Digest(run.Ventilation),Carrier=run.Ledger.Sum(l=>l.FinalCarrierKwh),Water=run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.HumidifierWaterKg)),Phases=profile?.Snapshot()}));
    }
    if(Environment.GetEnvironmentVariable("R7H6_E4D2_EXTENDED") is not null)
    {
        var coolingCircuits=Enumerable.Range(0,terminalCount).Select(i=>cc with {Id="D2C"+i,Terminals=[ct with {Id="D2T"+i,DemandKwh=.2+(i%5)*.2,RoomCelsius=24+i%4}]}).ToArray();
        var coolingBatchGraph=new MultiEmitterAuthoring.Graph(coolingCircuits.Select(c=>new MultiEmitterAuthoring.Circuit(c.Id,c.Id,"Cooling",12,17)).ToArray(),[]);
        var coolingBatchSnap=EquipmentAdmission.Inspect(coolingBatchGraph,new([],[]),[new("PC",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=coolingCircuits.Select(c=>c.Id).ToArray(),CoolingPerformance=coolUnit.CoolingPerformance! with {ConstantCapacityKw=16}}))],null,[],[],"accepted");
        using(var profile=timingOnly?null:IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin())
        {
            var times=new List<double>();string? hash=null;
            for(int rep=-warmups;rep<5;rep++){
                var sw=System.Diagnostics.Stopwatch.StartNew();var receipts=new List<object>();
                for(int k=0;k<30;k++)receipts.Add(Cooling.Step(coolingBatchSnap,1,30,coolingCircuits));sw.Stop();
                var nextHash=Digest(receipts);if(hash!=null&&hash!=nextHash)throw new Exception("cooling nondeterminism");hash=nextHash;if(rep>=0)times.Add(sw.Elapsed.TotalSeconds);
            }
            File.WriteAllText(d2Output+".cooling.json",System.Text.Json.JsonSerializer.Serialize(new{ProcessorCount=pc,RequestedWorkers=Environment.GetEnvironmentVariable("IVANCALC_E4D3_WORKERS"),StopwatchFrequency=System.Diagnostics.Stopwatch.Frequency,Terminals=terminalCount,Calls=30,ResultSha256=hash,MedianSeconds=times.Order().ElementAt(2),Seconds=times,Phases=profile?.Snapshot()}));
        }
        var controls=Enumerable.Range(0,units).Select(i=>exactWet with {AhuId=Aid(i),CircuitId="D2COIL"+i}).ToArray();
        var wetBatchGraph=new MultiEmitterAuthoring.Graph(controls.Select(c=>new MultiEmitterAuthoring.Circuit(c.CircuitId,c.CircuitId,"Cooling",12,17)).ToArray(),[]);
        var wetBatchSnap=EquipmentAdmission.Inspect(wetBatchGraph,MultiEmitterAuthoring.Resolve(wetBatchGraph,[]),[new("P",Plant(GeneratorArrangement.Independent,cgen with {CoolingCircuitIds=controls.Select(c=>c.CircuitId).ToArray(),CoolingPerformance=cgen.CoolingPerformance! with {ConstantCapacityKw=40}}))],null,[],[],"accepted");
        var hotZones=azones.Select(z=>z with {Zone=z.Zone with {MaximumHeatingPowerWatts=0},Boundary=z.Boundary with {OutdoorAirTemperatureCelsius=new[]{30d,30d},SupplyAirTemperatureCelsius=new[]{30d,30d}}}).ToArray();
        var wetStep=csStep with {Circuits=controls.Select(c=>authoredPolicy with {CircuitId=c.CircuitId}).ToArray()};
        if(!timingOnly)using(var profile=timingOnly?null:IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin()){
            var timer=System.Diagnostics.Stopwatch.StartNew();var run=H6.Calculate(wetBatchSnap,Canon.Initialize(wetBatchSnap),hotZones,awalls,new IReadOnlyList<Canon.Substep>[] {new[]{wetStep},new[]{wetStep}},new Dictionary<string,double>(),new Dictionary<string,double>(),faceOwnership:aowners,ventilationFactory:()=>MultiVent(30,.014,.014),coils:controls);timer.Stop();
            if(run.Ventilation.Count!=2||run.CoilWaterSide.Count!=2*units||run.Ventilation.Any(v=>v.ThermalByAhu.Count!=units||v.MaximumHumidityResidualKg>1e-8)||run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.CoolingCondensateKg))<=0||run.Ledger.Any(l=>l.MaxNodeResidualKwh>1e-8))throw new Exception("wet batch coverage/conservation");
            File.WriteAllText(d2Output+".wet.json",System.Text.Json.JsonSerializer.Serialize(new{ProcessorCount=pc,Ahus=units,Zones=units*2,Hours=2,Seconds=timer.Elapsed.TotalSeconds,ThermalSha256=Digest(run.Thermal),LedgerSha256=Digest(run.Ledger),AhuSha256=Digest(run.Ventilation),WaterSha256=Digest(run.CoilWaterSide),Carrier=run.Ledger.Sum(l=>l.FinalCarrierKwh),Condensate=run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.CoolingCondensateKg)),Phases=profile?.Snapshot()}));
        }
    }
    File.WriteAllText(d2Output+".scheduler.json",System.Text.Json.JsonSerializer.Serialize(IVANCALC.Epb.Core.E4D2CpuScheduler.Snapshot()));
    Console.WriteLine("E4D2 MULTICORE PASS");
}
// E4E3C targeted physical probes, separate from the inherited 457 assertions.
if(Environment.GetEnvironmentVariable("R7H6_E4E3C_PROBE")=="1")
{
    const double cp=.000279, pressure=101325;
    var dry=G.ExhaustWithDrain(cp,100,100,5,.003,13,.003,21,.006,pressure,true);
    var oldDry=G.ExhaustState(cp,100,100,5,.003,13,.003,21,.006,pressure);
    Check(dry.Drain is null&&dry.C==oldDry.C&&dry.X==oldDry.X,"E4E3C exact dry recovery compatibility");
    var wet=G.ExhaustWithDrain(cp,100,100,5,.003,13,.003,21,.014,pressure,true);
    Check(wet.Drain is {CondensateKg:>0}&&wet.C>0&&Math.Abs(wet.X-J2.SaturationHumidityRatio(wet.C,pressure))<1e-12,"E4E3C liquid exhaust equilibrium");
    var drain=wet.Drain!;
    Check(Math.Abs(100*.014-100*wet.X-drain.CondensateKg)<1e-10,"E4E3C exhaust vapour plus liquid mass balance");
    Check(Math.Abs(100*G.MoistEnthalpy(cp,21,.014)-100*(G.MoistEnthalpy(cp,13,.003)-G.MoistEnthalpy(cp,5,.003))-100*G.MoistEnthalpy(cp,wet.C,wet.X)-drain.EnthalpyKwh)<1e-10,"E4E3C exhaust enthalpy balance including liquid drain");
    Reject(()=>G.ExhaustWithDrain(cp,100,100,5,.003,13,.003,21,.014,pressure,false),"E4E3C undeclared recovery drain rejected");
    Reject(()=>G.ExhaustWithDrain(cp,100,100,-15,.001,15,.001,20,.012,pressure,true),"E4E3C subzero recovery requires separate frost model");
    Reject(()=>Cooling.Step(csnap,1,30,[cc with {Terminals=[ct with {DewPointCelsius=27}]}]),"E4E3C active terminal with unsafe humidity boundary rejected");
    var safe=Cooling.Step(csnap,1,30,[cc with {Terminals=[ct with {DewPointCelsius=27,AvailableOnHours=0}]}]);
    Check(safe.Controls[0].UnsafeTrialCoolingLockedOut&&safe.Thermal.Circuits[0].Terminals[0].DeliveredKwh==0&&safe.Thermal.Circuits[0].Terminals[0].UnmetKwh==ct.DemandKwh,"E4E3C unsafe trial lockout preserves unmet load and zero cooling");
    Console.WriteLine("E4E3C DIRECT PHYSICS 8/8 PASS");
}
// E4E3 calibrated budget probe: exercise production admission with externally calibrated fixture estimates.
if(Environment.GetEnvironmentVariable("R7H6_E4E3_RESOURCE_CALIBRATION") is string calibrationPath)
{
    using var document=System.Text.Json.JsonDocument.Parse(File.ReadAllText(calibrationPath));
    int checks=0;
    foreach(var row in document.RootElement.GetProperty("Scenarios").EnumerateArray())
    {
        var e=row.GetProperty("Estimate");
        var estimate=new IVANCALC.Epb.Core.EvidenceResourceAdmission.Estimate(e.GetProperty("RamBytes").GetInt64(),e.GetProperty("DiskBytes").GetInt64(),e.GetProperty("WorkingBytes").GetInt64());
        var decision=IVANCALC.Epb.Core.EvidenceResourceAdmission.Select(estimate,row.GetProperty("AvailableRamBytes").GetInt64(),row.GetProperty("AvailableDiskBytes").GetInt64(),row.GetProperty("RamReserveBytes").GetInt64(),row.GetProperty("DiskReserveBytes").GetInt64());
        if(decision.Choice.ToString()!=row.GetProperty("Expected").GetString())throw new InvalidOperationException("E4E3 calibrated admission mismatch");
        Console.WriteLine($"E4E3 RESOURCE PASS {++checks}: zones={row.GetProperty("Zones").GetInt32()}, choice={decision.Choice}, {decision.Reason}");
    }
    Console.WriteLine($"E4E3 RESOURCE FINAL {checks}/{checks} PASS");
}
// E4E3D2 local mass-transfer contract (actual production operator).
if(Environment.GetEnvironmentVariable("R7H6_E4E3D2_PROBE")=="1")
{
    const string evidence="MODEL:EXECUTED:LOCAL-SURFACE-SYNTHETIC";
    var a=new BI.ZoneLatentSurfaceCoupling.SurfaceModel("Z","cold",2,2e-5,.68,0,evidence);
    var b=a with {SurfaceId="warm",InitialFilmKg=.01};
    var q=new BI.ZoneLatentSurfaceCoupling(new[]{a,b},new[]{"Z"},0,8760);
    int checks=0;
    void Verify(bool ok,string name){if(!ok)throw new Exception("D2 direct: "+name);checks++;Console.WriteLine("D2 PASS "+name);}
    void RejectD2(Action action,string name){try{action();}catch(InvalidOperationException){checks++;Console.WriteLine("D2 PASS "+name);return;}throw new Exception("D2 accepted invalid "+name);}
    var temps=new Dictionary<string,double>{{"cold",5},{"warm",25}};
    (double,double,double) Boundary(string z)=>(.012,.005,101325);
    q.ValidateGeometry(new Dictionary<string,IReadOnlyDictionary<string,double>>{{"Z",new Dictionary<string,double>{{"cold",2},{"warm",2}}}});
    RejectD2(()=>q.ValidateGeometry(new Dictionary<string,IReadOnlyDictionary<string,double>>{{"Z",new Dictionary<string,double>{{"cold",3},{"warm",2}}}}),"area mismatch");
    RejectD2(()=>new BI.ZoneLatentSurfaceCoupling(new[]{a,a},new[]{"Z"},0,8760),"duplicate surface");
    q.PrepareHour(0,1);Verify(!q.Refine(0,1,temps,Boundary),"first trial requires replay");
    RejectD2(()=>q.ConfirmHour(0),"unconverged commit rejected");
    var pending=q.Pending(0)["Z"];var rows=pending.LocalSurfaces!;
    Verify(rows[0].SignedWaterToVaporKg<0&&rows[1].SignedWaterToVaporKg==.01,"simultaneous condensation and film-limited evaporation");
    Verify(q.FinalFilmKg["cold"]==0&&q.FinalFilmKg["warm"]==.01,"trial does not commit film");
    Verify(Math.Abs(rows.Sum(r=>r.HeatToSurfaceWatts)-1000*pending.HeatToZoneKwh)<1e-10,"latent heat closure");
    var x=.012+.005*pending.SignedWaterToVaporKg;var pv=101325*x/(.62198+x);
    Verify(Math.Abs(pv-rows[0].ZoneVaporPressurePa)<1e-9,"implicit humidity closure");
    Verify(q.Refine(0,1,temps,Boundary),"repeated trial converges");q.ConfirmHour(0);
    Verify(q.FinalFilmKg["cold"]==rows[0].LiquidFilmKgAfter&&q.FinalFilmKg["warm"]==0,"commit exact film inventory");
    RejectD2(()=>q.ConfirmHour(0),"duplicate commit rejected");
    q.PrepareHour(1,1);RejectD2(()=>q.Refine(1,1,new Dictionary<string,double>{{"cold",-1},{"warm",25}},Boundary),"ice domain rejected");
    Verify(q.FinalFilmKg["cold"]==rows[0].LiquidFilmKgAfter,"failed trial preserves committed film");
    Console.WriteLine($"E4E3D2 DIRECT {checks}/{checks} PASS");
}
if(Environment.GetEnvironmentVariable("R7H6_E4E3D5_PROBE")=="1")
{
    const string ev5="MODEL:EXECUTED:SYNTHETIC-MIXED-PHASE";
    var model5=new BI.ZoneLatentSurfaceCoupling.SurfaceModel("Z","face",2,2e-5,.68,.01,ev5){MixedPhase=new(.5,0,ev5)};
    int n5=0;
    void Test5(bool ok,string name){if(!ok)throw new Exception("D5 "+name);Console.WriteLine("D5 PASS "+name);n5++;}
    void Reject5(Action action,string name){try{action();}catch(InvalidOperationException){Test5(true,name);return;}throw new Exception("D5 accepted "+name);}
    var film5=new BI.ZoneLatentSurfaceCoupling(new[]{model5},new[]{"Z"},0,8760);
    BI.ZoneLatentSurfaceCoupling.LocalImpact Step5(int step,double t,double x){film5.PrepareHour(step,1);var temps=new Dictionary<string,double>{{"face",t}};Test5(!film5.Refine(step,1,temps,_=>(x,.005,101325)),"first trial replay "+step);Reject5(()=>film5.ConfirmHour(step),"unconverged commit "+step);var r=film5.Pending(step)["Z"].LocalSurfaces!.Single();Test5(film5.FinalMixedInventory["face"]==r.MixedPhase!.Before,"trial immutable "+step);Test5(film5.Refine(step,1,temps,_=>(x,.005,101325)),"converged "+step);film5.ConfirmHour(step);Test5(film5.FinalMixedInventory["face"]==r.MixedPhase!.After,"accepted inventory "+step);return r;}
    var dep5=Step5(0,-5,.012);Test5(dep5.SignedWaterToVaporKg<0&&dep5.MixedPhase!.After.IceKg>.01&&dep5.LiquidFilmKgAfter==0&&dep5.HeatToSurfaceWatts>0,"deposition and initial liquid freezing");
    var mix5=Step5(1,-.25,.004);Test5(mix5.MixedPhase!.After.IceKg>0&&mix5.LiquidFilmKgAfter>0&&Math.Abs(mix5.MixedPhase.EquilibriumIceFraction-.5)<1e-12,"mixed phase interval");
    var melt5=Step5(2,2,.012);Test5(melt5.MixedPhase!.After.IceKg==0&&melt5.LiquidFilmKgAfter>0,"melting to liquid");
    var again5=Step5(3,-5,.012);var sub5=Step5(4,-5,0);Test5(sub5.SignedWaterToVaporKg>0&&sub5.HeatToSurfaceWatts<0&&sub5.MixedPhase!.After.IceKg<again5.MixedPhase!.After.IceKg,"sublimation");
    var dry5=Step5(5,25,0);Test5(dry5.SignedWaterToVaporKg>0&&dry5.MixedPhase!.After.IceKg==0,"warm evaporation");
    foreach(var r in new[]{dep5,mix5,melt5,again5,sub5,dry5}){var m=r.MixedPhase!;Test5(Math.Abs(m.Before.LiquidKg+m.Before.IceKg-r.SignedWaterToVaporKg-m.After.LiquidKg-m.After.IceKg)<1e-12&&Math.Abs(m.Before.EnthalpyKwh-m.After.EnthalpyKwh-r.SignedWaterToVaporKg*m.VaporEnthalpyKwhKg-r.HeatToSurfaceWatts/1000)<1e-12,"water and enthalpy closure");}
    var pure5=BI.ZoneLatentSurfaceCoupling.MixedProposal(new(.01,0,0),0,-5,.5,.68);
    Test5(Math.Abs(pure5.HeatToSurfaceKwh-.01*(333.55+2.1*5)/3600)<1e-12,"pure freezing fusion and sensible heat");
    var pureMelt5=BI.ZoneLatentSurfaceCoupling.MixedProposal(pure5.After,0,0,.5,.68);
    Test5(pureMelt5.After.IceKg==0&&Math.Abs(pureMelt5.HeatToSurfaceKwh+pure5.HeatToSurfaceKwh)<1e-12,"pure melting closes enthalpy cycle");
    film5.PrepareHour(6,1);Reject5(()=>film5.Refine(6,1,new Dictionary<string,double>{{"face",-21}},_=>(.004,.005,101325)),"out of domain");Test5(film5.FinalMixedInventory["face"]==dry5.MixedPhase!.After,"rejected trial preserves state");
    Reject5(()=>new BI.ZoneLatentSurfaceCoupling(new[]{model5 with {MixedPhase=new(0,0,ev5)}},new[]{"Z"},0,8760),"invalid interval");
    Console.WriteLine($"E4E3D5 DIRECT {n5}/{n5} PASS");
}
if(Environment.GetEnvironmentVariable("R7H6_E4E3D8_PROBE")=="1")
{
    const string ev8="MODEL:EXECUTED:SYNTHETIC-BULK-EQUILIBRIUM";
    int checks8=0;
    void Check8(bool b,string n){if(!b)throw new Exception("D8 "+n);checks8++;Console.WriteLine("D8 PASS "+n);}
    var b8=new BI.ZoneLatentSurfaceCoupling.BulkAirModel("Z",10,.68,ev8);
    var s8=new BI.ZoneLatentSurfaceCoupling(Array.Empty<BI.ZoneLatentSurfaceCoupling.SurfaceModel>(),new[]{"Z"},0,8760,new[]{b8});
    var air8=new Dictionary<string,double>{{"Z",10}};var noFaces8=new Dictionary<string,double>();
    s8.PrepareHour(0,1);
    double sat8=J2.SaturationHumidityRatio(10,101325);
    Check8(!s8.Refine(0,1,noFaces8,_=>(sat8+.001,.01,101325),air8),"condensation needs coupled replay");
    var r8=s8.Pending(0)["Z"].BulkAir!;
    Check8(Math.Abs(r8.SignedWaterToVaporKg+.1)<1e-12,"solved condensation source");
    Check8(Math.Abs(r8.After.LiquidKg-.1)<1e-12&&r8.EndHumidityRatio==sat8,"saturation and liquid inventory");
    Check8(Math.Abs(r8.HeatToZoneKwh-.068)<1e-12,"latent enthalpy released");
    Check8(s8.FinalBulkInventory["Z"].LiquidKg==0,"trial does not commit");
    try{s8.ConfirmHour(0);throw new Exception("unconverged accepted");}catch(InvalidOperationException){Check8(true,"unconverged commit rejected");}
    Check8(s8.Refine(0,1,noFaces8,_=>(sat8+.001,.01,101325),air8),"condensation converges");s8.ConfirmHour(0);
    Check8(s8.FinalBulkInventory["Z"]==r8.After,"inventory committed once");
    s8.PrepareHour(1,1);
    Check8(!s8.Refine(1,1,noFaces8,_=>(sat8-.0005,.01,101325),air8),"partial evaporation proposal");
    var p8=s8.Pending(1)["Z"].BulkAir!;
    Check8(Math.Abs(p8.SignedWaterToVaporKg-.05)<1e-12&&Math.Abs(p8.After.LiquidKg-.05)<1e-12,"partial evaporation retains saturated liquid");
    Check8(s8.Refine(1,1,noFaces8,_=>(sat8-.0005,.01,101325),air8),"partial evaporation converged");s8.ConfirmHour(1);
    s8.PrepareHour(2,1);
    Check8(!s8.Refine(2,1,noFaces8,_=>(sat8-.002,.01,101325),air8),"inventory limited evaporation proposal");
    var e8=s8.Pending(2)["Z"].BulkAir!;
    Check8(e8.After.LiquidKg==0&&e8.EndHumidityRatio<sat8,"complete evaporation below saturation");
    Check8(s8.Refine(2,1,noFaces8,_=>(sat8-.002,.01,101325),air8),"complete evaporation converged");s8.ConfirmHour(2);
    Check8(Math.Abs(r8.HeatToZoneKwh+p8.HeatToZoneKwh+e8.HeatToZoneKwh)<1e-12,"isothermal cycle energy closure");
    Check8(s8.FinalBulkInventory["Z"].LiquidKg==0,"no residual liquid");
    var cap8=new BI.ZoneLatentSurfaceCoupling(Array.Empty<BI.ZoneLatentSurfaceCoupling.SurfaceModel>(),new[]{"Z"},0,8760,new[]{b8 with {MaximumLiquidKg=.01}});cap8.PrepareHour(0,1);cap8.Refine(0,1,noFaces8,_=>(sat8+.001,.01,101325),air8);
    try{cap8.Refine(0,1,noFaces8,_=>(sat8+.001,.01,101325),air8);throw new Exception("capacity admitted");}catch(InvalidOperationException ex)when(ex.Message.Contains("capacity HOLD")){Check8(cap8.FinalBulkInventory["Z"].LiquidKg==0,"capacity HOLD before commit");}
    try{s8.PrepareHour(3,1);s8.Refine(3,1,noFaces8,_=>(.001,.01,101325),new Dictionary<string,double>{{"Z",-1}});throw new Exception("freezing admitted");}catch(InvalidOperationException ex)when(ex.Message.Contains("liquid domain")){Check8(s8.FinalBulkInventory["Z"].LiquidKg==0,"subzero bulk state rejected");}
    Console.WriteLine($"E4E3D8 DIRECT {checks8}/{checks8} PASS");
}
if(Environment.GetEnvironmentVariable("R7H6_E4E3D7_PROBE")=="1")
{
    const string ev7="MODEL:EXECUTED:SYNTHETIC-STIFF-ENTHALPY";
    int checks7=0;
    void Check7(bool ok,string name){if(!ok)throw new Exception("D7 "+name);checks7++;Console.WriteLine("D7 PASS "+name);}
    // Independent scalar thermal response T = T0 + R Q; high fusion
    // heat derivative within the .1 K interval causes raw Picard oscillation.
    var m7=new BI.ZoneLatentSurfaceCoupling.SurfaceModel("Z","face",2,2e-5,.68,.1,ev7){MixedPhase=new(.1,0,ev7)};
    var solver7=new BI.ZoneLatentSurfaceCoupling(new[]{m7},new[]{"Z"},0,8760);
    solver7.PrepareHour(0,1);
    double t7=-.8;bool converged7=false;int it7=0;
    var committed7=solver7.FinalMixedInventory["face"];
    for(it7=1;it7<=40;it7++)
    {
        converged7=solver7.Refine(0,1,new Dictionary<string,double>{{"face",t7}},_=>(.004,.005,101325));
        Check7(solver7.FinalMixedInventory["face"]==committed7,"trial inventory unchanged "+it7);
        if(converged7)break;
        t7=-.8+.12*solver7.Pending(0)["Z"].LocalSurfaces!.Single().HeatToSurfaceWatts;
    }
    Check7(converged7,"stiff scalar thermal response converges within original budget");
    var accepted7=solver7.Pending(0)["Z"].LocalSurfaces!.Single();var phase7=accepted7.MixedPhase!;
    Check7(phase7.After.IceKg>0&&phase7.After.LiquidKg>0,"root inside mixed interval");
    Check7(Math.Abs(t7-accepted7.SurfaceTemperatureCelsius)<1e-6,"actual thermal root consistency");
    Check7(Math.Abs(phase7.Before.LiquidKg+phase7.Before.IceKg-accepted7.SignedWaterToVaporKg-phase7.After.LiquidKg-phase7.After.IceKg)<1e-12,"water closure");
    Check7(Math.Abs(phase7.Before.EnthalpyKwh-phase7.After.EnthalpyKwh-accepted7.SignedWaterToVaporKg*phase7.VaporEnthalpyKwhKg-accepted7.HeatToSurfaceWatts/1000)<1e-12,"enthalpy closure");
    solver7.ConfirmHour(0);Check7(solver7.FinalMixedInventory["face"]==phase7.After,"accepted inventory commit");
    solver7.PrepareHour(1,1);Check7(!solver7.Refine(1,1,new Dictionary<string,double>{{"face",1}},_=>(.004,.005,101325)),"new hour requires replay");
    Check7(solver7.FinalMixedInventory["face"]==phase7.After,"new hour trial preserves inventory");
    Console.WriteLine($"E4E3D7 DIRECT {checks7}/{checks7} PASS; stiff scalar iterations={it7}; root={t7:R}");
}
if(Environment.GetEnvironmentVariable("R7H6_E4E3D3_PROBE")=="1")
{
    var fm=new BI.E4E3D3RecoveryFrost.Model(.4,.02,5,.01,"MODEL:EXECUTED:SYNTHETIC-FROST");
    var empty=BI.E4E3D3RecoveryFrost.Empty;
    int n3=0;
    void Test3(bool ok,string name){if(!ok)throw new Exception("D3 "+name);n3++;Console.WriteLine("D3 PASS "+name);}
    void Reject3(Action act,string name){try{act();}catch(InvalidOperationException){Test3(true,name);return;}throw new Exception("D3 incorrectly admitted "+name);}
    BI.E4E3D3RecoveryFrost.Result Step3(BI.E4E3D3RecoveryFrost.Inventory before,double outdoor,double x,bool bypass=false,double eta=.98,BI.E4E3D3RecoveryFrost.Model? model=null){var m=model??fm;var plan=BI.E4E3D3RecoveryFrost.Prepare(m,before,eta,outdoor,bypass);return BI.E4E3D3RecoveryFrost.Execute(m,plan,.000279,100,100,outdoor,.001,outdoor+plan.EffectiveEfficiency*(20-outdoor),.001,20,x,101325,1);}
    var ice=Step3(empty,-15,.0035);Test3(ice.Frost.DepositedKg>0&&ice.C<0&&ice.Frost.DepositedEnthalpyKwh<0,"subzero deposition");
    Test3(ice==Step3(empty,-15,.0035)&&empty.Kg==0,"deterministic uncommitted proposal");
    Test3(Math.Abs(ice.X-BI.E4E3D3RecoveryFrost.SaturationOverIce(ice.C,101325))<1e-12,"ice saturation equilibrium");
    var degraded=BI.E4E3D3RecoveryFrost.Prepare(fm with {DefrostTriggerKg=4},ice.Frost.After,.98,-15,false);Test3(degraded.EffectiveEfficiency<.98&&!degraded.Defrost,"inventory degradation");
    var def=Step3(ice.Frost.After,-15,.0035);Test3(def.Frost.Defrost&&def.Frost.Bypassed&&def.Frost.MeltwaterKg>0&&def.Frost.DefrostElectricKwh<=fm.ElectricDefrostKw,"capacity-limited defrost");
    Test3(def.Frost.After.Kg<ice.Frost.After.Kg&&Math.Abs(def.Frost.After.EnthalpyKwh-ice.Frost.After.EnthalpyKwh-def.Frost.DefrostElectricKwh)<1e-12,"ice energy closure");
    var next=def.Frost.After;double melt=def.Frost.MeltwaterKg,el=def.Frost.DefrostElectricKwh;int cycles=0;while(next.Kg>0&&cycles++<100){var d3d=Step3(next,-15,.0035);Test3(d3d.Frost.Defrost,"latched defrost");next=d3d.Frost.After;melt+=d3d.Frost.MeltwaterKg;el+=d3d.Frost.DefrostElectricKwh;}
    Test3(next==empty&&Math.Abs(melt-ice.Frost.After.Kg)<1e-12&&Math.Abs(el+ice.Frost.After.EnthalpyKwh)<1e-12,"complete melt and water closure");
    var d3warm=Step3(empty,5,.012);Test3(d3warm.Drain is {CondensateKg:>0}&&d3warm.Frost.DepositedKg==0,"liquid condensation");
    var dry=Step3(empty,-5,.001);Test3(dry.Frost.After==empty&&dry.Drain is null,"dry cold operation");
    var d3mixed=Enumerable.Range(1,100).Select(i=>Step3(empty,-8,.001+i*.0001)).FirstOrDefault(r=>r.C==0&&r.Frost.DepositedKg>0&&r.Drain is {CondensateKg:>0});Test3(d3mixed is not null,"d3mixed ice/liquid equilibrium at zero");
    Reject3(()=>Step3(empty,-15,.0035,model:fm with {DefrostTriggerKg=.001,MaximumIceKg=.002}),"ice capacity rejection");
    Reject3(()=>Step3(empty,-15,.0035,model:fm with {Evidence=""}),"unverified model rejection");
    Test3(empty.Kg==0&&ice.Frost.After.Kg==ice.Frost.DepositedKg,"rejected trial does not change prior inventory");
    Console.WriteLine($"E4E3D3 DIRECT {n3}/{n3} PASS");
}
// E4E1 connected integrated building qualification.
if(Environment.GetEnvironmentVariable("R7H6_E4E1_OUTPUT") is string eout)
{
    int count=int.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3_ZONES")??"24"), hours=int.Parse(Environment.GetEnvironmentVariable("R7H6_E4E1_HOURS")??"24"), width=6;
    bool seasonal=Environment.GetEnvironmentVariable("R7H6_E4E3B_SEASONAL")=="1";
    bool returnToWinter=seasonal&&Environment.GetEnvironmentVariable("R7H6_E4E3B_RETURN_TO_WINTER")=="1";
    bool autumnBypass=seasonal&&Environment.GetEnvironmentVariable("R7H6_E4E3B_AUTUMN_BYPASS")=="1";
    bool dryShoulder=seasonal&&Environment.GetEnvironmentVariable("R7H6_E4E3B_DRY_SHOULDER")=="1";
    bool subzeroFrost=seasonal&&Environment.GetEnvironmentVariable("R7H6_E4E3C_FROST_SUBZERO")=="1";
    bool isolateFrost=subzeroFrost&&Environment.GetEnvironmentVariable("R7H6_E4E3C_ISOLATE_FROST")=="1";
    bool coldPreheat=Environment.GetEnvironmentVariable("R7H6_E4E3D_PREHEAT")=="1";
    bool surfaceProbe=Environment.GetEnvironmentVariable("R7H6_E4E3D_SURFACE")=="1";
    bool predictiveProbe=Environment.GetEnvironmentVariable("R7H6_E4E3D2_PREDICTIVE")=="1";
    bool mixedProbe=Environment.GetEnvironmentVariable("R7H6_E4E3D5_MIXED")=="1";
    double phaseWidth=double.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D6_INTERVAL")??"0.5",System.Globalization.CultureInfo.InvariantCulture);
    int surfaceZones=int.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D6_SURFACE_ZONES")??"1");
    bool prolonged=Environment.GetEnvironmentVariable("R7H6_E4E3D6_PROLONGED")=="1";
    bool bulkProbe=Environment.GetEnvironmentVariable("R7H6_E4E3D8_BULK")=="1";
    int moistureHoursD7=int.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D7_MOISTURE_HOURS")??(prolonged?"24":"6"));
    if(moistureHoursD7<0||moistureHoursD7>8760)throw new Exception("Invalid D7 moisture duration");
    if(surfaceZones<1||surfaceZones>count||!double.IsFinite(phaseWidth))throw new Exception("Invalid D6 fixture input");
    bool iceProbe=Environment.GetEnvironmentVariable("R7H6_E4E3D3_FROST")=="1";
    int initialization=seasonal&&hours==8760?744:0, reportingHours=hours;hours+=initialization;
    if(count<24||count>192||count%12!=0||reportingHours<2||reportingHours>8760)throw new InvalidOperationException("E4E3 grid fixture requires 24–192 zones in multiples of 12 and 2–8760 hours.");
    string Id(int i)=>"Z"+(i+1);
    double[] Repeat(double value)=>Enumerable.Repeat(value,hours).ToArray();
    int YearHour(int h)=>(h-initialization+8760)%8760;
    int Regime(int yearHour){
        if(!seasonal)return 0;
        int autumn=reportingHours==8760?6552:3*reportingHours/4;
        int shoulder=reportingHours==8760?48:24;
        if(dryShoulder&&(reportingHours==8760||returnToWinter)&&yearHour>=autumn-shoulder&&yearHour<autumn)return 1;
        return reportingHours==8760?(yearHour<2160||yearHour>=6552?0:yearHour<4392?1:2):returnToWinter?(yearHour<reportingHours/4||yearHour>=3*reportingHours/4?0:yearHour<reportingHours/2?1:2):(yearHour<reportingHours/3?0:yearHour<2*reportingHours/3?1:2);
    }
    bool Bypass(int yearHour){int autumn=reportingHours==8760?6552:3*reportingHours/4;return autumnBypass&&(reportingHours==8760||returnToWinter)&&yearHour>=autumn&&yearHour<autumn+24;}
    double Outdoor(int yearHour)=>Regime(yearHour)==0?(subzeroFrost?(Environment.GetEnvironmentVariable("R7H6_E4E3D4_MULTI_FREEZE")=="1"?(prolonged?-10:yearHour%24<8?-10:yearHour%24<16?-5:-1):-5):5):30;
    double Humidity(int yearHour)=>Regime(yearHour)==2?.014:subzeroFrost&&Regime(yearHour)==0?.001:.003;
    double[] Weather()=>Enumerable.Range(0,hours).Select(h=>Outdoor(YearHour(h))).ToArray();
    var edges=new List<(int a,int b)>();
    for(int i=0;i<count;i++) {if(i+1<count&&(i+1)%width!=0)edges.Add((i,i+1));if(i+width<count)edges.Add((i,i+width));}
    var walls=edges.Select((e,k)=>new Iso52016SharedInterzoneNetwork.Wall("D1W"+k,Id(e.a),Id(e.b),15,1,300000)).ToArray();
    var owners=walls.Select(w=>new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership(w.PhysicalWallId,w.PhysicalWallId,w.PhysicalWallId)).ToArray();
    var inputs=Enumerable.Range(0,count).Select(i=>{
        var src=H6Zone(Id(i),2000);
        var wallFaces=edges.Select((e,k)=>(e,k)).Where(x=>x.e.a==i||x.e.b==i).Select(x=>src.Elements[1] with {ElementId="D1W"+x.k}).ToArray();
        var win=new Iso52016ElementInput("WIN-"+i,Iso52016ElementKind.TransparentExterior,4,null,predictiveProbe&&i<surfaceZones?4.5:1.2,0,Iso52016MassDistributionClass.D,0,.5,4,4,16,4,.5,"S");
        var boundary=new Iso52016HourlyBoundaryInput(Repeat(3600),Weather(),Weather(),Enumerable.Range(0,hours).Select(h=>seasonal&&Regime(YearHour(h))!=0?4000d:20d).ToArray(),Repeat(0),Repeat(20),Repeat(seasonal?23:26),
            new Dictionary<string,IReadOnlyList<double>>{{"S",Repeat(0)}},Enumerable.Repeat(1,hours).ToArray(),wallFaces.ToDictionary(f=>f.ElementId,f=>(IReadOnlyList<double>)Repeat(20)));
        return src with {Zone=src.Zone with {MaximumCoolingPowerWatts=seasonal?5000:0},Elements=[src.Elements[0],win,..wallFaces],Boundary=boundary,InitializationHours=initialization,AnnualHours=reportingHours};
    }).ToArray();
    int units=count/2;string Aid(int i)=>"E1AHU"+i;string Zid(int i,int z)=>"Z"+(2*i+z);
    BI.VentilationHourlyCouplingAdapter MultiVent(double outdoor=5,double outdoorX=.003,double initialX=.006,string? bad=null)
    {
        var networks=new List<J.FrozenNetwork>();var frozen=new List<H.FrozenAhu>();var passports=new List<I.ZonePassport>();
        var demands=new Dictionary<string,IReadOnlyList<J.Demand>>();var exterior=new Dictionary<string,IReadOnlyList<V.Input>>();var sources=new Dictionary<string,IReadOnlyList<J2.HourSource>>();var initial=new Dictionary<string,double>();
        for(int i=0;i<units;i++){
            var aid=Aid(i);string z1=Zid(i,1),z2=Zid(i,2);string N(string n)=>aid+":"+n;
            networks.Add(ventilationNetwork with {AhuId=aid,Nodes=ventilationNetwork.Nodes.Select(n=>n with {Id=N(n.Id),ZoneId=n.ZoneId=="Z1"?z1:n.ZoneId=="Z2"?z2:null}).ToArray(),Ducts=ventilationNetwork.Ducts.Select(d=>d with {Id=N(d.Id),From=N(d.From),To=N(d.To)}).ToArray(),Fans=ventilationNetwork.Fans.Select(f=>f with {Id=N(f.Id),From=N(f.From),To=N(f.To)}).ToArray(),OutsideIntakeDuctId=N(ventilationNetwork.OutsideIntakeDuctId),RecirculationDuctId=N(ventilationNetwork.RecirculationDuctId),SupplyFanId=N(ventilationNetwork.SupplyFanId),ExtractFanId=N(ventilationNetwork.ExtractFanId)});
            var p=new G.Plant(aid,ahuEvidence,new[]{z1,z2},1.2,.000279,.68,500,300,.7,.65,.8,.30,true){RecoveryLiquidDrainVerified=Environment.GetEnvironmentVariable("R7H6_E4E3C_DRAIN")=="1",PredictiveFrost=iceProbe?new BI.E4E3D3RecoveryFrost.Model(.4,.4,5,.01,"MODEL:EXECUTED:SYNTHETIC-FROST"):null};
            bool frostProbe=Environment.GetEnvironmentVariable("R7H6_E4E3C_FROST_BYPASS")=="1";
            frozen.Add(new(p,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,frostProbe&&!subzeroFrost?6:-3,frostProbe?H.FrostStrategy.VerifiedBypass:H.FrostStrategy.SourceVerified,ahuEvidence));
            passports.Add(new(z1,100,1.2,1100,ahuEvidence));passports.Add(new(z2,100,1.2,900,ahuEvidence));
            var demand=new J.Demand("SITE",0,1,400,.8,new Dictionary<string,double>{{z1,100},{z2,100}},null,ahuEvidence);
            demands.Add(aid,Enumerable.Range(0,8760).Select(h=>demand with {Hour=h}).ToArray());
            foreach(var z in new[]{z1,z2}){initial.Add(z,initialX);exterior.Add(z,Enumerable.Range(0,8760+initialization).Select(h=>new V.Input(z,"SITE",h,1.2,293.15,Outdoor(YearHour(h))+273.15,293.15,1.2,1.2,0,new[]{new V.PressurePath("LEAK:"+z,V.PathCategory.Leakage,1,0,100,.65,ahuEvidence)},Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),-2000,2000,1e-5,1e-12,120)).ToArray());}
            var source=new J2.HourSource("SITE",0,420,outdoor,outdoorX,101325,outdoor,outdoorX,.5,0,G.HeatRecoveryControl.Uncontrolled,15,outdoor,-5,.001,.001,false,0,.003,0,.002,new[]{new I.ZoneCo2Source(z1,.03,ahuEvidence),new I.ZoneCo2Source(z2,.01,ahuEvidence)},new Dictionary<string,double>{{z1,.002},{z2,.001}},Array.Empty<I.InterzoneTransfer>(),ahuEvidence){PassiveAirTreatment=true,FullMoistAirChain=true};
            sources.Add(aid,Enumerable.Range(0,8760).Select(h=>source with {Hour=h,OutdoorAmbientC=Outdoor(h),OutdoorPreconditionedC=Outdoor(h),VerifiedFrostInletC=Outdoor(h),OutdoorAmbientX=Humidity(h),OutdoorPreconditionedX=Humidity(h),TemperatureRecoveryEfficiency=iceProbe?.98:source.TemperatureRecoveryEfficiency,RecoveryControl=Bypass(h)?G.HeatRecoveryControl.Bypassed:G.HeatRecoveryControl.Uncontrolled,ExecuteVerifiedFrostBypass=frostProbe,ZoneMoistureGenerationKgH=predictiveProbe&&2*i<surfaceZones&&h<moistureHoursD7?new Dictionary<string,double>{{z1,1.2},{z2,2*i+1<surfaceZones?1.2:.001}}:source.ZoneMoistureGenerationKgH}).ToArray());
        }
        // Corrupt the last source hour to ensure a short run cannot skip late validation.
        var lastAhu=Aid(units-1);var lastZone=Zid(units-1,2);
        if(bad=="co2"){var rows=(J2.HourSource[])sources[lastAhu];rows[^1]=rows[^1] with {ZoneCo2Generation=[new I.ZoneCo2Source(lastZone,.01,ahuEvidence)]};}
        if(bad=="moisture"){var rows=(J2.HourSource[])sources[lastAhu];rows[^1]=rows[^1] with {ZoneMoistureGenerationKgH=new Dictionary<string,double>{{lastZone,.001}}};}
        if(bad=="demand"){var rows=(J.Demand[])demands[lastAhu];rows[^1]=rows[^1] with {ZoneMinimumSupplyM3H=new Dictionary<string,double>{{lastZone,100},{Zid(units-1,1).ToLowerInvariant(),100}}};}
        if(bad=="exterior"){var rows=(V.Input[])exterior[lastZone];rows[^1]=rows[^1] with {Hour=8758};}
        var closed=new J2(frozen,passports,initial,sources,initialization,8760);
        BI.ZoneLatentSurfaceCoupling? latent=null;
        if(surfaceProbe){var flux=initial.Keys.ToDictionary(z=>z,z=>(IReadOnlyList<BI.ZoneLatentSurfaceCoupling.ZoneFlux>)Enumerable.Range(0,8760).Select(h=>new BI.ZoneLatentSurfaceCoupling.ZoneFlux(z,"SITE",h,"TEST:"+z,z=="Z1"?(h==0?-.01:h==1?.01:0):0,.68,.4,"MODEL:EXECUTED:SYNTHETIC-PRESCRIBED-FLUX-FIXTURE")).ToArray());latent=new(flux,initial.Keys.ToDictionary(z=>z,z=>0d),initial.Keys.ToArray(),initialization,8760);}
        if(predictiveProbe){
            const string ev="MODEL:EXECUTED:SYNTHETIC-LOCAL-SURFACE-FIXTURE";
            var localModels=Enumerable.Range(0,surfaceZones).SelectMany(j=>new BI.ZoneLatentSurfaceCoupling.SurfaceModel[]{new(Id(j),Id(j)+"/WIN-"+j,4,2e-5,.68,0,ev),new(Id(j),Id(j)+"/EXT-"+Id(j),20,2e-5,.68,.01,ev)}).ToArray();
            if(mixedProbe)localModels=localModels.Select(m=>m with {MixedPhase=new(phaseWidth,0,ev)}).ToArray();
            latent=new(localModels,initial.Keys.ToArray(),initialization,8760,bulkProbe?Enumerable.Range(0,surfaceZones).Select(j=>new BI.ZoneLatentSurfaceCoupling.BulkAirModel(Id(j),10,.68,ev)).ToArray():null);
        }
        return new(networks,demands,exterior,initial.Keys.ToArray(),initialization,8760,closed,latent);
    }

    if(Environment.GetEnvironmentVariable("R7H6_E4E1_NEGATIVE")=="1")
    {
        var expected=new Dictionary<string,string>{{"co2","CO2 generation must cover each AHU zone"},{"moisture","humidity generation must cover each AHU zone"},{"demand","invalid AHU demand calendar or zone scope"},{"exterior","exterior source scenario/hour identity mismatch"}};
        foreach(var (bad,message) in expected){try{_=MultiVent(bad:bad);throw new Exception("Invalid last hour admitted: "+bad);}catch(InvalidOperationException ex) when(ex.Message.Contains(message,StringComparison.Ordinal)){Console.WriteLine("E4E1 NEGATIVE PASS "+bad+": "+ex.Message);}}
        return;
    }
    string HC(int i)=>"H"+(i+1);string CC(int i)=>"C"+(i+1);
    var wetCoils=seasonal?Enumerable.Range(units/2,units-units/2).Select(i=>exactWet with {AhuId=Aid(i),CircuitId="AH-C"+i,Wet=exactWet.Wet! with {AutomaticDryWet=true}}).ToArray():[];
    var ecoils=Enumerable.Range(0,seasonal?units/4:units/2).Select(i=>bufferCoil with {AhuId=Aid(i),CircuitId="AH-H"+i,TargetSupplyCelsius=18,MaximumKw=.2}).ToArray();
    var esteam=Enumerable.Range(seasonal?units/4:units/2,seasonal?units/4:units-units/2).Where(_=>!isolateFrost).Select(i=>new IVANCALC.Eaw.Grasshopper.Runtime.Generation.MoistAirRuntime.SteamControl(Aid(i),.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1,VerifiedColdPreheat=coldPreheat?new IVANCALC.Eaw.Grasshopper.Runtime.Generation.MoistAirRuntime.ColdSteamPreheat(Environment.GetEnvironmentVariable("R7H6_E4E3D_LOW_CAP") == "1" ? .0001 : 2,2,"MODEL:EXECUTED:SYNTHETIC-ELECTRIC-PREHEATER"):null}).ToArray();
    var egraph=new MultiEmitterAuthoring.Graph(Enumerable.Range(0,count).Select(i=>authoredGraph.Circuits[0] with {Id=HC(i),Name=HC(i),Supply=i==0?35:55,Return=i==0?25:45}).Concat(ecoils.Select(c=>new MultiEmitterAuthoring.Circuit(c.CircuitId,c.CircuitId,"Heating",55,45))).ToArray(),Enumerable.Range(0,count).Select(i=>authoredGraph.Terminals[0] with {Id="RAD"+i,SetId="S"+i,CircuitId=HC(i)}).ToArray());
    if(seasonal)egraph=egraph with {Circuits=egraph.Circuits.Concat(Enumerable.Range(0,count).Select(i=>authoredCoolGraph.Circuits[0] with {Id=CC(i),Name=CC(i)})).Concat(wetCoils.Select(c=>new MultiEmitterAuthoring.Circuit(c.CircuitId,c.CircuitId,"Cooling",12,17))).ToArray(),Terminals=egraph.Terminals.Concat(Enumerable.Range(0,count).Select(i=>authoredCoolGraph.Terminals[0] with {Id="CEIL"+i,SetId="CS"+i,CircuitId=CC(i)})).ToArray()};
    var eproj=MultiEmitterAuthoring.Resolve(egraph,Enumerable.Range(0,count).Select(i=>new MultiEmitterAuthoring.ZoneOwner(Id(i),"Heating","S"+i)).Concat(seasonal?Enumerable.Range(0,count).Select(i=>new MultiEmitterAuthoring.ZoneOwner(Id(i),"Cooling","CS"+i)):[]).ToArray());
    var gen=Unit("A",Enumerable.Range(1,count-1).Select(HC).Concat(ecoils.Select(c=>c.CircuitId)).ToArray()) with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=60d*count/24}};
    var plants=new List<EquipmentAdmission.SetPlant>{new("P",Plant(GeneratorArrangement.Independent,gen))};
    if(seasonal){plants.Add(new("PC",Plant(GeneratorArrangement.Independent,cgen with {CoolingCircuitIds=Enumerable.Range(0,count).Select(CC).ToArray(),CoolingPerformance=cgen.CoolingPerformance! with {ConstantCapacityKw=100d*count/24}})));plants.Add(new("PCA",Plant(GeneratorArrangement.Independent,cgen with {Id="CH-AHU",CoolingCircuitIds=wetCoils.Select(c=>c.CircuitId).ToArray(),CoolingPerformance=cgen.CoolingPerformance! with {ConstantCapacityKw=40d*count/24}})));}
    var esnap=EquipmentAdmission.Inspect(egraph,eproj,plants,new([tank with {ChargeControl=StorageChargeControl.ExternalRequest,StandbyUaWPerK=2}],"Test"),[],[],"accepted");
    var estep=bufferStep with {Hours=1,Mode=Canon.Execution.Sequential,Controls=[new("ST",55,2)],Terminals=eproj.Instances.Select(i=>authoredBoundary with {InstanceId=i.Id,AvailableOnHours=1}).ToArray(),Circuits=Enumerable.Range(0,count).Select(i=>authoredPolicy with {CircuitId=HC(i),HeaderMixerPresent=true}).Concat(ecoils.Select(c=>authoredPolicy with {CircuitId=c.CircuitId,HeaderMixerPresent=false})).ToArray()};
    if(seasonal)estep=estep with {Terminals=eproj.Instances.Select(i=> (i.Definition.Service=="Cooling"?authoredCoolBoundary:authoredBoundary) with {InstanceId=i.Id,AvailableOnHours=1}).ToArray(),Circuits=estep.Circuits.Concat(Enumerable.Range(0,count).Select(i=>authoredCoolPolicy with {CircuitId=CC(i),Method=GeneratorSupplyMethod.Fixed,HeaderMixerPresent=true})).Concat(wetCoils.Select(c=>authoredPolicy with {CircuitId=c.CircuitId})).ToArray()};
    var eschedule=Enumerable.Range(0,hours).Select(h=>(IReadOnlyList<Canon.Substep>)new[]{estep with {OutdoorCelsius=Outdoor(YearHour(h)),Controls=seasonal&&Regime(YearHour(h))!=0?[new("ST",55,0)]:estep.Controls}}).ToArray();
    var allCoils=ecoils.Concat(wetCoils).ToArray();
    var weights=eproj.Instances.ToDictionary(x=>x.Id,x=>1d);var alloc=GC.GetTotalAllocatedBytes(true);var startCpu=System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
    using var eprofile=Environment.GetEnvironmentVariable("R7H6_E4E1_PROFILE")=="1"?IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin():null;
    using var diskEvidence=Environment.GetEnvironmentVariable("R7H6_E4E2B_DISK") is string diskRoot?new IVANCALC.Epb.Core.AcceptedEvidenceArchive(diskRoot,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"):null;
    BI.VentilationHourlyCouplingAdapter? actualBridge=null;
    BI.VentilationHourlyCouplingAdapter BuildVent()=>actualBridge=MultiVent();
    var diagnosticSettingsD6=Environment.GetEnvironmentVariable("R7H6_E4E3D6_ITERATIONS") is string diagnosticIterationsD6?new Iso52016CoupledHourSettings(MaximumIterations:int.Parse(diagnosticIterationsD6),Relaxation:double.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D6_RELAXATION")??"0.7",System.Globalization.CultureInfo.InvariantCulture)):null;
    var watch=System.Diagnostics.Stopwatch.StartNew();H6.Result run;
    try{run=diskEvidence is null?H6.Calculate(esnap,Canon.Initialize(esnap),inputs,walls,eschedule,weights,h6fractions,settings:diagnosticSettingsD6,faceOwnership:owners,ventilationFactory:BuildVent,coils:allCoils,steam:esteam):H6.CalculateDiskBacked(diskEvidence,esnap,Canon.Initialize(esnap),inputs,walls,eschedule,weights,h6fractions,settings:diagnosticSettingsD6,faceOwnership:owners,ventilationFactory:BuildVent,coils:allCoils,steam:esteam);}
    catch(InvalidOperationException ex){if(actualBridge?.ClosedLoop is {} closed){var priorHumidityE3B=closed.PreviousHumidityRatio;Console.WriteLine($"E4E3B HOLD: {ex.Message}; prior humidity range={priorHumidityE3B.Values.Min():R}..{priorHumidityE3B.Values.Max():R}");if(diskEvidence is null)Console.WriteLine($"E4E3B accepted prefix={actualBridge.Completed.Count}; next year hour={YearHour(actualBridge.Completed.Count)}");}throw;}
    watch.Stop();actualBridge=null; // Retain the bridge only for failure diagnostics.
    var allocated=GC.GetTotalAllocatedBytes(true)-alloc;var cpu=(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-startCpu).TotalSeconds;var peak=System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64;
    var managed=GC.GetTotalMemory(true);var pjson=new System.Text.Json.JsonSerializerOptions{NumberHandling=System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals};
    string Hash<T>(T value){using var sha=System.Security.Cryptography.SHA256.Create();using var cs=new System.Security.Cryptography.CryptoStream(Stream.Null,sha,System.Security.Cryptography.CryptoStreamMode.Write);System.Text.Json.JsonSerializer.Serialize(cs,value,pjson);cs.FlushFinalBlock();return Convert.ToHexString(sha.Hash!);}
    double cooling=run.Ledger.Sum(l=>l.ZoneTerminalKwh.Values.Where(v=>v<0).Sum(v=>-v)),heat=run.Ledger.Sum(l=>l.ZoneTerminalKwh.Values.Where(v=>v>0).Sum()),coil=run.Ventilation.Sum(v=>v.CoilHeatingKwh),water=run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.HumidifierWaterKg)),charge=run.Hours.SelectMany(h=>h.Steps).Sum(s=>s.Sequential!.Storage["ST"].ChargedKwh),discharge=run.Hours.SelectMany(h=>h.Steps).Sum(s=>s.Sequential!.Storage["ST"].DeliveredKwh);
    double coilCooling=run.Ventilation.Sum(v=>v.CoilCoolingKwh),condensate=run.Ventilation.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.CoolingCondensateKg));
    if(seasonal)Console.WriteLine($"Seasonal probe max room={run.Thermal.Hours.Max(h=>h.AirTemperatureCelsius.Values.Max())}; minimum HVAC={run.Thermal.Hours.Min(h=>h.DeliveredHvacWatts.Values.Min())}; heating={heat}; cooling={cooling}");
    if(seasonal&&(cooling<=0||coilCooling<=0||condensate<=0))throw new Exception($"Seasonal service coverage: cooling={cooling}, coilCooling={coilCooling}, condensate={condensate}");
    if(run.Thermal.Hours.Count!=hours||run.Ledger.Count!=hours||run.Ventilation.Count!=hours||run.Thermal.MaxAbsoluteHourlyResidualJoules>1e-3||run.Ledger.Any(l=>l.MaxNodeResidualKwh>1e-8)||heat<=0||coil<=0||(!isolateFrost&&water<=0)||charge<=0||discharge<=0||run.Ventilation.Any(v=>v.ThermalByAhu.Count!=units||v.MaximumHumidityResidualKg>1e-8))throw new Exception($"E4E1 coverage: heat={heat},coil={coil},water={water},charge={charge},discharge={discharge}");
    int replay=0,bypassedHours=0,automaticFrostBypassHours=0;double reportingHeat=0,reportingCooling=0,reportingCarrier=0;
    var regimeStats=new double[3,8]; // count, heating, cooling, AHU heat/cool, water, condensate, carrier.
    if(seasonal){
      if(run.FinalState.NextHour!=hours)throw new Exception("Seasonal final state hour mismatch");
      for(int hourE3B=0;hourE3B<hours;hourE3B++){
        var l=run.Ledger[hourE3B];var v=run.Ventilation[hourE3B];int y=YearHour(hourE3B);
        if(l.HourIndex!=hourE3B||l.Initialization!=(hourE3B<initialization)||v.PreparedStep!=hourE3B||v.YearHour!=y)throw new Exception("Seasonal replay and evidence chronology mismatch at "+hourE3B);
        if(l.Initialization)replay++;
        if(v.SupplyByAhu.Values.Any(x=>x.ExecutedRecoveryControl==G.HeatRecoveryControl.Bypassed)){automaticFrostBypassHours++;if(v.SupplyByAhu.Values.Any(x=>x.ExecutedRecoveryControl==G.HeatRecoveryControl.Bypassed&&(x.RecoverySensibleKwh!=0||x.RecoveryMoistureKg!=0)))throw new Exception("Automatic frost bypass transfers heat or moisture");}
        if(Bypass(y)){bypassedHours++;if(v.SupplyByAhu.Values.Any(x=>x.RecoverySensibleKwh!=0||x.RecoveryMoistureKg!=0))throw new Exception("Bypass transfers recovery energy or moisture");}
        if(hourE3B<initialization)continue;
        int r=Regime(y);double hq=l.ZoneTerminalKwh.Values.Where(x=>x>0).Sum(),cq=l.ZoneTerminalKwh.Values.Where(x=>x<0).Sum(x=>-x);regimeStats[r,0]++;regimeStats[r,1]+=hq;regimeStats[r,2]+=cq;regimeStats[r,3]+=v.CoilHeatingKwh;regimeStats[r,4]+=v.CoilCoolingKwh;regimeStats[r,5]+=v.ThermalByAhu.Values.Sum(x=>x.HumidifierWaterKg);regimeStats[r,6]+=v.ThermalByAhu.Values.Sum(x=>x.CoolingCondensateKg);regimeStats[r,7]+=l.FinalCarrierKwh;reportingHeat+=hq;reportingCooling+=cq;reportingCarrier+=l.FinalCarrierKwh;
      }
      if(replay!=initialization||regimeStats[0,1]<=0||regimeStats[1,4]<=0||regimeStats[2,6]<=0||reportingCooling<=0)throw new Exception("Seasonal reporting coverage mismatch");
    }
    // E4E3C qualification-only independent receipt audit; opt-in to avoid re-reading
    // a complete disk archive during unrelated performance measurements.
    object? transitionAudit=null;
    if(Environment.GetEnvironmentVariable("R7H6_E4E3C_AUDIT")=="1")
    {
        int drainEvents=0,lockouts=0;double maximumZoneResidual=0,maximumSupersaturation=double.NegativeInfinity,maximumRecoveryVaporResidual=0,maximumRecoveryEnthalpyResidual=0,maximumDrainResidual=0;
        for(int qh=0;qh<hours;qh++)
        {
            var v=run.Ventilation[qh];var t=run.Thermal.Hours[qh];
            maximumZoneResidual=Math.Max(maximumZoneResidual,v.MaximumHumidityResidualKg);
            foreach(var z in v.EndHumidityRatio)
                maximumSupersaturation=Math.Max(maximumSupersaturation,z.Value-J2.SaturationHumidityRatio(t.AirTemperatureCelsius[z.Key],101325));
            foreach(var b in v.MoistAirByAhu.Values)
            {
                var recoveryDrain=b.ExhaustRecoveryDrain;if(recoveryDrain is null)continue;drainEvents++;
                maximumRecoveryVaporResidual=Math.Max(maximumRecoveryVaporResidual,Math.Abs(b.OutdoorDryKg*b.OutdoorX+b.ReturnDryKg*b.ReturnX+b.AddedWaterKg-b.SupplyDryKg*b.SupplyX-b.ExhaustDryKg*b.ExhaustX-b.CondensateKg-recoveryDrain.CondensateKg));
                maximumRecoveryEnthalpyResidual=Math.Max(maximumRecoveryEnthalpyResidual,Math.Abs(b.OutdoorKwh+b.ReturnKwh+b.HeatingKwh-b.CoolingKwh+b.FeedWaterKwh+b.SteamElectricKwh+b.SupplyFanHeatKwh-b.SupplyKwh-b.ExhaustKwh-b.CondensateKwh-recoveryDrain.EnthalpyKwh));
                maximumDrainResidual=Math.Max(maximumDrainResidual,Math.Abs(recoveryDrain.EnthalpyKwh-recoveryDrain.CondensateKg*G.LiquidEnthalpy(recoveryDrain.DrainCelsius)));
                if(recoveryDrain.CondensateKg<=0||recoveryDrain.DrainCelsius<0||recoveryDrain.DrainCelsius!=b.ExhaustC||Math.Abs(b.ExhaustX-J2.SaturationHumidityRatio(b.ExhaustC,101325))>1e-12)throw new Exception("Invalid recovery condensate receipt");
            }
            foreach(var step in run.Hours[qh].Steps)
                if(step.Sequential is {} seq)
                    foreach(var control in seq.CoolingControls.Where(c=>c.UnsafeTrialCoolingLockedOut))
                    {
                        lockouts++;
                        if(seq.CoolingCircuits.Single(c=>c.Id==control.Id).Terminals.Any(t=>t.DeliveredKwh!=0||t.OnHours!=0||t.HeaderVolumeM3!=0))throw new Exception("Unsafe cooling lockout delivered physical service");
                    }
        }
        if(maximumZoneResidual>1e-8||maximumSupersaturation>1e-8||maximumRecoveryVaporResidual>1e-7||maximumRecoveryEnthalpyResidual>1e-7||maximumDrainResidual>1e-10)throw new Exception("Transition receipt audit failed");
        transitionAudit=new{DrainEvents=drainEvents,AcceptedCoolingLockouts=lockouts,MaximumZoneHumidityResidualKg=maximumZoneResidual,MaximumZoneHumidityAboveSaturationKgKg=maximumSupersaturation,MaximumRecoveryVaporResidualKg=maximumRecoveryVaporResidual,MaximumRecoveryEnthalpyResidualKwh=maximumRecoveryEnthalpyResidual,MaximumDrainEnthalpyResidualKwh=maximumDrainResidual};
        Console.WriteLine("E4E3C independent transition receipt audit PASS");
    }
    var preheatTotal=run.Ventilation.Sum(v=>v.MoistAirByAhu.Values.Sum(b=>b.HumidifierPreheatElectricKwh));
    var maxFullEnthalpy=run.Ventilation.Max(v=>v.MoistAirByAhu.Values.Max(b=>Math.Abs(b.OutdoorKwh+b.ReturnKwh+b.HeatingKwh-b.CoolingKwh+b.FeedWaterKwh+b.SteamElectricKwh+b.SupplyFanHeatKwh+b.HumidifierPreheatElectricKwh+(b.Frost?.DefrostElectricKwh??0)-b.SupplyKwh-b.ExhaustKwh-b.CondensateKwh-(b.ExhaustRecoveryDrain?.EnthalpyKwh??0)-(b.Frost is {} fr?fr.After.EnthalpyKwh-fr.Before.EnthalpyKwh:0))));
    var preheatCarrier=run.Ledger.Sum(l=>l.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.Carrier&&p.To.EndsWith("/cold-steam-preheat",StringComparison.Ordinal)).Sum(p=>p.SignedKwh));
    if(Math.Abs(preheatCarrier-preheatTotal)>1e-8||maxFullEnthalpy>1e-7||coldPreheat&&subzeroFrost&&!iceProbe&&preheatTotal<=0)throw new Exception("Cold preheat conservation/coverage failure");
    if(surfaceProbe){var a=run.Ventilation[0].SurfacePhaseChangeByZone!["Z1"];var b=run.Ventilation[1].SurfacePhaseChangeByZone!["Z1"];if(a.SignedWaterToVaporKg!=-.01||b.SignedWaterToVaporKg!=.01||a.LiquidFilmKgAfter!=.01||b.LiquidFilmKgAfter!=0||Math.Abs(a.HeatToZoneKwh-.0068)>1e-12||Math.Abs(b.HeatToZoneKwh+.0068)>1e-12)throw new Exception("Surface phase-change receipt mismatch");}
    var regimes=Enumerable.Range(0,3).Select(r=>new{Regime=r,Hours=(int)regimeStats[r,0],Heating=regimeStats[r,1],Cooling=regimeStats[r,2],CoilHeating=regimeStats[r,3],CoilCooling=regimeStats[r,4],Water=regimeStats[r,5],Condensate=regimeStats[r,6],Carrier=regimeStats[r,7]}).ToArray();
    object? predictiveAudit=null;
    object? bulkAuditD8=null;
    if(bulkProbe)
    {
        var priorBulk=new Dictionary<string,BI.ZoneLatentSurfaceCoupling.BulkInventory>();
        double condensed=0,evaporated=0,peakBulk=0,massErr=0,energyErr=0,satExcess=0,complementarity=0,thermalRelation=0,totalSourceErr=0;int wetHours=0;
        for(int bulkHour=0;bulkHour<hours;bulkHour++)
        {
            var v=run.Ventilation[bulkHour];var t=run.Thermal.Hours[bulkHour];
            foreach(var (zid,z) in v.SurfacePhaseChangeByZone!)
            {
                if(z.BulkAir is not {} b)continue;
                if(b.Before!=priorBulk.GetValueOrDefault(zid,new(0,0)))throw new Exception("Bulk chronology");
                double air=t.AirTemperatureCelsius[zid],sat=J2.SaturationHumidityRatio(air,101325),x=v.EndHumidityRatio[zid];
                massErr=Math.Max(massErr,Math.Abs(b.Before.LiquidKg-b.SignedWaterToVaporKg-b.After.LiquidKg));
                energyErr=Math.Max(energyErr,Math.Abs(b.Before.EnthalpyKwh-b.After.EnthalpyKwh-b.SignedWaterToVaporKg*b.VaporEnthalpyKwhKg-b.HeatToZoneKwh));
                thermalRelation=Math.Max(thermalRelation,Math.Abs(b.After.LiquidKg*4.186*air/3600-b.After.EnthalpyKwh));
                satExcess=Math.Max(satExcess,x-sat);if(b.After.LiquidKg>1e-8){wetHours++;complementarity=Math.Max(complementarity,Math.Abs(x-sat));}
                totalSourceErr=Math.Max(totalSourceErr,Math.Abs(z.SignedWaterToVaporKg-b.SignedWaterToVaporKg-(z.LocalSurfaces??[]).Sum(l=>l.SignedWaterToVaporKg)));
                condensed+=Math.Max(0,-b.SignedWaterToVaporKg);evaporated+=Math.Max(0,b.SignedWaterToVaporKg);peakBulk=Math.Max(peakBulk,b.After.LiquidKg);priorBulk[zid]=b.After;
            }
        }
        bulkAuditD8=new{CondensedKg=condensed,EvaporatedKg=evaporated,PeakLiquidKg=peakBulk,FinalLiquidKg=priorBulk.Values.Sum(b=>b.LiquidKg),WetZoneHours=wetHours,MassResidualKg=massErr,EnergyResidualKwh=energyErr,MaximumSaturationExcess=satExcess,ComplementarityRatioError=complementarity,InventoryEnthalpyErrorKwh=thermalRelation,TotalVaporSourceErrorKg=totalSourceErr};
        Console.WriteLine("BULK AIR AUDIT "+System.Text.Json.JsonSerializer.Serialize(bulkAuditD8));
        if(massErr>1e-12||energyErr>1e-12||satExcess>1e-8||complementarity>1e-8||thermalRelation>1e-8||totalSourceErr>1e-12)throw new Exception("Bulk water/energy/saturation audit failed");
    }
    if(predictiveProbe)
    {
        var film=Enumerable.Range(0,surfaceZones).SelectMany(j=>new[]{(Id(j)+"/WIN-"+j,0d),(Id(j)+"/EXT-"+Id(j),.01)}).ToDictionary(x=>x.Item1,x=>x.Item2);double condensation=0,evaporation=0,maxFilmError=0,maxLawError=0,maxHeatError=0,maxHumidityResidual=0;
        var mixedBefore=new Dictionary<string,BI.ZoneLatentSurfaceCoupling.SurfaceInventory>();int subzeroHours=0,iceHours=0;double maxIce=0,maxPhaseError=0,maxEnthalpyError=0;
        for(int d2h=0;d2h<hours;d2h++)
        {
            var r=run.Ventilation[d2h];var t=run.Thermal.Hours[d2h];
            maxHumidityResidual=Math.Max(maxHumidityResidual,r.MaximumHumidityResidualKg);
            foreach(var (zid,z) in r.SurfacePhaseChangeByZone!)
            foreach(var local in z.LocalSurfaces??Array.Empty<BI.ZoneLatentSurfaceCoupling.LocalImpact>())
            {
                var ratio=r.EndHumidityRatio[zid];var pv=101325*ratio/(.62198+ratio);
                double tc=t.InsideSurfaceTemperatureCelsius[local.SurfaceId],area=local.SurfaceId.Contains("WIN")?4:20;
                if(local.MixedPhase is {} m5)
                {
                    var old5=mixedBefore.GetValueOrDefault(local.SurfaceId,new BI.ZoneLatentSurfaceCoupling.SurfaceInventory(film[local.SurfaceId],0,0));
                    if(old5!=m5.Before)throw new Exception("mixed prior inventory mismatch");
                    double fraction5=Math.Max(0,Math.Min(1,-tc/m5.FreezingIntervalK));
                    double satWater5=611.21*Math.Exp((18.678-tc/234.5)*tc/(257.14+tc));
                    double satIce5=611.21*Math.Exp((23.036-tc/333.7)*tc/(279.82+tc));
                    double sat5=(1-fraction5)*satWater5+fraction5*satIce5;
                    var expected5=Math.Min(old5.LiquidKg+old5.IceKg,2e-5*area*(sat5-pv));
                    double total5=old5.LiquidKg+old5.IceKg-local.SignedWaterToVaporKg,ice5=total5*fraction5,liquid5=total5-ice5;
                    var final5=new BI.ZoneLatentSurfaceCoupling.SurfaceInventory(liquid5,ice5,(liquid5*4.186*tc+ice5*(2.10*tc-333.55))/3600);
                    maxLawError=Math.Max(maxLawError,Math.Abs(expected5-local.SignedWaterToVaporKg));
                    maxFilmError=Math.Max(maxFilmError,Math.Abs(old5.LiquidKg+old5.IceKg-local.SignedWaterToVaporKg-m5.After.LiquidKg-m5.After.IceKg));
                    maxHeatError=Math.Max(maxHeatError,Math.Abs(local.HeatToSurfaceWatts-1000*(old5.EnthalpyKwh-m5.After.EnthalpyKwh-local.SignedWaterToVaporKg*m5.VaporEnthalpyKwhKg)));
                    maxPhaseError=Math.Max(maxPhaseError,Math.Abs(final5.IceKg-m5.After.IceKg));maxEnthalpyError=Math.Max(maxEnthalpyError,Math.Abs(final5.EnthalpyKwh-m5.After.EnthalpyKwh));
                    mixedBefore[local.SurfaceId]=m5.After;maxIce=Math.Max(maxIce,m5.After.IceKg);if(tc<0)subzeroHours++;if(m5.After.IceKg>0)iceHours++;
                }
                else {
                    double sat=J2.SaturationHumidityRatio(tc,101325);
                    double expected=Math.Min(film[local.SurfaceId],2e-5*area*(101325*sat/(.62198+sat)-pv));
                    maxLawError=Math.Max(maxLawError,Math.Abs(expected-local.SignedWaterToVaporKg));
                    maxFilmError=Math.Max(maxFilmError,Math.Abs(film[local.SurfaceId]-local.SignedWaterToVaporKg-local.LiquidFilmKgAfter));
                    maxHeatError=Math.Max(maxHeatError,Math.Abs(local.HeatToSurfaceWatts+.68*1000*local.SignedWaterToVaporKg));
                }
                film[local.SurfaceId]=local.LiquidFilmKgAfter;condensation+=Math.Max(0,-local.SignedWaterToVaporKg);evaporation+=Math.Max(0,local.SignedWaterToVaporKg);
            }
        }
        predictiveAudit=new{CondensationKg=condensation,EvaporationKg=evaporation,FinalFilmKg=film,MaxFilmErrorKg=maxFilmError,MaxLawErrorKg=maxLawError,MaxHeatErrorW=maxHeatError,MaxHumidityResidualKg=maxHumidityResidual,MixedPhase=mixedProbe,SubzeroSurfaceHours=subzeroHours,IceSurfaceHours=iceHours,MaxIceKg=maxIce,MaxPhaseErrorKg=maxPhaseError,MaxInventoryEnthalpyErrorKwh=maxEnthalpyError,FinalMixedInventory=mixedBefore};
        Console.WriteLine("PREDICTIVE AUDIT "+System.Text.Json.JsonSerializer.Serialize(predictiveAudit));
        if(condensation<=0||evaporation<=0||maxFilmError>1e-12||maxLawError>2e-8||maxHeatError>1e-9||maxHumidityResidual>1e-8||(mixedProbe&&(subzeroHours==0||maxPhaseError>2e-8||maxEnthalpyError>2e-8)))throw new Exception("Predictive surface coverage or closure failed");
    }
    object? frostAudit=null;
    if(iceProbe){
        var frostPrior=new Dictionary<string,BI.E4E3D3RecoveryFrost.Inventory>();double deposited=0,melted=0,defrostEnergy=0,maxMass=0,maxEnergy=0,maxAhuVapor=0,maxAhuEnergy=0,maxIceSat=0,minEta=1;int frostEvents=0,defrostEvents=0,degradedEvents=0,partialEvents=0;
        foreach(var v in run.Ventilation)foreach(var (id,b) in v.MoistAirByAhu){var f=b.Frost??throw new Exception("Missing frost receipt");var old=frostPrior.GetValueOrDefault(id,BI.E4E3D3RecoveryFrost.Empty);if(old!=f.Before)throw new Exception("Frost chronology mismatch");frostPrior[id]=f.After;
            maxMass=Math.Max(maxMass,Math.Abs(f.Before.Kg+f.DepositedKg-f.MeltwaterKg-f.After.Kg));maxEnergy=Math.Max(maxEnergy,Math.Abs(f.Before.EnthalpyKwh+f.DepositedEnthalpyKwh+f.DefrostElectricKwh-f.After.EnthalpyKwh));
            maxAhuVapor=Math.Max(maxAhuVapor,Math.Abs(b.OutdoorDryKg*b.OutdoorX+b.ReturnDryKg*b.ReturnX+b.AddedWaterKg-b.SupplyDryKg*b.SupplyX-b.ExhaustDryKg*b.ExhaustX-b.CondensateKg-(b.ExhaustRecoveryDrain?.CondensateKg??0)-f.MeltwaterKg-f.After.Kg+f.Before.Kg));
            maxAhuEnergy=Math.Max(maxAhuEnergy,Math.Abs(b.OutdoorKwh+b.ReturnKwh+b.HeatingKwh-b.CoolingKwh+b.FeedWaterKwh+b.SteamElectricKwh+b.SupplyFanHeatKwh+b.HumidifierPreheatElectricKwh+f.DefrostElectricKwh-b.SupplyKwh-b.ExhaustKwh-b.CondensateKwh-(b.ExhaustRecoveryDrain?.EnthalpyKwh??0)-f.After.EnthalpyKwh+f.Before.EnthalpyKwh));
            if(f.DepositedKg>0){frostEvents++;if(b.ExhaustC<0)maxIceSat=Math.Max(maxIceSat,Math.Abs(b.ExhaustX-BI.E4E3D3RecoveryFrost.SaturationOverIce(b.ExhaustC,101325)));}
            if(f.Defrost){defrostEvents++;if(f.After.Kg>0)partialEvents++;if(!f.Bypassed||f.DepositedKg!=0||f.DefrostElectricKwh>.01+1e-12)throw new Exception("Defrost mode/capacity invalid");}
            if(!f.Bypassed&&f.Before.Kg>0){degradedEvents++;minEta=Math.Min(minEta,f.EffectiveEfficiency);if(Math.Abs(f.EffectiveEfficiency-.98/(1+.4*f.Before.Kg))>1e-12)throw new Exception("Frost degradation mismatch");}
            deposited+=f.DepositedKg;melted+=f.MeltwaterKg;defrostEnergy+=f.DefrostElectricKwh;
        }
        var carrier=run.Ledger.Sum(l=>l.Postings.Where(p=>p.Type==IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnergyLedger.Kind.Carrier&&p.To.EndsWith("/recovery-defrost",StringComparison.Ordinal)).Sum(p=>p.SignedKwh));var finalIce=frostPrior.Values.Sum(x=>x.Kg);
        frostAudit=new{DepositedKg=deposited,MeltwaterKg=melted,FinalIceKg=finalIce,DefrostElectricKwh=defrostEnergy,DefrostCarrierKwh=carrier,FrostEvents=frostEvents,DefrostEvents=defrostEvents,PartialEvents=partialEvents,DegradedEvents=degradedEvents,MinimumDegradedEfficiency=minEta,MaxIceMassResidualKg=maxMass,MaxIceEnergyResidualKwh=maxEnergy,MaxAhuVaporResidualKg=maxAhuVapor,MaxAhuEnergyResidualKwh=maxAhuEnergy,MaxIceSaturationError=maxIceSat};Console.WriteLine("FROST AUDIT "+System.Text.Json.JsonSerializer.Serialize(frostAudit));
        if(frostEvents==0||defrostEvents==0||degradedEvents==0||Math.Abs(deposited-melted-finalIce)>1e-8||Math.Abs(carrier-defrostEnergy)>1e-8||maxMass>1e-10||maxEnergy>1e-10||maxAhuVapor>1e-7||maxAhuEnergy>1e-7||maxIceSat>1e-12)throw new Exception("Frost coverage/closure failed");
    }
    // Reporting-hour service adequacy, one sequential pass over indexed thermal history.
    var serviceD6=Enumerable.Range(0,count).Select(_=>new double[12]).ToArray();
    for(int stepD6=initialization;stepD6<hours;stepD6++){
        var t=run.Thermal.Hours[stepD6];
        for(int j=0;j<count;j++){
            var z=Id(j);var metricD6=serviceD6[j];double q=t.RequestedPhysicalHvacWatts![z]/1000,del=t.DeliveredHvacWatts[z]/1000;
            metricD6[0]+=Math.Max(0,q);metricD6[1]+=Math.Max(0,-q);metricD6[2]+=Math.Max(0,del);metricD6[3]+=Math.Max(0,-del);
            metricD6[4]+=Math.Max(0,Math.Max(0,q)-Math.Max(0,del));metricD6[5]+=Math.Max(0,Math.Max(0,-q)-Math.Max(0,-del));
            double uh=t.UnmetHeatingSetpointKelvin[z],uc=t.UnmetCoolingSetpointKelvin[z];
            if(uh>.01){metricD6[6]++;metricD6[8]+=uh;}if(uc>.01){metricD6[7]++;metricD6[9]+=uc;}
            if(stepD6==initialization){metricD6[10]=t.OperativeTemperatureCelsius[z];metricD6[11]=metricD6[10];}else{metricD6[10]=Math.Min(metricD6[10],t.OperativeTemperatureCelsius[z]);metricD6[11]=Math.Max(metricD6[11],t.OperativeTemperatureCelsius[z]);}
        }
    }
    var adequacyD6=serviceD6.Select((metricD6,j)=>new{Zone=Id(j),RequestedHeatingKwh=metricD6[0],RequestedCoolingKwh=metricD6[1],DeliveredHeatingKwh=metricD6[2],DeliveredCoolingKwh=metricD6[3],UnservedHeatingKwh=metricD6[4],UnservedCoolingKwh=metricD6[5],HeatingUnmetHours=metricD6[6],CoolingUnmetHours=metricD6[7],HeatingDegreeHours=metricD6[8],CoolingDegreeHours=metricD6[9],MinOperativeC=metricD6[10],MaxOperativeC=metricD6[11]}).ToArray();
    File.WriteAllText(eout,System.Text.Json.JsonSerializer.Serialize(new{Status="PASS",BulkAirAudit=bulkAuditD8,PhaseWidthK=phaseWidth,SurfaceZones=surfaceZones,Prolonged=prolonged,MoistureHours=moistureHoursD7,CoupledIterations=run.Thermal.CoupledIterationsByHour,DiagnosticSettings=diagnosticSettingsD6,Adequacy=adequacyD6,FrostAudit=frostAudit,PredictiveAudit=predictiveAudit,ColdPreheat=coldPreheat,PreheatKwh=preheatTotal,PreheatCarrierKwh=preheatCarrier,MaximumFullAhuEnthalpyResidualKwh=maxFullEnthalpy,SurfaceProbe=surfaceProbe,TransitionAudit=transitionAudit,IsolatedFrost=isolateFrost,SubzeroFrost=subzeroFrost,DryShoulder=dryShoulder,AutumnBypass=autumnBypass,ReturnToWinter=returnToWinter,BypassHours=bypassedHours,AutomaticFrostBypassHours=automaticFrostBypassHours,ReplayHoursVerified=replay,ReportingHeating=reportingHeat,ReportingCooling=reportingCooling,ReportingCarrier=reportingCarrier,Regimes=regimes,Zones=count,Nodes=8*count+5*walls.Length,Walls=walls.Length,Ahus=units,Hours=hours,ReportingHours=reportingHours,InitializationHours=initialization,Seasonal=seasonal,Cooling=cooling,CoilCooling=coilCooling,Condensate=condensate,RecoveryCondensate=run.Ventilation.Sum(v=>v.MoistAirByAhu.Values.Sum(b=>b.ExhaustRecoveryDrain?.CondensateKg??0)),RecoveryCondensateKwh=run.Ventilation.Sum(v=>v.MoistAirByAhu.Values.Sum(b=>b.ExhaustRecoveryDrain?.EnthalpyKwh??0)),Terminals=eproj.Instances.Length,Seconds=watch.Elapsed.TotalSeconds,CpuSeconds=cpu,AllocatedBytes=allocated,PeakWorkingSetBytes=peak,ManagedAfterCollection=managed,DiskBytes=diskEvidence?.BytesOnDisk??0,Carrier=run.Ledger.Sum(l=>l.FinalCarrierKwh),Heating=heat,Coil=coil,Water=water,Charge=charge,Discharge=discharge,ThermalResidual=run.Thermal.MaxAbsoluteHourlyResidualJoules,LedgerResidual=run.Ledger.Max(l=>l.MaxNodeResidualKwh),ThermalSha256=Hash(run.Thermal),PlantSha256=Hash(run.Hours),LedgerSha256=Hash(run.Ledger),AhuSha256=Hash(run.Ventilation),WaterSha256=Hash(run.CoilWaterSide),Phases=eprofile?.Snapshot()}));
    if(Environment.GetEnvironmentVariable("R7H6_E4E2_CHECK")=="1")
    {
        if(hours<2)throw new Exception("E4E2 requires at least two hours");
        var first=run.Thermal.Hours[0];var secondReceiptE2=run.Thermal.Hours[1];var dict=first.AirTemperatureCelsius;
        if(!ReferenceEquals(dict.Keys,secondReceiptE2.AirTemperatureCelsius.Keys)||!ReferenceEquals(dict.Keys,first.DeliveredHvacWatts.Keys)||!ReferenceEquals(first.InsideSurfaceTemperatureCelsius.Keys,secondReceiptE2.InsideSurfaceTemperatureCelsius.Keys)||!ReferenceEquals(first.SharedWallNodeTemperatures.Keys,secondReceiptE2.SharedWallNodeTemperatures.Keys))throw new Exception("E4E2 layout reuse");
        if(dict is IDictionary<string,double>||dict.Keys is string[]||dict.Values is double[]||dict.Keys is ICollection<string> keys&&!keys.IsReadOnly)throw new Exception("E4E2 mutable packed receipt exposure");
        if(dict.Count!=count||!dict.ContainsKey(Id(0))||dict.ContainsKey("E4E2-unknown")||dict.TryGetValue("E4E2-unknown",out _)||dict.Keys.Count()!=dict.Count||dict.Values.Count()!=dict.Count)throw new Exception("E4E2 dictionary contract");
        try{_=dict["E4E2-unknown"];throw new Exception("E4E2 absent index accepted");}catch(KeyNotFoundException){}
        var endpointIdentity=new Dictionary<string,string>(StringComparer.Ordinal);int occurrences=0;
        foreach(var ledgerHourE2 in run.Ledger)foreach(var posting in ledgerHourE2.Postings)foreach(var endpoint in new[]{posting.From,posting.To})
        {
            if(endpointIdentity.TryGetValue(endpoint,out var canonicalEndpointE2)){if(!ReferenceEquals(endpoint,canonicalEndpointE2))throw new Exception("E4E2 duplicate endpoint identity");}
            else endpointIdentity.Add(endpoint,endpoint);
            occurrences++;
        }
        if(endpointIdentity.Count>=occurrences)throw new Exception("E4E2 no repeated endpoint identities tested");
        Console.WriteLine($"E4E2 PACKED CONTRACT PASS: zones={dict.Count}; endpoint occurrences={occurrences}; unique endpoints={endpointIdentity.Count}");
    }
    if(Environment.GetEnvironmentVariable("R7H6_E4E2C_CODEC_BENCH") is string codecOutput)
    {
        if(hours!=24)throw new InvalidOperationException("Codec benchmark requires 24 integrated hours");
        var benchRoot=Path.GetDirectoryName(Path.GetFullPath(codecOutput))!;
        var benchmarkRows=new List<object>();
        void Bench<T>(string name,T[] source,IVANCALC.Epb.Core.IAcceptedBinaryCodec<T> codec)
        {
            const int repeats=20;var expected=Enumerable.Range(0,repeats).SelectMany(_=>source).ToArray();string digest=Hash(expected);
            for(int trial=-1;trial<5;trial++)foreach(bool binary in (trial%2==0?new[]{true,false}:new[]{false,true}))
            {
                using var archive=new IVANCALC.Epb.Core.AcceptedEvidenceArchive(benchRoot,binary);archive.Begin();
                var buffer=new IVANCALC.Epb.Core.AcceptedReceiptBuffer<T>(archive,0,codec);
                var allocatedBefore=GC.GetTotalAllocatedBytes(true);var clock=System.Diagnostics.Stopwatch.StartNew();
                buffer.AddRange(expected);archive.Seal();clock.Stop();double writeMs=clock.Elapsed.TotalMilliseconds;
                clock.Restart();for(int i=0;i<buffer.Count;i++){var value=buffer[i];GC.KeepAlive(value);}clock.Stop();double readMs=clock.Elapsed.TotalMilliseconds;
                long bytes=archive.BytesOnDisk,allocated=GC.GetTotalAllocatedBytes(true)-allocatedBefore;
                if(Hash(buffer.AsReadOnly())!=digest)throw new InvalidOperationException("Codec digest mismatch: "+name);
                if(trial>=0)benchmarkRows.Add(new{Receipt=name,Binary=binary,Trial=trial,Records=expected.Length,WriteMs=writeMs,ReadMs=readMs,DiskBytes=bytes,AllocatedBytes=allocated,Sha256=digest});
            }
        }
        var thermalCodec=(IVANCALC.Epb.Core.IAcceptedBinaryCodec<Iso52016UnifiedMultizoneMatrix.HourResult>)Activator.CreateInstance(typeof(Iso52016UnifiedMultizoneMatrix).GetNestedType("ThermalReceiptCodec",System.Reflection.BindingFlags.NonPublic)!,true)!;
        var ledgerCodec=(IVANCALC.Epb.Core.IAcceptedBinaryCodec<Energy.Hour>)Activator.CreateInstance(typeof(Energy).GetNestedType("ReceiptCodec",System.Reflection.BindingFlags.NonPublic)!,true)!;
        Bench("Thermal",run.Thermal.Hours.ToArray(),thermalCodec);Bench("Ledger",run.Ledger.ToArray(),ledgerCodec);
        File.WriteAllText(codecOutput,System.Text.Json.JsonSerializer.Serialize(benchmarkRows));Console.WriteLine("E4E2C CODEC BENCH PASS");
    }
    GC.KeepAlive(run);Console.WriteLine("E4E1 INTEGRATED PASS");
}
// E1 opt-in annual native qualification. Each invocation executes exactly one isolated annual case.
if(Environment.GetEnvironmentVariable("R7H6_E1_CASE") is string e1Case){
    var outDir=Environment.GetEnvironmentVariable("R7H6_E1_OUTPUT")??throw new InvalidOperationException("R7H6_E1_OUTPUT required");Directory.CreateDirectory(outDir);
    var timer=System.Diagnostics.Stopwatch.StartNew();
    using var e4Profile=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Begin();
    try{
        var annualPlan=d4plan;var hyd=hp;var env=new Environmental.Passport([],[],[],[],"MODEL:E1");
        bool e2HotAhu=e1Case is "e2-wet-reheat" or "e2b-changeover" or "e2b-rh";bool e2ColdAhu=e1Case is "e2-shared-ahu" or "e2-steam" or "e2-evaporative" or "e2b-buffer-coil" or "e2b-dhw-coil";
        var caseBuilding=d4building;var caseConstruction=d4construction;
        var climate=D4Climate(d4src,8760,e1Case=="cooling",e1Case=="ahu"||e2ColdAhu||e2HotAhu);
        if(e1Case=="e4e3d4-phase")climate=climate with {Samples=climate.Samples.Select((w,h)=>w with {DryBulbTemperatureC=w.Timestamp.Month is >=5 and <=9?5:-5,MoistureMixingRatioKgKg=w.Timestamp.Month is >=5 and <=9?.005:.001}).ToArray()};
        if(e1Case=="e2-mixed")climate=climate with {Samples=climate.Samples.Select(w=>w with {DryBulbTemperatureC=18}).ToArray()};
        if(e2HotAhu)climate=climate with {Samples=climate.Samples.Select(w=>w with {DryBulbTemperatureC=30,MoistureMixingRatioKgKg=.014}).ToArray()};
        if(e1Case=="e2b-changeover")climate=climate with {Samples=climate.Samples.Select(w=>w with {MoistureMixingRatioKgKg=w.Timestamp.Month is >=5 and <=9?.014:.003}).ToArray()};
        if(e1Case=="e2b-envelope")climate=climate with {Samples=climate.Samples.Select(w=>w with {DryBulbTemperatureC=w.DryBulbTemperatureC+8,GlobalHorizontalIrradianceWm2=0,DiffuseHorizontalIrradianceWm2=0,DirectNormalIrradianceWm2=0}).ToArray()};
        if(e1Case=="e2-shortage")climate=climate with {Samples=climate.Samples.Select(w=>w with {DryBulbTemperatureC=w.DryBulbTemperatureC-15}).ToArray()};
        var weather=climate.Samples.Skip(8760-744).Concat(climate.Samples).ToArray();
        IReadOnlyList<Hydro.Hour>? hours=null;
        var supplement=new Native.Sources("MODEL:E1",SharedWalls:d4owners);
        void AhuSources(double t,double x,double initial){
            _=VentFactory(t,x,initial,exactChain:true);
            supplement=supplement with {AhuDemands=d3cVentModel!.NativeEn16798Part51AirNetworkDemandsByAhuId,AhuHours=d3cVentModel.NativeEn16798Part51AirNetworkHourSourcesByAhuId,InitialHumidity=d3cVentModel.NativeEn16798Part51InitialHumidityKgKgByZoneId,ExteriorAirflow=d3cVentModel.NativeEn16798Part7PhysicalAirflowByZoneId.ToDictionary(p=>p.Key,p=>(IReadOnlyList<V.Input>)p.Value.Skip(8760-744).Concat(p.Value).Select((x,h)=>x with {Hour=h}).ToArray())};
            annualPlan=d3cAhuPlan with {IndoorConditionsByZoneId=d4uses,Systems=d3cFrozen};
        }
        switch(e1Case){
            case "e2b-changeover":
            case "e2b-rh":
                AhuSources(30,.014,.010);
                supplement=supplement with {AhuHours=supplement.AhuHours!.ToDictionary(p=>p.Key,p=>(IReadOnlyList<J2.HourSource>)p.Value.Select((v,h)=>v with {OutdoorAmbientX=climate.Samples[h].MoistureMixingRatioKgKg!.Value,OutdoorPreconditionedX=climate.Samples[h].MoistureMixingRatioKgKg!.Value}).ToArray())};
                annualPlan=annualPlan with {EquipmentAdmissionSnapshot=reheatSnap,IndoorConditionsByZoneId=d4uses.ToDictionary(p=>p.Key,p=>p.Value with {HeatingSetpointCelsius=24,HeatingSetpointIsOverride=true}),ZoneHvacLimits=annualPlan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false,CoolingInstalled=false})};
                hyd=hp with {Circuits=[new("AH-C",7,25,false,true,"AHU cooling water limits"),new("AH-H",25,75,false,false,"AHU reheat water limits")],Terminals=[]};
                env=env with {Coils=[exactWet with {TargetSupplyCelsius=e1Case=="e2b-rh"?40:exactWet.TargetSupplyCelsius,Wet=exactWet.Wet! with {AutomaticDryWet=true,TargetHumidityRatio=e1Case=="e2b-rh"?.014:exactWet.Wet!.TargetHumidityRatio,ZoneControl=e1Case=="e2b-rh"?new("Z1",.4,1):null}},reheatControl]};
                if(e1Case=="e2b-rh"){
                    annualPlan=annualPlan with {Rows=annualPlan.Rows.Select(r=>r with {UseProfileId="OFFICE"}).ToArray(),IndoorConditionsByZoneId=annualPlan.IndoorConditionsByZoneId.ToDictionary(p=>p.Key,p=>p.Value with {OperatingProfile=p.Value.OperatingProfile! with {HumanPhysiology=d3cProfile.HumanPhysiology}})};
                    env=env with {Comfort=annualPlan.Rows.Select(r=>new Environmental.ComfortZone(r.ZoneId,weather.Select(w=>true).ToArray(),weather.Select(w=>.1).ToArray(),"MODEL:E2B native humidity assessment")).ToArray()};
                }break;
            case "e2b-buffer-coil":
                AhuSources(5,.003,.006);
                var constrainedBufferGen=bufferCoilGen with {HeatingPerformance=bufferCoilGen.HeatingPerformance! with {ConstantCapacityKw=.8}};
                var constrainedBufferSnap=EquipmentAdmission.Inspect(bufferGraph,authoredProjection,[new("P",Plant(GeneratorArrangement.Independent,constrainedBufferGen))],new([cTank with {ChargeControl=StorageChargeControl.ExternalRequest}],"Test"),[],[],"accepted");
                annualPlan=annualPlan with {EquipmentAdmissionSnapshot=constrainedBufferSnap,IndoorConditionsByZoneId=d4uses.ToDictionary(p=>p.Key,p=>p.Value with {HeatingSetpointCelsius=22,HeatingSetpointIsOverride=true})};
                hyd=ht with {Circuits=ht.Circuits.Append(new("AH-H",25,75,false,false,"AHU water limits")).ToArray()};
                hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[.25,.25,.25,.25],ExternalChargeKw:new Dictionary<string,double>{{"ST",2}})).ToArray();env=env with {Coils=[bufferCoil with {TargetSupplyCelsius=18,MaximumKw=.2}]};break;
            case "e2b-dhw-coil":
                AhuSources(5,.003,.006);annualPlan=annualPlan with {EquipmentAdmissionSnapshot=compatibleSnap,ZoneHvacLimits=annualPlan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false,CoolingInstalled=false})};
                hyd=hDhwPassport with {Circuits=[new("AH-H",25,75,false,false,"AHU water limits")]};hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[.5,.5],ExternalChargeKw:new Dictionary<string,double>{{"D1",w.Timestamp.Hour==7?2:0}})).ToArray();env=env with {Coils=[physicalCoil with {OutletCelsius=65,MaximumKw=3}]};break;
            case "e2b-envelope":
                caseBuilding=D4Building();var host=caseBuilding.Boundaries.Single(b=>b.BoundaryId=="EXT-A");host.OpeningAreaM2=4;host.NetOpaqueAreaM2=16;host.OpeningIds=["O1"];host.SurfaceElementIds=["SE-EXT-A","SE-WIN-O1"];
                caseBuilding.SurfaceElements.Single(e=>e.SurfaceElementId=="SE-EXT-A").AreaM2=16;
                caseBuilding.Openings=[new OpeningRecord{OpeningId="O1",SourceOpeningId="O1",SourceAreaM2=4,BuildingId="B",StoreyId="S",ZoneId="Z1",HostBoundaryId="EXT-A",SurfaceElementId="SE-WIN-O1",GeometryRevision="OG",AreaM2=4,WidthM=2,HeightM=2,TiltDegrees=90,AzimuthDegrees=180,Representation=OpeningRepresentationKind.PlanarExact2D}];
                caseBuilding.SurfaceElements=caseBuilding.SurfaceElements.Append(new SurfaceElementRecord{SurfaceElementId="SE-WIN-O1",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="OG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.Window,Condition=BoundaryConditionKind.Outdoors,AreaM2=4,TiltDegrees=90,AzimuthDegrees=180}).ToArray();
                var fperf=new EpbFenestrationThermalPerformance("FIX",EpbFenestrationProductKind.Window,1.4,null,null,1.1,1.3,.04,null,EpbThermalTransmittanceSourceKind.ProjectOverride,d4src,Array.Empty<EpbFenestrationComponentValue>(),Array.Empty<string>());
                caseConstruction=BI.ConstructionAssignmentMaterializer.Create(caseBuilding,d4construction.OpaqueConstructions.Values,new BI.EawAssignedWindowConstruction(BI.EawConstructionRole.Window,"WIN",fperf,.6,.6,1,"Outdoors",d4src));
                var ecGraph=new MultiEmitterAuthoring.Graph(authoredGraph.Circuits.Concat(authoredCoolGraph.Circuits).ToArray(),authoredGraph.Terminals.Concat(authoredCoolGraph.Terminals).ToArray());
                var ecSnap=EquipmentAdmission.Inspect(ecGraph,MultiEmitterAuthoring.Resolve(ecGraph,[new("Z1","Heating","S1"),new("Z1","Cooling","S2")]),[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1"))),new("PC",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=["C1"]}))],null,[],[],"accepted");
                annualPlan=d3cPlan with {EquipmentAdmissionSnapshot=ecSnap,IndoorConditionsByZoneId=d3cUses.ToDictionary(p=>p.Key,p=>p.Value with {OperatingProfile=d3cProfile with {LightingRuntimeControl=lightControl with {DeskIlluminanceModel=lightControl.DeskIlluminanceModel! with {TransparentElementId="WIN:O1"}}}}),ZoneHvacLimits=d3cPlan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {CoolingInstalled=p.Key=="Z1"})};
                hyd=hp with {Circuits=hp.Circuits.Concat(hcool.Circuits).ToArray(),Terminals=hp.Terminals.Concat(hcool.Terminals).ToArray()};hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[1d],DewPoints:new Dictionary<string,double>{{"Z1",5}})).ToArray();
                var ecb=envBindings.Select(b=>b with {ElementId="WIN:O1"}).ToArray();var ecd=d3cAdaptive with {ElementId="WIN:O1",SimplifiedStateCatalog=new(ecb)};
                env=new Environmental.Passport(annualPlan.Rows.Select(r=>new Environmental.ComfortZone(r.ZoneId,weather.Select(w=>w.Timestamp.Month is >=5 and <=9).ToArray(),weather.Select(w=>.1).ToArray(),"MODEL:E2B clothing/velocity",weather.Select(w=>800d).ToArray(),"MODEL:E2B vapor")).ToArray(),[],[new(ecd,weather.Select(w=>envSignals[w.Timestamp.Month is >=5 and <=9?1:0]).ToArray(),"MODEL:E2B prescribed HC signals")],["L1"],"MODEL:E2B");
                supplement=supplement with {Lighting=new(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",weather.Select(w=>LightInput(0) with {IntervalStartUtc=w.Timestamp}).ToArray()}},"MODEL:E2B light")};break;
            case "e2-shortage":
                var shortUnit=Unit("A","H1") with {HeatingPerformance=Unit("A").HeatingPerformance! with {ConstantCapacityKw=.15}};
                var shortSnap=EquipmentAdmission.Inspect(authoredGraph,MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S1")]),[new("P1",Plant(GeneratorArrangement.Independent,shortUnit))],null,[],[],"accepted");
                annualPlan=d3SharedPlan with {EquipmentAdmissionSnapshot=shortSnap,IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};break;
            case "e2-bivalent":
                var bivAnnual=EquipmentAdmission.Inspect(authoredGraph,MultiEmitterAuthoring.Resolve(authoredGraph,[new("Z1","Heating","S1"),new("Z2","Heating","S1")]),[new("P1",bivalent with {Generators=[Unit("A","H1"),Unit("B","H1")],BivalenceOutdoorCelsius=5})],null,[],[],"accepted");
                annualPlan=d3SharedPlan with {EquipmentAdmissionSnapshot=bivAnnual,IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};break;
            case "e2-mixed":
                var mixGraph=new MultiEmitterAuthoring.Graph(authoredGraph.Circuits.Concat(authoredCoolGraph.Circuits).ToArray(),authoredGraph.Terminals.Concat(authoredCoolGraph.Terminals).ToArray());
                var mixSnap=EquipmentAdmission.Inspect(mixGraph,MultiEmitterAuthoring.Resolve(mixGraph,[new("Z1","Heating","S1"),new("Z2","Cooling","S2")]),[new("P1",Plant(GeneratorArrangement.Independent,Unit("A","H1"))),new("PC",Plant(GeneratorArrangement.Independent,coolUnit with {CoolingCircuitIds=["C1"]}))],null,[],[],"accepted");
                annualPlan=d4plan with {EquipmentAdmissionSnapshot=mixSnap,IndoorConditionsByZoneId=d4uses.ToDictionary(p=>p.Key,p=>p.Key=="Z1"?p.Value with {HeatingSetpointCelsius=26,HeatingSetpointIsOverride=true,CoolingSetpointCelsius=30,CoolingSetpointIsOverride=true,OperatingProfile=p.Value.OperatingProfile! with {AppliancesGainWm2=0,OccupantsDryGainWm2=0,OccupantsTotalGainWm2=0,Provenance=d4src},OperatingProfileSource="MODEL:E2 low gain zone"}:p.Value with {HeatingSetpointCelsius=26,HeatingSetpointIsOverride=true,CoolingSetpointCelsius=26,CoolingSetpointIsOverride=true,OperatingProfile=p.Value.OperatingProfile! with {AppliancesGainWm2=30,Provenance=d4src},OperatingProfileSource="MODEL:E2 asymmetric appliance gain"}),ZoneHvacLimits=d4plan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=p.Key=="Z1",CoolingInstalled=p.Key=="Z2"})};
                hyd=hp with {Circuits=hp.Circuits.Concat(hcool.Circuits).ToArray(),Terminals=hp.Terminals.Concat(hcool.Terminals).ToArray()};hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[1d],DewPoints:new Dictionary<string,double>{{"Z2",14}})).ToArray();break;
            case "e2-shared-ahu":
                AhuSources(5,.003,.006);annualPlan=annualPlan with {EquipmentAdmissionSnapshot=coilSnap};
                hyd=hp with {Circuits=hp.Circuits.Append(new("AH-H",25,75,false,false,"AHU water limits")).ToArray()};env=env with {Coils=[physicalCoil]};break;
            case "e2-wet-reheat":
                AhuSources(30,.014,.010);annualPlan=annualPlan with {EquipmentAdmissionSnapshot=reheatSnap,IndoorConditionsByZoneId=d4uses.ToDictionary(p=>p.Key,p=>p.Value with {HeatingSetpointCelsius=24,HeatingSetpointIsOverride=true}),ZoneHvacLimits=annualPlan.ZoneHvacLimits.ToDictionary(p=>p.Key,p=>p.Value with {HeatingInstalled=false,CoolingInstalled=false})};
                hyd=hp with {Circuits=[new("AH-C",7,25,false,true,"AHU cooling water limits"),new("AH-H",25,75,false,false,"AHU reheat water limits")],Terminals=[]};env=env with {Coils=[exactWet,reheatControl]};break;
            case "e4e3d4-phase":
                AhuSources(-5,.001,.006);
                annualPlan=annualPlan with {Systems=d3cFrozen! with {NativeAhus=d3cFrozen.NativeAhus.Select(a=>a with {Plant=a.Plant with {RecoveryLiquidDrainVerified=true,PredictiveFrost=new BI.E4E3D3RecoveryFrost.Model(.4,.04,5,.01,"MODEL:EXECUTED:NATIVE-FROST-FIXTURE")}}).ToArray()}};
                supplement=supplement with {AhuHours=supplement.AhuHours!.ToDictionary(p=>p.Key,p=>(IReadOnlyList<J2.HourSource>)p.Value.Select((v,h)=>v with {OutdoorAmbientC=climate.Samples[h].DryBulbTemperatureC,OutdoorPreconditionedC=climate.Samples[h].DryBulbTemperatureC,VerifiedFrostInletC=climate.Samples[h].DryBulbTemperatureC,OutdoorAmbientX=climate.Samples[h].MoistureMixingRatioKgKg!.Value,OutdoorPreconditionedX=climate.Samples[h].MoistureMixingRatioKgKg!.Value,TemperatureRecoveryEfficiency=.98,ZoneMoistureGenerationKgH=new Dictionary<string,double>{{"Z1",Environment.GetEnvironmentVariable("R7H6_E4E3D8_NATIVE_BULK")=="1"&&h<int.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D8_NATIVE_MOISTURE_HOURS")??"6")?double.Parse(Environment.GetEnvironmentVariable("R7H6_E4E3D8_NATIVE_MOISTURE_KGH")??"4",System.Globalization.CultureInfo.InvariantCulture):.04},{"Z2",.04}}}).ToArray()),ExteriorAirflow=supplement.ExteriorAirflow!.ToDictionary(p=>p.Key,p=>(IReadOnlyList<V.Input>)p.Value.Select((v,h)=>v with {OutdoorTemperatureK=weather[h].DryBulbTemperatureC+273.15}).ToArray())};
                env=env with {Steam=[new(ahuId,.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1,VerifiedColdPreheat=new(2,2,"MODEL:EXECUTED:NATIVE-PREHEAT")}]};break;
            case "e2-steam":AhuSources(5,.003,.006);env=env with {Steam=[new(ahuId,.007,.2){FeedWaterCelsius=10,MaximumWaterKg=1}]};break;
            case "e2-evaporative":AhuSources(5,.003,.006);env=env with {Steam=[new(ahuId,.012,0){FeedWaterCelsius=15,MaximumWaterKg=.5,Evaporative=true}]};break;
            case "e2-dhw-shortage":goto case "dhw";
            case "heating":break;
            case "shared":annualPlan=d3SharedPlan with {IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};break;
            case "curve":annualPlan=hcPlan with {IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};break;
            case "pump":annualPlan=d3Plan with {EquipmentAdmissionSnapshot=hdSnap,IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};hyd=hpDist;break;
            case "buffer":annualPlan=d3TankPlan with {IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};hyd=ht;hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[.25,.25,.25,.25])).ToArray();break;
            case "dhw":annualPlan=hDhwPlan with {IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};hyd=hDhwPassport;hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[.5,.5],ExternalChargeKw:new Dictionary<string,double>{{"D1",w.Timestamp.Hour==7?2:0}})).ToArray();break;
            case "cooling":annualPlan=d3CoolPlan with {IndoorConditionsByZoneId=d4uses,Systems=d4plan.Systems};hyd=hcool;hours=weather.Select(w=>new Hydro.Hour(w.Timestamp.Hour,[1d],DewPoints:new Dictionary<string,double>{{"Z2",14}})).ToArray();break;
            case "ahu":
                _=VentFactory(exactChain:true);annualPlan=d3cAhuPlan with {IndoorConditionsByZoneId=d4uses,Systems=d3cFrozen};
                supplement=supplement with {AhuDemands=d3cVentModel!.NativeEn16798Part51AirNetworkDemandsByAhuId,AhuHours=d3cVentModel.NativeEn16798Part51AirNetworkHourSourcesByAhuId,InitialHumidity=d3cVentModel.NativeEn16798Part51InitialHumidityKgKgByZoneId,ExteriorAirflow=d3cVentModel.NativeEn16798Part7PhysicalAirflowByZoneId.ToDictionary(p=>p.Key,p=>(IReadOnlyList<V.Input>)p.Value.Skip(8760-744).Concat(p.Value).Select((x,h)=>x with {Hour=h}).ToArray())};break;
            case "lighting-comfort":
                annualPlan=d3cPlan;
                env=new Environmental.Passport(annualPlan.Rows.Select(r=>new Environmental.ComfortZone(r.ZoneId,weather.Select(w=>w.Timestamp.Month is >=5 and <=9).ToArray(),weather.Select(w=>.1).ToArray(),"MODEL:E1 clothing/velocity",weather.Select(w=>800d).ToArray(),"MODEL:E1 vapor")).ToArray(),[new("Z1",weather.Select(w=>w.Timestamp.Hour is >=8 and <18?300d:0d).ToArray(),"MODEL:E1 desk")],[],[],"MODEL:E1");
                supplement=supplement with {Lighting=new(new Dictionary<string,IReadOnlyList<LightingHourInput>>{{"Z1",weather.Select(w=>LightInput(0) with {IntervalStartUtc=w.Timestamp}).ToArray()}},"MODEL:E1 light")};break;
            default:throw new InvalidOperationException("Unknown annual case: "+e1Case);
        }
        var da=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,caseBuilding).WithInput(2,caseConstruction).WithInput(3,annualPlan).WithInput(5,true);
        using(IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoupledHourlyPerformance.Measure("epb_model"))new EpbModelComponent().TestSolve(da);
        var model=((EawModelGoo)da.Data[0]!).Value;
        if(model.PhysicalEquipmentSnapshot is null)throw new InvalidOperationException("No native research snapshot: "+string.Join(" | ",da.Data.Select(p=>p.Value?.ToString())));
        if(e1Case=="e4e3d4-phase"){
            var m4=BI.EawIso52016HourlyMaterializer.Materialize(model.ResolvedEpbModel!);var f4=m4.InputsByZoneId["Z1"].Elements.First(x=>x.Kind==Iso52016ElementKind.OpaqueExterior);
            var s5=new BI.ZoneLatentSurfaceCoupling.SurfaceModel("Z1","Z1/"+f4.ElementId,f4.AreaSquareMetres,2e-5,.68,.01,"MODEL:EXECUTED:NATIVE-SURFACE-FIXTURE");
            if(Environment.GetEnvironmentVariable("R7H6_E4E3D5_MIXED")=="1")s5=s5 with {MixedPhase=new(.5,0,"MODEL:EXECUTED:NATIVE-MIXED-FIXTURE")};
            env=env with {PredictiveSurfaces=[s5]};
            if(Environment.GetEnvironmentVariable("R7H6_E4E3D8_NATIVE_BULK")=="1")env=env with {BulkAirCondensation=[new("Z1",10,.68,"MODEL:EXECUTED:NATIVE-BULK-FIXTURE"),new("Z2",10,.68,"MODEL:EXECUTED:NATIVE-BULK-FIXTURE")]};
        }
        if(Environment.GetEnvironmentVariable("R7H6_E5B2_STATIC_OWNER")=="1")
        {
            var frozen=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticEnvironmentalAuthoring.Inventory("MODEL:E5B2:matched-static-owner",env.PredictiveSurfaces?.ToArray()??[],env.BulkAirCondensation?.ToArray()??[],env.Coils?.ToArray()??[],env.Steam?.ToArray()??[]);
            var sys=annualPlan.Systems! with {StaticEnvironmentalEquipment=frozen,ValueFingerprint=EawFingerprint.Of(new{Base=annualPlan.Systems!.ValueFingerprint,frozen})};
            annualPlan=annualPlan with {Systems=sys,ValueFingerprint=EawFingerprint.Of(new{Base=annualPlan.ValueFingerprint,sys.ValueFingerprint})};
            var reboundDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,caseBuilding).WithInput(2,caseConstruction).WithInput(3,annualPlan).WithInput(5,true);
            new EpbModelComponent().TestSolve(reboundDa);model=((EawModelGoo)reboundDa.Data[0]!).Value;
            if(model.PhysicalEquipmentSnapshot is null||model.Systems?.StaticEnvironmentalEquipment is null)throw new Exception("E5B2 static ownership lost at native EPB Model boundary");
            env=env with {PredictiveSurfaces=null,BulkAirCondensation=null,Coils=null,Steam=null};
            Console.WriteLine("E5B2 STATIC OWNER: bound to native model; supplemental equipment lists removed");
        }
        if(Environment.GetEnvironmentVariable("R7H6_E5B3_STATIC_HYDRONIC")=="1")
        {
            var frozen=new IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring.Inventory(hyd.WaterCapacityKwhM3K,hyd.FluidEvidence,hyd.Circuits.ToArray(),hyd.Terminals.ToArray(),hyd.Tanks.ToArray(),hyd.Mode);
            frozen=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring.Parse(IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring.Save(frozen))!;
            var sys=annualPlan.Systems! with {StaticHydronicEquipment=frozen,ValueFingerprint=EawFingerprint.Of(new{Base=annualPlan.Systems!.ValueFingerprint,frozen})};
            annualPlan=annualPlan with {Systems=sys,ValueFingerprint=EawFingerprint.Of(new{Base=annualPlan.ValueFingerprint,sys.ValueFingerprint})};
            var reboundDa=new GH_TestDataAccess().WithInput(0,climate).WithInput(1,caseBuilding).WithInput(2,caseConstruction).WithInput(3,annualPlan).WithInput(5,true);
            new EpbModelComponent().TestSolve(reboundDa);model=((EawModelGoo)reboundDa.Data[0]!).Value;
            if(model.PhysicalEquipmentSnapshot is null||model.Systems?.StaticHydronicEquipment is null)throw new Exception("E5B3 static hydronic ownership lost at native EPB Model boundary");
            hyd=IVANCALC.Eaw.Grasshopper.Runtime.Generation.StaticHydronicAuthoring.IndependentRequest(hyd.Dhw);
            Console.WriteLine("E5B3 STATIC HYDRONIC OWNER: bound to native model; supplemental static hydronic fields removed");
        }
        var req=new Native.Request(model.PhysicalEquipmentSnapshot.Fingerprint,hyd,env,"MODEL:E1:"+e1Case,Hours:hours,Supplemental:supplement);
        BI.EawIncidentSolarField? annualSolar=null;
        if(e1Case=="e2b-envelope"){
            var rr=model.ResolvedEpbModel!;var series=caseBuilding.SurfaceElements.ToDictionary(e=>e.SurfaceElementId,e=>new BI.EawIncidentSolarElementSeries(e.SurfaceElementId,e.AreaM2,climate.Samples.Select(w=>w.Timestamp.Hour is >=8 and <17?(e.Kind==SurfaceElementKind.Window?500d:150d):0d).ToArray(),Source:"MODEL:E2B prescribed incident irradiance"));
            annualSolar=new(BI.EawSolarIrradianceMethod.ExternalRaytracing,rr.ModelId,"MODEL:E2B prescribed test field",BI.EawExternalSolarIrradianceImporter.ClimateFingerprint(rr.Climate),8760,1,series,false,["MODEL:E2B synthetic incident field; no raytracing performed"]);
        }
        Console.WriteLine("E1 START "+e1Case);using var nativeDisk=Environment.GetEnvironmentVariable("R7H6_E4E2B_DISK") is string root?new IVANCALC.Epb.Core.AcceptedEvidenceArchive(root,Environment.GetEnvironmentVariable("R7H6_E4E2C_BINARY")=="1"):null;var run=nativeDisk is null?D4Solve(model,Native.Route,true,req,annualSolar):Native.ExecuteDiskBacked(nativeDisk,model,req,true,annualSolar);Console.WriteLine(run.Summary);
        if(run.State!=Native.Status.Completed||run.PhysicalResult is not {} r)throw new InvalidOperationException(run.State+": "+run.Summary);
        var report=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalExport.Reconcile(run,model);
        var reporting=r.Ledger.Where(l=>!l.Initialization).ToArray();
        double Sum(Energy.Kind k)=>reporting.SelectMany(l=>l.Postings).Where(p=>p.Type==k).Sum(p=>p.SignedKwh);
        var heating=reporting.SelectMany(l=>l.ZoneTerminalKwh.Values).Sum(q=>Math.Max(0,q));var cooling=reporting.SelectMany(l=>l.ZoneTerminalKwh.Values).Sum(q=>Math.Max(0,-q));
        var pump=reporting.SelectMany(l=>l.Postings).Where(p=>p.Type==Energy.Kind.Carrier&&p.To.StartsWith("pump/")).Sum(p=>p.SignedKwh);
        var fans=reporting.SelectMany(l=>l.Postings).Where(p=>p.Type==Energy.Kind.Carrier&&p.To.StartsWith("fan/")).Sum(p=>p.SignedKwh);
        var light=reporting.SelectMany(l=>l.Postings).Where(p=>p.Type==Energy.Kind.Carrier&&p.To.StartsWith("lighting/")).Sum(p=>p.SignedKwh);
        var dhw=Sum(Energy.Kind.DhwDelivery);var storage=Sum(Energy.Kind.InventoryChange);
        bool coverage=report.AcceptedHours==9504&&report.ReportingHours==8760&&report.InitializationHours==744&&r.FinalState.NextHour==9504&&report.Monthly.Select(m=>m.Period).Distinct().Count()==12;
        bool conservation=report.MaximumThermalResidualJoules<1e-3&&report.MaximumLedgerResidualKwh<1e-7;
        bool exercised=e1Case switch {"cooling"=>cooling>0,"dhw"=>dhw>0,"buffer"=>reporting.SelectMany(l=>l.Postings).Any(p=>p.Type==Energy.Kind.StorageDischarge&&Math.Abs(p.SignedKwh)>1e-9),"pump"=>pump>0,"ahu"=>fans>0&&r.Ventilation.Count==9504&&reporting.All(l=>l.AhuMoistAirBalances.Count==1),"lighting-comfort"=>r.Lighting.Count==9504&&r.Comfort.Count==19008&&r.Lighting.Any(l=>l.Energy.OperationElectricalEnergyKwh>0),"shared"=>reporting.Any(l=>l.ZoneTerminalKwh.GetValueOrDefault("Z2")>0),_=>heating>0};
        var thermal=r.Thermal.Hours.Skip(744).ToArray();
        double deficit=0,excess=0;int simultaneous=0;var service=new Dictionary<string,object>();
        foreach(var z in annualPlan.Rows.Select(x=>x.ZoneId)){
            var limit=annualPlan.ZoneHvacLimits[z];double reqH=0,reqC=0,delH=0,delC=0,shortH=0,shortC=0;int unmetH=0,unmetC=0;double degreeH=0,degreeC=0;
            foreach(var t in thermal){var q=t.RequestedPhysicalHvacWatts![z]/1000;var delivered=t.DeliveredHvacWatts[z]/1000;reqH+=Math.Max(0,q);reqC+=Math.Max(0,-q);delH+=Math.Max(0,delivered);delC+=Math.Max(0,-delivered);shortH+=Math.Max(0,Math.Max(0,q)-Math.Max(0,delivered));shortC+=Math.Max(0,Math.Max(0,-q)-Math.Max(0,-delivered));excess+=Math.Max(0,Math.Abs(delivered)-Math.Abs(q));if(limit.HeatingInstalled==true&&t.UnmetHeatingSetpointKelvin[z]>.01){unmetH++;degreeH+=t.UnmetHeatingSetpointKelvin[z];}if(limit.CoolingInstalled==true&&t.UnmetCoolingSetpointKelvin[z]>.01){unmetC++;degreeC+=t.UnmetCoolingSetpointKelvin[z];}}
            deficit+=shortH+shortC;service[z]=new {limit.HeatingInstalled,limit.CoolingInstalled,RequestedHeatingKwh=reqH,RequestedCoolingKwh=reqC,DeliveredHeatingKwh=delH,DeliveredCoolingKwh=delC,UnservedHeatingKwh=shortH,UnservedCoolingKwh=shortC,HeatingUnmetHours=unmetH,CoolingUnmetHours=unmetC,HeatingDegreeHours=degreeH,CoolingDegreeHours=degreeC};
        }
        simultaneous=thermal.Count(t=>t.DeliveredHvacWatts.Values.Any(q=>q>1e-6)&&t.DeliveredHvacWatts.Values.Any(q=>q< -1e-6));
        double requestedDhw=hyd.Dhw.Sum(d=>climate.Samples.Sum(w=>d.LitresByLocalHour[w.Timestamp.Hour]));
        double deliveredDhw=r.Hours.Skip(744).SelectMany(h=>h.Steps).Sum(s=>s.Sequential?.DhwDeliveredLitres.Values.Sum()??0);
        var annualAhu=r.Ventilation.Skip(744).ToArray();double coilH=annualAhu.Sum(v=>v.CoilHeatingKwh),coilC=annualAhu.Sum(v=>v.CoilCoolingKwh),condensate=annualAhu.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.CoolingCondensateKg)),humidWater=annualAhu.Sum(v=>v.ThermalByAhu.Values.Sum(t=>t.HumidifierWaterKg));
        var genCarrier=report.Devices.Where(d=>d.Device.StartsWith("generator/")).ToDictionary(d=>d.Device,d=>d.Kwh);
        if(e1Case.StartsWith("e2-")) exercised=e1Case switch {"e2-shortage"=>heating>0&&deficit>1&&service.Count==2,"e2-bivalent"=>genCarrier.Count==2&&genCarrier.Values.All(q=>q>0),"e2-mixed"=>heating>0&&cooling>0&&simultaneous>0,"e2-shared-ahu"=>heating>0&&coilH>0,"e2-wet-reheat"=>coilC>0&&coilH>0&&condensate>0,"e2-steam" or "e2-evaporative"=>humidWater>0,"e2-dhw-shortage"=>deliveredDhw>0&&requestedDhw-deliveredDhw>1,_=>false};
        if(e1Case.StartsWith("e2b-")) exercised=e1Case switch {
            "e2b-changeover"=>annualAhu.Any(v=>v.CoilCoolingKwh>1e-6&&v.MoistAirByAhu[ahuId].CondensateKg<1e-9)&&annualAhu.Any(v=>v.MoistAirByAhu[ahuId].CondensateKg>1e-6&&v.CoilHeatingKwh>1e-6),
            "e2b-rh"=>condensate>0&&annualAhu.Any(v=>v.MoistAirByAhu[ahuId].MixedX<=.014&&v.MoistAirByAhu[ahuId].CondensateKg>1e-6),
            "e2b-buffer-coil"=>heating>0&&coilH>0&&r.Hours.Skip(744).SelectMany(h=>h.Steps).Any(t=>t.Simultaneous!.Storage["ST"].ChargedKwh>1e-6&&t.Simultaneous.Generation.Circuits.Single(c=>c.Id=="AH-H").Generators.Sum(g=>g.DeliveredKwh)>1e-6),
            "e2b-dhw-coil"=>dhw>0&&coilH>0&&r.Hours.Skip(744).SelectMany(h=>h.Steps).Any(t=>t.Sequential!.Storage["D1"].ChargedKwh>1e-6&&t.Sequential.Generation.Circuits.Single(c=>c.Id=="AH-H").Generators.Sum(g=>g.DeliveredKwh)>1e-6),
            "e2b-envelope"=>r.Envelope.Count==9504&&r.Lighting.Count==9504&&r.Comfort.Count==19008&&r.Envelope.Skip(744).Select(e=>e.Control.PhysicalStateIdByElement.Values.Single()).Distinct().Count()>1&&cooling>0&&light>0,_=>false};
        if(e1Case=="e4e3d4-phase"){
            double deposited4=0,melted4=0,defrost4=0,evap4=0,cond4=0;
            foreach(var v4 in r.Ventilation){foreach(var b4 in v4.MoistAirByAhu.Values){var f4=b4.Frost??throw new Exception("Native missing frost receipt");deposited4+=f4.DepositedKg;melted4+=f4.MeltwaterKg;defrost4+=f4.DefrostElectricKwh;}foreach(var z4 in v4.SurfacePhaseChangeByZone!.Values)foreach(var l4 in z4.LocalSurfaces??[]){evap4+=Math.Max(0,l4.SignedWaterToVaporKg);cond4+=Math.Max(0,-l4.SignedWaterToVaporKg);}}
            Console.WriteLine($"NATIVE PHASE COVERAGE deposition={deposited4:R} melt={melted4:R} defrost={defrost4:R} evaporation={evap4:R} condensation={cond4:R}");exercised=deposited4>0&&melted4>0&&defrost4>0&&evap4>0;
            if(Environment.GetEnvironmentVariable("R7H6_E4E3D8_NATIVE_BULK")=="1"){
                var rb=r.Ventilation.SelectMany(v=>v.SurfacePhaseChangeByZone!.Values).Select(v=>v.BulkAir).Where(b=>b is not null).Select(b=>b!).ToArray();
                var cb=rb.Sum(b=>Math.Max(0,-b.SignedWaterToVaporKg));var eb=rb.Sum(b=>Math.Max(0,b.SignedWaterToVaporKg));
                File.WriteAllText(Path.Combine(outDir,"native_bulk_audit.json"),System.Text.Json.JsonSerializer.Serialize(new{Rows=rb.Length,CondensedKg=cb,EvaporatedKg=eb,PeakLiquidKg=rb.Max(b=>b.After.LiquidKg),MaxWaterResidualKg=rb.Max(b=>Math.Abs(b.Before.LiquidKg-b.SignedWaterToVaporKg-b.After.LiquidKg)),MaxEnergyResidualKwh=rb.Max(b=>Math.Abs(b.Before.EnthalpyKwh-b.After.EnthalpyKwh-b.SignedWaterToVaporKg*b.VaporEnthalpyKwhKg-b.HeatToZoneKwh))}));
                exercised &= cb>0&&eb>0&&rb.Length==9504*2;
            }
            File.WriteAllText(Path.Combine(outDir,"native_phase_audit.json"),System.Text.Json.JsonSerializer.Serialize(new{DepositedKg=deposited4,MeltwaterKg=melted4,DefrostKwh=defrost4,EvaporationKg=evap4,CondensationKg=cond4,Exercised=exercised}));
        }
        var zipPath=Path.Combine(outDir,e1Case+".physical.zip");
        var exportDa=new GH_TestDataAccess().WithInput(1,model).WithInput(3,"ZipEvidenceBundle").WithInput(4,zipPath).WithInput(6,true).WithInput(10,run);if(Environment.GetEnvironmentVariable("R7H6_E3B_AREA")=="1")exportDa.WithInput(11,new AT.Options(){National=new(run.AcceptedEvidenceFingerprint!,new(model.CoreProject?.Building.ConditionedGrossFloorAreaSquareMetres is double area&&area>0?area:200,"Synthetic fixture independently declared conditioned BGF"))});
        new EawResultExportV3Component().TestSolve(exportDa);
        bool exportOk=File.Exists(zipPath)&&((IEnumerable<string>)exportDa.Data[0]!).Single()==zipPath;
        if(exportOk){using var zip=System.IO.Compression.ZipFile.OpenRead(zipPath);using var reader=new StreamReader(zip.GetEntry("hourly/ledger.jsonl")!.Open());int rows=0;while(reader.ReadLine()!=null)rows++;exportOk=rows==9504;}
        var record=new {Case=e1Case,Status=coverage&&conservation&&exercised&&exportOk?"PASS":"FAIL",coverage,conservation,exercised,exportOk,report.AcceptedHours,report.ReportingHours,report.InitializationHours,Carrier=report.Reporting.Sum(x=>x.Kwh),InitCarrier=report.Initialization.Sum(x=>x.Kwh),Heating=heating,Cooling=cooling,Pump=pump,Fans=fans,Lighting=light,Dhw=dhw,StorageInventory=storage,Service=service,RequestShortfallKwh=deficit,DeliveryAboveRequestKwh=excess,SimultaneousHeatingCoolingHours=simultaneous,RequestedDhwLitres=requestedDhw,DeliveredDhwLitres=deliveredDhw,CoilHeatingKwh=coilH,CoilCoolingKwh=coilC,CondensateKg=condensate,HumidifierWaterKg=humidWater,report.MaximumThermalResidualJoules,report.MaximumLedgerResidualKwh,Months=report.Monthly,Devices=report.Devices,Seconds=timer.Elapsed.TotalSeconds,PeakWorkingSetBytes=System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64};
        File.WriteAllText(Path.Combine(outDir,e1Case+".profile.json"),System.Text.Json.JsonSerializer.Serialize(e4Profile.Snapshot()));
        var resultJson=System.Text.Json.JsonSerializer.Serialize(record);Console.WriteLine("E1 RESULT "+resultJson);File.WriteAllText(Path.Combine(outDir,e1Case+".json"),resultJson);if(record.Status!="PASS")Environment.ExitCode=1;
    }catch(Exception ex){var resultJson=System.Text.Json.JsonSerializer.Serialize(new {Case=e1Case,Status="BLOCKED_OR_FAILED",Error=ex.ToString(),Seconds=timer.Elapsed.TotalSeconds});Console.WriteLine("E1 RESULT "+resultJson);File.WriteAllText(Path.Combine(outDir,e1Case+".json"),resultJson);Environment.ExitCode=1;}
}

BuildingModelSnapshot D4Building()
{
    BoundaryRecord B(string id,string z,BoundaryConditionKind c,double area,double az,string adj="",string pair="")=>new()
    {
        BoundaryId=id,BuildingId="B",StoreyId="S",ZoneId=z,GeometryRevision=id+"G",Role=BoundaryRole.Wall,Condition=c,
        ThermalTreatment=c==BoundaryConditionKind.AdjacentZone?ThermalBoundaryTreatment.CoupledToAdjacentZone:ThermalBoundaryTreatment.External,
        AdjacentZoneId=adj,PairId=pair,GrossAreaM2=area,NetOpaqueAreaM2=area,TiltDegrees=90,AzimuthDegrees=az,MinimumElevationM=0,MaximumElevationM=3,
    };
    return new BuildingModelSnapshot
    {
        ModelId="D3-building",GroundElevationM=0,IsValid=true,
        Buildings=new[]{new BuildingRecord{BuildingId="B",GeometryRevision="G",VolumeM3=600,ZoneIds=new[]{"Z1","Z2"}}},
        Storeys=new[]{new StoreyRecord{StoreyId="S",BuildingId="B",LevelIndex=0,BottomElevationM=0,TopElevationM=3,ZoneIds=new[]{"Z1","Z2"}}},
        Zones=new[]{
            new ZoneRecord{ZoneId="Z1",BuildingId="B",StoreyId="S",GeometryRevision="Z1",LevelIndex=0,ComponentIndex=0,VolumeM3=300,FloorAreaM2=100},
            new ZoneRecord{ZoneId="Z2",BuildingId="B",StoreyId="S",GeometryRevision="Z2",LevelIndex=0,ComponentIndex=1,VolumeM3=300,FloorAreaM2=100},
        },
        Boundaries=new[]{
            B("EXT-A","Z1",BoundaryConditionKind.Outdoors,20,180),
            B("AB-A","Z1",BoundaryConditionKind.AdjacentZone,12,90,"Z2","PAIR_AB"),
            B("EXT-B","Z2",BoundaryConditionKind.Outdoors,20,0),
            B("AB-B","Z2",BoundaryConditionKind.AdjacentZone,12,270,"Z1","PAIR_AB"),
        },
        SurfaceElements=new[]{
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-A",ParentBoundaryId="EXT-A",BuildingId="B",StoreyId="S",ZoneId="Z1",GeometryRevision="EXT-AG",SurfaceDomainId="SD-EXT-A",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=180},
            new SurfaceElementRecord{SurfaceElementId="SE-EXT-B",ParentBoundaryId="EXT-B",BuildingId="B",StoreyId="S",ZoneId="Z2",GeometryRevision="EXT-BG",SurfaceDomainId="SD-EXT-B",Kind=SurfaceElementKind.OpaqueWall,Condition=BoundaryConditionKind.Outdoors,AreaM2=20,TiltDegrees=90,AzimuthDegrees=0},
        },Validation=Array.Empty<ValidationMessage>()
    };
}

static BI.EawConstructionAssignment D4Construction(BuildingModelSnapshot model,EpbSourceReference source)
{
    var layer=new EpbMaterialLayer("L","massive",0.20,new EpbMaterialThermalProperty(0.20,null,source),source)
    {DynamicProperty=new EpbMaterialDynamicProperty(1800,900,source)};
    var c=new EpbOpaqueConstruction("C","fixture wall",new IEpbConstructionLayer[]{layer},source);
    var perf=D4Performance(0.5,source);
    var external=new BI.EawAssignedOpaqueConstruction(BI.EawConstructionRole.ExternalWall,"EXT",c,perf,Iso52016MassDistributionClass.D,BI.EawLayerAuthoringDirection.ExteriorToInterior,BI.EawSurfaceColourClass.Intermediate,0.6,"Outdoors",source);
    var inter=new BI.EawAssignedOpaqueConstruction(BI.EawConstructionRole.InternalWall,"INT",c,perf,Iso52016MassDistributionClass.D,BI.EawLayerAuthoringDirection.ExteriorToInterior,BI.EawSurfaceColourClass.Intermediate,0.0,"AdjacentZone",source);
    return BI.ConstructionAssignmentMaterializer.Create(model,new[]{external,inter});
}

static EpbConstructionThermalPerformance D4Performance(double u,EpbSourceReference source)
{
    var d=new EpbDirectionalThermalPerformance(EpbHeatFlowDirection.Horizontal,0.13,0.04,1.0/u-0.17,1.0/u,u,0,u);
    return new EpbConstructionThermalPerformance("EN_ISO_6946",d with{HeatFlowDirection=EpbHeatFlowDirection.Upward},d,d with{HeatFlowDirection=EpbHeatFlowDirection.Downward},EpbThermalTransmittanceSourceKind.CalculatedByStandard,source,Array.Empty<string>());
}

static EpbClimateDataset D4Climate(EpbSourceReference source,int count=24,bool hot=false,bool ahu=false)
{
    var start=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
    var samples=Enumerable.Range(0,count).Select(i=>
    {
        var t=start.AddHours(i);var seasonal=9+11*Math.Sin((t.DayOfYear-80)/365d*2*Math.PI);var daily=3*Math.Sin((t.Hour-8)/24d*2*Math.PI);
        return new EpbWeatherSample(t,ahu?5:hot?seasonal+daily+12:seasonal+daily,0.60,0,0,0,2,MoistureMixingRatioKgKg:ahu?.003:null,DayOfYear:t.DayOfYear,ClockHour:t.Hour+1);
    }).ToArray();
    return new EpbClimateDataset("P722_CLIMATE_8760","CUSTOM",47,15,350,samples,source,
        new EpbWeatherDatasetMetadata("P722 8760 fixture","Fixture",EpbWeatherSourceKind.CustomHourly,EpbClimateDataConstructionKind.Synthetic,0,1,1,DayOfWeek.Wednesday,EpbDaylightSavingTreatment.NotApplicable,false,EpbWeatherTimestampMeaning.IntervalStart,"Regression","Full-year SIA ownership fixture"));
}

