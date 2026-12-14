using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using H=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageResearchHour;
using F=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageFleetResearchHour;

var tests=0;
void Check(bool p,string name){tests++;if(!p)throw new Exception($"FAIL {tests}: {name}");Console.WriteLine($"PASS {tests}: {name}");}
void Near(double a,double b,string name,double tol=1e-8)=>Check(Math.Abs(a-b)<=tol,$"{name}: {a:0.##########}/{b:0.##########}");
void Reject(Action a,string name)
{
    var rejected=false;
    try{a();}catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or NotSupportedException){rejected=true;}
    Check(rejected,name);
}
var templateH=StorageTemplates.AddTemplate(null,StorageKind.HeatingBuffer);
Check(templateH.Units.Count==1 && templateH.Units[0].Id=="ST-H01",
    "R7F storage template creates ID and complete default values without prompts");
Check(StorageTemplates.AddTemplate(templateH,StorageKind.CoolingBuffer).Units.Count==2,
    "R7F storage templates coexist across services");
var templatePair=StorageTemplates.AddTemplate(null,StorageKind.TankInTank);
Check(templatePair.Units.Count==2 && templatePair.Units.Any(x=>x.Kind==StorageKind.DhwCylinder),
    "R7F tank-in-tank template creates a separate inner DHW inventory");
var replaced=StorageTemplates.ReplaceTemplate(templatePair,
    templatePair.Units.Single(x=>x.Kind==StorageKind.TankInTank).Id,StorageKind.HeatingBuffer);
Check(replaced.Units.Count==1 && replaced.Units[0].Kind==StorageKind.HeatingBuffer,
    "R7F switching a tank-in-tank to simple buffer removes unreferenced inner inventory");
var links=new[]{new StorageConnectionChoice("HP01","HP01 — Heat pump"),
    new StorageConnectionChoice("HP02","HP02 — Heat pump")};
Check(StorageConnectionChoices.SelectIds(links,["HP02","HP01"],templateH.Units[0],true)
    .SequenceEqual(new[]{"HP02","HP01"}),"R7F multi-generator selection persists stable IDs");
Reject(()=>StorageConnectionChoices.SelectIds(links,["UNKNOWN"],templateH.Units[0],true),
    "R7F unknown generator cannot be inserted by free text");
var genDraft=GeneratorTemplates.AddTemplate(null,GeneratorTechnology.HeatPump,GeneratorService.Heating);
Reject(()=>GeneratorTemplates.RequireQualified(genDraft),
    "R7F generator template cannot run as certified hourly physical performance");
Check(GeneratorTemplates.NextId(GeneratorTechnology.HeatPump,["HP01","HP02"])=="HP03",
    "R7F generator IDs avoid existing model units");
PhysicalStorageUnit Unit(string id,StorageKind kind=StorageKind.HeatingBuffer,double t=35,double target=45)=>
    new(id,kind,kind switch
    {
        StorageKind.CoolingBuffer=>StorageService.Cooling,
        StorageKind.DhwCylinder=>StorageService.Dhw,
        StorageKind.IntermediateBuffer or StorageKind.TankInTank=>StorageService.Heating|StorageService.Dhw,
        _=>StorageService.Heating
    },500,1,0.001163,2,20,kind==StorageKind.CoolingBuffer?2:10,
    kind==StorageKind.CoolingBuffer?25:90,t,target,3,30,30,"Explicit test evidence")
    {ChargingGeneratorIds=["HP01"],DischargeCircuitIds=["H01"],
     VapourTightCondensationProtectionDeclared=kind==StorageKind.CoolingBuffer,
     CondensationProtectionEvidence=kind==StorageKind.CoolingBuffer?"Test insulation/vapour certificate":null};
