using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.BuildingIntegration;

var count=0;
void Check(bool condition,string name) { count++;if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS "+name); }
var model=new BuildingModelSnapshot {ModelId="STATIC-TEST",IsValid=true,Zones=new[]{
    new ZoneRecord { ZoneId="Z1",BuildingId="B1",StoreyId="S1",FloorAreaM2=100,VolumeM3=300 },
    new ZoneRecord { ZoneId="Z2",BuildingId="B1",StoreyId="S1",FloorAreaM2=200,VolumeM3=600 },
}};
var a=new EawCanonicalH505xNumericalAdapterResult("test",new[]{
    new H5056HeatingDhwDefinition(new ZoneId("Z1"),H5056HeatingDhwPreset.EfhDistrictHeating70_55,"TEST"),
    new H5056HeatingDhwDefinition(new ZoneId("Z2"),H5056HeatingDhwPreset.EfhDistrictHeating70_55,"TEST")
    { HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:12.5,SourceId:"TEST_OVERRIDE") },
},Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>(),
Array.Empty<IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingDefinition>(),
Array.Empty<EawCanonicalH505xCapability>(),true,"TEST");
var snap=StaticPhysicalSystemResolver.Resolve(model,a);
EawStaticPhysicalValue Get(string zone,string key)=>snap.Values.Single(x=>x.ZoneId==zone && x.Key==key);
Check(snap.NumericalPayloadFingerprint==StaticPhysicalSystemResolver.NumericalFingerprint(a),"Typed numerical fingerprint");
Check(Math.Abs(Get("Z1","BF").Number!.Value-80)<1e-10,"BF = 0.8 BGF");
Check(Math.Abs(Get("Z2","BF").Number!.Value-160)<1e-10,"Second zone BF separated");
Check(Math.Abs(Get("Z2","DistributionLength").Number!.Value-12.5)<1e-10,"Declared pipe length overrides Table 26");
Check(Get("Z2","DistributionLength").Origin=="OVERRIDE","Pipe length provenance");
Check(Get("Z1","DistributionLength").Origin=="NORMATIVE_DERIVED","Normative pipe length provenance");
Check(Get("Z1","FlowDesign").Number!.Value>Get("Z1","ReturnDesign").Number!.Value,"Static design flow/return temperatures");
Check(Get("Z1","DistributionQ").Number!.Value>0,"H5056 Table 27 pipe conductance");
Check(Get("Z1","DistributionF").Number!.Value>0,"H5056 Table 28 fittings factor");
Check(snap.Values.All(x=>x.Unit!="kWh/a"),"No dynamic annual losses are fabricated");
Check(!snap.Values.Any(x=>x.Service=="Ventilation"),"No invented ventilation owner");
var a2=a with { HeatingDhwDefinitions=new[]{a.HeatingDhwDefinitions[0] with { Overrides=new H5056SystemOverrides(HeatingFlowTemperatureCelsius:60) },a.HeatingDhwDefinitions[1]} };
Check(StaticPhysicalSystemResolver.NumericalFingerprint(a)!=StaticPhysicalSystemResolver.NumericalFingerprint(a2),"Static snapshot invalidated by edited payload");
var cooling = new IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingDefinition(
    new[]{new ZoneId("Z1")},
    IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingSystemKind.DistrictCooling,"TEST_COOL", 
    EmissionEfficiency:0.91,DistributionEfficiency:0.92,
    NominalCoolingCapacityKilowatts:25.0);
var aCooling=a with{CoolingDefinitions=new[]{cooling}};
var sc=StaticPhysicalSystemResolver.Resolve(model,aCooling);
EawStaticPhysicalValue Cool(string section,string key)=>sc.Values.Single(x=>x.ZoneId=="Z1"&&x.Service=="Cooling"&&x.Section==section&&x.Key==key);
Check(Math.Abs(Cool("Distribution","Efficiency").Number!.Value-0.92)<1e-10 && Cool("Distribution","Efficiency").Section=="Distribution","Cooling physical distribution efficiency");
Check(Math.Abs(Cool("Generation","NominalCapacity").Number!.Value-25.0)<1e-10,"Cooling nominal capacity resolved before Calculate");
Check(!string.IsNullOrWhiteSpace(Cool("Emission","RoomUnit").Display),"Cooling room terminal explicitly visible");
Check(!string.IsNullOrWhiteSpace(Cool("Distribution","ChilledWaterTemperatures").Display),"Chilled-water design pair visible");
Check(sc.Values.All(x=>x.Unit!="kWh/a"),"Cooling static resolution does not claim simulated annual kWh");
// Repair4: available heat-pump and district-heat capacity is physical DESIGN metadata,
// not a claim that H5056 can execute a certified HP+district bivalent energy split.
var primary = new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,
    H5056EnergyCarrier.Electricity, 8, false, "HP", null, null, null,
    "OutdoorAir", "Water", null, null, null, new H5056SystemOverrides(), true, "TEST")
    { MaximumAvailableThermalPowerKilowatts = 7 };
