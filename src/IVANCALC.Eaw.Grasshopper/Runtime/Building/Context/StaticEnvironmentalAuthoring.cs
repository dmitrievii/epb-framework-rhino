using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using L=IVANCALC.Eaw.BuildingIntegration.ZoneLatentSurfaceCoupling;
using Env=IVANCALC.Eaw.Grasshopper.Runtime.Generation.EnvironmentalMaterializer;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Static building-owned equipment only; independent hourly inputs remain separate.</summary>
public static class StaticEnvironmentalAuthoring
{
    public sealed record Inventory([property:JsonRequired] string Evidence,
        [property:JsonRequired] L.SurfaceModel[] Surfaces,[property:JsonRequired] L.BulkAirModel[] BulkAir,
        [property:JsonRequired] CoupledHourlySolver.CoilControl[] Coils,[property:JsonRequired] MoistAirRuntime.SteamControl[] Humidifiers);
    private static readonly JsonSerializerOptions Options=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}};
    private static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException("E5B2-HOLD: "+message);}
    private static bool Fin(double x)=>double.IsFinite(x);
    private static bool Between(double x,double min,double max)=>Fin(x)&&x>=min&&x<=max;
    private static bool Evidence(string? x)=>x is not null&&(x.StartsWith("MODEL:",StringComparison.Ordinal)&&x.Length>6||x.StartsWith("MEASURED:",StringComparison.Ordinal)&&x.Length>9||x.StartsWith("PRODUCT:",StringComparison.Ordinal)&&x.Length>8);
    private static void Fields(JsonElement row,string label,params string[] names)
    {Need(row.ValueKind==JsonValueKind.Object,"Object required in "+label);foreach(var n in names)Need(row.TryGetProperty(n,out var v)&&v.ValueKind!=JsonValueKind.Null,"Missing explicit "+label+"."+n);}
    public static Inventory? Parse(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        try
        {
            using var doc=JsonDocument.Parse(text);var root=doc.RootElement;
            var v=JsonSerializer.Deserialize<Inventory>(text,Options)??throw new InvalidOperationException("E5B2-HOLD: null inventory");
            foreach(var row in root.GetProperty("Surfaces").EnumerateArray()){Fields(row,"Surface","ZoneId","SurfaceId","AreaM2","VaporTransferKgPerM2HourPa","VaporizationEnthalpyKwhKg","InitialFilmKg","Evidence");if(row.TryGetProperty("MixedPhase",out var m)&&m.ValueKind!=JsonValueKind.Null)Fields(m,"MixedPhase","FreezingIntervalK","InitialLiquidTemperatureC","Evidence");}
            foreach(var row in root.GetProperty("BulkAir").EnumerateArray())Fields(row,"BulkAir","ZoneId","MaximumLiquidKg","VaporizationEnthalpyKwhKg","Evidence");
            foreach(var row in root.GetProperty("Coils").EnumerateArray()){Fields(row,"Coil","AhuId","CircuitId","Service","TargetSupplyCelsius","OutletCelsius","MaximumKw");if(row.TryGetProperty("WaterSide",out var w)&&w.ValueKind!=JsonValueKind.Null)Fields(w,"WaterSide","UaWPerK","WaterMassFlowKgPerHour","WaterSpecificHeatKwhPerKgK");if(row.TryGetProperty("Wet",out var p)&&p.ValueKind!=JsonValueKind.Null){Fields(p,"Wet","ApparatusDewPointCelsius","BypassFraction","TargetHumidityRatio");if(p.TryGetProperty("ZoneControl",out var z)&&z.ValueKind!=JsonValueKind.Null)Fields(z,"ZoneControl","ZoneId","TargetRelativeHumidity","Gain");}}
            foreach(var row in root.GetProperty("Humidifiers").EnumerateArray()){Fields(row,"Humidifier","AhuId","TargetHumidityRatio","MaximumElectricKw");if(row.TryGetProperty("ZoneControl",out var z)&&z.ValueKind!=JsonValueKind.Null)Fields(z,"ZoneControl","ZoneId","TargetRelativeHumidity","Gain");if(row.TryGetProperty("VerifiedColdPreheat",out var p)&&p.ValueKind!=JsonValueKind.Null)Fields(p,"ColdPreheat","MaximumElectricKw","TargetInletCelsius","Evidence");}
            Need(Evidence(v.Evidence),"Explicit equipment coefficient provenance required");return v;
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or ArgumentException or InvalidOperationException && !e.Message.StartsWith("E5B2-HOLD:",StringComparison.Ordinal)){throw new InvalidOperationException("E5B2-HOLD: invalid equipment inventory: "+e.Message,e);}
    }
    public static string Save(Inventory value)=>JsonSerializer.Serialize(value,Options);
    public static void Validate(Inventory? value,IReadOnlyCollection<string> zones,IReadOnlyList<H.FrozenAhu> ahus,MultiEmitterAuthoring.Graph graph)
    {
        if(value is null)return;
        if(!Evidence(value.Evidence)||value.Surfaces is null||value.BulkAir is null||value.Coils is null||value.Humidifiers is null)throw new InvalidOperationException("E5B2-HOLD: explicit equipment arrays and evidence required");
        Need(value.Surfaces.All(x=>x is not null)&&value.BulkAir.All(x=>x is not null)&&value.Coils.All(x=>x is not null)&&value.Humidifiers.All(x=>x is not null),"Null equipment row");
        if(value.Surfaces.Length+value.BulkAir.Length>0)
        {
            _=new L(value.Surfaces,zones,0,8760,value.BulkAir); // reuse D9 validation, not a new physical model
            Need(value.Surfaces.Select(x=>x.ZoneId).Concat(value.BulkAir.Select(x=>x.ZoneId)).All(z=>ahus.Any(a=>a.Plant.ZoneIds.Contains(z))),"Moisture owner requires native humidity transport");
        }
        Need(value.Coils.Select(x=>x.CircuitId).Distinct(StringComparer.Ordinal).Count()==value.Coils.Length&&value.Coils.Select(x=>(x.AhuId,x.Service)).Distinct().Count()==value.Coils.Length,"Duplicate coil circuit or AHU service");
        Need(value.Humidifiers.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).Count()==value.Humidifiers.Length,"Duplicate humidifier owner");
        void Owner(string id,MoistAirRuntime.ZoneHumidityControl? z){var a=ahus.SingleOrDefault(x=>x.Plant.AhuId==id);Need(a is not null,"Unknown AHU: "+id);if(z is not null)Need(a!.Plant.ZoneIds.Contains(z.ZoneId)&&Fin(z.TargetRelativeHumidity)&&z.TargetRelativeHumidity>0&&z.TargetRelativeHumidity<1&&Fin(z.Gain)&&z.Gain>=0,"Invalid humidity control zone/target: "+id);}
        foreach(var c in value.Coils)
        {
            Owner(c.AhuId,c.Wet?.ZoneControl);Need(c.Service is GeneratorService.Heating or GeneratorService.Cooling,"Invalid coil service");
            Need(graph.Circuits.Any(x=>x.Id==c.CircuitId&&x.Service==c.Service.ToString()&&Math.Abs(x.Supply-c.OutletCelsius)<1e-9),"Coil must connect to same-service design supply: "+c.CircuitId);
            Need(!graph.Terminals.Any(t=>t.CircuitId==c.CircuitId),"Coil circuit already owned by room terminals: "+c.CircuitId);
            Need(Fin(c.TargetSupplyCelsius)&&Fin(c.OutletCelsius)&&Fin(c.MaximumKw)&&c.MaximumKw>=0&&Fin(c.MinimumApproachK)&&c.MinimumApproachK>0,"Invalid coil rating: "+c.CircuitId);
            if(c.WaterSide is {} w)Need(Fin(w.UaWPerK)&&w.UaWPerK>=0&&Fin(w.WaterMassFlowKgPerHour)&&w.WaterMassFlowKgPerHour>=0&&Fin(w.WaterSpecificHeatKwhPerKgK)&&w.WaterSpecificHeatKwhPerKgK>0,"Invalid coil water-side passport");
            if(c.Wet is {} p)Need(c.Service==GeneratorService.Cooling&&c.WaterSide is not null&&Fin(p.ApparatusDewPointCelsius)&&Between(p.BypassFraction,0,1)&&Fin(p.TargetHumidityRatio)&&p.TargetHumidityRatio>=0&&p.TargetHumidityRatio<.1&&p.ApparatusDewPointCelsius>=c.OutletCelsius+c.MinimumApproachK&&(!p.FullEnthalpy||p.ApparatusDewPointCelsius>=0)&&(!p.AutomaticDryWet||p.FullEnthalpy)&&!value.Humidifiers.Any(s=>s.AhuId==c.AhuId)&&value.Coils.Where(x=>x.AhuId==c.AhuId&&x.CircuitId!=c.CircuitId).All(x=>x.Reheat&&p.FullEnthalpy),"Unsupported wet coil configuration");
            if(c.Reheat)Need(c.Service==GeneratorService.Heating&&c.WaterSide is not null&&value.Coils.Any(w=>w.AhuId==c.AhuId&&w.Wet is {FullEnthalpy:true}),"Reheat requires exact wet cooling and physical water side");
        }
        foreach(var s in value.Humidifiers)
        {
            Owner(s.AhuId,s.ZoneControl);Need(Fin(s.TargetHumidityRatio)&&s.TargetHumidityRatio>=0&&s.TargetHumidityRatio<.1&&Fin(s.MaximumElectricKw)&&s.MaximumElectricKw>=0,"Invalid humidifier rating");
            Need(!value.Coils.Any(c=>c.AhuId==s.AhuId&&(s.FeedWaterCelsius.HasValue||c.Service==GeneratorService.Cooling)),"Unsupported combined humidifier/coil treatment");
            if(s.FeedWaterCelsius is double t)Need(Between(t,0,100)&&s.MaximumWaterKg is double m&&Fin(m)&&m>=0&&(!s.Evaporative||s.MaximumElectricKw==0),"Exact humidifier needs liquid feed, water limit and zero power for ideal evaporative mode");else Need(!s.MaximumWaterKg.HasValue&&s.VerifiedColdPreheat is null,"Water limit or preheater requires exact feedwater contract");
            if(s.Evaporative)Need(s.FeedWaterCelsius.HasValue&&s.MaximumWaterKg.HasValue,"Evaporative treatment requires water temperature and limit");
            if(s.VerifiedColdPreheat is {} p)Need(!s.Evaporative&&(p.Evidence?.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)==true||p.Evidence?.StartsWith("MEASURED:",StringComparison.Ordinal)==true)&&Fin(p.MaximumElectricKw)&&p.MaximumElectricKw>=0&&Between(p.TargetInletCelsius,0,50),"Invalid cold preheat passport");
        }
    }
    /// <summary>Re-resolve dependent outlet temperatures when a shared circuit is edited.
    /// A deleted circuit or changed service is not silently reconnected.</summary>
    public static Inventory? RebindCircuitSupply(Inventory? value,MultiEmitterAuthoring.Graph graph)
    {
        if(value is null)return null;
        return value with {Coils=value.Coils.Select(c=>{
            var source=graph.Circuits.SingleOrDefault(x=>x.Id==c.CircuitId&&x.Service==c.Service.ToString());
            Need(source is not null,"Disconnect coil before deleting or changing circuit service: "+c.CircuitId);
            return c with {OutletCelsius=source!.Supply};
        }).ToArray()};
    }
    public static Env.Passport Bind(Inventory? value,Env.Passport independent)
    {
        if(value is null)return independent;
        Need(independent.PredictiveSurfaces is not {Count:>0}&&independent.BulkAirCondensation is not {Count:>0}&&independent.Coils is not {Count:>0}&&independent.Steam is not {Count:>0},"Competing supplemental equipment; Zone Manager owns these four lists");
        return independent with {PredictiveSurfaces=value.Surfaces.Length==0?null:value.Surfaces,BulkAirCondensation=value.BulkAir.Length==0?null:value.BulkAir,Coils=value.Coils,Steam=value.Humidifiers};
    }
}
