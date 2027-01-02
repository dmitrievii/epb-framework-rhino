using IVANCALC.Eaw.Core.TechnicalSystems;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

// A sufficient scheduling witness, not a normative interpretation of §9.3.
// Heating keeps its daily-class source temperature; DHW keeps its hourly-class source temperature.
// Uniform heating occupancy within each daily class, then uniform DHW occupancy within remaining hourly-class time.
public static class H5056JointTimebaseDiagnostic
{
    public sealed record Cell(int DailyClass, int HourlyClass, double CalendarHours, double HeatingHours, double DhwHours);
    public sealed record Result(IReadOnlyList<Cell> Cells, double MinimumRatingForUniformPolicy, double MaximumCellOccupancy);
    public sealed record ServiceRuntime(string Id,bool Heating,IReadOnlyDictionary<int,double> RuntimeAtOneKw);
    public sealed record ServiceCell(string Id,bool Heating,int DailyClass,int HourlyClass,double CalendarHours,double FullPowerHours);
    public sealed record ServiceResult(Result SharedCalendar,IReadOnlyList<ServiceCell> Services);

    /// <summary>One compressor calendar for any number of sink circuits.
    /// Sum equivalent runtime (not heat or temperatures) before applying the
    /// existing joint daily/hourly allocator. Split the allocated durations
    /// by the circuit's contribution to its class. Uniform class time-sharing
    /// is an engineering scheduling witness, not a normative dispatch rule.</summary>
    public static ServiceResult AllocateServices(IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,
        IReadOnlyList<ServiceRuntime> services,double nominalKw)
    {
        if(services.Count==0||services.Any(s=>string.IsNullOrWhiteSpace(s.Id))||
            services.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=services.Count||
            services.SelectMany(s=>s.RuntimeAtOneKw.Values).Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("Invalid circuit runtime roster.");
        Dictionary<int,double> Sum(bool heating)=>services.Where(s=>s.Heating==heating)
            .SelectMany(s=>s.RuntimeAtOneKw).GroupBy(x=>x.Key).ToDictionary(x=>x.Key,x=>x.Sum(v=>v.Value));
        var hr=Sum(true);var wr=Sum(false);
        var shared=Allocate(calendar,hr,wr,nominalKw);
        var rows=new List<ServiceCell>();
        foreach(var c in shared.Cells)
        foreach(var s in services)
        {
            var key=s.Heating?c.DailyClass:c.HourlyClass;
            var total=(s.Heating?hr:wr).GetValueOrDefault(key);
            var own=s.RuntimeAtOneKw.GetValueOrDefault(key);
            var hours=total==0?0:(s.Heating?c.HeatingHours:c.DhwHours)*own/total;
            rows.Add(new(s.Id,s.Heating,c.DailyClass,c.HourlyClass,c.CalendarHours,hours));
        }
        foreach(var c in shared.Cells)
            EawGeneratorDispatch.RequireCalendar(c.CalendarHours,1e-8,rows.Where(r=>r.DailyClass==c.DailyClass&&r.HourlyClass==c.HourlyClass).Sum(r=>r.FullPowerHours));
        foreach(var s in services)
        foreach(var entry in s.RuntimeAtOneKw)
            EawGeneratorDispatch.RequireBalance(entry.Value/nominalKw,0,1e-8,new[]{rows.Where(r=>r.Id==s.Id&&
                (s.Heating?r.DailyClass:r.HourlyClass)==entry.Key).Sum(r=>r.FullPowerHours)});
        return new(shared,rows.AsReadOnly());
    }

    internal static double MinimumRating(IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,
        IReadOnlyDictionary<int,double> heatingRuntimeAtOneKw,IReadOnlyDictionary<int,double> dhwRuntimeAtOneKw)
    {
        if(calendar.Count==0||calendar.Values.Any(x=>x<=0)||
            heatingRuntimeAtOneKw.Values.Concat(dhwRuntimeAtOneKw.Values).Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("Invalid joint timebase input.");
        var rows=calendar.GroupBy(x=>x.Key.Daily).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        var cols=calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        if(heatingRuntimeAtOneKw.Any(x=>x.Value>0&&!rows.ContainsKey(x.Key))||dhwRuntimeAtOneKw.Any(x=>x.Value>0&&!cols.ContainsKey(x.Key)))
            throw new InvalidOperationException("Service runtime without calendar membership.");
        var occupancy=rows.ToDictionary(x=>x.Key,x=>heatingRuntimeAtOneKw.GetValueOrDefault(x.Key)/x.Value);
        var columnHeating=calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value*occupancy[x.Key.Daily]));
        return Math.Max(occupancy.Values.Max(),cols.Max(x=>(columnHeating[x.Key]+dhwRuntimeAtOneKw.GetValueOrDefault(x.Key))/x.Value));
    }

    public static Result Allocate(IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,
        IReadOnlyDictionary<int,double> heatingRuntimeAtOneKw,
        IReadOnlyDictionary<int,double> dhwRuntimeAtOneKw, double nominalKw)
    {
        if (!double.IsFinite(nominalKw) || nominalKw<=0 || calendar.Count==0 || calendar.Values.Any(x=>x<=0) ||
            heatingRuntimeAtOneKw.Values.Concat(dhwRuntimeAtOneKw.Values).Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("Invalid joint timebase input.");
        var rows=calendar.GroupBy(x=>x.Key.Daily).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        var cols=calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>(double)g.Sum(x=>x.Value));
        if(heatingRuntimeAtOneKw.Any(x=>x.Value>0&&!rows.ContainsKey(x.Key))||dhwRuntimeAtOneKw.Any(x=>x.Value>0&&!cols.ContainsKey(x.Key)))
            throw new InvalidOperationException("Service runtime without calendar membership.");
        var heatingOccupancy=rows.ToDictionary(x=>x.Key,x=>heatingRuntimeAtOneKw.GetValueOrDefault(x.Key)/x.Value);
        var columnHeating=calendar.GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value*heatingOccupancy[x.Key.Daily]));
        var minimum=MinimumRating(calendar,heatingRuntimeAtOneKw,dhwRuntimeAtOneKw);
        if(nominalKw<=minimum+1e-10) throw new InvalidOperationException("Uniform joint timebase capacity exceeded or no strict margin; no runtime discarded.");
        var cells=new List<Cell>();
        foreach(var (key,count) in calendar.OrderBy(x=>x.Key.Daily).ThenBy(x=>x.Key.Hourly))
        {
            var h=count*heatingOccupancy[key.Daily]/nominalKw;
            var available=cols[key.Hourly]-columnHeating[key.Hourly]/nominalKw;
            var w=(count-h)*dhwRuntimeAtOneKw.GetValueOrDefault(key.Hourly)/nominalKw/available;
            EawGeneratorDispatch.RequireCalendar(count,1e-10,h,w);
            cells.Add(new(key.Daily,key.Hourly,count,h,w));
        }
        return new(cells,minimum,cells.Max(x=>(x.HeatingHours+x.DhwHours)/x.CalendarHours));
    }
}
