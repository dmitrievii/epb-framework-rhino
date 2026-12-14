using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Building;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using System.Reflection;
using System.Collections;

int count=0;
void Assert(bool result,string desc){++count;if(!result)throw new Exception("FAIL: "+desc);}
void Near(double value,double expected,string label,double tol=1e-8)=>Assert(Math.Abs(value-expected)<=tol*Math.Max(1,Math.Abs(expected)),label+" expected="+expected+" got="+value);
void Reject(Action action,string code){bool seen=false;try{action();}catch(Exception e) when(e is ArgumentException or InvalidOperationException){seen=e.Message.Contains(code,StringComparison.Ordinal);}Assert(seen,"fail closed "+code);}
var generator=new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,15,false,"ELEC",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"REPAIR9_2_TEST");
var plant=UniversalGenerationRuntime.Resolve(generator);
var physical=new PhysicalStorageRuntime.Definition(300,1,0.00116,2,15,25,80,12,12,"EXPLICIT_TEST");
var tank=new EawResolvedHourlyStorage(physical,45,65,70,EawResolvedHourlyStorage.IdealDirectSeries,"ZONE_MANAGER/TEST");
tank.Validate();
var state=new PhysicalStorageRuntime.State(tank.InitialTemperatureCelsius);
EawHourlyGenerationState? control=null;
double totalInput=0,totalUseful=0,totalAmbient=0,totalDelta=0,totalUnmet=0;
var scenario=new List<HourlyStorageProductionRuntime.Hour>();
for(int j=0;j<96;j++)
{
    var requested=(j%11<6)?7:0;
    var hour=HourlyStorageProductionRuntime.Step(plant,tank,state,control,1,0,requested,37);
    scenario.Add(hour);
    Assert(hour.GeneratorChargeRequestKilowattHours+1e-8>=hour.GeneratorHeatKilowattHours,"generator capacity");
    Near(hour.Tank.AcceptedChargeKilowattHours,hour.GeneratorHeatKilowattHours,"no orphan generator heat");
    Near(hour.Tank.DeliveredUsefulKilowattHours+hour.Tank.UnmetUsefulKilowattHours,requested,"circuit energy");
    Near(hour.GeneratorHeatKilowattHours,hour.Tank.DeliveredUsefulKilowattHours+hour.Tank.AmbientExchangeKilowattHours+hour.Tank.DeltaStoredEnergyKilowattHours,"coupled hour balance");
    Near(hour.CarrierInputKilowattHours,hour.GeneratorHeatKilowattHours,"direct electric carrier once");
    Assert(hour.Tank.EndState.MeanWaterTemperatureCelsius>=25-1e-9&&hour.Tank.EndState.MeanWaterTemperatureCelsius<=80+1e-9,"physical tank bounds");
    totalInput+=hour.GeneratorHeatKilowattHours;totalUseful+=hour.Tank.DeliveredUsefulKilowattHours;
    totalAmbient+=hour.Tank.AmbientExchangeKilowattHours;totalDelta+=hour.Tank.DeltaStoredEnergyKilowattHours;
    totalUnmet+=hour.Tank.UnmetUsefulKilowattHours;
    state=hour.Tank.EndState;control=hour.Generator.NextState;
}
Near(totalInput,totalUseful+totalAmbient+totalDelta,"annual telescopic balance");
Near(totalDelta,physical.CapacityKwhPerKelvin*(state.MeanWaterTemperatureCelsius-45),"final physical state=delta ledger");
Assert(totalInput>0&&totalUseful>0,"full generator-storage circuit runs");
Assert(scenario.Count==96,"hours preserved");
// A cold generator, no available charge, low initial temperature: no imaginary service heat.
var low=tank with {InitialTemperatureCelsius=25};
var zero=new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,0.01,false,"ELEC",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"TEST");
var almostZero=UniversalGenerationRuntime.Resolve(zero);
var limited=HourlyStorageProductionRuntime.Step(almostZero,low,new(25),null,1,0,7,55);
Assert(limited.Tank.UnmetUsefulKilowattHours>6,"unserved demand persists when tank cold and generator tiny");
Assert(limited.Tank.DeliveredUsefulKilowattHours<1,"cannot satisfy unmet by copying generator delivery");
// Temperature quality declared; reject impossible circuit setpoint.
Reject(()=>HourlyStorageProductionRuntime.Step(plant,tank,new(45),null,1,0,2,75),"REPAIR92-DISPATCH-002");
Reject(()=>{var broken=tank with{ChargeSourceTemperatureCelsius=50,ChargeTargetTemperatureCelsius=60};broken.Validate();},"REPAIR92-STO-002");
// Unbound values while explicitly OFF do not make a plant executable (no inferred storage).
var disabled=new EawPhysicalServiceCustomization("Heating",null,null,null,"TEST") {HourlyStorageDensityKgPerL=1};
Assert(HourlyStorageResolver.Resolve(disabled,null!)==null,"storage OFF ignores inert editor fields");
// Enabled but incomplete must fail closed BEFORE Calculate.
var monthlyStorage=new EawHeatingStorageData("Buffer",300,"Conditioned",true,null,true,"TEST");
var authored=new EawHeatingSystemData(Array.Empty<ZoneId>(),null,null,monthlyStorage,generator,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,true,"TEST");
var missing=new EawPhysicalServiceCustomization("Heating",null,null,null,"TEST") {HourlyStorageMode=EawResolvedHourlyStorage.IdealDirectSeries};
Reject(()=>HourlyStorageResolver.Resolve(missing,authored),"REPAIR92-ZM-003");
var full=missing with {
  HeatingStorageLitres=300,
  HourlyStorageDensityKgPerL=1,
  HourlyStorageHeatCapacityKwhPerKgKelvin=0.00116,
  HourlyStorageStandbyUaWattsPerKelvin=2,
  HourlyStorageAmbientTemperatureCelsius=15,
  HourlyStorageMinimumTemperatureCelsius=25,
  HourlyStorageMaximumTemperatureCelsius=80,
  HourlyStorageInitialTemperatureCelsius=45,
  HourlyStorageChargeTargetTemperatureCelsius=65,
  HourlyStorageChargeSourceTemperatureCelsius=70,
  HourlyStorageMaximumChargePowerKilowatts=12,
  HourlyStorageMaximumDischargePowerKilowatts=12
};
Reject(()=>HourlyStorageResolver.Resolve(full with {HourlyStorageMaximumDischargePowerKilowatts=null},authored),"REPAIR92-ZM-004");
var frozen=HourlyStorageResolver.Resolve(full,authored)!;
Near(frozen.Physical.CapacityKwhPerKelvin,300*0.00116,"Zone Manager immutable physical capacity");
Near(frozen.ChargeTargetTemperatureCelsius,65,"Zone Manager explicit target");
Assert(frozen.Topology==EawResolvedHourlyStorage.IdealDirectSeries,"Zone Manager explicit topology");
Assert(HourlyStorageResolver.Resolve(full with{HourlyStorageMode=null},authored) is null,"OFF disables even populated fields");
Assert((full with {HourlyStorageStandbyUaWattsPerKelvin=4}).Fingerprint!=full.Fingerprint,"fingerprint invalidated by UA change");
// UI contract and persistence are verified against the actual Zone Manager component.
var component=new ZoneManagerComponent();
var building=new BuildingModelSnapshot{ModelId="R92",IsValid=true,Zones=new[]{new ZoneRecord{
   ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=100,VolumeM3=300,ExternalKey="Z"}}};
