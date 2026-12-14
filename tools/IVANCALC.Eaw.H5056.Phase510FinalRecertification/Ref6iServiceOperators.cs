using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

// REF6I: validation-runner-only consolidation. No statutory or posting admission.
internal static class Ref6iServiceOperators
{
    private static bool candidate;
    private static readonly IReadOnlyDictionary<string,string> CandidateSettings = new Dictionary<string,string>(StringComparer.Ordinal) {
        ["E5D5B3_MODE"]="b7d-cross-pre2025-full-runtime",
        ["E5D5B7E_EXACT_FIXTURE_NAT"]="1",
        ["E5D5B7H_SHARED_PUMP"]="extension",
        ["E5D5B7I_MODE"]="reference",
        ["E5D5B8A_MODE"]="b8d",
        ["E5D5B9_MODE"]="b9a-stop-01-ledger",
        ["E5D5B12D_MODE"]="consolidated",
        ["E5D5B5_TRACE"]="1"
    };
    public static void Initialize(string[] args)
    {
        candidate=args.Contains("--ref6i-canonical-candidate",StringComparer.Ordinal);
        if(!candidate) return;
        // Never allow an apparently canonical invocation to silently inherit a competing historical mode.
        foreach(System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        {
            var key=(string)e.Key;
            if(key.StartsWith("E5D5",StringComparison.Ordinal) || key.StartsWith("REF5",StringComparison.Ordinal) || key.StartsWith("REF6",StringComparison.Ordinal))
                throw new InvalidOperationException("REF6I candidate cannot combine with legacy validation environment: "+key);
        }
        if(args.Skip(2).Any(x=>x!="--ref6i-canonical-candidate"))
            throw new InvalidOperationException("REF6I candidate is isolated from other runner options.");
    }
    public static string? Setting(string key) => candidate && CandidateSettings.TryGetValue(key,out var value) ? value : Environment.GetEnvironmentVariable(key);

    // Eq59 days and Eq60-63 fraction are distinct. This is the historical full-active-month counterfactual only.
    public static H5056HeatingPeriodMonthResult[] FullActiveMonthDiagnostic(IReadOnlyList<H5056HeatingPeriodMonthResult> months,string branch)
    {
        return H5056ActualReferenceMethod.FullActiveMonth(months,branch);
    }
    internal sealed record FanResult(H5057OperatingPeriodMonthResult[] Months,MonthlyValues<EnergyKWh> Energy,double SupplyPower,double ExtractPower);
    public static FanResult CalculateHeatingFan(double flow,double supply,double extract,double dailyHours,IReadOnlyList<double> days,IReadOnlyList<double> usageDays,IReadOnlyList<double> heatingDays)
    {
        if(!double.IsFinite(flow)||flow<0||!double.IsFinite(supply)||supply<0||!double.IsFinite(extract)||extract<0||!double.IsFinite(dailyHours)||dailyHours<0||dailyHours>24||days.Count!=12||usageDays.Count!=12||heatingDays.Count!=12)
            throw new ArgumentException("Invalid fan operating inputs.");
        for(int i=0;i<12;i++) if(!double.IsFinite(days[i])||days[i]<=0||!double.IsFinite(usageDays[i])||usageDays[i]<0||usageDays[i]>days[i]||!double.IsFinite(heatingDays[i])||heatingDays[i]<0||heatingDays[i]>days[i]) throw new ArgumentException("Invalid fan monthly timebase.");
        var powerS=H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,supply);
        var powerE=H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,extract);
        var pm=days.Select((d,i)=>new H5057OperatingPeriodMonthResult(d,usageDays[i],heatingDays[i],heatingDays[i],d-heatingDays[i],H5057EquationKernel.Eq3UsageDaysHeating(usageDays[i],heatingDays[i],d),H5057EquationKernel.Eq4UsageDaysCooling(usageDays[i],heatingDays[i],d))).ToArray();
        var energy=new MonthlyValues<EnergyKWh>(pm.Select(x=>H5056NormativeEquationKernel.Eq244AirHeatingDistributionAuxiliary((powerS+powerE)*dailyHours*x.UsageDaysHeating!.Value)));
        return new(pm,energy,powerS,powerE);
    }
    public static void RunContractTests()
    {
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS,"+name);n++;}
        void Reject(Action a,string name){try{a();}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
        double[] days={31,28,31,30,31,30,31,31,30,31,30,31};
        double[] h={31,28,15,0,0,0,0,0,10,31,30,31};
        var result=CalculateHeatingFan(400,0.5,0.3,24,days,days,h);
        for(int i=0;i<12;i++){
            Check(Math.Abs(result.Energy[i]-(result.SupplyPower+result.ExtractPower)*24*h[i])<1e-10,"fan calendar "+(i+1));
            Check(result.Months[i].RltHeatingDays+result.Months[i].RltCoolingDays==days[i],"calendar partition "+(i+1));
        }
        Check(CalculateHeatingFan(0,0.5,0.3,24,days,days,h).Energy.AnnualSum==0,"zero airflow");
        Check(CalculateHeatingFan(400,0.5,0.3,0,days,days,h).Energy.AnnualSum==0,"zero schedule");
        Reject(()=>CalculateHeatingFan(400,0.5,0.3,25,days,days,h),"reject hours");
        Reject(()=>CalculateHeatingFan(-1,0.5,0.3,24,days,days,h),"reject flow");
        Reject(()=>CalculateHeatingFan(400,0.5,0.3,24,days,days,new double[11]),"reject incomplete");
        Reject(()=>CalculateHeatingFan(400,0.5,0.3,24,days,days,days.Select(x=>x+1).ToArray()),"reject excess calendar");
        Reject(()=>FullActiveMonthDiagnostic(Array.Empty<H5056HeatingPeriodMonthResult>(),"test"),"reject incomplete period");
        Console.WriteLine($"PASS,{n} REF6I contract checks");
    }
}
