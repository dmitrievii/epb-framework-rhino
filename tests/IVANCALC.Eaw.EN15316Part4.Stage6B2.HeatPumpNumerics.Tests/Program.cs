using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

int count=0;
void Pass(bool check,string description)
{
    count++;
    if(!check)throw new InvalidOperationException($"TEST FAILED {count}: {description}");
    Console.WriteLine($"PASS {count}: {description}");
}
void Almost(double actual,double expected,string description,double tolerance=1e-9)=>
    Pass(double.IsFinite(actual)&&Math.Abs(actual-expected)<tolerance,description+$" ({actual:R} vs {expected:R})");
void Reject(Action call,string code,string description)
{
    var rejected=false;
    try{call();}catch(InvalidOperationException ex){rejected=ex.Message.StartsWith("EN4-6B2-"+code+":",StringComparison.Ordinal)
         || ex.Message.StartsWith("EN4-6B1-"+code+":",StringComparison.Ordinal);}
    Pass(rejected,description+" ["+code+"]");
}
const string evidence="PRODUCT:EN14511/MODEL_A/COMPRESSOR_MAP";
EawEn15316Part42PerformanceMap Map(double? fmin=0.85,double aux=0.15)=>new(
    new []{
        new EawEn15316Part42MapPoint(0,30,3,8),
        new EawEn15316Part42MapPoint(10,30,5,12),
        new EawEn15316Part42MapPoint(0,50,2,6),
        new EawEn15316Part42MapPoint(10,50,4,10)
    },0.4,fmin,aux,"COMPRESSOR_ELECTRICITY_ONLY",evidence)
    {MinimumContinuousFactorEvidenceReference=fmin is null?null:"MEASUREMENT:PART_LOAD_FACTOR/HP_A",
     AuxiliaryPowerEvidenceReference=aux<=0?null:"PRODUCT:EN14511/MODEL_A/AUXILIARY_POWER"};
EawEn15316Part42HeatPumpAuthoring Author(EawEn15316Part42Method method=EawEn15316Part42Method.MethodA)=>new(
    method,EawEn15316Part42PerformanceSource.ManufacturerEN14511,
    "HP_TYPE_AIR_WATER","HP_USE_ALL","HP_FUEL_EL",
    "CLIMATE:CALCULATE_PREPARED_WEATHER/AIR_TEMPERATURE","HEATING_CURVE:HEATING:0/SINK",
    method==EawEn15316Part42Method.MethodB?"CLIMATE:STATION_A/VERIFIED_BINS":null,
    evidence,false,new[]{"COMPRESSOR_G1","HP_FAN_G1"},
    new[]{"DISTRIBUTION_PUMP_1"},"ZONE_MANAGER:HEAT_PUMP") {PerformanceMap=Map()};
EawHeatGeneratorData Source(EawEn15316Part42HeatPumpAuthoring? author=null)=>new(
    H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,12,true,"HP","From2025",null,
    null,"OutdoorAir","Water",null,null,null,new H5056SystemOverrides(),true,
    "ZONE_MANAGER:HP") { En15316Part42HeatPumpAuthoring=author??Author()};