PhysicalStoragePlant Plant(params PhysicalStorageUnit[] units)=>new(units,"Research graph evidence");
GeneratorPerformance Perf()=>new(GeneratorPerformanceMethod.Constant,20,4,null,
    GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Evidence from test manufacturer");
PhysicalGenerator Generator(string id,GeneratorService service)=>new(id,GeneratorTechnology.HeatPump,service,
    service.HasFlag(GeneratorService.Heating)||service.HasFlag(GeneratorService.Dhw)?Perf():null,
    service.HasFlag(GeneratorService.Cooling)?Perf():null);
PhysicalGenerationPlant GeneratorPlant(params PhysicalGenerator[] gs)=>new(gs,GeneratorArrangement.Independent,
    GeneratorDispatchStrategy.CapacityBased,"Generator test evidence");

var heat=Unit("ST-H01");
var cold=Unit("ST-C01",StorageKind.CoolingBuffer,12,8) with{DischargeCircuitIds=["C01"]};
var dhw=Unit("ST-DHW01",StorageKind.DhwCylinder,45,60) with{DischargeCircuitIds=["DHW01"]};
var registry=Plant(heat,cold,dhw);
StorageValidator.Validate(registry);
Check(registry.Units.Count==3,"same building-level registry contains H, C and DHW storage");
var serialized=StorageValidator.Save(registry);
Check(StorageValidator.ReadAndValidate(serialized).Units.Select(x=>x.Id)
    .SequenceEqual(new[]{"ST-H01","ST-C01","ST-DHW01"}),"registry JSON roundtrip stable physical IDs");
Check(StorageValidator.Read("") is null,"no-storage graph is explicit OFF");
Check(StorageValidator.ReadAndValidate(serialized).Units[0].ChargingGeneratorIds.Single()=="HP01",
    "generator link persists");
Check(StorageValidator.ReadAndValidate(serialized).Units[1].DischargeCircuitIds.Single()=="C01",
    "cooling circuit link persists");
Check(StorageValidator.ReadAndValidate(serialized).Units[2].Services==StorageService.Dhw,
    "DHW service link persists");
Reject(()=>StorageValidator.Validate(Plant(heat,heat)),"duplicate physical ID rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {VolumeLitres=0})),"zero tank volume rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {WaterHeatCapacityKwhPerKgK=0})),"missing heat capacity rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {StandbyUaWPerK=-1})),"negative UA rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {InitialCelsius=100})),"state exceeding temperature limits rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {ChargeTargetCelsius=-10})),"target outside limits rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {ChargeHysteresisKelvin=-2})),"negative hysteresis rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {Evidence=""})),"missing source evidence rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {ChargingGeneratorIds=["HP01","HP01"]})),"duplicate generator edges rejected");
Reject(()=>StorageValidator.Validate(Plant(heat with {Services=StorageService.Cooling})),"mismatched heating/cooling service rejected");
Reject(()=>StorageValidator.Validate(Plant(cold with {VapourTightCondensationProtectionDeclared=true,CondensationProtectionEvidence=null})),"unreferenced vapour barrier rejected");
Check(StorageValidator.ReadAndValidate(StorageValidator.Save(Plant(cold with
    {VapourTightCondensationProtectionDeclared=true,CondensationProtectionEvidence="Test certificate"}))).Units.Count==1,
    "documented condensation protection stored");
Reject(()=>StorageValidator.Validate(Plant(heat with{HydraulicTopology=StorageHydraulicTopology.IndirectHeatExchanger})),
    "HX topology requires valid UA/approach");
Check(StorageValidator.ReadAndValidate(StorageValidator.Save(Plant(heat with
    {HydraulicTopology=StorageHydraulicTopology.IndirectHeatExchanger,
     HeatExchangerUaWPerK=300,MinimumExchangerApproachK=3}))).Units.Count==1,
    "HX attributes persist with explicit source");
Reject(()=>StorageValidator.Validate(Plant(heat with {HydraulicTopology=StorageHydraulicTopology.BoosterSource})),
    "booster source requires generator ID");
Reject(()=>StorageValidator.Validate(Plant(heat with{ExchangePartnerStorageId="MISSING"})),
    "orphaned tank-to-tank connection rejected");
var inner=dhw with {ChargingGeneratorIds=[]};
var tankInTank=Unit("OUTER",StorageKind.TankInTank) with
    {HydraulicTopology=StorageHydraulicTopology.TankInTank,ExchangePartnerStorageId="ST-DHW01"};
Check(StorageValidator.ReadAndValidate(StorageValidator.Save(Plant(tankInTank,inner))).Units.Count==2,
    "tank-in-tank distinct heating and potable inventories");
Reject(()=>StorageValidator.Validate(Plant(tankInTank)),"tank-in-tank without inner inventory rejected");
Reject(()=>StorageValidator.Validate(Plant(tankInTank,inner,
    tankInTank with {Id="OUTER2"})),"inner potable inventory cannot have two owners");
Reject(()=>StorageValidator.Validate(Plant(heat with {ThermalModel=StorageThermalModel.TwoNodeResearch})),
    "incomplete two-node partition rejected");