component.TestSolve(new GH_TestDataAccess().WithInput(0,building));
var flags=BindingFlags.Instance|BindingFlags.NonPublic;
void Call(string name, params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(name,flags)!.Invoke(component,args);
Call("SetMode","Systems");Call("ActivateSet","Default");Call("SetStorageHourlyMode","IDEAL_DIRECT_SERIES");
foreach(var (key,value) in new []{
  ("HeatingStorageDensity",1.0),("HeatingStorageHeatCapacity",0.00116),("HeatingStorageUa",2.0),
  ("HeatingStorageAmbient",15.0),("HeatingStorageMinimum",25.0),("HeatingStorageMaximum",80.0),
  ("HeatingStorageInitial",45.0),("HeatingStorageTarget",65.0),("HeatingStorageSource",70.0),
  ("HeatingStorageChargePower",12.0),("HeatingStorageDischargePower",12.0)})
    Call("SetStorageHourlyNumeric",key,(double?)value);
Call("SetHeatingNumeric","HeatingStorageVolume",(double?)300.0);
var states=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(component)!;
var selected=states.Cast<object>().Single(x=>string.Equals(x.GetType().GetProperty("Name")!.GetValue(x) as string,"Default",StringComparison.Ordinal));
var typed=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{selected,"Heating"})!;
Assert(typed.HourlyStorageMode==EawResolvedHourlyStorage.IdealDirectSeries,"Zone Manager mode to typed contract");
Near(typed.HourlyStorageHeatCapacityKwhPerKgKelvin!.Value,0.00116,"Zone Manager cp to typed contract");
Near(typed.HourlyStorageChargeSourceTemperatureCelsius!.Value,70,"Zone Manager source temperature");
var section=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(component,new object[]{"Heating","Storage"})!;
var keys=section.Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
Assert(keys.Contains("HeatingStorageHourlyMode")&&keys.Contains("HeatingStorageUa")&&keys.Contains("HeatingStorageChargePower"),"Storage rows appear in Zone Manager");
// Rhino-native Write/Read are #if !GRASSHOPPER_STUBS; static source gate covers their named keys.
Call("SetStorageHourlyMode","OFF");
var off=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{selected,"Heating"})!;
Assert(off.HourlyStorageMode is null,"UI OFF disables physical route");

