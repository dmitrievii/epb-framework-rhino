using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int count=0;
void Pass(bool check,string description)
{
    count++;
    if(!check)throw new InvalidOperationException($"TEST {count} FAILED: {description}");
    Console.WriteLine($"PASS {count}: {description}");
}
void Almost(double a,double b,string description)=>Pass(double.IsFinite(a)&&Math.Abs(a-b)<1e-8,description);
void Reject(Action op,string error)
{
    bool caught=false;
    try{op();}catch(InvalidOperationException ex){caught=ex.Message.StartsWith($"EN4-6B3-{error}:",StringComparison.Ordinal);}
    Pass(caught,$"rejected {error}");
}
const string reference="PRODUCT:HP_G1/EN14511_SOURCE_SINK_MAP";
var map=new EawEn15316Part42PerformanceMap(
    new[]{new EawEn15316Part42MapPoint(0,30,3,8),
          new EawEn15316Part42MapPoint(10,30,5,12),
          new EawEn15316Part42MapPoint(0,50,2,6),
          new EawEn15316Part42MapPoint(10,50,4,10)},
    0.4,0.85,0.15,"COMPRESSOR_ELECTRICITY_ONLY",reference)
    {MinimumContinuousFactorEvidenceReference="MEASUREMENT:HP_G1/PART_LOAD",
     AuxiliaryPowerEvidenceReference="PRODUCT:HP_G1/FAN"};
var frozenHp=new EawEn15316Part42FrozenHeatPump("G1",H5056GeneratorKind.HeatPump,
    H5056EnergyCarrier.Electricity,12,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
    "OutdoorAir","Water",EawEn15316Part42Method.MethodA,
    EawEn15316Part42PerformanceSource.ManufacturerEN14511,
    "HP_TYPE_AIR_WATER","HP_USE_ALL","HP_FUEL_EL",
    "CLIMATE:CALCULATE_PREPARED_WEATHER/AIR_TEMPERATURE",
    "HEATING_CURVE:HEATING:0/SINK",null,reference,false,
    new[]{"COMPRESSOR_G1","FAN_G1"},new[]{"PUMP_DIST"},"ZONE_MANAGER:HP")
    {PerformanceMap=map};
var gen1=new EawUniversalGenerator("G1",H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    12,null,null,0.4,0.5,null,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
    "From2025","OutdoorAir","Water",true,false,"G1:FREEZE") {En15316Part42HeatPump=frozenHp};
var gen2=new EawUniversalGenerator("G2",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
    8,null,null,null,null,0.8,null,"From2025",null,"Water",true,false,"G2:FREEZE");
var plant=new EawUniversalGenerationPlant(new[]{gen1,gen2},
    new EawUniversalGenerationControl("Parallel","G1","G2",2,null),"ZONE_MANAGER:FROZEN");
var hpSeries=En15316Part42HeatPumpNumericalRuntime.EvaluateMethodA(frozenHp,
    new[]{(6.3,1d,(double?)5,(double?)40)});
Pass(hpSeries.CalculatedPoints==1,"HP numerical point complete");
var e1=new EawHourlyGeneratorEnergy("G1",H5056EnergyCarrier.Electricity,
    6.3,0,2.4,3.9,0,3.5,null,9,"EXISTING_HP_DISPATCH");
var e2=new EawHourlyGeneratorEnergy("G2",H5056EnergyCarrier.NaturalGas,
    3,0,3.75,0,0.75,null,null,8,"EXISTING_BOILER_DISPATCH");
var hour=new EawHourlyGenerationResult(new[]{e1,e2},9.3,0,0,0,
    new EawHourlyGenerationState(true,1),"Parallel","EXISTING_DISPATCH");
var run=new HourlyGenerationProductionRuntime.PlantRun("HeatingSystem-1",
    new[]{"Z1"},new[]{hour},9.3,9.3,0,6.15);
