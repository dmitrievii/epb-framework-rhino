namespace IVANCALC.Eaw.Orchestration;

// Isolated H5050-1 §7.4.3 Eq70–77 diagnostic: real and allowable gain ratios are distinct.
// This is not a production or source-admitted policy; the gain inputs are compiled upstream receipts.
public sealed record H5050B12LGainMonth(int Month,double RealLoss,double RealGains,double AllowableLoss,double AllowableGains,double A,double RealGamma,double AllowableGamma,double Utilization,double RequiredHeat,string Branch);
public static class H5050B12LGainBoundary
{
    public static H5050B12LGainMonth Calculate(int month,double realLoss,double realGains,double allowableLoss,double allowableGains,double a) =>
        CalculateForReference(month,realLoss,realGains,realGains,allowableLoss,allowableGains,a);

    // Eq50/60/70: the real gain ratio includes real TW recovery. The
    // sign test in Eq63–65 / Eq73–75 uses the real base gains. Keep these
    // quantities distinct; the historical entry point retains its exact inputs.
    // The Ref (Eq58–67) and Zul (Eq68–77) balances share this arithmetic.
    public static H5050B12LGainMonth CalculateForReference(int month,double realLoss,double realGains,
        double realBaseGains,double allowableLoss,double allowableGains,double a)
    {
        if(!new[]{realLoss,realGains,realBaseGains,allowableLoss,allowableGains,a}.All(double.IsFinite)||a<=0) throw new ArgumentException("B12L invalid gain inputs");
        // A zero signed loss is undefined in Eq50/70. Do not silently substitute an epsilon.
        if(realLoss==0||allowableLoss==0) throw new InvalidOperationException("B12L undefined zero-loss gain ratio");
        var r=realGains/realLoss;var g=allowableGains/allowableLoss;
        var eta=g>0?IVANCALC.Eaw.Normative.At2025.H5050_1.H5050EquationKernel.UtilizationFactor(g,a):realBaseGains>0?(g==0?throw new InvalidOperationException("B12L undefined Eq73"):1/g):1;
        var branch=r<=0&&realBaseGains>0?"Eq75":r>2?"Eq76":"Eq77";
        var q=branch=="Eq77"?allowableLoss-eta*allowableGains:0;
        if(!double.IsFinite(q)||q< -1e-8) throw new InvalidOperationException("B12L negative/nonfinite Eq77 heat; source boundary unresolved");
        return new(month,realLoss,realGains,allowableLoss,allowableGains,a,r,g,eta,Math.Max(0,q),branch);
    }
}
