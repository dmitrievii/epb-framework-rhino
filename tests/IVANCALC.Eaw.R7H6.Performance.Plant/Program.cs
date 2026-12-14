using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using Snapshot=IVANCALC.Eaw.Grasshopper.Runtime.EquipmentAdmission.Snapshot;
var bind=typeof(EquipmentAdmission).Assembly.GetType("IVANCALC.Eaw.Grasshopper.Runtime.Generation.R7C.PreparedPlant")?.GetMethod("Bind",BindingFlags.Static|BindingFlags.NonPublic)?.CreateDelegate<Func<Snapshot,Snapshot>>();
GeneratorPerformance Perf(double scale,bool modulated)=>new(GeneratorPerformanceMethod.ManufacturerMap,null,null,
    new[]{new GeneratorMapPoint(10,55,5*scale,2.1,"d"),new GeneratorMapPoint(-10,35,4*scale,3.1,"a"),new GeneratorMapPoint(10,35,6*scale,4.2,"c"),new GeneratorMapPoint(-10,55,3*scale,1.8,"b")},
    GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries,"Manufacturer fixture",modulated?new[]{new GeneratorPartLoadPoint(1,1),new GeneratorPartLoadPoint(.2,.83),new GeneratorPartLoadPoint(.6,1.08)}:null,modulated?.2:null);
PhysicalGenerator Unit(string id,double scale,bool modulated)=>new(id,GeneratorTechnology.HeatPump,GeneratorService.Heating,Perf(scale,modulated),null){HeatingCircuitIds=["H1","H2"]};
var graph=new MultiEmitterAuthoring.Graph([new("H1","H1","Heating",35,25),new("H2","H2","Heating",55,45)],[]);
Snapshot Make(PhysicalGenerationPlant plant)=>EquipmentAdmission.Inspect(graph,new([],[]),[new("P",plant)],null,[],[],"accepted");
var raw=new List<Snapshot>();
foreach(var strategy in Enum.GetValues<GeneratorDispatchStrategy>())
foreach(var arrangement in new[]{GeneratorArrangement.Independent,GeneratorArrangement.ParallelStaged,GeneratorArrangement.BivalentAlternative,GeneratorArrangement.BivalentParallel})
foreach(var modulated in new[]{false,true})
{
    var units=arrangement==GeneratorArrangement.Independent?new[]{Unit("A",1,modulated)}:new[]{Unit("A",1,modulated),Unit("B",1.7,modulated)};
    raw.Add(Make(new(units,arrangement,strategy,"Fixture") {PrimaryGeneratorId=arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel?"A":null,BivalenceOutdoorCelsius=-2}));
}
var prepared=raw.Select(s=>bind?.Invoke(s)??s).ToArray();
var cases=new List<(int Index,double Outdoor,CircuitDemand[] Requests)>();
for(int i=0;i<raw.Count;i++)
foreach(var outdoor in new[]{-11d,-10,-2,0,10,11})
foreach(var sink in new[]{34d,35,45,55,56})
foreach(var demand in new[]{0d,1e-10,.3,1.2,4.8,9.5,18})
    cases.Add((i,outdoor,[new("H1",GeneratorService.Heating,demand,sink,1),new("H2",GeneratorService.Heating,demand*.3,sink,0)]));
// Public and prepared paths must produce the same complete serialized result or same rejection.
string Outcome(Snapshot s,(int Index,double Outdoor,CircuitDemand[] Requests) c,out bool ok){try{var r=EquipmentAdmission.DispatchDraft(s,1,c.Outdoor,c.Requests);ok=true;return JsonSerializer.Serialize(r);}catch(InvalidOperationException e){ok=false;return e.GetType().FullName+"|"+e.Message;}}
using var dig=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);int success=0,fail=0;
foreach(var c in cases){var a=Outcome(raw[c.Index],c,out var ok);var b=Outcome(prepared[c.Index],c,out var ok2);if(a!=b||ok!=ok2)throw new Exception("Prepared/public dispatch mismatch: "+c);if(ok)success++;else fail++;dig.AppendData(System.Text.Encoding.UTF8.GetBytes(b+"\n"));}
// The private generator definition must not alias caller-authored mutable lists.
if(bind is not null){var s=Make(new(new[]{Unit("A",1,false)},GeneratorArrangement.Independent,GeneratorDispatchStrategy.CapacityBased,"Isolation"));var p=bind(s);var c=(0,0d,new[]{new CircuitDemand("H1",GeneratorService.Heating,2,45)});var before=Outcome(p,c,out _);s.Plants[0].Plant.Generators[0].HeatingCircuitIds![0]="REMOVED";if(Outcome(p,c,out _)!=before||Outcome(s,c,out _)==before)throw new Exception("Prepared topology aliases mutable input");}
var timed=cases.Where(c=>c.Outdoor>=-10&&c.Outdoor<=10&&c.Requests[0].SinkCelsius>=35&&c.Requests[0].SinkCelsius<=55).ToArray();
void Run(){foreach(var c in timed){try{_ = EquipmentAdmission.DispatchDraft(prepared[c.Index],1,c.Outdoor,c.Requests);}catch(InvalidOperationException){}}}
Run();var seconds=new List<double>();var bytes=new List<long>();for(int k=0;k<5;k++){var start=GC.GetAllocatedBytesForCurrentThread();var sw=Stopwatch.StartNew();Run();sw.Stop();seconds.Add(sw.Elapsed.TotalSeconds);bytes.Add(GC.GetAllocatedBytesForCurrentThread()-start);}
Console.WriteLine(JsonSerializer.Serialize(new{Prepared=bind is not null,Cases=cases.Count,SuccessfulCalls=success,ExceptionalCalls=fail,ResultSha256=Convert.ToHexString(dig.GetHashAndReset()),CallsPerRepetition=timed.Length,Seconds=seconds,AllocatedBytes=bytes,MedianSeconds=seconds.Order().ElementAt(2),MedianAllocatedBytes=bytes.Order().ElementAt(2)}));