var secondary = new EawHeatGeneratorData(H5056GeneratorKind.DistrictHeating,
    H5056EnergyCarrier.DistrictHeat, 12, false, "DISTRICT", null, null, "NETWORK",
    null, null, null, null, null, new H5056SystemOverrides(), true, "TEST")
    { MaximumAvailableThermalPowerKilowatts = 10 };
var parallel = new EawHeatGeneratorData(H5056GeneratorKind.BivalentHeatPump,
    H5056EnergyCarrier.Mixed, 8, false, "BIVALENT", null, null, null,
    null, null, "Parallel", -3, null, new H5056SystemOverrides(), false, "TEST",primary,secondary);
var envelope=HeatGenerationCapacityResolver.Resolve(parallel);
Check(envelope.CombinedAvailableMaximumKilowatts==17,"Parallel declared maximum = 7 + 10 kW");
Check(envelope.PrimaryNominalKilowatts==8 && envelope.SecondaryNominalKilowatts==12,"Rated capacities retained separately");
Check(!envelope.CanCalculateCertifiedH5056,"HP+district heating not fabricated as certified normative generation");
Check(envelope.BivalenceTemperatureCelsius==-3,"Bivalence point belongs to static system config");
var alternative=HeatGenerationCapacityResolver.Resolve(parallel with { OperatingMode="Alternative" });
Check(alternative.CombinedAvailableMaximumKilowatts==10,"Alternative mutually-exclusive maximum is max(7,10)");
var noLimits=HeatGenerationCapacityResolver.Resolve(parallel with { Primary=primary with {MaximumAvailableThermalPowerKilowatts=null} });
Check(noLimits.CombinedAvailableMaximumKilowatts is null,"Missing actual maximum stays unresolved");
var aboveNameplate=HeatGenerationCapacityResolver.Resolve(parallel with
    {Primary=primary with {MaximumAvailableThermalPowerKilowatts=9}});
Check(aboveNameplate.PrimaryAvailableMaximumKilowatts==9,
    "H5056 Table43 may exceed reference rated capacity; no arbitrary rated-power ceiling");
var aboveAbsoluteLimit=false;
try { HeatGenerationCapacityResolver.Resolve(parallel with {Primary=primary with
    {MaximumAvailableThermalPowerKilowatts=9,AbsoluteThermalPowerLimitKilowatts=8.5}}); }
catch(InvalidOperationException){aboveAbsoluteLimit=true;}
Check(aboveAbsoluteLimit,"Explicit absolute equipment limit remains enforced");
var emptySystems=new EawBuildingSystems("test","STATIC-CONTEXT",false);
var earlyZones=new[]{new IVANCALC.Eaw.Core.Model.EawUseZone(new ZoneId("Z1"),"Z1",
    new IVANCALC.Eaw.Core.Primitives.UsageProfileId("EFH"),100,300,
    IVANCALC.Eaw.Core.Model.ConstructionMassClass.ExplicitHeatCapacity,null,true,false)};
var frozen=new BuildingModelDefinitions(Array.Empty<H5056HeatingDhwDefinition>(),
    Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>(),
    Array.Empty<IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingDefinition>(),
    Array.Empty<EawSolarThermalData>(),Array.Empty<EawPhotovoltaicData>(),
    Array.Empty<EawBatteryData>(),Array.Empty<EawChpData>());
var signature=BuildingModelComponentRuntime.StaticContextSignature(emptySystems,
    Array.Empty<IVANCALC.Eaw.Core.Model.VentilationDefinition>(),earlyZones,false);
var frozenSystems=emptySystems with {ZoneManagerFinalDefinitions=frozen, ZoneManagerFinalDefinitionsSignature=signature};
var consumed=BuildingModelComponentRuntime.MaterializeModelDefinitions(frozenSystems,
    Array.Empty<IVANCALC.Eaw.Core.Model.VentilationDefinition>(),earlyZones,new List<EawDiagnosticEntry>(),false);
