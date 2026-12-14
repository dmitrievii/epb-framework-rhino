using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Epb.Core.Building;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;
using System.Collections;
using System.Reflection;

int count=0;
void Check(bool ok,string description){count++;if(!ok)throw new Exception("FAIL "+description);}
void Near(double a,double b,string reason,double tol=2e-8)=>Check(Math.Abs(a-b)<=tol*Math.Max(1,Math.Abs(a)+Math.Abs(b)),reason+$": {a} != {b}");
void Reject(Action a,string code){bool found=false;try{a();}catch(Exception e) when(e is ArgumentException or InvalidOperationException){found=e.Message.Contains(code,StringComparison.Ordinal);}Check(found,"REJECT "+code);}
var outer=new PhysicalStorageRuntime.Definition(350,1,0.00116,2.5,18,20,85,14,15,"AUTHORED");
var inner=new TankInTankRuntime.InnerTank(180,0.998,0.001163,130,51,"AUTHORED_POTABLE");
var d=new TankInTankRuntime.Definition(outer,inner,55,68,72,"FROZEN_ZM");d.Validate();
var noOuterLoss=d with {Outer=outer with {StandbyUaWattsPerKelvin=0}};
var initial=new TankInTankRuntime.State(65,40);
var onlyWall=TankInTankRuntime.Step(noOuterLoss,initial,new(1,0,0,25,0,10,45));
Near(onlyWall.DeltaStoredKwh,0,"wall is internal, total state energy conserved");
Near(onlyWall.DhwDrawEnergyKwh,0,"no mass withdrawal, no potable export");
Check(onlyWall.EndState.PotableCelsius>40 && onlyWall.EndState.OuterCelsius<65,"wall heat from heating to potable");
Near(onlyWall.WallHeatTransferToPotableKwh,inner.CapacityKwhPerKelvin*(onlyWall.EndState.PotableCelsius-40),"wall heat to inner");
var reverse=TankInTankRuntime.Step(noOuterLoss,new(38,67),new(1,0,0,25,0,10,45));
Check(reverse.WallHeatTransferToPotableKwh<0,"reverse wall heat driven by temperature gradient");
Near(reverse.DeltaStoredKwh,0,"wall reverse also conserves");
var noLoss=noOuterLoss with {Inner=inner with {WallUaWattsPerKelvin=1e-8}};
var draw=new TankInTankRuntime.Request(1,0,0,24,90,10,45);
var step=TankInTankRuntime.Step(noLoss,new(55,65),draw);
Near(step.EndState.PotableCelsius,10+(65-10)*Math.Exp(-0.5),"CSTR exponential potable makeup");
Near(step.DhwDrawEnergyKwh,inner.CapacityKwhPerKelvin*(65-step.EndState.PotableCelsius),"water enthalpy exported once");
Near(step.DhwUsefulAtRequiredTemperatureKwh+step.DhwOvertemperatureEnergyKwh+step.DhwLowGradeEnergyKwh,
    step.DhwDrawEnergyKwh,"DHW enthalpy quality partitions physical export");
Check(step.DhwUsefulLitres>0 && step.DhwUsefulLitres<=90,"useful volume bounded");
var fullLow=TankInTankRuntime.Step(noLoss,new(55,30),new(1,0,0,24,100,10,45));
Near(fullLow.DhwUsefulAtRequiredTemperatureKwh,0,"no certified useful DHW when too cold");
Check(fullLow.DhwDrawEnergyKwh>0&&fullLow.DhwLowGradeEnergyKwh>0,"low grade enthalpy not vanished");
var generator=new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,15,false,
    "ELEC",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"R94");