var hpSource=Source();
var plant=UniversalGenerationRuntime.Resolve(hpSource);
var hp=plant.Generators[0].En15316Part42HeatPump!;
var map=hp.PerformanceMap!;
Pass(hp.GeneratorId=="G1","canonical single generator ID retained");
Pass(hp.PerformanceEvidenceReference==map.EvidenceReference,"performance evidence bound to HP frozen contract");
Pass(map.Points.Count==4,"four frozen source/sink map corners");
Pass(!ReferenceEquals(map.Points,hpSource.En15316Part42HeatPumpAuthoring!.PerformanceMap!.Points),"defensive copy of authored manufacturer values");
En15316Part42HeatPumpNumericalRuntime.ValidateMap(map);
var (cop,cap)=En15316Part42HeatPumpNumericalRuntime.FullLoadAt(map,5,40);
Almost(cop,3.5,"Eq6 bilinear COP 2017 Python parity");
Almost(cap,9,"Eq9 bilinear capacity 2017 Python parity");
var (c00,p00)=En15316Part42HeatPumpNumericalRuntime.FullLoadAt(map,0,30);
Almost(c00,3,"source matrix lower corner COP");
Almost(p00,8,"source matrix lower corner capacity");
var (c11,p11)=En15316Part42HeatPumpNumericalRuntime.FullLoadAt(map,10,50);
Almost(c11,4,"source upper corner COP");
Almost(p11,10,"source upper corner capacity");
var x=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,6.3,1,5,40);
Pass(x.Status=="CALCULATED_CONTINUOUS_COMPRESSOR_ONLY","continuous compressor branch chosen");
Almost(x.ContinuousLoadFraction!.Value,0.7,"verified load ratio");
Almost(x.PartLoadCompressorCop!.Value,3.5*(1-0.15*0.3/0.6),"Eq21 explicit source-backed COP factor");
Almost(x.CompressorElectricityKilowattHours!.Value,6.3/(3.5*(1-0.15*0.3/0.6)),"Eq22 compressor energy");
Almost(x.GeneratorAuxiliaryElectricityKilowattHours!.Value,0.15,"independent aux electricity not folded into compressor COP");
Almost(x.SourceHeatKilowattHours!.Value,6.3-x.CompressorElectricityKilowattHours!.Value,"source extraction (compressor first law)");
Almost(x.EnergyBalanceResidualKilowattHours!.Value,0,"first law zero residual");
Pass(x.EvidenceReference==evidence,"source trace on numeric result");
var full=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,9,1,5,40);
Almost(full.PartLoadCompressorCop!.Value,3.5,"full-load COP endpoint unaffected by f_min");
Almost(full.CompressorElectricityKilowattHours!.Value,9/3.5,"full-load compressor electricity");
var minimum=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,3.6,1,5,40);
Almost(minimum.PartLoadCompressorCop!.Value,3.5*0.85,"minimum continuous endpoint COP");
var cycle=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,3,1,5,40);
Pass(cycle.Status.Contains("EQ17_19_28")&&cycle.CompressorElectricityKilowattHours is null,"cycling held, ambiguous Eqs17/19/28 never executed");
var exceeds=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,10,1,5,40);
Pass(exceeds.Status=="HOLD_EXISTING_DISPATCH_EXCEEDS_PRODUCT_CAPACITY","existing dispatcher output not overwritten");
var outside=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,4,1,-5,40);
Pass(outside.Status=="HOLD_OUTSIDE_PERFORMANCE_MAP","no climate matrix extrapolation");
var missing=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,4,1,null,40);
Pass(missing.Status=="HOLD_SOURCE_OR_SINK_TEMPERATURE_NOT_PROVEN","missing source temp never guessed");
var idle=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,0,1,5,40);
Pass(idle.Status=="HOLD_OFF_AND_STANDBY_AUXILIARIES_UNVERIFIED","standby not silently set to zero");
var series=En15316Part42HeatPumpNumericalRuntime.EvaluateMethodA(hp,new []{(6.3,1d,(double?)5,(double?)40),(9d,1d,(double?)5,(double?)40)});
Pass(series.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY"&&series.CalculatedPoints==2,"two verified A intervals complete");
Almost(series.CompressorElectricityKilowattHours!.Value,x.CompressorElectricityKilowattHours!.Value+full.CompressorElectricityKilowattHours!.Value,"interval compressor sums");
Pass(!series.Boundary.Contains("H5056_POSTING",StringComparison.Ordinal),"no new H5056 posting (explicit boundary)");
var partial=En15316Part42HeatPumpNumericalRuntime.EvaluateMethodA(hp,new []{(6.3,1d,(double?)5,(double?)40),(3d,1d,(double?)5,(double?)40)});
Pass(partial.Status=="HOLD_INCOMPLETE_PERFORMANCE" && partial.CompressorElectricityKilowattHours is null,"partial annual sums suppressed");
var noFactor=UniversalGenerationRuntime.Resolve(Source(Author() with{PerformanceMap=Map(null)})).Generators[0].En15316Part42HeatPump!;
Pass(En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(noFactor,0,6.3,1,5,40).Status.Contains("EQ19"),"partial-load factor cannot be invented from Eq19");
Pass(En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(noFactor,0,9,1,5,40).Status.StartsWith("CALCULATED_"),"full load works without unresolved Eq19 factor");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {CompressorElectricityBoundary="COP_INCLUDES_PUMP"}),"002","no compressor + pump double counting");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {MinimumContinuousLoadFraction=0}),"004","zero modulation unknown");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {MinimumContinuousNetCopFactor=-1}),"005","bad min factor");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {MinimumContinuousFactorEvidenceReference=null}),"032","part load correction factor must have own evidence");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {AuxiliaryPowerEvidenceReference=null}),"033","generator auxiliary requires independent power evidence");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {GeneratorAuxiliaryPowerKilowatts=-1}),"006","negative auxiliary not valid");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {Points=Map().Points.Take(3).ToArray()}),"001","missing grid corner blocked");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {Points=Map().Points.Concat(new[]{Map().Points[0]}).ToArray()}),"007","duplicate grid item cannot form rectangular matrix");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {Points=Map().Points.Select((p,i)=>i==0?p with{CompressorOnlyCop=0.5}:p).ToArray()}),"008","COP below unity violates source-energy sign");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.ValidateMap(Map() with {Points=Map().Points.Select((p,i)=>i==0?p with{AvailableThermalPowerKilowatts=-1}:p).ToArray()}),"008","negative heat capacity");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.FullLoadAt(Map(),-100,40),"011","no extrapolation even direct API");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,-1,1,5,40),"015","no negative demand");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,4,0,5,40),"015","no zero hour duration");
Reject(()=>UniversalGenerationRuntime.Resolve(Source(Author() with{PerformanceMap=Map() with{EvidenceReference="MEASUREMENT:FAKE"}})),"040","authored map and contract evidence must match");
var authoredChanged=Source(Author() with{PerformanceMap=Map() with{GeneratorAuxiliaryPowerKilowatts=0.2}});
var validatedCircuit=new EawResolvedHourlyHeatingCircuit(20,-10,16,45,35,1.25,null,null,"ZONE_MANAGER:HEATING:0/CURVE");
var configured=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,hpSource,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.EfhGroundwaterHeatPump,true,"fixture")
    {ResolvedGenerationPlant=plant,ResolvedHourlyHeatingCircuit=validatedCircuit};
