using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Scoped recirculating zone fan coil. Existing dry/wet coil operators; draw-through fan, fixed
/// on-cycle flows, sensible thermostat and no reheat. Pure trial/receipt, not yet admitted by Calculate.
/// No outside air, primary pumps, piping losses or zone moisture state mutation in this operator.</summary>
public static class FanCoil
{
    public sealed record Definition(string ZoneId,string TerminalId,string FanId,string GeneratorId,
        double RatedCoolingKw,double FanWatts,double DryAirKgPerHour,double DryAirCpKwhKgK,
        double WaterSupplyC,double MinimumApproachK,double ApparatusDewPointC,double BypassFraction,
        VentilationWaterSide.Parameters WaterSide)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public FanCoilHydronicBinding.Branch? Hydronic {get;init;}
    }
    public sealed record Demand(double RoomC,double RoomX,double PressurePa,double SensibleRequestKwh,double MoistureRequestKg,bool Enabled=true);
    public sealed record Receipt(string ZoneId,string TerminalId,string FanId,string GeneratorId,string Regime,
        double ReservedKw,double OnHours,double CoilPeakKw,double CoilKwh,double GrossSensibleKwh,double LatentKwh,
        double FanElectricKwh,double NetSensibleKwh,double CondensateKg,double UnmetSensibleKwh,double UnmetMoistureKg,
        double DryAirKg,double WaterKg,double? WaterReturnC,double? CoilLeavingC,double? SupplyC,double? SupplyX)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public PhysicalDistributionRuntime.Receipt? Distribution {get;init;}
        [System.Text.Json.Serialization.JsonIgnore] public double GeneratorKwh=>Distribution?.GeneratorKwh??CoilKwh;
        [System.Text.Json.Serialization.JsonIgnore] public double GeneratorPeakKw=>Distribution is {} d?d.GeneratorKwh/d.OnHours:CoilPeakKw;
    }
    public sealed record SharedReceipt(string GeneratorId,double NominalKw,double AhuKwh,double AhuReservedKw,
        IReadOnlyList<Receipt> Terminals,double GeneratorCoolingKwh,double CompressorElectricKwh,double RejectionKwh);
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("REF15B4-HF7-HF2B-HOLD: "+why);}
    public static void Validate(Definition d,Demand x)
    {
        Require(new[]{d.ZoneId,d.TerminalId,d.FanId,d.GeneratorId}.All(s=>!string.IsNullOrWhiteSpace(s))&&
            new[]{d.TerminalId,d.FanId,d.GeneratorId}.Distinct(StringComparer.Ordinal).Count()==3,"distinct equipment ownership required");
        var w=d.WaterSide;
        Require(w is not null&&new[]{d.RatedCoolingKw,d.FanWatts,d.DryAirKgPerHour,d.DryAirCpKwhKgK,d.WaterSupplyC,d.MinimumApproachK,d.ApparatusDewPointC,d.BypassFraction,w.UaWPerK,w.WaterMassFlowKgPerHour,w.WaterSpecificHeatKwhPerKgK,x.RoomC,x.RoomX,x.PressurePa,x.SensibleRequestKwh,x.MoistureRequestKg}.All(double.IsFinite)&&
            d.RatedCoolingKw>=0&&d.FanWatts>=0&&d.DryAirKgPerHour>0&&d.DryAirCpKwhKgK>0&&d.WaterSupplyC>=0&&d.WaterSupplyC<=35&&d.MinimumApproachK>0&&d.ApparatusDewPointC>=d.WaterSupplyC+d.MinimumApproachK&&d.ApparatusDewPointC<=45&&d.BypassFraction>=0&&d.BypassFraction<1&&w.UaWPerK>0&&w.WaterMassFlowKgPerHour>0&&w.WaterSpecificHeatKwhPerKgK>0&&x.RoomC>=0&&x.RoomC<=45&&x.RoomX>=0&&x.RoomX<.1&&x.PressurePa>=60000&&x.PressurePa<=110000&&x.SensibleRequestKwh>=0&&x.MoistureRequestKg>=0,"invalid declared terminal or room boundary");
        Require(x.RoomX<=J2.SaturationHumidityRatio(x.RoomC,x.PressurePa)+1e-10,"supersaturated room unsupported");
    }
    public static Receipt Plan(int hour,Definition d,Demand x,double reservedKw)
    {
        Validate(d,x);Require(hour>=0&&double.IsFinite(reservedKw)&&reservedKw>=0,"invalid whole-hour capacity");
        Receipt Off(string mode)=>new(d.ZoneId,d.TerminalId,d.FanId,d.GeneratorId,mode,reservedKw,0,0,0,0,0,0,0,0,x.SensibleRequestKwh,x.MoistureRequestKg,0,0,null,null,null,null);
        if(!x.Enabled||x.SensibleRequestKwh==0||reservedKw==0||d.RatedCoolingKw==0)return Off("Off");
        if(x.RoomC<=d.WaterSupplyC+d.MinimumApproachK)return Off("NoTemperatureHead");
        var dew=J2.DewPointCelsius(x.RoomX,x.PressurePa);
        // Wet contact is independently declared; never reinterpret an unresolved below-dew-point surface as dry.
        if(d.WaterSupplyC<dew&&d.ApparatusDewPointC>=dew)throw new InvalidOperationException("REF15B4-HF7-HF2B-HOLD: unresolved wet contact");
        var passive=new J2.SupplyState(d.TerminalId,hour,x.RoomC,x.RoomX,x.RoomC,x.RoomX,0,false,0,0,0,0,0,0,0,0,"RECIRCULATING_ZONE_FAN_COIL"){FullMoistAirChain=true};
        var b=new J2.DryCoilBoundary(passive,d.DryAirKgPerHour*d.DryAirCpKwhKgK,dew){DryMassKg=d.DryAirKgPerHour,EvaporationKwhKg=2501d/3600,PressurePa=x.PressurePa};
        var c=new CoolingCoil.Binding(d.TerminalId,d.TerminalId+":COIL",d.GeneratorId,0,d.RatedCoolingKw,d.WaterSupplyC,d.MinimumApproachK,"FAN_COIL_PHYSICAL_CONTACT")
        {MoistCoil=new(d.WaterSide,d.ApparatusDewPointC,d.BypassFraction,1e-9)};
        var coilBudget=d.Hydronic is {} hd?FanCoilHydronicBinding.CoilBudget(d,hd,reservedKw):reservedKw;
        if(coilBudget<=0)return Off("NoHydronicCapacity");
        var trial=MoistCoil.Plan(hour,c,b,1,coilBudget);
        var e=trial.Receipt.MoistCoil!;var q=trial.Receipt.DeliveredKwh;var fan=d.FanWatts/1000;
        var net=e.SensibleKwh-fan;
        if(q<=0||net<=0)return Off("NoNetCooling");
        var duty=Math.Min(1,x.SensibleRequestKwh/net);
        Require(double.IsFinite(duty)&&duty>0&&duty<=1,"invalid thermostat duty");
        var t=trial.State.SupplyC;var y=trial.State.SupplyX;
        var supply=t+fan/(d.DryAirKgPerHour*G.MoistCp(d.DryAirCpKwhKgK,y));
        Require(y<=x.RoomX+1e-10&&supply<=x.RoomC+1e-8&&y<=J2.SaturationHumidityRatio(supply,x.PressurePa)+1e-8,"invalid supply state");
        Require(e.Water?.WaterReturnCelsius is double ret&&ret<=x.RoomC-d.MinimumApproachK+1e-8,"water return approach violated");
        var total=q*duty;var sensible=e.SensibleKwh*duty;var latent=e.LatentKwh*duty;var water=e.Water!;
        Require(Math.Abs(total-sensible-latent)<=1e-8&&q<=reservedKw+1e-9&&Math.Abs(d.DryAirKgPerHour*duty*(x.RoomX-y)-e.CondensateKg*duty)<=1e-8,"coil conservation failed");
        return new(d.ZoneId,d.TerminalId,d.FanId,d.GeneratorId,e.Regime,reservedKw,duty,q,total,sensible,latent,fan*duty,net*duty,e.CondensateKg*duty,Math.Max(0,x.SensibleRequestKwh-net*duty),Math.Max(0,x.MoistureRequestKg-e.CondensateKg*duty),d.DryAirKgPerHour*duty,water.WaterMassKg*duty,water.WaterReturnCelsius,t,supply,y)
        {Distribution=d.Hydronic is {} branch?FanCoilHydronicBinding.Settle(d,branch,q,water.WaterReturnCelsius!.Value,duty,reservedKw):null};
    }
    /// <summary>Conservative coincident-peak budget. Existing AHU receipt has first claim;
    /// remaining peak is proportionally reserved among eligible fan coils, without subhour reuse.</summary>
    public static SharedReceipt Dispatch(int hour,string generatorId,double nominalKw,double eer,CoolingCoil.Receipt? ahu,IReadOnlyList<(Definition Terminal,Demand Request)> terminals)
    {
        Require(!string.IsNullOrWhiteSpace(generatorId)&&double.IsFinite(nominalKw)&&nominalKw>0&&double.IsFinite(eer)&&eer>0&&terminals.Count>0,"invalid common chiller");
        Require(terminals.All(t=>t.Terminal.GeneratorId==generatorId)&&terminals.Select(t=>t.Terminal.ZoneId).Distinct(StringComparer.Ordinal).Count()==terminals.Count&&terminals.SelectMany(t=>new[]{t.Terminal.TerminalId,t.Terminal.FanId,t.Terminal.TerminalId+":COIL"}).Distinct(StringComparer.Ordinal).Count()==3*terminals.Count&&terminals.All(t=>t.Terminal.TerminalId+":COIL"!=generatorId),"one terminal per zone and distinct ownership required");
        var aq=ahu?.GeneratorKwh??0;var remaining=ahu?.RemainingGeneratorKw??nominalKw;
        Require(ahu is null||ahu.GeneratorId==generatorId&&ahu.NominalGeneratorKw==nominalKw&&double.IsFinite(aq)&&aq>=0&&double.IsFinite(remaining)&&remaining>=0&&remaining<=nominalKw&&aq<=nominalKw-remaining+1e-8&&terminals.SelectMany(t=>new[]{t.Terminal.TerminalId,t.Terminal.FanId,t.Terminal.TerminalId+":COIL"}).All(id=>id!=ahu.CoilId&&id!=ahu.AhuId),"inconsistent AHU reservation");
        return DispatchReserved(hour,generatorId,nominalKw,eer,aq,remaining,terminals);
    }
    public sealed record AhuGroupBudget(double EnergyKwh,double RemainingKw);
    public static AhuGroupBudget ResolveAhuGroupBudget(string generatorId,double nominalKw,IReadOnlyList<CoolingCoil.Receipt> ahus)
    {
        Require(!string.IsNullOrWhiteSpace(generatorId)&&double.IsFinite(nominalKw)&&nominalKw>0&&ahus.Count>=2&&ahus.Select(a=>a.AhuId).Distinct(StringComparer.Ordinal).Count()==ahus.Count&&ahus.Select(a=>a.CoilId).Distinct(StringComparer.Ordinal).Count()==ahus.Count,"invalid group AHU ownership");
        Require(ahus.All(a=>a.GeneratorId==generatorId&&!string.IsNullOrWhiteSpace(a.AhuId)&&!string.IsNullOrWhiteSpace(a.CoilId)&&a.CoilId!=generatorId&&double.IsFinite(a.NominalGeneratorKw)&&a.NominalGeneratorKw>=0&&double.IsFinite(a.GeneratorKwh)&&a.GeneratorKwh>=0&&a.GeneratorKwh<=a.NominalGeneratorKw+1e-8&&double.IsFinite(a.RemainingGeneratorKw)&&Math.Abs(a.RemainingGeneratorKw-Math.Max(0,a.NominalGeneratorKw-a.GeneratorKwh))<=1e-8),"invalid whole-hour AHU group reservation");
        var q=ahus.Sum(a=>a.GeneratorKwh);Require(ahus.Sum(a=>a.NominalGeneratorKw)<=nominalKw+1e-8&&q<=nominalKw+1e-8,"AHU group exceeds installed chiller");
        return new(q,Math.Max(0,nominalKw-q));
    }
    public static SharedReceipt DispatchGroup(int hour,string generatorId,double nominalKw,double eer,IReadOnlyList<CoolingCoil.Receipt> ahus,IReadOnlyList<(Definition Terminal,Demand Request)> terminals)
    {
        Require(double.IsFinite(eer)&&eer>0&&terminals.Count>0&&terminals.All(t=>t.Terminal.GeneratorId==generatorId)&&terminals.Select(t=>t.Terminal.ZoneId).Distinct(StringComparer.Ordinal).Count()==terminals.Count,"invalid shared fan coil roster");
        var ids=terminals.SelectMany(t=>new[]{t.Terminal.TerminalId,t.Terminal.FanId,t.Terminal.TerminalId+":COIL"}).Concat(ahus.SelectMany(a=>new[]{a.AhuId,a.CoilId})).Append(generatorId).ToArray();
        Require(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate AHU/fan coil physical identity");
        var budget=ResolveAhuGroupBudget(generatorId,nominalKw,ahus);
        return DispatchReserved(hour,generatorId,nominalKw,eer,budget.EnergyKwh,budget.RemainingKw,terminals);
    }
    private static SharedReceipt DispatchReserved(int hour,string generatorId,double nominalKw,double eer,double aq,double remaining,IReadOnlyList<(Definition Terminal,Demand Request)> terminals)
    {
        var ordered=terminals.OrderBy(t=>t.Terminal.ZoneId,StringComparer.Ordinal).ToArray();
        var trial=ordered.Select(t=>Plan(hour,t.Terminal,t.Request,remaining)).ToArray();
        var sum=trial.Sum(t=>t.GeneratorPeakKw);Require(double.IsFinite(sum),"nonfinite aggregate demand");
        var scale=sum>remaining?remaining/sum:1;
        var result=ordered.Select((t,i)=>Plan(hour,t.Terminal,t.Request,trial[i].GeneratorPeakKw*scale)).ToArray();
        var q=aq+result.Sum(t=>t.GeneratorKwh);var peak=nominalKw-remaining+result.Sum(t=>t.GeneratorPeakKw);
        Require(q<=nominalKw+1e-8&&peak<=nominalKw+1e-8,"common chiller capacity exceeded");
        var electricity=q/eer;Require(double.IsFinite(electricity)&&double.IsFinite(q+electricity),"nonfinite chiller ledger");
        return new(generatorId,nominalKw,aq,nominalKw-remaining,result,q,electricity,q+electricity);
    }
}
