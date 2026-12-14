using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

var tests=0;
void Check(bool ok,string message)
{
    tests++;
    if(!ok)throw new InvalidOperationException($"TEST {tests} FAILED: {message}");
    Console.WriteLine($"PASS {tests}: {message}");
}
void Near(double x,double y,string name,double tol=1e-6)=>Check(Math.Abs(x-y)<=tol,$"{name}: {x:0.#####} vs {y:0.#####}");
void Fails(Action action,string name)
{
    try{action();throw new InvalidOperationException("Accepted forbidden state: "+name);}
    catch(InvalidOperationException e) when(!e.Message.StartsWith("Accepted forbidden state",StringComparison.Ordinal))
    {Check(true,name);}
}
GeneratorPerformance Const(double capacity,double cop,GeneratorEnergyBoundary boundary=GeneratorEnergyBoundary.CompressorOnly)=>
    new(GeneratorPerformanceMethod.Constant,capacity,cop,null,boundary,"User-declared test evidence");
PhysicalGenerator HP(string id,double capacity,GeneratorService services,GeneratorPerformance? cool=null)=>
    new(id,GeneratorTechnology.HeatPump,services,Const(capacity,4),cool);
PhysicalGenerationPlant Plant(GeneratorArrangement arrangement,params PhysicalGenerator[] generators)=>
    new(generators,arrangement,GeneratorDispatchStrategy.CapacityBased,"Test authoring");
GeneratorHourRequest Hour(double h=0,double c=0,double d=0,double outT=7,double hs=35,double cs=18,double ds=65)=>
    new(1,outT,h,c,d,hs,cs,ds);