EawBuildingSystems Systems(EawHeatingSystemData d)=>new(){Heating=new[]{new EawHeatingSystem{Data=d}}};
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(configured with{Generator=authoredChanged})),"032","stale frozen auxiliary change rejected");
Reject(()=>En15316Part42HeatPumpContractRuntime.Audit(Systems(configured with{Generator=Source(Author() with{PerformanceMap=Map() with{Points=Map().Points.Select((p,i)=>i==0?p with{CompressorOnlyCop=3.1}:p).ToArray()}})})),"032","stale numerical grid change rejected");
var hpB=UniversalGenerationRuntime.Resolve(Source(Author(EawEn15316Part42Method.MethodB))).Generators[0].En15316Part42HeatPump!;
var bins=new []{
    new En15316Part42HeatPumpNumericalRuntime.VerifiedBin("BIN_A",1,5,40,0.4,1,0,"CLIMATE:STATION_A/VERIFIED_BINS","STATION:WEIGHTS/EXPLICIT"),
    new En15316Part42HeatPumpNumericalRuntime.VerifiedBin("BIN_B",1,5,40,0.6,1,0,"CLIMATE:STATION_A/VERIFIED_BINS","STATION:WEIGHTS/EXPLICIT")};
var b=En15316Part42HeatPumpNumericalRuntime.EvaluateMethodB(hpB,bins,10);
Pass(b.Method==EawEn15316Part42Method.MethodB&&b.CalculatedPoints==2,"method B uses existing compressor kernel");
Pass(b.Status=="COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY","explicit source-backed bins complete");
Almost(b.Points.Sum(y=>y.RequiredHeatKilowattHours),10,"bins aggregate exactly input useful heating demand");
Almost(b.Points.Sum(y=>y.DurationHours),2,"bin duration is not multiplied into already integrated kWh");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateMethodB(hpB,bins.Select((q,i)=>q with{HeatingRequirementWeight=0.1}).ToArray(),10),"025","cannot normalize arbitrary weight evidence");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateMethodB(hpB,bins.Select(q=>q with{BinClimateContractId="CLIMATE:OTHER"}).ToArray(),10),"023","cannot mix foreign bins");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateMethodB(hpB,bins.Select(q=>q with{DurationHours=9000}).ToArray(),10),"025","bin year cannot exceed 8784 h");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateMethodB(hp,bins,10),"020","wrong method must reject");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.EvaluateMethodA(hpB,new[]{(6.3,1d,(double?)5,(double?)40)}),"019","method A cannot silently receive B climate");
var projected=En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(configured),
    new HourlyGenerationProductionRuntime.Projection("EMPTY",Array.Empty<HourlyGenerationProductionRuntime.PlantRun>(),
        Array.Empty<string>(),"projection"),new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)});
