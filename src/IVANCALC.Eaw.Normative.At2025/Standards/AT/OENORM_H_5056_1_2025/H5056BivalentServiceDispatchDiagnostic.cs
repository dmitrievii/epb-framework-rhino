namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056DispatchTemperatureBasis { Daily, Hourly }
public enum H5056DhwDispatchPolicy { HeatPumpOnly, AlternativeDaily, AlternativeHourly }
public enum H5056BoilerReadinessPolicy { PlantCalendar, DeliveredActiveMonth, DeliveredColdClasses, PlantColdClasses, DeliveredActiveMonthServiceCycling, DeliveredColdClassesServiceCycling }
public sealed record H5056BivalentDispatchEquipment(double HeatPumpKilowatts,double BoilerCombinedKilowatts,
    double? SeparateDhwBoilerKilowatts,double BivalenceCelsius,double HeatingBufferLitres,double DhwStorageLitres,
    double ReferenceFloorArea,double IndoorCelsius,double DhwSinkCelsius,double DhwDefaultRating);
public sealed record H5056DispatchCell(int Daily,int Hourly,int Hours,double HeatingRequired,double DhwRequired,
    double HpHeating,double HpDhw,double BoilerHeating,double BoilerDhw,double HpHeatingCapacity,double HpDhwCapacity,
    double HpHeatingRuntime,double HpDhwRuntime,double BoilerRuntime,double Modulation,double PartLoad,
    double ElectricityHeating,double ElectricityDhw,bool BoilerEligible);
public sealed record H5056DispatchMonth(int Month,double HeatingDays,double MeanHeatingTemperature,
    IReadOnlyList<H5056DispatchCell> Cells);
public sealed record H5056DispatchBoilerReceipt(double AvailableHours,double RuntimeHours,double StandbyHours,
    double MeanTemperature,double StandbyLoss,double OperatingLoss,double HeatingCycling,double DhwCycling,
    double CombinedCycling,double HeatingCyclingDays,double AnnualHeatingCyclingDays,double HeatingLoss,double DhwLoss,double WoodHeating,double WoodDhw);

