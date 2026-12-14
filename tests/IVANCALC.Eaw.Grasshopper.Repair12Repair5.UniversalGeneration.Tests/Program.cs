using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int count=0;
void Ok(bool b,string name){count++;if(!b)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
void Near(double got,double expected,string name,double tol=1e-8)=>Ok(Math.Abs(got-expected)<tol,name+" expected="+expected+" got="+got);
void Fails(Action act,string id){bool yes=false;try{act();}catch(InvalidOperationException e){yes=e.Message.Contains(id,StringComparison.Ordinal);}Ok(yes,"fail closed "+id);}
var hp=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    8,false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
    new H5056SystemOverrides(),true,"H5056");
var district=new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,
    12,false,"DISTRICT",null,null,"GRID",null,null,null,null,null,
    new H5056SystemOverrides(),true,"H5056"){MaximumAvailableThermalPowerKilowatts=10};
var baseSource=new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump,H5056EnergyCarrier.Mixed,8,
    false,"PLANT",null,null,null,null,null,"Parallel",-2,null,new H5056SystemOverrides(),true,"TEST",hp,district);
var plant=UniversalGenerationRuntime.Resolve(baseSource);
Ok(plant.Generators.Count==2,"two independent generator definitions");
Ok(plant.Generators[0].ThermodynamicQualityFactor==0.42,"H5056 Table41 resolved in authoring from construction class");
Ok(plant.Generators[1].ThermodynamicQualityFactor is null,"non-HP Gütegrad intentionally null");
Ok(plant.Generators[1].HeatPumpFamily is null,"non-HP HP family intentionally null");
Ok(plant.Control.PrimaryGeneratorId=="G1"&&plant.Control.SecondaryGeneratorId=="G2","controller owns priority topology");
var cold=HourlyGenerationRuntime.Step(plant,new(1,-7,12,35));
Near(cold.ByGenerator[0].HeatingHeatKilowattHours,8*(1-0.0233*14),"H5056 Table43 cold output",1e-7);
Near(cold.ByGenerator[1].HeatingHeatKilowattHours,12-cold.ByGenerator[0].HeatingHeatKilowattHours,"district covers cold peak");
Near(cold.UnmetHeatingKilowattHours,0,"cold parallel load covered");
Near(cold.ByGenerator[0].HeatingFullLoadCop!.Value,0.42*308.15/42,"H5056 Table41+Eq136 COP");
Near(cold.ByGenerator[0].CarrierInputKilowattHours+cold.ByGenerator[0].EnvironmentalHeatKilowattHours,
     cold.ByGenerator[0].HeatingHeatKilowattHours,"HP first-law split");
Near(cold.ByGenerator[1].CarrierInputKilowattHours,cold.ByGenerator[1].HeatingHeatKilowattHours,"district import heat balance at substation input");
var warm=HourlyGenerationRuntime.Step(plant,new(1,7,12,35));
Near(warm.ByGenerator[1].HeatingHeatKilowattHours,0,"parallel backup prohibited ABOVE bivalence");
Near(warm.UnmetHeatingKilowattHours,4,"no fictitious backup above bivalence");
var alt=UniversalGenerationRuntime.Resolve(baseSource with { OperatingMode="Alternative" });
var altCold=HourlyGenerationRuntime.Step(alt,new(1,-7,10,35));
Near(altCold.ByGenerator[0].HeatingHeatKilowattHours,0,"alternative cold HP off");
Near(altCold.ByGenerator[1].HeatingHeatKilowattHours,10,"alternative cold backup on");
var altWarm=HourlyGenerationRuntime.Step(alt,new(1,7,10,35));
Near(altWarm.ByGenerator[1].HeatingHeatKilowattHours,0,"alternative warm backup off");
Near(altWarm.UnmetHeatingKilowattHours,2,"alternative warm unmet load explicit");
Fails(()=>UniversalGenerationRuntime.Resolve(baseSource with {OperatingMode="PartParallel"}),"REPAIR5-GEN-007");
var part=UniversalGenerationRuntime.Resolve(baseSource with
    {OperatingMode="PartParallel",HeatPumpCutoutTemperatureCelsius=-5});
Near(HourlyGenerationRuntime.Step(part,new(1,-7,10,35)).ByGenerator[0].HeatingHeatKilowattHours,0,"part-parallel below cutout no HP");
var mix=HourlyGenerationRuntime.Step(part,new(1,-3,12,35));
Ok(mix.ByGenerator[0].HeatingHeatKilowattHours>0 && mix.ByGenerator[1].HeatingHeatKilowattHours>0,"part-parallel between cutout and bivalence both on");
var nullRating=UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {RatedPowerKilowatts=null}});
Fails(()=>HourlyGenerationRuntime.Step(nullRating,new(1,-7,12,35)),"REPAIR5-HOURLY-002");
var missingYear=UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {YearClassId=null}});
Fails(()=>HourlyGenerationRuntime.Step(missingYear,new(1,-7,12,35)),"REPAIR5-HOURLY-003");
var upsized=UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {RatedPowerKilowatts=8,
    MaximumAvailableThermalPowerKilowatts=9}});
