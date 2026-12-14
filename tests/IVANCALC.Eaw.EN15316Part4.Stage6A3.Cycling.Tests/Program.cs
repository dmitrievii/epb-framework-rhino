using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
var checks=0;
void Pass(bool ok,string name){checks++;if(!ok)throw new Exception("FAIL "+name);Console.WriteLine("PASS "+name);}
void Near(double a,double b,string name){Pass(Math.Abs(a-b)<1e-9*Math.Max(1,Math.Abs(b)),name);}
void Reject(Action a,string code,string name){bool reject=false;try{a();}catch(InvalidOperationException e){reject=e.Message.Contains(code,StringComparison.Ordinal);}Pass(reject,name);}
var off=new EawEn15316Part4BoilerOffState(.2,.01,.1,.2,.3,"MEASUREMENT:OFF_STATE_FIXTURE");
var schedule=new[]{
 new EawEn15316Part4BoilerOperationHour(0,.5,.5,5,5,"MEASUREMENT:RUN-1"),
 new EawEn15316Part4BoilerOperationHour(1,0,1,5,4.801,"MEASUREMENT:RUN-2")};
var p=new EawEn15316Part4NumericalParameters(.3,.15,.5,1,.02,.04,.06,.25,.4,.3,
 "EXPLICIT_ON_OFF_WITH_STORAGE","PRODUCT:BOILER_FIXTURE") {OffState=off,OperationHours=schedule};
var author=new EawEn15316Part4BoilerAuthoring(EawEn15316Part4BoilerDataRoute.ProductValues,
 "NaturalGas","BOILER","BURNER","CONTROL","HYDRAULICS","BOILER_ROOM",
 "PRODUCT:BOILER_FIXTURE",false,new[]{"BURNER-FAN-01"},Array.Empty<string>(),
 "ZONE_MANAGER:EXPLICIT_CYCLING_FIXTURE") {Numerical=p};
var source=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,15,true,
 "GAS_BOILER",null,"BOILER_ROOM",null,null,null,null,null,null,new H5056SystemOverrides(),true,
 "ZONE_MANAGER:EXPLICIT_CYCLING_FIXTURE") {En15316Part4BoilerAuthoring=author,
 MinimumContinuousModulationFraction=.2};
var plant=UniversalGenerationRuntime.Resolve(source);
var frozen=plant.Generators.Single().En15316Part4Boiler!;
Pass(frozen.Numerical is not null && frozen.Numerical.OperationHours.Count==2,"frozen source schedule retained");
Pass(!ReferenceEquals(frozen.Numerical!.OperationHours,p.OperationHours),"authoring schedule copied, not referenced");
var h0=En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,0,4.4005,1,.2,schedule[0]);
var h1=En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,1,0,1,.2,schedule[1]);
Near(h0.LoadFraction,.6,"actual burner load determined from ON duty, not mean hourly demand");
Near(h0.BurnerOnHours,.5,"burner on is one half-hour");
Near(h0.BurnerOffHours,.5,"burner off is one half-hour");
Near(h0.OffThermalLossKilowattHours!.Value,.1,"OFF thermal loss integrated by OFF duty");
Near(h0.OffAuxiliaryElectricityKilowattHours!.Value,.005,"OFF auxiliary electricity integrated by OFF duty");
Near(h0.ThermalLossKilowattHours!.Value,(.5+(.6-.3)/.7*.5)*.5+.1,"ON and OFF thermal losses add once");
Near(h0.AuxiliaryElectricityKilowattHours!.Value,(.04+(.6-.3)/.7*.02)*.5+.005,"ON and OFF auxiliaries add once");
Near(h0.FirstLawResidualKilowattHours!.Value,0,"ON/OFF first law");
Near(h1.FuelInputKilowattHours!.Value,0,"pure OFF hour consumes no fuel");
Near(h1.BoilerInternalEnergyChangeKilowattHours,-.199,"OFF state depletes stored energy");
Near(h1.FirstLawResidualKilowattHours!.Value,0,"pure OFF first law");
Near(h1.RecoverableRoomHeatKilowattHours!.Value,.2*.3+.01*.2,"OFF room heat from correct bounded energy");
Near(h0.FuelInputKilowattHours!.Value,4.5+h0.ThermalLossKilowattHours!.Value-.1-
       ((.04+(.6-.3)/.7*.02)*.5*.25),"fuel respects ON medium electricity offset only");
