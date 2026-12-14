namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Non-posting national assessment receipts. No reference targets or physical ledger writes.
/// Days, kWh, m³/h, m³, W/(m³/s), W/K. All contested interpretations remain explicit.</summary>
public static class H5057NationalBoundaryAudit
{
    public sealed record NightReceipt(double[] EligiblePeriodDays,double[] LiteralAnnualDenominatorDays,
        double EligibleCoolingEnergy,double AnnualCoolingEnergy,bool EligibleCalendarFeasible,bool LiteralCalendarFeasible);
    /// <summary>Eq.5: prose specifies cooling-period denominator; printed summation spans twelve months.
    /// Retain both readings; no silent redistribution or clipping to available days.</summary>
    public static NightReceipt NightDays(IReadOnlyList<double> cooling,IReadOnlyList<double> available)
    {
        if(cooling.Count!=12||available.Count!=12||cooling.Any(v=>!double.IsFinite(v)||v<0)||available.Any(v=>!double.IsFinite(v)||v<0||v>31))
            throw new ArgumentException("Invalid Eq.5 annual demand or period.");
        double all=cooling.Sum(), eligible=Enumerable.Range(0,12).Where(i=>available[i]>0).Sum(i=>cooling[i]);
        double[] Allocate(double denominator)=>Enumerable.Range(0,12).Select(i=>available[i]>0&&denominator>0?55*cooling[i]/denominator:0).ToArray();
        var e=Allocate(eligible);var a=Allocate(all);
        bool Feasible(double[] x)=>x.Select((v,i)=>v<=available[i]+1e-9).All(v=>v);
        return new(e,a,eligible,all,Feasible(e),Feasible(a));
    }
    public sealed record FanReceipt(double TransportedVolume,double MeanFlow,double CubicMoment,double SupplyEnergy,double ExtractEnergy,
        double HeatingEnergy,double CoolingEnergy,double HeatingSupplyEnergy,double CoolingSupplyEnergy,bool MonthlyCapMet,
        bool RequestedOperatingCapMet,bool LiteralDenominator,bool ConditioningFloorForTransport);
    /// <summary>Eq.58–67 literal monthly-mean denominator versus inherited design-flow denominator.
    /// The latter is a physical-style comparator, not the printed Eq.63/64. SFP represents pressure / efficiency.</summary>
    public static FanReceipt Fan(H5057VvsMonthInput x,bool literalDenominator,bool operatingCap,bool conditioningFloorForTransport)
    {
        // Reuse validated source inputs and Eq.23/24 operating-flow requests.
        var baseResult=H5057VvsMonthlyDiagnostic.Evaluate(x);
        // Eq.17/18 minimum ACH applies to the conditioning rate; Eq.16/66
        // instead apply a floor to the *aggregate* transported volume.
        var h=(conditioningFloorForTransport?Math.Max(x.HygienicAch,baseResult.RequiredHeatingAch):baseResult.RequiredHeatingAch)*x.ZoneVolume;
        var c=(conditioningFloorForTransport?Math.Max(x.HygienicAch,baseResult.RequiredCoolingAch):baseResult.RequiredCoolingAch)*x.ZoneVolume;
        var n=x.NightFlow;
        bool feasible=(x.HeatingUsageDays==0||h<=x.DesignFlow)&&(x.CoolingUsageDays==0||c<=x.DesignFlow)&&(x.NightHours==0||n<=x.DesignFlow);
        if(operatingCap){h=Math.Min(h,x.DesignFlow);c=Math.Min(c,x.DesignFlow);n=Math.Min(n,x.DesignFlow);}
        double volume=Math.Max(x.DailyRltHours*(h*x.HeatingUsageDays+c*x.CoolingUsageDays),x.HygienicAch*x.ZoneVolume*x.DailyUsageHours*x.UsageDays)+n*x.NightHours;
        double mean=volume/(24*x.CalendarDays), moment=H5057EquationKernel.VvsCubicFlowMoment(volume,mean,x.DesignFlow);
        double denom=literalDenominator?mean:x.DesignFlow;
        double FanEnergy(double sfp,double fp)=>volume==0?0:H5057EquationKernel.VvsFanEnergyKilowattHours(volume,moment,denom,sfp,fp,1);
        double s=FanEnergy(x.SupplySfp,x.SupplyConstantPressureFraction),e=FanEnergy(x.ExtractSfp,x.ExtractConstantPressureFraction);
        if(x.UsageDays==0&&volume>0)throw new ArgumentException("Eq.59–62 night-only allocation undefined.");
        double f=x.UsageDays>0?x.HeatingUsageDays/x.UsageDays:0;
        return new(volume,mean,moment,s,e,(s+e)*f,(s+e)*(1-f),s*f,s*(1-f),mean<=x.DesignFlow+1e-9,feasible,literalDenominator,conditioningFloorForTransport);
    }
    public sealed record CorrectionReceipt(double LiteralMonthlyMean,double OperatingFlowInterpretation,double IntegratedExcessHeat,
        double Eq179TotalLoss,double Eq187Direct,double Eq188Indirect,double LiteralCombined,double SingleCountCandidate,bool DirectAllocationClosed);
    /// <summary>Eq.104 with explicit alternative flow time bases; H5056 Eq.179/187/188 literal ownership.
    /// Single-count candidate is illustrative only. No correction is added to the building demand or ledger here.</summary>
    public static CorrectionReceipt Correction(double processMean,double hygienicMean,double nightWeightedMean,double processOperating,double hygienicOperating,
        double calendarDays,double dailyHours,double usageDays,double indoor,double outdoor,double recovery,double usefulAirHeat,double otherLoss,double directShare)
    {
        if(new[]{processMean,hygienicMean,nightWeightedMean,processOperating,hygienicOperating,calendarDays,dailyHours,usageDays,usefulAirHeat,otherLoss,directShare}.Any(v=>!double.IsFinite(v)||v<0)||calendarDays<=0||dailyHours>24||usageDays>calendarDays||directShare>1)
            throw new ArgumentException("Invalid explicit correction boundary.");
        double Q(double total,double hygienic,double hours,double days)=>H5057EquationKernel.Eq104AirHeatingDemandCorrection(total,hygienic,0,0,calendarDays,hours,days,indoor,outdoor,recovery);
        var mean=H5057EquationKernel.Eq104AirHeatingDemandCorrection(processMean+nightWeightedMean,hygienicMean,nightWeightedMean,calendarDays,calendarDays,dailyHours,usageDays,indoor,outdoor,recovery);
        var operating=Q(processOperating,hygienicOperating,dailyHours,usageDays);
        var integrated=Q(processMean,hygienicMean,24,calendarDays);
        var loss=otherLoss+mean;
        var direct=directShare*(usefulAirHeat+loss+mean);
        var indirect=usefulAirHeat+loss-mean-direct;
        return new(mean,operating,integrated,loss,direct,indirect,direct+indirect,usefulAirHeat+otherLoss+mean,directShare==0);
    }
    /// <summary>Table 4 characteristic matrix assumes equal heat and moisture recovery.
    /// Do not use the building-only Eq.27 effective recovery as an AHU rating.</summary>
    public static bool EqualRecoveryCatalogAdmissible(double sensible,double moisture)
    {
        if(new[]{sensible,moisture}.Any(v=>!double.IsFinite(v)||v<0||v>1))throw new ArgumentException("Invalid recovery.");
        return Math.Abs(sensible-moisture)<=1e-12;
    }
}
