using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;

// R7E physical authoring: one registry per Zone Manager/building, NEVER one tank
// per thermal service or per zone System Set. Opt-in: not consumed by accepted Calculate.
[Flags]
public enum StorageService { None=0, Heating=1, Cooling=2, Dhw=4 }
public enum StorageKind { HeatingBuffer, CoolingBuffer, DhwCylinder, IntermediateBuffer, TankInTank, IceStorage }
public enum StorageHydraulicTopology { DirectSeries, FourPortBuffer, IndirectHeatExchanger, ParallelBypass, BoosterSource, TankInTank }
public enum StorageThermalModel { FullyMixed, TwoNodeResearch }
public enum StorageChargeControl { TemperatureHysteresis, ExternalRequest }

public sealed record PhysicalStorageUnit(
    string Id, StorageKind Kind, StorageService Services,
    double VolumeLitres, double WaterDensityKgPerL, double WaterHeatCapacityKwhPerKgK,
    double StandbyUaWPerK, double AmbientCelsius,
    double MinimumCelsius, double MaximumCelsius, double InitialCelsius,
    double ChargeTargetCelsius, double ChargeHysteresisKelvin,
    double MaxChargeKw, double MaxDischargeKw,
    string Evidence)
{
    // Each edge is an explicit physical connection. None is an acceptable unlinked draft.
    public string[] ChargingGeneratorIds { get; init; } = [];
    public string[] DischargeCircuitIds { get; init; } = [];
    public string? BoosterGeneratorId { get; init; }
    public string? ExchangePartnerStorageId { get; init; }
    public StorageHydraulicTopology HydraulicTopology { get; init; } = StorageHydraulicTopology.DirectSeries;
    public StorageThermalModel ThermalModel { get; init; } = StorageThermalModel.FullyMixed;
    public StorageChargeControl ChargeControl { get; init; } = StorageChargeControl.TemperatureHysteresis;
    public double? HeatExchangerUaWPerK { get; init; }
    public double? MinimumExchangerApproachK { get; init; }
    public string Location { get; init; } = "Unspecified";
    public bool VapourTightCondensationProtectionDeclared { get; init; }
    public string? CondensationProtectionEvidence { get; init; }
    public double? StratificationNodeFraction { get; init; }

    // R7F: source-labelled template defaults remain distinguishable from explicitly edited fields.
    // Optional for old R7E saves: prior records deserialize with the empty array.
    public string[] EditedFields { get; init; } = [];

    public double CapacityKwhPerK=>VolumeLitres*WaterDensityKgPerL*WaterHeatCapacityKwhPerKgK;
}

public sealed record PhysicalStoragePlant(IReadOnlyList<PhysicalStorageUnit> Units,string Evidence);