Check(StorageValidator.ReadAndValidate(StorageValidator.Save(Plant(heat with
    {ThermalModel=StorageThermalModel.TwoNodeResearch,StratificationNodeFraction=0.5}))).Units.Count==1,
    "two-node research parameters persist, without claiming physical admission");
Reject(()=>StorageValidator.Validate(Plant(Unit("ICE",StorageKind.IceStorage) with
    {Services=StorageService.Cooling})),"ice-storage cannot impersonate homogeneous sensible tank");
var changed=StorageTableAuthoring.Change(registry,"ST-H01",u=>u with {VolumeLitres=550});
Near(changed.Units.Single(x=>x.Id=="ST-H01").VolumeLitres,550,"transactional tank volume editing");
Near(registry.Units.Single(x=>x.Id=="ST-H01").VolumeLitres,500,"original registry preserved after edit");
Reject(()=>StorageTableAuthoring.Change(registry,"ST-H01",u=>u with {VolumeLitres=-4}),
    "invalid edit leaves previous graph unchanged");
Check(StorageTableAuthoring.Remove(registry,"ST-C01")!.Units.Count==2,
    "remove unreferenced cooling tank");
Reject(()=>StorageTableAuthoring.Remove(Plant(tankInTank,inner),"ST-DHW01"),
    "cannot delete an inner tank that outer tank references");
Check(StorageTableAuthoring.Remove(Plant(heat),"ST-H01") is null,"removing last tank leaves explicit no-storage mode");
var both=GeneratorPlant(Generator("HP01",GeneratorService.Heating|GeneratorService.Cooling|GeneratorService.Dhw));
GenerationPlantValidator.Validate(both);
StorageValidator.ValidateConnections(registry,both);
Check(true,"all three storage branches linked to shared reversible HP");
Reject(()=>StorageValidator.ValidateConnections(registry,GeneratorPlant(Generator("OTHER",GeneratorService.Heating))),
    "unresolved physical generator edge rejected");
Reject(()=>StorageValidator.ValidateConnections(Plant(cold),GeneratorPlant(Generator("HP01",GeneratorService.Heating))),
    "heating-only machine cannot feed chilled-water buffer");

// Pure passive energy in hot and cold thermal water must be signed appropriately.
var noCharge=heat with {StandbyUaWPerK=0};
var idle=H.Step(noCharge,new H.State(35),new H.Request(1,0,0,55,25));
Near(idle.End.MeanCelsius,35,"no-loss standby stays constant");
Near(idle.ResidualKwh,0,"no-loss first law");
var passiveH=H.Step(heat with {ChargeControl=StorageChargeControl.ExternalRequest},new H.State(35),
    new H.Request(1,0,0,55,20));
Check(passiveH.AmbientGainKwh<0,"warm tank loses heat to cooler ambient");
Near(passiveH.DeltaStoredKwh,passiveH.AmbientGainKwh,"warm standby energy balance");
Reject(()=>H.Step(cold with {VapourTightCondensationProtectionDeclared=false},
    new H.State(12),new H.Request(1,0,0,6,18)),
    "cooling storage physical step refuses missing vapour-tight evidence");
var passiveC=H.Step(cold with {ChargeControl=StorageChargeControl.ExternalRequest},new H.State(12),
    new H.Request(1,0,0,6,18));
Check(passiveC.AmbientGainKwh>0,"chilled tank gains heat from warmer ambient");
Near(passiveC.DeltaStoredKwh,passiveC.AmbientGainKwh,"cold standby energy balance");
var chargingH=H.Step(noCharge with {ChargeControl=StorageChargeControl.ExternalRequest},
    new H.State(35),new H.Request(1,4,0,60,20));
Near(chargingH.ChargedKwh,4,"hot tank charging at physically hot source");
Near(chargingH.DeltaStoredKwh,4,"heating charge adds stored energy");
var dischargingH=H.Step(noCharge,new H.State(50),new H.Request(1,0,4,60,25));
Near(dischargingH.DeliveredKwh,4,"hot tank useful heat discharge");
Near(dischargingH.DeltaStoredKwh,-4,"heating discharge depletes tank");
var chargingC=H.Step(cold with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest},
    new H.State(12),new H.Request(1,2,0,4,20));
Near(chargingC.ChargedKwh,2,"cold tank charging removes sensible heat");
Near(chargingC.DeltaStoredKwh,-2,"cold charge decreases stored sensible energy");
var dischargingC=H.Step(cold with {StandbyUaWPerK=0},
    new H.State(8),new H.Request(1,0,2,4,20));
