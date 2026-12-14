using System.Reflection;
using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

var checks=0;var failures=new List<string>();
void Check(bool condition,string message){checks++;Console.WriteLine($"{(condition?"PASS":"FAIL")} {message}");if(!condition)failures.Add(message);}
EawRhinoUnitContext.SetTestOverride(1.0,"m");
var upward = new MockCollector(6.25,0,-Math.Sqrt(0.5),Math.Sqrt(0.5),"RHINO_FACE_A");
var downward = new MockCollector(6.25,0,-Math.Sqrt(0.5),-Math.Sqrt(0.5),"RHINO_FACE_A");
var up = EawGeometryAdapter.ResolveSurface(upward);var down = EawGeometryAdapter.ResolveSurface(downward);
Check(Math.Abs(up.AzimuthDegrees-180)<1e-8 && Math.Abs(up.TiltDegrees-45)<1e-8,"active Rhino-facing collector orientation derives S45 correctly");
Check(down.TiltDegrees>90 && down.ActiveNormalZ<0,"reverse active normal produces downward orientation (never silently folded)");
Check(up.GeometrySignature!=down.GeometrySignature,"collector fingerprint responds to face normal reversal");
Check(Math.Abs(up.AreaSquareMetres-down.AreaSquareMetres)<1e-10,"face reversal conserves collector area");
EawSolarThermalSystem SolveCollector(string service="HEATING_FIRST_DHW_SURPLUS",string? zone="Z1",IEawSurfaceGeometryProxy? proxy=null,string type="VACUUM_TUBE")
{
 var comp=new SolarThermalComponent();var da=new GH_TestDataAccess()
 .WithInput(0,new object[]{proxy??upward}).WithInput(1,type).WithInput(2,service)
 .WithInput(3,10.0).WithInput(5,zone);
 comp.TestSolve(da);return ((EawSolarThermalSystemGoo)da.Data[0]!).Value!;
}
var solar=SolveCollector();
Check(solar.Data is not null && !solar.IsPlaceholder,"source-backed solar collector authoring returns typed data");
Check(solar.Data!.H5056ExecutionRouteSupported && solar.Data.ServedZoneId=="Z1","heating-first reference route and explicit owner survive contract");
Check(solar.Data.CollectorSurfaces.Single().GeometrySignature==up.GeometrySignature,"collector component uses shared signed-face geometry signature");
Check(!SolveCollector(proxy:downward).Data!.SourceInputsClosed && SolveCollector(proxy:downward).IsPlaceholder,"downward collector fails closed");
foreach(var (service,route) in new[]{("DHW_ONLY",false),("DHW_FIRST_HEATING_SURPLUS",false),("HEATING_ONLY",false),("HEATING_FIRST_DHW_SURPLUS",true),("COMBINED",true)})
{
 var result=SolveCollector(service);
 Check(result.Data!.H5056ExecutionRouteSupported==route,$"{service}: no unsupported collector priority is passed as numerically executable");
}
Check(SolveCollector(type:"HIGH_SELECTIVE").Data!.H5056ExecutionRouteSupported==false,"high-selective is available as authoring but not promoted to validated execution");
Check(SolveCollector(zone:"Z_99").Data!.ServedZoneId=="Z_99","explicit owner retained until the topology resolver validates membership");

