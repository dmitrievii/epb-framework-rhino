using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Non-posting comparison of building demand with and without H5056 Eq.21 gain.
/// DHW-excluded month state is a candidate, not a complete system-independent H5050 state or an admitted replacement for Eq.59.
/// All energy quantities are kWh. No validation target is accepted by this operator.</summary>
public static class H5056UpstreamDemandDiagnostic
{
    public sealed record Receipt(double BaseGainsKWh, double DhwGainKWh, double AdjustedGainsKWh,
        double BaseUsefulHeatingKWh, double AdjustedUsefulHeatingKWh, double ReportedUsefulHeatingKWh,
        double UsefulHeatingReductionKWh, bool GainOwnershipClosed, bool AdjustedDemandClosed,
        double DhwExcludedDaysCandidate, double? ExistingDays, double? ExistingFraction,
        bool? HeatingMonthDisagreement, string Admission);

    public static Receipt Evaluate(double heatTransfer, double adjustedGains, double postedDhwGain,
        double eq21Gain, double normativeInternalGain, double adjustedInternalGain, double a,
        double reportedDemand, double? existingDays, double? existingFraction, int days)
    {
        if (new[]{heatTransfer,adjustedGains,postedDhwGain,eq21Gain,normativeInternalGain,adjustedInternalGain,a,reportedDemand}.Any(x=>!double.IsFinite(x))
            || postedDhwGain<0 || eq21Gain<0 || a<=0 || reportedDemand<0 || days is <28 or >31
            || (existingDays.HasValue && (!double.IsFinite(existingDays.Value)||existingDays.Value<0||existingDays.Value>days))
            || (existingFraction.HasValue && (!double.IsFinite(existingFraction.Value)||existingFraction.Value<0||existingFraction.Value>1)))
            throw new ArgumentException("Invalid upstream demand evidence");
        static bool Near(double x,double y)=>Math.Abs(x-y)<=1e-8*Math.Max(1,Math.Max(Math.Abs(x),Math.Abs(y)));
        double Balance(double gains)
        {
            double gamma=Math.Abs(heatTransfer)>1e-12 ? gains/heatTransfer : Math.Abs(gains)<=1e-12 ? 0 : gains>0 ? double.MaxValue : -double.MaxValue;
            return Iso52016MonthlyBalanceKernel.CalculateHeating(heatTransfer,gains,gamma,a,
                Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.RejectUndefined,1e-12).NeedKilowattHours;
        }
        double baseGains=adjustedGains-postedDhwGain;
        double qBase=Balance(baseGains), qAdjusted=Balance(adjustedGains);
        bool ownership=Near(postedDhwGain,eq21Gain)&&Near(adjustedInternalGain-normativeInternalGain,postedDhwGain);
        double candidateDays=qBase>1e-12?days:0;
        return new(baseGains,postedDhwGain,adjustedGains,qBase,qAdjusted,reportedDemand,qBase-qAdjusted,ownership,
            Near(qAdjusted,reportedDemand),candidateDays,existingDays,existingFraction,
            existingDays.HasValue ? !Near(candidateDays,existingDays.Value):null,"DIAGNOSTIC_ONLY_NO_STATUTORY_POSTING");
    }
}