Near(dischargingC.DeliveredKwh,2,"cold tank serves thermal cooling load");
Near(dischargingC.DeltaStoredKwh,2,"cold discharge increases stored sensible energy");
Near(chargingC.ResidualKwh,0,"chiller-tank first-law residual");
Near(dischargingC.ResidualKwh,0,"cold delivery first-law residual");
var sourceTooCold=H.Step(noCharge with {ChargeControl=StorageChargeControl.ExternalRequest},
    new H.State(35),new H.Request(1,4,0,30,20));
Near(sourceTooCold.ChargedKwh,0,"source below tank cannot heat tank");
var sourceTooWarm=H.Step(cold with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest},
    new H.State(12),new H.Request(1,4,0,20,20));
Near(sourceTooWarm.ChargedKwh,0,"source above tank cannot charge cooling store");
var capped=H.Step(noCharge with {ChargeControl=StorageChargeControl.ExternalRequest,MaxChargeKw=1},
    new H.State(35),new H.Request(1,6,0,80,20));
Near(capped.ChargedKwh,1,"maximum charge kW applied over duration");
var demandCapped=H.Step(noCharge with{MaxDischargeKw=1},new H.State(50),
    new H.Request(1,0,6,60,20));
Near(demandCapped.UnmetDeliveryKwh,5,"unmet demand not hidden by oversized heat storage");
var hysteresisOn=H.Step(noCharge with{ChargeTargetCelsius=45,ChargeHysteresisKelvin=5},
    new H.State(39),new H.Request(1,1,0,60,20));
Check(hysteresisOn.End.ChargingActive,"below target-minus-hysteresis triggers heating charge");
var hysteresisOff=H.Step(noCharge with{ChargeTargetCelsius=45,ChargeHysteresisKelvin=5},
    new H.State(45),new H.Request(1,0,0,60,20));
Check(!hysteresisOff.End.ChargingActive,"heating charge stops when at target");
var coolingOn=H.Step(cold with {StandbyUaWPerK=0,ChargeHysteresisKelvin=2},
    new H.State(12),new H.Request(1,0.1,0,4,20));
Check(coolingOn.End.ChargingActive,"cooling charge starts above cold target plus hysteresis");
Reject(()=>H.Step(tankInTank,new H.State(35),new H.Request(1,0,0,55,20)),
    "tank-in-tank not silently simulated as one water inventory");
Reject(()=>H.Step(heat with {ThermalModel=StorageThermalModel.TwoNodeResearch,StratificationNodeFraction=0.5},
    new H.State(35),new H.Request(1,0,0,55,20)),"unqualified stratification fails closed");
Reject(()=>H.Step(heat with {HydraulicTopology=StorageHydraulicTopology.IndirectHeatExchanger,
    HeatExchangerUaWPerK=300,MinimumExchangerApproachK=3},new H.State(35),
    new H.Request(1,0,0,55,20)),"indirect HX does not assume ideal full exchange");

Reject(()=>H.Step(heat with {HydraulicTopology=StorageHydraulicTopology.FourPortBuffer},
    new H.State(35),new H.Request(1,0,0,55,20)),
    "four-port hydraulic mixing is not replaced with ideal direct flow");
Reject(()=>H.Step(heat with {HydraulicTopology=StorageHydraulicTopology.BoosterSource,BoosterGeneratorId="HP02"},
    new H.State(35),new H.Request(1,0,0,55,20)),
    "booster heat extraction requires explicit intermediate-circuit coupling");

// One physical machine, two tanks, no double use of the same generator output.
var fleetUnits=Plant(heat with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest},
    dhw with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest});
var fleet=F.Step(fleetUnits,new Dictionary<string,H.State>
    {{"ST-H01",new(35)},{"ST-DHW01",new(45)}},
    new Dictionary<string,double>{{"HP01",5}},[
        new("ST-DHW01",3,0,75,40),new("ST-H01",4,0,65,25)],1);
Near(fleet.GeneratorAllocatedKwh["HP01"],5,"shared generator thermal budget allocated exactly once");
Near(fleet.GeneratorRemainingKwh["HP01"],0,"no over-allocation to second storage");
Near(fleet.Units["ST-DHW01"].ChargedKwh,3,"DHW first charges 3 kWh");
Near(fleet.Units["ST-H01"].ChargedKwh,2,"heating buffer only receives remaining 2 kWh");
Near(fleet.ResidualKwh,0,"fleet energy closure under shared generator");
Reject(()=>F.Step(fleetUnits,new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new Dictionary<string,double>{{"HP01",5}},[new("ST-DHW01",2,0,70,25)],1),
    "storage state missing fails closed");
