using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>H5057-2 §5.1 Qh*: B8110 useful heating demand with H5056 DHW
/// recoverable internal gains. This receipt exposes the already calculated state;
/// it never adds the heat losses to useful demand or substitutes final HEB.</summary>
public static class H5057AugmentedHeatingDemandBoundary
{
    public sealed record Receipt(ZoneId ZoneId, MonthlyValues<EnergyKWh> QhStar,
        MonthlyValues<EnergyKWh> RecoverableDhwGains, string Source);

    public static Receipt Resolve(EawOrchestrationResult run, ZoneId zoneId)
    {
        ArgumentNullException.ThrowIfNull(run);
        if(run.Request.MonthlyEnergyNeedOverride is not null || run.Request.ComparisonReferenceVentilation || run.Request.ReferenceComparisonMethod is not null ||
            run.H5056DhwPreBalance is not {IsCalculated:true} || run.InternalGains is not {IncludesRecoverableDomesticHotWaterLosses:true} ||
            run.TotalGains is not {InternalGainBasis:InternalGainScenarioBasis.ScenarioAdjusted} || run.MonthlyDemand is null)
            throw new InvalidOperationException("REF9W: Qh* requires the unmodified DHW-adjusted building balance, not an external need or reference-state substitute.");
        var p=run.H5056DhwPreBalance.Zones.Single(z=>z.ZoneId==zoneId);
        var i=run.InternalGains.Zones.Single(z=>z.ZoneId==zoneId);
        var g=run.TotalGains.Zones.Single(z=>z.ZoneId==zoneId);
        var m=run.MonthlyDemand.Zones.Single(z=>z.ZoneId==zoneId);
        var e=run.EffectiveProject.ExternalBalanceTransfers.ZoneTransfers.Single(z=>z.ZoneId==zoneId);
        static bool Same(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
        for(int n=0;n<12;n++)
        {
            var recovered=p.RecoverableDhwLossesKilowattHours[n];
            if(recovered<0 || !Same(recovered,e.RecoverableDomesticHotWaterLosses[n]) || !Same(recovered,i.RecoverableDomesticHotWaterGains[n]) ||
                !Same(i.NormativeInternalGainsHeating[n]+recovered,i.AdjustedInternalGainsHeating[n]) ||
                !Same(i.AdjustedInternalGainsHeating[n],g.InternalGainsHeating[n]) || !Same(g.TotalGainsHeating[n],m.HeatGainsHeating[n]) ||
                !double.IsFinite(m.HeatingDemand[n]) || m.HeatingDemand[n]<-1e-8)
                throw new InvalidOperationException($"REF9W: Qh* lineage mismatch in month {n+1}.");
        }
        return new(zoneId,m.HeatingDemand,p.RecoverableDhwLossesKilowattHours,"H5057-2 §5.1; H5056 Eq.21 -> B8110 adjusted internal gains -> B8110 useful heating demand; not HEB.");
    }
}
