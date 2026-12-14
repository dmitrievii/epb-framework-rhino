using System.Security.Cryptography;
using System.Text;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// A pre-commit identity and purchased-energy admission gate for the single ISO 52016
/// physical hour. The owning physical source computes energy; this object NEVER
/// dispatches equipment, adds useful heat to carrier purchases, or writes H505x.
/// A failed Prepare cannot advance either the source's or this guard's clock.
/// Commit is called only after the wrapped physical CommitAcceptedHour succeeds.
/// </summary>
public sealed class AcceptedDeviceEnergyTransaction
{
    public sealed record Device(string DeviceId, string Owner, string Service,
        string Carrier, string Source);
    public sealed record Purchase(string DeviceId, string Owner, string Service,
        string Carrier, double PurchasedKwh);

    public sealed class PreparedHour
    {
        internal PreparedHour(AcceptedDeviceEnergyTransaction transaction, int hour,
            Purchase[] purchases, string stamp)
        {
            Transaction=transaction; Hour=hour; Purchases=Array.AsReadOnly(purchases);
            Stamp=stamp;
        }
        internal AcceptedDeviceEnergyTransaction Transaction {get;}
        internal string Stamp {get;}
        public int Hour {get;}
        public IReadOnlyList<Purchase> Purchases {get;}
    }

    // A read-only calendar projection of the SAME accepted purchases. Opt-in before
    // the first hour; never dispatch or register a second purchase.
    public sealed record DeviceMonths(Device Device,IReadOnlyList<double> MonthsKwh);
    public sealed record CalendarProjection(int InitializationHours,int AnnualHours,long DeviceHourReceipts,
        string AcceptedChainSha256,IReadOnlyList<DeviceMonths> Devices);
    private int[]? _monthAxis;
    private int _initializationHours;
    private Dictionary<string,double[]>? _acceptedMonths;
    public void EnableCalendarProjection(int initializationHours,IReadOnlyList<int> monthIndexOneBased)
    {
        if(_nextHour!=0||_pending is not null||_terminalFault||_monthAxis is not null||initializationHours<0||
           _totalHours-initializationHours is not (8760 or 8784)||monthIndexOneBased.Count!=_totalHours||
           monthIndexOneBased.Any(m=>m is <1 or >12))throw Hold("INVALID_OR_LATE_MONTH_PROJECTION");
        _initializationHours=initializationHours;_monthAxis=monthIndexOneBased.ToArray();
        _acceptedMonths=_roster.Keys.ToDictionary(k=>k,_=>new double[12],StringComparer.Ordinal);
    }
    public CalendarProjection AcceptedCalendarProjection()
    {
        RequireComplete();
        if(_acceptedMonths is null)throw Hold("MONTH_PROJECTION_NOT_ENABLED");
        return new(_initializationHours,_totalHours-_initializationHours,_receiptCount,_lastCommitStamp,
            Array.AsReadOnly(_roster.Values.OrderBy(d=>d.DeviceId,StringComparer.Ordinal).Select(d=>
                new DeviceMonths(d,Array.AsReadOnly((double[])_acceptedMonths[d.DeviceId].Clone()))).ToArray()));
    }
    private readonly Dictionary<string,Device> _roster;
    private int _nextHour;
    private readonly int _totalHours;
    private long _receiptCount;
    private string _lastCommitStamp="GENESIS";
    private PreparedHour? _pending;
    private bool _terminalFault;
    public bool IsTerminalFaulted => _terminalFault;
    public int AcceptedHours=>_nextHour;
    public long AcceptedDeviceHourReceipts=>_receiptCount;
    public int ExpectedDeviceCount=>_roster.Count;
    public string LastCommitStamp=>_lastCommitStamp;

