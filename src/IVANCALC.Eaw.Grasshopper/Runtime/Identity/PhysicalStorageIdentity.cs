using System;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Identity;

using IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stable owner identity per Zone Manager System Set. Non-physical System Set
/// name changes do not change the ID. Migrated legacy sets use their Stage-A ID.
/// Multiple deliberately shared tanks require the actual equipment graph; this method
/// never merges two separate System Sets merely because their specs coincide.</summary>
public static class PhysicalStorageIdentity
{
    public static string GetOrCreate(string systemSetStableId,string? savedPhysicalId)
    {
        if(!string.IsNullOrWhiteSpace(savedPhysicalId))
        {
            Validate(savedPhysicalId);return savedPhysicalId;
        }
        if(string.IsNullOrWhiteSpace(systemSetStableId))
            throw new InvalidOperationException("EN15316-5-6C6-ID: Zone Manager System Set must have stable identity");
        // A global default set ID exists in every Grasshopper document. Deriving
        // a tank ID only from the System Set would alias different buildings.
        // Generate once in the Zone Manager, persist to GH serialization, and
        // always reuse the serialized ID on subsequent loads.
        return CreateNew();
    }
    public static string CreateNew() => "STORAGE_"+Guid.NewGuid().ToString("N").ToUpperInvariant();
    public static void Validate(string id)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>128 || id.AnyInvalid())
            throw new InvalidOperationException("EN15316-5-6C6-ID: invalid physical storage identity");
    }
    private static bool AnyInvalid(this string id)
    {
        foreach(var ch in id)
            if(!(char.IsLetterOrDigit(ch)||ch=='_'||ch=='-'||ch==':'||ch=='.'))return true;
        return false;
    }
}
