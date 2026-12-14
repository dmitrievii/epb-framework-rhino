using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Model;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using R10=IVANCALC.Eaw.Orchestration.PostPumpIsoFeedback;
int tests=0, failures=0;
void Test(string name,Action action){tests++;try{action();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+" "+e);}}
void True(bool b){if(!b)throw new Exception("assertion failed");}
void Reject(string name,Action action,string msg)=>Test(name,()=>{try{action();}catch(InvalidOperationException e) when(e.Message.Contains(msg,StringComparison.Ordinal)){return;}throw new Exception("Expected "+msg);});
const string trace="ISO52016:R10_EXECUTED_AFTER_HEAT_INJECTION:real-run-42";
P.Plan Plan(int year=2026,P.Service service=P.Service.Heating,double zonePump=.005)
{
 var n=DateTime.IsLeapYear(year)?8784:8760;
 return new P.Plan(year,ClimateBasis.Site,"FROZEN:R10",Enumerable.Range(0,n).Select(h=>new P.Hour(
  h,"CIRCUIT",service,"ROOM","ROOM","PUMP",
  service==P.Service.Cooling?2.11:2.09,
  2,.1,.02,.03,.01,zonePump,"NATIVE_HOURLY:ACTUAL",null)).ToArray());
}
R10.ZonePartition[] Splits(double fraction=.6)=>new[]{new R10.ZonePartition("ROOM",fraction,"ZONE_MANAGER:DECLARED_SPLIT")};
Dictionary<string,IReadOnlyList<double>> Delivered(R10.Prepared p,double correction=0)=>p.ExpectedTerminalKwh
 .ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)x.Value.Select(v=>v+correction).ToArray(),StringComparer.Ordinal);
Test("8760 heating: W from signed kWh, no pump electricity in ISO sources",()=>{
 var p=R10.Prepare(Plan(),new[]{"ROOM"},Splits());True(p.HourCount==8760);
 True(Math.Abs(p.ConvectiveWatts["ROOM"][0]-.025*600)<1e-9);
 True(Math.Abs(p.RadiantWatts["ROOM"][0]-.025*400)<1e-9);
 var v=R10.ValidateExecutedRun(p,Delivered(p),trace);
 True(v.IndependentZoneReceipts.Count==8760);
 True(Math.Abs(v.IndependentZoneReceipts[0].SignedSystemHeatKwh-2.025)<1e-9);
 True(Math.Abs(v.AnnualInjectedZoneHeatKwh-8760*.025)<1e-6);
 P.Audit(Plan() with {IndependentIsoZoneHours=v.IndependentZoneReceipts});
});
Test("8784 leap year full axis",()=>{
 var p=R10.Prepare(Plan(2028),new[]{"ROOM"},Splits());
 True(p.HourCount==8784);
 True(R10.ValidateExecutedRun(p,Delivered(p),trace).IndependentZoneReceipts.Count==8784);
});
Test("cooling pipe exchange removes zone heat while positive motor heat adds",()=>{
 var p=R10.Prepare(Plan(service:P.Service.Cooling),new[]{"ROOM"},Splits(1));
 True(Math.Abs(p.ConvectiveWatts["ROOM"][0]+15)<1e-8);
 True(Math.Abs(p.ExpectedTerminalKwh["ROOM"][0]+2)<1e-8);
 True(Math.Abs(R10.ValidateExecutedRun(p,Delivered(p),trace).IndependentZoneReceipts[0].SignedSystemHeatKwh+2.015)<1e-8);
});
Test("DHW draw is not sensible terminal gain",()=>{
 var p=R10.Prepare(Plan(service:P.Service.Dhw),new[]{"ROOM"},Splits(1));
 True(p.ExpectedTerminalKwh["ROOM"][0]==0 && Math.Abs(p.ExpectedZoneNetKwh["ROOM"][0]-.025)<1e-8);
});
Reject("no actual ISO re-execution evidence",()=>{
 var p=R10.Prepare(Plan(),new[]{"ROOM"},Splits());R10.ValidateExecutedRun(p,Delivered(p),"ISO52016:BASELINE");
},"ACTUAL_EXECUTOR_TRACE_REQUIRED");
Reject("ISO run with altered terminal delivery must HOLD",()=>{
 var p=R10.Prepare(Plan(),new[]{"ROOM"},Splits());R10.ValidateExecutedRun(p,Delivered(p,.01),trace);
},"ISO_DELIVERY_DIFFERS_FROM_PHYSICAL_CIRCUITS");
Reject("no owner for conditioned heat partition",()=>R10.Prepare(Plan(),new[]{"ROOM"},Array.Empty<R10.ZonePartition>()),"UNOWNED_ZONE_SOURCE_PARTITION");
Reject("untrusted 60/40 split",()=>R10.Prepare(Plan(),new[]{"ROOM"},new[]{Splits()[0] with {IndependentlyAuthoredPartitionEvidence="DEFAULT"}}),"EXPLICIT_RADIANT_CONVECTIVE_PARTITION_REQUIRED");
Reject("missing ISO zone",()=>R10.Prepare(Plan(),new[]{"DIFFERENT"},Splits()),"CIRCUIT_SOURCE_MISSING_OR_INVALID");
Reject("incorrect zone count",()=>{var p=R10.Prepare(Plan(),new[]{"ROOM"},Splits()); R10.ValidateExecutedRun(p,new Dictionary<string,IReadOnlyList<double>>(),trace);},"REPLAY_ZONE_COVERAGE_INVALID");
Reject("replayed hour missing",()=>{var p=R10.Prepare(Plan(),new[]{"ROOM"},Splits());R10.ValidateExecutedRun(p,new Dictionary<string,IReadOnlyList<double>>{{"ROOM",new[]{2d}}},trace);},"REPLAY_HOURLY_AXIS_INVALID");
Test("all-zero hour is still an ISO zone receipt (no gap)",()=>{
 var plan=Plan(); var rows=plan.Circuits.ToArray();rows[10]=rows[10] with {SourceThermalKwh=0,TerminalUsefulKwh=0,DistributionExchangeKwh=0,DistributionExchangeInZoneKwh=0,PumpHeatToFluidKwh=0,PumpHeatToZoneKwh=0,PumpElectricKwh=0};
 var p=R10.Prepare(plan with {Circuits=rows},new[]{"ROOM"},Splits());
 True(R10.ValidateExecutedRun(p,Delivered(p),trace).IndependentZoneReceipts.Count==8760);
});
Console.WriteLine($"R10: {tests-failures}/{tests} PASS");Environment.Exit(failures==0?0:1);
