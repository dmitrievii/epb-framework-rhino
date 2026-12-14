using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var checks=0;
void Check(bool condition,string message){checks++;if(!condition)throw new Exception("EN15316-1 TEST FAILED: "+message);}
void Near(double got,double expected,string name) => Check(double.IsFinite(got)&&Math.Abs(got-expected)<=1e-9*Math.Max(1,Math.Abs(expected)),name+$": got={got:R} expected={expected:R}");
void Reject(Action f,string id)
{
    bool rejected=false;
    try{f();}catch(Exception e)when(e is ArgumentException or InvalidOperationException){rejected=e.Message.Contains(id,StringComparison.Ordinal);}
    Check(rejected,id);
}
static double[] Numbers(JsonElement e)=>e.EnumerateArray().Select(x=>x.GetDouble()).ToArray();
using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"python_reference.json")));
var r=doc.RootElement;
foreach(var e in r.GetProperty("eq1").EnumerateArray())
{
    var a=Numbers(e.GetProperty("a"));
    Near(En15316Part1Runtime.Equation1RequiredThermalInputKwh(a[0],a[1],a[2],a[3],a[4]),e.GetProperty("y").GetDouble(),"Python parity Eq1");
}
foreach(var e in r.GetProperty("eq28").EnumerateArray())
{
    var chosen=Numbers(e.GetProperty("chosen"));
    var outs=e.GetProperty("outputs").EnumerateArray().Select(x=>(IReadOnlyList<double>)Numbers(x)).ToArray();
    var ins=e.GetProperty("inputs").EnumerateArray().Select(x=>(IReadOnlyList<double>)Numbers(x)).ToArray();
    Near(En15316Part1Runtime.Equation28ParallelCarrierAllocationKwh(chosen,outs,ins),e.GetProperty("y").GetDouble(),"Python parity Eq28");
}
foreach(var e in r.GetProperty("eq29").EnumerateArray())
{
    var a=e.GetProperty("a").EnumerateArray().Select(Numbers).ToArray();
    Near(En15316Part1Runtime.Equation29TotalAuxiliaryKwh(a[0],a[1],a[2],a[3]),e.GetProperty("y").GetDouble(),"Python parity Eq29");
}
Reject(()=>En15316Part1Runtime.Equation1RequiredThermalInputKwh(1,1,1,1.2,0),"EN15316-1-INPUT");
Reject(()=>En15316Part1Runtime.Equation1RequiredThermalInputKwh(1,1,double.NaN,0,0),"EN15316-1-INPUT");
Reject(()=>En15316Part1Runtime.Equation28ParallelCarrierAllocationKwh(new[]{0d},
    new IReadOnlyList<double>[]{new[]{0d}},new IReadOnlyList<double>[]{new[]{0d}}),"EN15316-1-EQ28");
var good=new En15316Part1Runtime.ExplicitLossOwnership(10,1,2,7);
good.Validate();Check(true,"loss ownership valid");
Reject(()=>new En15316Part1Runtime.ExplicitLossOwnership(10,4,5,3).Validate(),"EN15316-1-LOSS-001");
var g0=new EawHourlyGeneratorEnergy("G",H5056EnergyCarrier.NaturalGas,5,0,5.5,0,0.5,null,null,null,"fixture");
var hour=new EawHourlyGenerationResult(new[]{g0},7,0,2,0,new EawHourlyGenerationState(false,0),"Alternate","Test");
var gen=new HourlyGenerationProductionRuntime.PlantRun("Plant1",new[]{"Z1"},new[]{hour},7,5,2,5.5);
var projection=new HourlyGenerationProductionRuntime.Projection("GeneratorOnly",new[]{gen},Array.Empty<string>(),"Fixture");
var audit=En15316Part1Runtime.FromExistingHourly(projection);
Check(audit.Hours.Count==1,"single generator hour audited");
Near(audit.TotalCarrierInputKwh,5.5,"carrier appears once");
Near(audit.MaxAbsoluteResidualKwh,0,"unserved generator request audit");
Check(audit.UnresolvedDeliveryHours==1,"zone delivery cannot be inferred with unmet");
Check(audit.MissingDistributionHours==1,"unresolved distribution MUST NOT become zero loss");
Check(audit.Hours[0].DistributionLossKwh is null,"unresolved distribution nullable");
var storageTank=new PhysicalStorageRuntime.StepResult(new PhysicalStorageRuntime.State(50),5,3,0,0,1,1,0,"test");
var storageGen=new EawHourlyGenerationResult(new[]{g0},5,0,0,0,new EawHourlyGenerationState(false,0),"Direct","Test");
var storedHour=new HourlyStorageProductionRuntime.Hour(5,storageGen,storageTank,3,60,45,0);
var circuit=new HourlyHeatingCircuitRuntime.StepResult(0,1,55,45,55,45,2,1,3,"fixture");
var storedPlant=new HourlyGenerationProductionRuntime.PlantRun("PlantStorage",new[]{"Z2"},new[]{storageGen},2,5,0,5.5)
{ StorageHours=new[]{storedHour},HeatingCircuitHours=new[]{circuit},NonRecoverableDistributionLossKilowattHours=1 };
var storageAudit=En15316Part1Runtime.FromExistingHourly(new("StoragePostSolveResearch",new[]{storedPlant},Array.Empty<string>(),"Fixture"));
Near(storageAudit.Hours[0].StorageCircuitDeliveryKwh!.Value,3,"circuit receives one storage discharge");
Near(storageAudit.Hours[0].StorageDeltaKwh!.Value,1,"delta stored separately from service");
Near(storageAudit.Hours[0].DistributionLossKwh!.Value,1,"explicit circuit loss");
Near(storageAudit.TotalCarrierInputKwh,5.5,"carrier only from generator");
Near(storageAudit.MaxAbsoluteResidualKwh,0,"storage first law");
Check(storageAudit.UnresolvedDeliveryHours==0,"covered circuit request is observed");
var corrupt=storedPlant with {StorageHours=new[]{storedHour with {
    Tank=storageTank with { DeltaStoredEnergyKilowattHours=0 }}}};
Reject(()=>En15316Part1Runtime.FromExistingHourly(new("StoragePostSolveResearch",new[]{corrupt},Array.Empty<string>(),"Fixture")),"EN15316-1-LEDGER-002");
var rnd=new Random(1531601);
for(int i=0;i<1000;i++)
{
    var q=rnd.NextDouble()*25; var shortfall=rnd.NextDouble()*q;
    var genHour=new EawHourlyGenerationResult(new[]{g0 with {HeatingHeatKilowattHours=q-shortfall}},q,0,shortfall,0,new EawHourlyGenerationState(false,0),"Test","Test");
    var p=gen with {Hours=new[]{genHour}};
    var a=En15316Part1Runtime.FromExistingHourly(new("GeneratorOnly",new[]{p},Array.Empty<string>(),"Fixture"));
    Near(a.MaxAbsoluteResidualKwh,0,"random generator request closure");
    Near(a.TotalCarrierInputKwh,5.5,"random carrier unmodified");
}
Console.WriteLine($"EN15316-1 candidate selected kernel and system ledger checks {checks}/{checks} PASS");
