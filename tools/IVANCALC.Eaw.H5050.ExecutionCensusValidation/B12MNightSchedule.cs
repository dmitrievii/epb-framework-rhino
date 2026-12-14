/// <summary>Validation-only H5057-1 §5.2 Eq.(5) candidate. No target values and no clipping.
/// The denominator follows the explanatory note: cooling demand in eligible cooling months.
/// A zero denominator or a calendar contradiction is explicitly not injectable.</summary>
internal static class B12MNightSchedule
{
    internal sealed record Receipt(double[] CoolingDemand, double[] CoolingDays, double EligibleCoolingDemand,
        double[]? NightDays, bool CalendarAdmissible, string State);
    internal static Receipt Resolve(IReadOnlyList<double> q, IReadOnlyList<double> d)
    {
        double[] calendar={31,28,31,30,31,30,31,31,30,31,30,31};
        if(q.Count!=12||d.Count!=12||q.Any(x=>!double.IsFinite(x)||x<0)||d.Where((x,m)=>!double.IsFinite(x)||x<0||x>calendar[m]+1e-9).Any())
            throw new ArgumentException("Eq5 requires finite nonnegative 12-month demand and valid cooling-period days.");
        var eligible=Enumerable.Range(0,12).Sum(m=>d[m]>0?q[m]:0);
        if(eligible<=0) return new(q.ToArray(),d.ToArray(),eligible,null,false,"UNDEFINED_ZERO_COOLING_DENOMINATOR");
        var days=Enumerable.Range(0,12).Select(m=>d[m]>0?55*q[m]/eligible:0).ToArray();
        var ok=days.Where((x,m)=>x>d[m]+1e-9).Any()==false;
        return new(q.ToArray(),d.ToArray(),eligible,days,ok,ok?"CONDITIONAL_EQ5_CALENDAR_VALID":"HOLD_EQ5_EXCEEDS_COOLING_DAYS");
    }
}
