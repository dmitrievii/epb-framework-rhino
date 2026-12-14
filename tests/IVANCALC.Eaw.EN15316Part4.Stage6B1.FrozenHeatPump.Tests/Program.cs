using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int checks=0;
void Pass(bool test,string label){checks++;if(!test)throw new InvalidOperationException("FAIL: "+label);Console.WriteLine("PASS "+label);}
void Reject(Action action,string code,string label)
{
    bool caught=false;
    try {action();}
    catch(InvalidOperationException ex) {caught=ex.Message.Contains("EN4-6B1-"+code,StringComparison.Ordinal);}
    Pass(caught,label+" ["+code+"]");
}
EawEn15316Part42HeatPumpAuthoring Author(
    EawEn15316Part42Method method=EawEn15316Part42Method.MethodA,
    EawEn15316Part42PerformanceSource source=EawEn15316Part42PerformanceSource.ManufacturerEN14511) =>new(
    method,source,"HP_TYPE_AIR_WATER","HP_USE_ALL","HP_FUEL_EL",
    "CLIMATE:STATION_A/AIR_TEMPERATURE","HEATING_CURVE:PLANT_A/SINK",
    method==EawEn15316Part42Method.MethodB?"CLIMATE:STATION_A/VERIFIED_BINS":null,
    source switch
    {
        EawEn15316Part42PerformanceSource.ManufacturerEN14511 => "PRODUCT:EN14511/MODEL_01/MAP_A",
        EawEn15316Part42PerformanceSource.ManufacturerEN14825 => "PRODUCT:EN14825/MODEL_01/SEASONAL",
        EawEn15316Part42PerformanceSource.ExplicitNationalAnnex => "STANDARD:EN15316-4-2:2017/ANNEX_C/AT_CHOICE_A",
        _ => "MEASUREMENT:LAB_01/VALIDATED"
    },source==EawEn15316Part42PerformanceSource.ExplicitNationalAnnex,
    new[]{"COMPRESSOR_G1","HP_FAN_G1"},new[]{"HYDRONIC_PUMP_01"},"ZONE_MANAGER:HP_EDITOR");
EawHeatGeneratorData Make(EawEn15316Part42HeatPumpAuthoring? author=null) => new(
    H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,12,true,"HP","From2025",null,
    null,"OutdoorAir","Water",null,null,null,new H5056SystemOverrides(),true,
    "ZONE_MANAGER:HP") { En15316Part42HeatPumpAuthoring=author??Author() };