var zone1=new EawUseZone(new ZoneId("Z1"),"Wohnung",new UsageProfileId("WG_1_2"),100,300,ConstructionMassClass.Medium,null,true,false);
var zone2=new EawUseZone(new ZoneId("Z2"),"Office",new UsageProfileId("OFFICE"),100,300,ConstructionMassClass.Medium,null,true,false);
var zones=new[]{zone1,zone2};
var method=typeof(BuildingModelComponentRuntime).GetMethod("ApplyRenewableRoutes",BindingFlags.NonPublic|BindingFlags.Static)!;
(List<H5056HeatingDhwDefinition>,List<EawDiagnosticEntry>) Route(EawSolarThermalData data,bool mixed)
{
 var defs=new List<H5056HeatingDhwDefinition>{new(new ZoneId("Z1"),H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"Z1-baseline"),new(new ZoneId("Z2"),H5056HeatingDhwPreset.NwgDistrictHeating60_35,"Z2-baseline")};
 var ds=new List<EawDiagnosticEntry>();
 var sys=new EawBuildingSystems("","",false){SolarThermal=new[]{new EawSolarThermalSystem("Solar", "SOLAR",false){Data=data}}};
 method.Invoke(null,new object[]{defs,sys,zones,ds,mixed});
 return (defs,ds);
}
var (routed,rd)=Route(solar.Data,true);
Check(!rd.Any(x=>x.Severity=="Error"),"mixed-use solar thermal with one explicit matching zone executes without allocation errors");
Check(routed[0].Overrides?.SolarCollectorAreaSquareMetres==6.25,"whole collector area attaches to one owner exactly once");
Check(routed[1].Overrides?.SolarCollectorAreaSquareMetres is null,"other regulatory partition is not credited with thermal collector area");
Check(!routed[1].SourceId.Contains("renewable route",StringComparison.Ordinal),"unrelated Heating/DHW route is unchanged");
var electricityClassification=new H5056GeneratorClassification(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,"USER_HP",null,null);
var conflictDefinitions=new List<H5056HeatingDhwDefinition>{
 new(new ZoneId("Z1"),H5056HeatingDhwPreset.EfhSolarThermalWoodChip,"service-only") {GeneratorClassification=electricityClassification},
 new(new ZoneId("Z2"),H5056HeatingDhwPreset.NwgDistrictHeating60_35,"office")};
var conflictDiagnostics=new List<EawDiagnosticEntry>();
method.Invoke(null,new object[]{conflictDefinitions,new EawBuildingSystems("","",false){SolarThermal=new[]{new EawSolarThermalSystem("Solar","SOLAR",false){Data=solar.Data}}},zones,conflictDiagnostics,false});
Check(conflictDiagnostics.Any(x=>x.Code=="EAW-GH-REN-431"&&x.Severity=="Error"),"solar validation route cannot overwrite independently authored heat-pump generator");
Check(conflictDefinitions[0].Overrides?.SolarCollectorAreaSquareMetres is null,"generator-incompatible solar route does not inject collector area");
var (notOwned,dno)=Route(solar.Data with {ServedZoneId=null},true);
Check(dno.Any(x=>x.Code=="EAW-STAGED-MIXED-ST-001"&&x.Severity=="Error"),"mixed solar without owner is fail-closed");
Check(notOwned.All(x=>x.Overrides?.SolarCollectorAreaSquareMetres is null),"missing owner never assigns collector area");
var (_,dwrong)=Route(solar.Data with {ServedZoneId="Z-UNKNOWN"},false);
Check(dwrong.Any(x=>x.Code=="EAW-STAGED-ST-432"&&x.Severity=="Error"),"nonexistent owner fails closed without allocating");
var (_,dunsupported)=Route(solar.Data with {H5056ExecutionRouteSupported=false},false);
Check(dunsupported.Any(x=>x.Code=="EAW-STAGED-ST-431"&&x.Severity=="Error"),"unvalidated collector type/priority fails numerical routing");
var (_,dwithout)=Route(solar.Data with {ServedZoneId=null},false);
Check(dwithout.Any(x=>x.Code=="EAW-STAGED-ST-430"&&x.Severity=="Error"),"multiple Heating/DHW zones cannot implicitly share collector");

