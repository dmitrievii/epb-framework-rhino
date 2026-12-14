namespace IVANCALC.Epb.Iso13790;

public sealed record Iso13790MonthlyLegacyInput(
    double HeatTransferHeating,
    double HeatGainsHeating,
    double HeatTransferCooling,
    double HeatGainsCooling,
    double InternalHeatCapacityJPerK,
    double AdjustedTransmissionCoefficientWPerK,
    double AdjustedVentilationCoefficientWPerK,
    double HeatingIntermittencyReductionFactor = 1.0,
    double CoolingIntermittencyReductionFactor = 1.0,
    double HeatingA0 = 1.0,
    double HeatingTau0Hours = 15.0,
    double CoolingA0 = 1.0,
    double CoolingTau0Hours = 15.0);

public sealed record Iso13790MonthlyLegacyResult(
    double HeatingNeed,
    double CoolingNeed,
    double HeatingGainUtilizationFactor,
    double CoolingLossUtilizationFactor,
    double HeatingBalanceRatio,
    double CoolingBalanceRatio,
    double TimeConstantHours,
    double HeatingNumericalParameter,
    double CoolingNumericalParameter);

/// <summary>Independent ISO 13790:2008 monthly utilization-factor mathematics retained as a legacy oracle, not as a second AT2025 production monthly engine.</summary>
public static class Iso13790MonthlyLegacyKernel
{
    public static double Eq3HeatingNeedContinuous(double qHt,double etaGain,double qGain) => Math.Max(0,Finite(qHt)-Finite(etaGain)*Finite(qGain));
    public static double Eq5CoolingNeedContinuous(double qGain,double etaLoss,double qHt) => Math.Max(0,Finite(qGain)-Finite(etaLoss)*Finite(qHt));
    public static double Eq7TotalHeatTransfer(double qTr,double qVe) => Finite(qTr)+Finite(qVe);
    public static double Eq8TotalHeatGains(double qInt,double qSol) => Finite(qInt)+Finite(qSol);
    public static double Eq52HeatingUtilizationGeneral(double gamma,double a){Pos(gamma);Pos(a);if(Math.Abs(gamma-1)<=1e-12)throw new ArgumentException("Use Eq.53 for gamma=1.");return (1-Math.Pow(gamma,a))/(1-Math.Pow(gamma,a+1));}
    public static double Eq53HeatingUtilizationGammaOne(double a){Pos(a);return a/(a+1);}
    public static double Eq54HeatingUtilizationNegative(double gamma){Finite(gamma);if(gamma>=0)throw new ArgumentOutOfRangeException(nameof(gamma));return 1/gamma;}
    public static double Eq55HeatingBalanceRatio(double qGain,double qHt)=>Finite(qGain)/NonZero(qHt);
    public static double Eq56HeatingNumericalParameter(double a0,double tauHours,double tau0Hours)=>Pos(a0)+NonNeg(tauHours)/Pos(tau0Hours);
    public static double HeatingUtilization(double gamma,double a){Finite(gamma);Pos(a);if(Math.Abs(gamma-1)<=1e-12)return Eq53HeatingUtilizationGammaOne(a);if(gamma>0)return Eq52HeatingUtilizationGeneral(gamma,a);if(gamma<0)return Eq54HeatingUtilizationNegative(gamma);return 1;}
    public static double Eq57CoolingUtilizationGeneral(double gamma,double a){Pos(gamma);Pos(a);if(Math.Abs(gamma-1)<=1e-12)throw new ArgumentException("Use Eq.58 for gamma=1.");return (1-Math.Pow(gamma,-a))/(1-Math.Pow(gamma,-(a+1)));}
    public static double Eq58CoolingUtilizationGammaOne(double a){Pos(a);return a/(a+1);}
    public static double Eq59CoolingUtilizationNonPositive()=>1;
    public static double Eq60CoolingBalanceRatio(double qGain,double qHt)=>Finite(qGain)/NonZero(qHt);
    public static double Eq61CoolingNumericalParameter(double a0,double tauHours,double tau0Hours)=>Pos(a0)+NonNeg(tauHours)/Pos(tau0Hours);
    public static double CoolingUtilization(double gamma,double a){Finite(gamma);Pos(a);if(Math.Abs(gamma-1)<=1e-12)return Eq58CoolingUtilizationGammaOne(a);return gamma>0?Eq57CoolingUtilizationGeneral(gamma,a):1;}
    public static double Eq62TimeConstantHours(double cmJPerK,double hTrAdjustedWPerK,double hVeAdjustedWPerK){var h=NonNeg(hTrAdjustedWPerK)+NonNeg(hVeAdjustedWPerK);if(!(h>0))throw new ArgumentOutOfRangeException(nameof(hTrAdjustedWPerK));return (Pos(cmJPerK)/3600)/h;}
    public static double Eq67HeatingNeedIntermittent(double continuousNeed,double reduction)=>NonNeg(continuousNeed)*Frac(reduction);
    public static double Eq69CoolingNeedIntermittent(double continuousNeed,double reduction)=>NonNeg(continuousNeed)*Frac(reduction);
    public static double Eq68HeatingReductionFactor(double tau0,double tau,double gamma,double occupiedFraction,double b=3){var raw=1-NonNeg(b)*(Pos(tau0)/Pos(tau))*Finite(gamma)*(1-Frac(occupiedFraction));return Math.Clamp(raw,occupiedFraction,1);}
    public static double Eq70CoolingReductionFactor(double tau0,double tau,double gamma,double dayFraction,double b=3){var raw=1-NonNeg(b)*(Pos(tau0)/Pos(tau))*Finite(gamma)*(1-Frac(dayFraction));return Math.Clamp(raw,dayFraction,1);}
    /// <summary>
    /// Eq. (71) semantic implementation. ISO13790-SRC-001 applies: the printed RHS is malformed,
    /// while the normative sentence directly above Eq. (71) requires linear interpolation by unoccupied fraction.
    /// </summary>
    public static double Eq71HeatingWithUnoccupied(double occupiedNeed,double unoccupiedNeed,double fraction){var f=Frac(fraction);return (1-f)*NonNeg(occupiedNeed)+f*NonNeg(unoccupiedNeed);}
    /// <summary>Eq. (72) semantic implementation under the same ISO13790-SRC-001 disposition as Eq. (71).</summary>
    public static double Eq72CoolingWithUnoccupied(double occupiedNeed,double unoccupiedNeed,double fraction){var f=Frac(fraction);return (1-f)*NonNeg(occupiedNeed)+f*NonNeg(unoccupiedNeed);}

