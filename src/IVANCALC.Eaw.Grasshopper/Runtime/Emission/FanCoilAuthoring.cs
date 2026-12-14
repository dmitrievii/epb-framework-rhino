using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using F=IVANCALC.Eaw.Grasshopper.Runtime.FanCoil;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Building source and zone-owned fan coil contact data. The existing zone
/// cooling rating is the sole terminal rating. No dry-ceiling projection or new H5058 equation.
/// Execution remains fail closed until the coupled thermal/vapor dispatcher consumes this contract.</summary>
public static class FanCoilAuthoring
{
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("HF7-HF2B-HF1-HOLD: "+why);}
    public sealed record Terminal([property:JsonRequired] string ZoneId,[property:JsonRequired] double FanWatts,
        [property:JsonRequired] double DryAirKgPerHour,[property:JsonRequired] double DryAirCpKwhKgK,
        [property:JsonRequired] double WaterSupplyC,[property:JsonRequired] double MinimumApproachK,
        [property:JsonRequired] double ApparatusDewPointC,[property:JsonRequired] double BypassFraction,
        [property:JsonRequired] double UaWPerK,[property:JsonRequired] double WaterMassFlowKgPerHour,
        [property:JsonRequired] double WaterSpecificHeatKwhPerKgK)
    {
        public F.Definition Freeze(string generator,double ratedKw)
        {
            var id="FAN_COIL:"+Uri.EscapeDataString(ZoneId);
            var d=new F.Definition(ZoneId,id,id+":FAN",generator,ratedKw,FanWatts,DryAirKgPerHour,DryAirCpKwhKgK,WaterSupplyC,MinimumApproachK,ApparatusDewPointC,BypassFraction,new(UaWPerK,WaterMassFlowKgPerHour,WaterSpecificHeatKwhPerKgK));
            // Validate equipment using a nonoperating, unsaturated boundary; no physical room defaults stored.
            F.Validate(d,new(20,0,101325,0,0,false));return d;
        }
    }
    public sealed record Input([property:JsonRequired] string GeneratorId,[property:JsonRequired] double NominalKw,
        [property:JsonRequired] double Eer,[property:JsonRequired] IReadOnlyList<Terminal> FanCoils)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public FanCoilHydronicBinding.Header? CommonWaterHeader {get;init;}
        public Input Validate(){Require(!string.IsNullOrWhiteSpace(GeneratorId)&&GeneratorId==GeneratorId.Trim()&&double.IsFinite(NominalKw)&&NominalKw>0&&double.IsFinite(Eer)&&Eer>0&&FanCoils is {Count:>0},"explicit shared chiller and terminal roster required");
            Require(FanCoils.All(t=>t is not null&&!string.IsNullOrWhiteSpace(t.ZoneId)&&t.ZoneId==t.ZoneId.Trim())&&FanCoils.Select(t=>t.ZoneId).Distinct(StringComparer.Ordinal).Count()==FanCoils.Count,"one terminal per zone");
            foreach(var t in FanCoils)_=t.Freeze(GeneratorId,0);
            if(CommonWaterHeader is {} bs){Require(bs.Circuits.Count==FanCoils.Count&&bs.Circuits.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()==bs.Circuits.Count&&bs.Circuits.Select(b=>b.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(FanCoils.Select(t=>t.ZoneId)),"exact building branch roster and common supply temperature required");
                foreach(var t in FanCoils)_=FanCoilHydronicBinding.Bind(t.Freeze(GeneratorId,0),bs.Resolve(t.ZoneId));}
            return this;}
    }
    public sealed record Group(string BuildingId,string GeneratorId,double NominalKw,double Eer,IReadOnlyList<F.Definition> Terminals);
    public static bool IsDeclaration(string raw){try{using var d=JsonDocument.Parse(raw);return d.RootElement.ValueKind==JsonValueKind.Object&&d.RootElement.TryGetProperty("FanCoils",out _);}catch(JsonException e){throw new ArgumentException("Invalid cooling declaration",e);}}
    public static Input Parse(string raw){try{return (JsonSerializer.Deserialize<Input>(raw,Json)??throw new ArgumentException("Missing fan coil declaration")).Validate();}catch(JsonException e){throw new ArgumentException("Invalid fan coil declaration",e);}}
    public static string Serialize(Input x)=>JsonSerializer.Serialize(x.Validate(),Json);
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan p,Input input)
    {
        var a=input.Validate();var s=p.Systems;
        Require(!p.IsPlaceholder&&s is not null,"resolved project required");
        var sys=s!;
        Require(p.NormativeCoolingPartitions is null,"clear competing physical cooling projection");
        var rows=sys.Cooling.Where(c=>!c.IsPlaceholder).ToArray();
        Require(rows.Length>0&&rows.All(r=>r.Data is not null),"resolved normative cooling rows required");
        var defs=rows.Select(r=>r.Data!).ToArray();
        Require(defs.All(d=>(d.CoreDefinition.StaticCoolingSystem==H5058StaticCoolingSystemKind.FanCoil8_14&&d.CoreDefinition.SystemKind is (H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression)||d.CoreDefinition.SystemKind==H5058CoolingSystemKind.RltPlusFanCoilCompression&&d.CoreDefinition.CoolingTopology==H5058CoolingTopology.CombinedRltAndStatic&&d.CoreDefinition.StaticCoolingSystem==H5058StaticCoolingSystemKind.ChilledWater6_12)&&d.SharedHydronicCooling is null&&d.HydronicCooling is null&&d.HydronicCompressorEer is null&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.FrozenEn15316Part2Emission is null&&d.Storage is null),"existing fan coil classification without competing physical terminal required");
        Require(defs.All(d=>d.Generator.RatedCapacityKilowatts==0||d.Generator.RatedCapacityKilowatts==a.NominalKw)&&defs.All(d=>d.Generator.DeclaredEerOrCop is null||d.Generator.DeclaredEerOrCop==a.Eer),"conflicting generator rating/EER");
        var zones=defs.SelectMany(d=>d.ZoneIds.Select(z=>z.Value)).ToArray();
        Require(zones.Length==a.FanCoils.Count&&zones.Distinct(StringComparer.Ordinal).Count()==zones.Length&&zones.ToHashSet(StringComparer.Ordinal).SetEquals(a.FanCoils.Select(t=>t.ZoneId)),"exact served zone roster required");
        Require(p.Rows.Select(r=>r.ZoneId).Distinct(StringComparer.Ordinal).Count()==p.Rows.Count&&zones.All(z=>p.Rows.Any(r=>r.ZoneId==z)),"unknown or duplicated zone");
        var owners=p.Rows.Where(r=>zones.Contains(r.ZoneId)).Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
        Require(owners.Length==1&&!string.IsNullOrWhiteSpace(owners[0]),"one building owner required");
        var terminals=a.FanCoils.OrderBy(t=>t.ZoneId,StringComparer.Ordinal).Select(t=>{
            Require(p.ZoneHvacLimits.TryGetValue(t.ZoneId,out var l)&&l.CoolingInstalled==true&&l.CoolingEmitterCapWatts is double w&&double.IsFinite(w)&&w>=0,"declare finite existing zone cooling rating; no implicit nameplate");
            var terminal=t.Freeze(a.GeneratorId,p.ZoneHvacLimits[t.ZoneId].CoolingEmitterCapWatts!.Value/1000);
            return a.CommonWaterHeader is {} bs?FanCoilHydronicBinding.Bind(terminal,bs.Resolve(t.ZoneId)):terminal;}).ToArray();
        var ids=terminals.SelectMany(t=>new[]{t.TerminalId,t.FanId,t.TerminalId+":COIL"}.Concat(HydronicCoil.Ids(t.Hydronic?.Circuit))).Append(a.GeneratorId).ToArray();
        Require(ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate equipment identity");
        var competing=sys.Heating.SelectMany(h=>h.Data?.ResolvedGenerationPlant?.Generators.Select(g=>g.Id)??Array.Empty<string>()).Concat(sys.PhysicalDeviceNodes.Select(d=>d.DeviceId)).Concat(sys.Dhw.Where(d=>d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is not null).Select(d=>d.Data!.ResolvedHourlyDirectDhw!.IndependentGenerator!.Id));
        Require(!competing.Any(ids.Contains),"equipment identity collides with existing generator or device");
        if(sys.CoolingCoil is {} coil)
            Require(sys.PassiveAhuCoupling&&coil.GeneratorId==a.GeneratorId&&!ids.Contains(coil.CoilId)&&!ids.Contains(coil.AhuId),"AHU must use the same explicitly owned chiller");
        var group=new Group(owners[0],a.GeneratorId,a.NominalKw,a.Eer,terminals);
        var next=sys with{PhysicalFanCoils=group,ValueFingerprint=EawFingerprint.Of(new{Base=sys.ValueFingerprint,group})};
        return p with{Systems=next,ValueFingerprint=EawFingerprint.Of(new{Base=p.ValueFingerprint,group})};
    }
    public static bool HourlyScope(EawModel model)=>model.CanonicalHeating&&(model.Systems is {PassiveAhuCoupling:true,PhysicalFanCoils:not null,CoolingCoil:{MoistCoil:not null}} || (model.Systems?.PhysicalFanCoils is not null && AhuProfileSources.IsGroupAirOnly(model.Systems)));
    public static void RequireHourlyReady(EawModel model)
    {if(model.Systems?.PhysicalFanCoils is not null)Require(HourlyScope(model),"physical fan coil requires canonical heating and one explicitly coupled wet-coil AHU");}
    public static void RequireExecutionReady(EawBuildingSystems? systems)
    {if(systems?.PhysicalFanCoils is not null)throw new InvalidOperationException("HF7-HF2B-HF1-HOLD: physical fan coil declared; coupled thermal, moisture and shared chiller execution is not admitted");}
}
