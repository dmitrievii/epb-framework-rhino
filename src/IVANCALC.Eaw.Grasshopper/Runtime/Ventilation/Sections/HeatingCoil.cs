using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One ideal dry sensible AHU heating branch on an existing single boiler.
/// No extra generator purchase, water-side hydraulics, latent conditioning or national admission.</summary>
public static class HeatingCoil
{
    public sealed record Binding(string AhuId,string CoilId,string GeneratorId,double TargetSupplyCelsius,
        double MaximumKw,double MinimumApproachK,string Provenance)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public VentilationWaterSide.Parameters? ReheatWaterSide {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HydronicCoil.Declaration? Hydronic {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public MoistAirRuntime.SteamControl? Humidifier {get;init;}
    }
    public sealed record Receipt(string AhuId,string CoilId,string GeneratorId,double RequestedKwh,double DeliveredKwh,
        double AvailableGeneratorKwh,double ReservedRoomDistributionKwh,double WaterSupplyCelsius,double PassiveSupplyCelsius,double ActualSupplyCelsius,double AirCapacityKwhPerK)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public VentilationWaterSide.Receipt? WaterSide {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool IsReheat {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool CalendarOff {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalDistributionRuntime.Receipt? Distribution {get;init;}
        [System.Text.Json.Serialization.JsonIgnore] public double GeneratorKwh=>Distribution?.GeneratorKwh??DeliveredKwh;
    }
    internal static InvalidOperationException Hold(string why)=>new("REF15B4-HF2-HOLD: HF2A "+why);
    internal static bool IsDistrictImport(EawUniversalGenerator g)=>g is {Kind:H5056GeneratorKind.DistrictHeating,Carrier:H5056EnergyCarrier.DistrictHeat,ConversionEfficiency:1,ServesHeating:true,En15316Part4Boiler:null};
    internal static bool SupportsSource(EawUniversalGenerator g)=>g is {Kind:H5056GeneratorKind.Boiler,Carrier:H5056EnergyCarrier.NaturalGas,ServesDhw:false}||(g.ServesDhw&&IsDistrictImport(g));
    // Only the existing direct outlet; no tank, pipe, circulation or recuperated potable gains.
    internal static bool SupportsSharedDhw(EawBuildingSystems s)=>SupportsGroupDirectDhw(s)||SupportsSingletonSharedDhw(s);
    private static bool SupportsGroupDirectDhw(EawBuildingSystems s)=>AhuProfileSources.IsGroupAirOnly(s) && s.Heating.Count==1 && s.Heating[0].Data is {} h && h.ResolvedGenerationPlant is {Control.Mode:"Single",Generators.Count:1} p && p.Generators[0] is {ServesDhw:true} g && IsDistrictImport(g) && s.PhysicalAhuDhwConnections is {} group && group.GeneratorId==g.Id && s.PhysicalProfileSources!.Air!.All(a=>a.ActiveSections?.Heating.GeneratorId==g.Id) && DhwTankSource.ResolveDirect(s,h) is {IndependentGenerator:null,Pipe:null,Circulation:null,Recovery:null};
    private static bool SupportsSingletonSharedDhw(EawBuildingSystems s)=>s.HeatingCoil is {Hydronic:null} c &&
        ((c is {Humidifier:{Evaporative:false},ReheatWaterSide:null} && s.CoolingCoil is null) ||
         (c is {Humidifier:{Evaporative:true},ReheatWaterSide:not null} && s.PhysicalFanCoils is { } fc && fc.Terminals.All(t=>t.Hydronic is not null) && s.CoolingCoil is {MoistCoil:{HeatingChangeover:true}}) ||
         (c is {Humidifier:{Evaporative:false},ReheatWaterSide:not null} && AhuOnlyCoolingBinding.Resolve(s) is not null && s.CoolingCoil is {MoistCoil:{HeatingChangeover:true}})) && s.Heating.Count==1 && s.Heating[0].Data is {} h && h.ResolvedGenerationPlant is {Control.Mode:"Single",Generators.Count:1} p && p.Generators[0] is {ServesDhw:true} g && IsDistrictImport(g) && g.Id==c.GeneratorId && s.PhysicalAhuDhwConnections is not null && DhwTankSource.ResolveDirect(s,h) is {IndependentGenerator:null,Pipe:null,Circulation:null,Recovery:null};
    public static void Validate(EawBuildingSystems s)
    {
        if(s.HeatingCoil is not {} c)return;
        if(!s.PassiveAhuCoupling || s.NativeAirNetworks.Count!=1 || s.NativeAirNetworks[0].AhuId!=c.AhuId ||
            string.IsNullOrWhiteSpace(c.CoilId)||string.IsNullOrWhiteSpace(c.GeneratorId)||string.IsNullOrWhiteSpace(c.Provenance)||
            !double.IsFinite(c.MaximumKw)||c.MaximumKw<0||!double.IsFinite(c.TargetSupplyCelsius)||c.TargetSupplyCelsius<0||c.TargetSupplyCelsius>45||
            !double.IsFinite(c.MinimumApproachK)||c.MinimumApproachK<=0)
            throw Hold("one declared dry sensible AHU coil required");
        if(c.ReheatWaterSide is {} w && (s.CoolingCoil?.MoistCoil?.HeatingChangeover!=true ||
            !new[]{w.UaWPerK,w.WaterMassFlowKgPerHour,w.WaterSpecificHeatKwhPerKgK}.All(double.IsFinite)||w.UaWPerK<=0||w.WaterMassFlowKgPerHour<=0||w.WaterSpecificHeatKwhPerKgK<=0))
            throw Hold("reheat requires wet changeover and valid explicit heating water-side properties");
        if(c.Humidifier is {AtomizationPump:{} pump} hp){if(!hp.Evaporative||!hp.AfterHeating||hp.FeedWaterCelsius is not double feedWater)throw Hold("invalid atomization pump topology");_=pump.NozzleFeedCelsius(feedWater);}
        if(c.Humidifier is {} u && ((s.CoolingCoil?.MoistCoil?.HeatingChangeover!=true && !(s.CoolingCoil is null&&!u.Evaporative))||u.AhuId!=c.AhuId||!u.AfterHeating||u.ZoneControl is not null||u.VerifiedColdPreheat is not null||u.FeedWaterCelsius is not double feed||!double.IsFinite(feed)||feed<0||feed>100||u.MaximumWaterKg is not double mass||!double.IsFinite(mass)||mass<0||!double.IsFinite(u.MaximumElectricKw)||u.MaximumElectricKw<0||(u.Evaporative&&u.MaximumElectricKw!=0)||!double.IsFinite(u.TargetHumidityRatio)||u.TargetHumidityRatio<0||u.TargetHumidityRatio>=.1))throw Hold("invalid sequential humidifier or unsupported topology");
        if(c.Hydronic is {} hd)HydronicCoil.Validate(hd,c.ReheatWaterSide??throw Hold("hydronic heating requires physical water-side coil"),false);
        var owners=s.Heating.Where(h=>h.Data?.ResolvedGenerationPlant?.Generators.Any(g=>g.Id==c.GeneratorId)==true).ToArray();
        if(owners.Length!=1||owners[0].Data?.ResolvedGenerationPlant is not {} p||p.Control.Mode!="Single"||p.Generators.Count!=1||
            p.Generators[0] is not {} g||!SupportsSource(g)||
            !g.ServesHeating||g.ServesDhw&&!SupportsSharedDhw(s)||g.En15316Part4Boiler is not null||g.MinimumSourceOperatingTemperatureCelsius is not null||g.MaximumSinkOperatingTemperatureCelsius is not null||
            p.Control.MinimumOnTimeHours!=0||p.Control.MinimumOffTimeHours!=0||p.Control.TemperatureHysteresisKelvin!=0||
            !owners[0].Data!.ZoneIds.Any(z=>s.NativeAhus.Single().Plant.ZoneIds.Contains(z.Value)))
            throw Hold("existing single constant-efficiency gas boiler or district building-import source with served zone required");
        var ids=s.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators.Select(g=>g.Id))
            .Concat(s.PhysicalDeviceNodes.Select(d=>d.DeviceId)).Concat(DirectCooling.Resolve(s).Values.Select(d=>d.ReceiptId))
            .Concat(DirectCooling.Resolve(s).Values.Where(d=>d.IndoorFanWatts.HasValue).Select(d=>d.FanReceiptId));
        if(s.PhysicalFanCoils is {} fc)ids=ids.Concat(fc.Terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"})).Append(fc.GeneratorId);
        if(ids.Contains(c.CoilId,StringComparer.Ordinal))throw Hold("coil ID collides with existing equipment");
    }
    internal static Receipt PlanWaterSide(int hour,Binding c,J2.DryCoilBoundary b,J2.SupplyState state,Receipt budget,bool coolingRequested,bool dehumidified)
    {
        var w=c.ReheatWaterSide??throw Hold("missing reheat water side");
        var cap=b.DryMassKg*En16798Part51SharedAhu.MoistCp(b.AirCapacityKwhPerK/b.DryMassKg,state.SupplyX);
        // Same downstream heating coil in heating and actual dehumidification; no sensible-only reheat.
        var inlet=c.Hydronic is {} hd?HydronicCoil.HeatingCoilInlet(hd,w,budget.WaterSupplyCelsius):budget.WaterSupplyCelsius;
        var requested=coolingRequested&&!dehumidified?0:VentilationWaterSide.ReheatRequest(b,state,w,c.TargetSupplyCelsius,c.MaximumKw,inlet,c.MinimumApproachK);
        var available=Math.Max(0,budget.AvailableGeneratorKwh-budget.ReservedRoomDistributionKwh);
        var allocation=c.Hydronic is {} hyd?HydronicCoil.Fit(c.CoilId,hyd,w,false,inlet,requested,available,1):null;
        if(allocation?.Distribution is {} r && Math.Abs(r.GeneratorSupplyCelsius-budget.WaterSupplyCelsius)>1e-8)throw Hold("heating circuit does not reconcile with generator supply curve");
        var delivered=allocation?.TerminalKwh??Math.Min(requested,available);
        var water=VentilationWaterSide.Resolve(hour,0,c.CoilId,c.AhuId,1,w,cap,state.ExecutedPostCoolingC!.Value,state.SupplyC,inlet,true,c.MinimumApproachK,delivered);
        return budget with{RequestedKwh=requested,DeliveredKwh=delivered,PassiveSupplyCelsius=state.SupplyC,ActualSupplyCelsius=water.SupplyAirCelsius,AirCapacityKwhPerK=cap,WaterSide=water,IsReheat=dehumidified&&delivered>0,WaterSupplyCelsius=inlet,Distribution=allocation?.Distribution};
    }
    internal static Receipt Plan(Binding c,J2.DryCoilBoundary b,double hours,double generatorAvailableKwh,double distributionReserveKwh,double waterSupplyC,bool allowExactChain=false)
    {
        if(!double.IsFinite(hours)||hours<=0||!double.IsFinite(generatorAvailableKwh)||generatorAvailableKwh<0||!double.IsFinite(distributionReserveKwh)||distributionReserveKwh<0||
            !double.IsFinite(waterSupplyC)||!double.IsFinite(b.SensibleCapacityKwhPerK)||(b.Passive.CalendarOff?b.SensibleCapacityKwhPerK!=0:b.SensibleCapacityKwhPerK<=0)||(b.Passive.FullMoistAirChain&&!allowExactChain))
            throw Hold("unsupported dry air or generator boundary");
        if(b.Passive.CalendarOff)return new(c.AhuId,c.CoilId,c.GeneratorId,0,0,generatorAvailableKwh,distributionReserveKwh,waterSupplyC,b.Passive.SupplyC,b.Passive.SupplyC,0){CalendarOff=true};
        if(b.Passive.PhysicalNightPurge)return new(c.AhuId,c.CoilId,c.GeneratorId,0,0,generatorAvailableKwh,distributionReserveKwh,waterSupplyC,b.Passive.SupplyC,b.Passive.SupplyC,b.SensibleCapacityKwhPerK);
        var requested=Math.Min(c.MaximumKw*hours,CoupledVentilationState.DryHeatingRequest(b,c.TargetSupplyCelsius,waterSupplyC,c.MinimumApproachK));
        var delivered=Math.Min(requested,Math.Max(0,generatorAvailableKwh-distributionReserveKwh));
        return new(c.AhuId,c.CoilId,c.GeneratorId,requested,delivered,generatorAvailableKwh,distributionReserveKwh,waterSupplyC,b.Passive.SupplyC,b.Passive.SupplyC+delivered/b.SensibleCapacityKwhPerK,b.SensibleCapacityKwhPerK);
    }
}
