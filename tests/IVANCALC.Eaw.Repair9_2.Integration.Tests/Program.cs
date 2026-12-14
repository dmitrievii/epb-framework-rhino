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
Console.WriteLine($"Repair9.2 physical series: {count}/{count} PASS");