Check(ReferenceEquals(consumed,frozen),"StageC consumes exact frozen Zone Manager static definitions");
var changed=false;
try { BuildingModelComponentRuntime.MaterializeModelDefinitions(frozenSystems,
    Array.Empty<IVANCALC.Eaw.Core.Model.VentilationDefinition>(),earlyZones,new List<EawDiagnosticEntry>(),true); }
catch(InvalidOperationException){changed=true;}
Check(changed,"StageC rejects changed static context instead of late rematerialization");
// End-to-end supported preset route: StageG must finalize at the authoring boundary
// and put the exact final provider payload in the Assignment Plan, not wait for StageC.
var profileService = new IVANCALC.Eaw.Normative.At2025.UsageProfiles.At2025UsageProfileService(
    new IVANCALC.Eaw.Normative.At2025.Climate.At2025ClimateDataRepository());
var profile=profileService.Resolve(new UsageProfileId("OFFICE"));
var atUse=new EawUseContextDefinition(profile.Id.Value,
    profile.HeatingSetpointCelsius,profile.CoolingSetpointCelsius,"STATIC-TEST") {Profile=profile};
var withDhw=new EawSystemsSelectionSet(
    new("Heating",EawSubsystemAuthoringMode.PresetReference,"DISTRICT_HEATING",null,null,"TEST"),
    new("Cooling",EawSubsystemAuthoringMode.NotInstalled,null,null,null,"TEST"),
    new("Ventilation",EawSubsystemAuthoringMode.PresetReference,"NATURAL",null,null,"TEST"),
    new("DHW",EawSubsystemAuthoringMode.PresetReference,"SHARED_HEATING_GENERATOR",null,null,"TEST"));
var defaults=new EawBuildingSystems("defaults","STATIC-DHW",false){TechnicalSystemSelections=withDhw};
var resolvedPlan=ZoneAssignmentRuntime.Resolve(model,atUse,defaults,null,Array.Empty<EawZoneOverride>());
Check(resolvedPlan.Plan.Systems?.ZoneManagerFinalDefinitions is not null,"Zone Manager owns final provider definitions for supported heating/DHW");
Check(resolvedPlan.Plan.CanonicalH505xNumericalAdapter?.NumericalBindingStatus=="ZONE_MANAGER_STATIC_FINAL","StageG H505x adapter marks static finalization");
// User-authored Zone Manager capacity travels with the typed provider to the final
// static snapshot, rather than existing only as a decorative Effective Value.
var capSet=new EawZoneSet("Capacity system set","CAPACITY-SET",false)
    {ModelId=model.ModelId,Name="CAPACITY-SET",ZoneIds=new[]{"Z1","Z2"}};
var capBinding=new EawZoneSystemBinding("Capacity override","CAPACITY-BINDING",false)
{
    ZoneSet=capSet,SystemLabel="CAPACITY-SET",Priority=10,
    Heating=new EawZoneServiceSelection("Heating",EawSubsystemAuthoringMode.PresetReference,
        "DISTRICT_HEATING",null,"TEST"),
    HeatingPhysical=new EawPhysicalServiceCustomization("Heating",null,null,null,"REPAIR4_TEST")
    {MaximumAvailableThermalPowerKilowatts=18.5}
};
var capacityPlan=ZoneAssignmentRuntime.Resolve(model,atUse,defaults,null,
    Array.Empty<EawZoneOverride>(),null,new[]{capBinding});
Check(capacityPlan.Ready,"Generator maximum-capacity authoring remains calculation-ready");
var configuredHeaters=capacityPlan.Plan.Systems!.Heating.Where(x=>x.Data is not null).ToArray();
Check(configuredHeaters.Length>0 && configuredHeaters.All(x=>
    x.Data!.Generator.MaximumAvailableThermalPowerKilowatts==18.5),
    "User-edited maximum thermal output enters typed generator payload");
Check(capacityPlan.Plan.Systems.ZoneManagerFinalDefinitions is not null,
    "Capacity authoring remains compatible with frozen final H505x definitions");
Check(configuredHeaters.All(x=>x.Data!.ResolvedGenerationPlant is { Generators.Count: 1 } &&
        x.Data.ResolvedGenerationPlant.Generators[0].DeclaredAvailablePowerAtDesignPointKilowatts==18.5),
    "Zone Manager generator maximum materializes consistently into frozen universal plant");
Check(capacityPlan.Plan.StaticPhysicalSystemSnapshot!.Values.Any(v=>
    v.Key=="MaximumAvailableThermalLoad" && v.Number==18.5),
    "User-edited maximum is visible in Zone Manager static effective values");
Console.WriteLine($"Repair12 Repair4 static and bivalence PASS {count}/{count}");
