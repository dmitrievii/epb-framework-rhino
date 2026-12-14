using IVANCALC.Eaw.Core.Primitives;
namespace IVANCALC.Eaw.Normative.At2025.H5057_1;
/// <summary>H5057-1:2025 §5.2, Eq.36–39,44–49, Annex A. Conditional scalar calculation; no reference target inputs.</summary>
public static class H5057ResidentialAnnualFan
{
    public static double[] AnnexANightDays()=>new double[]{0,0,0,0,0,10,25,20,0,0,0,0};
    public sealed record Result(MonthlyValues<EnergyKWh> Heating,MonthlyValues<EnergyKWh> Cooling,
        IReadOnlyList<H5057MonthlyFanReceipt> Receipts,double OrdinaryFlow);
    public static Result Calculate(double volume,double hygienicAch,double hours,double supplySfp,double extractSfp,
        bool mechanicalNight,double? capacity,H5057ZoneOperatingPeriodResult period)
    {
        if(!period.SourceInputsClosed || period.Months.Count!=12 || !double.IsFinite(volume) || volume<=0 || !double.IsFinite(hygienicAch) || hygienicAch<=0 ||
           !double.IsFinite(hours) || hours<0 || hours>24 || !double.IsFinite(supplySfp) || supplySfp<0 || !double.IsFinite(extractSfp) || extractSfp<0)
            throw new ArgumentException("Unresolved annual fan volume, SFP, daily runtime or H5056 period.");
        // Annex A states 0.4 h^-1, citing B8110-5 (EFH/MFH 0.28/0.38). This receipt uses the printed Annex A value only in that scope. No B8110 ACH change.
        var flow=volume*(mechanicalNight?0.4:hygienicAch);
        var nightFlow=mechanicalNight?volume*1.5:0;
        var maxFlow=Math.Max(flow,nightFlow);
        if(capacity is double cap && (!double.IsFinite(cap) || cap+1e-8<maxFlow)) throw new ArgumentException("Insufficient Eq.38/39 capacity.");
        // Conservative eligibility guard, not a normative equation: ordinary/night operation must be disjoint for this route.
        if(mechanicalNight && hours+8>24) throw new ArgumentException("Ordinary and night operation would exceed 24 h/day.");
        var days=mechanicalNight?AnnexANightDays():new double[12];
        var ps=H5057EquationKernel.Eq36To37FanPowerKilowatts(maxFlow,supplySfp);
        var pe=H5057EquationKernel.Eq36To37FanPowerKilowatts(maxFlow,extractSfp);
        var h=new double[12];var c=new double[12];var receipts=new List<H5057MonthlyFanReceipt>();
        for(int m=0;m<12;m++)
        {
            var p=period.Months[m];
            if(p.UsageDaysHeating is not double uh || p.UsageDaysCooling is not double uc || p.RltCoolingDays is not double dc ||
               new[]{uh,uc,dc,p.CalendarDays}.Any(x=>!double.IsFinite(x)||x<0) || uh+uc>p.CalendarDays+1e-8 || dc>p.CalendarDays)
                throw new ArgumentException("Invalid typed monthly operating period.");
            if(p.HeatingDays is not double hd || p.RltHeatingDays is not double dh || p.CalendarDays<=0 ||
               !double.IsFinite(hd) || !double.IsFinite(dh) || !double.IsFinite(p.UsageDays) || hd<0 || hd>p.CalendarDays || p.UsageDays<0 || p.UsageDays>p.CalendarDays ||
               Math.Abs(dh-hd)>1e-8 || Math.Abs(dc-(p.CalendarDays-hd))>1e-8 || Math.Abs(uh-p.UsageDays*hd/p.CalendarDays)>1e-8 ||
               Math.Abs(uc-p.UsageDays*(p.CalendarDays-hd)/p.CalendarDays)>1e-8)
                throw new ArgumentException("Inconsistent H5057 Eq.1–4 operating period.");
            var hh=hours*uh;var ch=hours*(mechanicalNight?dc:uc);var nh=8*days[m];
            if(days[m]>dc || hh+ch+nh>24*p.CalendarDays+1e-8) throw new ArgumentException("Annex A night calendar incompatible with cooling period; no clipping.");
            h[m]=(ps+pe)*hh;c[m]=(ps+pe)*(ch+nh);
            receipts.Add(new(maxFlow,flow*(hh+ch)+nightFlow*nh,0,ps*(hh+ch+nh),pe*(hh+ch+nh),nh,nightFlow*nh,hh+ch+nh>0?hh/(hh+ch+nh):0,true));
        }
        return new(new MonthlyValues<EnergyKWh>(h),new MonthlyValues<EnergyKWh>(c),receipts,flow);
    }
}
