using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Enums;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Epb.Core.Occupancy;

// Deliberately minimal presence-only fixtures for the pure route decision, not valid calculation inputs.
T Present<T>() where T:class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
var coordinator=typeof(BuildingEnergyCalculationCoordinator);
MethodInfo Method(string n)=>coordinator.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic)??throw new Exception(n);
var resolve=Method("ResolveOrdinaryRoute"); var notRun=Method("NotRunOrdinary"); var execute=Method("ExecuteOrdinary");
int checks=0;
void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
object Route(EawModel m,string requested)=>resolve.Invoke(null,new object[]{m,requested})!;
var empty=new EawModel("route selection test","ordinary-route-test",false);
var at=new EawUseContextDefinition("AT",20,26,"selection-only"){Profile=Present<ResolvedUsageProfile>()};
var nonAt=new EawUseContextDefinition("SIA",20,26,"selection-only",OperatingProfile:Present<EpbOccupancyOperatingProfile>());
var both=at with {OperatingProfile=nonAt.OperatingProfile};
EawResolvedEpbModel Resolved(params (string id,EawUseContextDefinition? use)[] rows)=>new("test",
    new BuildingModelSnapshot{Zones=rows.Select(x=>new ZoneRecord{ZoneId=x.id}).ToArray()},
    null!,rows.Where(x=>x.use is not null).ToDictionary(x=>x.id,x=>x.use!),null!,null,null!,null!,null!,null!,Array.Empty<string>());
var sia=Present<Sia2024AtNormativeMonthlyContext>(); var core=Present<EawProject>();
var cases=new (EawModel model,string monthly)[]{
    (empty,"AustrianMonthlyFromEpw"),
    (empty with {CoreProject=core},"AustrianMonthly"),
    (empty with {SiaAtNormativeMonthly=sia},"SiaMonthly"),
    (empty with {CoreProject=core,SiaAtNormativeMonthly=sia},"AustrianMonthly"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",at))},"AustrianMonthlyFromEpw"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",nonAt))},"SiaMonthly"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",at),("Z2",nonAt))},"SiaMonthly"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",both))},"AustrianMonthlyFromEpw"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",null))},"AustrianMonthlyFromEpw"),
    (empty with {ResolvedEpbModel=Resolved(("Z1",nonAt)),CoreProject=core},"AustrianMonthly")};
foreach(var (model,monthly) in cases){
    Check(Route(model,"MONTHLY").ToString()==monthly,"MONTHLY route mismatch");
    Check(Route(model,"ISO52016").ToString()=="Iso52016","ISO52016 route mismatch");
    Check(Route(model,"ISO13790").ToString()=="Iso13790","ISO13790 route mismatch");
}
// Disabled execution must reproduce the existing result profile, fingerprint, and diagnostic values.
foreach(string name in Enum.GetNames(resolve.ReturnType)){
    var route=Enum.Parse(resolve.ReturnType,name);
    var observed=(EnergyAssessmentExecution)notRun.Invoke(null,new object[]{empty,route})!;
    var expected=name is "AustrianMonthly" or "AustrianMonthlyFromEpw" ? AustrianEnergyAssessmentCoordinator.NotRunExecution(empty) : BuildingEnergyCalculationCoordinator.NotRunExecution(empty);
    Check(observed.Status==CalculationStatus.NotRun && expected.Status==observed.Status,"Run=false status");
    Check(observed.Result.Data!.CalculationFingerprint==expected.Result.Data!.CalculationFingerprint,"Run=false fingerprint");
    Check(JsonSerializer.Serialize(observed.Diagnostics)==JsonSerializer.Serialize(expected.Diagnostics),"Run=false diagnostics");
    Check(!observed.Result.Data.IsComplete && !observed.WasCacheHit && observed.HourlyTrace is null,"Run=false produced execution");
}
// Failed EPW materialization must not fall through to a different solver or get a success receipt.
var bridge=HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(empty);
Check(!bridge.IsReady && bridge.AtSystemsModel is null,"invalid EPW bridge accepted");
var failed=(EnergyAssessmentExecution)execute.Invoke(null,new object?[]{empty,Route(empty,"MONTHLY"),Array.Empty<EawAdaptiveControlDefinition>(),Array.Empty<EawAvfControlDefinition>(),null,null,CancellationToken.None})!;
var expectedFailure=AustrianEnergyAssessmentCoordinator.UnsupportedMonthlyExecution(empty,"MONTHLY + EPW AT climate materialization failed: "+string.Join("; ",bridge.Diagnostics.Select(x=>x.Message)));
Check(failed.Status==CalculationStatus.Failed && !failed.Result.Data!.IsComplete,"EPW failure not fail-closed");
Check(failed.Result.Data!.CalculationFingerprint==expectedFailure.Result.Data!.CalculationFingerprint,"EPW failure fingerprint");
Check(JsonSerializer.Serialize(failed.Diagnostics)==JsonSerializer.Serialize(expectedFailure.Diagnostics),"EPW failure diagnostics");
Console.WriteLine(JsonSerializer.Serialize(new{status="PASS",checks,routeCases=cases.Length,disabledRoutes=5,epwFailure=true}));