var p=En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,hpSeries);
Pass(p.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY","bivalent physical audit complete");
Pass(p.HeatPumpGeneratorId=="G1" && p.BackupGeneratorId=="G2","canonical generator identities preserved");
Almost(p.HeatPumpUsefulHeatKwh,6.3,"HP output counted once");
Almost(p.BackupUsefulHeatKwh,3,"backup output counted once");
Almost(p.BackupCarrierInputKwh,3.75,"backup carrier remains independently owned");
Almost(p.BackupInputOrConversionLossKwh,0.75,"backup physical conversion losses unchanged");
Almost(p.HeatPumpSourceHeatKwh!.Value+p.HeatPumpCompressorElectricityKwh!.Value,6.3,
    "HP compressor plus source equals HP heat");
Almost(p.HeatPumpAuxiliaryElectricityKwh!.Value,0.15,"generator auxiliary owned once");
Almost(p.Hours[0].DispatchResidualKwh,0,"parallel dispatcher energy balanced");
Pass(p.Boundary.Contains("NO_H5056_H5050_POSTING"),"no second national energy posting");
var authoredHp=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    12,false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
    new H5056SystemOverrides(),true,"FIXTURE:HP");
var result=En15316Part42BivalentHourlyRuntime.FromCalculate(
    new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {Data=
        new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),
            null,null,null,authoredHp,null,Array.Empty<H5056HeatingDhwDefinition>(),
            H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,"fixture")
            {ResolvedGenerationPlant=plant}}}},
    new HourlyGenerationProductionRuntime.Projection("PHYSICAL",new[]{run},Array.Empty<string>(),"DISPATCH"),
    new En15316Part42HeatPumpNumericalRuntime.Result("COMPLETE",
        new[]{new En15316Part42HeatPumpNumericalRuntime.PlantResult("HeatingSystem-1","G1",
            hpSeries.Status,hpSeries,reference)},1,0,"PHYSICAL"));
Pass(result.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY","Calculate physical bivalent result complete");
Pass(result.Plants.Count==1,"Calculate has exactly one plant result");
// Physical validation must not claim completeness when no HP performance exists.
var held=hpSeries with {Status="HOLD_INCOMPLETE_PERFORMANCE",
    Points=new[]{hpSeries.Points[0] with {Status="HOLD_CYCLING_UNVERIFIED",
      CompressorElectricityKilowattHours=null,SourceHeatKilowattHours=null,GeneratorAuxiliaryElectricityKilowattHours=null}}};
var heldPlant=En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,held);
Pass(heldPlant.Status=="HOLD_INCOMPLETE_HP_PERFORMANCE","held HP disables total annual electricity");
Pass(heldPlant.HeatPumpCompressorElectricityKwh is null && heldPlant.HeatPumpSourceHeatKwh is null,
    "no partial annual energy published as complete");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,
    hpSeries with {GeneratorId="OTHER"}),"002");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,
    hpSeries with {Points=Array.Empty<En15316Part42HeatPumpNumericalRuntime.PointResult>()}),"004");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,
    hpSeries with {Points=new[]{hpSeries.Points[0] with {IntervalIndex=2}}}),"007");
HourlyGenerationProductionRuntime.PlantRun Change(EawHourlyGenerationResult v)=>
    run with {Hours=new[]{v}};
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {HeatingDemandKilowattHours=-1}),hpSeries),"008");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e1,e1,e2}}),hpSeries),"009");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e1,e2 with {GeneratorId="G3"}}}),hpSeries),"010");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e2}}),hpSeries),"011");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e1,e2 with {CarrierInputKilowattHours=-1}}}),hpSeries),"012");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e1 with{DhwHeatKilowattHours=1},e2}}),hpSeries),"013");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {HeatingDemandKilowattHours=10}),hpSeries),"014");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    Change(hour with {ByGenerator=new[]{e1 with{HeatingHeatKilowattHours=5.8},e2},
      HeatingDemandKilowattHours=8.8}),hpSeries),"015");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,
    hpSeries with {Points=new[]{hpSeries.Points[0] with{SourceHeatKilowattHours=null}}}),"016");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,run,
    hpSeries with {Points=new[]{hpSeries.Points[0] with{SourceHeatKilowattHours=0}}}),"017");
