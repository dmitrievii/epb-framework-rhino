using IVANCALC.Eaw.Normative.At2025.H5057_1;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting H5056 §11 audit of an already site-converted H5057 diagnostic receipt.
/// Qcorr is an explicit independent sensitivity input: inherited Qcorr in the frozen RLT object
/// does not belong to the reconstructed airflow and must never be silently reused.</summary>
public static class H5056SiteHeatingTransferDiagnostic
{
    public sealed record Month(int MonthNumber,double CharacteristicHeatingKWh,double SiteUsefulHeatingKWh,
        double SyntheticCorrectionKWh,double EmissionLossKWh,double DistributionLossKWh,double TransferLossKWh,
        double TotalLossKWh,double RecoverableLossKWh,double DirectShare,double DirectPreparedKWh,
        double IndirectPreparedKWh,double CombinedPreparedKWh,bool NegativeIndirect,bool Admitted);
    public static Month[] Evaluate(H5057RltResult characteristic,H5057RltResult site,
        IReadOnlyList<double> explicitCorrectionKWh,double directShare)
    {
        if(characteristic.ExecutionProfileId!="E5D5B-FROZEN-NONPOSTING" || site.ExecutionProfileId!="E5D5B2-SITE-NONPOSTING" ||
           characteristic.SourceSurfaceClosed || site.SourceSurfaceClosed) throw new ArgumentException("Requires matched, non-posting characteristic and site receipts.");
        var c=characteristic.Zones.Single();var s=site.Zones.Single();
        if(c.ZoneId!=s.ZoneId || c.SourceInputsClosed || s.SourceInputsClosed || explicitCorrectionKWh.Count!=12 ||
           explicitCorrectionKWh.Any(v=>!double.IsFinite(v)||v<0)) throw new ArgumentException("Invalid zone, source or correction boundary.");
        return Enumerable.Range(0,12).Select(m=>{
            var q=H5056NormativeEquationKernel.Eq178UsefulAirHeating(s.UsefulHeatingConditioning[m]);
            var correction=explicitCorrectionKWh[m];
            // Synthetic indoor-duct, default transfer-efficiency case, not the declared fixture topology.
            var emission=H5056NormativeEquationKernel.Eq180AirHeatingEmissionLoss(q,1);
            var distribution=H5056NormativeEquationKernel.Eq181AirDistributionLossInsideConditionedZone();
            var transfer=H5056NormativeEquationKernel.Eq184AirHeatingTransferLoss(q,.95);
            var losses=H5056NormativeEquationKernel.Eq179AirHeatingLoss(emission,distribution,transfer,correction);
            var direct=H5056NormativeEquationKernel.Eq187DirectSecondStageSupply(directShare,q,losses,correction,0);
            var indirect=H5056NormativeEquationKernel.Eq188IndirectAirHeatingSupply(q,losses,correction,direct);
            var total=H5056NormativeEquationKernel.Eq189CombinedAirHeatingSupply(indirect,direct);
            return new Month(m+1,c.UsefulHeatingConditioning[m],q,correction,emission,distribution,transfer,losses,
                emission+distribution,directShare,direct,indirect,total,indirect< -1e-9,false);
        }).ToArray();
    }
}
