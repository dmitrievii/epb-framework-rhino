using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace IVANCALC.Epb.Core.Performance;

public enum EpbProfileMode { Off, Standard, Deep }
public sealed record EpbPerformanceRow(string Operation, long Calls, double InclusiveMs, double SelfMs,
    double MeanMs, double MaxMs, double P95SampleMs, long ThreadAllocatedBytes, bool P95IsSampled);
public sealed record EpbSlowHour(string ZoneId,int HourIndex,double SolverMs,int ElementCount);
public sealed record EpbPerformanceReport(string RunId, string Method, string Mode, string Status,
    DateTimeOffset StartedUtc, double WallMs, IReadOnlyList<EpbPerformanceRow> Operations,
    IReadOnlyDictionary<string,long> Counters, IReadOnlyDictionary<string,double> Gauges,
    string ExportDirectory, string Summary)
{
    public IReadOnlyList<EpbSlowHour> SlowestZoneHours {get; init;}=Array.Empty<EpbSlowHour>();
};

/// <summary>Opt-in hierarchical timing and workload instrumentation. Never affects numerical inputs.
/// Self time excludes the timed child scopes. Allocation is thread-local and not global process memory.
/// P95 uses bounded samples; reports explicitly distinguish sampled percentiles.</summary>
public sealed class EpbExecutionProfiler : IDisposable
{
    private sealed class Aggregate
    {
        public long Calls, Bytes;
        public double Inclusive, Self, Maximum;
        public readonly List<double> Samples = new(256);
        public void Add(double elapsed,double self,long bytes)
        {
            Calls++;Inclusive+=elapsed;Self+=Math.Max(0,self);Maximum=Math.Max(Maximum,elapsed);Bytes+=Math.Max(0,bytes);
            if(Samples.Count<256)Samples.Add(elapsed);
            else if((Calls&(Calls-1))==0)Samples[(int)(Calls%256)]=elapsed;
        }
    }
    private sealed class Frame
    {
        public required string Path;
        public required long Start, Bytes;
        public Frame? Parent;
        public double Children;
        public bool Closed;
    }
    public readonly struct Scope : IDisposable
    {
        private readonly EpbExecutionProfiler? _owner;
        private readonly object? _frame;
        internal Scope(EpbExecutionProfiler? p,object? f){_owner=p;_frame=f;}
        public void Dispose(){if(_owner is not null&&_frame is Frame f)_owner.End(f);}
    }
    private static readonly AsyncLocal<EpbExecutionProfiler?> Slot=new();
    private readonly AsyncLocal<Frame?> _stack=new();
    private readonly EpbExecutionProfiler? _previous;
    private readonly object _gate=new();
    private readonly Dictionary<string,Aggregate> _operations=new(StringComparer.Ordinal);
    private readonly Dictionary<string,long> _counts=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> _gauges=new(StringComparer.Ordinal);
    private readonly List<EpbSlowHour> _slowest=new(20);
    private readonly long _start=Stopwatch.GetTimestamp();
    private readonly DateTimeOffset _utc=DateTimeOffset.UtcNow;
    private EpbPerformanceReport? _result;
    public EpbProfileMode Mode {get;}
    public string Method {get;}
    public static EpbExecutionProfiler? Current=>Slot.Value;
    private EpbExecutionProfiler(string method,EpbProfileMode mode){Method=method;Mode=mode;_previous=Slot.Value;}
    public static EpbExecutionProfiler Begin(string method,EpbProfileMode mode)
    {var p=new EpbExecutionProfiler(method,mode);Slot.Value=p;return p;}
    public static Scope Measure(string operation,bool deepOnly=false)
    {
        var p=Slot.Value;
        if(p is null||p.Mode==EpbProfileMode.Off||(deepOnly&&p.Mode!=EpbProfileMode.Deep))return default;
        var parent=p._stack.Value;
        var frame=new Frame{Parent=parent,Path=parent is null?operation:parent.Path+"/"+operation,
            Start=Stopwatch.GetTimestamp(),Bytes=GC.GetAllocatedBytesForCurrentThread()};
        p._stack.Value=frame;
        return new Scope(p,frame);
    }
    private void End(Frame frame)
    {
        if(frame.Closed)return;
        frame.Closed=true;
        var elapsed=Stopwatch.GetElapsedTime(frame.Start).TotalMilliseconds;
        var bytes=GC.GetAllocatedBytesForCurrentThread()-frame.Bytes;
        if(ReferenceEquals(_stack.Value,frame))_stack.Value=frame.Parent;
        if(frame.Parent is not null)frame.Parent.Children+=elapsed;
        lock(_gate)
        {
            if(!_operations.TryGetValue(frame.Path,out var a))_operations.Add(frame.Path,a=new Aggregate());
            a.Add(elapsed,elapsed-frame.Children,bytes);
        }
    }
    public static void Count(string name,long value=1,bool deepOnly=false)
    {
        var p=Slot.Value;
        if(p is null||p.Mode==EpbProfileMode.Off||(deepOnly&&p.Mode!=EpbProfileMode.Deep))return;
        lock(p._gate)p._counts[name]=p._counts.GetValueOrDefault(name)+value;
    }
    public static void Gauge(string name,double value)
    {
        var p=Slot.Value;if(p is null||p.Mode==EpbProfileMode.Off)return;
        lock(p._gate)p._gauges[name]=value;
    }
    public static void ObserveZoneHour(string zoneId,int hourIndex,double solverMs,int elementCount)
    {
        var p=Slot.Value;
        if(p is null||p.Mode!=EpbProfileMode.Deep)return;
        lock(p._gate)
        {
            if(p._slowest.Count==20 && solverMs<=p._slowest[^1].SolverMs)return;
            p._slowest.Add(new EpbSlowHour(zoneId,hourIndex,solverMs,elementCount));
            p._slowest.Sort((a,b)=>b.SolverMs.CompareTo(a.SolverMs));
            if(p._slowest.Count>20)p._slowest.RemoveAt(20);
        }
    }
    public EpbPerformanceReport Complete(string status="Completed")
    {
        lock(_gate)
        {
            if(_result is not null)return _result;
            var rows=_operations.Select(kv=>
            {
                var a=kv.Value;var samples=a.Samples.OrderBy(x=>x).ToArray();
                var p95=samples.Length==0?0:samples[(int)Math.Ceiling(samples.Length*.95)-1];
                return new EpbPerformanceRow(kv.Key,a.Calls,a.Inclusive,a.Self,
                    a.Calls==0?0:a.Inclusive/a.Calls,a.Maximum,p95,a.Bytes,a.Calls>samples.Length);
            }).OrderByDescending(x=>x.SelfMs).ToArray();
            var runId=_utc.ToString("yyyyMMdd_HHmmss_fff",CultureInfo.InvariantCulture)+"_"+Guid.NewGuid().ToString("N")[..8];
            var path=Path.Combine(Path.GetTempPath(),"IVANCALC_EAW_Performance",runId);
            var wall=Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            var summary=new StringBuilder($"PERFORMANCE: {Method} [{Mode}] {status}; elapsed {wall:0.##} ms\n");
            foreach(var r in rows.Take(20))summary.AppendLine($"{r.Operation}: self={r.SelfMs:0.###} ms inclusive={r.InclusiveMs:0.###} ms calls={r.Calls} mean={r.MeanMs:0.######} ms max={r.MaxMs:0.###} ms");
            foreach(var c in _counts.OrderBy(x=>x.Key).Take(30))summary.AppendLine($"COUNT {c.Key}={c.Value}");
            foreach(var g in _gauges.OrderBy(x=>x.Key).Take(30))summary.AppendLine($"GAUGE {g.Key}={g.Value:0.###}");
            summary.AppendLine("Full JSON/CSV/TXT: "+path);
            _result=new EpbPerformanceReport(runId,Method,Mode.ToString(),status,_utc,wall,rows,
                new Dictionary<string,long>(_counts),new Dictionary<string,double>(_gauges),path,summary.ToString())
                {SlowestZoneHours=_slowest.ToArray()};
        }
        try{Export(_result!);}catch(Exception ex){_result=_result! with{Summary=_result!.Summary+"\nEXPORT ERROR: "+ex.Message};}
        return _result!;
    }
    private static void Export(EpbPerformanceReport report)
    {
        Directory.CreateDirectory(report.ExportDirectory);
        File.WriteAllText(Path.Combine(report.ExportDirectory,"calculate_performance.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        using(var csv=new StreamWriter(Path.Combine(report.ExportDirectory,"calculate_hotspots.csv"),false,Encoding.UTF8))
        {
            csv.WriteLine("operation,calls,inclusive_ms,self_ms,mean_ms,max_ms,p95_sample_ms,p95_sampled,allocated_thread_bytes");
            foreach(var r in report.Operations)csv.WriteLine(string.Join(",",new[]{Csv(r.Operation),r.Calls.ToString(),N(r.InclusiveMs),N(r.SelfMs),N(r.MeanMs),N(r.MaxMs),N(r.P95SampleMs),r.P95IsSampled?"true":"false",r.ThreadAllocatedBytes.ToString()}));
        }
        using(var csv=new StreamWriter(Path.Combine(report.ExportDirectory,"calculate_scaling.csv"),false,Encoding.UTF8))
        {
            csv.WriteLine("kind,name,value");
            foreach(var x in report.Counters.OrderBy(x=>x.Key))csv.WriteLine("counter,"+Csv(x.Key)+","+x.Value);
            foreach(var x in report.Gauges.OrderBy(x=>x.Key))csv.WriteLine("gauge,"+Csv(x.Key)+","+N(x.Value));
            foreach(var x in report.SlowestZoneHours)csv.WriteLine("slow_hour,"+Csv(x.ZoneId+"/"+x.HourIndex)+","+N(x.SolverMs));
        }
        File.WriteAllText(Path.Combine(report.ExportDirectory,"calculate_performance.txt"),report.Summary);
    }
    private static string N(double x)=>x.ToString("G17",CultureInfo.InvariantCulture);
    private static string Csv(string x)=>"\""+x.Replace("\"","\"\"")+"\"";
    public void Dispose(){if(_result is null)Complete("Aborted");if(ReferenceEquals(Slot.Value,this))Slot.Value=_previous;}
}
