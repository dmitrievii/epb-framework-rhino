using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

// Validation boundary only. No target values are supplied to numerical operators.
if(args.Length!=3) throw new ArgumentException("Usage: ROOT PHASE510_DLL NEW_OUTPUT_DIRECTORY");
var root=Path.GetFullPath(args[0]); var dll=Path.GetFullPath(args[1]); var output=Path.GetFullPath(args[2]);
if(Directory.Exists(output)||File.Exists(output)) throw new IOException("Output must be new");
Directory.CreateDirectory(output);
var plans=new[]{
 new ScenarioPlan("gw-baseline",Family.Groundwater,Topology.Inherited,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("gw-local",Family.Groundwater,Topology.LocalDhw,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("gw-interval",Family.Groundwater,Topology.LocalDhw,Sink.Interval,Frequency.Inherited),
 new ScenarioPlan("gw-full-interval",Family.Groundwater,Topology.LocalDhw,Sink.FullInterval,Frequency.Inherited),
 new ScenarioPlan("bi-hp-rk",Family.Bivalent,Topology.HpBufferDeclaredDhw,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("bi-hp-site",Family.Bivalent,Topology.HpBufferDeclaredDhw,Sink.Inherited,Frequency.Site),
 new ScenarioPlan("bi-boiler-rk",Family.Bivalent,Topology.BoilerBufferDeclaredDhw,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("solar-boundary",Family.SolarWoodchip,Topology.SolarBoundary,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("solar-split-cap",Family.SolarWoodchip,Topology.SolarSplitCap,Sink.Inherited,Frequency.Inherited),
 new ScenarioPlan("solar-shared-boiler",Family.SolarWoodchip,Topology.SolarSharedBoiler,Sink.Inherited,Frequency.Inherited)
};
int guards=0;
foreach(var p in new[]{plans[0] with {Topology=Topology.SolarBoundary},plans[0] with {Frequency=Frequency.Site},plans[4] with {Sink=Sink.FullInterval},plans[7] with {Topology=Topology.HpBufferDeclaredDhw},plans[0] with {Id="../escape"},plans[0] with {Family=(Family)999}}){try{p.Resolve();}catch(ArgumentException){guards++;continue;}throw new Exception("Invalid plan accepted");}
var options=new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}};
File.WriteAllText(Path.Combine(output,"scenario-plans.json"),JsonSerializer.Serialize(plans.Select(p=>new{Plan=p,Table=p.Table,Edition=2025,Climates=new[]{"REAL_REFERENCE","REAL_SITE"},StatutoryAdmission=false,Environment=p.Resolve()}),options));
using var traceOutput=new StreamWriter(Path.Combine(output,"canonical-service-trace.csv"));
traceOutput.WriteLine(ServiceTrace.Header);
foreach(var p in plans){
 var destination=Path.Combine(output,p.Id);
 var start=new ProcessStartInfo("dotnet"){WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};
 start.ArgumentList.Add(dll);start.ArgumentList.Add(root);start.ArgumentList.Add(destination);
 foreach(var k in start.Environment.Keys.Where(k=>k.StartsWith("E5D5",StringComparison.Ordinal)).ToArray())start.Environment.Remove(k);
 foreach(var kv in p.Resolve())start.Environment[kv.Key]=kv.Value;
 using var process=Process.Start(start)??throw new InvalidOperationException("Launch failed");
 var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await process.WaitForExitAsync();
 File.WriteAllText(Path.Combine(output,p.Id+".log"),await stdout+await stderr);File.WriteAllText(Path.Combine(output,p.Id+".exit"),process.ExitCode.ToString());
 if(process.ExitCode!=2)throw new InvalidOperationException($"{p.Id}: expected isolated diagnostic exit 2, got {process.ExitCode}");
 using var trace=JsonDocument.Parse(File.ReadAllText(Path.Combine(destination,"service-balance-trace.json")));
 var rows=trace.RootElement.EnumerateArray().ToArray();
 if(rows.Length!=2||rows.Any(r=>r.GetProperty("table").GetInt32()!=p.Table)||!rows.Select(r=>r.GetProperty("semanticCase").GetString()).ToHashSet().SetEquals(new[]{"REAL_REFERENCE","REAL_SITE"}))throw new InvalidOperationException($"{p.Id}: trace scope mismatch");
 foreach(var row in rows)foreach(var line in ServiceTrace.Project(p,row,Path.Combine(destination,"service-balance-trace.json")))traceOutput.WriteLine(line);
 Console.WriteLine($"{p.Id}: 2 isolated service traces");
}
Console.WriteLine($"REF2: {plans.Length} typed plans; {guards} invalid-plan rejections; no statutory admission");

enum Family {Groundwater,Bivalent,SolarWoodchip}
enum Topology {Inherited,LocalDhw,HpBufferDeclaredDhw,BoilerBufferDeclaredDhw,SolarBoundary,SolarSplitCap,SolarSharedBoiler}
enum Sink {Inherited,Interval,FullInterval}
enum Frequency {Inherited,Site}
sealed record ScenarioPlan(string Id,Family Family,Topology Topology,Sink Sink,Frequency Frequency){
 public int Table=>Family switch{Family.Groundwater=>46,Family.Bivalent=>48,Family.SolarWoodchip=>50,_=>throw new ArgumentException("Family")};
 public IReadOnlyDictionary<string,string> Resolve(){
  if(string.IsNullOrEmpty(Id)||Id.Any(c=>!(char.IsAsciiLetterOrDigit(c)||c=='-'))||!Enum.IsDefined(Sink)||!Enum.IsDefined(Frequency))throw new ArgumentException("Invalid plan identity/policy");
  var env=new Dictionary<string,string>();
  switch(Family){
   case Family.Groundwater when Topology is Topology.Inherited or Topology.LocalDhw && Frequency==Frequency.Inherited:
    env["E5D5B11A_MODE"]=Topology==Topology.Inherited?"baseline":"local-dhw";
    if(Sink!=Sink.Inherited)env["E5D5B12J_MODE"]=Sink==Sink.Interval?"interval":"full-interval";break;
   case Family.Bivalent when Topology is Topology.HpBufferDeclaredDhw or Topology.BoilerBufferDeclaredDhw && Sink==Sink.Inherited:
    env["E5D5B11G_MODE"]=Topology==Topology.HpBufferDeclaredDhw?"hp-buffer-rated-dhw":"boiler-buffer-rated-dhw";
    env["E5D5B11L_RECEIPT"]="1";env["E5D5B11L_SITE_FREQUENCY"]=Frequency==Frequency.Site?"1":"0";break;
   case Family.SolarWoodchip when Sink==Sink.Inherited && Frequency==Frequency.Inherited:
    env["E5D5B12F_MODE"]=Topology switch{Topology.SolarBoundary=>"solar-boundary",Topology.SolarSplitCap=>"solar-split-cap",Topology.SolarSharedBoiler=>"solar-shared-boiler",_=>throw new ArgumentException("Solar topology")};break;
   default:throw new ArgumentException("Incompatible scenario policies");
  }
  return env;
 }
}
