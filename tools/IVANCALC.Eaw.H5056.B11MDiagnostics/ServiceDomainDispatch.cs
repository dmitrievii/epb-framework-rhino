using IVANCALC.Eaw.Normative.At2025.H5056_1;

// Diagnostic only. Distinct frequency series can be paired by synthetic calendar index for
// sensitivity, but that pairing is not a measured or normatively established common calendar.
internal enum HeatWeight { RoundedClassNormalized, RawDailyWithinClassNormalized }
internal sealed record ClimateMonth(double[] Daily, double[] Hourly);
internal sealed record WeightAudit(double RawHgt,double RoundedHgt,double RawColdHgt,double RoundedColdHgt,
    double ExactClassHgt,double LiteralBothInclusiveRatio,double LiteralExclusiveRatio,double LiteralCumulativeHpRatio,
    double LiteralPreHpBoiler,double LiteralPostHpBoiler,double LiteralPreHpCoverageResidual,
    double LiteralPostHpCoverageResidual,double RawThresholdColdHgt);
internal sealed record DispatchResult(H5056DispatchMonth Month,WeightAudit Weights,bool CommonCalendar,
    double MaxHpDuty,double MaxBoilerDuty,double MaxPlantDuty);
internal static class ServiceDomainDispatch
{
    private static int Class(double t)=>checked((int)Math.Round(t,MidpointRounding.AwayFromZero));
    public static DispatchResult Calculate(int month,ClimateMonth hc,ClimateMonth wc,double days,
        double qh,double qw,double sinkH,double meanH,H5056BivalentDispatchEquipment eq,double f0,
        HeatWeight weights,H5056BivalenceClassOwner owner,H5056DhwDispatchPolicy dhw)
    {
        if(hc.Daily.Length==0||hc.Daily.Length!=wc.Daily.Length||hc.Hourly.Length!=24*hc.Daily.Length||wc.Hourly.Length!=hc.Hourly.Length||
            !Enum.IsDefined(weights)||!Enum.IsDefined(owner)||!Enum.IsDefined(dhw)||!double.IsFinite(qh)||!double.IsFinite(qw)||qh<0||qw<0||
            (days!=0&&days!=hc.Daily.Length)||(days==0&&qh>0)||eq.HeatPumpKilowatts<=0||eq.BoilerCombinedKilowatts<=0||f0<=0)
            throw new ArgumentException("B11M: invalid or partial-month input");
        if(hc.Daily.Concat(hc.Hourly).Concat(wc.Daily).Concat(wc.Hourly).Any(t=>!double.IsFinite(t)))throw new ArgumentException("B11M: nonfinite climate");
        bool Hp(int t)=>t>eq.BivalenceCelsius||t==eq.BivalenceCelsius&&owner==H5056BivalenceClassOwner.HeatPump;
        bool DhwHp(int day,int hour)=>dhw==H5056DhwDispatchPolicy.HeatPumpOnly||Hp(dhw==H5056DhwDispatchPolicy.AlternativeDaily?day:hour);
        var classes=hc.Daily.Select(Class).ToArray();
        if(days>0&&hc.Daily.Any(t=>t>eq.IndoorCelsius))throw new ArgumentException("B11M: positive-degree full-month fixture only");
        var raw=days>0?hc.Daily.Sum(t=>eq.IndoorCelsius-t):0;
        var rounded=days>0?classes.Sum(t=>eq.IndoorCelsius-t):0;
        var rawCold=days>0?hc.Daily.Where((t,i)=>!Hp(classes[i])).Sum(t=>eq.IndoorCelsius-t):0;
        var roundedCold=days>0?classes.Where(t=>!Hp(t)).Sum(t=>eq.IndoorCelsius-t):0;
        var exact=days>0?classes.Where(t=>t==eq.BivalenceCelsius).Sum(t=>eq.IndoorCelsius-t):0;
        var rawThreshold=days>0?hc.Daily.Where(t=>t<eq.BivalenceCelsius).Sum(t=>eq.IndoorCelsius-t):0;
        // Literal cumulative reading of Eq148 (lower bound = bivalence for each class) is
        // audited separately; never use its overlapping weights as generator allocation.
        var counts=classes.GroupBy(t=>t).ToDictionary(g=>g.Key,g=>g.Count());
        var cum=days>0?counts.Keys.Where(t=>t>=eq.BivalenceCelsius).Sum(upper=>counts.Where(x=>x.Key>=eq.BivalenceCelsius&&x.Key<=upper).Sum(x=>(eq.IndoorCelsius-x.Key)*x.Value)):0;
        var literalCold=raw>0?roundedCold/raw:0;var literalHp=raw>0?(rounded-roundedCold)/raw:0;
        var literalPre=qh*literalCold;var literalPost=literalCold*(qh-qh*literalHp);
        var audit=new WeightAudit(raw,rounded,rawCold,roundedCold,exact,raw>0?(rounded+exact)/raw:0,raw>0?rounded/raw:0,raw>0?cum/raw:0,literalPre,literalPost,qh-qh*literalHp-literalPre,qh-qh*literalHp-literalPost,rawThreshold);
        var calendar=new Dictionary<(int H,int Wd,int Wh),(int Count,double RawDegree)>();
        for(int d=0;d<hc.Daily.Length;d++)for(int h=0;h<24;h++){
            var key=(classes[d],Class(wc.Daily[d]),Class(wc.Hourly[24*d+h]));var old=calendar.GetValueOrDefault(key);
            calendar[key]=(old.Count+1,old.RawDegree+(days>0?eq.IndoorCelsius-hc.Daily[d]:0));
        }
        var denominator=24*(weights==HeatWeight.RawDailyWithinClassNormalized?raw:rounded);
        if(qh>0&&denominator<=0)throw new InvalidOperationException("B11M: no heating degree weight");
        double Cap(double sink,int t)=>H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,eq.HeatPumpKilowatts,sink,t);
        var rows=calendar.OrderBy(x=>x.Key.H).ThenBy(x=>x.Key.Wd).ThenBy(x=>x.Key.Wh).Select(x=>{
            var n=x.Value.Count;var h=x.Key.H;var wd=x.Key.Wd;var wh=x.Key.Wh;
            var hreq=denominator>0?qh*(weights==HeatWeight.RawDailyWithinClassNormalized?x.Value.RawDegree:(eq.IndoorCelsius-h)*n)/denominator:0;
            var wreq=qw*n/hc.Hourly.Length;var hpH=Hp(h)?hreq:0;var hpW=DhwHp(wd,wh)?wreq:0;
            if(hpH>0&&sinkH<=h)throw new InvalidOperationException($"B11M: nonpositive temperature lift in month {month}, class {h}, sink {sinkH:R}");
            var ph=hpH>0?Cap(sinkH,h):0;var pw=hpW>0?Cap(eq.DhwSinkCelsius,wh):0;var th=hpH>0?hpH/ph:0;
            if(th>n+1e-8)throw new InvalidOperationException("B11M: heating time exceeded");
            return (H:h,Wd:wd,Wh:wh,N:n,Hreq:hreq,Wreq:wreq,HpH:hpH,HpW:hpW,Ph:ph,Pw:pw,Th:th);
        }).ToArray();
        var groups=rows.Where(x=>DhwHp(x.Wd,x.Wh)).GroupBy(x=>x.Wh).ToDictionary(g=>g.Key,g=>(Heat:g.Sum(x=>x.HpW),Free:g.Sum(x=>x.N-x.Th)));
        var cells=new List<H5056DispatchCell>();
        foreach(var x in rows){
            var hpW=0d;var tw=0d;if(x.HpW>0){var g=groups[x.Wh];if(g.Free<=0)throw new InvalidOperationException("B11M: DHW calendar exhausted");hpW=g.Heat*(x.N-x.Th)/g.Free;tw=hpW/x.Pw;}
            var full=x.Th+tw;if(full>x.N+1e-8)throw new InvalidOperationException("B11M: HP time exceeded");
            var mg=full>0?Math.Max(.5,full/x.N):1;var rh=x.Th/mg;var rw=tw/mg;
            var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(false,Math.Min(1,(rh+rw)/x.N),eq.HeatingBufferLitres,eq.HeatPumpKilowatts);
            var eh=x.HpH>0?H5056HeatPumpIntervalEquations.CalculateEnergy(x.HpH,f0,sinkH,x.H,pl,1+.2*(1-mg)).DriveEnergyKilowattHours:0;
            var ew=hpW>0?H5056HeatPumpIntervalEquations.CalculateEnergy(hpW,f0,eq.DhwSinkCelsius,x.Wh,pl,1+.2*(1-mg)).DriveEnergyKilowattHours:0;
            var bh=x.Hreq-x.HpH;var bw=x.Wreq-x.HpW;var br=(bh+bw)/eq.BoilerCombinedKilowatts;
            if(br>x.N+1e-8)throw new InvalidOperationException("B11M: boiler time exceeded");
            cells.Add(new(x.H,x.Wh,x.N,x.Hreq,hpW+bw,x.HpH,hpW,bh,bw,x.Ph,x.Pw,rh,rw,br,mg,pl,eh,ew,(days>0&&!Hp(x.H))||!DhwHp(x.Wd,x.Wh)));
        }
        static void Check(double a,double b){if(!double.IsFinite(a)||Math.Abs(a-b)>1e-7)throw new InvalidOperationException("B11M: conservation violation");}
        Check(cells.Sum(x=>x.HpHeating+x.BoilerHeating),qh);Check(cells.Sum(x=>x.HpDhw+x.BoilerDhw),qw);
        foreach(var g in cells.GroupBy(x=>x.Hourly))Check(g.Sum(x=>x.HpDhw+x.BoilerDhw),qw*g.Sum(x=>x.Hours)/hc.Hourly.Length);
        var common=hc.Daily.SequenceEqual(wc.Daily)&&hc.Hourly.SequenceEqual(wc.Hourly);
        return new(new(month,days,meanH,cells),audit,common,cells.Max(x=>(x.HpHeatingRuntime+x.HpDhwRuntime)/x.Hours),cells.Max(x=>x.BoilerRuntime/x.Hours),cells.Max(x=>(x.HpHeatingRuntime+x.HpDhwRuntime+x.BoilerRuntime)/x.Hours));
    }
}
