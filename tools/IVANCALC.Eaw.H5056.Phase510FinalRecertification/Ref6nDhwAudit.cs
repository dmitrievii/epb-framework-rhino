using IVANCALC.Eaw.Normative.At2025.H5056_1;
internal static class Ref6nDhwAudit
{
    public static string? Mode => Environment.GetEnvironmentVariable("REF6N_NWG_INSULATION");
    public static void Validate(string[] args)
    {
        if(Mode is null) return;
        if(Mode is not ("modern/modern" or "modern/historical" or "historical/modern" or "historical/historical") || args.Length!=2)
            throw new ArgumentException("REF6N requires explicit mains/riser rows and isolated two-argument runner");
        foreach(System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        {
            var k=(string)e.Key;
            if(k!="REF6N_NWG_INSULATION" && k!="E5D5B5_TRACE" && (k.StartsWith("E5D5",StringComparison.Ordinal)||k.StartsWith("REF5",StringComparison.Ordinal)||k.StartsWith("REF6",StringComparison.Ordinal)))
                throw new ArgumentException("REF6N competing diagnostic: "+k);
        }
    }
    public static H5056DhwLossInput Apply(H5056DhwLossInput row)
    {
        if(Mode is null || row.DistributionInsulation!=H5056PipeInsulationRatio.ThreeThirds || row.RiserInsulation!=H5056PipeInsulationRatio.ThreeThirds)
            throw new InvalidOperationException("REF6N explicit 3/3 scope only");
        var a=Mode.Split('/');
        H5056PipeInsulationRatio R(string v)=>v=="modern"?H5056PipeInsulationRatio.ThreeThirds:H5056PipeInsulationRatio.EqualDiameterPre2025;
        return row with {DistributionInsulation=R(a[0]),RiserInsulation=R(a[1]),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF6N Table 10 explicit sensitivity: "+Mode};
    }
    public static void RunTests()
    {
        int checks=0;
        void Equal(double a,double b) { if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)))) throw new InvalidOperationException($"REF6N mismatch {a:R}/{b:R}"); checks++; }
        var days=new double[]{31,28,31,30,31,30,31,31,30,31,30,31};
        var outdoor=new double[]{-5,-3,3,7,12,16,20,19,14,8,2,-3};
        var zeros=new double[12]; var heat=Enumerable.Repeat(50d,12).ToArray(); var water=Enumerable.Repeat(40d,12).ToArray(); var theta=Enumerable.Repeat(55d,12).ToArray();
        var preset=H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe;
        var row=H5056DhwLossCatalog.Resolve(preset);
        var baseline=H5056DhwLossCalculator.Calculate(preset,row,3000,2400,days,24,outdoor,20);
        var power=H5056CombinedHeatExchangerPowerResolver.ResolveSourceExactDhwPower(row.SystemUnitCount,2400,50);
        foreach(var result in new[]{baseline,H5056DhwLossCalculator.ApplyTwoPipeRuntimeWeighting(baseline,row,heat,water,theta,days,24,outdoor,20,50,power,zeros,zeros)})
        for(int i=0;i<12;i++) {
            var m=result.PipeLedger![i]; Equal(m.ConditionedKWh,result.ConditionedDistributionLosses[i]); Equal(m.UnconditionedKWh,result.UnconditionedDistributionLosses[i]);
            Equal(m.ConditionedKWh+m.UnconditionedKWh+result.BranchTemperatureChangeLosses[i],result.DistributionLosses[i]);
            Equal(m.ConditionedKWh+result.BranchTemperatureChangeLosses[i]+result.EmissionLosses[i]+result.ConditionedStorageLosses[i],result.RecoverableLosses[i]);
            foreach(var seg in m.Segments) {Equal(seg.FullTimeKWh,seg.LengthPerSystemMetres*seg.LinearHeatEmissionWPerMK*seg.EquivalentLengthFactor*seg.TemperatureDifferenceK*m.EffectiveMultiplicity*m.UsageHours/1000); Equal(seg.PostedKWh,seg.FullTimeKWh*m.RuntimeFraction);}
            var scaled=m.Scale(36);Equal(scaled.ConditionedKWh,36*m.ConditionedKWh);Equal(scaled.UnconditionedKWh,36*m.UnconditionedKWh);
            if(result.TwoPipe is {} two) {Equal(m.RuntimeFraction,two.RuntimeFractions[i]);Equal(m.Segments.Where(s=>s.Location==H5056PipeLocation.Conditioned).Sum(s=>s.FullTimeKWh),two.FullTimeConditionedSharedLosses[i]);Equal(m.Segments.Where(s=>s.Location==H5056PipeLocation.Unconditioned).Sum(s=>s.FullTimeKWh),two.FullTimeUnconditionedSharedLosses[i]);}
        }
        Console.WriteLine($"REF6N pipe ledger synthetic contracts {checks}/{checks}");
    }
}
