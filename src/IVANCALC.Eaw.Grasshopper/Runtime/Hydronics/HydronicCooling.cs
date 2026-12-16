using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Scoped accepted-hour adapter for an independently owned, dry radiant cooling circuit.
/// Uses the existing R7H4B/R7H6 operators; fixed external ambient and explicit dew-point bound.
/// Probe is pure; settlement scales the same on-cycle operating point, not a second dispatch.</summary>
public static class HydronicCooling
{
    public sealed record Declaration(string CircuitId,string TerminalId,double SupplyCelsius,double MinimumSupplyCelsius,double MaximumSupplyCelsius,
        double DewPointUpperBoundCelsius,double DewPointMarginKelvin,double RatedTerminalKw,double RatedMeanDeltaKelvin,double RatedWaterDeltaKelvin,
        double Exponent,double WaterCapacityKwhM3K,PhysicalDistributionRuntime.Boundary Distribution,string DewPointEvidence)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? ReversibleHeatingGeneratorId {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? RecoveryZoneId {get;init;}
    }
    public sealed record Probe(double DurationHours,double RoomCelsius,double DewPointCelsius,double SelectedSupplyCelsius,bool DewPointLimited,double AvailableRoomKwh,double GeneratorKwh,double CompressorKwh,double RejectionKwh,PhysicalDistributionRuntime.Receipt? Distribution)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? ReservationLimited {get;init;}
    }
    public sealed record Accepted(double AvailableRoomKwh,double RoomCelsius,double DewPointCelsius,double SelectedSupplyCelsius,bool DewPointLimited,double RoomCoolingKwh,double GeneratorCoolingKwh,double CompressorElectricityKwh,double RejectionKwh,double PumpElectricityKwh,string PumpId,PhysicalDistributionRuntime.Receipt? Distribution)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public CoolingRecovery.Receipt? Recovery {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public bool? ReservationLimited {get;init;}
    }
    static void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException("REF15B4-HF1A-HOLD: "+msg);}
    public sealed record Binding(Declaration Physical,EquipmentAdmission.Snapshot Snapshot);
    public static Binding Bind(EawCoolingSystemData d)
    {
        var p=d.HydronicCooling??throw new InvalidOperationException("HF1A missing declaration");
        Require(d.ZoneIds.Count==1&&d.SharedHydronicCooling is null,"one dedicated circuit required");
        return BindNetwork(d,p,d.ZoneIds[0].Value,CanonicalEquipment.CoolingNameplate(d));
    }

    // A branch reserves a power budget. The installed machine and national
    // definition are never cloned or resized to the reserved power.
    internal static Binding BindReservation(EawCoolingSystemData d,SharedCooling.Branch branch)
    {
        var installed=CanonicalEquipment.CoolingNameplate(d);
        Require(d.SharedHydronicCooling is {} shared&&shared.Branches.Count(b=>ReferenceEquals(b,branch))==1&&
            d.ZoneIds.Any(z=>z.Value==branch.ZoneId)&&branch.ReservedGeneratorKw>0&&branch.ReservedGeneratorKw<=installed&&
            d.HydronicCooling is null,"unbound or invalid cooling reservation");
        return BindNetwork(d,branch.Physical,branch.ZoneId,branch.ReservedGeneratorKw);
    }

    private static Binding BindNetwork(EawCoolingSystemData d,Declaration p,string zoneId,double capacity)
    {
        Validate(p);var g=d.Generator;var c=d.CoreDefinition;
        Require(d.SourceInputsClosed&&g.SourceInputsClosed&&c.SourceInputsClosed&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.Storage is null&&d.RltLink is null&&d.Distribution is null&&d.FrozenEn15316Part2Emission is null&&
            c.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&g.SystemKind==c.SystemKind&&g.Machine.SystemKind==g.SystemKind&&(c.StaticCoolingSystem is H5058StaticCoolingSystemKind.CoolingCeiling16_18 or H5058StaticCoolingSystemKind.ActivatedSlab18_20)&&c.CoolingTopology==H5058CoolingTopology.StaticOrDecentralOnly&&
            c.FinalEnergyCarrier==H5050EnergyCarrier.Electricity&&g.FinalEnergyCarrier==c.FinalEnergyCarrier&&c.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.Declared&&!c.UseNormativeGenerationDefaults&&!g.Machine.UseNormativeDefaults&&c.GeneratorMachines is not {Count:>0}&&c.AnnexBSharedHeatGeneratorId is null&&
            c.StaticPumpCircuit is null&&c.RltPumpCircuit is null&&c.StaticCoolingPumpEnergyRatio==0&&c.RltCoolingPumpEnergyRatio==0&&c.RltCoolingMedium==H5058RltCoolingMediumKind.None&&c.HeatRejectionKind==H5058HeatRejectionKind.None&&g.RejectionSystemId is null&&c.RoomFanKind==H5058RoomFanKind.None&&c.DistributionEfficiency==1&&c.EmissionEfficiency==1&&c.AuxiliaryFraction==0&&c.CoolingOperatingTimeKind==H5058CoolingOperatingTimeKind.FullyAutomaticDemandControlled,"competing or unsupported installed topology");
        Require(g.DeclaredEerOrCop is double e&&double.IsFinite(e)&&e>0&&e==c.GenerationEnergyEfficiencyRatio&&e==g.Machine.DeclaredEnergyEfficiencyRatio,"missing or inconsistent chiller rating");
        Require(p.RecoveryZoneId is null||p.RecoveryZoneId==zoneId&&p.ReversibleHeatingGeneratorId is null,"recovery requires the served zone and a dedicated chiller");
        var id=g.Machine.Id;var ids=new[]{id,p.CircuitId,p.TerminalId,p.Distribution.Supply.Id,p.Distribution.Return.Id,p.Distribution.Circulator.Id};Require(ids.All(x=>!string.IsNullOrWhiteSpace(x))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"conflicting device identity");
        var plant=new PhysicalGenerationPlant([new PhysicalGenerator(id,GeneratorTechnology.Chiller,GeneratorService.Cooling,null,new(GeneratorPerformanceMethod.Constant,capacity,g.DeclaredEerOrCop,null,GeneratorEnergyBoundary.CompressorOnly,"MODEL:REF15B4HF1A:DECLARED_CHILLER")){CoolingCircuitIds=[p.CircuitId]}],GeneratorArrangement.Independent,GeneratorDispatchStrategy.CapacityBased,"MODEL:REF15B4HF1A");
        var graph=new MultiEmitterAuthoring.Graph([new(p.CircuitId,p.CircuitId,"Cooling",p.SupplyCelsius,p.SupplyCelsius+p.RatedWaterDeltaKelvin)],[]);
        var snapshot=EquipmentAdmission.Inspect(graph,new([],[]),[new EquipmentAdmission.SetPlant("HF1A:"+zoneId,plant)],null,[],[],"REF15B4HF1A");
        Require(snapshot.Issues.Length==0,"invalid existing R7H4 plant graph: "+string.Join(";",snapshot.Issues));return new(p,snapshot);
    }
    public static void Validate(Declaration p)
    {
        Require(new[]{p.SupplyCelsius,p.MinimumSupplyCelsius,p.MaximumSupplyCelsius,p.DewPointUpperBoundCelsius,p.DewPointMarginKelvin,p.RatedTerminalKw,p.RatedMeanDeltaKelvin,p.RatedWaterDeltaKelvin,p.Exponent,p.WaterCapacityKwhM3K}.All(double.IsFinite)&&p.MinimumSupplyCelsius>=0&&p.MinimumSupplyCelsius<=p.SupplyCelsius&&p.SupplyCelsius<=p.MaximumSupplyCelsius&&p.DewPointMarginKelvin>=0&&p.RatedTerminalKw>0&&p.RatedWaterDeltaKelvin>0&&p.RatedMeanDeltaKelvin>p.RatedWaterDeltaKelvin/2&&p.Exponent>0&&p.WaterCapacityKwhM3K>0&&!string.IsNullOrWhiteSpace(p.DewPointEvidence),"invalid water rating or missing explicit dew-point authority");
        var locations=new[]{p.Distribution.Supply.Location,p.Distribution.Return.Location,p.Distribution.Circulator.Location};
        Require(p.Distribution.ColdPipesProtected,"explicit cold pipe protection required");
        if(p.RecoveryZoneId is null){PhysicalDistributionRuntime.Validate(p.Distribution);Require(locations.All(a=>a.ZoneId is null),"external distribution requires external ambient");}
        else{Require(!string.IsNullOrWhiteSpace(p.RecoveryZoneId)&&locations.All(a=>a.ZoneId==p.RecoveryZoneId&&a.ExternalCelsius is null),"one explicitly located zone, no competing ambient source");PhysicalDistributionRuntime.ValidateBoundary(p.Distribution,true);}
        var ids=new[]{p.CircuitId,p.TerminalId,p.Distribution.Supply.Id,p.Distribution.Return.Id,p.Distribution.Circulator.Id};Require(ids.All(x=>!string.IsNullOrWhiteSpace(x))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"unique device identities required");
    }
    public static Probe Preview(EquipmentAdmission.Snapshot snapshot,Declaration p,double dt,double outside,double room,double ceilingWatts)
    {
        Validate(p);Require(snapshot.Issues.Length==0&&snapshot.Storage is null,"unresolved graph or storage");
        var generators=snapshot.Plants.SelectMany(x=>x.Plant.Generators).Where(g=>g.Enabled).ToArray();
        Require(generators.Length==1&&generators[0].Services==GeneratorService.Cooling&&generators[0].Technology==GeneratorTechnology.Chiller&&generators[0].CircuitIds(GeneratorService.Cooling).SequenceEqual(new[]{p.CircuitId})&&generators[0].CoolingPerformance is {Method:GeneratorPerformanceMethod.Constant,Boundary:GeneratorEnergyBoundary.CompressorOnly,AuxiliaryKw:null,MinimumModulationFraction:null} perf&&perf.PartLoadFactors is not {Count:>0}&&perf.ConstantCapacityKw is >0&&perf.ConstantCopOrEer is >0,"only one dedicated constant compressor chiller admitted");
        Require(double.IsFinite(dt)&&dt>0&&double.IsFinite(outside)&&double.IsFinite(room)&&double.IsFinite(ceilingWatts)&&ceilingWatts>=0,"invalid hour boundary");
        var terminal=new CoolingCoupler.Terminal(p.TerminalId,Math.Min(ceilingWatts/1000,p.RatedTerminalKw)*dt,room,p.DewPointUpperBoundCelsius,p.DewPointMarginKelvin,p.RatedTerminalKw,p.RatedMeanDeltaKelvin,p.RatedWaterDeltaKelvin,p.Exponent,p.WaterCapacityKwhM3K,room>=p.DewPointUpperBoundCelsius?dt:0);
        var circuit=new CoolingCoupler.Circuit(p.CircuitId,p.MinimumSupplyCelsius,p.MaximumSupplyCelsius,GeneratorSupplyMethod.Fixed,p.SupplyCelsius,false,true,[terminal]){Distribution=p.RecoveryZoneId is null?p.Distribution:PhysicalDistributionRuntime.Resolve(p.Distribution,new Dictionary<string,double>{{p.RecoveryZoneId,room}})};
        var h=CoolingCoupler.Step(snapshot,dt,outside,[circuit]);var c=h.Thermal.Circuits.Single();var t=c.Terminals.Single();var u=h.Thermal.Generation.Plants.Single().Generation.Units.Single();var control=h.Controls.Single();
        Require(Math.Abs(u.CoolingKwh-(c.Distribution?.GeneratorKwh??t.DeliveredKwh))<1e-8&&Math.Abs(u.HeatRejectionKwh-u.CoolingKwh-u.CarrierInputKwh)<1e-8,"inconsistent hydronic operator receipt");
        return new(dt,room,p.DewPointUpperBoundCelsius,control.SelectedCelsius,control.DewPointLimited,t.DeliveredKwh,u.CoolingKwh,u.CarrierInputKwh,u.HeatRejectionKwh,c.Distribution);
    }
    public static Accepted Settle(Declaration p,Probe trial,double watts)
    {
        var q=watts*trial.DurationHours/1000;Require(double.IsFinite(q)&&q>=0&&q<=trial.AvailableRoomKwh+1e-8,"accepted load exceeds frozen operating point");
        var f=trial.AvailableRoomKwh>0?Math.Clamp(q/trial.AvailableRoomKwh,0,1):0;var r=trial.Distribution?.Scale(f);
        Require(Math.Abs((r?.TerminalKwh??0)-q)<1e-8&&Math.Abs((r?.GeneratorKwh??0)-trial.GeneratorKwh*f)<1e-8&&Math.Abs(r?.ResidualKwh(true)??0)<1e-8,"accepted hydraulic balance");
        return new(trial.AvailableRoomKwh,trial.RoomCelsius,trial.DewPointCelsius,trial.SelectedSupplyCelsius,trial.DewPointLimited,q,trial.GeneratorKwh*f,trial.CompressorKwh*f,trial.RejectionKwh*f,r?.PumpElectricKwh??0,p.Distribution.Circulator.Id,r){ReservationLimited=trial.ReservationLimited};
    }
}
