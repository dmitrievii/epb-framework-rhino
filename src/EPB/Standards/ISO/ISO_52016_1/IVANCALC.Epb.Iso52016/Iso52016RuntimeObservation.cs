using System;
using System.Threading;

namespace IVANCALC.Epb.Iso52016;

/// <summary>WP-22 R2 opt-in scalar snapshots of the real coupled-hour
/// execution. Observation never advances or owns physical states.</summary>
public sealed record Iso52016RuntimeEvent(
    int Hour, int Iteration, string Phase, string Actor,
    string ZoneId, string Quantity, double Value, string Evidence);

/// <summary>Per-execution scoped trace with a fail-isolated observer. An
/// observer failure can invalidate the AUDIT, but must never alter an accepted
/// thermal hour or create a partially accepted physical transaction.
/// Sessions are not transferable between parallel calculations.</summary>
public static class Iso52016RuntimeObservation
{
    public sealed class Session : IDisposable
    {
        internal readonly Action<Iso52016RuntimeEvent> Observer;
        internal readonly Session? Previous;
        private long _failures;
        private bool _disposed;
        internal Session(Action<Iso52016RuntimeEvent> observer)
        {
            Observer=observer;
            Previous=Current.Value;
            Current.Value=this;
        }
        public long FailureCount=>Interlocked.Read(ref _failures);
        internal void Emit(Iso52016RuntimeEvent value)
        {
            try { Observer(value); }
            catch(Exception) { Interlocked.Increment(ref _failures); }
        }
        public void Dispose()
        {
            if(_disposed)return;
            _disposed=true;
            Current.Value=Previous;
        }
    }
    private static readonly AsyncLocal<Session?> Current=new();
    public static bool Enabled=>Current.Value is not null;
    public static Session Begin(Action<Iso52016RuntimeEvent> onEvent)
    {
        ArgumentNullException.ThrowIfNull(onEvent);
        return new Session(onEvent);
    }
    public static void Emit(int hour,int iteration,string phase,string actor,
        string zoneId="",string quantity="",double value=0,string evidence="")
    {
        var sink=Current.Value;
        if(sink is not null)
            sink.Emit(new Iso52016RuntimeEvent(hour,iteration,phase,actor,zoneId,quantity,value,evidence));
    }
}
