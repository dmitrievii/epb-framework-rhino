using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var checks = 0;
void Pass(bool ok,string label){checks++; if(!ok)throw new Exception("FAIL "+label); Console.WriteLine("PASS "+label);}
void Reject(Action action,string code,string label)
{
    bool found=false;
    try{action();}catch(InvalidOperationException ex){found=ex.Message.Contains("EN4-6A1-"+code,StringComparison.Ordinal);}
    Pass(found,label+" ["+code+"]");
}
EawEn15316Part4BoilerAuthoring Author(EawEn15316Part4BoilerDataRoute route=EawEn15316Part4BoilerDataRoute.DefaultValues)=>new(
    route,"NaturalGas","CONVENTIONAL_BOILER","BURNER_SOURCE_DEFINED","CTRL_SOURCE_DEFINED",
    "HYDRAULIC_TOPOLOGY_SOURCE_DEFINED","BOILER_ROOM_AUTHORED",
    route==EawEn15316Part4BoilerDataRoute.DefaultValues?"STANDARD:EN15316-4-1:2017/ANNEX_B/AT_ANNEX_A_SELECTION":
    route==EawEn15316Part4BoilerDataRoute.ProductValues?"PRODUCT:boiler-test-data-id":"MEASUREMENT:verified-test-id",
    route==EawEn15316Part4BoilerDataRoute.DefaultValues,
    new []{"BOILER_FAN_01"},new []{"HEATING_CIRC_PUMP_01"},"ZONE_MANAGER:SOURCE_AUDITED");
var basic = new EawHeatGeneratorData(H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,15,
    true,"GAS_BOILER",null,"BOILER_ROOM",null,null,null,null,null,null,new H5056SystemOverrides(),true,
    "ZONE_MANAGER:CLASSIFIED") { En15316Part4BoilerAuthoring=Author() };
var resolved=UniversalGenerationRuntime.Resolve(basic);
Pass(resolved.Generators.Count==1 && resolved.Control.Mode=="Single","canonical generator plant preserved");
var boiler=resolved.Generators.Single();
Pass(boiler.Id=="G1" && boiler.En15316Part4Boiler?.GeneratorId==boiler.Id,"existing GeneratorId reused");
Pass(boiler.En15316Part4Boiler?.RatedThermalPowerKilowatts==15,"rated power copied from single authoritative source");
Pass(boiler.En15316Part4Boiler?.GeneratorKind==H5056GeneratorKind.Boiler,"generator type canonical");
Pass(boiler.En15316Part4Boiler?.Carrier==H5056EnergyCarrier.NaturalGas,"carrier canonical");
Pass(boiler.En15316Part4Boiler?.Route==EawEn15316Part4BoilerDataRoute.DefaultValues,"explicit default method frozen");
Pass(boiler.En15316Part4Boiler?.AnnexBDefaultsExplicitlySelected==true,"Annex B must be affirmative");
Pass(boiler.En15316Part4Boiler?.GenerationOnlyAuxiliaryDeviceIds.Single()=="BOILER_FAN_01","dedicated boiler auxiliary classified");
Pass(boiler.En15316Part4Boiler?.DistributionPumpDeviceIds.Single()=="HEATING_CIRC_PUMP_01","distribution pump not generator-owned");
Pass(boiler.En15316Part4Boiler?.GenerationOnlyAuxiliaryDeviceIds.Intersect(boiler.En15316Part4Boiler.DistributionPumpDeviceIds).Count()==0,"exclusive auxiliary ownership lists");
Pass(En15316Part4BoilerContractRuntime.Boundary.Contains("NO_EN4_NUMERICAL_POSTING"),"Stage6A1 non-posting boundary");
var genProduct=UniversalGenerationRuntime.Resolve(basic with{En15316Part4BoilerAuthoring=Author(EawEn15316Part4BoilerDataRoute.ProductValues)});
Pass(genProduct.Generators.Single().En15316Part4Boiler!.Route==EawEn15316Part4BoilerDataRoute.ProductValues,"product route frozen");
var genMeasured=UniversalGenerationRuntime.Resolve(basic with{En15316Part4BoilerAuthoring=Author(EawEn15316Part4BoilerDataRoute.MeasuredValues)});
Pass(genMeasured.Generators.Single().En15316Part4Boiler!.Route==EawEn15316Part4BoilerDataRoute.MeasuredValues,"measured route frozen");
Pass(!genMeasured.Generators.Single().En15316Part4Boiler!.AnnexBDefaultsExplicitlySelected,"measured route no silent default");
var cond=UniversalGenerationRuntime.Resolve(basic with {GeneratorKind=H5056GeneratorKind.CondensingBoiler});
Pass(cond.Generators.Single().En15316Part4Boiler is not null,"condensing-boiler eligible");
var combination=UniversalGenerationRuntime.Resolve(basic with {GeneratorKind=H5056GeneratorKind.CombinationBoiler});
Pass(combination.Generators.Single().En15316Part4Boiler is not null,"combination-boiler eligible");
var legacy=UniversalGenerationRuntime.Resolve(basic with { En15316Part4BoilerAuthoring=null});
Pass(legacy.Generators.Single().En15316Part4Boiler is null,"legacy generator remains untouched opt-in");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with { GeneratorKind=H5056GeneratorKind.HeatPump,EnergyCarrier=H5056EnergyCarrier.Electricity }),"003","cannot attach boiler to heat pump");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with { EnergyCarrier=H5056EnergyCarrier.DistrictHeat }),"004","district heating is not boiler fuel");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {RatedPowerKilowatts=null}),"005","cannot infer generator sizing");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {RatedPowerKilowatts=double.NaN}),"005","reject nonfinite rating");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {Route=(EawEn15316Part4BoilerDataRoute)7}}),"006","invalid route closed");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {GeneratorFuelId="HeatingOil"}}),"007","carrier identity mismatch");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {BurnerTypeId=""}}),"008","Table 5 classification not invented");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {Source="CALCULATE:GUESS"}}),"009","not Calculate authored");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {EvidenceReference=""}}),"010","source required");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {AnnexBDefaultsExplicitlySelected=false}}),"011","Annex B explicitly opt-in");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {EvidenceReference="PRODUCT:boiler"}}),"012","default route cannot claim product evidence");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author(EawEn15316Part4BoilerDataRoute.ProductValues) with {AnnexBDefaultsExplicitlySelected=true}}),"013","no hybrid product/AnnexB implicit switch");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author(EawEn15316Part4BoilerDataRoute.MeasuredValues) with {EvidenceReference="PRODUCT:measurement"}}),"014","measured route needs measured evidence");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {GenerationOnlyAuxiliaryDeviceIds=null!}}),"015","device lists required");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {GenerationOnlyAuxiliaryDeviceIds=new []{"HEATING_CIRC_PUMP_01"}}}),"016","generator/distribution double counting forbidden");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {DistributionPumpDeviceIds=new []{"DUP","DUP"}}}),"016","duplicate distribution identity forbidden");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateFrozen(boiler with {Id="G_FAKE"}),"020","tampered frozen generator identity");
Reject(()=>En15316Part4BoilerContractRuntime.ValidateFrozen(boiler with {RatedThermalPowerKilowatts=7}),"021","tampered frozen power");
var heat=new EawHeatingSystemData(Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>(),null,null,null,basic,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,true,"fixture")
    {ResolvedGenerationPlant=resolved};