var plant=UniversalGenerationRuntime.Resolve(generator);
var resolved=new EawResolvedHourlyStorage(outer,55,68,72,EawResolvedHourlyStorage.TankInTankDirect,"AUTHORED") {TankInTank=inner};
resolved.Validate();
Reject(()=>new EawResolvedHourlyStorage(outer,55,68,72,EawResolvedHourlyStorage.TankInTankDirect,"TEST").Validate(),"REPAIR94-STO-001");
Reject(()=>new EawResolvedHourlyStorage(outer,55,68,72,EawResolvedHourlyStorage.IdealDirectSeries,"TEST") {TankInTank=inner}.Validate(),"REPAIR94-STO-002");
Reject(()=>HourlyStorageProductionRuntime.Step(plant,resolved,new(55),null,1,0,1,40),"REPAIR94-DISPATCH-008");
Reject(()=>TankInTankDispatchRuntime.ExecuteSeries(plant,resolved,Array.Empty<TankInTankDispatchRuntime.DemandStep>()),"REPAIR94-DISPATCH-006");
var random=new Random(943);
var seriesInput=new List<TankInTankDispatchRuntime.DemandStep>();
for(var i=0;i<1500;i++)
{
    double hours=0.1+random.NextDouble()*3;
    double initialOuter=20+random.NextDouble()*65;
    double initialDhw=10+random.NextDouble()*75;
    double ambient=15+random.NextDouble()*30;
    var caseD=d with {Outer=outer with{AmbientTemperatureCelsius=ambient}};
    var volume=random.NextDouble()*300;
    var request=new TankInTankRuntime.Request(hours,random.NextDouble()*13,
        random.NextDouble()*9,25+random.NextDouble()*22,volume,5+random.NextDouble()*15,48);
    // Reject physically inconsistent request output threshold vs cold temperature (not used in this distribution).
    var got=TankInTankRuntime.Step(caseD,new(initialOuter,initialDhw),request);
    Near(got.AcceptedGeneratorChargeKwh-got.DeliveredHeatingKwh-got.DhwDrawEnergyKwh-
         got.OuterAmbientExchangeKwh,got.DeltaStoredKwh,"randomized conservation");
    Near(got.UnmetHeatingKwh+got.DeliveredHeatingKwh,request.HeatingCircuitHeatRequestKwh,"heating demanded");
    Near(got.DhwUsefulAtRequiredTemperatureKwh+got.DhwOvertemperatureEnergyKwh+
         got.DhwLowGradeEnergyKwh,got.DhwDrawEnergyKwh,"DHW quality conservation");
    Check(got.DhwUsefulLitres>=-1e-8&&got.DhwUsefulLitres<=volume+1e-8,"DHW useful physical volume");
    Check(double.IsFinite(got.EndState.OuterCelsius)&&double.IsFinite(got.EndState.PotableCelsius),"finite coupled state");
    Check(got.AcceptedGeneratorChargeKwh<=request.AvailableGeneratorHeatKwh+1e-8,"no invented generator charge");
    if(i<120)seriesInput.Add(new(hours,random.NextDouble()*15,request.HeatingCircuitHeatRequestKwh,
        request.HeatingMinimumSupplyCelsius,volume,request.ColdInletCelsius,request.MinimumDhwOutletCelsius));
}
var execution=TankInTankDispatchRuntime.ExecuteSeries(plant,resolved,seriesInput);
Check(execution.Hours.Count==120,"sequence contains 120 physical steps");
Near(execution.GeneratedHeatKwh,execution.DeliveredHeatingKwh+execution.PhysicalDhwWithdrawalKwh+
     execution.AmbientExchangeKwh+execution.DeltaStoredKwh,"one energy ledger 120 steps");
