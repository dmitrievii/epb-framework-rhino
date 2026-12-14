using System.Text.Json;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

// Validator-only: separate independently rebuilt reference calendar, printed energy fraction,
// and historical binary compatibility. No authority claim or core/posting changes.
internal static class Ref6kPeriodPolicy
{
    public static string Mode => Environment.GetEnvironmentVariable("REF6K_MODE") ?? "off";
    static readonly List<object> Receipts = new();
    public static void Validate(string[] args)
    {
        if(Mode=="off") return;
        if(Mode is not ("calendar-printed" or "calendar-binary" or "fan-only")) throw new ArgumentException("REF6K invalid mode");
        if(args.Length!=2) throw new ArgumentException("REF6K requires root and output only");
        var required=new Dictionary<string,string>(StringComparer.Ordinal) {
            ["REF6K_MODE"]=Mode, ["E5D5B3_MODE"]="b7d-cross-pre2025-full-runtime",
            ["E5D5B7E_EXACT_FIXTURE_NAT"]="1", ["E5D5B7H_SHARED_PUMP"]="extension",
            ["E5D5B7I_MODE"]="reference", ["E5D5B8A_MODE"]="b8d",
            ["E5D5B9_MODE"]="b9a-stop-01-ledger", ["E5D5B5_TRACE"]="1"
        };
        if(Mode=="calendar-printed") required["E5D5B10A_PERIOD"]="printed";
        else if(Environment.GetEnvironmentVariable("E5D5B10A_PERIOD") is not null) required["E5D5B10A_PERIOD"]="inherited";
        foreach(var kv in required)
            if(Environment.GetEnvironmentVariable(kv.Key)!=kv.Value) throw new ArgumentException("REF6K required setting: "+kv.Key+"="+kv.Value);
        foreach(System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        {
            var key=(string)e.Key;
            if((key.StartsWith("E5D5",StringComparison.Ordinal)||key.StartsWith("REF5",StringComparison.Ordinal)||key.StartsWith("REF6",StringComparison.Ordinal))&&!required.ContainsKey(key))
                throw new ArgumentException("REF6K competing diagnostic switch: "+key);
        }
    }
    public static double Day(double q, double d)
    {
        if(!double.IsFinite(q)||q<0||!double.IsFinite(d)||d<28||d>31||d!=Math.Truncate(d)) throw new ArgumentException("Invalid independent monthly state");
        return q>1e-12?d:0;
    }
    public static H5056HeatingPeriodResult Select(H5056HeatingPeriodResult p,EawOrchestrationResult run,IUsageProfileService profiles,string id,string stage)
    {
        if(Mode=="off") return p;
        if(!p.ExecutableHeatingPeriodClosed) throw new InvalidOperationException("REF6K period incomplete");
        var r=H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles);
        var zones=r.Zones.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        if(zones.Count!=p.Zones.Count) throw new InvalidOperationException("REF6K zone ownership mismatch");
        var updated=p.Zones.Select(z=>{
            var a=zones[z.ZoneId.Value]; if(a.HeatingDemandKWh.Length!=12||a.CalendarHeatingDays.Length!=12||z.Months.Count!=12) throw new InvalidOperationException("REF6K incomplete calendar");
            var original=z.Months.ToArray();
            var selected=original.Select((m,i)=>{
                var q=a.HeatingDemandKWh[i]; var d=Day(q,m.CalendarDays);
                if(d!=a.CalendarHeatingDays[i]) throw new InvalidOperationException("REF6K calendar reconstruction disagreement");
                if(Mode=="fan-only") return m;
                return m with {HeatingDays=d,UsefulHeatingProxyPositive=d>0,UsefulHeatingDemandForMonthStateKilowattHours=q,
                    UsefulHeatingDemandBranch="REF6K rebuilt reference ventilation calendar candidate",CrossStandardHeatingMonthContradiction=(d>0)!=(m.HeatingFraction>1e-12)};
            }).ToArray();
            Receipts.Add(new {Id=id,Stage=stage,Mode,Zone=z.ZoneId.Value,Climate=r.ClimateBasis,Profile=r.ReferenceProfile,Independent=a,
                OriginalDays=original.Select(m=>m.HeatingDays).ToArray(),OriginalHwb=original.Select(m=>m.UsefulHeatingDemandForMonthStateKilowattHours).ToArray(),
                OriginalLoss=original.Select(m=>m.HeatTransferHeatingKilowattHours).ToArray(),OriginalGains=original.Select(m=>m.BaseHeatGainsHeatingKilowattHours+m.RecoverableDhwLossesKilowattHours).ToArray(),OriginalA=original.Select(m=>m.NumericalParameterHeating).ToArray(),PrintedFraction=original.Select(m=>m.HeatingFraction).ToArray(),AppliedDays=selected.Select(m=>m.HeatingDays).ToArray(),StatutoryAdmission=false});
            return Mode=="fan-only"?z:z with {Months=selected,MappingState="REF6K_CALENDAR_CANDIDATE_ONLY",SourceNote="Independent reference ventilation state; Eq59 owner not admitted; printed fraction unchanged before historical overlay"};
        }).ToArray();
        return Mode=="fan-only"?p:p with {Zones=updated};
    }
    public static double[] FanDays(double[] inherited,EawOrchestrationResult run,IUsageProfileService profiles,string id)
    {
        if(Mode!="fan-only")return inherited;
        var a=H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles).Zones.Single();
        var selected=a.CalendarHeatingDays;
        if(inherited.Length!=12||selected.Length!=12)throw new InvalidOperationException("REF6K fan calendar incomplete");
        Receipts.Add(new {Id=id,Stage="fan",Mode,Zone=a.ZoneId,Independent=a,OriginalDays=inherited,AppliedDays=selected,StatutoryAdmission=false});
        return selected;
    }
    public static void Write(string dir,JsonSerializerOptions opts)
    {if(Mode!="off") File.WriteAllText(Path.Combine(dir,"ref6k-calendar-receipts.json"),JsonSerializer.Serialize(Receipts,opts)+Environment.NewLine);}
    public static void RunTests()
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS,"+name);n++;}
        void Reject(Action a,string name){try{a();}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
        foreach(int d in new[]{28,29,30,31}) {Check(Day(0,d)==0,"inactive "+d);Check(Day(1,d)==d,"active "+d);}
        Check(Day(1e-12,31)==0,"solver threshold");Check(Day(2e-12,31)==31,"positive above threshold");
        Reject(()=>Day(-1,31),"negative Q");Reject(()=>Day(double.NaN,31),"NaN Q");Reject(()=>Day(double.PositiveInfinity,31),"infinite Q");Reject(()=>Day(1,32),"excess days");Reject(()=>Day(1,29.5),"noncalendar days");
        Console.WriteLine($"PASS,{n} REF6K checks");
    }
}