var systems=new EawBuildingSystems { Heating=new[]{new EawHeatingSystem { Data=heat }} };
var audit=En15316Part4BoilerContractRuntime.Audit(systems);
Pass(audit.BoilerContracts==1 && audit.Generators.Count==1,"one frozen boiler in building audit");
Pass(audit.Generators.Single().SourceGraphNode=="HEATING:0/HEAT_GENERATOR:G1","namespace generator identity per heating system");
Pass(audit.Status=="ALL_SELECTED_BOILERS_FROZEN_CONTRACT_ONLY","snapshot state not confused with normative validation");
Pass(En15316Part4BoilerContractRuntime.Audit(null).BoilerContracts==0,"no fake generator when systems absent");
var unconfigured=new EawBuildingSystems {Heating=new[]{new EawHeatingSystem { Data=heat with {Generator=basic with {En15316Part4BoilerAuthoring=null},ResolvedGenerationPlant=legacy} }}};
Pass(En15316Part4BoilerContractRuntime.Audit(unconfigured).BoilerContracts==0,"unconfigured boiler no EN4 posting");
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {Data=heat with {ResolvedGenerationPlant=null}}}}),"030","authoring must survive ZoneManager freeze");
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {Data=heat with {ResolvedGenerationPlant=legacy}}}}),"032","stale plant lost explicit authored EN4 selection");
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {Data=heat with {Generator=basic with{RatedPowerKilowatts=17}}}}}),"033","changed rating must force authoring re-freeze");
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{new EawHeatingSystem {Data=heat with {Generator=basic with{En15316Part4BoilerAuthoring=Author() with {BurnerTypeId="DIFFERENT"}}}}}}),"033","changed burner selection must force re-freeze");
Reject(()=>UniversalGenerationRuntime.Resolve(basic with {En15316Part4BoilerAuthoring=Author() with {EvidenceReference="STANDARD:EN15316-4-1:2017/ANNEX_B"}}),"012","unresolved Annex A choice is not authoritative");
var fakeGraph=resolved with {Generators=new[]{boiler with {Id="G_OTHER"}}, Control=resolved.Control with {PrimaryGeneratorId="G_OTHER"}};
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{Data=heat with{ResolvedGenerationPlant=fakeGraph}}}}),"020","cross-graph frozen generator ID tamper detected");
// Bivalence still carries exactly the existing two physical generator nodes.
var directDistrict=new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,H5056EnergyCarrier.DistrictHeat,8,false,"DISTRICT",null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,"test");
var bivalent=new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump,H5056EnergyCarrier.Mixed,15,false,"PLANT",null,null,null,null,null,"Parallel",-1,null,new H5056SystemOverrides(),true,"test",basic,directDistrict);
var two=UniversalGenerationRuntime.Resolve(bivalent);
Pass(two.Generators.Count==2,"bivalent topology unchanged");
Pass(two.Generators[0].En15316Part4Boiler?.GeneratorId=="G1"&&two.Generators[1].En15316Part4Boiler is null,"boiler attached only to its own bivalent node");
Pass(En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems{Heating=new[]{new EawHeatingSystem {Data=heat with{Generator=bivalent,ResolvedGenerationPlant=two}}}}).BoilerContracts==1,"dual plant audit counts EN4 source exactly once");
var twoBoilers=UniversalGenerationRuntime.Resolve(bivalent with {Secondary=basic});
Reject(()=>En15316Part4BoilerContractRuntime.Audit(new EawBuildingSystems {Heating=new[]{
    new EawHeatingSystem {Data=heat with {Generator=bivalent with {Secondary=basic},ResolvedGenerationPlant=twoBoilers}}}}),
    "035","a dedicated boiler auxiliary cannot be double owned by two boilers");
Console.WriteLine($"Stage6A1 frozen contract: {checks}/{checks} PASS");
