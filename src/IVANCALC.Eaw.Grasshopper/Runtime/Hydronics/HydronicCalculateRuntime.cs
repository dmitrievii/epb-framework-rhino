using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Opt-in physical tank transaction, from the SAME EN48 hourly fuel and
/// water generation already evaluated by Calculate. Strictly non-additive,
/// source-exclusive and never a second dispatcher or a DHW-service allocator.</summary>
public static class HydronicCalculateRuntime
{
    public static IReadOnlyList<En48HydronicStorageBridge.Receipt> FromCalculate(
        EawModel model, IReadOnlyList<En48NativeHourlyGenerationLedger> generatorLedgers,
        HourlyGenerationProductionRuntime.Projection otherGeneration)
    {
        var bindings=model.HydronicBindings;
        if(bindings.Count==0)return Array.Empty<En48HydronicStorageBridge.Receipt>();
        var frozen=model.Systems?.FrozenEn48Heaters ?? Array.Empty<En15316Part48FrozenHeaterContract>();
        if(bindings.Select(b=>b.PhysicalTankId).Distinct(StringComparer.Ordinal).Count()!=bindings.Count ||
           bindings.Select(b=>b.HeaterId).Distinct(StringComparer.Ordinal).Count()!=bindings.Count)
            throw new InvalidOperationException("EN48-6F4-HYDRONIC-DUPLICATE_TANK_OR_SOURCE");
        var receipts=new List<En48HydronicStorageBridge.Receipt>();
        foreach(var b in bindings)
        {
            if(otherGeneration.Plants.Any(p=>p.SystemId==b.SystemSetId && p.StorageHours is {Count:>0}))
                throw new InvalidOperationException("EN48-6F4-HYDRONIC-OTHER_STORAGE_ALREADY_OWNS_SYSTEM");
            var f=frozen.Where(x=>x.Authoring.HeaterId==b.HeaterId &&
                x.Authoring.SystemSetId==b.SystemSetId).ToArray();
            var l=generatorLedgers.Where(x=>x.SystemSetId==b.SystemSetId &&
                x.RoomId==b.ZoneId && x.ClimateScenarioId==b.ClimateScenarioId &&
                x.Hours.All(h=>h.HeaterId==b.HeaterId)).ToArray();
            if(f.Length!=1 || l.Length!=1)
                throw new InvalidOperationException("EN48-6F4-HYDRONIC-MISSING_EXCLUSIVE_GENERATOR");
            receipts.Add(En48HydronicStorageBridge.Accept(l[0],f[0],b));
        }
        return receipts.AsReadOnly();
    }

    /// <summary>Commit the existing multi-source EN15316-5 plant exactly once.
    /// Prevent a second independent storage controller from owning the same tank.</summary>
    public static IReadOnlyList<SharedEn48StorageTransaction.Result> FromCalculateShared(
        EawModel model, IReadOnlyList<En48NativeHourlyGenerationLedger> generatorLedgers,
        HourlyGenerationProductionRuntime.Projection otherGeneration)
    {
        var bindings=model.SharedHydronicBindings;
        if(bindings.Count==0)return Array.Empty<SharedEn48StorageTransaction.Result>();
        var existing=model.HydronicBindings.Select(b=>b.PhysicalTankId)
            .ToHashSet(StringComparer.Ordinal);
        if(bindings.Select(b=>b.AuthoredPlan.Storage.PhysicalStorageId)
            .Distinct(StringComparer.Ordinal).Count()!=bindings.Count)
            throw new InvalidOperationException("EN48-6F4R1-SHARED-DUPLICATE_PHYSICAL_TANK");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var results=new List<SharedEn48StorageTransaction.Result>();
        foreach(var b in bindings)
        {
            if(existing.Contains(b.AuthoredPlan.Storage.PhysicalStorageId))
                throw new InvalidOperationException("EN48-6F4R1-SHARED-OTHER_STORAGE_OWNS_TANK");
            if(otherGeneration.Plants.Any(p=>p.SystemId==b.SystemSetId && p.StorageHours is {Count:>0}))
                throw new InvalidOperationException("EN48-6F4R1-SHARED-OTHER_CONTROLLER_OWNS_STORAGE");
            foreach(var stove in b.Stoves)
                if(!ids.Add(stove.Frozen.Authoring.HeaterId))
                    throw new InvalidOperationException("EN48-6F4R1-SHARED-DUPLICATE_HEATER_TRANSACTION");
            results.Add(SharedEn48StorageTransaction.Execute(b,generatorLedgers));
        }
        return results.AsReadOnly();
    }
}
