namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

public enum H5050ReferenceElectricService { SpaceHeating, DomesticHotWater }

/// <summary>Allowance calculation only, not a physical generator or a statutory report admission.</summary>
public sealed record H5050ReferenceElectricityExpenditureReceipt(
    H5050ReferenceElectricService Service, double UsefulDemandKwh,
    double ReferenceFinalEnergyKwh, double ReferenceAuxiliaryKwh,
    double ExpenditureRatio, double AllowableElectricityKwh)
{
    public bool StatutoryAdmission => false;
    public const string Authority = "OIB Leitfaden Energietechnisches Verhalten, September 2025, 2.1";
}

public static class H5050ReferenceElectricityExpenditure
{
    /// <summary>All inputs annual and on the same basis. Reference final energy excludes the
    /// auxiliary term. The caller must establish the correct combined air/water reference
    /// system and its service allocation. No validation targets or physical posting.</summary>
    public static H5050ReferenceElectricityExpenditureReceipt Calculate(
        H5050ReferenceElectricService service, double usefulDemandKwh,
        double referenceFinalEnergyKwh, double referenceAuxiliaryKwh)
    {
        if (!Enum.IsDefined(service)) throw new ArgumentOutOfRangeException(nameof(service));
        if (!double.IsFinite(usefulDemandKwh) || usefulDemandKwh <= 0)
            throw new ArgumentOutOfRangeException(nameof(usefulDemandKwh), "Positive denominator required; zero-demand ratio is not adjudicated.");
        if (!double.IsFinite(referenceFinalEnergyKwh) || referenceFinalEnergyKwh < 0)
            throw new ArgumentOutOfRangeException(nameof(referenceFinalEnergyKwh));
        if (!double.IsFinite(referenceAuxiliaryKwh) || referenceAuxiliaryKwh < 0)
            throw new ArgumentOutOfRangeException(nameof(referenceAuxiliaryKwh));
        var ratio = (referenceFinalEnergyKwh + referenceAuxiliaryKwh) / usefulDemandKwh;
        var allowance = ratio * usefulDemandKwh;
        if (!double.IsFinite(ratio) || !double.IsFinite(allowance)) throw new ArithmeticException("Nonfinite allowance.");
        return new(service, usefulDemandKwh, referenceFinalEnergyKwh, referenceAuxiliaryKwh, ratio, allowance);
    }
}
