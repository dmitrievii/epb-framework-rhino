using IVANCALC.Eaw.Normative.At2025.H5056_1;

internal static class Hf71dEquationProbe
{
    internal static void Run()
    {
        int checks = 0;
        void Equal(double actual, decimal expected)
        {
            if (!double.IsFinite(actual) || Math.Abs(actual-(double)expected)>1e-12)
                throw new InvalidOperationException($"HF71D actual={actual:R} expected={expected}");
            checks++;
        }
        // Independent engineering inputs, kWh; H5056-1:2025 pp.33,40.
        // Eq.21: only the conditioned storage contributes to zone recovery.
        foreach (bool conditioned in new[]{false,true})
            Equal(H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(2,7,conditioned?11:0,0),
                2m+7m+(conditioned?11m:0m));
        Equal(H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(0,0,0,0),0m);
        // Decimal arithmetic is independent of the production summation.
        foreach (decimal solar in new[]{0m,40m,150m,200m})
        {
            decimal expected = Math.Max(0m,100m+10m+20m+30m-solar-5m-(6m+4m)/2m);
            Equal(H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(100,10,20,30,(double)solar,5,6,4),expected);
        }
        Equal(H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(0,0,0,0,0,0),0m);
        foreach(double invalid in new[]{-1.0,double.NaN,double.PositiveInfinity})
        {
            bool rejected=false;
            try { H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(invalid,0,0,0,0,0); }
            catch(ArgumentException) { rejected=true; }
            if(!rejected) throw new InvalidOperationException("HF71D invalid input admitted");
            checks++;
        }
        Console.WriteLine($"HF71D scalar equation checks: {checks}; integrated storage binding and complete states require separate qualification.");
    }
}