// Existing ISO52016 hourly time grid, generator->tank->circuit, including 1 warm-up hour.
static EpbThermalBalanceHourlyResult Hourly(params double[] loads)=>new(
    loads,Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(20d,loads.Length).ToArray(),
    Enumerable.Repeat(20d,loads.Length).ToArray(),Enumerable.Repeat(0d,loads.Length).ToArray(),1,2);
static EpbThermalBalanceZoneResult Zone(string id,EpbThermalBalanceHourlyResult hourly)=>new(
    id,Enumerable.Range(1,12).Select(m=>new EpbThermalBalanceMonthResult(m,m==1?5:0,0,null,null,null,null,null,null,null,null,null,null)).ToArray(),
    5,0,Hourly:hourly);
var thermal=new EpbThermalBalanceResult("TEST",EpbThermalBalanceMethod.Hourly,"2h","ISO52016",
    new[]{Zone("z",Hourly(99000,4000,1000))},5,0,Array.Empty<string>(),
    Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
thermal.Validate();
var circuit=new EawResolvedHourlyHeatingCircuit(20,-12,16,40,30,1.3,0,20,"REPAIR92_TEST_FROZEN");
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),
     new HourlyGenerationProductionRuntime.WeatherStep(1,-5),
     new HourlyGenerationProductionRuntime.WeatherStep(1,5)};
var production=HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"z"},thermal,weather,
    40,circuit,tank);
Assert(production.HasStorage,"Calculate-facing storage execution");
Assert(production.Hours.Count==2&&production.StorageHours!.Count==2,"warm-up excluded and state retained");
Near(production.IdealHeatingNeedKilowattHours,5,"actual ISO hourly loads retained");
Near(production.GeneratorHeatingRequestKilowattHours,production.StorageHours!.Sum(x=>x.GeneratorChargeRequestKilowattHours),
    "generation demand must be charging demand, not direct circuit request");