Pass(projected.Plants.Single().Status=="HOLD_NO_EXISTING_DISPATCH","Calculate never creates second dispatcher");
var bConfigured=configured with {Generator=Source(Author(EawEn15316Part42Method.MethodB)),
    ResolvedGenerationPlant=UniversalGenerationRuntime.Resolve(Source(Author(EawEn15316Part42Method.MethodB)))};
var projectedB=En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(bConfigured),
    new HourlyGenerationProductionRuntime.Projection("EMPTY",Array.Empty<HourlyGenerationProductionRuntime.PlantRun>(),
        Array.Empty<string>(),"projection"),new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)});
Pass(projectedB.Plants.Single().Status=="HOLD_NO_EXISTING_DISPATCH","PathB still requires same source dispatch");
var outputGen=new EawHourlyGeneratorEnergy("G1",H5056EnergyCarrier.Electricity,
    6.3,0,2,4.3,0,3.5,null,9,"LEGACY_DISPATCH_ONLY");
var outputHour=new EawHourlyGenerationResult(new[]{outputGen},6.3,0,0,0,
    new EawHourlyGenerationState(true,1),"Single","EXISTING_FROZEN_DISPATCH");
var heatingCurveHour=new HourlyHeatingCircuitRuntime.StepResult(5,0.7,40,30,40,30,
    6.3,0,6.3,"VERIFIED_H5056_HEATING_CURVE");
var actualRun=new HourlyGenerationProductionRuntime.PlantRun("HEATING:0",
    new[]{"Z1"},new[]{outputHour},6.3,6.3,0,2)
    {HeatingCircuitHours=new[]{heatingCurveHour}};
var actualProjection=new HourlyGenerationProductionRuntime.Projection("ACTUAL",
    new[]{actualRun},Array.Empty<string>(),"EXISTING_DISPATCH");
var diagnostic=En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(configured),actualProjection,
    new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)});
Pass(diagnostic.Status=="COMPLETE_DIAGNOSTIC_ONLY" && diagnostic.CalculatedPoints==1,
    "Calculate uses same generator output, sourced EPW and heating curve");
Almost(diagnostic.Plants.Single().Performance!.Points.Single().CompressorElectricityKilowattHours!.Value,
    x.CompressorElectricityKilowattHours!.Value,"Calculate projection equals standalone Method A result");
Pass(diagnostic.Boundary.Contains("NO_H5056_H5050_ELECTRICITY_POSTING"),
    "Calculate diagnostic cannot make new national energy line");
var noCircuitProjection=actualProjection with {Plants=new[]{actualRun with {HeatingCircuitHours=null}}};
Pass(En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(configured),
    noCircuitProjection,new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)})
    .Plants.Single().Status=="HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",
    "no fallback to design sink temperature without frozen hourly circuit");
var dhwGeneration=outputGen with{HeatingHeatKilowattHours=5.3,DhwHeatKilowattHours=1.0};
var dhwProjection=actualProjection with {Plants=new[]{actualRun with {Hours=new[]{outputHour with{ByGenerator=new[]{dhwGeneration}}}}}};
Pass(En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(configured),
    dhwProjection,new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)})
    .Plants.Single().Status=="HOLD_COMBINED_DHW_OR_GENERATOR_LINEAGE_NOT_DECOMPOSED",
    "DHW temperature cannot be replaced with heating sink curve");
