using System.Diagnostics;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Opt-in synchronous caller-thread profiling. Exclusive ticks subtract nested scopes;
/// no retained model/results, no global cache, and no numerical decisions.</summary>
public sealed class CoupledHourlyPerformance : IDisposable
{
    public sealed record Phase(string Name,long Calls,double ExclusiveSeconds,double InclusiveSeconds,long ExclusiveAllocatedBytes);
    private sealed class Totals { public long Calls,Self,All,Bytes; }
    [ThreadStatic] private static CoupledHourlyPerformance? active;
    private readonly Dictionary<string,Totals> totals=new(StringComparer.Ordinal);
    private readonly int thread=Environment.CurrentManagedThreadId;
    private Scope? top;
    private bool disposed;
    private CoupledHourlyPerformance(){if(active is not null)throw new InvalidOperationException("Nested performance sessions are not supported");active=this;}
    public static CoupledHourlyPerformance Begin()=>new();
    public static IDisposable? Measure(string name)=>active is {} p?new Scope(p,name):null;
    private sealed class Scope:IDisposable
    {
        private readonly CoupledHourlyPerformance owner; private readonly Scope? parent;private readonly Totals totals;
        private readonly long start,allocated;private long child,childBytes;private bool closed;
        public Scope(CoupledHourlyPerformance owner,string name){this.owner=owner;parent=owner.top;owner.top=this;if(!owner.totals.TryGetValue(name,out var t))owner.totals[name]=t=new();totals=t;start=Stopwatch.GetTimestamp();allocated=GC.GetAllocatedBytesForCurrentThread();}
        public void Dispose(){if(closed)return;if(owner.top!=this||owner.thread!=Environment.CurrentManagedThreadId)throw new InvalidOperationException("Unbalanced synchronous profiling scope");var ticks=Stopwatch.GetTimestamp()-start;var bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;totals.Calls++;totals.All+=ticks;totals.Self+=ticks-child;totals.Bytes+=bytes-childBytes;if(parent is not null){parent.child+=ticks;parent.childBytes+=bytes;}owner.top=parent;closed=true;}
    }
    public Phase[] Snapshot(){if(top is not null)throw new InvalidOperationException("Close phases before reading profile");return totals.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new Phase(x.Key,x.Value.Calls,(double)x.Value.Self/Stopwatch.Frequency,(double)x.Value.All/Stopwatch.Frequency,x.Value.Bytes)).ToArray();}
    public void Dispose(){if(disposed)return;if(top is not null||active!=this||thread!=Environment.CurrentManagedThreadId)throw new InvalidOperationException("Unbalanced performance session");active=null;disposed=true;}
}
