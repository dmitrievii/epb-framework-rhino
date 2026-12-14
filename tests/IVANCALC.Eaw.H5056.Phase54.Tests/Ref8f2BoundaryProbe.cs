using IVANCALC.Eaw.Normative.At2025.H5056_1;

internal static class Ref8f2BoundaryProbe
{
    internal static void Run()
    {
        int checks=0;
        void Check(bool ok,string label) { if(!ok) throw new InvalidOperationException("REF8F2: "+label); checks++; }
        var row=H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
        var noStorage=H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy;
        var stored=H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16;
        var diagnostic=H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwServiceTemperatureDiagnostic;
        double[] M(double v)=>Enumerable.Repeat(v,12).ToArray();
        H5056HeatingGenerationCalculation Calc(H5056HeatingGenerationInput r, bool useDiagnostic=false)
            =>H5056HeatingGenerationCalculator.Calculate(r,M(1000),M(200),M(800),M(30),M(30),24,M(50),M(5),153.6,26.25,20,55,M(26.49076278945234),1.11,
                resolvedDhwStorageVolumePerSystemLitres:r.HasDhwStorage?200:0,diagnosticLocalInstantaneousBoiler:useDiagnostic,singleFamilyHouse:true);
        foreach(bool storage in new[]{false,true})
        foreach(var basis in new[]{H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,stored,noStorage,diagnostic,(H5056CombinedBoilerDhwTemperatureBasis)999})
        foreach(bool allow in new[]{false,true})
        {
            var r=row with {HasDhwStorage=storage,CombinedBoilerDhwTemperatureBasis=basis};
            bool expected=storage?basis==stored:basis==noStorage || (allow&&basis==diagnostic);
            bool ok;
            try{r.ValidateCombinedBoilerTemperatureBoundary(allow);ok=true;}catch(InvalidOperationException e) when(e.Message.StartsWith("EAW-H5056-GEN-114-TOPOLOGY")){ok=false;}
            Check(ok==expected,$"storage={storage} basis={basis} diagnostic={allow}");
            Check(r.Eq114PrintedStorageTemperatureIsDefined==(storage&&basis==stored),"printed storage temperature authority");
        }
        Check(!Calc(row).SourceClosed,"Eq48 analogy cannot close source");
        Check(Calc(row with{HasDhwStorage=true,CombinedBoilerDhwTemperatureBasis=stored}).SourceClosed,"storage case remains source closed at generation boundary");
        Check(!Calc(row,true).SourceClosed,"service temperature comparison cannot close source");
        foreach(var invalid in new[]{row with{CombinedBoilerDhwTemperatureBasis=stored},row with{CombinedBoilerDhwTemperatureBasis=diagnostic},row with{CombinedBoilerDhwTemperatureBasis=H5056CombinedBoilerDhwTemperatureBasis.NotApplicable},row with{HasDhwStorage=true}})
        {
            bool rejected=false;try{Calc(invalid);}catch(InvalidOperationException e) when(e.Message.StartsWith("EAW-H5056-GEN-114-TOPOLOGY")){rejected=true;}
            Check(rejected,"invalid row rejected by actual calculator");
        }
        Console.WriteLine($"REF8F2 boundary checks {checks}/{checks}");
    }
}
