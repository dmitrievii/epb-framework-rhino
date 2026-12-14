namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Source-tagged climate receipt; no statutory admission or automatic selection of a climate source.
/// Preserves exact daily HGT, integer class HGT, hourly DHW counts and heating membership separately.
/// Not connected to the ordinary calculation route in REF6R.</summary>
public static class H5056ClimateTimebaseAuthority
{
    public enum Origin { MeasuredSite, AnnexCSite, AnnexCReferenceCandidate, HistoricalReplay }
    public sealed record Source(Origin Kind, string ClimateId, string DataId, string MethodId);
    public sealed record Cell(int DailyClass, int HourlyClass, bool HeatingDay, int Hours);
    public sealed record HeatingClass(int Celsius, int Days, double ExactHgt, double ClassHgt,
        double? LiteralWeight, double? NormalizedClassWeight, double? ExactGroupedWeight);
    public sealed record Month(Source Evidence, int CalendarDays, int HeatingDays, double ExactHgt,
        double ClassHgt, double? LiteralWeightSum, IReadOnlyList<HeatingClass> HeatingClasses,
        IReadOnlyList<Cell> Cells, IReadOnlyDictionary<int,int> DhwHours, bool StatutoryAdmitted);
    public static Month Calculate(Source source, int year, int month, IReadOnlyList<IReadOnlyList<double>> hourlyDays,
        IReadOnlyList<bool> heatingMembership, double indoorCelsius)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(hourlyDays); ArgumentNullException.ThrowIfNull(heatingMembership);
        if(!Enum.IsDefined(source.Kind)||new[]{source.ClimateId,source.DataId,source.MethodId}.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Climate provenance required.");
        if(source.Kind==Origin.HistoricalReplay) throw new InvalidOperationException("Marginal historical replay is not a chronology source.");
        int n=DateTime.DaysInMonth(year,month);
        if(hourlyDays.Count!=n||heatingMembership.Count!=n||!double.IsFinite(indoorCelsius)) throw new ArgumentException("Complete calendar and explicit daily heating membership required.");
        var counts=new Dictionary<int,int>(); var exact=new Dictionary<int,double>(); var dhw=new Dictionary<int,int>();
        var joint=new Dictionary<(int daily,int hourly,bool heating),int>();
        int Bin(double t) { if(!double.IsFinite(t)||Math.Abs(t)>1000)throw new ArgumentException("Invalid temperature."); return checked((int)Math.Round(t,MidpointRounding.AwayFromZero)); }
        for(int d=0;d<n;d++) {
            var hs=hourlyDays[d]; if(hs.Count!=24)throw new ArgumentException("Every day requires 24 values in standard time.");
            foreach(var t in hs) _=Bin(t);
            double mean=hs.Average(); int k=Bin(mean); bool heating=heatingMembership[d];
            if(heating) {
                if(mean>indoorCelsius||k>indoorCelsius)throw new InvalidOperationException("Signed heating-degree-day semantics unresolved.");
                counts[k]=counts.GetValueOrDefault(k)+1; exact[k]=exact.GetValueOrDefault(k)+indoorCelsius-mean;
            }
            foreach(var t in hs) {int h=Bin(t);dhw[h]=dhw.GetValueOrDefault(h)+1;var key=(k,h,heating);joint[key]=joint.GetValueOrDefault(key)+1;}
        }
        double raw=exact.Values.Sum(), rounded=counts.Sum(k=>(indoorCelsius-k.Key)*k.Value);
        if(Math.Abs(raw-rounded)>0.5*heatingMembership.Count(x=>x)+1e-8)throw new InvalidOperationException("Class quantization bound violated.");
        var classes=counts.OrderBy(x=>x.Key).Select(x=>{double q=(indoorCelsius-x.Key)*x.Value,e=exact[x.Key];return new HeatingClass(x.Key,x.Value,e,q,raw>0?q/raw:null,rounded>0?q/rounded:null,raw>0?e/raw:null);}).ToArray();
        return new(source,n,heatingMembership.Count(x=>x),raw,rounded,raw>0?rounded/raw:null,classes,
            joint.OrderBy(x=>x.Key.daily).ThenBy(x=>x.Key.hourly).ThenBy(x=>x.Key.heating).Select(x=>new Cell(x.Key.daily,x.Key.hourly,x.Key.heating,x.Value)).ToArray(),dhw,false);
    }
}