var projected=new HourlyGenerationProductionRuntime.Projection("StoragePostSolveResearch",new[]{production},Array.Empty<string>(),HourlyGenerationProductionRuntime.Boundary);
var storageProjection=HourlyStorageProductionRuntime.FromGenerationProjection(projected);
Assert(storageProjection.Plants.Count==1,"storage derived from existing generator projection");
Near(storageProjection.GeneratorHeatKilowattHours,production.DeliveredHeatingKilowattHours,"generator output not recomputed in storage projection");
Near(storageProjection.GeneratorHeatKilowattHours,storageProjection.UsefulCircuitKilowattHours+
    storageProjection.StorageDeltaKilowattHours+storageProjection.AmbientExchangeKilowattHours,"calculate-wide coupled balance");
var actualSystem=new EawHeatingSystemData(new[]{new ZoneId("z")},
    new EawHeatEmissionData(new[]{new ZoneId("z")},"Radiator","OnOff",40,30,
       Array.Empty<H5056SurfaceHeatingEnvelopeAssociation>(),true,"TEST"),
    null,monthlyStorage,generator,null,Array.Empty<H5056HeatingDhwDefinition>(),
    H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,true,"TEST")
    {ResolvedGenerationPlant=plant,ResolvedHourlyHeatingCircuit=circuit,ResolvedHourlyStorage=tank};
var systemSet=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=actualSystem}}};
var productionProjection=HourlyGenerationProductionRuntime.Execute(systemSet,thermal,weather);
Assert(productionProjection.Status=="StoragePostSolveResearch","Calculate Execute selects storage research route");
Assert(productionProjection.Plants.Count==1&&productionProjection.Plants[0].HasStorage,
    "Calculate Execute retains one generator and one stateful storage");
Near(productionProjection.Plants[0].StorageUsefulCircuitKilowattHours,production.StorageUsefulCircuitKilowattHours,
    "production Calculate vs pure projection identical service energy");
var duplicateSystems=systemSet with{Heating=new[]{new EawHeatingSystem{Data=actualSystem},new EawHeatingSystem{Data=actualSystem}}};
var overlap=HourlyGenerationProductionRuntime.Execute(duplicateSystems,thermal,weather);
Assert(overlap.Plants.Count==1,"no duplicate generator/storage for overlapping ZoneId ownership");
Assert(overlap.Status=="PartialStoragePostSolveResearch","overlap status clearly partial");
Assert(HourlyGenerationProductionRuntime.Execute(
    systemSet with {Heating=new[]{new EawHeatingSystem{Data=actualSystem with {ResolvedHourlyStorage=null}}}},
    thermal,weather).Plants[0].StorageHours is null,"OFF returns baseline generator-only production");
var noStorage=HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"z"},thermal,weather,40,circuit);
Assert(!noStorage.HasStorage&&noStorage.StorageHours is null,"legacy direct generator route unchanged");
Assert(HourlyStorageProductionRuntime.FromGenerationProjection(new("Direct",new[]{noStorage},Array.Empty<string>(),"TEST")).Plants.Count==0,
    "no phantom tank for direct generator");
Reject(()=>HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"z"},thermal,weather,40,
    circuit with{NonRecoverableDistributionUaWattsPerKelvin=null,DistributionLossEnvironmentTemperatureCelsius=null},tank),
    "REPAIR92-PROD-002");