var originalWeather=new HourlyGenerationProductionRuntime.WeatherStep(1,-5);
var data=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),
            null,null,null,authoredHp,null,Array.Empty<H5056HeatingDhwDefinition>(),
            H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,"fixture")
    {ResolvedGenerationPlant=plant,
     ResolvedHourlyHeatingCircuit=new EawResolvedHourlyHeatingCircuit(20,-10,16,45,35,1.25,null,null,"ZONE_MANAGER:HEATING:0/CURVE")};
var systems=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=data}}};
var circuit=new HourlyHeatingCircuitRuntime.StepResult(5,0.7,40,30,40,30,
    9.3,0,9.3,"FROZEN_H5056_HEATING_CURVE");
var withCircuit=run with {HeatingCircuitHours=new[]{circuit}};
var projection=new HourlyGenerationProductionRuntime.Projection("DISPATCH",
    new[]{withCircuit},Array.Empty<string>(),"EXISTING");
var weather=new[]{originalWeather,new HourlyGenerationProductionRuntime.WeatherStep(1,5)};
var aligned=En15316Part42HeatPumpNumericalRuntime.FromCalculate(systems,projection,weather,1);
Pass(aligned.CalculatedPoints==1 && aligned.Plants.Single().Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY",
    "real HeatingSystem-1 and ISO initialization alignment explicitly verified");
Almost(aligned.Plants.Single().Performance!.Points.Single().ActualSourceCelsius!.Value,5,
    "uses annual weather index not ISO initialization weather");
var unaligned=En15316Part42HeatPumpNumericalRuntime.FromCalculate(systems,projection,weather);
Pass(unaligned.Plants.Single().Status=="HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",
    "no implicit ISO initialization inference");
Pass(En15316Part42HeatPumpNumericalRuntime.FromCalculate(systems,projection,weather,2)
    .Plants.Single().Status=="HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",
    "wrong initialization count rejected");
var tankDefinition=new PhysicalStorageRuntime.Definition(
    1000,1,0.00116,0,20,20,85,20,20,"EXPLICIT_STORAGE_FIXTURE");
var tank=PhysicalStorageRuntime.Step(tankDefinition,
    new PhysicalStorageRuntime.State(40),
    new PhysicalStorageRuntime.Request(1,9.3,5,60,30));
Almost(tank.AcceptedChargeKilowattHours,9.3,"storage accepts generated HP plus boiler heat once");
var storageHour=new HourlyStorageProductionRuntime.Hour(9.3,hour,tank,5,60,30,0);
var storedRun=run with {StorageHours=new[]{storageHour}};
var stored=En15316Part42BivalentHourlyRuntime.AuditPlant(plant,storedRun,hpSeries);
Pass(stored.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY","bivalent source plus storage fully conserved");
Almost(stored.StorageUsefulCircuitKwh!.Value,5,"storage useful discharge separate from generator heat");
Almost(stored.StorageEnergyChangeKwh!.Value,4.3,"storage delta U retains non-dispatched heat");
Almost(stored.Hours[0].StorageResidualKwh!.Value,0,"storage residual zero");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    storedRun with{StorageHours=new[]{storageHour with{Tank=tank with{AcceptedChargeKilowattHours=8}}}},hpSeries),"018");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    storedRun with{StorageHours=new[]{storageHour with{Tank=tank with{DeltaStoredEnergyKilowattHours=0}}}},hpSeries),"019");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    storedRun with{StorageHours=new[]{storageHour with{CoupledEnergyResidualKilowattHours=1}}},hpSeries),"020");
Reject(()=>En15316Part42BivalentHourlyRuntime.AuditPlant(plant,
    storedRun with{StorageHours=Array.Empty<HourlyStorageProductionRuntime.Hour>()},hpSeries),"005");
Console.WriteLine($"STAGE6B3_TESTS_PASS={count}");
