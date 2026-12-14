using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Source admission only: passive Stage J2 air treatment and independent room DX/heating.
/// No coil dispatch, invented airflow, active frost energy, or national settlement.</summary>
public static class PassiveAhu
{
    // Stage J uses previous accepted air to compute the unique causal boundary.
    // Keep that boundary immutable during room-plant load iteration; commit once.
    internal sealed class CausalPreview(EawIso52016MultizoneTransaction inner):IIso52016IterativeMultizoneHourSource
    {
        private Iso52016MultizoneHourPreview? pending;
        private IReadOnlyDictionary<string,double>? predecessor;
        private int next;
        internal void BindBeforeSupply(Action<int,double,VentilationHourlyCouplingAdapter> treatment)=>inner.BindBeforeSupply(treatment);
        public Iso52016CoupledHourSettings CoupledSettings {get;}=new();
        public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
        {
            if(hour!=next||pending is not null)throw Hold("duplicate causal airflow preview");
            predecessor=previousAirCelsius.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
            return pending=inner.Preview(hour,previousAirCelsius);
        }
        public Iso52016MultizoneHourPreview PreviewCandidate(int hour,IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,IReadOnlyDictionary<string,double> provisionalAirCelsius,IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
                        => hour==next&&iteration>=1&&pending is not null&&Matches(previousAcceptedAirCelsius)?pending:throw Hold("missing or changed pending causal airflow preview");
        internal void RefreshTreatment(int hour,IReadOnlyDictionary<string,double> previous,Action<VentilationHourlyCouplingAdapter> treatment)
        {
            if(hour!=next||pending is null||!Matches(previous))throw Hold("invalid pending treatment refresh");
            pending=inner.RefreshPendingTreatment(hour,previous,treatment);
        }
        private bool Matches(IReadOnlyDictionary<string,double> previous)=>predecessor is not null&&predecessor.Count==previous.Count&&predecessor.All(x=>previous.TryGetValue(x.Key,out var v)&&v==x.Value);
        internal double PreviousFanCoilZoneHumidityRatio(string zone)=>inner.PreviousFanCoilZoneHumidityRatio(zone);
        internal double FanCoilPressurePa(int hour,string zone)=>inner.FanCoilPressurePa(hour,zone);
        internal double PreviewFanCoilHumidityRatio(int hour,string zone,double kg)=>inner.PreviewFanCoilHumidityRatio(hour,zone,kg);
        public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
            =>CommitAcceptedHourWithFanCoils(hour,previousAirCelsius,accepted,null);
        internal void CommitAcceptedHourWithFanCoils(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,Iso52016UnifiedMultizoneMatrix.HourResult accepted,IReadOnlyDictionary<string,double>? condensate)
        {
            if(hour!=next||pending is null||!Matches(previousAirCelsius))throw Hold("missing causal airflow commit");
            if(condensate is null)inner.CommitAcceptedHour(hour,previousAirCelsius,accepted);
            else inner.CommitAcceptedHourWithMoisture(hour,previousAirCelsius,accepted,null,condensate);
            pending=null;predecessor=null;next++;
        }
    }
    static InvalidOperationException Hold(string why)=>new("REF15B4-HF2-HOLD: "+why);
    public static void Validate(EawModel model,EawIso52016HourlyMaterialization mat)
    {
        var s=model.Systems??throw Hold("missing systems");
        var group=AhuProfileSources.IsGroupAirOnly(s);
        if((!s.PassiveAhuCoupling && !group) || s.NativeAirNetworks.Count==0 || s.NativeAhus.Count==0 || s.HourlySourceCouplingLinks.Count==0 ||
            s.HourlyC4HydronicBoundaries.Count>0 || s.AhuHeatingCircuitBindings.Count>0 || s.AhuConditioningClaims.Count>0 ||
            s.DeviceH5050Bindings.Count>0 || s.NativeDeviceBindings.Count>0 || s.PhysicalDeviceNodes.Any(d=>d.Owner!="VENTILATION" || d.HasNativeBinding) ||
            s.FrozenLuminaires.Count>0 || model.NativeJ3AhuElectricalPostings.Count>0 || model.NativeJ4UnifiedVentilationPostings.Count>0 ||
            model.NativeJ6ConditioningSourceHours.Count>0 || model.NativeJ6ExistingCarrierMonths.Count>0 ||
            model.HvacGraph is not null || model.PhysicalResearchOnly || model.PhysicalEquipmentSnapshot is not null ||
            s.StaticEnvironmentalEquipment is not null || s.StaticHydronicEquipment is not null || (s.PhysicalProfileSources is not null && !AhuProfileSources.IsOrdinaryAirOnly(s)) || model.NativeIso7730Coupling is not null || model.NativeEn15193Lighting is not null ||
            model.NativeJ6ZoneSurfacePhaseChangeByZoneId.Count>0 || model.NativeJ6InitialSurfaceLiquidFilmKgByZoneId.Count>0 || model.RequiresHourlyTerminals ||
            (!HeatingCoil.SupportsSharedDhw(s) && (s.Dhw.Any(d=>!d.IsPlaceholder) || s.Heating.Any(h=>h.Data is not {} d || d.Dhw is not null || d.Storage is not null || d.ResolvedHourlyStorage is not null ||
                d.ResolvedGenerationPlant is not {} p || p.Generators.Any(g=>g.ServesDhw)))))
            throw Hold("requires exclusive frozen room heating and DX, without active AHU/other service or national owner");
        if(group) _=AhuSourceRegistry.ValidateResolved(s,mat.InputsByZoneId.Keys.ToArray());
        else HeatingCoil.Validate(s);
        if(s.HeatingCoil is not null && mat.ResolvedModel.BuildingModel.Zones.Select(z=>z.BuildingId).Distinct(StringComparer.Ordinal).Count()!=1)
            throw Hold("HF2A one building only");
        var sources=model.NativeEn16798Part51AirNetworkHourSourcesByAhuId;
        if(!sources.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(s.NativeAirNetworks.Select(n=>n.AhuId)) ||
            sources.Values.Any(y=>y.Count!=mat.InputsByZoneId.Values.First().AnnualHours || y.Any(x=>!x.PassiveAirTreatment || x.HeatingCoilKwh!=0 ||
            x.FrostElectricKwh!=0 || x.HeatRecoveryAuxiliaryKwh!=0 || x.ControlElectricKwh!=0 || x.SteamHumidifier ||
            x.OutdoorPreconditionedC!=x.OutdoorAmbientC || x.InterzoneAir.Count!=0)))
            throw Hold("explicit passive air treatment with no unbound auxiliary or coil energy required");
        foreach(var a in s.NativeAhus)
        {
            var hours=sources[a.Plant.AhuId];
            if(a.Plant.PredictiveFrost is {} frost)
            {
                E4E3D3RecoveryFrost.Validate(frost);
                if(!a.Plant.RecoveryLiquidDrainVerified || hours.Any(x=>!x.FullMoistAirChain || x.MoistureRecoveryEfficiency!=0 || x.ExecuteVerifiedFrostBypass || x.RecoveryControl is not (En16798Part51SharedAhu.HeatRecoveryControl.Uncontrolled or En16798Part51SharedAhu.HeatRecoveryControl.Bypassed)))
                    throw Hold("predictive frost requires verified drainage, exact sensible recovery, and a single frost control authority");
            }
            foreach(var x in hours.Where(x=>x.ExecuteVerifiedFrostBypass)) _=J2.ResolveRecoveryControl(a,x);
        }
        if((group||s.CoolingCoil?.MoistCoil is not null||s.HeatingCoil?.Humidifier is not null) &&
            (sources.Values.Any(y=>y.Any(x=>!x.FullMoistAirChain || x.OutdoorAmbientX!=x.OutdoorPreconditionedX)) ||
             mat.InputsByZoneId.Values.Any(i=>i.Boundary.DurationSeconds.Any(d=>d!=3600))))
            throw Hold("HF2C requires exact moist-air sources and whole hourly steps");
        var dx=DirectCooling.Resolve(s);
        var rltOnly=AhuOnlyCoolingBinding.Resolve(s);
        if(!group)CoolingCoil.Validate(s,dx);
        if(s.PhysicalFanCoils is null && ((dx.Count==0 && rltOnly is null && !(s.HeatingCoil?.Humidifier is {Evaporative:false} && s.CoolingCoil is null)) || (s.CoolingCoil is null&&dx.Values.Any(u=>u.Hydronic is not null || u.SharedGeneratorCapacityKw.HasValue)) ||
            !dx.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(mat.InputsByZoneId.Where(z=>z.Value.Zone.MaximumCoolingPowerWatts!=0).Select(z=>z.Key))))
            throw Hold("exact independent DX roster required; hydronic and wet cooling not admitted");
        if(s.PhysicalFanCoils is {} fc&&((!group&&s.CoolingCoil?.MoistCoil is null)||dx.Count!=0||!fc.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(mat.InputsByZoneId.Keys)||fc.Terminals.Any(t=>mat.InputsByZoneId[t.ZoneId].Zone.MaximumCoolingPowerWatts!=1000*t.RatedCoolingKw||mat.InputsByZoneId[t.ZoneId].Zone.CoolingEmissionConvectiveFraction!=1)||mat.InputsByZoneId.Values.Any(i=>i.Boundary.DurationSeconds.Any(d=>d!=3600))))throw Hold("exact whole-hour fan coil roster and wet AHU required");
        var fanNodes=s.NativeAirNetworks.SelectMany(n=>n.Fans.Select(f=>(Node:n.AhuId+"|"+f.Id,Zones:n.Nodes.Where(z=>z.ZoneId is not null).Select(z=>z.ZoneId!).ToHashSet(StringComparer.Ordinal)))).ToArray();
        var fans=s.PhysicalDeviceNodes;
        if(fans.Count!=fanNodes.Length || fans.Select(f=>f.EquipmentNodeId).Distinct(StringComparer.Ordinal).Count()!=fans.Count ||
            fans.Any(f=>f.UnitCount!=1 || !fanNodes.Any(n=>n.Node==f.EquipmentNodeId && n.Zones.SetEquals(f.ZoneIds))))
            throw Hold("exact frozen AHU fan device/zone roster required");
        foreach(var f in fans)f.Validate();
        var ids=fans.Select(f=>f.DeviceId).Concat(s.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators.Select(g=>g.Id)))
            .Concat(dx.Values.Select(u=>u.ReceiptId)).Concat(dx.Values.Where(u=>u.IndoorFanWatts.HasValue).Select(u=>u.FanReceiptId)).ToArray();
        if(s.CoolingCoil is not null)
            ids=fans.Select(f=>f.DeviceId).Concat(s.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators.Select(g=>g.Id)))
                .Concat(dx.Values.Select(u=>u.ReceiptId).Distinct(StringComparer.Ordinal)).Concat(dx.Values.Select(u=>u.Hydronic!.Physical.Distribution.Circulator.Id)).ToArray();
        if(s.HeatingCoil?.Humidifier is {} u)ids=ids.Append(u.AhuId+(u.AtomizationPump is null?":Humidifier":":HumidifierPump")).ToArray();
        ids=ids.Concat(s.NativeAhus.Where(a=>a.Plant.PredictiveFrost is not null).Select(a=>a.Plant.AhuId+":RecoveryDefrost")).ToArray();
        if(s.HeatingCoil?.Hydronic is not null||s.CoolingCoil?.Hydronic is not null)
        {
            ids=ids.Concat(HydronicCoil.Ids(s.HeatingCoil?.Hydronic)).Concat(HydronicCoil.Ids(s.CoolingCoil?.Hydronic))
                .Concat(dx.Values.Where(u=>u.Hydronic is not null).SelectMany(u=>new[]{u.Hydronic!.Physical.CircuitId,u.Hydronic.Physical.TerminalId,u.Hydronic.Physical.Distribution.Supply.Id,u.Hydronic.Physical.Distribution.Return.Id})).ToArray();
            if(s.HeatingCoil is {} hc)ids=ids.Append(hc.CoilId).ToArray();
            if(s.CoolingCoil is {} cc)ids=ids.Append(cc.CoilId).ToArray();
        }
        if(rltOnly is not null)ids=ids.Append(rltOnly.GeneratorId).ToArray();
        if(s.PhysicalFanCoils is {} fcs)ids=ids.Concat(fcs.Terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"})).Append(fcs.GeneratorId).ToArray();
        if(s.HeatingCoil?.Humidifier is {AtomizationPump:not null} hp){
            var pumpId=hp.AhuId+":HumidifierPump";
            if(s.PhysicalFanCoils?.Terminals.SelectMany(t=>HydronicCoil.Ids(t.Hydronic?.Circuit)).Contains(pumpId)==true||
               s.HourlySourceCouplingLinks.Any(l=>l.SharedHydraulicNetwork?.PumpDeviceId==pumpId)||
               s.Dhw.Any(d=>d.Data?.ResolvedHourlyDirectDhw?.Circulation?.PumpId==pumpId||d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator?.Id==pumpId))
                throw Hold("atomization pump duplicates another physical device");
        }
        if(ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)throw Hold("duplicate physical device identity");
    }
    public sealed record ZoneAirHour(int PreparedHour,int YearHour,string ZoneId,double SupplyM3H,double ExtractM3H,
        double IncomingMassKgH,double OutgoingMassKgH,double MechanicalHWattsPerKelvin,double UncontrolledHWattsPerKelvin,
        double EquivalentHWattsPerKelvin,double SupplyC,double OutdoorC,double EquivalentSupplyC);
    // Group receipt reconciliation shares the same Stage C terminal air audit,
    // with an exact owner roster and one physical chiller. No national posting.
    private static void VerifyGroup(EawBuildingSystems s,EawIso52016HourlyMaterialization mat,EpbThermalBalanceResult thermal,SameHourPlantSource plant,J2 air)
    {
        var group=AhuSourceRegistry.ValidateResolved(s,mat.InputsByZoneId.Keys.ToArray())??throw Hold("missing group roster");
        var first=mat.InputsByZoneId.Values.First();var count=first.Boundary.Count;
        var ids=group.Branches.Select(x=>x.AhuId).ToHashSet(StringComparer.Ordinal);
        var nodes=s.PhysicalDeviceNodes.Select(f=>f.EquipmentNodeId).ToHashSet(StringComparer.Ordinal);
        var rows=plant.AcceptedHours;var cold=plant.AcceptedSharedCooling;
        if(rows.Count!=count||cold.Count!=count||plant.AcceptedCooling.Count!=0||first.Boundary.DurationSeconds.Any(x=>x!=3600))throw Hold("incomplete group plant calendar or competing room cooling source");
        var zones=thermal.Zones.ToDictionary(z=>z.ZoneId,StringComparer.Ordinal);
        bool Eq(double a,double b,double tol=1e-8)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=tol;
        for(int h=0;h<count;h++)
        {
            var r=air.Completed[h];var heat=rows[h];var cool=cold[h];
            if(heat.PreparedHour!=h||cool.PreparedHour!=h||r.PreparedStep!=h||r.YearHour!=(h-first.InitializationHours+first.AnnualHours)%first.AnnualHours||heat.AhuHeatingCoil is not null||cool.AhuCoolingCoil is not null||heat.AhuHeatingCoils is not {} hs||cool.AhuCoolingCoils is not {} cs||hs.Count!=ids.Count||cs.Count!=ids.Count||!ids.SetEquals(hs.Select(x=>x.AhuId))||!ids.SetEquals(cs.Select(x=>x.AhuId))||!ids.SetEquals(r.SupplyByAhu.Keys)||!ids.SetEquals(r.ThermalByAhu.Keys)||!nodes.SetEquals(r.FanElectricityByDeviceKwh.Keys)||r.FanElectricityByDeviceKwh.Values.Any(x=>!double.IsFinite(x)||x<0)||!Eq(r.FanElectricKwh,r.FanElectricityByDeviceKwh.Values.Sum())||!Eq(r.AuxiliaryElectricKwh,0))throw Hold("group calendar or physical receipt roster mismatch at "+h);
            if(!Eq(r.CoilHeatingKwh,hs.Sum(x=>x.DeliveredKwh))||!Eq(r.CoilCoolingKwh,cs.Sum(x=>x.DeliveredKwh)))throw Hold("group air useful energy mismatch at "+h);
            foreach(var b in group.Branches)
            {
                var hc=hs.Single(x=>x.AhuId==b.AhuId);var cc=cs.Single(x=>x.AhuId==b.AhuId);var a=r.SupplyByAhu[b.AhuId];var t=r.ThermalByAhu[b.AhuId];
                if(hc.CoilId!=b.Heating.CoilId||hc.GeneratorId!=group.HeatingGeneratorId||cc.CoilId!=b.Cooling.CoilId||cc.GeneratorId!=group.Cooling.GeneratorId||hc.CalendarOff!=a.CalendarOff||!Eq(hc.DeliveredKwh,a.HeatingCoilKwh)||!Eq(hc.DeliveredKwh,t.HeatingUsefulKwh)||!Eq(cc.DeliveredKwh,a.CoolingCoilKwh)||!Eq(cc.DeliveredKwh,t.CoolingUsefulKwh)||hc.DeliveredKwh>1e-8&&cc.DeliveredKwh>1e-8||!Eq(t.SteamHumidificationUsefulKwh,0)||!Eq(t.EvaporativeHumidityHeatKwh,0)||!Eq(a.SupplyC,hc.DeliveredKwh>0?hc.ActualSupplyCelsius:cc.ActualSupplyCelsius))throw Hold("group AHU heating/cooling owner or supply mismatch: "+b.AhuId+":"+h);
                if(cc.MoistCoil is not {} wet||!Eq(wet.SensibleKwh+wet.LatentKwh,cc.DeliveredKwh)||!Eq(wet.Water?.ResidualKwh??0,0)||!Eq(wet.CondensateKg,t.CoolingCondensateKg)||!Eq(wet.SupplyX,a.SupplyX,1e-10))throw Hold("group wet coil mismatch: "+b.AhuId+":"+h);
                if(a.CalendarOff)
                {
                    if(wet.Regime!="CalendarOff"||r.MoistAirByAhu.ContainsKey(b.AhuId)||!Eq(cc.GeneratorKwh,0)||!Eq(hc.GeneratorKwh,0)||!Eq(wet.CondensateKg,0)||cc.Distribution is not null)throw Hold("group calendar off receipt mismatch");
                }
                else if(!r.MoistAirByAhu.TryGetValue(b.AhuId,out var mb)||!Eq(mb.CondensateKg,wet.CondensateKg)||!Eq(mb.CoolingKwh,cc.DeliveredKwh)||!Eq(mb.EnergyResidualKwh,0,1e-7)||!Eq(mb.VaporResidualKg,0,1e-7))throw Hold("group moist air first law mismatch");
                if((cc.Distribution is not null)!=(b.Cooling.Hydronic is not null&&cc.DeliveredKwh>0)||cc.Distribution is {} d&&(!Eq(d.TerminalKwh,cc.DeliveredKwh)||!Eq(d.ResidualKwh(true),0)))throw Hold("group cooling distribution mismatch");
            }
            var ahu=cs.Sum(x=>x.GeneratorKwh);var room=0d;
            if(s.PhysicalFanCoils is {} fc)
            {
                var f=cool.FanCoils??throw Hold("missing group fan coil receipts");
                if(f.GeneratorId!=fc.GeneratorId||f.NominalKw!=fc.NominalKw||f.Terminals.Count!=fc.Terminals.Count||f.Terminals.Select(t=>t.ZoneId).Distinct(StringComparer.Ordinal).Count()!=fc.Terminals.Count||!Eq(f.AhuKwh,ahu)||f.AhuReservedKw+f.Terminals.Sum(t=>t.GeneratorPeakKw)>f.NominalKw+1e-8||!Eq(f.GeneratorCoolingKwh,cool.GeneratorCoolingKwh)||!Eq(f.CompressorElectricKwh,cool.CompressorElectricityKwh)||!Eq(f.RejectionKwh,cool.RejectionKwh))throw Hold("group fan coil common ledger mismatch");
                foreach(var t in f.Terminals)
                {
                    var def=fc.Terminals.SingleOrDefault(x=>x.ZoneId==t.ZoneId)??throw Hold("foreign fan coil owner");
                    if(t.TerminalId!=def.TerminalId||t.FanId!=def.FanId||t.GeneratorId!=def.GeneratorId||!Eq(t.NetSensibleKwh,Math.Max(0,-zones[t.ZoneId].Hourly!.SignedLoadWatts[h])/1000)||!Eq(t.GrossSensibleKwh-t.FanElectricKwh,t.NetSensibleKwh)||!Eq(t.CoilKwh,t.GrossSensibleKwh+t.LatentKwh)||r.FanCoilCondensateByZoneKg is null||!r.FanCoilCondensateByZoneKg.TryGetValue(t.ZoneId,out var kg)||!Eq(kg,t.CondensateKg,1e-10)||!cool.BranchGeneratorKwh.TryGetValue(t.ZoneId,out var kwh)||!Eq(kwh,t.GeneratorKwh))throw Hold("group fan coil thermal/vapor receipt mismatch");
                    room+=t.GeneratorKwh;
                }
            }
            else if(cool.FanCoils is not null||cool.BranchGeneratorKwh.Count!=0||zones.Values.Any(z=>z.Hourly!.SignedLoadWatts[h]<-1e-8))throw Hold("unowned group room cooling");
            if(cool.GeneratorId!=group.Cooling.GeneratorId||cool.NominalKw!=group.Cooling.NominalKw||cool.DurationHours!=1||cool.GeneratorCoolingKwh>cool.NominalKw+1e-8||!Eq(cool.GeneratorCoolingKwh,ahu+room)||!Eq(cool.CompressorElectricityKwh,cool.GeneratorCoolingKwh/group.Cooling.Eer)||!Eq(cool.RejectionKwh,cool.GeneratorCoolingKwh+cool.CompressorElectricityKwh))throw Hold("group chiller first law or rating mismatch");
        }
    }
    public static IReadOnlyList<ZoneAirHour> Verify(EawModel model,EawIso52016HourlyMaterialization mat,EpbThermalBalanceResult thermal,
        SameHourPlantSource? plant,J2? air,long acceptedFanDeviceHours,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>>? boundaries)
    {
        var s=model.Systems!;var first=mat.InputsByZoneId.Values.First();var count=first.Boundary.Count;
        if(plant is null || air is null || air.Completed.Count!=count || acceptedFanDeviceHours!=(long)count*(s.PhysicalDeviceNodes.Count+s.NativeAhus.Count(a=>a.Plant.PredictiveFrost is not null)+(s.HeatingCoil?.Humidifier is {Evaporative:false} or {AtomizationPump:not null}?1:0)))
            throw Hold("incomplete committed heating/cooling/fan calendar");
        if(boundaries is null||!boundaries.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(mat.InputsByZoneId.Keys)||boundaries.Values.Any(v=>v.Count!=count))
            throw Hold("missing accepted terminal airflow calendar");
        var terminalRows=new List<ZoneAirHour>(count*boundaries.Count);
        foreach(var (zone,rows) in boundaries)
        for(int h=0;h<count;h++)
        {
            var b=rows[h];var f=b.Airflow;var year=(h-first.InitializationHours+first.AnnualHours)%first.AnnualHours;
            if(f.ZoneId!=zone||f.Hour!=year||Math.Abs(f.TotalIncomingMassKgH-f.TotalOutgoingMassKgH)>1e-4||
                Math.Abs(b.EquivalentHWattsPerKelvin-b.MechanicalHWattsPerKelvin-b.UncontrolledHWattsPerKelvin)>1e-8||
                Math.Abs(b.EquivalentHWattsPerKelvin*b.EquivalentSupplyTemperatureC-b.MechanicalHWattsPerKelvin*b.MechanicalSupplyTemperatureC-b.UncontrolledHWattsPerKelvin*b.OutdoorTemperatureC)>1e-7)
                throw Hold("terminal airflow mass or sensible boundary mismatch at "+zone+":"+h);
            terminalRows.Add(new(h,year,zone,f.MechanicalSupplyM3H,f.MechanicalExtractM3H,f.TotalIncomingMassKgH,f.TotalOutgoingMassKgH,
                b.MechanicalHWattsPerKelvin,b.UncontrolledHWattsPerKelvin,b.EquivalentHWattsPerKelvin,b.MechanicalSupplyTemperatureC,b.OutdoorTemperatureC,b.EquivalentSupplyTemperatureC));
        }
        if(AhuSourceRegistry.Present(s.PhysicalProfileSources))
        {
            VerifyGroup(s,mat,thermal,plant,air);
            return terminalRows.AsReadOnly();
        }
        if(s.PhysicalFanCoils is null)DirectCooling.Verify(plant.AcceptedCooling,thermal,mat,DirectCooling.Resolve(s));
        else if(plant.AcceptedCooling.Count!=0)throw Hold("fan coil may not also settle a dry room terminal");
        var nodes=s.PhysicalDeviceNodes.Select(f=>f.EquipmentNodeId).ToHashSet(StringComparer.Ordinal);
        var coilRows=plant.AcceptedHours.Where(x=>x.AhuHeatingCoil is not null).ToDictionary(x=>x.PreparedHour);
        if(coilRows.Count!=(s.HeatingCoil is null?0:count))throw Hold("HF2A coil receipt calendar");
        var rltOnly=AhuOnlyCoolingBinding.Resolve(s);
        var coolRows=plant.AcceptedSharedCooling.ToDictionary(x=>x.PreparedHour);
        if(coolRows.Count!=(s.CoolingCoil is null?0:count))throw Hold("HF2B shared cooling receipt calendar");
        for(int h=0;h<count;h++)
        {
            var r=air.Completed[h];
            foreach(var a in s.NativeAhus.Where(a=>a.Plant.PredictiveFrost is not null))
            {
                var id=a.Plant.AhuId; var b=r.MoistAirByAhu[id]; var f=b.Frost??throw Hold("missing predictive frost receipt");
                var before=h==0?E4E3D3RecoveryFrost.Empty:air.Completed[h-1].MoistAirByAhu[id].Frost!.After;
                if(f.Before!=before || Math.Abs(f.After.Kg-f.Before.Kg-f.DepositedKg+f.MeltwaterKg)>1e-8 || Math.Abs(f.After.EnthalpyKwh-f.Before.EnthalpyKwh-f.DepositedEnthalpyKwh-f.DefrostElectricKwh)>1e-8 || f.DefrostElectricKwh<0 || f.DefrostElectricKwh>a.Plant.PredictiveFrost!.ElectricDefrostKw*first.Boundary.DurationSeconds[h]/3600+1e-8 || Math.Abs(f.DefrostElectricKwh-r.SupplyByAhu[id].DefrostElectricKwh)>1e-8 || Math.Abs(b.EnergyResidualKwh)>1e-7 || Math.Abs(b.VaporResidualKg)>1e-7)
                    throw Hold("predictive frost inventory or electricity receipt mismatch");
            }
            var humidifier=s.HeatingCoil?.Humidifier;
            var humidified=humidifier is not null&&r.SupplyByAhu[humidifier.AhuId].HumidifierAfterHeating;
            if(humidified){var u=humidifier!;var t=r.ThermalByAhu[u.AhuId];var a=r.MoistAirByAhu[u.AhuId];var v=r.SupplyByAhu[u.AhuId];if(t.CoolingUsefulKwh!=0||t.HumidifierWaterKg>u.MaximumWaterKg!.Value+1e-8||t.SteamHumidificationUsefulKwh>u.MaximumElectricKw+1e-8||v.SupplyX>u.TargetHumidityRatio+1e-10||Math.Abs(a.AddedWaterKg-t.HumidifierWaterKg)>1e-8||Math.Abs(a.SteamElectricKwh-t.SteamHumidificationUsefulKwh)>1e-8||Math.Abs(a.EnergyResidualKwh)>1e-7||Math.Abs(a.VaporResidualKg)>1e-7)throw Hold("sequential humidifier mass or energy receipt mismatch");}
            if(humidifier is {AtomizationPump:{} pumpSpec}){
                var v=r.SupplyByAhu[humidifier.AhuId]; var expected=pumpSpec.Execute(humidifier.FeedWaterCelsius!.Value,v.HumidifierWaterKg);
                if(v.AtomizationPump is {} actual){if(actual!=expected||v.CalendarOff||v.PhysicalNightPurge)throw Hold("atomization receipt mismatch");}
                else if(v.HumidifierWaterKg!=0)throw Hold("missing atomization receipt");
            }
            var group=coolRows.GetValueOrDefault(h);var cool=group?.AhuCoolingCoil;
            var coil=coilRows.GetValueOrDefault(h)?.AhuHeatingCoil;
            if(s.HeatingCoil?.Hydronic is not null && ((coil?.DeliveredKwh>0)!=(coil?.Distribution is not null)))throw Hold("missing or unexpected heating hydronic receipt");
            if(s.CoolingCoil?.Hydronic is not null && ((cool?.DeliveredKwh>0)!=(cool?.Distribution is not null)))throw Hold("missing or unexpected cooling hydronic receipt");
            if(coil?.Distribution is {} hd && (Math.Abs(hd.TerminalKwh-coil.DeliveredKwh)>1e-8||Math.Abs(hd.ResidualKwh(false))>1e-8))throw Hold("heating hydronic balance");
            if(cool?.Distribution is {} cd && (Math.Abs(cd.TerminalKwh-cool.DeliveredKwh)>1e-8||Math.Abs(cd.ResidualKwh(true))>1e-8))throw Hold("cooling hydronic balance");
            if((coil?.DeliveredKwh??0)>0 && (cool?.DeliveredKwh??0)>0 && (s.HeatingCoil?.ReheatWaterSide is null||coil!.IsReheat!=true||!(cool!.MoistCoil?.CondensateKg>1e-10)))throw Hold("concurrent heating and cooling requires explicitly enabled actual dehumidification reheat");
            if(coil?.WaterSide is {} water && (Math.Abs(water.ResidualKwh)>1e-8||Math.Abs(water.SignedKwh-coil.DeliveredKwh)>1e-8||!humidified&&Math.Abs(r.SupplyByAhu[coil.AhuId].SupplyC-coil.ActualSupplyCelsius)>1e-8))throw Hold("heating water / air receipt mismatch");
            if(s.PhysicalFanCoils is {} fcs)
            {
                var f=group?.FanCoils??throw Hold("missing accepted fan coil settlement");
                if(f.GeneratorId!=fcs.GeneratorId||f.NominalKw!=fcs.NominalKw||f.Terminals.Count!=fcs.Terminals.Count||f.AhuReservedKw+f.Terminals.Sum(t=>t.GeneratorPeakKw)>f.NominalKw+1e-8||Math.Abs(f.GeneratorCoolingKwh-f.AhuKwh-f.Terminals.Sum(t=>t.GeneratorKwh))>1e-8||Math.Abs(f.CompressorElectricKwh-f.GeneratorCoolingKwh/fcs.Eer)>1e-8||Math.Abs(f.RejectionKwh-f.GeneratorCoolingKwh-f.CompressorElectricKwh)>1e-8)throw Hold("fan coil common ledger mismatch");
                foreach(var t in f.Terminals){var expected=Math.Max(0,-thermal.Zones.Single(z=>z.ZoneId==t.ZoneId).Hourly!.SignedLoadWatts[h])/1000;
                    if(fcs.Terminals.Single(d=>d.ZoneId==t.ZoneId).Hydronic is {} hb&&((t.CoilKwh>0)!=(t.Distribution is not null)||t.Distribution is {} dr&&(Math.Abs(dr.TerminalKwh-t.CoilKwh)>1e-8||Math.Abs(dr.ResidualKwh(true))>1e-8||Math.Abs(dr.GeneratorSupplyCelsius-hb.HeaderSupplyC)>1e-8)))throw Hold("fan coil distribution receipt mismatch");
                    if(Math.Abs(t.NetSensibleKwh-expected)>1e-8||Math.Abs(t.GrossSensibleKwh-t.FanElectricKwh-t.NetSensibleKwh)>1e-8||Math.Abs(t.CoilKwh-t.GrossSensibleKwh-t.LatentKwh)>1e-8||r.FanCoilCondensateByZoneKg is null||!r.FanCoilCondensateByZoneKg.TryGetValue(t.ZoneId,out var kg)||Math.Abs(kg-t.CondensateKg)>1e-10)throw Hold("fan coil thermal/vapor receipt mismatch");}
            }
            if(rltOnly is not null){if(group is null||cool is null)throw Hold("missing RLT-only settlement");var expected=AhuOnlyCoolingBinding.Settle(rltOnly,h,first.Boundary.DurationSeconds[h]/3600d,cool);if(group.GeneratorId!=expected.GeneratorId||group.NominalKw!=expected.NominalKw||group.DurationHours!=expected.DurationHours||group.GeneratorCoolingKwh!=expected.GeneratorCoolingKwh||group.CompressorElectricityKwh!=expected.CompressorElectricityKwh||group.RejectionKwh!=expected.RejectionKwh||group.BranchGeneratorKwh.Count!=0)throw Hold("RLT-only accepted generator balance");}
            if(group is not null&&(cool is null||(rltOnly is null&&group.FanCoils is null&&(group.DynamicAllocation is null||group.DynamicAllocation.BranchCapacityKw.Values.Sum()>cool.RemainingGeneratorKw+1e-10))||
                Math.Abs(group.GeneratorCoolingKwh-group.BranchGeneratorKwh.Values.Sum()-cool.GeneratorKwh)>1e-8||
                !r.SupplyByAhu.TryGetValue(cool.AhuId,out var cs)||(!humidified&&(coil?.DeliveredKwh??0)==0&&Math.Abs(cs.SupplyC-cool.ActualSupplyCelsius)>1e-8)||Math.Abs(cs.CoolingCoilKwh-cool.DeliveredKwh)>1e-8||Math.Abs(r.ThermalByAhu[cool.AhuId].CoolingUsefulKwh-cool.DeliveredKwh)>1e-8))throw Hold("HF2B coil / air / common generator receipt mismatch");
            // Stage J2 intentionally has no flowing moist-air balance in the OFF state.
            // Require a physically empty coil receipt rather than fabricating a zero-flow balance.
            if(cool?.MoistCoil is {Regime:"CalendarOff"} off)
            {
                if(!r.SupplyByAhu[cool.AhuId].CalendarOff||r.MoistAirByAhu.ContainsKey(cool.AhuId)||cool.RequestedKwh!=0||cool.DeliveredKwh!=0||cool.GeneratorKwh!=0||cool.Distribution is not null||cool.AirCapacityKwhPerK!=0||cool.RemainingGeneratorKw!=cool.NominalGeneratorKw||off.CondensateKg!=0||off.SensibleKwh!=0||off.LatentKwh!=0||off.Water is not null||off.SupplyX!=r.SupplyByAhu[cool.AhuId].SupplyX||r.ThermalByAhu[cool.AhuId].CoolingCondensateKg!=0)
                    throw Hold("HF2C invalid calendar OFF cooling receipt");
            }
            else if(cool?.MoistCoil is {} wet &&
                (!r.MoistAirByAhu.TryGetValue(cool.AhuId,out var mb)||
                 Math.Abs(mb.CondensateKg-wet.CondensateKg)>1e-8||Math.Abs(mb.CoolingKwh-cool.DeliveredKwh)>1e-8||
                 !humidified&&Math.Abs(r.SupplyByAhu[cool.AhuId].SupplyX-wet.SupplyX)>1e-10||
                 Math.Abs(r.ThermalByAhu[cool.AhuId].CoolingCondensateKg-wet.CondensateKg)>1e-8||
                 Math.Abs(wet.SensibleKwh+wet.LatentKwh-cool.DeliveredKwh)>1e-8||
                 Math.Abs(wet.Water?.ResidualKwh??0)>1e-8))throw Hold("HF2C wet air, water and generator receipt mismatch");
            if(coil is not null && (!r.SupplyByAhu.TryGetValue(coil.AhuId,out var supply)||coil.CalendarOff!=supply.CalendarOff||(!humidified&&(cool?.DeliveredKwh??0)==0&&Math.Abs(supply.SupplyC-coil.ActualSupplyCelsius)>1e-8)||Math.Abs(supply.HeatingCoilKwh-coil.DeliveredKwh)>1e-8||Math.Abs(r.ThermalByAhu[coil.AhuId].HeatingUsefulKwh-coil.DeliveredKwh)>1e-8))
                throw Hold("HF2A coil / air receipt mismatch");
            if(r.PreparedStep!=h || r.YearHour!=(h-first.InitializationHours+first.AnnualHours)%first.AnnualHours ||
                !nodes.SetEquals(r.FanElectricityByDeviceKwh.Keys) || r.FanElectricityByDeviceKwh.Values.Any(x=>!double.IsFinite(x)||x<0) ||
                Math.Abs(r.FanElectricKwh-r.FanElectricityByDeviceKwh.Values.Sum())>1e-8 ||
                Math.Abs(r.CoilHeatingKwh-(coil?.DeliveredKwh??0))>1e-8 || Math.Abs(r.CoilCoolingKwh-(cool?.DeliveredKwh??0))>1e-8 || Math.Abs(r.AuxiliaryElectricKwh-r.SupplyByAhu.Values.Sum(v=>v.DefrostElectricKwh+(v.AtomizationPump?.ElectricKwh??0)))>1e-8 ||
                r.ThermalByAhu.Values.Any(x=>(!humidified||x.AhuId!=humidifier!.AhuId)&&(Math.Abs(x.SteamHumidificationUsefulKwh)>1e-8 || Math.Abs(x.EvaporativeHumidityHeatKwh)>1e-8)))
                throw Hold("unowned active air treatment or fan receipt mismatch at hour "+h);
        }
        return terminalRows.AsReadOnly();
    }
}