Reject(()=>F.Step(fleetUnits,new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new Dictionary<string,double>{{"HP01",5}},[new("MISSING",2,0,70,25)],1),
    "orphaned demand ID fails closed");
Reject(()=>F.Step(fleetUnits,new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new Dictionary<string,double>{{"HP01",5}},[
        new("ST-H01",2,0,70,25),new("ST-H01",2,0,70,25)],1),
    "same storage demand cannot be counted twice");

// Deterministic annual synthetic campaign, no excessive artificial energy.
var annual=heat with {ChargeControl=StorageChargeControl.ExternalRequest,StandbyUaWPerK=0};
var state=new H.State(40);double totalCharge=0,totalDischarge=0,totalDelta=0;
for(var i=0;i<8760;i++)
{
    // tiny 0.1 kWh alternating charge/discharge to stay inside physical bounds
    var r=H.Step(annual,state,new H.Request(1,i%2==0?0.1:0,i%2==1?0.1:0,70,20));
    totalCharge+=r.ChargedKwh;totalDischarge+=r.DeliveredKwh;totalDelta+=r.DeltaStoredKwh;
    state=r.End;
    if(Math.Abs(r.ResidualKwh)>1e-8)throw new Exception("Hour "+i+" has residual");
}
Near(totalCharge-totalDischarge,totalDelta,"8760-hour deterministic conservation",1e-6);
Console.WriteLine($"R7E STORAGE RESEARCH TESTS: {tests}/{tests} PASS");

// R7E.6: generator-to-storage research coupled hour: generator output assigned
// exactly once to either the zone/DHW end use or to physical storage charging.
var hSingle=Plant(heat with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest});
var oneHp=GeneratorPlant(Generator("HP01",GeneratorService.Heating));
var directAndCharge=CoupledStorageResearchHour.Step(oneHp,hSingle,
    new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new GeneratorHourRequest(1,7,2,0,0,60,18,65),
    [new("ST-H01",3,0,25)]);
Near(directAndCharge.HeatingDeliveredKwh,2,"coupled: only direct 2 kWh counted as zone delivered");
Near(directAndCharge.GeneratorToStorageKwh,3,"coupled: 3 kWh placed into tank once");
Near(directAndCharge.GeneratorToDirectKwh,2,"coupled: separate direct sink ledger");
Near(directAndCharge.Generator.HeatingDeliveredKwh,5,"coupled: generator produces direct plus charge");
Near(directAndCharge.Generator.TotalCarrierInputKwh,1.25,"coupled: HP electricity counted only once");
Near(directAndCharge.ThermalAllocationResidualKwh,0,"coupled: no phantom heat or unassigned output");
Near(directAndCharge.StorageEnergyResidualKwh,0,"coupled: tank energy conservation");

var hWarm=Plant(heat with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest});
var dischargeAndDirect=CoupledStorageResearchHour.Step(oneHp,hWarm,
    new Dictionary<string,H.State>{{"ST-H01",new(50)}},
    new GeneratorHourRequest(1,7,5,0,0,60,18,65),
    [new("ST-H01",0,3,35)]);
Near(dischargeAndDirect.HeatingDeliveredKwh,5,"coupled: 3 kWh from tank + 2 kWh direct");
Near(dischargeAndDirect.Generator.HeatingDeliveredKwh,2,"coupled: generator only supplies residual demand");
Near(dischargeAndDirect.Generator.TotalCarrierInputKwh,0.5,"coupled: reduced compressor electricity");
Near(dischargeAndDirect.Storage["ST-H01"].DeliveredKwh,3,"coupled: physical storage draw counted once");