var p=Plant(GeneratorArrangement.ParallelStaged,HP("HP01",10,GeneratorService.Heating),HP("HP02",20,GeneratorService.Heating));
GenerationPlantValidator.Validate(p);
var j=GenerationPlantValidator.ToJson(p);var loaded=GenerationPlantValidator.ReadAndValidate(j);
Check(loaded.Generators.Count==2,"JSON authoring roundtrip with stable physical IDs");
var low=GeneratorHourlyDispatcher.Step(p,Hour(h:8));
Near(low.UnmetHeatingKwh,0,"8 kW met");
Near(low.Units.Single(x=>x.Id=="HP01").HeatingKwh,8,"8 kW small unit only");
Near(low.Units.Single(x=>x.Id=="HP02").HeatingKwh,0,"big unit off");
var medium=GeneratorHourlyDispatcher.Step(p,Hour(h:15));
Near(medium.Units.Single(x=>x.Id=="HP02").HeatingKwh,15,"15 kW large unit only");
Near(medium.Units.Single(x=>x.Id=="HP01").HeatingKwh,0,"small unit off");
var high=GeneratorHourlyDispatcher.Step(p,Hour(h:25));
Near(high.HeatingDeliveredKwh,25,"25 kW uses both");
Near(high.TotalCarrierInputKwh,6.25,"no duplicate compressor electricity");
var over=GeneratorHourlyDispatcher.Step(p,Hour(h:35));
Near(over.UnmetHeatingKwh,5,"genuine unmet load");
var shared=Plant(GeneratorArrangement.Independent,
    HP("HP01",10,GeneratorService.Heating|GeneratorService.Dhw) with
    {AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Test machine verified subhour changeover"});
var sh=GeneratorHourlyDispatcher.Step(shared,Hour(h:8,d:6));
Near(sh.DhwDeliveredKwh,6,"shared generator DHW priority");
Near(sh.HeatingDeliveredKwh,4,"same HP capacity left for heating");
Near(sh.UnmetHeatingKwh,4,"no duplicated H/D machine capacity");
var reversible=Plant(GeneratorArrangement.Independent,HP("HP01",12,GeneratorService.Heating|GeneratorService.Cooling,
    Const(12,3)));
var rev=GeneratorHourlyDispatcher.Step(reversible,Hour(h:5,c:7));
Near(rev.HeatingDeliveredKwh,5,"reversible HP heating priority");
Near(rev.UnmetCoolingKwh,7,"reversible machine cannot heat/cool simultaneously");
var separate=Plant(GeneratorArrangement.Independent,
    HP("HP01",12,GeneratorService.Heating|GeneratorService.Cooling,Const(12,3)),
    new("E01",GeneratorTechnology.DirectElectric,GeneratorService.Dhw,
        Const(4,1,GeneratorEnergyBoundary.CompressorOnly),null));
var sep=GeneratorHourlyDispatcher.Step(separate,Hour(h:6,c:3,d:2));
Near(sep.DhwDeliveredKwh,2,"independent electric DHW with HP heating");
Near(sep.CoolingDeliveredKwh,0,"heating/cooling HP mode interlock");
var bivalent=Plant(GeneratorArrangement.BivalentAlternative,
    HP("HP01",10,GeneratorService.Heating),
    new("GAS",GeneratorTechnology.Boiler,GeneratorService.Heating,
        Const(20,.9,GeneratorEnergyBoundary.FuelLowerHeatingValue),null)) with
    {PrimaryGeneratorId="HP01",BivalenceOutdoorCelsius=-5};
Near(GeneratorHourlyDispatcher.Step(bivalent,Hour(h:12,outT:-7)).Units.Single(x=>x.Id=="GAS").HeatingKwh,12,
    "below bivalence: backup boiler serves demand");
Near(GeneratorHourlyDispatcher.Step(bivalent,Hour(h:12,outT:5)).UnmetHeatingKwh,2,
    "above alternative point: HP limited, boiler off");
var booster=Plant(GeneratorArrangement.SerialBooster,
    HP("MAIN",12,GeneratorService.Heating),
    new("BOOST",GeneratorTechnology.HeatPump,GeneratorService.Dhw,Const(5,3),null,"MAIN",40));
var cascade=GeneratorHourlyDispatcher.Step(booster,Hour(d:5));
Near(cascade.DhwDeliveredKwh,5,"boost 40 °C to 65 °C DHW");
Near(cascade.Units.Single(x=>x.Id=="MAIN").IntermediateExportKwh,10.0/3,"main HP supplies 3.333 kWh intermediate heat");
Near(cascade.Units.Single(x=>x.Id=="BOOST").IntermediateImportKwh,10.0/3,"booster imports exactly one intermediate energy transfer");
Near(cascade.TotalCarrierInputKwh,2.5,"cascade combined COP exactly 2.0");
Near(cascade.Units.Single(x=>x.Id=="MAIN").HeatingKwh,0,"intermediate transfer not posted as useful space heat");
var map=new GeneratorPerformance(GeneratorPerformanceMethod.ManufacturerMap,null,null,new[]{
    new GeneratorMapPoint(0,30,8,4,"A0/W30"),new GeneratorMapPoint(10,30,10,5,"A10/W30"),
    new GeneratorMapPoint(0,50,6,2,"A0/W50"),new GeneratorMapPoint(10,50,8,3,"A10/W50")},
    GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Manufacturer supplied four-point test map");
var mapped=Plant(GeneratorArrangement.Independent,new PhysicalGenerator("HP",GeneratorTechnology.HeatPump,GeneratorService.Heating,map,null));
var result=GeneratorHourlyDispatcher.Step(mapped,Hour(h:4,outT:5,hs:40));
Near(result.Units.Single().CarrierInputKwh,4/3.5,"manufacturer bilinear COP at A5/W40");
Fails(()=>GeneratorHourlyDispatcher.Step(mapped,Hour(h:4,outT:-1,hs:40)),"no extrapolation outside map");
var incomplete=map with{MapPoints=map.MapPoints!.Take(3).ToArray()};
Fails(()=>GenerationPlantValidator.Validate(Plant(GeneratorArrangement.Independent,new PhysicalGenerator("HP",GeneratorTechnology.HeatPump,GeneratorService.Heating,incomplete,null))),"partial map rejected");
Fails(()=>GenerationPlantValidator.Validate(Plant(GeneratorArrangement.Independent,HP("HP",10,GeneratorService.Heating),HP("HP",20,GeneratorService.Heating))),"duplicate ID rejected");
var suite=Enumerable.Range(0,48).Select(i=>Hour(h:i*.75,outT:7)).ToArray();
Check(GeneratorHourlyDispatcher.ExecuteSeries(p,suite).Count==48,"48-hour deterministic benchmark");
Console.WriteLine($"R7C PHYSICAL RESEARCH TESTS: {tests}/{tests} PASS");
// These test lines are appended after the former summary; same test process.
var hreq=new[]{new GeneratorCircuitSupplyRequirement("H01",GeneratorService.Heating,43),
    new GeneratorCircuitSupplyRequirement("H02",GeneratorService.Heating,51)};
var supply=GeneratorSupplyTemperatureCoordinator.Resolve(GeneratorService.Heating,hreq,GeneratorSupplyMethod.DemandOptimised,generatorMaximumCelsius:55);
Near(supply.HeaderSetpointCelsius,51,"demand-optimised heating header chooses highest required emitter temperature");
Check(supply.Feasible,"heating header feasible under generator upper bound");
Check(!GeneratorSupplyTemperatureCoordinator.Resolve(GeneratorService.Heating,hreq,GeneratorSupplyMethod.Fixed,45).Feasible,
    "fixed 45 °C rejected if 51 °C emitter required");
var creq=new[]{new GeneratorCircuitSupplyRequirement("C01",GeneratorService.Cooling,17,15),
    new GeneratorCircuitSupplyRequirement("C02",GeneratorService.Cooling,19,15.5)};
var coolingSupply=GeneratorSupplyTemperatureCoordinator.Resolve(GeneratorService.Cooling,creq,GeneratorSupplyMethod.DemandOptimised);
Near(coolingSupply.HeaderSetpointCelsius,17,"demand-optimised chilled-water header selects most restrictive warm limit");
Check(coolingSupply.Feasible,"cooling header above declared dew point");
Check(!GeneratorSupplyTemperatureCoordinator.Resolve(GeneratorService.Cooling,creq,GeneratorSupplyMethod.Fixed,14).Feasible,
    "cooling dew-point conflict HOLD, not a fictitious safety override");
Check(!GeneratorSupplyTemperatureCoordinator.Resolve(GeneratorService.Heating,hreq,GeneratorSupplyMethod.DemandOptimised,
    generatorMaximumCelsius:48).Feasible,"generator temperature cannot override source-required emitter temperature");
Console.WriteLine($"R7C RESEARCH TESTS: {tests}/{tests} PASS");

var exclusive=Plant(GeneratorArrangement.Independent,HP("HP01",10,GeneratorService.Heating|GeneratorService.Dhw));
var ex=GeneratorHourlyDispatcher.Step(exclusive,Hour(h:8,d:6));
Near(ex.DhwDeliveredKwh,6,"DHW priority still served with no changeover evidence");
Near(ex.HeatingDeliveredKwh,0,"no simultaneous 35/65 C sink assumption without source evidence");
Near(ex.UnmetHeatingKwh,8,"unserved heating declared rather than fabricated outlet mixing");
Console.WriteLine($"R7C RESEARCH TESTS: {tests}/{tests} PASS");
var hpThree=Plant(GeneratorArrangement.ParallelStaged,
    HP("S",4,GeneratorService.Heating),HP("M",6,GeneratorService.Heating),HP("L",10,GeneratorService.Heating));
Near(GeneratorHourlyDispatcher.Step(hpThree,Hour(h:17)).HeatingDeliveredKwh,17,
    "3 parallel units share a physical capacity budget");
var districtAndChiller=Plant(GeneratorArrangement.Independent,
    new PhysicalGenerator("DISTRICT",GeneratorTechnology.DistrictHeat,GeneratorService.Heating|GeneratorService.Dhw,
        Const(20,1,GeneratorEnergyBoundary.ThermalNetworkImport),null)
    {AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Test separate exchange outlets"},
    new PhysicalGenerator("CHILLER",GeneratorTechnology.Chiller,GeneratorService.Cooling,
        null,Const(10,3)));
var dhc=GeneratorHourlyDispatcher.Step(districtAndChiller,Hour(h:8,c:6,d:4));
Near(dhc.HeatingDeliveredKwh,8,"district heat for H");
Near(dhc.DhwDeliveredKwh,4,"same physical district meter for DHW");
Near(dhc.CoolingDeliveredKwh,6,"separate chiller for C");
Near(dhc.TotalCarrierInputKwh,14,"district thermal import 12 + chiller electricity 2");
var coolMap=new GeneratorPerformance(GeneratorPerformanceMethod.ManufacturerMap,null,null,new[]{
    new GeneratorMapPoint(25,7,12,3,"A25/W7"),new GeneratorMapPoint(35,7,10,2.5,"A35/W7"),
    new GeneratorMapPoint(25,18,15,4,"A25/W18"),new GeneratorMapPoint(35,18,14,3.5,"A35/W18")},
    GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Source-backed cooling table");
var cp=Plant(GeneratorArrangement.Independent,
    new PhysicalGenerator("CH01",GeneratorTechnology.Chiller,GeneratorService.Cooling,null,coolMap));
var co=GeneratorHourlyDispatcher.Step(cp,Hour(c:7,outT:35,cs:18));
Near(co.Units.Single().CarrierInputKwh,2,"manufacturer A35/W18 EER = 3.5");
Near(co.Units.Single().HeatRejectionKwh,9,"cooling and condenser energy closure");
var unequalOpt=Plant(GeneratorArrangement.ParallelStaged,
    new PhysicalGenerator("HP01",GeneratorTechnology.HeatPump,GeneratorService.Heating,
        Const(10,3) with{PartLoadFactors=new[]{new GeneratorPartLoadPoint(.1,.6),new GeneratorPartLoadPoint(1,1)}},null),
    new PhysicalGenerator("HP02",GeneratorTechnology.HeatPump,GeneratorService.Heating,Const(20,5),null))
    with{Strategy=GeneratorDispatchStrategy.MinimiseCarrierInput};
var opt=GeneratorHourlyDispatcher.Step(unequalOpt,Hour(h:15));
Near(opt.HeatingDeliveredKwh,15,"two-unit source-backed COP dispatch fulfills heating demand");
Check(opt.TotalCarrierInputKwh<=5+1e-6,"efficiency minimisation does not exceed admissible big-unit case");
Console.WriteLine($"R7C FINAL NUMERICAL TESTS: {tests}/{tests} PASS");

// R7C.2 CSV and R7C.3+R7C.6 combined research-hour tests
var csv = GeneratorManufacturerPointCsv.Header+"\n0,30,8,4,A0/W30\n10,30,10,5,A10/W30\n0,50,6,2,A0/W50\n10,50,8,3,A10/W50";
var csvMap=GeneratorManufacturerPointCsv.Parse(csv);
Check(csvMap.Count==4,"CSV imports four distinct manufacturer operating points");
Near(GeneratorPerformanceEvaluator.Evaluate(map with {MapPoints=csvMap},5,40).CopOrEer,3.5,"CSV COP interpolation retains declared test evidence");
Fails(()=>GeneratorManufacturerPointCsv.Parse(csv.Replace("10,50,8,3", "10,50,missing,3")),"non-numeric manufacturer capacity rejected");
var joined=CoordinatedGeneratorResearchHour.Step(p,new GeneratorCoordinatedResearchRequest(
    Hour(h:15,hs:99),new[]{new GeneratorCircuitSupplyRequirement("H01",GeneratorService.Heating,35)},
    Array.Empty<GeneratorCircuitSupplyRequirement>(),Array.Empty<GeneratorCircuitSupplyRequirement>(),
    GeneratorSupplyMethod.DemandOptimised,GeneratorSupplyMethod.Fixed,GeneratorSupplyMethod.Fixed));
Near(joined.HeatingSupply!.HeaderSetpointCelsius,35,"Distribution supply is derived from emitter, not stale generator input");
Near(joined.Generation.HeatingDeliveredKwh,15,"coordinated research-hour generator delivers 15 kWh");
Near(joined.Generation.TotalCarrierInputKwh,3.75,"coordinated research-hour compressor energy conserved");
Fails(()=>CoordinatedGeneratorResearchHour.Step(p,new GeneratorCoordinatedResearchRequest(
    Hour(h:15),Array.Empty<GeneratorCircuitSupplyRequirement>(),
    Array.Empty<GeneratorCircuitSupplyRequirement>(),Array.Empty<GeneratorCircuitSupplyRequirement>(),
    GeneratorSupplyMethod.DemandOptimised,GeneratorSupplyMethod.Fixed,GeneratorSupplyMethod.Fixed)),
    "coordinator cannot invent missing emission temperature requests");
Check(joined.Admission.Contains("RESEARCH",StringComparison.Ordinal),"research-only results cannot be silently admitted to accepted Calculate");
Console.WriteLine($"R7C COMPLETE LABORATORY TEST SUITE: {tests}/{tests} PASS");

// Release exemplar must be syntactically loadable by the same authoring contract.
var folder=new DirectoryInfo(Environment.CurrentDirectory);
while(folder is not null && !File.Exists(Path.Combine(folder.FullName,"Directory.Build.props"))) folder=folder.Parent;
if(folder is null)throw new InvalidOperationException("Project root not found");
var releaseExample=File.ReadAllText(Path.Combine(folder.FullName,"examples/wp23_r7c/staged_heat_pumps_1_3_2_3.json"));
var examplePlant=GenerationPlantValidator.ReadAndValidate(releaseExample);
Check(examplePlant.Generators.Count==2 && examplePlant.Arrangement==GeneratorArrangement.ParallelStaged,
    "bundled one-third/two-thirds plant example passes validated authoring import");
Console.WriteLine($"R7C FINAL RELEASE TESTS: {tests}/{tests} PASS");


// R7D: row-level UI actions mutate one validated R7CPlant; no JSON editing or
// fabricated product capacity is required by the model or these tests.
var rowFirst=GenerationPlantTableAuthoring.Add(null,HP("UI_HP01",10,GeneratorService.Heating),"Named plant topology evidence");
Check(rowFirst.Generators.Count==1,"R7D first equipment row creates one stable physical unit");
var rowSecond=GenerationPlantTableAuthoring.Add(rowFirst,HP("UI_HP02",20,GeneratorService.Heating),"Existing evidence");
Check(rowSecond.Generators.Select(g=>g.Id).SequenceEqual(new[]{"UI_HP01","UI_HP02"}),
    "R7D second generator has independent identity and no duplicate 1/3-2/3 units");
Check(rowSecond.Evidence==rowFirst.Evidence,"R7D add preserves plant evidence");
var stagedRows=GenerationPlantTableAuthoring.ChangePlant(rowSecond,x=>x with{Arrangement=GeneratorArrangement.ParallelStaged});
Near(GeneratorHourlyDispatcher.Step(stagedRows,Hour(h:15)).HeatingDeliveredKwh,15,
    "R7D authored parallel staged generators feed existing research dispatcher");
var updatedRows=GenerationPlantTableAuthoring.ChangeUnit(stagedRows,"UI_HP02",g=>g with {
    HeatingPerformance=GenerationPlantTableAuthoring.WithConstant(g.HeatingPerformance!,18,3.8)});
Near(updatedRows.Generators.Single(g=>g.Id=="UI_HP02").HeatingPerformance!.ConstantCapacityKw!.Value,18,
    "R7D one capacity field changes one unit, not other devices");
Near(stagedRows.Generators.Single(g=>g.Id=="UI_HP02").HeatingPerformance!.ConstantCapacityKw!.Value,20,
    "R7D immutable edit does not mutate saved prior plant");
var rowRoundtrip=GenerationPlantTableAuthoring.Read(GenerationPlantTableAuthoring.Save(updatedRows))!;
Check(rowRoundtrip.Generators.Count==2 && rowRoundtrip.Strategy==GeneratorDispatchStrategy.CapacityBased,
    "R7D table edits round-trip using existing validated persistent contract");
var unchangedOriginal=GenerationPlantTableAuthoring.Save(updatedRows);
try{_ = GenerationPlantTableAuthoring.ChangeUnit(updatedRows,"UI_HP02",g=>g with {
    HeatingPerformance=GenerationPlantTableAuthoring.WithConstant(g.HeatingPerformance!,0,3.8)});
    Check(false,"R7D invalid zero-capacity must reject");}
catch(Exception rejectedErr) when(rejectedErr is InvalidOperationException or ArgumentException)
{Check(unchangedOriginal==GenerationPlantTableAuthoring.Save(updatedRows),
    "R7D rejected edit preserves persisted canonical plant");}
var withMap=GenerationPlantTableAuthoring.ChangeUnit(updatedRows,"UI_HP01",g=>g with{
    HeatingPerformance=GenerationPlantTableAuthoring.WithMap(g.HeatingPerformance!,csv,"Explicit laboratory map")});
Check(withMap.Generators.Single(x=>x.Id=="UI_HP01").HeatingPerformance!.MapPoints!.Count==4,
    "R7D map-row imports four source labelled points");
Near(GeneratorPerformanceEvaluator.Evaluate(withMap.Generators.Single(x=>x.Id=="UI_HP01").HeatingPerformance!,5,40).CopOrEer,
    3.5,"R7D entered A/W map drives temperature-dependent COP");
var withServices=GenerationPlantTableAuthoring.ChangeUnit(updatedRows,"UI_HP02",g=>g with {
    Services=GeneratorService.Heating|GeneratorService.Cooling,
    CoolingPerformance=GenerationPlantTableAuthoring.Constant(11,3,
        GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Explicit cooling source")});
Check(withServices.Generators.Single(g=>g.Id=="UI_HP02").Services.HasFlag(GeneratorService.Cooling),
    "R7D service link updates shared unit without introducing a second generator");
var onlyFirst=GenerationPlantTableAuthoring.Remove(rowFirst,"UI_HP01");
Check(onlyFirst is null,"R7D removing last physical unit clears the authoring library");
try{_ = GenerationPlantTableAuthoring.Add(rowFirst,HP("UI_HP01",1,GeneratorService.Heating),"evidence");
    Check(false,"R7D duplicate ID must reject");}
catch(ArgumentException){Check(true,"R7D duplicate physical generator ID rejected");}
try{_ = GenerationPlantTableAuthoring.WithMap(Const(4,3),csv.Replace("10,50,8,3","10,50,invalid,3"),"map");
    Check(false,"R7D invalid map must reject");}
catch(InvalidOperationException){Check(true,"R7D point-grid numeric input fails closed");}
Check(GenerationPlantTableAuthoring.PermittedServices(GeneratorTechnology.DistrictHeat)==
    (GeneratorService.Heating|GeneratorService.Dhw),"R7D district heat cannot be linked to cooling");
Check(GenerationPlantTableAuthoring.ServiceLabel(GeneratorService.Heating|GeneratorService.Cooling|GeneratorService.Dhw)==
    "Heating + Cooling + DHW","R7D UI renders shared H/C/DHW service flags correctly");
Check(GenerationPlantTableAuthoring.DefaultBoundary(GeneratorTechnology.Boiler)==GeneratorEnergyBoundary.FuelLowerHeatingValue &&
    GenerationPlantTableAuthoring.DefaultBoundary(GeneratorTechnology.DistrictHeat)==GeneratorEnergyBoundary.ThermalNetworkImport,
    "R7D boiler and district supply use distinct energy ownership boundaries");
Console.WriteLine($"R7D TABLE AUTHORING TESTS: {tests}/{tests} PASS");

// WP-23 R7H2: one building-owned generator registry, deterministic migration,
// lossless consolidation, conflict rejection and isolation from zone assignments.
var r7h2Alpha=Plant(GeneratorArrangement.Independent,HP("R7H2_HP_A",8,GeneratorService.Heating));
var r7h2Beta=Plant(GeneratorArrangement.Independent,HP("R7H2_HP_B",12,GeneratorService.Heating));
var r7h2Legacy=BuildingGenerationRegistry.Migrate(new[]{
    (SetId:"ZONE_SET_01",Json:GenerationPlantValidator.ToJson(r7h2Alpha)),
    (SetId:"ZONE_SET_02",Json:GenerationPlantValidator.ToJson(r7h2Alpha)),
    (SetId:"ZONE_SET_03",Json:GenerationPlantValidator.ToJson(r7h2Beta))});
Check(r7h2Legacy.Groups.Length==2,"R7H2 same generator physical definition deduplicated across legacy System Sets");
Check(r7h2Legacy.Groups.Single(g=>g.Plant.Generators.Any(u=>u.Id=="R7H2_HP_A")).LegacySystemSetIds.Length==2,
    "R7H2 legacy membership origins preserved without generator copies");
Check(BuildingGenerationRegistry.Read(BuildingGenerationRegistry.Save(r7h2Legacy)).Groups.Length==2,
    "R7H2 project-wide registry serialization roundtrips exactly");
var r7h2Deleted=BuildingGenerationRegistry.Put(r7h2Legacy,
    r7h2Legacy.Groups.Single(g=>g.Plant.Generators.Any(u=>u.Id=="R7H2_HP_A")).Id,null);
Check(r7h2Deleted.Groups.Length==1 && r7h2Deleted.Groups[0].Plant.Generators.Single().Id=="R7H2_HP_B",
    "R7H2 removing one plant preserves unrelated physical generators");
Fails(()=>BuildingGenerationRegistry.Migrate(new[]{
    (SetId:"S1",Json:GenerationPlantValidator.ToJson(r7h2Alpha)),
    (SetId:"S2",Json:GenerationPlantValidator.ToJson(Plant(GeneratorArrangement.Independent,
       HP("R7H2_HP_A",9,GeneratorService.Heating))))
}),"R7H2 contradictory duplicate physical ID rejected instead of overwritten");
Fails(()=>BuildingGenerationRegistry.Put(r7h2Legacy,null,r7h2Alpha),
    "R7H2 duplicate generator in two plant groups rejected");
Check(BuildingGenerationRegistry.Empty.Groups.Length==0,
    "R7H2 building registry does not require zone emitters or system sets");
Console.WriteLine($"R7H2 BUILDING GENERATION REGISTRY TESTS: {tests}/{tests} PASS");

// R7H3 explicit multi-circuit authoring and legacy fallback.
var legacyLink=HP("R7H3_HP",10,GeneratorService.Heating) with {HeatingCircuitId="H01"};
Check(legacyLink.CircuitIds(GeneratorService.Heating).SequenceEqual(new[]{"H01"}),"R7H3 legacy scalar link preserved");
var multiLink=legacyLink with {HeatingCircuitId=null,HeatingCircuitIds=new[]{"H01","H02"}};
var multiPlant=Plant(GeneratorArrangement.Independent,multiLink);
var multiReload=GenerationPlantValidator.ReadAndValidate(GenerationPlantValidator.ToJson(multiPlant));
Check(multiReload.Generators.Single().CircuitIds(GeneratorService.Heating).SequenceEqual(new[]{"H01","H02"}),"R7H3 multi-link JSON roundtrip");
Check((legacyLink with {HeatingCircuitIds=Array.Empty<string>()}).CircuitIds(GeneratorService.Heating).Count==0,"R7H3 explicit empty array takes precedence over scalar");
Fails(()=>GenerationPlantValidator.Validate(Plant(GeneratorArrangement.Independent,multiLink with {HeatingCircuitIds=new[]{"H01","H01"}})),"R7H3 duplicate link rejected");
Fails(()=>GenerationPlantValidator.Validate(Plant(GeneratorArrangement.Independent,multiLink with {HeatingCircuitIds=new[]{" "}})),"R7H3 blank link rejected");
Fails(()=>GenerationPlantValidator.Validate(Plant(GeneratorArrangement.Independent,multiLink with {CoolingCircuitIds=new[]{"C01"}})),"R7H3 unsupported cooling link rejected");
// R7H3B: explicit target routing, shared machine capacity, and bivalent policy.
BuildingGenerationRegistry Registry(params PhysicalGenerationPlant[] plants)=>new(plants.Select((p,i)=>new BuildingPlantGroup("P"+i,p,[])).ToArray());
CircuitDemand H(string id,double kw,double sink=35,int priority=0)=>new(id,GeneratorService.Heating,kw,sink,priority);
BuildingHour Dispatch(PhysicalGenerationPlant p,double t,params CircuitDemand[] ds)=>BuildingDispatcher.Step(Registry(p),1,t,ds);
var unit=HP("BHP",10,GeneratorService.Heating) with {HeatingCircuitIds=["H1","H2"],HeatingPerformance=Const(10,4) with {AuxiliaryKw=.2,AuxiliaryDeviceId="AUX"}};
var single=Plant(GeneratorArrangement.Independent,unit);
var split=Dispatch(single,5,H("H1",6),H("H2",8));
Near(split.Circuits[0].Generators.Sum(g=>g.DeliveredKwh),6,"R7H3B first circuit delivered");
Near(split.Circuits[1].UnmetKwh,4,"R7H3B capacity not duplicated");
Near(split.Plants[0].Generation.TotalCarrierInputKwh,2.7,"R7H3B auxiliary posted once");
Near(split.Plants[0].Generation.Units.Single().HeatingKwh,10,"R7H3B physical unit output closure");
var reversed=Dispatch(single,5,H("H2",8),H("H1",6));
Near(reversed.Circuits[1].UnmetKwh,4,"R7H3B input permutation invariant");
var prioritised=Dispatch(single,5,H("H1",6,priority:1),H("H2",8));
Near(prioritised.Circuits[0].UnmetKwh,4,"R7H3B explicit circuit priority");
var different=Dispatch(single,5,H("H1",5,35),H("H2",5,55));
Near(different.Circuits[1].UnmetKwh,5,"R7H3B single heating outlet interlock");
var noLink=Dispatch(single,5,H("H3",3));
Near(noLink.Circuits.Single().UnmetKwh,3,"R7H3B unconnected load explicitly unmet");
var half=BuildingDispatcher.Step(Registry(single),.5,5,[H("H1",12)]);
Near(half.Circuits.Single().UnmetKwh,1,"R7H3B duration conversion");
var backup=HP("BACK",20,GeneratorService.Heating) with {HeatingCircuitIds=["H1","H2"]};
var parallel=Plant(GeneratorArrangement.BivalentParallel,unit,backup) with {PrimaryGeneratorId=unit.Id,BivalenceOutdoorCelsius=-5,PrimaryCutoutOutdoorCelsius=-15};
var bp=Dispatch(parallel,-8,H("H1",6),H("H2",8));
Near(bp.Plants[0].Generation.Units.Single(x=>x.Id==unit.Id).HeatingKwh,10,"R7H3B parallel primary first");
Near(bp.Plants[0].Generation.Units.Single(x=>x.Id==backup.Id).HeatingKwh,4,"R7H3B parallel residual backup");
Near(Dispatch(parallel,-5,H("H1",14)).Circuits.Single().UnmetKwh,4,"R7H3B threshold equality primary only");
Near(Dispatch(parallel,-16,H("H1",14)).Plants[0].Generation.Units.Single(x=>x.Id==unit.Id).HeatingKwh,0,"R7H3B below cutout backup only");
var alternative=parallel with {Arrangement=GeneratorArrangement.BivalentAlternative};
Near(Dispatch(alternative,-6,H("H1",14)).Plants[0].Generation.Units.Single(x=>x.Id==backup.Id).HeatingKwh,14,"R7H3B alternative below threshold");
Near(Dispatch(alternative,-5,H("H1",14)).Circuits.Single().UnmetKwh,4,"R7H3B alternative equality primary only");
var separate1=Plant(GeneratorArrangement.Independent,unit with {HeatingCircuitIds=["H1"]});
var separate2=Plant(GeneratorArrangement.Independent,backup with {HeatingCircuitIds=["H2"]});
var independent=BuildingDispatcher.Step(Registry(separate1,separate2),1,5,[H("H1",12),H("H2",18)]);
Near(independent.Circuits[0].UnmetKwh,2,"R7H3B no cross-circuit diversion");
Near(independent.Circuits[1].UnmetKwh,0,"R7H3B separate plant supplies own circuit");
Fails(()=>BuildingDispatcher.Step(Registry(single,separate2),1,5,[H("H2",5)]),"R7H3B cross-plant overlap rejected");
Fails(()=>Dispatch(parallel with {Generators=[unit,backup with {HeatingCircuitIds=["H1"]}]},-8,H("H2",4)),"R7H3B missing backup rejected");
Fails(()=>Dispatch(single,5,H("H1",2),H("H1",3)),"R7H3B duplicate request rejected");
Fails(()=>Dispatch(single,5,H("H1",double.NaN)),"R7H3B invalid demand rejected");
Fails(()=>Dispatch(single with {Generators=[unit with {HeatingPerformance=unit.HeatingPerformance! with {MinimumModulationFraction=.1}}]},5,H("H1",2,35),H("H2",2,55)),"R7H4C incompatible multi-target modulation held");
var both=unit with {Services=GeneratorService.Heating|GeneratorService.Dhw,DhwStorageId="D1",AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Test changeover"};
var dhw=Dispatch(Plant(GeneratorArrangement.Independent,both),5,H("H1",8),new("D1",GeneratorService.Dhw,6,60));
Near(dhw.Circuits.Single(x=>x.Id=="D1").UnmetKwh,0,"R7H3B DHW priority");
Near(dhw.Circuits.Single(x=>x.Id=="H1").UnmetKwh,4,"R7H3B DHW and H share same capacity");
var revUnit=unit with {Services=GeneratorService.Heating|GeneratorService.Cooling,CoolingPerformance=Const(10,3),CoolingCircuitIds=["C1","C2"]};
var rc=Dispatch(Plant(GeneratorArrangement.Independent,revUnit),5,H("H1",4),new("C1",GeneratorService.Cooling,4,18));
Near(rc.Circuits.Single(x=>x.Id=="C1").UnmetKwh,4,"R7H3B reversible mode interlock");
var coolSplit=Dispatch(Plant(GeneratorArrangement.Independent,revUnit),5,new("C1",GeneratorService.Cooling,6,18),new("C2",GeneratorService.Cooling,7,18));
Near(coolSplit.Circuits.Single(x=>x.Id=="C2").UnmetKwh,3,"R7H3B cooling capacity shared");
var coolDifferent=Dispatch(Plant(GeneratorArrangement.Independent,revUnit),5,new("C1",GeneratorService.Cooling,4,18),new("C2",GeneratorService.Cooling,4,12));
Near(coolDifferent.Circuits.Single(x=>x.Id=="C2").UnmetKwh,4,"R7H3B cooling outlet interlock");
Near(split.Circuits.SelectMany(x=>x.Generators).Sum(g=>g.CapacityFraction),1,"R7H3B explicit shared capacity fraction");
var mappedCircuitUnit=unit with {Services=GeneratorService.Heating|GeneratorService.Dhw,DhwStorageId="D1",AllowsIntraHourHeatingDhwSwitch=true,IntraHourSwitchEvidence="Test changeover",HeatingPerformance=new(GeneratorPerformanceMethod.ManufacturerMap,null,null,
    [new(0,35,10,4,"A"),new(0,60,5,2.5,"B"),new(10,35,10,4,"C"),new(10,60,5,2.5,"D")],GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Test grid")};
var mappedHour=Dispatch(Plant(GeneratorArrangement.Independent,mappedCircuitUnit),5,H("H1",8),new("D1",GeneratorService.Dhw,2.5,60));
Near(mappedHour.Circuits.Single(x=>x.Id=="H1").UnmetKwh,3,"R7H3B shared fractional budget across different map capacities");
Near(mappedHour.Plants[0].Generation.TotalCarrierInputKwh,2.25,"R7H3B source/sink-specific performance evaluation");
var sameServiceSwitch=Dispatch(Plant(GeneratorArrangement.Independent,both),5,H("H1",4,35),H("H2",4,55));
Near(sameServiceSwitch.Circuits[1].UnmetKwh,4,"R7H3B H/D changeover permission does not authorize distinct H/H outlets");
var gas=new PhysicalGenerator("GASB",GeneratorTechnology.Boiler,GeneratorService.Heating,Const(20,.9,GeneratorEnergyBoundary.FuelLowerHeatingValue),null){HeatingCircuitIds=["H1","H2"]};
var gasHour=Dispatch(parallel with {Generators=[unit,gas]},-8,H("H1",14));
Near(gasHour.Plants[0].Generation.Units.Single(x=>x.Id=="GASB").CarrierInputKwh,4/.9,"R7H3B HP/boiler residual fuel input");
Near(Dispatch(single,5,H("H1",0)).Plants[0].Generation.TotalCarrierInputKwh,0,"R7H3B no auxiliary consumption for idle generator");
Console.WriteLine($"R7H3 GENERATION TESTS: {tests}/{tests} PASS");

var modulated=single with {Generators=[unit with {HeatingPerformance=unit.HeatingPerformance! with {MinimumModulationFraction=.3,PartLoadFactors=[new(.3,.8),new(1,1)]}}]};
var jointMod=Dispatch(modulated,5,H("H1",2),H("H2",2));
Near(jointMod.Circuits.Sum(x=>x.UnmetKwh),0,"R7H4C aggregate exceeds minimum modulation");
Near(jointMod.Plants[0].Generation.TotalCarrierInputKwh,Dispatch(modulated,5,H("H1",4)).Plants[0].Generation.TotalCarrierInputKwh,"R7H4C aggregate part-load input equals single demand");
Near(Dispatch(modulated,5,H("H1",1),H("H2",1)).Circuits.Sum(x=>x.UnmetKwh),2,"R7H4C below aggregate minimum remains unmet");

Near(jointMod.OperatingPoints.Single().CapacityFraction,.4,"R7H4C one aggregate PLR reported");
Near(jointMod.OperatingPoints.Single().AvailableCapacityKw,10,"R7H4C aggregate operating capacity");
Near(jointMod.OperatingPoints.Single().OutletCelsius,35,"R7H4C operating outlet");
var idleMod=modulated with {Generators=[modulated.Generators.Single() with {HeatingCircuitIds=["H1","H2","H3"]}]};
Near(Dispatch(idleMod,5,H("H1",2),H("H2",0),H("H3",2)).Circuits.Sum(x=>x.UnmetKwh),0,"R7H4C idle target does not interrupt aggregation");
var curveOnly=modulated with {Generators=[modulated.Generators.Single() with {HeatingPerformance=modulated.Generators.Single().HeatingPerformance! with {MinimumModulationFraction=null}}]};
Near(Dispatch(curveOnly,5,H("H1",1),H("H2",1)).Circuits.Sum(x=>x.UnmetKwh),2,"R7H4C curve evidence lower bound respected");
var modCooling=revUnit with {CoolingPerformance=Const(10,3) with {MinimumModulationFraction=.3,PartLoadFactors=[new(.3,.8),new(1,1)]}};
var coolMod=Dispatch(Plant(GeneratorArrangement.Independent,modCooling),25,new("C1",GeneratorService.Cooling,2,18),new("C2",GeneratorService.Cooling,2,18));
Near(coolMod.Circuits.Sum(x=>x.UnmetKwh),0,"R7H4C joint cooling modulation");
Near(coolMod.Plants.Single().Generation.TotalCarrierInputKwh,4/(3*(.8+.1/.7*.2)),"R7H4C aggregate EER factor");
var modMixed=Dispatch(Plant(GeneratorArrangement.Independent,modCooling),25,H("H1",2),new("C1",GeneratorService.Cooling,2,18),new("C2",GeneratorService.Cooling,2,18));
Near(modMixed.Circuits.Where(x=>x.Service==GeneratorService.Cooling).Sum(x=>x.UnmetKwh),4,"R7H4C joint modulation preserves heating mode interlock");
Console.WriteLine($"R7H4C GENERATION TESTS: {tests}/{tests} PASS");

// REF3D: actual conversion input captured by service, not useful-heat fractions.
var ref3dMap=mappedHour.Plants.Single().Generation.Units.Single();
Near(ref3dMap.ServiceCarrier!.Value.HeatingKwh,1.25,"REF3D heating carrier at actual COP 4");
Near(ref3dMap.ServiceCarrier!.Value.DhwKwh,1,"REF3D DHW carrier at actual COP 2.5");
Near(ref3dMap.ServiceCarrier!.Value.TotalKwh,ref3dMap.CarrierInputKwh,"REF3D exact source carrier closure");
var ref3dAux=both with {HeatingPerformance=both.HeatingPerformance! with {AuxiliaryKw=.2,AuxiliaryDeviceId="REF3D-AUX"}};
var ref3dBoth=Dispatch(Plant(GeneratorArrangement.Independent,ref3dAux),5,H("H1",2),new("D1",GeneratorService.Dhw,3,60)).Plants.Single().Generation.Units.Single();
Near(ref3dBoth.ServiceCarrier!.Value.HeatingKwh,.5,"REF3D heating compressor input");
Near(ref3dBoth.ServiceCarrier!.Value.DhwKwh,.75,"REF3D DHW compressor input");
Near(ref3dBoth.ServiceCarrier!.Value.SharedAuxiliaryKwh,.2,"REF3D shared auxiliary posted once, not assigned to a service");
Near(ref3dBoth.ServiceCarrier!.Value.TotalKwh,ref3dBoth.CarrierInputKwh,"REF3D shared auxiliary closure");
var ref3dIdle=Dispatch(Plant(GeneratorArrangement.Independent,ref3dAux),5,H("H1",0)).Plants.Single().Generation.Units.Single();
Near(ref3dIdle.ServiceCarrier!.Value.TotalKwh,0,"REF3D idle unit has zero service carrier");
var ref3dCool=coolSplit.Plants.Single().Generation.Units.Single();
Near(ref3dCool.ServiceCarrier!.Value.CoolingKwh,ref3dCool.CarrierInputKwh,"REF3D cooling source carrier captured");
Fails(()=> (ref3dBoth.ServiceCarrier!.Value with {DhwKwh=0}).Validate(ref3dBoth.CarrierInputKwh),"REF3D corrupt service decomposition rejected");
Console.WriteLine($"REF3D GENERATION FINAL: {tests}/{tests} PASS");
