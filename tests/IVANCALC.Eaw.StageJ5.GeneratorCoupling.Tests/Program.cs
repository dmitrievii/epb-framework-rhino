using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Orchestration;
using G=IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using B=IVANCALC.Eaw.Grasshopper.Runtime.AhuGeneratorCoupling;
using T=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop.ThermalOperation;

var passed=0;
void Ok(bool x,string name){if(!x)throw new Exception("STAGEJ5 FAILED: "+name);passed++;}
void Hold(Action action,string name){try{action();}catch(InvalidOperationException ex)when(ex.Message.StartsWith("STAGEJ5-AHU-GENERATOR-HOLD:",StringComparison.Ordinal)){passed++;return;}throw new Exception("NO HOLD: "+name);}
const int hours=8760;
var graph=new G.FrozenGraph("MODEL:PHYSICAL_GRAPH",new[]{
 new G.Node("GEN-H",G.NodeKind.Generator,"ZONE_MANAGER:H5056:GEN-H"),
 new G.Node("CIRCUIT-H",G.NodeKind.Circuit,"ZONE_MANAGER:H5056:CIRCUIT-H",P.Service.Heating)},
 new[]{new G.Edge("PIPE-H","GEN-H","CIRCUIT-H",P.Service.Heating)});
var operations=Enumerable.Range(0,hours).Select(h=>new T("AHU-1","SITE",h,.4,.1,.04,.08,0,.2,.1,.01,.01,"MODEL:J2:EXECUTED" )).ToArray();
var transfers=Enumerable.Range(0,hours).Select(h=>new G.HourlyTransfer(h,"PIPE-H",.4,"MODEL:H5056:DISPATCH")).ToArray();
var generators=Enumerable.Range(0,hours).Select(h=>new G.GeneratorHour(h,"GEN-H",.5,0,.4,.1,0,"MODEL:H5056:GENERATOR")).ToArray();
var year=new G.SourceYear(2025,ClimateBasis.Site,"MODEL:PHYSICAL_GRAPH",transfers,generators,Array.Empty<G.StorageHour>());
var frozen=new[]{new B.HeatingCircuitBinding("AHU-1","CIRCUIT-H","GEN-H","ZONE_MANAGER:AUTHORED")};
var result=B.ReconcileHeating(operations,frozen,graph,year,"SITE",hours);
Ok(result.ValidatedHours==hours,"hourly causal alignment");
Ok(Math.Abs(result.UsefulHeatingKwh-3504)<1e-7,"physical heat delivered");
Ok(Math.Abs(result.CoolingAwaitingH5058Kwh-876)<1e-7,"physical cooling remains non-posting");
Ok(Math.Abs(result.SteamAwaitingH5056Kwh)<1e-9,"no steam humidifier");
Ok(Math.Abs(result.CondensateKg-350.4)<1e-7,"condensate mass source");
Ok(result.Status.Contains("NO_H5050_CARRIER_POSTING"),"no duplicate ledger");
Hold(()=>B.ReconcileHeating(operations,frozen,graph,year,"REFERENCE",hours),"climate mismatch");
Hold(()=>B.ReconcileHeating(operations.Take(hours-1).ToArray(),frozen,graph,year,"SITE",hours),"missing hour");
Hold(()=>B.ReconcileHeating(operations.Select((x,i)=>i==2?x with {HeatingUsefulKwh=.41}:x).ToArray(),frozen,graph,year,"SITE",hours),"source heat mismatch");
Hold(()=>B.ReconcileHeating(operations,frozen,graph,year with { Transfers=transfers.Take(hours-1).ToArray() },"SITE",hours),"generator transfer gap");
Hold(()=>B.ReconcileHeating(operations,frozen,graph,year with { Generators=generators.Select((x,i)=>i==0?x with {LossKwh=0}:x).ToArray() },"SITE",hours),"generator first law");
Hold(()=>B.ReconcileHeating(operations,frozen, graph, year,"SITE",8784),"year mismatch");
Hold(()=>B.ReconcileHeating(operations,new[]{frozen[0] with {FrozenSource="FAKE"}},graph,year,"SITE",hours),"unproven frozen source");
Hold(()=>B.ReconcileHeating(operations,new[]{frozen[0] with {GeneratorId="UNKNOWN"}},graph,year,"SITE",hours),"unbound generator");
var hourSource=Enumerable.Range(0,hours).Select(h=>new En16798Part51ClosedLoop.HourSource(
    "SITE",h,420,15,.007,101325,15,.007,.75,.4,
    En16798Part51SharedAhu.HeatRecoveryControl.Uncontrolled,20,0,20,.007,.007,false,
    0,0,0,0,
    Array.Empty<En16798Part51Co2Transport.ZoneCo2Source>(),
    new Dictionary<string,double>(),Array.Empty<En16798Part51Co2Transport.InterzoneTransfer>(),
    "MODEL:SOURCED_WEATHER")).ToArray();
var originalSource=new Dictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>>{{"AHU-1",hourSource}};
var projected=B.BindExistingH5056HeatingHours(originalSource,frozen,graph,year,"SITE",hours);
Ok(projected["AHU-1"].Count==hours && projected["AHU-1"].All(x=>Math.Abs(x.HeatingCoilKwh-.4)<1e-9),
   "native generator supplied the actual AHU coil hours BEFORE thermal calculation");
Ok(originalSource["AHU-1"].All(x=>x.HeatingCoilKwh==0),"original HourSource is immutable");
var conflictingSource=new Dictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>>{
    {"AHU-1",hourSource.Select((x,i)=>i==23?x with {HeatingCoilKwh=.8}:x).ToArray()}};
Hold(()=>B.BindExistingH5056HeatingHours(conflictingSource,frozen,graph,year,"SITE",hours),
    "conflicting AHU independent heating source");
Console.WriteLine($"STAGE J5 AHU H5056/NATIONAL NON-POSTING SOURCE: {passed}/{passed} PASS");
