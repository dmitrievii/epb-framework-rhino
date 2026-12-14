using System.Runtime.ExceptionServices;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IVANCALC.Epb.Core;

/// <summary>Process-local budget for additional workers, not for externally owned caller threads.
/// Nonblocking leases avoid deadlocks and nested batches; results/errors are published in input order.
/// </summary>
public static class E4D2CpuScheduler
{
    private static readonly int Budget=Math.Max(0,Environment.ProcessorCount-1);
    private static int leased;
    private static readonly int DiagnosticWorkers=int.TryParse(Environment.GetEnvironmentVariable("IVANCALC_E4D3_WORKERS"),out int n)&&n>=1?n:0;
    private static readonly bool Profiling=Environment.GetEnvironmentVariable("IVANCALC_E4D3_PROFILE")=="1";
    private static readonly string? DiagnosticOperator=Environment.GetEnvironmentVariable("IVANCALC_E4D3_OPERATOR");
    private static readonly bool? DiagnosticBlocks=Environment.GetEnvironmentVariable("IVANCALC_E4D3_BLOCKS") switch {"1"=>true,"0"=>false,_=>null};
    public static bool ExperimentalBlockParallelism=>DiagnosticBlocks??(DiagnosticWorkers>1&&(DiagnosticOperator is null||DiagnosticOperator=="matrix_block_parallel_batch"));
    public sealed record PhaseMetrics(string Phase,int GrantedWorkers,long Batches,long Items,long BatchTicks,long BodyTicks,long BodyAllocatedBytes,long PeakConcurrentBodies,long ThreadCpuNanoseconds,long CpuMeasuredItems);
    private sealed class Counter {internal long Batches,Items,BatchTicks,BodyTicks,Bytes,Peak,CpuNanos,CpuItems;}
    private static readonly ConcurrentDictionary<(string,int),Counter> Counters=new();
    public static PhaseMetrics[] Snapshot()=>Counters.OrderBy(k=>k.Key.Item1,StringComparer.Ordinal).ThenBy(k=>k.Key.Item2).Select(k=>{
        var c=k.Value;lock(c)return new PhaseMetrics(k.Key.Item1,k.Key.Item2,c.Batches,c.Items,c.BatchTicks,c.BodyTicks,c.Bytes,c.Peak,c.CpuNanos,c.CpuItems);
    }).ToArray();
    public static void ResetProfile()=>Counters.Clear(); // diagnostics only, no active batches
    private static void Publish(string phase,int workers,long items,long elapsed,long body,long bytes,long peak,long cpuNanos,long cpuItems)
    {
        var c=Counters.GetOrAdd((phase,workers),_=>new Counter());lock(c){c.Batches++;c.Items+=items;c.BatchTicks+=elapsed;c.BodyTicks+=body;c.Bytes+=bytes;c.Peak=Math.Max(c.Peak,peak);c.CpuNanos+=cpuNanos;c.CpuItems+=cpuItems;}
    }
    // Actual thread CPU clocks are optional diagnostic measurements. Unsupported
    // platforms report zero measured items, never a fabricated CPU duration.
    [StructLayout(LayoutKind.Sequential)] private struct Timespec {internal long Seconds,Nanoseconds;}
    [DllImport("libc",EntryPoint="clock_gettime")] private static extern int ClockGetTime(int clock,out Timespec ts);
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(IntPtr thread,out long creation,out long exit,out long kernel,out long user);
    private static long ThreadCpuNow()
    {
        try {
            if(OperatingSystem.IsLinux()&&Environment.Is64BitProcess&&ClockGetTime(3,out var ts)==0)return ts.Seconds*1_000_000_000L+ts.Nanoseconds;
            if(OperatingSystem.IsWindows()&&GetThreadTimes(GetCurrentThread(),out _,out _,out long kernel,out long user))return (kernel+user)*100L;
        } catch(DllNotFoundException){} catch(EntryPointNotFoundException){} catch(BadImageFormatException){}
        return -1;
    }
    [ThreadStatic] private static int depth;
    public static int ExtraWorkerBudget=>Budget;
    public static int LeasedExtraWorkers=>Volatile.Read(ref leased);
    // Preserve the inherited binary signature; the named overload is additive.
    public static int Recommend(int count,long work,long minimumWork,int maximumWorkers=int.MaxValue)
        =>RecommendCore(count,work,minimumWork,maximumWorkers,null);
    public static int Recommend(int count,long work,long minimumWork,string operatorPhase)
        =>RecommendCore(count,work,minimumWork,int.MaxValue,operatorPhase);
    public static int Recommend(int count,long work,long minimumWork,int maximumWorkers,string operatorPhase)
        =>RecommendCore(count,work,minimumWork,maximumWorkers,operatorPhase);
    private static int RecommendCore(int count,long work,long minimumWork,int maximumWorkers,string? operatorPhase)
    {
        if(count<2||work<=0)return 1;
        if(operatorPhase is not null&&DiagnosticWorkers>0&&(DiagnosticOperator is null||DiagnosticOperator==operatorPhase))return Math.Min(count,Math.Min(DiagnosticWorkers,Budget+1));
        if(minimumWork<=0||work<minimumWork||maximumWorkers<2)return 1;
        // E4D3 conservative admission derived from fixed-runtime crossover tests.
        // Scope: admitted operator families only; wider hardware remains unqualified.
        int admitted=operatorPhase switch
        {
            "heating_control_parallel_batch" or "emitter_parallel_batch"=>work>=32?4:2,
            "cooling_control_parallel_batch"=>work>=16?2:1,
            "matrix_response_parallel_batch"=>work>=2048?4:work>=1024?2:1,
            // No reproducible end-to-end improvement on short AHU fixtures.
            "ahu_pressure_parallel_batch" or "ahu_request_parallel_batch" or "ahu_coil_parallel_batch" or "ahu_steam_parallel_batch"=>1,
            _=>0
        };
        if(admitted>0)return Math.Min(Math.Min(count,maximumWorkers),Math.Min(admitted,Budget+1));
        // Require useful work per worker. Runtime allocation is a ceiling, not a target.
        return (int)Math.Min(Math.Min(Math.Min(count,maximumWorkers),Budget+1),Math.Max(2,work/minimumWork));
    }
    public static bool TryFor(int count,int requested,CancellationToken token,Action<int> body,Func<string,IDisposable?>? phaseScope=null,string phase="cpu_parallel_batch")
    {
        token.ThrowIfCancellationRequested();
        if(depth!=0||count<2||requested<2||Budget==0)return false;
        int grant;
        while(true)
        {
            int old=Volatile.Read(ref leased);grant=Math.Min(Math.Min(requested-1,count-1),Budget-old);
            if(grant<=0)return false;
            if(Interlocked.CompareExchange(ref leased,old+grant,old)==old)break;
        }
        try
        {
            using var scope=phaseScope?.Invoke(phase);
            var errors=new ExceptionDispatchInfo?[count];
            long ticks=0,bytes=0,items=0,cpuNanos=0,cpuItems=0;int active=0,peak=0;long start=Profiling?Stopwatch.GetTimestamp():0;
            Parallel.For(0,count,new ParallelOptions{MaxDegreeOfParallelism=grant+1,CancellationToken=token},i=>
            {
                depth++;
                long t=0,a=0,cpu=-1;
                if(Profiling){int current=Interlocked.Increment(ref active);int prior;while(current>(prior=Volatile.Read(ref peak))&&Interlocked.CompareExchange(ref peak,current,prior)!=prior){} t=Stopwatch.GetTimestamp();a=GC.GetAllocatedBytesForCurrentThread();cpu=ThreadCpuNow();}
                try{body(i);}
                catch(Exception ex) when(ex is not OperationCanceledException){errors[i]=ExceptionDispatchInfo.Capture(ex);}
                finally{
                    if(Profiling){long endCpu=ThreadCpuNow();if(cpu>=0&&endCpu>=cpu){Interlocked.Add(ref cpuNanos,endCpu-cpu);Interlocked.Increment(ref cpuItems);}Interlocked.Add(ref ticks,Stopwatch.GetTimestamp()-t);Interlocked.Add(ref bytes,GC.GetAllocatedBytesForCurrentThread()-a);Interlocked.Increment(ref items);Interlocked.Decrement(ref active);}
                    depth--;
                }
            });
            if(Profiling)Publish(phase,grant+1,items,Stopwatch.GetTimestamp()-start,ticks,bytes,peak,cpuNanos,cpuItems);
            foreach(var error in errors)error?.Throw();
            token.ThrowIfCancellationRequested();
            return true;
        }
        finally{Interlocked.Add(ref leased,-grant);}
    }
    public static void For(int count,int requested,CancellationToken token,Action<int> body,Func<string,IDisposable?>? phaseScope=null,string phase="cpu_parallel_batch")
    {
        if(TryFor(count,requested,token,body,phaseScope,phase))return;
        long start=Profiling?Stopwatch.GetTimestamp():0,allocated=Profiling?GC.GetAllocatedBytesForCurrentThread():0,cpu=Profiling?ThreadCpuNow():-1;
        for(int i=0;i<count;i++){token.ThrowIfCancellationRequested();body(i);}
        if(Profiling){long endCpu=ThreadCpuNow();long elapsed=Stopwatch.GetTimestamp()-start;bool measured=cpu>=0&&endCpu>=cpu;Publish(phase,1,count,elapsed,elapsed,GC.GetAllocatedBytesForCurrentThread()-allocated,count>0?1:0,measured?endCpu-cpu:0,measured?count:0);}
    }
}
