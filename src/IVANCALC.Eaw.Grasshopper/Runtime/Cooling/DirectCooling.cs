using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Epb.Iso52016;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

// First scoped adapter: separate sensible DX room unit, explicit constant compressor EER.
// Optional cycling indoor fan; not a wet-coil, hydronic or whole-unit/national settlement.
public static class DirectCooling
{
    public sealed record Unit(string ZoneId,string ReceiptId,double CapacityKw,double Eer,PhysicalGenerationPlant Plant)
    {
        public double? IndoorFanWatts {get;init;}
        public double? SharedGeneratorCapacityKw {get;init;}
        public bool DemandDrivenCapacity {get;init;}
        public HydronicCooling.Binding? Hydronic {get;init;}
        public string? ReversibleHeatingGeneratorId => Hydronic?.Physical.ReversibleHeatingGeneratorId;
        public double NetCapacityWatts => CapacityKw*1000-(IndoorFanWatts??0);
        public string FanReceiptId => ReceiptId+":INDOOR_FAN";
    }
    public sealed record Hour(int PreparedHour,string ZoneId,string ReceiptId,double RoomCoolingKwh,double ElectricityKwh,double HeatRejectionKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? GrossCoolingKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public double? IndoorFanElectricityKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? IndoorFanReceiptId {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HydronicCooling.Accepted? Hydronic {get;init;}
        // For shared plants this is an allocation of the single group purchase, not another purchase.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? SharedGeneratorAllocation {get;init;}
    }
    public static IReadOnlyDictionary<string,Unit> Resolve(EawBuildingSystems systems)
    {
        var units=new Dictionary<string,Unit>(StringComparer.Ordinal);
        if(AhuOnlyCoolingBinding.Resolve(systems) is not null)return units;
        if(systems.PhysicalFanCoils is not null)
        {
            if(systems.Cooling.Any(c=>c.Data is {} d&&(d.SharedHydronicCooling is not null||d.HydronicCooling is not null||d.HydronicCompressorEer is not null||d.DxCompressorEer is not null||d.DxIndoorFanWatts is not null||d.FrozenEn15316Part2Emission is not null)))throw Hold("competing fan coil and dry/DX owner");
            // The fan coil group is consumed only by the explicit same-hour wet-terminal route.
            return units;
        }
        foreach(var entry in systems.Cooling.Where(c=>!c.IsPlaceholder))
        {
            var d=entry.Data??throw Hold("missing typed cooling definition");
            if(d.SharedHydronicCooling is not null)
            {
                foreach(var u in SharedCooling.Bind(d))if(!units.TryAdd(u.ZoneId,u))throw Hold("duplicate cooling owner");
                continue;
            }
            if(d.HydronicCompressorEer is not null)d=HydronicAuthoring.Project(d);
            if(d.HydronicCooling is not null)
            {
                var h=HydronicCooling.Bind(d);var hz=d.ZoneIds[0].Value;
                if(!units.TryAdd(hz,new(hz,d.Generator.Machine.Id,d.Generator.RatedCapacityKilowatts,d.Generator.DeclaredEerOrCop!.Value,h.Snapshot.Plants.Single().Plant){Hydronic=h}))throw Hold("duplicate cooling owner");
                continue;
            }
            if(d.DxIndoorFanWatts is double fan && (d.DxCompressorEer is null||!double.IsFinite(fan)||fan<0||fan>=d.Generator.RatedCapacityKilowatts*1000))throw Hold("invalid indoor fan rating");
            if(d.DxCompressorEer is double declared) d=ProjectDeclaredCompressor(d,declared);
            var c=d.CoreDefinition;var g=d.Generator;
            if(!d.SourceInputsClosed || !g.SourceInputsClosed || !c.SourceInputsClosed || c.DistributionEfficiency!=1 || c.EmissionEfficiency!=1 || c.AuxiliaryFraction!=0 || g.RejectionSystemId is not null || g.Machine.UseNormativeDefaults || g.Machine.SystemKind!=g.SystemKind || g.Machine.NominalCoolingCapacityKilowatts!=g.RatedCapacityKilowatts || g.Machine.DeclaredEnergyEfficiencyRatio!=g.DeclaredEerOrCop || d.ZoneIds.Count!=1 || !d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds) || d.Distribution is not null || d.Storage is not null || d.RltLink is not null || d.FrozenEn15316Part2Emission is not null ||
               c.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression || g.SystemKind!=c.SystemKind || c.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion || c.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly ||
               c.FinalEnergyCarrier!=H5050EnergyCarrier.Electricity || g.FinalEnergyCarrier!=c.FinalEnergyCarrier || c.UseNormativeGenerationDefaults || c.GeneratorMachines is {Count:>0} || c.CapacityResolutionMode!=H5058CoolingCapacityResolutionMode.Declared ||
               c.StaticPumpCircuit is not null || c.RltPumpCircuit is not null || c.StaticCoolingPumpEnergyRatio!=0 || c.RltCoolingPumpEnergyRatio!=0 || c.RltCoolingMedium!=H5058RltCoolingMediumKind.None || c.AnnexBSharedHeatGeneratorId is not null ||
               c.HeatRejectionKind!=H5058HeatRejectionKind.None || c.RoomFanKind!=H5058RoomFanKind.None || c.CoolingOperatingTimeKind!=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled ||
               !double.IsFinite(g.RatedCapacityKilowatts) || g.RatedCapacityKilowatts<=0 || g.RatedCapacityKilowatts!=c.NominalCoolingCapacityKilowatts || g.DeclaredEerOrCop is not double eer || !double.IsFinite(eer) || eer<=0 || eer!=c.GenerationEnergyEfficiencyRatio)
                throw Hold("only independently owned single-zone direct expansion with matching declared capacity/EER and no additional physical equipment is admitted");
            var zone=d.ZoneIds[0].Value;
            if(string.IsNullOrWhiteSpace(zone)||string.IsNullOrWhiteSpace(g.Machine.Id))throw Hold("missing source identity");
            // Legacy machine IDs (e.g. PRESET) are local aliases, not globally unique hardware serials.
            var id="REF15B4:DX:"+Uri.EscapeDataString(zone)+":"+Uri.EscapeDataString(g.Machine.Id);
            var source="MODEL:REF15B4:DECLARED_CONSTANT_DX_COMPRESSOR";
            var p=new PhysicalGenerationPlant(new[]{new PhysicalGenerator(id,GeneratorTechnology.Chiller,GeneratorService.Cooling,null,new GeneratorPerformance(GeneratorPerformanceMethod.Constant,g.RatedCapacityKilowatts,eer,null,GeneratorEnergyBoundary.CompressorOnly,source))},GeneratorArrangement.Independent,GeneratorDispatchStrategy.CapacityBased,source);
            GenerationPlantValidator.Validate(p);
            if(!units.TryAdd(zone,new(zone,id,g.RatedCapacityKilowatts,eer,p){IndoorFanWatts=d.DxIndoorFanWatts}))throw Hold("duplicate cooling owner");
        }
        if(units.Values.Any(u=>u.SharedGeneratorCapacityKw.HasValue))
        {
            if(units.Values.Any(u=>!u.SharedGeneratorCapacityKw.HasValue)||units.Values.Select(u=>u.ReceiptId).Distinct(StringComparer.Ordinal).Count()!=1||systems.Cooling.Count(x=>!x.IsPlaceholder)!=1)throw Hold("one shared cooling plant only");
        }
        else if(units.Values.Any(u=>u.Hydronic is not null)&&units.Count!=1)throw Hold("hydronic admission is limited to one independent cooling unit");
        ReversibleHeatPumpBinding.Validate(systems,units);
        return units;
    }
    private static EawCoolingSystemData ProjectDeclaredCompressor(EawCoolingSystemData d,double eer)
    {
        var c=d.CoreDefinition;var g=d.Generator;
        if(!double.IsFinite(eer)||eer<=0||!d.SourceInputsClosed||!c.SourceInputsClosed||!g.SourceInputsClosed||d.ZoneIds.Count!=1||!d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds)||
           c.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression||!c.UseNormativeGenerationDefaults||!g.Machine.UseNormativeDefaults||g.DeclaredEerOrCop is not null||g.Machine.DeclaredEnergyEfficiencyRatio is not null||g.Machine.SystemKind!=g.SystemKind||g.SystemKind!=c.SystemKind||g.FinalEnergyCarrier!=c.FinalEnergyCarrier||c.FinalEnergyCarrier!=H5050EnergyCarrier.Electricity||
           c.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly||c.StaticCoolingSystem!=H5058StaticCoolingSystemKind.DirectExpansion||c.CapacityResolutionMode!=H5058CoolingCapacityResolutionMode.Declared||
           !double.IsFinite(g.RatedCapacityKilowatts)||g.RatedCapacityKilowatts<=0||c.NominalCoolingCapacityKilowatts!=g.RatedCapacityKilowatts||g.Machine.NominalCoolingCapacityKilowatts!=g.RatedCapacityKilowatts||
           c.GeneratorMachines is {Count:>0}||c.StaticPumpCircuit is not null||c.RltPumpCircuit is not null||c.StaticCoolingPumpEnergyRatio!=0||c.RltCoolingPumpEnergyRatio!=0||c.RltCoolingMedium!=H5058RltCoolingMediumKind.None||c.AnnexBSharedHeatGeneratorId is not null||
           c.HeatRejectionKind!=H5058HeatRejectionKind.None||g.RejectionSystemId is not (null or "None")||d.Distribution is not null||d.Storage is not null||d.RltLink is not null||d.FrozenEn15316Part2Emission is not null||c.CoolingOperatingTimeKind!=H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled)
            throw Hold("declared compressor-only mode conflicts with installed topology");
        // A projection for the explicitly selected compressor-only boundary, not a rewrite of H5058 data.
        var hourly=c with{GenerationEnergyEfficiencyRatio=eer,UseNormativeGenerationDefaults=false,DistributionEfficiency=1,EmissionEfficiency=1,AuxiliaryFraction=0,RoomFanKind=H5058RoomFanKind.None};
        return d with{CoreDefinition=hourly,Generator=g with{DeclaredEerOrCop=eer,RejectionSystemId=null,Machine=g.Machine with{DeclaredEnergyEfficiencyRatio=eer,UseNormativeDefaults=false}}};
    }
    public static double BoundWatts(Unit unit,double terminalWatts)=>unit.Hydronic is null?Math.Min(terminalWatts,unit.NetCapacityWatts):throw Hold("hydronic capacity requires an hourly hydraulic probe");
    public static Hour Settle(Unit unit,int hour,double dt,double outdoor,double acceptedWatts,double terminalWatts)
    {
        if(unit.Hydronic is not null)throw Hold("hydronic unit requires frozen operating point");
        if(!double.IsFinite(dt)||dt<=0||!double.IsFinite(acceptedWatts)||acceptedWatts<0||!double.IsFinite(terminalWatts)||terminalWatts<0||acceptedWatts>BoundWatts(unit,terminalWatts)+1e-5)throw Hold("accepted cooling exceeds physical limit");
        // Constant performance has no sink-temperature dependence. Zero is an unused argument, not a water setpoint.
        // Constant rated fan, cycling with compressor. Its heat enters the room air;
        // solve net = gross - fan analytically before dispatch (no post-solve heat addition).
        var grossWatts=acceptedWatts*(unit.CapacityKw*1000/unit.NetCapacityWatts);
        var r=GeneratorHourlyDispatcher.Step(unit.Plant,new(dt,outdoor,0,grossWatts/1000,0,0,0,0));var u=r.Units.Single();
        var fanKwh=(unit.IndoorFanWatts??0)*dt/1000*(grossWatts/(unit.CapacityKw*1000));
        var net=u.CoolingKwh-fanKwh;
        if(Math.Abs(net-acceptedWatts*dt/1000)>1e-7||Math.Abs(u.HeatRejectionKwh-u.CoolingKwh-u.CarrierInputKwh)>1e-7)throw Hold("cooling first law or unmet accepted load");
        return new Hour(hour,unit.ZoneId,unit.ReceiptId,net,u.CarrierInputKwh,u.HeatRejectionKwh){GrossCoolingKwh=unit.IndoorFanWatts.HasValue?u.CoolingKwh:null,IndoorFanElectricityKwh=unit.IndoorFanWatts.HasValue?fanKwh:null,IndoorFanReceiptId=unit.IndoorFanWatts.HasValue?unit.FanReceiptId:null};
    }
    public static void Verify(IReadOnlyList<Hour> rows,IVANCALC.Epb.Core.Building.EpbThermalBalanceResult thermal,EawIso52016HourlyMaterialization mat,IReadOnlyDictionary<string,Unit> units)
    {
        var steps=mat.InputsByZoneId.Values.First().Boundary.Count;
        if(rows.Count!=steps*units.Count)throw Hold("incomplete cooling calendar");
        var map=rows.ToDictionary(x=>(x.ZoneId,x.PreparedHour));
        foreach(var zone in mat.InputsByZoneId.Keys)
        {
            var loads=thermal.Zones.Single(z=>z.ZoneId==zone).Hourly!.SignedLoadWatts;
            for(int h=0;h<steps;h++)
            {
                var expected=Math.Max(0,-loads[h])*mat.InputsByZoneId[zone].Boundary.DurationSeconds[h]/3600000d;
                if(units.TryGetValue(zone,out var unit))
                {
                    if(unit.Hydronic is {} hydro)
                    {
                        if(!map.TryGetValue((zone,h),out var hr)||hr.Hydronic is not {} hy||hr.ReceiptId!=unit.ReceiptId||Math.Abs(hr.RoomCoolingKwh-expected)>1e-7||expected>hy.AvailableRoomKwh+1e-7||Math.Abs(hr.ElectricityKwh-hy.GeneratorCoolingKwh/unit.Eer)>1e-7||Math.Abs(hr.HeatRejectionKwh-hy.GeneratorCoolingKwh-hr.ElectricityKwh)>1e-7||hy.PumpId!=hydro.Physical.Distribution.Circulator.Id||Math.Abs(hy.Distribution?.ResidualKwh(true)??0)>1e-7||Math.Abs((hy.Distribution?.TerminalKwh??0)-expected)>1e-7||Math.Abs((hy.Distribution?.GeneratorKwh??0)-hy.GeneratorCoolingKwh)>1e-7||Math.Abs((hy.Distribution?.PumpElectricKwh??0)-hy.PumpElectricityKwh)>1e-7)throw Hold("hydronic receipt differs from accepted thermal vector");
                        continue;
                    }
                    var gross=expected*(unit.CapacityKw*1000/unit.NetCapacityWatts);var fan=gross-expected;
                    if(!map.TryGetValue((zone,h),out var r)||r.ReceiptId!=unit.ReceiptId||Math.Abs(r.RoomCoolingKwh-expected)>1e-7||Math.Abs(r.ElectricityKwh-gross/unit.Eer)>1e-7||Math.Abs(r.HeatRejectionKwh-gross-r.ElectricityKwh)>1e-7||
                       unit.IndoorFanWatts.HasValue&&(r.IndoorFanReceiptId!=unit.FanReceiptId||r.GrossCoolingKwh is null||r.IndoorFanElectricityKwh is null||Math.Abs(r.GrossCoolingKwh.Value-gross)>1e-7||Math.Abs(r.IndoorFanElectricityKwh.Value-fan)>1e-7))throw Hold("cooling receipt differs from accepted thermal vector");
                }
                else if(expected>1e-7)throw Hold("unowned cooling");
            }
        }
    }
    private static InvalidOperationException Hold(string text)=>new("REF15B4-DX-HOLD: "+text);
}
