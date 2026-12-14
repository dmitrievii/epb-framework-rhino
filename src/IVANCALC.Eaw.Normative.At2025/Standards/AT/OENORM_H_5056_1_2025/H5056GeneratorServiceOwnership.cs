namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting service ownership receipt. Useful heat, conversion losses and
/// readiness losses have distinct owners. No service is inferred from upstream demand.
/// The normative allocation of shared readiness is deliberately not prescribed here.</summary>
public sealed record H5056GeneratorServiceOwnershipReceipt(
    double DeliveredHeatingKwh, double DeliveredDhwKwh, double EquivalentRuntimeHours,
    double HeatingConversionLossKwh, double DhwConversionLossKwh,
    double HeatingReadinessLossKwh, double DhwReadinessLossKwh,
    double UnresolvedConversionLossKwh, double UnresolvedReadinessLossKwh,
    double TotalFuelKwh)
{
    public double HeatingOwnedFuelKwh => DeliveredHeatingKwh + HeatingConversionLossKwh + HeatingReadinessLossKwh;
    public double DhwOwnedFuelKwh => DeliveredDhwKwh + DhwConversionLossKwh + DhwReadinessLossKwh;
    public double UnresolvedFuelKwh => UnresolvedConversionLossKwh + UnresolvedReadinessLossKwh;
    public bool StatutoryAdmission => false;
}

public static class H5056GeneratorServiceOwnership
{
    /// <summary>Declared share of readiness loss; null retains an
    /// unresolved receipt. Only use an explicit value with an independently established service boundary.</summary>
    public static H5056GeneratorServiceOwnershipReceipt Reconcile(
        double deliveredHeatingKwh, double deliveredDhwKwh, double nominalThermalPowerKw,
        double availableHours, double conversionLossKwh, double readinessLossKwh,
        double? readinessHeatingShare = null)
    {
        if (new[]{deliveredHeatingKwh,deliveredDhwKwh,availableHours,conversionLossKwh,readinessLossKwh}
                .Any(x=>!double.IsFinite(x)||x<0) || !double.IsFinite(nominalThermalPowerKw)||nominalThermalPowerKw<=0 ||
            readinessHeatingShare is double s && (!double.IsFinite(s)||s<0||s>1))
            throw new ArgumentException("Nonnegative finite heat, loss, calendar and rated power required.");
        var heat=H5056NormativeEquationKernel.Eq101CombinedRequiredHeat(deliveredHeatingKwh,deliveredDhwKwh);
        var runtime=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(heat,nominalThermalPowerKw);
        if (!double.IsFinite(runtime)||runtime>availableHours+1e-8)
            throw new InvalidOperationException("Generator-equivalent runtime exceeds its declared available calendar.");
        var shares=H5056NormativeEquationKernel.Eq9To12DemandShares(deliveredHeatingKwh,deliveredDhwKwh);
        // The conversion-loss split is a diagnostic same-efficiency allocation, not a
        // universal prescription for heat pumps or distinct service operating points.
        var hConv=conversionLossKwh*shares.HeatingShare;
        var wConv=conversionLossKwh*shares.DhwShare;
        var unresolvedConv=heat==0?conversionLossKwh:0;
        var hReady=readinessLossKwh*(readinessHeatingShare??0);
        var wReady=readinessHeatingShare.HasValue?readinessLossKwh*(1-readinessHeatingShare.Value):0;
        var unresolvedReady=readinessHeatingShare.HasValue?0:readinessLossKwh;
        var total=heat+conversionLossKwh+readinessLossKwh;
        var receipt=new H5056GeneratorServiceOwnershipReceipt(deliveredHeatingKwh,deliveredDhwKwh,runtime,
            hConv,wConv,hReady,wReady,unresolvedConv,unresolvedReady,total);
        if (!double.IsFinite(total)||Math.Abs(total-receipt.HeatingOwnedFuelKwh-receipt.DhwOwnedFuelKwh-receipt.UnresolvedFuelKwh)>1e-8+1e-12*total)
            throw new InvalidOperationException("Unreconciled generator fuel.");
        return receipt;
    }
}