Reject(()=>En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,0,4.4005,2,.2,schedule[0]),"EN4-6A3-003","duty must equal interval");
Reject(()=>En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,1,1,1,.2,schedule[1]),"EN4-6A3-005","no output from fuel-free OFF hour");
Reject(()=>En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,0,8,1,.2,schedule[0]),"EN4-6A3-007","ON power cannot exceed generator rating");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(p with{OperationHours=new[]{schedule[0],schedule[1] with{StoredHeatAtStartKilowattHours=4}}}),"EN4-6A1-051","cross-hour boiler storage continuity");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(p with{OffState=off with{AuxiliaryHeatToMediumFraction=.8,AuxiliaryHeatToConditionedRoomFraction=.7}}),"EN4-6A1-053","OFF auxiliary energy cannot be double recovered");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(p with{OffState=null}),"EN4-6A1-049","OFF data required");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(p with{OperationHours=Array.Empty<EawEn15316Part4BoilerOperationHour>()}),"EN4-6A1-049","ON/OFF schedule required");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(p with{OperationHours=new[]{schedule[1],schedule[0]}}),"EN4-6A1-050","hour index must match sequence");
var invalidMode=p with{FiringOperationMode="CONTINUOUS_MODULATION_ONLY"};
Reject(()=>En15316Part4BoilerContractRuntime.ValidateNumerical(invalidMode),"EN4-6A1-048","cannot silently switch to continuous with cycling data");
var changedSource=source with{En15316Part4BoilerAuthoring=author with{Numerical=p with {OperationHours=new[]{schedule[0],schedule[1] with {StoredHeatAtEndKilowattHours=4.7}}}}};
var data=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,
 changedSource,null,Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,"fixture")
 {ResolvedGenerationPlant=plant};
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem{Data=data}}}),"EN4-6A1-033","stale frozen operating schedule must be caught");
var correctData=data with{Generator=source};
var systems=new EawBuildingSystems {Heating=new[]{new EawHeatingSystem{Data=correctData}}};
EawHourlyGenerationResult Hourly(double heatKwh) => new(
 new[]{new EawHourlyGeneratorEnergy("G1",H5056EnergyCarrier.NaturalGas,heatKwh,0,heatKwh,0,0,null,null,15,"COMMITTED")},
 heatKwh,0,0,0,new EawHourlyGenerationState(true,1),"Single","fixture");
var production=new HourlyGenerationProductionRuntime.PlantRun("HeatingSystem-1",new[]{"ZONE-A"},new[]{Hourly(4.4005),Hourly(0)},4.4005,4.4005,0,4.4005);
var projection=new HourlyGenerationProductionRuntime.Projection("OK",new[]{production},Array.Empty<string>(),"fixture");
var weather=new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,15),new HourlyGenerationProductionRuntime.WeatherStep(1,15)};
var audit=En15316Part4BoilerPhysicalRuntime.Audit(systems,projection,weather,0);
Pass(audit.Status=="PHYSICAL_LEDGER_VERIFIED_NO_POSTING" && audit.CalculatedHours==2 && audit.HeldHours==0,"fully specified schedule may cover zero-output hours");
Near(audit.Plants[0].CalculatedFuelKilowattHours,h0.FuelInputKilowattHours!.Value,"no phantom standby fuel");
Near(audit.Plants[0].BoilerInternalEnergyChangeKilowattHours,-.199,"telescope of internal energy across hours");
Reject(()=>En15316Part4BoilerPhysicalRuntime.Audit(systems,projection,
 new[]{weather[0]},0),"EN4-6A2-020","run time base mismatch rejected");