public static class StorageValidator
{
    private static readonly JsonSerializerOptions JsonOptions=new()
    {
        WriteIndented=true, PropertyNameCaseInsensitive=true,
        Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy)}
    };

    public static PhysicalStoragePlant? Read(string? json)=>string.IsNullOrWhiteSpace(json)?null:
        ReadAndValidate(json);

    public static PhysicalStoragePlant ReadAndValidate(string json)
    {
        var p=JsonSerializer.Deserialize<PhysicalStoragePlant>(json,JsonOptions)
            ??throw new ArgumentException("R7E-STO-001: null physical storage registry");
        Validate(p);return p;
    }
    public static string Save(PhysicalStoragePlant p){Validate(p);return JsonSerializer.Serialize(p,JsonOptions);}
    private static void Require(bool valid,string code,string detail)
    {if(!valid)throw new ArgumentException($"R7E-STO-{code}: {detail}");}
    private static bool Finite(double v)=>double.IsFinite(v);
    private static bool ValidId(string? s)=>!string.IsNullOrWhiteSpace(s) &&
        s.Length<=96 && !s.Contains(':') && !s.Any(char.IsWhiteSpace);

    public static void Validate(PhysicalStoragePlant p)
    {
        ArgumentNullException.ThrowIfNull(p);
        Require(!string.IsNullOrWhiteSpace(p.Evidence),"002","Plant provenance required");
        Require(p.Units is {Count:>0 and <=32},"003","1..32 unique physical storage units required");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var u in p.Units)
        {
            Require(ValidId(u.Id) && ids.Add(u.Id),"004","Storage IDs must be unique and stable");
            var values=new[]{u.VolumeLitres,u.WaterDensityKgPerL,u.WaterHeatCapacityKwhPerKgK,
                u.StandbyUaWPerK,u.AmbientCelsius,u.MinimumCelsius,u.MaximumCelsius,u.InitialCelsius,
                u.ChargeTargetCelsius,u.ChargeHysteresisKelvin,u.MaxChargeKw,u.MaxDischargeKw};
            Require(values.All(Finite),"005",$"{u.Id}: nonfinite tank parameter");
            Require(u.VolumeLitres>0 && u.WaterDensityKgPerL>0 && u.WaterHeatCapacityKwhPerKgK>0 &&
                u.StandbyUaWPerK>=0 && u.MaximumCelsius>u.MinimumCelsius &&
                u.InitialCelsius>=u.MinimumCelsius && u.InitialCelsius<=u.MaximumCelsius &&
                u.ChargeTargetCelsius>=u.MinimumCelsius && u.ChargeTargetCelsius<=u.MaximumCelsius &&
                u.ChargeHysteresisKelvin>=0 && u.MaxChargeKw>=0 && u.MaxDischargeKw>=0,
                "006",$"{u.Id}: invalid physical bounds");
            Require(!string.IsNullOrWhiteSpace(u.Evidence),"007",$"{u.Id}: equipment evidence is required");
            var expected=u.Kind switch
            {
                StorageKind.HeatingBuffer=>StorageService.Heating,
                StorageKind.CoolingBuffer=>StorageService.Cooling,
                StorageKind.DhwCylinder=>StorageService.Dhw,
                StorageKind.IntermediateBuffer=>StorageService.Heating|StorageService.Dhw,
                StorageKind.TankInTank=>StorageService.Heating|StorageService.Dhw,
                StorageKind.IceStorage=>StorageService.Cooling,
                _=>StorageService.None
            };
            Require(u.Services!=StorageService.None && (u.Services&~expected)==0,"008",
                $"{u.Id}: storage service incompatible with its type");
            Require(u.Kind!=StorageKind.IceStorage,
                "009",$"{u.Id}: phase-change/ice enthalpy model not yet qualified; refuse physical authoring");
            Require((u.ChargingGeneratorIds??[]).All(ValidId) &&
                (u.DischargeCircuitIds??[]).All(ValidId) &&
                (u.ChargingGeneratorIds??[]).Distinct(StringComparer.Ordinal).Count()==(u.ChargingGeneratorIds??[]).Length &&
                (u.DischargeCircuitIds??[]).Distinct(StringComparer.Ordinal).Count()==(u.DischargeCircuitIds??[]).Length,
                "010",$"{u.Id}: duplicate/invalid connection IDs");
            if(u.HydraulicTopology==StorageHydraulicTopology.IndirectHeatExchanger)
                Require(u.HeatExchangerUaWPerK is { } ua && Finite(ua) && ua>0 &&
                    u.MinimumExchangerApproachK is { } dt && Finite(dt) && dt>=0,
                    "011",$"{u.Id}: indirect exchanger requires UA and approach");
            if(u.Kind==StorageKind.CoolingBuffer &&
               u.VapourTightCondensationProtectionDeclared)
                Require(!string.IsNullOrWhiteSpace(u.CondensationProtectionEvidence),"012",
                    $"{u.Id}: condensation declaration requires evidence");
            if(u.ThermalModel==StorageThermalModel.TwoNodeResearch)
                Require(u.StratificationNodeFraction is { } x && Finite(x) && x>=0.1 && x<=0.9,
                    "013",$"{u.Id}: two-node partition fraction missing");
            if(u.HydraulicTopology==StorageHydraulicTopology.BoosterSource)
                Require(ValidId(u.BoosterGeneratorId),"014",$"{u.Id}: booster generator ID missing");
            if(u.HydraulicTopology==StorageHydraulicTopology.TankInTank)
                Require(ValidId(u.ExchangePartnerStorageId),"015",$"{u.Id}: separate potable inventory link required");
            // A source-exact separation of heating water and potable water is mandatory.
            if(u.Kind==StorageKind.TankInTank)
                Require(u.HydraulicTopology==StorageHydraulicTopology.TankInTank,
                    "016",$"{u.Id}: tank-in-tank must declare the inner inventory");
        }
        foreach(var u in p.Units)
        {
            if(u.ExchangePartnerStorageId is { } other)
            {
                Require(other!=u.Id && ids.Contains(other),"017",$"{u.Id}: dangling/self storage link");
                var target=p.Units.Single(x=>x.Id==other);
                Require(target.Kind==StorageKind.DhwCylinder && u.Kind==StorageKind.TankInTank,
                    "018",$"{u.Id}: inner inventory must be a separate DHW cylinder");
            }
        }
        // Two units must not claim the same inner potable-water inventory.
        var inner=p.Units.Where(u=>u.ExchangePartnerStorageId is not null)
            .Select(u=>u.ExchangePartnerStorageId).ToArray();
        Require(inner.Distinct(StringComparer.Ordinal).Count()==inner.Length,"019","Inner tank has multiple owners");
    }

    public static void ValidateConnections(PhysicalStoragePlant store,PhysicalGenerationPlant? generators)
    {
        Validate(store);
        var all=generators?.Generators.ToDictionary(x=>x.Id,StringComparer.Ordinal)
            ??new Dictionary<string,PhysicalGenerator>(StringComparer.Ordinal);
        foreach(var u in store.Units)
        {
            foreach(var id in u.ChargingGeneratorIds)
            {
                Require(all.TryGetValue(id,out var g),"020",$"{u.Id}: unresolved generator {id}");
                var canHeat=(g!.Services&(GeneratorService.Heating|GeneratorService.Dhw))!=0;
                Require(u.Kind==StorageKind.CoolingBuffer?g.Services.HasFlag(GeneratorService.Cooling):canHeat,
                    "021",$"{u.Id}: generator {id} cannot supply selected temperature service");
            }
            if(u.BoosterGeneratorId is { } boost)
            {
                Require(all.TryGetValue(boost,out var g) && g!.SourceGeneratorId is not null,
                    "022",$"{u.Id}: unresolved/non-booster source consumer {boost}");
                Require(u.ChargingGeneratorIds.Contains(g!.SourceGeneratorId!,StringComparer.Ordinal),
                    "023",$"{u.Id}: buffer source generator must match upstream booster source");
            }
        }
    }
}

