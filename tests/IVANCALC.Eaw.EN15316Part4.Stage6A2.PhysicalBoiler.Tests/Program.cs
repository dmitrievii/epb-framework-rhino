using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var checks=0;
void Pass(bool ok,string name){checks++;if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS "+name);}
void Near(double actual,double expected,string label){Pass(Math.Abs(actual-expected)<=1e-9*Math.Max(1,Math.Abs(expected)),label);}
void Reject(Action action,string code,string label){var bad=false;try{action();}catch(InvalidOperationException e){bad=e.Message.Contains(code,StringComparison.Ordinal);}Pass(bad,label);}
var numeric=new EawEn15316Part4NumericalParameters(.3,.15,.5,1.0,.02,.04,.06,.25,.4,.3,
    "CONTINUOUS_MODULATION_ONLY","STANDARD:EN15316-4-1:2017/ANNEX_B/EXPLICIT_TEST_ROW");
var author=new EawEn15316Part4BoilerAuthoring(EawEn15316Part4BoilerDataRoute.DefaultValues,
    "NaturalGas","BOILER","BURNER","CONTROL","HYDRAULICS","BOILER_ROOM",
    "STANDARD:EN15316-4-1:2017/ANNEX_B/EXPLICIT_TEST_ROW",true,
    new[]{"FAN-01"},new[]{"DIST-PUMP"},"ZONE_MANAGER:EXPLICIT_NUMERIC_FIXTURE") { Numerical=numeric };
var source=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,15,true,
    "GAS_BOILER",null,"BOILER_ROOM",null,null,null,null,null,null,new H5056SystemOverrides(),true,
    "ZONE_MANAGER:EXPLICIT_NUMERIC_FIXTURE") { En15316Part4BoilerAuthoring=author,
        MinimumContinuousModulationFraction=.2 };
var plant=UniversalGenerationRuntime.Resolve(source);
var gen=plant.Generators.Single();
var boiler=gen.En15316Part4Boiler!;
Pass(boiler.Numerical is not null && boiler.GeneratorId==gen.Id,"numeric inputs frozen to canonical GeneratorId");
Pass(boiler.Numerical!.SourceReference==numeric.SourceReference,"evidence route preserved");
var h=En15316Part4BoilerPhysicalRuntime.Step(boiler,17,9,1,.2);
Pass(h.Status=="CALCULATED_CONTINUOUS_MODULATION","positive continuous modulation only");
Near(h.LoadFraction,.6,"load 9/15");
var loss=.5+(.6-.3)/(.7)*(.5);
var aux=.04+(.6-.3)/(.7)*(.02);
Near(h.ThermalLossKilowattHours!.Value,loss,"EN4 eq37-39 power interpolation");
Near(h.AuxiliaryElectricityKilowattHours!.Value,aux,"EN4 eq55-57 auxiliary interpolation");
Near(h.AuxiliaryToMediumKilowattHours!.Value,aux*.25,"only explicit auxiliary medium recovery");
Near(h.RecoverableRoomHeatKilowattHours!.Value,loss*.3+aux*.4,"room recovery not double-counted");
Near(h.FuelInputKilowattHours!.Value,9+loss-aux*.25,"EN4 eq34 fuel heat input");
Near(h.FirstLawResidualKilowattHours!.Value,0,"physical first law closure");
Pass(h.RecoverableRoomHeatKilowattHours<=h.ThermalLossKilowattHours+h.AuxiliaryElectricityKilowattHours-h.AuxiliaryToMediumKilowattHours,"recoverable heat bounded");
var low=En15316Part4BoilerPhysicalRuntime.Step(boiler,18,1,1,.2);
Pass(low.Status=="HOLD_BURNER_CYCLING_TIME_UNKNOWN"&&low.FuelInputKilowattHours is null,"no invented burner cycling duty");
var off=En15316Part4BoilerPhysicalRuntime.Step(boiler,19,0,1,.2);
Pass(off.Status=="HOLD_OFF_TIME_AND_STANDBY_UNKNOWN"&&off.FuelInputKilowattHours is null,"no invented standby loss");
var noMin=En15316Part4BoilerPhysicalRuntime.Step(boiler,20,9,1,null);
Pass(noMin.Status=="HOLD_MINIMUM_MODULATION_UNRESOLVED","no assumed modulation limit");
Reject(()=>En15316Part4BoilerPhysicalRuntime.Step(boiler,1,16,1,.2),"EN4-6A2-004","over-rated generator rejected");
Reject(()=>En15316Part4BoilerPhysicalRuntime.Step(boiler,1,-1,1,.2),"EN4-6A2-002","negative delivered heat rejected");
Reject(()=>En15316Part4BoilerPhysicalRuntime.Step(boiler,1,1,0,.2),"EN4-6A2-002","zero duration rejected");
Near(En15316Part4BoilerPhysicalRuntime.InterpolatedPower(.3,.3,.15,.5,1),.5,"continuous at intermediate endpoint");
Near(En15316Part4BoilerPhysicalRuntime.InterpolatedPower(0,.3,.15,.5,1),.15,"zero endpoint (power only)");
Near(En15316Part4BoilerPhysicalRuntime.InterpolatedPower(1,.3,.15,.5,1),1,"full endpoint");
Reject(()=>En15316Part4BoilerPhysicalRuntime.InterpolatedPower(1.1,.3,.15,.5,1),"EN4-6A2-010","no extrapolation beyond nominal");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(numeric with{AuxiliaryToMediumFraction=.7,AuxiliaryToConditionedRoomFraction=.6}),"EN4-6A1-043","auxiliary heat may not be allocated twice");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(numeric with{FiringOperationMode="CYCLING"}),"EN4-6A1-044","unknown cycling mode prohibited");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(numeric with{CorrectedLossPowerAtFullKilowatts=double.NaN}),"EN4-6A1-041","nonfinite endpoint prohibited");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(numeric with{IntermediateLoadFraction=1}),"EN4-6A1-040","invalid interpolation interval prohibited");
Reject(()=>UniversalGenerationRuntime.Resolve(source with{En15316Part4BoilerAuthoring=author with{Numerical=numeric with{SourceReference="PRODUCT:UNRELATED"}}}),"EN4-6A1-046","route of numerical inputs must match frozen route");
Reject(()=>UniversalGenerationRuntime.Resolve(source with{En15316Part4BoilerAuthoring=author with{GenerationOnlyAuxiliaryDeviceIds=Array.Empty<string>()}}),"EN4-6A1-047","positive boiler auxiliary needs identified device");
var frozenChanged=source with{En15316Part4BoilerAuthoring=author with{Numerical=numeric with{AuxiliaryPowerAtFullKilowatts=.1}}};
var systemData=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,
    frozenChanged,null,Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,"fixture")
    {ResolvedGenerationPlant=plant};
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem{Data=systemData}}}),"EN4-6A1-033","stale numeric input must require re-freeze");
var none=En15316Part4BoilerPhysicalRuntime.Audit(null,
    new HourlyGenerationProductionRuntime.Projection("NONE",Array.Empty<HourlyGenerationProductionRuntime.PlantRun>(),Array.Empty<string>(),""),
    Array.Empty<HourlyGenerationProductionRuntime.WeatherStep>(),0);