var mon=En15316Part4BoilerMonthlyRuntime.Aggregate(audit,new[]{1,2},0,2);
Pass(mon.Generators.Count==1 && mon.Comparisons.Count==0,"one source boiler, no phantom normative posting");
Near(mon.Generators[0].Months[0].FuelInputKwh,h0.FuelInputKilowattHours!.Value,"JAN source fuel from same committed hours");
Near(mon.Generators[0].Months[1].FuelInputKwh,0,"FEB zero fuel for real OFF-only interval");
Near(mon.Generators[0].Months[1].InternalEnergyChangeKwh,-.199,"OFF internal storage delta in correct calendar month");
Near(mon.Generators[0].Months[0].FirstLawResidualKwh,0,"monthly first law Jan");
Near(mon.Generators[0].Months[1].FirstLawResidualKwh,0,"monthly first law Feb");
Pass(mon.Generators[0].Months[0].Complete && mon.Generators[0].Months[1].Complete,"covered months calculated");
Pass(!mon.Generators[0].Months[2].Complete,"missing calendar month cannot be certified as zero demand");
Reject(()=>En15316Part4BoilerMonthlyRuntime.Aggregate(audit,new[]{1,13},0,2),"EN4-6A3-100","calendar month range must be verified");
Reject(()=>En15316Part4BoilerMonthlyRuntime.Aggregate(audit,new[]{1,2},1,2),"EN4-6A3-100","calendar time axis must match heating axis");
Reject(()=>new EawEn15316Part4NationalRowBinding("","HeatingSystem-1","G1","GENERATOR_FUEL","x","y","ZONE_MANAGER:TEST").Validate(),"EN4-6A3-115","no invented normative scenario identity");
var fullHours=Enumerable.Range(0,12).Select(i=>h0 with{HourIndex=i}).ToArray();
var fullPlant=new En15316Part4BoilerPhysicalRuntime.Plant("HeatingSystem-1","G1",
    "ALL_COMMITTED_HOURS_CALCULATED",fullHours,h0.FuelInputKilowattHours!.Value*12,
    h0.AuxiliaryElectricityKilowattHours!.Value*12,0,"PRODUCT:BOILER_FIXTURE");
var fullPhysical=new En15316Part4BoilerPhysicalRuntime.Result("PHYSICAL_LEDGER_VERIFIED_NO_POSTING",
    new[]{fullPlant},12,0,"fixture");
var yearMonths=Enumerable.Range(1,12).ToArray();
var fuelRow=new EawCarrierLedgerRowData("{FUEL;SPACE;G1}",
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyCarrier.GaseousFossil,
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyUse.SpaceHeating,
    false,"GENERATOR:HeatingSystem-1/G1:GENERATOR_FUEL",
    Enumerable.Repeat(h0.FuelInputKilowattHours!.Value,12).ToArray());
var auxRow=new EawCarrierLedgerRowData("{ELEC;HEAT_AUX;G1}",
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyCarrier.Electricity,
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EnergyUse.HeatingAuxiliary,
    false,"GENERATOR:HeatingSystem-1/G1:GENERATOR_AUXILIARY",
    Enumerable.Repeat(h0.AuxiliaryElectricityKilowattHours!.Value,12).ToArray());
var scenario=new EawScenarioResultData("Real_SK",
    IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ScenarioKind.RealSiteClimate,
    true,"",100,new Dictionary<string,EawMetricSeriesData>(),
    new[]{fuelRow,auxRow},Array.Empty<EawRequirementCheckData>(),true,"fixture");
var bFuel=new EawEn15316Part4NationalRowBinding("Real_SK","HeatingSystem-1","G1",
    "GENERATOR_FUEL",fuelRow.Path,fuelRow.SourceId,"ZONE_MANAGER:VERIFIED_FUEL_COMPONENT");