// 1000 randomized hour-conservation cases, deterministic reproducible.
var rng=new Random(20261023);
for(int i=0;i<1000;i++)
{
    var t0=25+rng.NextDouble()*35;
    var loss=rng.NextDouble()*6;
    var phys=physical with { StandbyUaWattsPerKelvin=loss };
    var config=tank with {Physical=phys,InitialTemperatureCelsius=t0};
    var dt=0.1+rng.NextDouble()*2;
    var q=rng.NextDouble()*16;
    var step=HourlyStorageProductionRuntime.Step(plant,config,new(t0),null,dt,-10+rng.NextDouble()*35,q,30);
    Near(step.GeneratorHeatKilowattHours,step.Tank.DeliveredUsefulKilowattHours+step.Tank.AmbientExchangeKilowattHours+step.Tank.DeltaStoredEnergyKilowattHours,"random physical balance",1e-8);
    Near(step.Tank.AcceptedChargeKilowattHours,step.GeneratorHeatKilowattHours,"random generator heat accepted",1e-8);
    Near(step.Tank.DeliveredUsefulKilowattHours+step.UnmetCircuitKilowattHours,q,"random circuit request",1e-8);
}

// Repair9.3 finite heat exchange (two source streams, well-mixed storage).
var hx=new FiniteHeatExchangerRuntime.Definition(650,0.44,0.62,"USER_DECLARED_EXCHANGER");
var hxPhysical=FiniteHeatExchangerRuntime.Evaluate(hx,physical.CapacityKwhPerKelvin,45,70,1);
Assert(hxPhysical.Effectiveness>0&&hxPhysical.Effectiveness<1,"finite counterflow effectiveness");
Assert(hxPhysical.MaximumEnergyKilowattHours>0&&hxPhysical.MaximumEnergyKilowattHours<physical.CapacityKwhPerKelvin*(70-45),"finite HX cannot charge to hot source in finite duration");
Near(hxPhysical.FullDutyEndTemperatureCelsius,45+hxPhysical.MaximumEnergyKilowattHours/physical.CapacityKwhPerKelvin,"exchanger enthalpy conservation");
Near(FiniteHeatExchangerRuntime.Evaluate(hx,physical.CapacityKwhPerKelvin,75,70,1).MaximumEnergyKilowattHours,0,"no spontaneous cold-to-hot HX heat transfer");
var equalCapacity=hx with {HotHeatCapacityRateKilowattsPerKelvin=1,ColdHeatCapacityRateKilowattsPerKelvin=1,UaWattsPerKelvin=1000};
Near(FiniteHeatExchangerRuntime.Evaluate(equalCapacity,1,30,60,1).Effectiveness,0.5,"equal capacity epsilon=NTU/(1+NTU)");
var minUa=hx with {UaWattsPerKelvin=10};
Assert(FiniteHeatExchangerRuntime.Evaluate(minUa,physical.CapacityKwhPerKelvin,45,70,1).MaximumEnergyKilowattHours < hxPhysical.MaximumEnergyKilowattHours,"higher UA increases charge potential");
Reject(()=>FiniteHeatExchangerRuntime.Evaluate(hx with {UaWattsPerKelvin=0},1,40,60,1),"REPAIR93-HX-001");
Reject(()=>FiniteHeatExchangerRuntime.Evaluate(hx with {ColdHeatCapacityRateKilowattsPerKelvin=-1},1,40,60,1),"REPAIR93-HX-001");
Reject(()=>FiniteHeatExchangerRuntime.Evaluate(hx,0,40,60,1),"REPAIR93-HX-002");
var indirect=tank with {Topology=EawResolvedHourlyStorage.IndirectChargeDirectDischarge,ChargeExchanger=hx};
indirect.Validate();
Reject(()=>{(indirect with {ChargeExchanger=null}).Validate();},"REPAIR93-STO-003");
Reject(()=>{(indirect with {Topology=EawResolvedHourlyStorage.IdealDirectSeries}).Validate();},"REPAIR93-STO-002");
var indirectAuthoring=full with {
 HourlyStorageMode=EawResolvedHourlyStorage.IndirectChargeDirectDischarge,
 HourlyStorageExchangerUaWattsPerKelvin=650,
 HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin=0.44,
 HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin=0.62
};
Reject(()=>HourlyStorageResolver.Resolve(indirectAuthoring with{HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin=null},authored),"REPAIR92-ZM-004");
Reject(()=>HourlyStorageResolver.Resolve(indirectAuthoring with{HourlyStorageMode=EawResolvedHourlyStorage.IdealDirectSeries},authored),"REPAIR93-ZM-003");
var fromZone=HourlyStorageResolver.Resolve(indirectAuthoring,authored)!;
Near(fromZone.ChargeExchanger!.UaWattsPerKelvin,hx.UaWattsPerKelvin,"frozen HX UA");
Near(fromZone.ChargeExchanger.HotHeatCapacityRateKilowattsPerKelvin,hx.HotHeatCapacityRateKilowattsPerKelvin,"frozen HX source loop capacity");
Near(fromZone.ChargeExchanger.ColdHeatCapacityRateKilowattsPerKelvin,hx.ColdHeatCapacityRateKilowattsPerKelvin,"frozen HX tank loop capacity");
Assert((indirectAuthoring with {HourlyStorageExchangerUaWattsPerKelvin=700}).Fingerprint!=indirectAuthoring.Fingerprint,"HX UA fingerprint invalidation");
Call("SetStorageHourlyMode",EawResolvedHourlyStorage.IndirectChargeDirectDischarge);
Call("SetStorageHourlyNumeric","HeatingStorageHxUa",(double?)650);
Call("SetStorageHourlyNumeric","HeatingStorageHxHotCapacity",(double?)0.44);
Call("SetStorageHourlyNumeric","HeatingStorageHxColdCapacity",(double?)0.62);
var typedHx=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{selected,"Heating"})!;
Assert(typedHx.HourlyStorageMode==EawResolvedHourlyStorage.IndirectChargeDirectDischarge,"Zone Manager new topology selection");
Near(typedHx.HourlyStorageExchangerUaWattsPerKelvin!.Value,650,"Zone Manager HX UA editing");
Near(typedHx.HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin!.Value,0.44,"Zone Manager HX hot capacity editing");
Near(typedHx.HourlyStorageExchangerColdCapacityRateKilowattsPerKelvin!.Value,0.62,"Zone Manager HX cold capacity editing");
var hxRows=((IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!.Invoke(component,new object[]{"Heating","Storage"})!).Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
Assert(hxRows.Contains("HeatingStorageHxUa")&&hxRows.Contains("HeatingStorageHxHotCapacity")&&hxRows.Contains("HeatingStorageHxColdCapacity"),"conditional HX rows exposed in Zone Manager");
Call("SetStorageHourlyMode",EawResolvedHourlyStorage.IdealDirectSeries);
var directUi=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{selected,"Heating"})!;
Assert(directUi.HourlyStorageExchangerUaWattsPerKelvin is null&&directUi.HourlyStorageExchangerHotCapacityRateKilowattsPerKelvin is null,"direct UI topology makes dormant HX values inert");
Call("SetStorageHourlyMode",EawResolvedHourlyStorage.IndirectChargeDirectDischarge);
var recovered=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!.Invoke(component,new object[]{selected,"Heating"})!;
Near(recovered.HourlyStorageExchangerUaWattsPerKelvin!.Value,650,"switch back recovers authored HX parameters");
var firstIndirect=HourlyStorageProductionRuntime.Step(plant,indirect,new(45),null,1,0,4,37);
var firstDirect=HourlyStorageProductionRuntime.Step(plant,tank,new(45),null,1,0,4,37);
Assert(firstIndirect.Topology==EawResolvedHourlyStorage.IndirectChargeDirectDischarge,"indirect topology recorded in Hour");
Assert(firstIndirect.ExchangerMaximumChargeKilowattHours>0,"nonzero finite exchanger limit logged");
Assert(firstIndirect.GeneratorChargeRequestKilowattHours<=firstIndirect.ExchangerMaximumChargeKilowattHours+1e-9,"generator request must respect exchanger");
Assert(firstIndirect.GeneratorHeatKilowattHours<firstDirect.GeneratorHeatKilowattHours,"finite HX constrains generator heat compared to direct");
Near(firstIndirect.GeneratorHeatKilowattHours,firstIndirect.Tank.AcceptedChargeKilowattHours,"finite HX no orphan energy");
Near(firstIndirect.GeneratorHeatKilowattHours,firstIndirect.Tank.DeliveredUsefulKilowattHours+firstIndirect.Tank.AmbientExchangeKilowattHours+firstIndirect.Tank.DeltaStoredEnergyKilowattHours,"finite HX coupled conservation");
var seriesHx=HourlyGenerationProductionRuntime.ProjectSystem("HX-TEST",plant,new[]{"z"},thermal,weather,40,circuit,fromZone);
Assert(seriesHx.HasStorage&&seriesHx.StorageHours!.All(x=>x.Topology==EawResolvedHourlyStorage.IndirectChargeDirectDischarge),"Calculate projects finite HX and keeps hourly state");
Near(seriesHx.StorageHours!.Sum(x=>x.GeneratorHeatKilowattHours),seriesHx.StorageHours!.Sum(x=>x.Tank.AcceptedChargeKilowattHours),"Calculate HX ownership once");
var randomHx=new Random(93);
for(var i=0;i<1500;i++)
{
 var h=new FiniteHeatExchangerRuntime.Definition(1+randomHx.NextDouble()*30000,
   0.01+randomHx.NextDouble()*8,0.01+randomHx.NextDouble()*8,"PROPERTY_TEST");
 var t0=25+randomHx.NextDouble()*40;
 var hot=t0+randomHx.NextDouble()*35;
 var hours=0.001+randomHx.NextDouble()*4;
 var c=0.05+randomHx.NextDouble()*12;
 var v=FiniteHeatExchangerRuntime.Evaluate(h,c,t0,hot,hours);
 Assert(v.Effectiveness>=0&&v.Effectiveness<=1,"HX effectiveness bound");
 Assert(v.MaximumEnergyKilowattHours>=0&&v.MaximumEnergyKilowattHours<=c*(hot-t0)+1e-8,"HX enthalpy bound");
 Near(v.MaximumEnergyKilowattHours,c*(v.FullDutyEndTemperatureCelsius-t0),"HX transfer enthalpy",1e-7);
 Assert(v.InitialTransferPowerKilowatts<=Math.Min(h.HotHeatCapacityRateKilowattsPerKelvin,h.ColdHeatCapacityRateKilowattsPerKelvin)*(hot-t0)+1e-8,"HX cannot exceed heat-capacity limitation");
}
var stateHX=new PhysicalStorageRuntime.State(45d);
EawHourlyGenerationState? gx=null;
var totals=new double[4];
for(var i=0;i<120;i++)
{
 var requested=(i%8==0)?9:1.5;
 var row=HourlyStorageProductionRuntime.Step(plant,indirect,stateHX,gx,1,0,requested,37);
 Assert(row.Tank.UnacceptedChargeKilowattHours<=1e-8,"HX never receives unaccepted generator heat");
 Near(row.GeneratorHeatKilowattHours,row.Tank.DeliveredUsefulKilowattHours+row.Tank.AmbientExchangeKilowattHours+row.Tank.DeltaStoredEnergyKilowattHours,"HX series conservation");
 totals[0]+=row.GeneratorHeatKilowattHours;totals[1]+=row.Tank.DeliveredUsefulKilowattHours;
 totals[2]+=row.Tank.AmbientExchangeKilowattHours;totals[3]+=row.Tank.DeltaStoredEnergyKilowattHours;
 stateHX=row.Tank.EndState;gx=row.Generator.NextState;
}
Near(totals[0],totals[1]+totals[2]+totals[3],"multi-hour HX series conservation");
Near(totals[3],physical.CapacityKwhPerKelvin*(stateHX.MeanWaterTemperatureCelsius-45),"HX initial to final enthalpy ledger");

Console.WriteLine($"Repair9.3 finite HX and original integration: {count}/{count} PASS");