Near(execution.GeneratedHeatKwh,execution.CarrierInputKwh,"electricity carrier assigned once");
Check(execution.DeliveredUsefulDhwKwh>=0,"potable service reported separately");
Check(execution.Hours.Any(h=>h.Tank.DhwDrawEnergyKwh>0),"physical DHW energy used");
var hx=new FiniteHeatExchangerRuntime.Definition(900,0.5,0.4,"EXPLICIT HX");
var indirect=resolved with {Topology=EawResolvedHourlyStorage.TankInTankIndirect,ChargeExchanger=hx};
indirect.Validate();
var first=seriesInput[0];
var stepDirect=TankInTankDispatchRuntime.Step(plant,resolved,new(55,51),null,first);
var stepIndirect=TankInTankDispatchRuntime.Step(plant,indirect,new(55,51),null,first);
Check(stepIndirect.GeneratorRequestKwh<=stepDirect.GeneratorRequestKwh+1e-8,"indirect charging cannot increase accepted energy");
Near(stepIndirect.GeneratedHeatKwh,stepIndirect.Tank.AcceptedGeneratorChargeKwh,"indirect no orphan heat");
// Frozen Zone Manager requires ALL potable properties without fabricated defaults.
var monthly=new EawHeatingStorageData("Buffer",350,"Conditioned",true,null,true,"MONTHLY");
var authored=new EawHeatingSystemData(Array.Empty<ZoneId>(),null,null,monthly,generator,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,true,"TEST");
var settings=new EawPhysicalServiceCustomization("Heating",null,null,null,"ZONE_MANAGER") {
  HeatingStorageLitres=350,HourlyStorageDensityKgPerL=1,HourlyStorageHeatCapacityKwhPerKgKelvin=0.00116,
  HourlyStorageStandbyUaWattsPerKelvin=2.5,HourlyStorageAmbientTemperatureCelsius=18,
  HourlyStorageMinimumTemperatureCelsius=20,HourlyStorageMaximumTemperatureCelsius=85,
  HourlyStorageInitialTemperatureCelsius=55,HourlyStorageChargeTargetTemperatureCelsius=68,
  HourlyStorageChargeSourceTemperatureCelsius=72,HourlyStorageMaximumChargePowerKilowatts=14,
  HourlyStorageMaximumDischargePowerKilowatts=15,HourlyStorageMode=EawResolvedHourlyStorage.TankInTankDirect,
  HourlyDhwInnerTankLitres=180,HourlyDhwInnerDensityKgPerL=0.998,
  HourlyDhwInnerHeatCapacityKwhPerKgKelvin=0.001163,HourlyDhwTankWallUaWattsPerKelvin=130,
  HourlyDhwInnerInitialTemperatureCelsius=51,
  HourlyDhwColdInletCelsius=10,HourlyDhwRequiredOutletCelsius=50};
var frozen=HourlyStorageResolver.Resolve(settings,authored)!;
Near(frozen.TankInTank!.VolumeLitres,180,"typed frozen potable inventory");
Near(frozen.DhwDemand!.ColdInletCelsius,10,"frozen DHW potable inlet temperature");
Near(frozen.DhwDemand.RequiredOutletCelsius,50,"frozen potable service threshold");
Check(frozen.DhwDemand.AuthoredLitresPerStep is null,"absence of authored demand selects normative occupancy fallback");
Reject(()=>HourlyStorageResolver.Resolve(settings with {HourlyDhwColdInletCelsius=null},authored),"REPAIR92-ZM-004");
var withHours=settings with {HourlyDhwAuthored24hDrawLitres=string.Join(",",Enumerable.Repeat("4.25",24))};
var authoredFrozen=HourlyStorageResolver.Resolve(withHours,authored)!;
Check(authoredFrozen.DhwDemand!.AuthoredLitresPerStep!.Count==24,"authored 24h resolved in Zone Manager, frozen to source snapshot");
Near(authoredFrozen.DhwDemand.AuthoredLitresPerStep.Sum(),102,"author litre total not normalized to normative DHW");

Reject(()=>HourlyStorageResolver.Resolve(settings with{HourlyDhwTankWallUaWattsPerKelvin=null},authored),"REPAIR92-ZM-004");
Check((settings with {HourlyDhwTankWallUaWattsPerKelvin=145}).Fingerprint!=settings.Fingerprint,"wall UA invalidates static fingerprint");
var off=settings with {HourlyStorageMode=null};
Check(HourlyStorageResolver.Resolve(off,authored) is null,"explicit OFF disables combined hydraulic route");
// Test actual UI fields, not just record types.
var component=new ZoneManagerComponent();
var building=new BuildingModelSnapshot{ModelId="R94",IsValid=true,Zones=new[]{new ZoneRecord{
    ZoneId="Z01",BuildingId="B",StoreyId="S",FloorAreaM2=100,VolumeM3=300,ExternalKey="Z"}}};
