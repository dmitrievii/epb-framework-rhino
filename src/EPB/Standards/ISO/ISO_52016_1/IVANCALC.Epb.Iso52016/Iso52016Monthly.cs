namespace IVANCALC.Epb.Iso52016;

public sealed record Iso52016MonthlyPreprocessedMonth(
    int Month,
    double TransmissionHeatTransferHeatingKilowattHours,
    double VentilationHeatTransferHeatingKilowattHours,
    double InternalHeatGainsHeatingKilowattHours,
    double SolarHeatGainsHeatingKilowattHours,
    double TransmissionHeatTransferCoolingKilowattHours,
    double VentilationHeatTransferCoolingKilowattHours,
    double InternalHeatGainsCoolingKilowattHours,
    double SolarHeatGainsCoolingKilowattHours,
    double InternalEffectiveHeatCapacityJoulesPerKelvin,
    double HeatingTransmissionCoefficientExcludingGroundWattsPerKelvin,
    double HeatingGroundHeatTransferAdjustedWattsPerKelvin,
    double HeatingVentilationHeatTransferWattsPerKelvin,
    double CoolingTransmissionCoefficientExcludingGroundWattsPerKelvin,
    double CoolingGroundHeatTransferAdjustedWattsPerKelvin,
    double CoolingVentilationHeatTransferWattsPerKelvin,
    double AH0,
    double TauH0Hours,
    double AC0,
    double TauC0Hours,
    double IntermittentCoolingReductionFactor,
    bool HasLongUnoccupiedPeriod = false);

public sealed record Iso52016MonthlyMonthResult(
    int Month,double HeatingNeedKilowattHours,double CoolingNeedKilowattHours,double GammaHeating,double GammaCooling,
    double HeatingGainUtilizationFactor,double CoolingHeatTransferUtilizationFactor,double HeatingTimeConstantHours,double CoolingTimeConstantHours);

public sealed record Iso52016MonthlySolverResult(
    IReadOnlyList<Iso52016MonthlyMonthResult> Months,double AnnualHeatingNeedKilowattHours,double AnnualCoolingNeedKilowattHours,IReadOnlyList<string> Diagnostics);

public static class Iso52016Monthly
{
    public static Iso52016MonthlySolverResult CalculateFromPreprocessedTerms(IReadOnlyList<Iso52016MonthlyPreprocessedMonth> months)
    {
        if(months is null||months.Count!=12)throw new ArgumentException("ISO 52016 monthly route requires exactly 12 months.",nameof(months));
        if(months.Select(x=>x.Month).OrderBy(x=>x).SequenceEqual(Enumerable.Range(1,12)) is false)throw new InvalidOperationException("Monthly inputs must contain each month 1..12 exactly once.");
        var result=new List<Iso52016MonthlyMonthResult>(12);
        foreach(var m in months.OrderBy(x=>x.Month))
        {
            if(m.HasLongUnoccupiedPeriod)throw new NotSupportedException("ISO 52016 v0.96 integration intentionally fails closed for the long-unoccupied-period branch; Clause 6.6.11.5 is not connected to the public monthly facade.");
            var qHht=m.TransmissionHeatTransferHeatingKilowattHours+m.VentilationHeatTransferHeatingKilowattHours;
            var qHgn=m.InternalHeatGainsHeatingKilowattHours+m.SolarHeatGainsHeatingKilowattHours;
            var qCht=m.TransmissionHeatTransferCoolingKilowattHours+m.VentilationHeatTransferCoolingKilowattHours;
            var qCgn=m.InternalHeatGainsCoolingKilowattHours+m.SolarHeatGainsCoolingKilowattHours;
            Positive(qHht,"QHht");Positive(qCht,"QCht");NonNegative(qHgn,"QHgn");NonNegative(qCgn,"QCgn");
            var tauH=TimeConstant(m.InternalEffectiveHeatCapacityJoulesPerKelvin,m.HeatingTransmissionCoefficientExcludingGroundWattsPerKelvin,m.HeatingGroundHeatTransferAdjustedWattsPerKelvin,m.HeatingVentilationHeatTransferWattsPerKelvin);
            var tauC=TimeConstant(m.InternalEffectiveHeatCapacityJoulesPerKelvin,m.CoolingTransmissionCoefficientExcludingGroundWattsPerKelvin,m.CoolingGroundHeatTransferAdjustedWattsPerKelvin,m.CoolingVentilationHeatTransferWattsPerKelvin);
            var aH=Iso52016MonthlyBalanceKernel.NumericalParameter(NonNegativeReturn(m.AH0,"aH0"),tauH,PositiveReturn(m.TauH0Hours,"tauH0"));
            var aC=Iso52016MonthlyBalanceKernel.NumericalParameter(NonNegativeReturn(m.AC0,"aC0"),tauC,PositiveReturn(m.TauC0Hours,"tauC0"));
            var gammaH=Iso52016MonthlyBalanceKernel.HeatBalanceRatio(qHgn,qHht);
            var gammaC=Iso52016MonthlyBalanceKernel.HeatBalanceRatio(qCgn,qCht);
            var heating=Iso52016MonthlyBalanceKernel.CalculateHeating(qHht,qHgn,gammaH,aH);
            var cooling=Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(qCht,qCgn,gammaC,aC);
            var red=Unit(m.IntermittentCoolingReductionFactor,"aC,red");
            var qH=heating.NeedKilowattHours;
            var qC=red*cooling.UnadjustedNeedKilowattHours;
            if(qH<0&&qH>-1e-9)qH=0;if(qC<0&&qC>-1e-9)qC=0;
            result.Add(new(m.Month,qH,qC,gammaH,gammaC,heating.UtilizationFactor,cooling.UtilizationFactor,tauH,tauC));
        }
        return new(result,result.Sum(x=>x.HeatingNeedKilowattHours),result.Sum(x=>x.CoolingNeedKilowattHours),new[]{"Native C# v0.96-equivalent monthly contract-to-helper route from preprocessed monthly terms.","Raw XLSM monthly input extraction and long-unoccupied-period validation remain outside the claim."});
    }

    public static double HeatingGainUtilization(double gamma,double a,double qGain)
        => Iso52016MonthlyBalanceKernel.HeatingGainUtilization(gamma,a,qGain).Value;

    public static double CoolingHeatTransferUtilization(double gamma,double a)
        => Iso52016MonthlyBalanceKernel.CoolingHeatTransferUtilization(gamma,a).Value;

    public static double TimeConstant(double capacityJPerK,double hTransmissionExGround,double hGround,double hVentilation)
        => Iso52016MonthlyBalanceKernel.TimeConstantHours(capacityJPerK,hTransmissionExGround,hGround,hVentilation);
    private static double Unit(double x,string n){if(x<0||x>1||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);return x;}
    private static double PositiveReturn(double x,string n){Positive(x,n);return x;}
    private static double NonNegativeReturn(double x,string n){NonNegative(x,n);return x;}
    private static void Positive(double x,string n){if(!(x>0)||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
    private static void NonNegative(double x,string n){if(x<0||!double.IsFinite(x))throw new ArgumentOutOfRangeException(n);}
}