    public AcceptedDeviceEnergyTransaction(IEnumerable<Device> frozenDevices,int totalHours)
    {
        ArgumentNullException.ThrowIfNull(frozenDevices);
        if(totalHours<=0)throw Hold("INVALID_CALENDAR");
        _totalHours=totalHours;
        _roster=new(StringComparer.Ordinal);
        foreach(var d in frozenDevices)
        {
            if(d is null||string.IsNullOrWhiteSpace(d.DeviceId)||
               string.IsNullOrWhiteSpace(d.Owner)||string.IsNullOrWhiteSpace(d.Service)||
               string.IsNullOrWhiteSpace(d.Carrier)||string.IsNullOrWhiteSpace(d.Source)||
               !(d.Source.StartsWith("MODEL:",StringComparison.Ordinal)||
                 d.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
                 d.Source.StartsWith("MEASURED:",StringComparison.Ordinal)||
                 d.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal)))
                throw Hold("INCOMPLETE_FROZEN_DEVICE");
            if(!_roster.TryAdd(d.DeviceId,d))
                throw Hold("DUPLICATE_FROZEN_DEVICE_ID:"+d.DeviceId);
        }
        if(_roster.Count==0)throw Hold("EMPTY_ROSTER");
    }
    private static InvalidOperationException Hold(string reason)=>
        new("WP23-R3-PHYSICAL-OWNER-HOLD:"+reason);

    public PreparedHour Prepare(int hour,IEnumerable<Purchase> purchases)
    {
        ArgumentNullException.ThrowIfNull(purchases);
        if(_terminalFault)throw Hold("TERMINAL_NESTED_COMMIT_FAILURE");
        if(_pending is not null)throw Hold("PREPARED_HOUR_ALREADY_PENDING");
        if(hour!=_nextHour||hour>=_totalHours)
            throw Hold("NONSEQUENTIAL_OR_REPEATED_HOUR:"+hour);
        var rows=purchases.ToArray();
        if(rows.Length!=_roster.Count)throw Hold("DEVICE_HOUR_ROSTER_INCOMPLETE");
        var covered=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows)
        {
            if(row is null||string.IsNullOrWhiteSpace(row.DeviceId)||
               !_roster.TryGetValue(row.DeviceId,out var frozen))
                throw Hold("UNKNOWN_DEVICE_ID:"+row?.DeviceId);
            if(!covered.Add(row.DeviceId))throw Hold("DUPLICATE_DEVICE_HOUR:"+row.DeviceId);
            if(row.Owner!=frozen.Owner||row.Service!=frozen.Service||
               row.Carrier!=frozen.Carrier)
                throw Hold("OWNER_SERVICE_OR_CARRIER_CHANGED:"+row.DeviceId);
            if(!double.IsFinite(row.PurchasedKwh)||row.PurchasedKwh<0)
                throw Hold("NONFINITE_OR_NEGATIVE_PURCHASE:"+row.DeviceId);
        }
        if(_acceptedMonths is not null&&hour>=_initializationHours)
            foreach(var row in rows)
                if(!double.IsFinite(_acceptedMonths[row.DeviceId][_monthAxis![hour]-1]+row.PurchasedKwh))
                    throw Hold("MONTH_ACCUMULATION_OVERFLOW:"+row.DeviceId);
        var stable=string.Join("\n",rows.OrderBy(x=>x.DeviceId,StringComparer.Ordinal)
            .Select(x=>x.DeviceId+"|"+x.Owner+"|"+x.Service+"|"+x.Carrier+"|"+
                x.PurchasedKwh.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
        var stamp=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            _lastCommitStamp+"\n"+hour+"\n"+stable)));
        return _pending=new PreparedHour(this,hour,rows,stamp);
    }

    /// <summary>Must be called after successful inner physical commit. No calculation,
    /// foreign callbacks or allocation can fail at this stage for a valid prepared hour.</summary>
    public void Commit(PreparedHour prepared)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if(_terminalFault || !ReferenceEquals(_pending,prepared)||
           !ReferenceEquals(prepared.Transaction,this)||prepared.Hour!=_nextHour||
           prepared.Purchases.Count!=_roster.Count)
            throw Hold("STALE_OR_FOREIGN_PREPARE");
        // Only a previously validated and owned plan is eligible; no second purchase.
        if(_acceptedMonths is not null&&prepared.Hour>=_initializationHours)
            foreach(var row in prepared.Purchases)
                _acceptedMonths[row.DeviceId][_monthAxis![prepared.Hour]-1]+=row.PurchasedKwh;
        _receiptCount+=prepared.Purchases.Count;
        _lastCommitStamp=prepared.Stamp;
        _nextHour++;
        _pending=null;
    }

    /// <summary>Nested physical commit may already be partially mutated. There is
    /// no generic rollback contract, so the instance becomes permanently unusable.
    /// This is a fail-stop safety boundary, NOT an atomic rollback guarantee.</summary>
    public void FailNestedCommit(PreparedHour prepared)
    {
        if(!ReferenceEquals(_pending,prepared))throw Hold("FOREIGN_FAILURE_TOKEN");
        _terminalFault=true;
        _pending=null;
    }

    public void RequireComplete()
    {
        if(_terminalFault || _pending is not null || _nextHour!=_totalHours||_receiptCount!=(long)_totalHours*_roster.Count)
            throw Hold("INCOMPLETE_ACCEPTED_CALENDAR");
    }
}