public static class StorageTableAuthoring
{
    public static PhysicalStoragePlant Add(PhysicalStoragePlant? p,PhysicalStorageUnit unit,string evidence)
    {
        var all=(p?.Units??[]).Append(unit).ToArray();
        var next=p is null?new PhysicalStoragePlant(all,evidence):p with {Units=all};
        StorageValidator.Validate(next);return next;
    }
    public static PhysicalStoragePlant? Remove(PhysicalStoragePlant p,string id)
    {
        var all=p.Units.Where(x=>x.Id!=id).ToArray();
        if(all.Length==p.Units.Count)throw new ArgumentException($"Unknown storage: {id}");
        if(all.Length==0)return null;
        var next=p with {Units=all}; StorageValidator.Validate(next);return next;
    }
    public static PhysicalStoragePlant Change(PhysicalStoragePlant p,string id,Func<PhysicalStorageUnit,PhysicalStorageUnit> change)
    {
        if(!p.Units.Any(x=>x.Id==id))throw new ArgumentException($"Unknown storage: {id}");
        var next=p with {Units=p.Units.Select(x=>x.Id==id?change(x):x).ToArray()};
        StorageValidator.Validate(next);return next;
    }
    public static string KindLabel(StorageKind k)=>k switch
    {
        StorageKind.HeatingBuffer=>"Heating buffer",StorageKind.CoolingBuffer=>"Chilled-water buffer",
        StorageKind.DhwCylinder=>"DHW cylinder",StorageKind.IntermediateBuffer=>"Intermediate buffer",
        StorageKind.TankInTank=>"Tank-in-tank (two inventories)",_=>"Ice storage (unsupported physics)"
    };
}


