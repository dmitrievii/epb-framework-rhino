namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>Timebase-independent conservation at the resolved thermal service
/// boundary. All quantities are interval energies in kWh. The caller owns the
/// topology, temperature compatibility, storage dynamics, service attribution,
/// conversion efficiencies, calendar and numerical tolerance. No national
/// admission or implicit charging allocation follows from a closed balance.</summary>
public static class EawThermalServiceBalance
{
    // Maintain the declared order of signed flows so each existing timebase
    // can retain its accumulation convention. In particular a storage
    // inventory may be referenced to a caller-specific thermal datum.
    public static double BeforeFinalInventory(double initialKwh,IEnumerable<double> chargesKwh,
        IEnumerable<double> withdrawalsKwh,double lossesKwh)
    {
        ArgumentNullException.ThrowIfNull(chargesKwh);
        ArgumentNullException.ThrowIfNull(withdrawalsKwh);
        var value=initialKwh;
        foreach(var q in chargesKwh)value+=q;
        foreach(var q in withdrawalsKwh)value-=q;
        return value-lossesKwh;
    }

    public static double StorageResidual(double initialKwh,IEnumerable<double> chargesKwh,
        IEnumerable<double> withdrawalsKwh,double lossesKwh,double finalKwh)
        =>BeforeFinalInventory(initialKwh,chargesKwh,withdrawalsKwh,lossesKwh)-finalKwh;

    public static bool WithinTolerance(double residualKwh,double toleranceKwh)
        =>double.IsFinite(residualKwh)&&double.IsFinite(toleranceKwh)&&toleranceKwh>=0&&Math.Abs(residualKwh)<=toleranceKwh;

    // A partition of an independently established heat quantity. A closed
    // partition does not prove that the claimed service attribution is true.
    // The operator does not infer a split from mixed tank withdrawals.
    public static bool PartitionCloses(double availableKwh,IReadOnlyList<double> dutiesKwh,
        double absoluteToleranceKwh,double relativeTolerance=0)
    {
        ArgumentNullException.ThrowIfNull(dutiesKwh);
        if(!double.IsFinite(availableKwh)||availableKwh<0||
           dutiesKwh.Any(q=>!double.IsFinite(q)||q<0)||
           !double.IsFinite(absoluteToleranceKwh)||absoluteToleranceKwh<0||
           !double.IsFinite(relativeTolerance)||relativeTolerance<0)return false;
        var total=dutiesKwh.Sum();
        var tolerance=Math.Max(absoluteToleranceKwh,relativeTolerance*Math.Max(availableKwh,total));
        return WithinTolerance(availableKwh-total,tolerance);
    }
}
