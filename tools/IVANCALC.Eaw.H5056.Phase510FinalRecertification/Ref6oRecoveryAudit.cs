internal static class Ref6oRecoveryAudit
{
    public static string? Mode => Environment.GetEnvironmentVariable("REF6O_RECOVERY");
    public static bool Active(double loss,double baseGains,double recovery)
    {
        if(!double.IsFinite(loss)||!double.IsFinite(baseGains)||!double.IsFinite(recovery)||recovery<0) throw new ArgumentException("REF6O invalid thermal state");
        return loss>0 && (baseGains+recovery)/loss<=2;
    }
    public static void Validate(string[] args)
    {
        if(Mode is null) return;
        if(Mode is not ("frozen" or "recompute") || args.Length!=2 || Environment.GetEnvironmentVariable("E5D5B12F_MODE")!="ref5s-shared" || Environment.GetEnvironmentVariable("REF5T_STAGE")!="calendar" || Environment.GetEnvironmentVariable("REF5S_FIXTURE_NAT")!="1") throw new ArgumentException("REF6O requires isolated REF5T calendar and fixture NAT");
        foreach(System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        {
            var k=(string)e.Key;
            if(k is not ("REF6O_RECOVERY" or "E5D5B12F_MODE" or "REF5T_STAGE" or "REF5S_FIXTURE_NAT") && (k.StartsWith("E5D5",StringComparison.Ordinal)||k.StartsWith("REF5",StringComparison.Ordinal)||k.StartsWith("REF6",StringComparison.Ordinal))) throw new ArgumentException("REF6O competing diagnostic: "+k);
        }
    }
    public static void RunTests()
    {
        int checks=0;
        void Check(bool ok){if(!ok)throw new InvalidOperationException("REF6O calendar contract");checks++;}
        Check(Active(100,190,10));Check(!Active(100,190,10.001));Check(!Active(0,0,0));Check(!Active(-1,0,0));Check(Active(100,0,0));
        foreach(var x in new[]{double.NaN,double.PositiveInfinity,-1d}) {try {Active(100,100,x);throw new InvalidOperationException("REF6O invalid admitted");}catch(ArgumentException){checks++;}}
        Console.WriteLine($"REF6O threshold contracts {checks}/{checks}");
    }
}