component.TestSolve(new GH_TestDataAccess().WithInput(0,building));
var flags=BindingFlags.NonPublic|BindingFlags.Instance;
void Call(string n,params object?[] args)=>typeof(ZoneManagerComponent).GetMethod(n,flags)!.Invoke(component,args);
Call("SetMode","Systems");Call("ActivateSet","Default");
Call("SetStorageHourlyMode",EawResolvedHourlyStorage.TankInTankDirect);
foreach(var (key,value) in new[]{("HeatingDhwInnerVolume",180d),("HeatingDhwInnerDensity",0.998),
("HeatingDhwInnerCp",0.001163),("HeatingDhwInnerWallUa",130d),("HeatingDhwInnerInitial",51d)})
    Call("SetStorageHourlyNumeric",key,(double?)value);
var sets=(IEnumerable)typeof(ZoneManagerComponent).GetField("_systemSets",flags)!.GetValue(component)!;
var selected=sets.Cast<object>().Single(x=>string.Equals((string)x.GetType().GetProperty("Name")!.GetValue(x)!,"Default",StringComparison.Ordinal));
var typed=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"})!;
Check(typed.HourlyStorageMode==EawResolvedHourlyStorage.TankInTankDirect,"UI mode to frozen type");
Near(typed.HourlyDhwInnerTankLitres!.Value,180,"UI potable volume to typed contract");
Near(typed.HourlyDhwTankWallUaWattsPerKelvin!.Value,130,"UI wall UA to typed contract");
var rows=(IEnumerable)typeof(ZoneManagerComponent).GetMethod("SystemParameters",flags)!
    .Invoke(component,new object[]{"Heating","Storage"})!;
var keys=rows.Cast<object>().Select(x=>(string)x.GetType().GetProperty("Key")!.GetValue(x)!).ToArray();
foreach(var key in new[]{"HeatingDhwInnerVolume","HeatingDhwInnerDensity","HeatingDhwInnerCp","HeatingDhwInnerWallUa","HeatingDhwInnerInitial"})
    Check(keys.Contains(key),"UI contains "+key);
Call("SetStorageHourlyMode","OFF");
var inactive=(EawPhysicalServiceCustomization)typeof(ZoneManagerComponent).GetMethod("PhysicalCustomization",flags)!
    .Invoke(component,new object[]{selected,"Heating"})!;
Check(inactive is null || inactive.HourlyStorageMode is null&&inactive.HourlyDhwInnerTankLitres is null,"inactive potable settings cannot leak");
// Actual ISO 52016 time axis with one initialization hour: only production hours are used.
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
var circuit=new EawResolvedHourlyHeatingCircuit(20,-12,16,40,30,1.3,0,20,"R94_FROZEN_CURVE");
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,0),
    new HourlyGenerationProductionRuntime.WeatherStep(1,-5),
    new HourlyGenerationProductionRuntime.WeatherStep(1,5)};
var potable=new[]{new HourlyGenerationProductionRuntime.PotableDrawStep(20,10,45),
    new HourlyGenerationProductionRuntime.PotableDrawStep(12,11,45)};
var projection=HourlyGenerationProductionRuntime.ProjectCombinedSystem(plant,resolved,new[]{"z"},
    thermal,weather,circuit,potable);
Check(projection.Hours.Count==2,"ISO initialization removed without shifting DHW demand");
Near(projection.GeneratedHeatKwh,projection.DeliveredHeatingKwh+
     projection.PhysicalDhwWithdrawalKwh+projection.AmbientExchangeKwh+
     projection.DeltaStoredKwh,"projected source-owned generator DHW ledger");
Reject(()=>HourlyGenerationProductionRuntime.ProjectCombinedSystem(plant,resolved,new[]{"z"},
     thermal,weather,circuit,potable.Take(1).ToArray()),"REPAIR94-PROD-005");
Reject(()=>HourlyGenerationProductionRuntime.ProjectSystem("S",plant,new[]{"z"},
     thermal,weather,40,circuit,resolved),"REPAIR94-PROD-006");
// Native Rhino8 Grasshopper serialization of new keys is source-gated; Linux GH stubs cannot execute it.
Console.WriteLine($"REPAIR9.4 TANK_IN_TANK TESTS PASS: {count}/{count}");
