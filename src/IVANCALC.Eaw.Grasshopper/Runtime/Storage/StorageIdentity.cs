using System;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stable owner identity per Zone Manager System Set. Non-physical System Set
/// name changes do not change the ID. Migrated legacy sets use their Stage-A ID.
/// Multiple deliberately shared tanks require the actual equipment graph; this method
/// never merges two separate System Sets merely because their specs coincide.</summary>

/// <summary>Binary-compatible legacy facade for existing EPB Rhino integrations.
/// The domain implementation is the single calculation authority.
/// Keep this name and signature for saved projects and external callers.</summary>
public static class StorageIdentity
{
    public static string GetOrCreate(string systemSetStableId,string? savedPhysicalId)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.PhysicalStorageIdentity.GetOrCreate(systemSetStableId, savedPhysicalId);

    public static string CreateNew()
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.PhysicalStorageIdentity.CreateNew();

    public static void Validate(string id)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Identity.PhysicalStorageIdentity.Validate(id);
}