/// <summary>
/// R7F source-labelled *authoring* templates. Values are engineering initial
/// assumptions, never manufacturer data, and are not admitted to Calculate.
/// No equipment performance, network flow or source identity is fabricated.
/// </summary>
public static class StorageTemplates
{
    public const string ProvenancePrefix="R7F-TEMPLATE:";
    public static string KindPrefix(StorageKind kind)=>kind switch
    {
        StorageKind.HeatingBuffer=>"ST-H",StorageKind.CoolingBuffer=>"ST-C",
        StorageKind.DhwCylinder=>"ST-D",StorageKind.IntermediateBuffer=>"ST-I",
        StorageKind.TankInTank=>"ST-T",_=>throw new ArgumentOutOfRangeException(nameof(kind))
    };
    public static string NextId(StorageKind kind,IEnumerable<string> used)
    {
        var ids=new HashSet<string>(used,StringComparer.Ordinal);
        var prefix=KindPrefix(kind);
        for(var i=1;i<=9999;i++)
        {
            var id=$"{prefix}{i:00}";
            if(!ids.Contains(id))return id;
        }
        throw new InvalidOperationException("No free physical storage ID");
    }
    public static PhysicalStorageUnit Create(StorageKind kind,string id)
    {
        if(kind==StorageKind.IceStorage)throw new NotSupportedException("Ice storage has no qualified sensible-water template");
        var cooling=kind==StorageKind.CoolingBuffer;
        var dhw=kind==StorageKind.DhwCylinder;
        var intermediate=kind==StorageKind.IntermediateBuffer;
        var service=kind switch
        {
            StorageKind.CoolingBuffer=>StorageService.Cooling,
            StorageKind.DhwCylinder=>StorageService.Dhw,
            StorageKind.TankInTank or StorageKind.IntermediateBuffer=>StorageService.Heating|StorageService.Dhw,
            _=>StorageService.Heating
        };
        var provenance=ProvenancePrefix+kind+"; provisional authoring defaults; verify product and actual system values before physical admission";
        return new PhysicalStorageUnit(id,kind,service,
            dhw?300:intermediate?300:500, 1.0, 0.001163, 2.0, 20.0,
            cooling?2:dhw?10:15, cooling?25:dhw?80:90,
            cooling?12:dhw?45:intermediate?35:35,
            cooling?8:dhw?60:intermediate?40:45,
            5.0,12.0,12.0,provenance)
        {
            // A cold tank is *not* automatically safe against condensation.
            VapourTightCondensationProtectionDeclared=false,
            HydraulicTopology=kind==StorageKind.TankInTank?
                StorageHydraulicTopology.TankInTank:StorageHydraulicTopology.DirectSeries,
            Location="Unspecified"
        };
    }
    /// <summary>Creates one unit, or an outer tank and a separate inner DHW inventory atomically.</summary>
    public static PhysicalStoragePlant AddTemplate(PhysicalStoragePlant? current,StorageKind kind)
    {
        var existing=current?.Units??[];
        var used=existing.Select(u=>u.Id).ToHashSet(StringComparer.Ordinal);
        var id=NextId(kind,used);
        var main=Create(kind,id);
        var units=new List<PhysicalStorageUnit>(existing);
        if(kind==StorageKind.TankInTank)
        {
            used.Add(id);
            var innerId=NextId(StorageKind.DhwCylinder,used);
            var inner=Create(StorageKind.DhwCylinder,innerId) with {VolumeLitres=200};
            main=main with {ExchangePartnerStorageId=innerId};
            units.Add(main);units.Add(inner);
        }
        else units.Add(main);
        var next=current is null?new PhysicalStoragePlant(units,ProvenancePrefix+"storage registry; authoring only"):
            current with {Units=units};
        StorageValidator.Validate(next);
        return next;
    }
    /// <summary>Replace the selected tank template; invalidate stale links transactionally.
    /// A tank-in-tank pair is created or retired as a single authoring operation.
    /// </summary>
    public static PhysicalStoragePlant ReplaceTemplate(PhysicalStoragePlant plant,string id,StorageKind kind)
    {
        var original=plant.Units.SingleOrDefault(x=>x.Id==id)
            ??throw new ArgumentException("Storage does not exist: "+id);
        if(plant.Units.Any(x=>x.Id!=id && x.ExchangePartnerStorageId==id))
            throw new InvalidOperationException("Storage is referenced by a tank-in-tank partner; unlink first");
        var units=plant.Units.ToList();
        units.Remove(original);
        if(original.Kind==StorageKind.TankInTank && original.ExchangePartnerStorageId is { } oldInner)
        {
            if(plant.Units.Any(x=>x.Id!=id && (x.ExchangePartnerStorageId==oldInner ||
                 x.BoosterGeneratorId==oldInner)))
                throw new InvalidOperationException("Inner DHW inventory has another dependent connection");
            units.RemoveAll(x=>x.Id==oldInner);
        }
        var replacement=Create(kind,id);
        if(kind==StorageKind.TankInTank)
        {
            var used=units.Select(x=>x.Id).Append(id);
            var innerId=NextId(StorageKind.DhwCylinder,used);
            replacement=replacement with {ExchangePartnerStorageId=innerId};
            units.Add(Create(StorageKind.DhwCylinder,innerId) with {VolumeLitres=200});
        }
        units.Add(replacement);
        var result=plant with {Units=units};
        StorageValidator.Validate(result);
        return result;
    }
    public static bool IsTemplateField(PhysicalStorageUnit unit,string property)=>
        unit.Evidence.StartsWith(ProvenancePrefix,StringComparison.Ordinal) &&
        !(unit.EditedFields??[]).Contains(property,StringComparer.Ordinal);
    public static PhysicalStorageUnit MarkEdited(PhysicalStorageUnit unit,string property)=>unit with
    {
        EditedFields=(unit.EditedFields??[]).Append(property).Distinct(StringComparer.Ordinal).ToArray()
    };
}

/// <summary>Stable ID + readable label; only catalogued devices may be linked in the UI.</summary>
public sealed record StorageConnectionChoice(string Id,string Label);
public static class StorageConnectionChoices
{
    public static string[] SelectIds(IEnumerable<StorageConnectionChoice> available,
        IEnumerable<string> chosen,PhysicalStorageUnit tank,bool generators)
    {
        var catalogue=available.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var selected=chosen.Distinct(StringComparer.Ordinal).ToArray();
        foreach(var id in selected)
            if(!catalogue.ContainsKey(id))throw new ArgumentException($"Unresolved {(generators?"generator":"circuit")}: {id}");
        return selected;
    }
}
