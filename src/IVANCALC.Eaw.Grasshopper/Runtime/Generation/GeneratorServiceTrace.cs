using System.Globalization;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Non-posting projection of accepted conversion receipts, reconciled against
/// the existing purchased-carrier posting. Service means conversion destination, not final
/// zone delivery. Missing historical decompositions remain explicitly unallocated.</summary>
public static class GeneratorServiceTrace
{
    public sealed record Row(long Hour,bool Initialization,int Substep,string GeneratorId,string Carrier,
        double HeatingKwh,double CoolingKwh,double DhwKwh,double IntermediateKwh,double SharedAuxiliaryKwh,double UnresolvedKwh,double TotalKwh,bool HasDecomposition);
    public sealed record MonthlyRow(string SourceMonth,string GeneratorId,string Carrier,
        double HeatingKwh,double CoolingKwh,double DhwKwh,double IntermediateKwh,double SharedAuxiliaryKwh,double UnresolvedKwh,double TotalKwh,int UnresolvedReceipts);
    private static void Need(bool b,string text){if(!b)throw new InvalidOperationException("REF3E-HOLD: "+text);}
    private static bool Equal(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-10*Math.Max(Math.Abs(a),Math.Abs(b));
    public static IEnumerable<Row> Hour(H5.Trial trial,EnergyLedger.Hour ledger)
    {
        Need(trial.Previous.NextHour==ledger.HourIndex&&trial.Next.NextHour==ledger.HourIndex+1&&trial.Previous.Fingerprint==ledger.Fingerprint&&trial.Next.Fingerprint==ledger.Fingerprint,"Foreign generation hour");
        var purchased=ledger.Postings.Where(p=>p.Type==EnergyLedger.Kind.Carrier&&p.To.StartsWith("generator/",StringComparison.Ordinal)).ToArray();
        var postings=new Dictionary<(int,string),EnergyLedger.Posting>();
        foreach(var p in purchased)Need(p.Substep>=0&&p.Substep<trial.Steps.Count&&p.From.StartsWith("carrier/",StringComparison.Ordinal)&&p.From.Length>8&&double.IsFinite(p.SignedKwh)&&p.SignedKwh>=0&&postings.TryAdd((p.Substep,p.To),p),"Invalid/duplicate generator carrier posting");
        var rows=new List<Row>();
        for(int i=0;i<trial.Steps.Count;i++)
        {
            var step=trial.Steps[i];Need((step.Sequential is null)!=(step.Simultaneous is null),"Ambiguous generation receipt");
            var gen=step.Sequential?.Generation??step.Simultaneous!.Generation;
            foreach(var u in gen.Plants.SelectMany(p=>p.Generation.Units).OrderBy(u=>u.Id,StringComparer.Ordinal))
            {
                Need(postings.Remove((i,"generator/"+u.Id),out var p),"Missing or duplicated generator conversion receipt: "+u.Id);
                Need(Equal(u.CarrierInputKwh,p!.SignedKwh)&&u.CarrierInputKwh>=0,"Generator carrier conversion/posting mismatch: "+u.Id);
                var s=u.ServiceCarrier;s?.Validate(u.CarrierInputKwh);
                rows.Add(new(ledger.HourIndex,ledger.Initialization,i,u.Id,p.From[8..],s?.HeatingKwh??0,s?.CoolingKwh??0,s?.DhwKwh??0,s?.IntermediateKwh??0,s?.SharedAuxiliaryKwh??0,s is null?u.CarrierInputKwh:0,u.CarrierInputKwh,s.HasValue));
            }
        }
        Need(postings.Count==0,"Unmatched generator carrier posting");
        return rows;
    }
    public static IEnumerable<Row> All(CoupledHourlySolver.Result result)
    {
        Need(result.Hours.Count==result.Ledger.Count,"Accepted trial/ledger coverage");
        for(int i=0;i<result.Ledger.Count;i++)foreach(var row in Hour(result.Hours[i],result.Ledger[i]))yield return row;
    }
    public static IReadOnlyList<MonthlyRow> Monthly(IEnumerable<Row> source,IReadOnlyList<PhysicalExport.Clock> calendar)
    {
        var sums=new Dictionary<(string Month,string GeneratorId,string Carrier),(double H,double C,double D,double I,double A,double U,double Total,int Missing)>();
        foreach(var r in source)
        {
            Need(r.Hour>=0&&r.Hour<calendar.Count&&calendar[(int)r.Hour].Hour==r.Hour&&calendar[(int)r.Hour].Initialization==r.Initialization,"Service trace calendar mismatch");
            Need(new[]{r.HeatingKwh,r.CoolingKwh,r.DhwKwh,r.IntermediateKwh,r.SharedAuxiliaryKwh,r.UnresolvedKwh,r.TotalKwh}.All(v=>double.IsFinite(v)&&v>=0)&&Equal(r.HeatingKwh+r.CoolingKwh+r.DhwKwh+r.IntermediateKwh+r.SharedAuxiliaryKwh+r.UnresolvedKwh,r.TotalKwh),"Invalid service trace conservation");
            if(r.Initialization)continue;
            var key=(calendar[(int)r.Hour].IntervalStart.ToString("yyyy-MM",CultureInfo.InvariantCulture),r.GeneratorId,r.Carrier);
            var s=sums.GetValueOrDefault(key);sums[key]=(s.H+r.HeatingKwh,s.C+r.CoolingKwh,s.D+r.DhwKwh,s.I+r.IntermediateKwh,s.A+r.SharedAuxiliaryKwh,s.U+r.UnresolvedKwh,s.Total+r.TotalKwh,s.Missing+(r.HasDecomposition?0:1));
        }
        return sums.OrderBy(k=>k.Key.Month,StringComparer.Ordinal).ThenBy(k=>k.Key.GeneratorId,StringComparer.Ordinal).ThenBy(k=>k.Key.Carrier,StringComparer.Ordinal).Select(k=>new MonthlyRow(k.Key.Month,k.Key.GeneratorId,k.Key.Carrier,k.Value.H,k.Value.C,k.Value.D,k.Value.I,k.Value.A,k.Value.U,k.Value.Total,k.Value.Missing)).ToArray();
    }
}