/// <summary>Source-open diagnostic operator. No reference output is an input. All service heat is explicitly
/// posted to exactly one generator per temperature-class eligibility. Heating hourly basis and boiler DHW
/// connection are counterfactuals, not assertions about H5056-1. Never use as a statutory result.</summary>
public static class H5056BivalentServiceDispatchDiagnostic
{
    public static H5056DispatchMonth Dispatch(int month,IReadOnlyDictionary<(int Daily,int Hourly),int> calendar,
        double heatingDays,double requiredH,double requiredW,double heatingSink,double meanHeating,
        H5056BivalentDispatchEquipment e,double f0,H5056DispatchTemperatureBasis heatingBasis,
        H5056DhwDispatchPolicy dhwPolicy,H5056BivalenceClassOwner exactOwner)
    {
        if(month is <1 or >12 || calendar.Count==0 || calendar.Values.Any(x=>x<=0) ||
            !Enum.IsDefined(heatingBasis)||!Enum.IsDefined(dhwPolicy)||!Enum.IsDefined(exactOwner)||
            (e.SeparateDhwBoilerKilowatts is double separate && (!double.IsFinite(separate)||separate<=0))||
            new[]{requiredH,requiredW,heatingDays,e.HeatingBufferLitres,e.DhwStorageLitres}.Any(x=>!double.IsFinite(x)||x<0)||
            new[]{e.HeatPumpKilowatts,e.BoilerCombinedKilowatts,e.ReferenceFloorArea,e.DhwDefaultRating,f0}.Any(x=>!double.IsFinite(x)||x<=0)||
            new[]{heatingSink,meanHeating,e.IndoorCelsius,e.DhwSinkCelsius,e.BivalenceCelsius}.Any(x=>!double.IsFinite(x)))
            throw new ArgumentException("B11I: invalid input");
        var total=calendar.Values.Sum();
        if((heatingDays!=0 && Math.Abs(heatingDays*24-total)>1e-8)||(heatingDays==0&&requiredH>0))throw new ArgumentException("B11I: full month heating calendar required");
        bool Hp(int t)=>t>e.BivalenceCelsius || t==e.BivalenceCelsius&&exactOwner==H5056BivalenceClassOwner.HeatPump;
        int Ht((int Daily,int Hourly) k)=>heatingBasis==H5056DispatchTemperatureBasis.Daily?k.Daily:k.Hourly;
        bool Wp((int Daily,int Hourly) k)=>dhwPolicy==H5056DhwDispatchPolicy.HeatPumpOnly||Hp(dhwPolicy==H5056DhwDispatchPolicy.AlternativeDaily?k.Daily:k.Hourly);
        var degree=calendar.Sum(x=>Math.Max(0,e.IndoorCelsius-Ht(x.Key))*x.Value);
        if(requiredH>0&&degree<=0)throw new ArgumentException("B11I: missing degree hours");
        double Capacity(double sink,int t)=>H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,e.HeatPumpKilowatts,sink,t);
        var rows=calendar.OrderBy(x=>x.Key.Daily).ThenBy(x=>x.Key.Hourly).Select(x=>{
            var h=degree>0?requiredH*Math.Max(0,e.IndoorCelsius-Ht(x.Key))*x.Value/degree:0;
            var w=requiredW*x.Value/total;var hh=Hp(Ht(x.Key))?h:0;var wh=Wp(x.Key)?w:0;
            var ph=hh>0?Capacity(heatingSink,Ht(x.Key)):0;var pw=wh>0?Capacity(e.DhwSinkCelsius,x.Key.Hourly):0;
            var th=hh>0?hh/ph:0;
            if(th>x.Value+1e-10)throw new InvalidOperationException("B11I: heating capacity exceeded");
            return (Key:x.Key,Hours:x.Value,H:h,W:w,Hhp:hh,Whp:wh,Ph:ph,Pw:pw,Th:th);
        }).ToArray();
        // Preserve the hourly DHW heat margin and eligibility; redistribute only within eligible cells,
        // proportionally to compressor time remaining after heating (same as B11G for all-HP DHW).
        var wgroups=rows.Where(x=>Wp(x.Key)).GroupBy(x=>x.Key.Hourly).ToDictionary(g=>g.Key,g=>(Heat:g.Sum(x=>x.Whp),Free:g.Sum(x=>x.Hours-x.Th)));
        var cells=new List<H5056DispatchCell>();
        foreach(var x in rows)
        {
            var wh=0d;var tw=0d;
            if(Wp(x.Key)&&x.Whp>0){var g=wgroups[x.Key.Hourly];if(g.Free<=0)throw new InvalidOperationException("B11I: no DHW calendar");wh=g.Heat*(x.Hours-x.Th)/g.Free;tw=wh/x.Pw;}
            var full=x.Th+tw;
            if(full>x.Hours+1e-10)throw new InvalidOperationException("B11I: shared compressor overloaded");
            var mg=full>0?Math.Max(.5,full/x.Hours):1;
            var rh=x.Th/mg;var rw=tw/mg;
            var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,Math.Min(1,(rh+rw)/x.Hours),e.HeatingBufferLitres,e.HeatPumpKilowatts);
            var eh=x.Hhp>0?H5056HeatPumpIntervalEquations.CalculateEnergy(x.Hhp,f0,heatingSink,Ht(x.Key),pl,1+.2*(1-mg)).DriveEnergyKilowattHours:0;
            var ew=wh>0?H5056HeatPumpIntervalEquations.CalculateEnergy(wh,f0,e.DhwSinkCelsius,x.Key.Hourly,pl,1+.2*(1-mg)).DriveEnergyKilowattHours:0;
            var bh=x.H-x.Hhp;var bw=x.W-x.Whp;var br=(bh+bw)/e.BoilerCombinedKilowatts;
            if(br>x.Hours+1e-10)throw new InvalidOperationException("B11I: boiler capacity exceeded");
            // DHW is redistributed only among eligible cells; per-cell requested DHW reflects this scheduling redistribution.
            cells.Add(new(x.Key.Daily,x.Key.Hourly,x.Hours,x.H,wh+bw,x.Hhp,wh,bh,bw,x.Ph,x.Pw,rh,rw,br,mg,pl,eh,ew,
                (heatingDays>0&&!Hp(Ht(x.Key)))||!Wp(x.Key)));
        }
        if(Math.Abs(cells.Sum(x=>x.HpHeating+x.BoilerHeating)-requiredH)>1e-7||Math.Abs(cells.Sum(x=>x.HpDhw+x.BoilerDhw)-requiredW)>1e-7)
            throw new InvalidOperationException("B11I: service heat lost");
        foreach(var g in cells.GroupBy(x=>x.Hourly))
        {
            var margin=requiredW*g.Sum(x=>x.Hours)/total;
            if(Math.Abs(g.Sum(x=>x.HpDhw+x.BoilerDhw)-margin)>1e-7)
                throw new InvalidOperationException("B11I: hourly DHW service margin lost");
        }
        return new(month,heatingDays,meanHeating,cells);
    }
    public static IReadOnlyList<H5056DispatchBoilerReceipt> Boiler(IReadOnlyList<H5056DispatchMonth> months,
        H5056BivalentDispatchEquipment e,H5056BoilerReadinessPolicy policy,bool connectedHeatingBuffer,bool connectedDhwStorage)
    {
        if(!Enum.IsDefined(policy)||months.Count!=12||!months.Select(x=>x.Month).SequenceEqual(Enumerable.Range(1,12)))throw new ArgumentException("B11I: complete year required");
        var n=e.BoilerCombinedKilowatts;var eff=H5056NormativeEquationKernel.Eq325To327BoilerDefaults(n,65.3,7.7,0,0,5,1);
        var hv=H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.LogWood);
        var hf=H5056NormativeEquationKernel.Table35HeatingCyclingFactor(e.ReferenceFloorArea,H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(connectedHeatingBuffer?e.HeatingBufferLitres:0,n));
        var wf=H5056NormativeEquationKernel.Table19DhwCyclingFactor(e.ReferenceFloorArea,H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(connectedDhwStorage?e.DhwStorageLitres:0,e.SeparateDhwBoilerKilowatts??e.DhwDefaultRating));
        var annualH=months.Sum(m=>m.Cells.Sum(c=>c.BoilerHeating));
        double CycleDays(H5056DispatchMonth m)=>policy switch {
            H5056BoilerReadinessPolicy.DeliveredActiveMonthServiceCycling=>m.Cells.Any(c=>c.BoilerHeating>0)?m.HeatingDays:0,
            H5056BoilerReadinessPolicy.DeliveredColdClassesServiceCycling=>m.Cells.Where(c=>c.BoilerHeating>0).Sum(c=>c.Hours)/24.0,
            _=>m.HeatingDays};
        var annualDays=months.Sum(CycleDays);
        return months.Select(m=>{
            var h=m.Cells.Sum(c=>c.BoilerHeating);var w=m.Cells.Sum(c=>c.BoilerDhw);var rt=(h+w)/n;
            var hours=m.Cells.Sum(c=>c.Hours);var cold=m.Cells.Where(c=>c.BoilerEligible).Sum(c=>c.Hours);
            var available=policy switch{H5056BoilerReadinessPolicy.PlantCalendar=>hours,H5056BoilerReadinessPolicy.DeliveredActiveMonth or H5056BoilerReadinessPolicy.DeliveredActiveMonthServiceCycling=>h+w>0?hours:0,H5056BoilerReadinessPolicy.DeliveredColdClasses or H5056BoilerReadinessPolicy.DeliveredColdClassesServiceCycling=>h+w>0?cold:0,_=>cold};
            if(rt>available+1e-8)throw new InvalidOperationException("B11I: boiler unavailable");
            var plant=policy is H5056BoilerReadinessPolicy.PlantCalendar or H5056BoilerReadinessPolicy.PlantColdClasses;
            var hb=plant?m.Cells.Sum(c=>c.HeatingRequired):h;var wb=plant?m.Cells.Sum(c=>c.DhwRequired):w;
            var shares=H5056NormativeEquationKernel.Eq9To12DemandShares(hb,wb);
            var temp=H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(m.MeanHeatingTemperature,e.DhwSinkCelsius,shares.DhwShare);
            var standby=Math.Max(0,available-rt);
            var sl=H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(n,H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(eff.QbbPb,temp,e.IndoorCelsius),standby);
            var op=H5056NormativeEquationKernel.Eq77HeatingBoilerOperatingLoss(n,hv,eff.Eta100,rt);
            // Compare plant heating days against explicit generator-owned heating days; both retain the annual cycling quantity.
            var ch=H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(.5,.7,hf,CycleDays(m),annualDays,annualH);
            var cw=H5056NormativeEquationKernel.Eq52DhwCyclingLoss(.5,.7,wf,w);
            var cc=.6*(ch+cw);var loss=sl+op+cc;
            // Delivered-only ownership cannot silently assign residual cycling to a service with no delivered heat.
            // Fail closed on orphan loss; caller reports infeasible alternatives, not truncated energy.
            if(hb+wb<=0&&loss>1e-8)throw new InvalidOperationException("B11I: no service owner for boiler loss");
            var a=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(loss,hb,wb);
            if(Math.Abs(a.HeatingAllocatedLossKilowattHours+a.DhwAllocatedLossKilowattHours-loss)>1e-7)throw new InvalidOperationException("B11I: unowned loss");
            return new H5056DispatchBoilerReceipt(available,rt,standby,temp,sl,op,ch,cw,cc,CycleDays(m),annualDays,a.HeatingAllocatedLossKilowattHours,a.DhwAllocatedLossKilowattHours,h+a.HeatingAllocatedLossKilowattHours,w+a.DhwAllocatedLossKilowattHours);
        }).ToArray();
    }
}
