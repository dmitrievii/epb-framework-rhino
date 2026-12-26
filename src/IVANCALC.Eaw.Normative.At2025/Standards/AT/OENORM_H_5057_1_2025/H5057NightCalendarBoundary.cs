namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Eq.(5) candidate and independently supplied operating-day boundary.
/// The printed denominator and explanatory note must agree before the automatic
/// candidate is unambiguous. Never clip to available days or inject into a frozen prebalance.
/// A valid calendar alone does not close the building-side night air exchange.
/// </summary>
public static class H5057NightCalendarBoundary
{
    public sealed record Receipt(double AnnualDemand,double EligibleDemand,IReadOnlyList<double>? CandidateDays,string State);
    public static Receipt Resolve(IReadOnlyList<double> q,IReadOnlyList<double> available,IReadOnlyList<double> calendar)
    {
        ValidateCalendar(available,calendar);
        if(q.Count!=12||q.Any(x=>!double.IsFinite(x)||x<0))throw new ArgumentException("REF9T: invalid monthly cooling demand.");
        double annual=q.Sum(),eligible=Enumerable.Range(0,12).Sum(i=>available[i]>0?q[i]:0);
        if(!double.IsFinite(annual)||!double.IsFinite(eligible))throw new ArgumentException("REF9T: nonfinite cooling-demand sum.");
        if(eligible<=0)return new(annual,eligible,null,"NO_ELIGIBLE_COOLING_DEMAND");
        if(Math.Abs(annual-eligible)>1e-10*Math.Max(1,annual))return new(annual,eligible,null,"PRINTED_AND_ELIGIBLE_DENOMINATORS_DIFFER");
        var days=Enumerable.Range(0,12).Select(i=>available[i]>0?55*q[i]/eligible:0).ToArray();
        if(days.Where((x,i)=>x>available[i]+1e-9).Any())return new(annual,eligible,Array.AsReadOnly(days),"EQ5_EXCEEDS_AVAILABLE_DAYS");
        return new(annual,eligible,Array.AsReadOnly(days),"CALENDAR_ADMISSIBLE_REQUIRES_COUPLED_PREBALANCE");
    }
    /// <summary>Source-comparison candidates only. Never promote bounded prose days to strict Resolve().</summary>
    public sealed record ComparisonReceipt(double AnnualDemand,double EligibleDemand,
        IReadOnlyList<double>? PrintedDays,IReadOnlyList<double>? ProseDays,IReadOnlyList<double>? BoundedProseDays,
        bool DenominatorsAgree,bool CapApplied);
    public static ComparisonReceipt Compare(IReadOnlyList<double> q,IReadOnlyList<double> available,IReadOnlyList<double> calendar)
    {
        var strict=Resolve(q,available,calendar);
        var annual=strict.AnnualDemand;var eligible=strict.EligibleDemand;
        if(eligible<=0)return new(annual,eligible,null,null,null,false,false);
        var printed=Enumerable.Range(0,12).Select(i=>available[i]>0?55*q[i]/annual:0).ToArray();
        var prose=Enumerable.Range(0,12).Select(i=>available[i]>0?55*q[i]/eligible:0).ToArray();
        var bounded=prose.Select((x,i)=>Math.Min(x,available[i])).ToArray();
        return new(annual,eligible,Array.AsReadOnly(printed),Array.AsReadOnly(prose),Array.AsReadOnly(bounded),
            Math.Abs(annual-eligible)<=1e-10*Math.Max(1,annual),prose.Where((x,i)=>x>available[i]+1e-9).Any());
    }

    public static void ValidateDeclared(IReadOnlyList<double> declared,IReadOnlyList<double> available,IReadOnlyList<double> calendar)
    {
        ValidateCalendar(available,calendar);
        if(declared.Count!=12||declared.Where((x,i)=>!double.IsFinite(x)||x<0||x>available[i]+1e-9).Any())
            throw new InvalidOperationException("REF9T: declared night operation exceeds available non-heating days or is invalid.");
    }
    /// <summary>Bind the fan's declared night-day calendar to the physical
    /// flow and duty parameters. Missing parameters are not zero operation
    /// when a positive night-day schedule exists. No Eq.5 authority is inferred.</summary>
    public static (double DailyHours,double AirChangesPerHour) ResolveDeclaredOperation(
        IReadOnlyList<double>? declared,IReadOnlyList<double> available,IReadOnlyList<double> calendar,
        double? dailyHours,double? airChanges)
    {
        if(declared is null) return (0,0);
        ValidateDeclared(declared,available,calendar);
        if(!declared.Any(x=>x>0)) return (0,0);
        if(dailyHours is not double h||!double.IsFinite(h)||h<0||h>24||
           airChanges is not double ach||!double.IsFinite(ach)||ach<0)
            throw new InvalidOperationException("REF9T: positive night calendar requires declared finite duration and airflow.");
        return (h,ach);
    }

    private static void ValidateCalendar(IReadOnlyList<double> available,IReadOnlyList<double> calendar)
    {
        if(available.Count!=12||calendar.Count!=12||calendar.Any(x=>!double.IsFinite(x)||x<=0)||available.Where((x,i)=>!double.IsFinite(x)||x<0||x>calendar[i]+1e-9).Any())
            throw new ArgumentException("REF9T: invalid H5057 operating-period calendar.");
    }
}
