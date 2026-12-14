using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
namespace IVANCALC.Eaw.Grasshopper.Runtime;
/// <summary>Ideal dry sensible AHU branch on the HF1E common chiller; continuous hourly coil budget.
/// Optional HF2C contact/flow model; no coil pumping, primary hydraulics or national settlement.</summary>
public static class CoolingCoil
{
    public sealed record Binding(string AhuId,string CoilId,string GeneratorId,double TargetSupplyCelsius,double MaximumKw,double WaterSupplyCelsius,double MinimumApproachK,string Provenance)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MoistCoil.Definition? MoistCoil {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HydronicCoil.Declaration? Hydronic {get;init;}
    }
    public sealed record Receipt(string AhuId,string CoilId,string GeneratorId,double RequestedKwh,double DeliveredKwh,double NominalGeneratorKw,double RemainingGeneratorKw,double WaterSupplyCelsius,double DewPointCelsius,bool DewPointLocked,double PassiveSupplyCelsius,double ActualSupplyCelsius,double AirCapacityKwhPerK)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public MoistCoil.Evidence? MoistCoil {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public PhysicalDistributionRuntime.Receipt? Distribution {get;init;}
        [System.Text.Json.Serialization.JsonIgnore] public double GeneratorKwh=>Distribution?.GeneratorKwh??DeliveredKwh;
    }
    internal static InvalidOperationException Hold(string why)=>new("REF15B4-HF2-HOLD: HF2B "+why);
    public static void Validate(EawBuildingSystems s,IReadOnlyDictionary<string,DirectCooling.Unit> units)
    {
        if(s.CoolingCoil is not {} c)return;
        var fc=s.PhysicalFanCoils;
        var rlt=AhuOnlyCoolingBinding.Resolve(s);
        var served=s.NativeAhus.Count==1?s.NativeAhus[0].Plant.ZoneIds:Array.Empty<string>();
        var roomOwners=rlt is not null?units.Count==0&&fc is null&&c.MoistCoil is {HeatingChangeover:true}&&c.GeneratorId==rlt.GeneratorId&&rlt.ServedZones.ToHashSet(StringComparer.Ordinal).SetEquals(served):fc is null?units.Count>=1&&units.Values.All(u=>u.DemandDrivenCapacity&&u.ReceiptId==c.GeneratorId&&u.Hydronic is not null&&u.SharedGeneratorCapacityKw.HasValue)&&units.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(served):
            units.Count==0&&c.MoistCoil is not null&&fc.GeneratorId==c.GeneratorId&&fc.Terminals.Count>0&&fc.Terminals.Select(t=>t.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(served);
        if(!s.PassiveAhuCoupling||(s.HeatingCoil is not null && c.MoistCoil?.HeatingChangeover!=true)||s.NativeAirNetworks.Count!=1||s.NativeAirNetworks[0].AhuId!=c.AhuId||s.NativeAhus.Count!=1||
            string.IsNullOrWhiteSpace(c.CoilId)||string.IsNullOrWhiteSpace(c.GeneratorId)||string.IsNullOrWhiteSpace(c.Provenance)||
            !double.IsFinite(c.MaximumKw)||c.MaximumKw<0||!double.IsFinite(c.TargetSupplyCelsius)||c.TargetSupplyCelsius<0||c.TargetSupplyCelsius>45||
            !double.IsFinite(c.WaterSupplyCelsius)||c.WaterSupplyCelsius<0||c.WaterSupplyCelsius>35||!double.IsFinite(c.MinimumApproachK)||c.MinimumApproachK<=0||
            !roomOwners)
            throw Hold("one explicit ideal dry coil on exact HF1E shared chiller scope, no active heating coil");
        if(c.MoistCoil is not null)MoistCoil.Validate(c);
        if(c.Hydronic is {} hd)HydronicCoil.Validate(hd,c.MoistCoil?.WaterSide??throw Hold("hydronic cooling requires physical water-side coil"),true);
        if(fc is not null&&fc.Terminals.Any(t=>t.Hydronic is not null))
        {
            var header=fc.Terminals.First().Hydronic?.HeaderSupplyC??throw Hold("missing common chilled-water header");
            if(fc.Terminals.Any(t=>t.Hydronic?.HeaderSupplyC!=header))throw Hold("inconsistent common header");
            var inlet=c.Hydronic is {} h?HydronicCoil.HeatingCoilInlet(h,c.MoistCoil!.WaterSide,header):header;
            if(Math.Abs(c.WaterSupplyCelsius-inlet)>1e-8)throw Hold("AHU inlet does not match common chilled-water header");
        }
        var ids=s.Heating.SelectMany(h=>h.Data!.ResolvedGenerationPlant!.Generators.Select(g=>g.Id)).Concat(s.PhysicalDeviceNodes.Select(d=>d.DeviceId))
            .Concat(units.Values.Select(u=>u.ReceiptId)).Concat(units.Values.SelectMany(u=>new[]{u.Hydronic!.Physical.CircuitId,u.Hydronic.Physical.TerminalId,u.Hydronic.Physical.Distribution.Supply.Id,u.Hydronic.Physical.Distribution.Return.Id,u.Hydronic.Physical.Distribution.Circulator.Id}));
        if(fc is not null)ids=ids.Concat(fc.Terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"})).Append(fc.GeneratorId);
        if(rlt is not null)ids=ids.Append(rlt.GeneratorId);
        if(ids.Contains(c.CoilId,StringComparer.Ordinal))throw Hold("coil ID collides with existing equipment");
        if(c.MoistCoil?.HeatingChangeover==true)
        {
            var h=s.HeatingCoil??throw Hold("HF2C changeover needs a declared heating coil");
            if(h.AhuId!=c.AhuId||h.CoilId==c.CoilId||h.TargetSupplyCelsius>=c.TargetSupplyCelsius||ids.Contains(h.CoilId,StringComparer.Ordinal))
                throw Hold("HF2C changeover needs distinct coils on one AHU and heating target below cooling target");
        }
    }
    public static Receipt Plan(Binding c,J2.DryCoilBoundary b,double hours,double generatorKw)
    {
        if(!double.IsFinite(hours)||hours<=0||!double.IsFinite(generatorKw)||generatorKw<=0||!double.IsFinite(b.SensibleCapacityKwhPerK)||b.SensibleCapacityKwhPerK<=0||b.Passive.FullMoistAirChain||!double.IsFinite(b.DewPointC))throw Hold("unsupported dry air or chiller boundary");
        var requested=Math.Min(c.MaximumKw*hours,Generation.CoupledVentilationState.DryCoolingRequest(b,c.TargetSupplyCelsius,c.WaterSupplyCelsius,c.MinimumApproachK));
        var locked=c.WaterSupplyCelsius<b.DewPointC;
        var delivered=locked?0:Math.Min(requested,generatorKw*hours);
        return new(c.AhuId,c.CoilId,c.GeneratorId,requested,delivered,generatorKw,Math.Max(0,generatorKw-delivered/hours),c.WaterSupplyCelsius,b.DewPointC,locked,b.Passive.SupplyC,b.Passive.SupplyC-delivered/b.SensibleCapacityKwhPerK,b.SensibleCapacityKwhPerK);
    }
}
