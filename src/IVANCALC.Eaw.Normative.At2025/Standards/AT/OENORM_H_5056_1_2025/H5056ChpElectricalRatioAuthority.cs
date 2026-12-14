namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Eq.(330)-(333) cancel the unknown positive overall efficiency in eta_e / eta_t.
/// Electrical-only diagnostic for Table 68; does not determine fuel, conversion losses, dispatch or statutory HEB.</summary>
public static class H5056ChpElectricalRatioAuthority
{
    public const double Table68FuelCellGPercent=36.4;
    public sealed record Receipt(double AssignedHeatKWh, double FullRuntimeHeatKWh, double LoadFactor,
        double ElectricalToThermalRatio, double Eq306AssignedRuntimeElectricity,
        double Eq306FullRuntimeElectricity, double FullRuntimeSurplusHeat,
        double LiteralModulatingElectricityRaw, bool LiteralNonnegativeConstraintSatisfied,
        double NonnegativeClippingCandidate, double ContinuousCoproductCandidate, bool StatutoryAdmitted);
    public static double Ratio(double gPercent)
    {
        if(!double.IsFinite(gPercent)||gPercent<=0||gPercent>=100)throw new ArgumentOutOfRangeException(nameof(gPercent));
        return gPercent/(100-gPercent);
    }
    public static Receipt Calculate(double assignedHeatKWh,double nominalThermalKw,double availableHours,double gPercent)
    {
        if(!double.IsFinite(assignedHeatKWh)||assignedHeatKWh<0||!double.IsFinite(nominalThermalKw)||nominalThermalKw<=0||!double.IsFinite(availableHours)||availableHours<=0)throw new ArgumentException("Finite positive rating/time and nonnegative heat required.");
        double cap=nominalThermalKw*availableHours;
        if(!double.IsFinite(cap)||assignedHeatKWh>cap+1e-10*Math.Max(1,cap))throw new InvalidOperationException("Assigned heat exceeds rating/time; no implicit dispatch.");
        double f=Math.Min(1,assignedHeatKWh/cap),r=Ratio(gPercent);
        // Eq.310 uses assigned combined CHP heat in this conditional service receipt.
        double raw=f<.5?assignedHeatKWh*r:cap*((2*f-1)*r-(1-f)*r);
        return new(assignedHeatKWh,cap,f,r,assignedHeatKWh*r,cap*r,Math.Max(0,cap-assignedHeatKWh),raw,raw>=0,Math.Max(0,raw),assignedHeatKWh*r,false);
    }
}