var partition1=new EawRegulatoryPartition("WG","Residential",default,new[]{"Z1"},null!,Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),Array.Empty<IVANCALC.Eaw.Orchestration.EawLightingSystemDefinition>(),Array.Empty<H5056HeatingDhwDefinition>(),Array.Empty<IVANCALC.Eaw.Normative.At2025.H5057_1.H5057RltDefinition>(),Array.Empty<IVANCALC.Eaw.Normative.At2025.H5058_1.H5058CoolingDefinition>());
var partition2=partition1 with { PartitionId="NWG",UsageGroup="NonResidential",ZoneIds=new[]{"Z2"}};
var baseModel=new EawModel("","",false){SolarThermalDefinitions=new[]{solar.Data},HeatingDhwDefinitions=routed,RegulatoryPartitions=new[]{partition1,partition2}};
var validate=typeof(EnergyAssessmentWorker).GetMethod("ValidateMixedSolarThermalOwnership",BindingFlags.Static|BindingFlags.NonPublic)!;
bool MixedPass(EawModel m){try {validate.Invoke(null,new object[]{m});return true;}catch(TargetInvocationException){return false;}}
Check(MixedPass(baseModel),"mixed-use calculate boundary accepts exactly one source-closed H5056 owner route");
Check(!MixedPass(baseModel with {SolarThermalDefinitions=new[]{solar.Data with {ServedZoneId=null}}}),"calculate boundary rejects ownerless solar");
Check(!MixedPass(baseModel with {RegulatoryPartitions=new[]{partition1,partition1}}),"calculate boundary rejects owner zone occurring in multiple regulatory partitions");
Check(!MixedPass(baseModel with {HeatingDhwDefinitions=notOwned}),"calculate boundary rejects missing H5056 materialized solar route");
Check(!MixedPass(baseModel with {HeatingDhwDefinitions=new[]{routed[0] with {Overrides=new H5056SystemOverrides{SolarCollectorAreaSquareMetres=5.0}},routed[1]}}),"calculate boundary rejects collector area modified at H5056 boundary");
Check(!MixedPass(baseModel with {SolarThermalDefinitions=new[]{solar.Data,solar.Data}}),"calculate boundary rejects multiple solar systems without allocation");

var pvSurface = new EawSurfaceGeometryDescriptor(10,180,30,"RHINO_PV_FACE",new EawGeometryUnitContext("m",1,"Test"),PhysicalReferenceId:"f79f6044-a477-4d82-9dd5-82cf5674bb16/face:0");
var numericPvSurface = pvSurface with {GeometrySignature="STAGED_PV_AREA_10_T30_A180",PhysicalReferenceId=null};
var partition0=new H5056PhotovoltaicPeakPowerPartition(0,0,0);
EawPhotovoltaicData Pv(EawSurfaceGeometryDescriptor surface,bool physical=true)=>new(new[]{surface},"ROOF_MOUNTED",10,partition0,true,"Test PV",2.0,0.15,0.80,"MONOCRYSTALLINE_SILICON",physical);
var pvMaterialize=typeof(EnergyAssessmentWorker).GetMethod("MaterializePhotovoltaicDefinitions",BindingFlags.Static|BindingFlags.NonPublic)!;
(int,bool) MaterializePv(EawModel m){try{var v=(System.Collections.IEnumerable)pvMaterialize.Invoke(null,new object[]{m})!;return (v.Cast<object>().Count(),true);}catch(TargetInvocationException){return (0,false);}}
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(pvSurface)}}) is (1,true),"one physical PV system becomes one building-bus definition");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(pvSurface),Pv(pvSurface)}}).Item2==false,"duplicate referenced Rhino PV face cannot be counted twice");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(pvSurface),Pv(pvSurface with {GeometrySignature="RHINO_PV_OTHER",PhysicalReferenceId="1fdd331d-3d03-46eb-9942-4cb4f5c8d1a8/face:0"})}}) is (2,true),"distinct PV faces may coexist on one building electrical bus");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(numericPvSurface),Pv(numericPvSurface)}}) is (2,true),"identical numeric-area PV descriptions do not falsely assert physical face identity");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(pvSurface),Pv(pvSurface with {GeometrySignature="FLIPPED_SAME_FACE",ActiveNormalZ=-0.866,TiltDegrees=150})}}).Item2==false,"same Rhino face cannot enter building bus twice even with different active normals");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(numericPvSurface),Pv(numericPvSurface with {GeometrySignature="DIFFERENT_SIGNATURE"})}}) is (2,true),"detached equal geometry is not falsely identified as duplicate document reference");
Check(MaterializePv(new EawModel{PhotovoltaicDefinitions=new[]{Pv(pvSurface,false)}}) is (0,true),"legal-route PV does not enter independent building-bus generation a second time");
Console.WriteLine($"STAGE D RENEWABLE INTEGRATION {checks-failures.Count}/{checks}");
if(failures.Count>0) Environment.Exit(1);

sealed record MockCollector(double AreaDocumentUnitsSquared,double NormalX,double NormalY,double NormalZ,string GeometrySignature):IEawSurfaceGeometryProxy;