var hAndD=GeneratorPlant(Generator("HP01",GeneratorService.Heating|GeneratorService.Dhw) with
    {AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Explicit example subhour control evidence"});
var twoTanks=Plant(heat with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest},
    dhw with {StandbyUaWPerK=0,ChargeControl=StorageChargeControl.ExternalRequest});
var twoTankHour=CoupledStorageResearchHour.Step(hAndD,twoTanks,
    new Dictionary<string,H.State>{{"ST-H01",new(35)},{"ST-DHW01",new(45)}},
    new GeneratorHourRequest(1,7,2,0,1,60,18,75),
    [new("ST-H01",2,0,25),new("ST-DHW01",3,0,45)]);
Near(twoTankHour.HeatingDeliveredKwh,2,"shared H/DHW HP: delivered heating correctly assigned");
Near(twoTankHour.DhwDeliveredKwh,1,"shared H/DHW HP: DHW direct output assigned");
Near(twoTankHour.GeneratorToStorageKwh,5,"shared H/DHW HP: charges two tanks from one plant");
Near(twoTankHour.GeneratorToDirectKwh,3,"shared H/DHW HP: direct split is independent of tank charging");
Near(twoTankHour.Generator.TotalCarrierInputKwh,2,"shared H/DHW HP: 8 kWh output at COP 4 uses 2 kWh electricity");
Near(twoTankHour.ThermalAllocationResidualKwh,0,"shared H/DHW HP: conservation closure");

var coolingHP=GeneratorPlant(Generator("HP01",GeneratorService.Cooling));
var coldStorage=Plant(cold with {ChargeControl=StorageChargeControl.ExternalRequest,StandbyUaWPerK=0});
var coolHour=CoupledStorageResearchHour.Step(coolingHP,coldStorage,
    new Dictionary<string,H.State>{{"ST-C01",new(12)}},
    new GeneratorHourRequest(1,33,0,2,0,55,5,65),
    [new("ST-C01",3,0,18)]);
Near(coolHour.CoolingDeliveredKwh,2,"coupled cooling: thermal room load served by direct delivery");
Near(coolHour.GeneratorToStorageKwh,3,"coupled cooling: cold storage charged separately");
Near(coolHour.Storage["ST-C01"].DeltaStoredKwh,-3,"coupled cooling: charged cooling decreases stored sensible heat");
Near(coolHour.Generator.TotalCarrierInputKwh,1.25,"coupled cooling: EER 4 electricity once");
Near(coolHour.ThermalAllocationResidualKwh,0,"coupled cooling: generator output fully allocated");
Reject(()=>CoupledStorageResearchHour.Step(coolingHP,coldStorage,
    new Dictionary<string,H.State>{{"ST-C01",new(12)}},
    new GeneratorHourRequest(1,33,0,2,0,55,12,65),
    [new("ST-C01",3,0,18)]),"cooling charging temperature infeasible -> no fake cooling");
Reject(()=>CoupledStorageResearchHour.Step(oneHp,hSingle,
    new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new GeneratorHourRequest(1,7,2,0,0,40,18,65),
    [new("ST-H01",3,0,25)]),"heating storage charging cannot override unavailable generation temperature");
Reject(()=>CoupledStorageResearchHour.Step(oneHp,hSingle,
    new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new GeneratorHourRequest(1,7,2,0,0,60,18,65),
    [new("ST-H01",3,0,25),new("ST-H01",3,0,25)]),"duplicate service/storage request rejected");
Reject(()=>CoupledStorageResearchHour.Step(oneHp,hSingle,
    new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new GeneratorHourRequest(1,7,2,0,0,60,18,65),
    [new("ST-H01",0,4,25)]),"storage discharge exceeding zone load rejected");
var stagedPlant=new PhysicalGenerationPlant([
    Generator("HP01",GeneratorService.Heating) with {HeatingPerformance=Perf() with {ConstantCapacityKw=10}},
    Generator("HP02",GeneratorService.Heating) with {HeatingPerformance=Perf() with {ConstantCapacityKw=20}}],
    GeneratorArrangement.ParallelStaged,GeneratorDispatchStrategy.CapacityBased,"Evidence: unequal HP stages");
var twoHpBuffer=Plant(heat with {ChargingGeneratorIds=["HP01","HP02"],StandbyUaWPerK=0,
    ChargeControl=StorageChargeControl.ExternalRequest});
var hpSharedBuffer=CoupledStorageResearchHour.Step(stagedPlant,twoHpBuffer,
    new Dictionary<string,H.State>{{"ST-H01",new(35)}},
    new GeneratorHourRequest(1,7,25,0,0,60,18,65),
    [new("ST-H01",4,0,25)]);
Near(hpSharedBuffer.HeatingDeliveredKwh,25,"unequal HP staging meets end use directly");
Near(hpSharedBuffer.GeneratorToStorageKwh,4,"unequal HP staging stores 4 kWh in shared buffer");
Near(hpSharedBuffer.Generator.HeatingDeliveredKwh,29,"staged HP total equals direct + stored heat");
Near(hpSharedBuffer.ThermalAllocationResidualKwh,0,"staged HP source-exact research allocation");
Console.WriteLine($"R7E FULL RESEARCH TESTS: {tests}/{tests} PASS");
