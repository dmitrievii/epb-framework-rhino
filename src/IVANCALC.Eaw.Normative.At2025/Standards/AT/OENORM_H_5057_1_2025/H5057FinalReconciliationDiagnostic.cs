namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting source discriminators. No validation targets, no implicit production admission.</summary>
public static class H5057FinalReconciliationDiagnostic
{
    // B8110 Table 10 allows signed cooling EWT values. Do not use these as physical exchanger efficiencies.
    public static double CoolingConductance(double volume, double monthlyHygienicAch, double monthlyNightAch,
        double effectiveRecovery, double signedCoolingEwt, bool nightRecovered)
    {
        if (!new[]{volume,monthlyHygienicAch,monthlyNightAch,effectiveRecovery,signedCoolingEwt}.All(double.IsFinite)
            || volume<=0 || monthlyHygienicAch<0 || monthlyNightAch<0 || effectiveRecovery<0 || effectiveRecovery>1
            || signedCoolingEwt < -1 || signedCoolingEwt>1) throw new ArgumentException("Invalid national cooling boundary.");
        var factor=(1-effectiveRecovery)*(1-signedCoolingEwt);
        return .34*volume*(monthlyHygienicAch*factor+monthlyNightAch*(nightRecovered?factor:1));
    }
    public sealed record CoolingCharacteristicReceipt(double LiteralRaw,double SensibleSignRaw,double LiteralNonnegative,double SensibleSignNonnegative);
    /// <summary>Printed Eqs.82–84 and opposite-sign candidate, retaining raw values. No extrapolation.</summary>
    public static CoolingCharacteristicReceipt CoolingCharacteristic(H5057CharacteristicValues row,double temperature)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(!double.IsFinite(temperature)||temperature<10||temperature>28)throw new ArgumentException("Outside characteristic support.");
        var g=temperature<=14?row.CoolingGradient10:temperature<=20?row.CoolingGradient14:row.CoolingGradient28;
        var q=row.CoolingAt20CWhPerCubicMetrePerHour;
        if(!double.IsFinite(q)||!double.IsFinite(g)||q<0||g<0)throw new ArgumentException("Invalid characteristic.");
        var literal=q-g*(20-temperature);var alternative=q+g*(20-temperature);
        return new(literal,alternative,Math.Max(0,literal),Math.Max(0,alternative));
    }
    public sealed record SiteReceipt(double HeatingDegreeHours,double? SignedPolynomialCoolingDegreeHours,double? Heating,double? Cooling);
    /// <summary>Eq.102/103 printed signed polynomial; negative heating degree-hours are not silently replaced by zero.
    /// The signed continuation is diagnostic, not an independently qualified extrapolation.</summary>
    public static SiteReceipt Site(int month,double indoor,double outdoor,double days,double heating,double cooling)
    {
        var baseReceipt=H5057EquationKernel.SiteCharacteristicCandidate(month,indoor,outdoor,days,heating,cooling,0);
        double[] coolingBase={0,0,0,75,200,1620,1954,2223,321,19,0,0};
        var gh=baseReceipt.HeatingDegreeHours;
        var gc=gh>8000?0:-5.250e-9*gh*gh*gh+1.214e-4*gh*gh-.9496*gh+2529;
        double? c=gc<0?null:coolingBase[month]>0?cooling*gc/coolingBase[month]:gc==0&&cooling==0?0:null;
        return new(gh,gc,baseReceipt.SiteHeatingEnergy,c);
    }
    public sealed record AdmissionReceipt(bool NumericalPass,bool SourceClosed,bool OperatingCapacityMet,bool OwnershipClosed,bool Admitted,string[] Blockers);
    /// <summary>Fail closed even for matching references. This is a decision receipt, not a posting API.</summary>
    public static AdmissionReceipt Admission(bool numericalPass,bool sourceClosed,bool operatingCapacityMet,bool ownershipClosed)
    {
        var issues=new List<string>();
        if(!numericalPass)issues.Add("REFERENCE_RESIDUAL");if(!sourceClosed)issues.Add("SOURCE_CONFLICT");
        if(!operatingCapacityMet)issues.Add("OPERATING_CAPACITY");if(!ownershipClosed)issues.Add("ENERGY_OWNERSHIP");
        return new(numericalPass,sourceClosed,operatingCapacityMet,ownershipClosed,issues.Count==0,issues.ToArray());
    }
}
