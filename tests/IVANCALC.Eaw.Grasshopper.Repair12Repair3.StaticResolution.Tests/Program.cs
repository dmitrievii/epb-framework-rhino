using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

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
Console.WriteLine($"Repair12 Repair3 static resolver PASS {count}/{count}");