var modelB=En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(bConfigured),actualProjection,
    new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)});
Pass(modelB.Plants.Single().Status=="HOLD_PATH_B_VERIFIED_BIN_INPUT_MISSING",
    "Calculate does not derive Method B bin weights from hourly ambient data");
var foreignStationGenerator=Source(Author() with {SourceTemperatureContractId="CLIMATE:STATION_B/AIR_TEMPERATURE"});
var foreignStationPlant=UniversalGenerationRuntime.Resolve(foreignStationGenerator);
var foreignStationSystem=configured with {Generator=foreignStationGenerator,ResolvedGenerationPlant=foreignStationPlant};
Pass(En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(foreignStationSystem),
    actualProjection,new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)})
    .Plants.Single().Status=="HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",
    "unmatched weather station contract cannot be rebound to Calculate EPW");
var foreignSinkGenerator=Source(Author() with {SinkTemperatureContractId="HEATING_CURVE:OTHER_SYSTEM/SINK"});
var foreignSinkPlant=UniversalGenerationRuntime.Resolve(foreignSinkGenerator);
var foreignSinkSystem=configured with {Generator=foreignSinkGenerator,ResolvedGenerationPlant=foreignSinkPlant};
Pass(En15316Part42HeatPumpNumericalRuntime.FromCalculate(Systems(foreignSinkSystem),
    actualProjection,new[]{new HourlyGenerationProductionRuntime.WeatherStep(1,5)})
    .Plants.Single().Status=="HOLD_UNVERIFIED_SOURCE_SINK_OR_HOUR_ALIGNMENT",
    "cross-system heating sink cannot be accepted even with plausible temperature");

var physicalWeights=En15316Part42HeatPumpNumericalRuntime.PhysicalWeightsFromCumulativeDegreeHours(
    new double[]{0,30,100},"CLIMATE:SOURCE_MEASURED_CUMULATIVE_DHH");
Almost(physicalWeights[0],0.3,"conflict Eq55 physically grounded cumulative lower/upper increment");
Almost(physicalWeights[1],0.7,"conflict Eq55 remaining normalized increment");
Almost(physicalWeights.Sum(),1,"conflict Eq55 bins partition conserved source degree hours");
Almost(En15316Part42HeatPumpNumericalRuntime.PhysicalEffectiveBinHours(24,6),18,
    "conflict Eq58 verified effective hours = total minus independently proven cutout");
Almost(En15316Part42HeatPumpNumericalRuntime.PhysicalEffectiveBinHours(12,12),0,
    "conflict Eq58 full cutout yields zero active hours");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.PhysicalWeightsFromCumulativeDegreeHours(
    new double[]{0,30,20,100},"CLIMATE:SOURCE"),"029","nonmonotone cumulative hours rejected");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.PhysicalWeightsFromCumulativeDegreeHours(
    new double[]{0,0},"CLIMATE:SOURCE"),"028","zero total heating degree hours rejected");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.PhysicalEffectiveBinHours(12,13),"031",
    "cutout exceeding hours impossible");
Reject(()=>En15316Part42HeatPumpNumericalRuntime.PhysicalEffectiveBinHours(12,-1),"031",
    "negative cutout time rejected");

Console.WriteLine($"STAGE6B2_PASS={count}");
if(args.Length==1)
{
    var receipts=new List<object>();
    foreach(var s in new[]{0d,2.5,5,7.5,10})
    foreach(var t in new[]{30d,35,40,45,50})
    foreach(var f in new[]{0.5,0.7,1d})
    {
        var (c,p)=En15316Part42HeatPumpNumericalRuntime.FullLoadAt(map,s,t);
        var q=p*f;
        var r=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(hp,0,q,1,s,t);
        receipts.Add(new {source=s,sink=t,load=f,q,cop=c,cap=p,part=r.PartLoadCompressorCop,drive=r.CompressorElectricityKilowattHours,aux=r.GeneratorAuxiliaryElectricityKilowattHours,sourceHeat=r.SourceHeatKilowattHours,residual=r.EnergyBalanceResidualKilowattHours,status=r.Status});
    }
    System.IO.File.WriteAllText(args[0],System.Text.Json.JsonSerializer.Serialize(receipts));
}
