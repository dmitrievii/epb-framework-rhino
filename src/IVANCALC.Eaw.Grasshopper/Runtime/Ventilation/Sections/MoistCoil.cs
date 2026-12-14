using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Exact moist-air contact model and existing dry epsilon-NTU operator on the HF2B shared chiller.
/// Water-side energy/flow only; no coil pump, primary hydraulics, reheat or national admission.</summary>
public static class MoistCoil
{
    public sealed record Definition(VentilationWaterSide.Parameters WaterSide,double ApparatusDewPointCelsius,double BypassFraction,double TargetHumidityRatio)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool HeatingChangeover {get;init;}
    }
    public sealed record Evidence(string Regime,double SupplyX,double CondensateKg,double SensibleKwh,double LatentKwh,VentilationWaterSide.Receipt? Water);
    public sealed record Trial(CoolingCoil.Receipt Receipt,J2.SupplyState State);
    private static InvalidOperationException Hold(string why)=>new("REF15B4-HF2-HOLD: HF2C "+why);
    public static void Validate(CoolingCoil.Binding c)
    {
        var p=c.MoistCoil??throw Hold("missing moist coil definition");var w=p.WaterSide;
        if(w is null||!new[]{w.UaWPerK,w.WaterMassFlowKgPerHour,w.WaterSpecificHeatKwhPerKgK,p.ApparatusDewPointCelsius,p.BypassFraction,p.TargetHumidityRatio}.All(double.IsFinite)||
           w.UaWPerK<=0||w.WaterMassFlowKgPerHour<=0||w.WaterSpecificHeatKwhPerKgK<=0||p.ApparatusDewPointCelsius<0||p.ApparatusDewPointCelsius>45||p.ApparatusDewPointCelsius<c.WaterSupplyCelsius+c.MinimumApproachK||p.BypassFraction<0||p.BypassFraction>=1||p.TargetHumidityRatio<=0||p.TargetHumidityRatio>=.1)
            throw Hold("invalid declared wet contact or water-side parameters");
    }
    public static Trial Plan(int hour,CoolingCoil.Binding c,J2.DryCoilBoundary b,double hours,double generatorKw)
    {
        if(!double.IsFinite(generatorKw)||generatorKw<=0)throw Hold("positive nominal generator power required");
        var initial=PlanCore(hour,c,b,hours,generatorKw);
        if(b.Passive.CalendarOff||b.Passive.PhysicalNightPurge||c.Hydronic is not {} hd)return initial;
        var allocation=HydronicCoil.Fit(c.CoilId,hd,c.MoistCoil!.WaterSide,true,c.WaterSupplyCelsius,initial.Receipt.DeliveredKwh,generatorKw*hours,hours);
        var final=allocation.TerminalKwh==initial.Receipt.DeliveredKwh?initial:PlanCore(hour,c,b,hours,allocation.TerminalKwh/hours);
        return final with{Receipt=final.Receipt with{RequestedKwh=initial.Receipt.RequestedKwh,NominalGeneratorKw=generatorKw,RemainingGeneratorKw=Math.Max(0,generatorKw-(allocation.Distribution?.GeneratorKwh??0)/hours),Distribution=allocation.Distribution}};
    }
    private static Trial PlanCore(int hour,CoolingCoil.Binding c,J2.DryCoilBoundary b,double hours,double generatorKw)
    {
        Validate(c);var p=c.MoistCoil!;
        if(hours!=1||!b.Passive.FullMoistAirChain||!double.IsFinite(generatorKw)||generatorKw<0||!double.IsFinite(b.SensibleCapacityKwhPerK)||!double.IsFinite(b.DewPointC))throw Hold("whole-hour exact moist-air boundary required");
        if(b.Passive.CalendarOff)
        {
            var off=b.Passive;
            if(off.PhysicalNightPurge||b.AirCapacityKwhPerK!=0||b.DryMassKg!=0||off.CoolingCoilKwh!=0||off.HeatingCoilKwh!=0||off.HumidifierWaterKg!=0||off.RecoverySensibleKwh!=0||off.RecoveryMoistureKg!=0||off.AuxiliaryElectricKwh!=0||off.DefrostElectricKwh!=0||off.HumidifierPreheatElectricKwh!=0)throw Hold("inconsistent calendar OFF boundary");
            // Preserve the passive OFF state exactly; no contact, water flow, pump or coil energy.
            return new(new(c.AhuId,c.CoilId,c.GeneratorId,0,0,generatorKw,generatorKw,c.WaterSupplyCelsius,b.DewPointC,false,off.SupplyC,off.SupplyC,0){MoistCoil=new("CalendarOff",off.SupplyX,0,0,0,null)},off);
        }
        if(b.Passive.PhysicalNightPurge)
        {
            var purge=b.Passive;
            if(b.SensibleCapacityKwhPerK<=0||!double.IsFinite(b.DryMassKg)||b.DryMassKg<=0||purge.CoolingCoilKwh!=0||purge.HeatingCoilKwh!=0||purge.HumidifierWaterKg!=0||purge.RecoverySensibleKwh!=0||purge.RecoveryMoistureKg!=0||purge.AuxiliaryElectricKwh!=0||purge.DefrostElectricKwh!=0||purge.HumidifierPreheatElectricKwh!=0||purge.Ground is not null||purge.ExecutedRecoveryControl is not (null or IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu.HeatRecoveryControl.Bypassed))throw Hold("inconsistent night purge boundary");
            // Ventilation with bypass: no cooling duty, condensate, pump or capacity reservation.
            return new(new(c.AhuId,c.CoilId,c.GeneratorId,0,0,generatorKw,generatorKw,c.WaterSupplyCelsius,b.DewPointC,false,purge.SupplyC,purge.SupplyC,b.SensibleCapacityKwhPerK){MoistCoil=new("NightPurge",purge.SupplyX,0,0,0,null)},purge);
        }
        if(b.SensibleCapacityKwhPerK<=0)throw Hold("positive active flow required");
        var control=new CoupledHourlySolver.CoilControl(c.AhuId,c.CoilId,GeneratorService.Cooling,c.TargetSupplyCelsius,c.WaterSupplyCelsius,c.MaximumKw,MinimumApproachK:c.MinimumApproachK){WaterSide=p.WaterSide};
        var wet=new MoistAirRuntime.WetParameters(p.ApparatusDewPointCelsius,p.BypassFraction,p.TargetHumidityRatio){FullEnthalpy=true};
        var requested=0d;var delivered=0d;var condensate=0d;var sensible=0d;var latent=0d;var locked=false;var regime="Off";var state=b.Passive;
        VentilationWaterSide.Receipt? water=null;
        if(c.MaximumKw>0 && c.WaterSupplyCelsius>=b.DewPointC)
        {
            requested=Math.Min(c.MaximumKw,Math.Min(CoupledVentilationState.DryCoolingRequest(b,c.TargetSupplyCelsius,c.WaterSupplyCelsius,c.MinimumApproachK),VentilationWaterSide.AvailableKw(p.WaterSide,b.SensibleCapacityKwhPerK,b.Passive.MixedC,c.WaterSupplyCelsius,false,c.MinimumApproachK)));
            delivered=Math.Min(requested,generatorKw);
            if(delivered>0){water=VentilationWaterSide.Resolve(hour,0,c.CoilId,c.AhuId,hours,p.WaterSide,b.SensibleCapacityKwhPerK,b.Passive.MixedC,b.Passive.SupplyC,c.WaterSupplyCelsius,false,c.MinimumApproachK,delivered);state=b.Passive with{SupplyC=water.SupplyAirCelsius,CoolingCoilKwh=delivered,ExecutedPostCoolingC=water.AirLeavingCelsius,ExecutedPostCoolingX=b.Passive.MixedX};sensible=delivered;regime="Dry";}
        }
        else if(c.MaximumKw>0 && p.ApparatusDewPointCelsius<b.DewPointC && p.ApparatusDewPointCelsius<b.Passive.MixedC)
        {
            requested=MoistAirRuntime.WetRequest(b,control,wet);delivered=Math.Min(requested,generatorKw);
            if(delivered>0){var w=MoistAirRuntime.WetResolve(hour,0,b,control,wet,delivered);state=w.State;water=w.Water;condensate=w.CondensateKg;sensible=w.SensibleKwh;latent=w.LatentKwh;regime="Wet";}
        }
        else if(c.MaximumKw>0 && c.WaterSupplyCelsius<b.DewPointC){locked=true;regime="UnresolvedContact";}
        // Explicit post-coil coordinates for zero delivery preserve exact-chain reconstruction.
        if(delivered==0)state=b.Passive with{ExecutedPostCoolingC=b.Passive.MixedC,ExecutedPostCoolingX=b.Passive.MixedX};
        return new(new(c.AhuId,c.CoilId,c.GeneratorId,requested,delivered,generatorKw,generatorKw-delivered,c.WaterSupplyCelsius,b.DewPointC,locked,b.Passive.SupplyC,state.SupplyC,b.SensibleCapacityKwhPerK){MoistCoil=new(regime,state.SupplyX,condensate,sensible,latent,water)},state);
    }
}
