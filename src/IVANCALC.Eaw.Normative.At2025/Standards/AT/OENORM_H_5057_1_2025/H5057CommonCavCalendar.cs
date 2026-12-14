namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>One declared synchronized operating calendar for a single or shared CAV owner.
/// Intervals use hours from the beginning of each normative month, on a common axis.
/// The monthly normative profile supplies duration but not timing. No timing is inferred.</summary>
public sealed record H5057CavOperatingInterval(double StartHour,double EndHour);
public sealed record H5057CavBranchCalendar(string ZoneId,IReadOnlyList<IReadOnlyList<H5057CavOperatingInterval>> Months);
public sealed record H5057CommonCavCalendar(string SourceId,IReadOnlyList<H5057CavBranchCalendar> Branches)
{
    public double ResolveMonth(int month,double calendarDays,IReadOnlyDictionary<string,double> expectedHours)
    {
        void Need(bool b,string message){if(!b)throw new ArgumentException("HF2A-HF3 CAV calendar: "+message);}
        Need(!string.IsNullOrWhiteSpace(SourceId)&&Branches is {Count:>=1}&&Branches.All(b=>b is not null&&!string.IsNullOrWhiteSpace(b.ZoneId)&&b.Months is {Count:12}),"missing common source, exact branch calendar or provenance");
        Need(month is >=0 and <12&&double.IsFinite(calendarDays)&&calendarDays>0&&calendarDays<=31,"invalid month axis");
        Need(Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()==Branches.Count&&Branches.Select(b=>b.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(expectedHours.Keys),"calendar roster differs from owner roster");
        var intervals=new List<H5057CavOperatingInterval>();
        foreach(var b in Branches)
        {
            var slots=b.Months[month];
            Need(slots is not null&&slots.All(x=>x is not null&&double.IsFinite(x.StartHour)&&double.IsFinite(x.EndHour)&&x.StartHour>=0&&x.EndHour>x.StartHour&&x.EndHour<=24*calendarDays),"invalid interval for "+b.ZoneId);
            var sorted=slots!.OrderBy(x=>x.StartHour).ToArray();
            for(int i=1;i<sorted.Length;i++) Need(sorted[i].StartHour>=sorted[i-1].EndHour,"overlapping intervals within "+b.ZoneId);
            var sum=sorted.Sum(x=>x.EndHour-x.StartHour);var expected=expectedHours[b.ZoneId];
            Need(double.IsFinite(expected)&&expected>=0&&Math.Abs(sum-expected)<=1e-8+1e-10*expected,"branch hours differ from typed H5056/H5057 duration: "+b.ZoneId);
            intervals.AddRange(sorted);
        }
        double total=0,start=0,end=0;bool first=true;
        foreach(var x in intervals.OrderBy(x=>x.StartHour).ThenBy(x=>x.EndHour))
        {
            if(first||x.StartHour>end){if(!first)total+=end-start;start=x.StartHour;end=x.EndHour;first=false;}
            else end=Math.Max(end,x.EndHour);
        }
        if(!first)total+=end-start;
        return total;
    }
    public void ValidateStructure(IEnumerable<string> zoneIds)
    {
        var ids=zoneIds.ToArray();
        if(Branches is not {Count:>=1}||Branches.Any(b=>b is null||b.Months is not {Count:12}||b.Months.Any(m=>m is null||m.Any(x=>x is null))))
            throw new ArgumentException("HF2A-HF3 CAV calendar: missing monthly intervals");
        if(ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()!=Branches.Count||!Branches.Select(b=>b.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(ids))
            throw new ArgumentException("HF2A-HF3 CAV calendar: wrong zone roster");
        var days=new[]{31,28,31,30,31,30,31,31,30,31,30,31};
        for(int m=0;m<12;m++)ResolveMonth(m,days[m],Branches.ToDictionary(b=>b.ZoneId,b=>b.Months[m].Sum(x=>x.EndHour-x.StartHour),StringComparer.Ordinal));
    }
    public bool SameSource(H5057CommonCavCalendar? other)
    {
        if(other is null||SourceId!=other.SourceId||Branches is null||other.Branches is null||Branches.Count!=other.Branches.Count)return false;
        if(Branches.Any(b=>b is null)||other.Branches.Any(b=>b is null))return false;
        return System.Text.Json.JsonSerializer.Serialize(Branches.OrderBy(x=>x.ZoneId,StringComparer.Ordinal))==System.Text.Json.JsonSerializer.Serialize(other.Branches.OrderBy(x=>x.ZoneId,StringComparer.Ordinal));
    }
}