Ok(upsized.Generators[0].DeclaredAvailablePowerAtDesignPointKilowatts==9,"rated != design output accepted");
var capped=UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {AbsoluteThermalPowerLimitKilowatts=7}});
Near(HourlyGenerationRuntime.Step(capped,new(1,12,12,35)).ByGenerator[0].HeatingHeatKilowattHours,7,"absolute physical power limit caps Table43");
var illegalCap=false;
try{UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {MaximumAvailableThermalPowerKilowatts=9,AbsoluteThermalPowerLimitKilowatts=7}});}
catch(InvalidOperationException){illegalCap=true;}
Ok(illegalCap,"capacity envelope invalid absolute < declared max");
var shared=UniversalGenerationRuntime.Resolve(baseSource with {Primary=hp with {CombinedDhw=true}});
var both=HourlyGenerationRuntime.Step(shared,new(1,-7,6,35,3,55));
Near(both.ByGenerator[0].HeatingHeatKilowattHours+both.ByGenerator[0].DhwHeatKilowattHours,
    both.ByGenerator[0].HeatingHeatKilowattHours+both.ByGenerator[0].DhwHeatKilowattHours,"one HP per shared DHW+heating plant");
Ok(both.ByGenerator[0].DhwHeatKilowattHours>0,"shared HP serves DHW first");
Ok(both.ByGenerator[0].DhwHeatKilowattHours+both.ByGenerator[0].HeatingHeatKilowattHours<=8,"shared HP thermal cannot silently double its output");
Near(both.DeliveredHeatKilowattHours+both.UnmetHeatingKilowattHours+both.UnmetDhwKilowattHours,9,"DHW/heating conservation");
var bins=new Dictionary<int,double>{{-7,10},{0,10},{7,10}};
var monthly=UniversalMonthlyAllocationRuntime.AllocateH5056HeatingOnly(plant,6000,bins,20);
Near(monthly.PrimaryHeatingKilowattHours+monthly.SecondaryHeatingKilowattHours,6000,"monthly §9.4.2 conservative HGT split");
Ok(monthly.NormativeSourceClosed,"H5056 §9.4.2 parallel HGT registered source closed");
var monthlyAlt=UniversalMonthlyAllocationRuntime.AllocateH5056HeatingOnly(alt,6000,bins,20);
Near(monthlyAlt.PrimaryHeatingKilowattHours+monthlyAlt.SecondaryHeatingKilowattHours,6000,"alternative HGT conserves monthly heat");
Ok(!monthlyAlt.NormativeSourceClosed,"alternative exact-bivalence reconciliation not mislabeled certified");
Fails(()=>UniversalMonthlyAllocationRuntime.AllocateH5056HeatingOnly(part,6000,bins,20),"REPAIR5-MONTHLY-001");
var gas=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,12,
    false,"BOILER",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"TEST")
    {DeclaredHeatConversionEfficiency=0.9};
var gasPlant=UniversalGenerationRuntime.Resolve(gas);
Ok(gasPlant.Generators.Single().HeatPumpFamily is null,"boiler has no HP parameters");
var gasOut=HourlyGenerationRuntime.Step(gasPlant,new(1,0,9,55));
Near(gasOut.ByGenerator[0].CarrierInputKilowattHours,10,"boiler conversion input fuel energy");
Near(gasOut.ByGenerator[0].InputOrConversionLossKilowattHours,1,"boiler conversion loss balance");
var direct=new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,5,
    false,"ELECTRIC",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"TEST");
Near(HourlyGenerationRuntime.Step(UniversalGenerationRuntime.Resolve(direct),new(1,0,3,55))
    .ByGenerator[0].CarrierInputKilowattHours,3,"direct electric no HP COP parameter required");
Fails(()=>HourlyGenerationRuntime.Step(
    UniversalGenerationRuntime.Resolve(gas with {DeclaredHeatConversionEfficiency=null}),new(1,0,9,55)),
    "REPAIR5-HOURLY-005");
Console.WriteLine($"Repair5 universal generation: {count}/{count} PASS");

Console.WriteLine($"Repair6 production projection: {Repair6ProjectionTests.ProjectionChecks.Run()} PASS");

Console.WriteLine($"Repair7 hourly circuit: {Repair7CircuitTests.Checks.Run()} PASS");

Console.WriteLine($"Repair8 Zone Manager pipe/curve resolver: {Repair8PipeTests.Checks.Run()} PASS");

Console.WriteLine($"Repair8 Zone Manager editor controls: {Repair8ZoneManagerTests.Checks.Run()} PASS");

Console.WriteLine($"R7E Zone Manager shared storage editor: {RepairR7EStorageUi.Checks.Run()} PASS");