var hp=Make();
var plant=UniversalGenerationRuntime.Resolve(hp);
Pass(plant.Generators.Count==1 && plant.Generators[0].Id=="G1","reuse canonical generator");
Pass(plant.Control.Mode=="Single","one controller, no parallel dispatcher");
var f=plant.Generators[0].En15316Part42HeatPump!;
Pass(f.GeneratorId=="G1" && f.RatedThermalPowerKilowatts==12,"frozen ID and capacity unchanged");
Pass(f.HeatPumpTypeCode=="HP_TYPE_AIR_WATER" && f.Family==H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,"Annex A.1 mapped from H5056 family");
Pass(f.Method==EawEn15316Part42Method.MethodA && f.MonthlyBinClimateContractId is null,"Method A time-step no invented bins");
Pass(f.HeatPumpFuelCode=="HP_FUEL_EL" && f.HeatPumpUseCode=="HP_USE_ALL","Annex A fuel/use frozen");
Pass(f.PerformanceEvidenceReference.StartsWith("PRODUCT:EN14511/"),"manufacturer evidence retained");
Pass(f.CompressorAndGeneratorAuxiliaryDeviceIds.Count==2 && f.DistributionPumpDeviceIds.Count==1,"exclusive ownership lists retained");
Pass(En15316Part42HeatPumpContractRuntime.Boundary.Contains("NO_NEW_ENERGY_POSTING"),"audit does not post energy");
var methodB=UniversalGenerationRuntime.Resolve(Make(Author(EawEn15316Part42Method.MethodB)));
Pass(methodB.Generators[0].En15316Part42HeatPump?.MonthlyBinClimateContractId?.Contains("VERIFIED_BINS")==true,"Method B explicit climate bins");
Pass(UniversalGenerationRuntime.Resolve(Make(Author(source:EawEn15316Part42PerformanceSource.ManufacturerEN14825))).Generators[0].En15316Part42HeatPump!.PerformanceSource==EawEn15316Part42PerformanceSource.ManufacturerEN14825,"EN14825 product source");
Pass(UniversalGenerationRuntime.Resolve(Make(Author(source:EawEn15316Part42PerformanceSource.MeasuredPerformance))).Generators[0].En15316Part42HeatPump!.PerformanceSource==EawEn15316Part42PerformanceSource.MeasuredPerformance,"measured source");
Pass(UniversalGenerationRuntime.Resolve(Make(Author(source:EawEn15316Part42PerformanceSource.ExplicitNationalAnnex))).Generators[0].En15316Part42HeatPump!.AnnexCDefaultsExplicitlySelected,"informative Annex C opt-in");
Pass(En15316Part42HeatPumpContractRuntime.Unresolved2017Equations.SequenceEqual(new[]{"(17)","(19)","(28)","(55)","(58)","(D.5)"}),"six normative blockers preserved");
Pass(UniversalGenerationRuntime.Resolve(hp with {En15316Part42HeatPumpAuthoring=null}).Generators[0].En15316Part42HeatPump is null,"legacy HP unchanged when opt-out");
Reject(()=>UniversalGenerationRuntime.Resolve(hp with {GeneratorKind=H5056GeneratorKind.Boiler}),"003","HP method forbidden on boiler");
Reject(()=>UniversalGenerationRuntime.Resolve(hp with {GeneratorKind=H5056GeneratorKind.GasHeatPump}),"003","gas-HP rejected until dedicated ownership");
Reject(()=>UniversalGenerationRuntime.Resolve(hp with {EnergyCarrier=H5056EnergyCarrier.NaturalGas}),"004","electrically driven heat pump only");
Reject(()=>UniversalGenerationRuntime.Resolve(hp with {RatedPowerKilowatts=null}),"005","no inferred rating");
Reject(()=>UniversalGenerationRuntime.Resolve(hp with {HeatSource="Unidentified"}),"006","no guessed source family");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {HeatPumpTypeCode="HP_TYPE_BRINE_WATER"})),"007","Annex A family mismatch");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {HeatPumpUseCode="HP_USE_W"})),"008","service mapping mismatch");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {HeatPumpFuelCode="HP_FUEL_GAS"})),"009","fuel mismatch");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {Method=(EawEn15316Part42Method)19})),"010","invalid method");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {SourceTemperatureContractId=""})),"011","missing source temperature contract");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author(EawEn15316Part42Method.MethodB) with {MonthlyBinClimateContractId=null})),"012","Method B requires bins");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {MonthlyBinClimateContractId="CLIMATE:BINS"})),"012","Method A cannot silently use Method B bins");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {Source="CALCULATE:IMPLIED"})),"013","static authoring exclusively Zone Manager");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {CompressorAndGeneratorAuxiliaryDeviceIds=null!})),"014","explicit device lists required");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {DistributionPumpDeviceIds=new[]{"COMPRESSOR_G1"}})),"015","no double ownership");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {CompressorAndGeneratorAuxiliaryDeviceIds=new[]{"COMPRESSOR_G1","COMPRESSOR_G1"}})),"015","duplicate compressor ID forbidden");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {PerformanceEvidenceReference="PRODUCT:EN14825/MODEL_01"})),"016","source prefix must match method");
Reject(()=>UniversalGenerationRuntime.Resolve(Make(Author() with {AnnexCDefaultsExplicitlySelected=true})),"017","no silent Annex C mix");
Reject(()=>En15316Part42HeatPumpContractRuntime.ValidateFrozen(plant.Generators[0] with{Id="FAKE"}),"020","canonical ID tamper detected");
Reject(()=>En15316Part42HeatPumpContractRuntime.ValidateFrozen(plant.Generators[0] with{RatedThermalPowerKilowatts=99}),"021","canonical rating tamper detected");
Reject(()=>En15316Part42HeatPumpContractRuntime.ValidateFrozen(plant.Generators[0] with{En15316Part42HeatPump=f with{Method=EawEn15316Part42Method.MethodB}}),"024","method/bin mismatch blocked");
var heating=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,hp,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,"fixture") {ResolvedGenerationPlant=plant};
EawBuildingSystems Systems(EawHeatingSystemData h)=>new(){Heating=new[]{new EawHeatingSystem{Data=h}}};
var result=En15316Part42HeatPumpContractRuntime.Audit(Systems(heating));
Pass(result.Status=="ALL_SELECTED_HEAT_PUMPS_FROZEN_CONTRACT_ONLY" && result.FrozenHeatPumpContracts==1,"source-only audit complete");
Pass(result.Generators.Single().SourceGraphNode=="HEATING:0/HEAT_GENERATOR:G1","source graph anchored to real node");
Pass(En15316Part42HeatPumpContractRuntime.Audit(null).Status=="NO_FROZEN_SYSTEMS","null system not misrepresented");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {ResolvedGenerationPlant=null})),"034","authoring cannot disappear before freeze");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {ResolvedGenerationPlant=UniversalGenerationRuntime.Resolve(hp with {En15316Part42HeatPumpAuthoring=null})})),"031","missing frozen contract rejected");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=hp with {En15316Part42HeatPumpAuthoring=Author() with{HeatPumpTypeCode="HP_TYPE_WATER_WATER"}}})),"007","stale/invalid authored physical family rejected");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=hp with {En15316Part42HeatPumpAuthoring=Author() with{Source="ZONE_MANAGER:CHANGED"}}})),"032","stale Zone Manager contract detected");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=hp with {RatedPowerKilowatts=15}})),"032","stale rated power detected");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=hp with {HeatSource="AirToWater"}})),"032","changed physical source ID detected even in same H5056 family");
var backup=new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,14,false,
    "BACKUP",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"fixture");
var parallel=new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump,H5056EnergyCarrier.Mixed,12,false,
    "PLANT",null,null,null,null,null,"Parallel",-2,null,new H5056SystemOverrides(),true,"fixture",hp,backup);
var bivalent=UniversalGenerationRuntime.Resolve(parallel);
Pass(bivalent.Generators.Count==2 && bivalent.Control.SecondaryGeneratorId=="G2","bivalent canonical dispatch unchanged");
Pass(bivalent.Generators[0].En15316Part42HeatPump?.GeneratorId=="G1" && bivalent.Generators[1].En15316Part42HeatPump is null,"HP attaches to existing G1 only");
Pass(En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=parallel,ResolvedGenerationPlant=bivalent})).FrozenHeatPumpContracts==1,"bivalent with backup audited without duplicate heat pump");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(heating with {Generator=parallel,ResolvedGenerationPlant=bivalent with {Generators=new[]{bivalent.Generators[0] with {En15316Part42HeatPump=f with {GeneratorId="G2"}},bivalent.Generators[1]}}})),"020","bivalence identity tamper detected");
Console.WriteLine($"Stage6B1 frozen HP contract: {checks}/{checks} PASS");
