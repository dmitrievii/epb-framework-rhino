using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using Hydro=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HydronicMaterializer;
using Dist=IVANCALC.Eaw.Grasshopper.Runtime.Generation.PhysicalDistributionRuntime;
using H5=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CanonicalHour;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Building-owned D9 equipment passports. The existing materializer remains the
/// numerical authority; hourly boundaries and DHW draw profiles are supplied independently.</summary>
public static class StaticHydronicAuthoring
{
    public sealed record Inventory([property:JsonRequired] double WaterCapacityKwhM3K,
        [property:JsonRequired] string FluidEvidence,[property:JsonRequired] Hydro.Circuit[] Circuits,
        [property:JsonRequired] Hydro.Terminal[] Terminals,[property:JsonRequired] Hydro.Tank[] Tanks,
        [property:JsonRequired] H5.Execution Mode);
    private static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}};
    private static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok,string message){if(!ok)throw new InvalidOperationException("E5B3-HOLD: "+message);}
    private static bool Fin(double x)=>double.IsFinite(x);
    private static bool Nonnegative(double x)=>Fin(x)&&x>=0;
    private static bool Positive(double x)=>Fin(x)&&x>0;
    private static bool Fraction(double x)=>Fin(x)&&x>=0&&x<=1;
    private static bool Evidence(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static void Fields(JsonElement row,string label,params string[] names)
    {Need(row.ValueKind==JsonValueKind.Object,"Object required in "+label);foreach(var n in names)Need(row.TryGetProperty(n,out var v)&&v.ValueKind!=JsonValueKind.Null,"Missing explicit "+label+"."+n);}
    private static bool Nested(JsonElement row,string name,out JsonElement value)=>row.TryGetProperty(name,out value)&&value.ValueKind!=JsonValueKind.Null;
    private static void AmbientFields(JsonElement a,string label)
    {Fields(a,label,"ConvectiveFraction");Need(Nested(a,"ZoneId",out _)!=Nested(a,"ExternalCelsius",out _),"Explicit ambient owner required: "+label);}
    public static Inventory? Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        try
        {
            using var doc=JsonDocument.Parse(text);var root=doc.RootElement;
            var result=JsonSerializer.Deserialize<Inventory>(text,Options)??throw new InvalidOperationException("E5B3-HOLD: null hydronic inventory");
            foreach(var c in root.GetProperty("Circuits").EnumerateArray())
            {
                Fields(c,"Circuit","Id","MinSupply","MaxSupply","Mixer","ColdHeaderProtected","Evidence");
                if(!Nested(c,"Distribution",out var d))continue;
                Fields(d,"Distribution","Supply","Return","Pump","MinimumGeneratorCelsius","MaximumGeneratorCelsius","ColdPipesProtected","Evidence");
                foreach(var name in new[]{"Supply","Return"}){var p=d.GetProperty(name);Fields(p,"Pipe","Id","LengthMetres","LinearUaWPerMK","Ambient","Evidence");AmbientFields(p.GetProperty("Ambient"),name);}
                var pump=d.GetProperty("Pump");Fields(pump,"Pump","Id","DesignFlowM3h","DesignPressurePa","Efficiency","MotorLossFractionToFluid","Location");AmbientFields(pump.GetProperty("Location"),"Pump");
            }
            foreach(var t in root.GetProperty("Terminals").EnumerateArray())Fields(t,"Terminal","TemplateId","Evidence","AvailableFraction","Duty");
            foreach(var t in root.GetProperty("Tanks").EnumerateArray())
            {
                Fields(t,"Tank","Id","ChargeOutletCelsius","Ambient","ConvectiveFraction","Evidence");var a=t.GetProperty("Ambient");Fields(a,"Tank ambient","StorageId","Evidence");Need(Nested(a,"ZoneId",out _)!=Nested(a,"ExternalCelsius",out _),"Explicit storage ambient owner required");
                if(Nested(t,"Branches",out var b))foreach(var branch in b.EnumerateArray())Fields(branch,"Branch","Id","MaxTankKgPerHour");
                if(Nested(t,"SequentialFlow",out var f)){Fields(f,"Sequential flow","PrimaryMassFlowKgPerHour","ChargeHours","Branches");foreach(var branch in f.GetProperty("Branches").EnumerateArray())Fields(branch,"Branch flow","Id","Hours","MaxTankMassFlowKgPerHour");}
            }
            return result;
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or ArgumentException or InvalidOperationException && !e.Message.StartsWith("E5B3-HOLD:",StringComparison.Ordinal)){throw new InvalidOperationException("E5B3-HOLD: invalid hydronic inventory: "+e.Message,e);}
    }
    public static string Save(Inventory value)=>JsonSerializer.Serialize(value,Options);
    private static void Exact(IEnumerable<string> given,IEnumerable<string> expected,string label)
    {var g=given.ToArray();var e=expected.ToArray();Need(g.All(Evidence)&&g.Distinct(StringComparer.Ordinal).Count()==g.Length&&g.ToHashSet(StringComparer.Ordinal).SetEquals(e),"Missing, duplicate or foreign "+label);}
    public static void Validate(Inventory? value,MultiEmitterAuthoring.Graph graph,IReadOnlyList<PhysicalStorageUnit> tanks,IReadOnlyCollection<string> zones)
    {
        if(value is null)return;
        Need(Positive(value.WaterCapacityKwhM3K)&&Evidence(value.FluidEvidence)&&Enum.IsDefined(value.Mode),"Source-backed fluid capacity and storage mode required");
        Need(value.Circuits is not null&&value.Terminals is not null&&value.Tanks is not null,"Explicit passport arrays required");
        Need(value.Circuits.All(x=>x is not null)&&value.Terminals.All(x=>x is not null)&&value.Tanks.All(x=>x is not null),"Null passport row");
        Exact(value.Circuits.Select(c=>c.Id),graph.Circuits.Select(c=>c.Id),"circuit passports");
        Exact(value.Terminals.Select(t=>t.TemplateId),graph.Terminals.Select(t=>t.Id),"terminal passports");
        Exact(value.Tanks.Select(t=>t.Id),tanks.Select(t=>t.Id),"storage passports");
        var owners=graph.Circuits.Select(c=>c.Id).Concat(graph.Terminals.Select(t=>t.Id)).Concat(tanks.Select(t=>t.Id)).ToHashSet(StringComparer.Ordinal);
        var ambientZones=zones.ToDictionary(z=>z,z=>20d,StringComparer.Ordinal); // only for structural ambient validation; no physical evaluation
        foreach(var p in value.Circuits)
        {
            var c=graph.Circuits.Single(x=>x.Id==p.Id);
            Need(Evidence(p.Evidence)&&Fin(p.MinSupply)&&Fin(p.MaxSupply)&&p.MinSupply<=p.MaxSupply&&c.Supply>=p.MinSupply&&c.Supply<=p.MaxSupply,"Invalid circuit safety envelope: "+p.Id);
            Need(p.Method is null||Enum.IsDefined(p.Method.Value),"Unknown supply method: "+p.Id);
            if(c.Service=="Cooling")Need(p.ColdHeaderProtected,"Cold header protection required: "+p.Id);
            if(p.Distribution is not {} d)continue;
            Need(Evidence(d.Evidence)&&d.Supply is not null&&d.Return is not null&&d.Pump is not null,"Incomplete distribution passport: "+p.Id);
            foreach(var pipe in new[]{d.Supply,d.Return})Need(Evidence(pipe.Id)&&owners.Add(pipe.Id)&&Evidence(pipe.Evidence)&&Nonnegative(pipe.LengthMetres)&&Nonnegative(pipe.LinearUaWPerMK)&&Fin(pipe.LengthMetres*pipe.LinearUaWPerMK)&&pipe.Ambient is not null,"Invalid or multiply owned pipe: "+pipe.Id);
            Need(Evidence(d.Pump.Id)&&owners.Add(d.Pump.Id)&&d.Pump.Location is not null,"Invalid or multiply owned physical pump: "+d.Pump.Id);
            if(c.Service=="Cooling")Need(d.ColdPipesProtected,"Cold pipe protection required: "+p.Id);
            Dist.Pipe PipeOf(Hydro.Pipe x)=>new(x.Id,x.LengthMetres*x.LinearUaWPerMK,x.Ambient);
            Dist.Validate(Dist.Resolve(new(PipeOf(d.Supply),PipeOf(d.Return),d.Pump,d.MinimumGeneratorCelsius,d.MaximumGeneratorCelsius,d.ColdPipesProtected),ambientZones));
        }
        foreach(var p in value.Terminals)
        {
            var t=graph.Terminals.Single(x=>x.Id==p.TemplateId);
            Need(Evidence(p.Evidence)&&Fraction(p.AvailableFraction)&&Positive(p.Duty)&&p.Duty<=1&&(p.Exponent is null||Positive(p.Exponent.Value))&&(p.DewMargin is null||Nonnegative(p.DewMargin.Value)),"Invalid emitter operating passport: "+p.TemplateId);
            Need(t.Exponent is >0||p.Exponent is >0,"Missing emitter exponent: "+p.TemplateId);
            Need(t.Exponent is null||p.Exponent is null||Math.Abs(t.Exponent.Value-p.Exponent.Value)<1e-9,"Competing emitter exponents: "+p.TemplateId);
            Need(t.Service!="Cooling"||p.DewMargin.HasValue,"Missing cooling safety margin: "+p.TemplateId);
        }
        foreach(var p in value.Tanks)
        {
            var t=tanks.Single(x=>x.Id==p.Id);var a=p.Ambient;
            Need(a is not null&&a.StorageId==p.Id&&Evidence(a.Evidence)&&Evidence(p.Evidence)&&Fin(p.ChargeOutletCelsius)&&Fraction(p.ConvectiveFraction),"Invalid storage passport: "+p.Id);
            Need(a.ZoneId is null?a.ExternalCelsius is double x&&Fin(x):a.ExternalCelsius is null&&zones.Contains(a.ZoneId),"Invalid storage ambient destination: "+p.Id);
            Need(t.Kind is StorageKind.HeatingBuffer or StorageKind.CoolingBuffer or StorageKind.DhwCylinder,"Unsupported physical storage type: "+p.Id);
            if(value.Mode==H5.Execution.SimultaneousFourPort)
            {
                Need(t.HydraulicTopology==StorageHydraulicTopology.FourPortBuffer&&t.Kind!=StorageKind.DhwCylinder&&p.PrimaryKgPerHour is double q&&Nonnegative(q)&&p.Branches is not null&&p.SequentialFlow is null,"Incomplete simultaneous storage passport: "+p.Id);
                Exact(p.Branches!.Select(b=>b.Id),t.DischargeCircuitIds,"simultaneous storage branches");Need(p.Branches.All(b=>Nonnegative(b.MaxTankKgPerHour)),"Invalid branch flow limit");
            }
            else
            {
                Need(p.PrimaryKgPerHour is null&&p.Branches is null,"Competing simultaneous storage controls: "+p.Id);
                if(p.SequentialFlow is {} f){Need(Nonnegative(f.PrimaryMassFlowKgPerHour)&&Nonnegative(f.ChargeHours)&&f.ChargeHours<=1&&f.Branches is not null,"Invalid sequential storage flow");Exact(f.Branches.Select(b=>b.Id),t.DischargeCircuitIds,"sequential storage branches");Need(f.Branches.All(b=>Nonnegative(b.Hours)&&Nonnegative(b.MaxTankMassFlowKgPerHour))&&f.ChargeHours+f.Branches.Sum(b=>b.Hours)<=1+1e-10,"Invalid sequential time windows");}
            }
        }
    }
    /// <summary>Explicit empty static request: mode is a compatibility sentinel, DHW profiles remain independent.</summary>
    public static Hydro.Passport IndependentRequest(IReadOnlyList<Hydro.DhwProfile> dhw)=>new(0,"",[],[],[],dhw,H5.Execution.Sequential);
    public static Hydro.Passport Bind(Inventory? value,Hydro.Passport independent)
    {
        if(value is null)return independent;
        Need(independent.WaterCapacityKwhM3K==0&&string.IsNullOrEmpty(independent.FluidEvidence)&&independent.Circuits.Count==0&&independent.Terminals.Count==0&&independent.Tanks.Count==0&&independent.Mode==H5.Execution.Sequential,"Competing supplemental hydronic equipment: use IndependentRequest for DHW profiles only");
        return new(value.WaterCapacityKwhM3K,value.FluidEvidence,value.Circuits,value.Terminals,value.Tanks,independent.Dhw,value.Mode);
    }
}
