using IVANCALC.Epb.Iso52016;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
// All paths use the actual ISO 52016 matrix and identical physical inputs.
if(args.Length==1&&args[0]=="ahu"){ProjectionProbe.Run();return;}
if(args.Length==1&&args[0]=="probe"){FactorProbe.Run();return;}
int zones=int.Parse(args[0]),hours=int.Parse(args[1]),reps=int.Parse(args[2]);
string graph=args[3],mode=args[4];bool changing=args.Contains("changing");bool hot=args.Contains("hot");
if(zones<2||hours<1||reps<1)throw new ArgumentException();
var edges=new List<(int a,int b)>();
if(graph=="pairs"){for(int i=0;i+1<zones;i+=2)edges.Add((i,i+1));}
else if(graph=="blocks"){for(int i=0;i+1<zones;i++)if((i+1)%8!=0)edges.Add((i,i+1));}
else if(graph=="chain"||graph=="grid"){
 int width=graph=="grid"?(int)Math.Ceiling(Math.Sqrt(zones)):zones;
 for(int i=0;i<zones;i++){
  if(i+1<zones&&(i+1)%width!=0)edges.Add((i,i+1));
  if(i+width<zones)edges.Add((i,i+width));
 }
}else throw new ArgumentException("graph");
string Id(int i)=>"Z"+i;
double[] S(double v)=>Enumerable.Repeat(v,hours).ToArray();
var ww=edges.Select((e,k)=>new Iso52016SharedInterzoneNetwork.Wall("W"+k,Id(e.a),Id(e.b),15,1,300000)).ToArray();
var zz=Enumerable.Range(0,zones).Select(i=>{
 var faces=edges.Select((e,k)=>(e,k)).Where(x=>x.e.a==i||x.e.b==i).Select(x=>new Iso52016ElementInput("W"+x.k,Iso52016ElementKind.OpaqueInterzone,15,1,null,300000,Iso52016MassDistributionClass.D,0,0,4,4,16,4,.5,"IZ")).ToArray();
 var ext=faces[0] with {ElementId="EXT-"+i,Kind=Iso52016ElementKind.OpaqueExterior,AreaSquareMetres=20,SolarOrientationId="S"};
 var win=new Iso52016ElementInput("WIN-"+i,Iso52016ElementKind.TransparentExterior,4,null,1.2,0,Iso52016MassDistributionClass.D,0,.5,4,4,16,4,.5,"S");
 var outdoor=Enumerable.Range(0,hours).Select(h=>(hot?19:4)+13*Math.Sin(h*.25)).ToArray();
 var gain=Enumerable.Range(0,hours).Select(h=>((i*13+h*7)%11)*(hot?260d:100d)).ToArray();
 var solar=Enumerable.Range(0,hours).Select(h=>Math.Max(0,Math.Sin(h*.2))*300).ToArray();
 var b=new Iso52016HourlyBoundaryInput(S(3600),outdoor,outdoor,changing?Enumerable.Range(0,hours).Select(h=>20d+((h/3+i)%3)*7).ToArray():S(20),gain,S(20+(i%3)*.3),S(24+(i%3)*.3),new Dictionary<string,IReadOnlyList<double>>{{"S",solar}},Enumerable.Repeat(1,hours).ToArray(),faces.ToDictionary(f=>f.ElementId,f=>(IReadOnlyList<double>)S(20)));
 return new Iso52016HourlySolverInput(new Iso52016ZoneInput(Id(i),100,100000,6,.4,.1,.7,.5,2000,1800,0),[ext,win,..faces],b,0,hours,20,Iso52016Standard.Source("6.5/Annex D"));
}).ToArray();
var ownership=edges.Select((e,k)=>new Iso52016UnifiedMultizoneMatrix.PhysicalFaceOwnership("W"+k,"W"+k,"W"+k)).ToArray();
var exchanges=edges.Where((e,k)=>k%3==0).Select(e=>new Iso52016UnifiedMultizoneMatrix.AirExchange(Id(e.a),Id(e.b),8)).ToArray();
var schedulerType=Type.GetType("IVANCALC.Epb.Core.E4D2CpuScheduler, IVANCALC.Epb.Core");
var resetProfile=schedulerType?.GetMethod("ResetProfile");var snapshotProfile=schedulerType?.GetMethod("Snapshot");
var phases=new Dictionary<string,int>();
bool timedWithoutPhases=Environment.GetEnvironmentVariable("R7H6_E4D3_TIMING")=="1"; bool observing=!timedWithoutPhases;
IDisposable? Observe(string name){phases[name]=phases.GetValueOrDefault(name)+1;return null;}
Iso52016UnifiedMultizoneMatrix.Result Run()=>mode.StartsWith("stable-")?Iso52016UnifiedMultizoneMatrix.CalculateAdaptive(zz,ww,exchanges,faceOwnership:ownership,phaseScope:observing?Observe:null,strategy:Enum.Parse<Iso52016UnifiedMultizoneMatrix.SolverStrategy>(mode[7..])):mode=="condensed"?Iso52016UnifiedMultizoneMatrix.CalculateCondensed(zz,ww,exchanges,faceOwnership:ownership):Iso52016UnifiedMultizoneMatrix.CalculateScalable(zz,ww,exchanges,faceOwnership:ownership,forceSparse:true);
try{
 var cpuTimes=new List<double>();var times=new List<double>();var alloc=new List<long>();string? digest=null;double residual=0,heat=0,cool=0;int warmup=3; Iso52016UnifiedMultizoneMatrix.Result? last=null;
 for(int i=-warmup;i<reps;i++){
  phases.Clear(); resetProfile?.Invoke(null,null);GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();long before=GC.GetTotalAllocatedBytes(true);var cpu=Process.GetCurrentProcess().TotalProcessorTime;var sw=Stopwatch.StartNew();var result=Run();sw.Stop();var cpuElapsed=(Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalSeconds;last=result;long allocated=GC.GetTotalAllocatedBytes(true)-before;
  if(result.Hours.Count!=hours||result.MaxAbsoluteHourlyResidualJoules>1e-3)throw new Exception("hourly first law or coverage");
  string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result)));
  if(digest!=null&&digest!=hash)throw new Exception("nondeterministic");digest=hash;residual=result.MaxAbsoluteHourlyResidualJoules;
  heat=result.Hours.Sum(h=>h.DeliveredHvacWatts.Values.Where(x=>x>0).Sum())/1000;cool=-result.Hours.Sum(h=>h.DeliveredHvacWatts.Values.Where(x=>x<0).Sum())/1000;
  if(i>=0){times.Add(sw.Elapsed.TotalSeconds);alloc.Add(allocated);cpuTimes.Add(cpuElapsed);}
 }
 // Gather phase counts outside the timing samples; verify the instrumentation does not change physical results.
 if(timedWithoutPhases){observing=true;phases.Clear();var checkedResult=Run();if(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(checkedResult)))!=digest)throw new Exception("observed result mismatch");}
 if(args.Contains("export"))File.WriteAllBytes(args[^1],JsonSerializer.SerializeToUtf8Bytes(last));
 Console.WriteLine(JsonSerializer.Serialize(new{Status="PASS",ProcessorCount=Environment.ProcessorCount,RequestedWorkers=Environment.GetEnvironmentVariable("IVANCALC_E4D3_WORKERS"),Zones=zones,Nodes=8*zones+5*edges.Count,Edges=edges.Count,Hours=hours,Graph=graph,Mode=mode,Changing=changing,Hot=hot,MedianSeconds=times.Order().ElementAt(reps/2),Seconds=times,CpuSeconds=cpuTimes,StopwatchFrequency=Stopwatch.Frequency,Scheduler=snapshotProfile?.Invoke(null,null),MedianAllocatedBytes=alloc.Order().ElementAt(reps/2),PeakWorkingSetBytes=Process.GetCurrentProcess().PeakWorkingSet64,ResultSha256=digest,Residual=residual,HeatingKwh=heat,CoolingKwh=cool,Phases=phases}));
}catch(NotSupportedException ex){Console.WriteLine(JsonSerializer.Serialize(new{Status="HOLD",Zones=zones,Mode=mode,Reason=ex.Message}));}