var bAux=new EawEn15316Part4NationalRowBinding("Real_SK","HeatingSystem-1","G1",
    "GENERATOR_AUXILIARY",auxRow.Path,auxRow.SourceId,"ZONE_MANAGER:VERIFIED_AUX_COMPONENT");
var matched=En15316Part4BoilerMonthlyRuntime.Aggregate(fullPhysical,yearMonths,0,12,
    new[]{scenario},new[]{bFuel,bAux});
Pass(matched.Generators[0].Months.All(m=>m.Complete),"full 12-month physical completeness explicit");
Pass(matched.Comparisons.Count==2&&matched.Comparisons.All(m=>m.Status.StartsWith("EXACT_")),
    "fuel and generator auxiliary native rows matched once each");
Pass(matched.Status=="PHYSICAL_AND_EXPLICIT_NATIVE_ROWS_MATCHED_NONADDITIVE","matching does not repost fuel or electricity");
var alteredScenario=scenario with{CarrierLedger=new[]{fuelRow with{Values=Enumerable.Range(0,12)
    .Select(i=>i==4?h0.FuelInputKilowattHours!.Value+.1:h0.FuelInputKilowattHours!.Value).ToArray()},auxRow}};
var unmatched=En15316Part4BoilerMonthlyRuntime.Aggregate(fullPhysical,yearMonths,0,12,
    new[]{alteredScenario},new[]{bFuel,bAux});
Pass(unmatched.Comparisons.Count(c=>c.Status.StartsWith("NOT_MATCHED"))==1,
    "national monthly mismatch NOT accepted as matching annual evidence");
Reject(()=>En15316Part4BoilerMonthlyRuntime.Aggregate(fullPhysical,yearMonths,0,12,
    new[]{scenario},new[]{bFuel,bFuel}),"EN4-6A3-104","duplicate normative fuel posting claim rejected");
Reject(()=>En15316Part4BoilerMonthlyRuntime.Aggregate(fullPhysical,yearMonths,0,12,
    new[]{scenario},new[]{bFuel with{NormativeSourceId="GENERATOR:UNVERIFIED"}}),"EN4-6A3-115",
    "no arbitrary aggregate row may claim unique generator identity");
var offWithoutMinimum=En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,1,0,1,null,schedule[1]);
Pass(offWithoutMinimum.Status=="CALCULATED_EXPLICIT_OFF_STATE" && offWithoutMinimum.FuelInputKilowattHours==0,
    "OFF-only interval does not need an unknown minimum burner modulation rate");
var missingRun=new En15316Part4BoilerPhysicalRuntime.Result("PARTIAL_HOLD_NO_POSTING",
    new[]{new En15316Part4BoilerPhysicalRuntime.Plant("HeatingSystem-1","G1",
        "HOLD_NO_HOURLY_GENERATION",Array.Empty<En15316Part4BoilerPhysicalRuntime.Hour>(),0,0,0,"fixture")},
    0,0,"fixture");
var missingMonth=En15316Part4BoilerMonthlyRuntime.Aggregate(missingRun,new[]{1,2},0,2);
Pass(missingMonth.Generators.Count==1 && missingMonth.Generators[0].Months.All(x=>!x.Complete),
    "missing hourly dispatch never becomes a zero-fuel completed national year");
Reject(()=>En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,0,4.4005,1,.2,
    schedule[0] with { BurnerOffHours=double.NaN }),"EN4-6A3-003",
    "non-finite burner OFF duty rejected even in direct StepExplicit call");
Reject(()=>En15316Part4BoilerPhysicalRuntime.StepExplicit(frozen,0,4.4005,1,.2,
    schedule[0] with { StoredHeatAtEndKilowattHours=double.PositiveInfinity }),"EN4-6A3-003",
    "non-finite boiler thermal-storage state rejected");
Console.WriteLine($"Stage6A3 cycling and monthly boiler: {checks}/{checks} PASS");