Pass(none.Plants.Count==0 && none.Status=="NO_SYSTEMS","no phantom boiler without systems");
var hdata=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,
    source,null,Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,"fixture")
    {ResolvedGenerationPlant=plant};
var actualSystems=new EawBuildingSystems { Heating=new[]{new EawHeatingSystem {Data=hdata}} };
EawHourlyGenerationResult Hourly(double heatKwh) => new(
    new[]{new EawHourlyGeneratorEnergy("G1",H5056EnergyCarrier.NaturalGas,heatKwh,0,heatKwh,0,0,
        null,null,15,"EXPLICIT_TEST_COMMITTED")},heatKwh,0,0,0,new EawHourlyGenerationState(true,1),"Single","fixture");
var results=new[]{Hourly(9),Hourly(0)};
var production=new HourlyGenerationProductionRuntime.PlantRun("HeatingSystem-1",new[]{"ZONE-A"},results,9,9,0,9);
var projection=new HourlyGenerationProductionRuntime.Projection("OK",new[]{production},Array.Empty<string>(),"fixture");
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(4,1),
    new HourlyGenerationProductionRuntime.WeatherStep(1,2),
    new HourlyGenerationProductionRuntime.WeatherStep(1,3)};
var audited=En15316Part4BoilerPhysicalRuntime.Audit(actualSystems,projection,weather,1);
Pass(audited.Plants.Count==1 && audited.HeldHours==1 && audited.CalculatedHours==1,"hourly projection matches frozen boiler with canonical ID");
Pass(audited.Status=="PARTIAL_HOLD_NO_POSTING","unknown standby prevents completed annual boiler ledger");
Near(audited.Plants[0].CalculatedFuelKilowattHours,h.FuelInputKilowattHours!.Value,"only qualified hours enter partial fuel tally");
Pass(audited.Plants[0].Hours[1].Status=="HOLD_OFF_TIME_AND_STANDBY_UNKNOWN","off hour remains explicitly unverified");
Reject(()=>En15316Part4BoilerPhysicalRuntime.Audit(actualSystems,projection,weather,0),
    "EN4-6A2-020","annual weather and initialization count must align");
Pass(audited.Plants[0].Hours[0].DurationHours==1,"initialization interval not substituted as annual hour");
Console.WriteLine($"Stage6A2 physical boiler: {checks}/{checks} PASS");