    public static Iso13790MonthlyLegacyResult Calculate(Iso13790MonthlyLegacyInput input)
    {
        var tau=Eq62TimeConstantHours(input.InternalHeatCapacityJPerK,input.AdjustedTransmissionCoefficientWPerK,input.AdjustedVentilationCoefficientWPerK);
        var gh=Eq55HeatingBalanceRatio(input.HeatGainsHeating,input.HeatTransferHeating);var gc=Eq60CoolingBalanceRatio(input.HeatGainsCooling,input.HeatTransferCooling);
        var ah=Eq56HeatingNumericalParameter(input.HeatingA0,tau,input.HeatingTau0Hours);var ac=Eq61CoolingNumericalParameter(input.CoolingA0,tau,input.CoolingTau0Hours);
        var eh=HeatingUtilization(gh,ah);var ec=CoolingUtilization(gc,ac);
        var qh=Eq67HeatingNeedIntermittent(Eq3HeatingNeedContinuous(input.HeatTransferHeating,eh,input.HeatGainsHeating),input.HeatingIntermittencyReductionFactor);
        var qc=Eq69CoolingNeedIntermittent(Eq5CoolingNeedContinuous(input.HeatGainsCooling,ec,input.HeatTransferCooling),input.CoolingIntermittencyReductionFactor);
        return new(qh,qc,eh,ec,gh,gc,tau,ah,ac);
    }

    private static double Finite(double x){if(!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double NonZero(double x){Finite(x);if(Math.Abs(x)<1e-15)throw new DivideByZeroException();return x;}
    private static double Pos(double x){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double NonNeg(double x){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
    private static double Frac(double x){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(nameof(x));return x;}
}
