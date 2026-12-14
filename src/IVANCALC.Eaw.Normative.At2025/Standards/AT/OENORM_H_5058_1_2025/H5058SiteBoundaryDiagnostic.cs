using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

public enum H5058DiagnosticCoolingPeriod { Inherited, ReciprocalThreshold, PositiveDemandCalendar }
public sealed record H5058DiagnosticBoundary(H5058DiagnosticCoolingPeriod Period, bool OmitDirectExpansionLosses = false,
    bool UseReferenceFloorArea = false, bool UseSixKelvinActivatedSlabSpread = false);

/// <summary>Explicit non-posting characteristic-to-site transfer. The source receipt remains intact.
/// No oracle quantities are used to calculate site energy. Source/capacity conflicts remain open.</summary>
public static class H5058SiteBoundaryDiagnostic
{
    public sealed record TransferReceipt(H5057RltResult Characteristic, H5057RltResult Site,
        H5057FinalReconciliationDiagnostic.SiteReceipt[] ClimateReceipts);
    public static TransferReceipt Transfer(H5057RltResult characteristic, IReadOnlyList<double> outdoor,
        IReadOnlyList<double> days, double indoorHeating)
    {
        if (characteristic.ExecutionProfileId != "E5D5B-FROZEN-NONPOSTING" || characteristic.SourceSurfaceClosed)
            throw new ArgumentException("Requires frozen characteristic, not previously converted site result.");
        if (outdoor.Count != 12 || days.Count != 12) throw new ArgumentException("Twelve monthly climate inputs required.");
        var z = characteristic.Zones.Single();
        var receipts = Enumerable.Range(0, 12).Select(m => H5057FinalReconciliationDiagnostic.Site(m, indoorHeating,
            outdoor[m], days[m], z.UsefulHeatingConditioning[m], z.UsefulCoolingConditioning[m])).ToArray();
        // Zero characteristic demand needs no conversion, including a zero reference degree-hour denominator.
        double Resolve(double original, double? converted) => original == 0 ? 0 : converted is double x && double.IsFinite(x) && x >= 0
            ? x : throw new ArgumentException("Active site characteristic has no supported conversion.");
        var h = receipts.Select((r,m) => Resolve(z.UsefulHeatingConditioning[m],r.Heating)).ToArray();
        var c = receipts.Select((r,m) => Resolve(z.UsefulCoolingConditioning[m],r.Cooling)).ToArray();
        var site = characteristic with { ExecutionProfileId="E5D5B2-SITE-NONPOSTING", Zones=new[]{z with {
            UsefulHeatingConditioning=new MonthlyValues<EnergyKWh>(h), UsefulCoolingConditioning=new MonthlyValues<EnergyKWh>(c),
            CoverageNote="E5D5B2 explicit site conversion; no production admission.", SourceInputsClosed=false }} };
        return new(characteristic,site,receipts);
    }
    public static double[] Period(H5058DiagnosticCoolingPeriod mode, IReadOnlyList<double> gains,
        IReadOnlyList<double> losses, IReadOnlyList<double> numerical, IReadOnlyList<double> demand)
    {
        if(mode==H5058DiagnosticCoolingPeriod.Inherited)
            return H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(gains,losses,numerical);
        if(new[]{gains,losses,numerical,demand}.Any(a=>a.Count!=12||a.Any(x=>!double.IsFinite(x))) ||
            gains.Any(x=>x<0) || demand.Any(x=>x<0) || numerical.Any(x=>x<=0))
            throw new ArgumentException("Invalid monthly state.");
        if(mode==H5058DiagnosticCoolingPeriod.PositiveDemandCalendar) return demand.Select(x=>x>0?1d:0d).ToArray();
        if(mode!=H5058DiagnosticCoolingPeriod.ReciprocalThreshold)throw new ArgumentOutOfRangeException(nameof(mode));
        // REF9U: the previously diagnostic reciprocal threshold is the printed rule.
        // Both public diagnostic labels now use the same source implementation.
        return H5058EquationKernel.CoolingPeriodFractionsFromEq8Inputs(gains,losses,numerical);
    }
}
