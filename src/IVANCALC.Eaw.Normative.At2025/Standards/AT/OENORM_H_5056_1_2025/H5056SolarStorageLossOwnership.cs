using System;
using System.Linq;
using System.Collections.Generic;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Explicit provenance of the *entire* legacy H5056 monthly storage-loss row.
/// The row is indivisible: one physical owner or a fail-closed error.
/// Different storage owners retain their national losses. Matching owners
/// exclude ONLY the same source-owned EN15316-5 store, never an estimated share.
/// No source/owner is inferred from a generator type, service or national preset.
/// </summary>
public sealed record H5056SolarStorageLossOwnership(
    string HeatingLossOwnerId, string DhwLossOwnerId,
    bool HeatingLossIsSinglePhysicalStore, bool DhwLossIsSinglePhysicalStore,
    string Evidence)
{
    /// <summary>Distinct pump IDs require physical evidence, not a generic storage preset.</summary>
    public bool HeatingStoragePumpIndependentOfCollector { get; init; }
    public bool DhwStoragePumpIndependentOfCollector { get; init; }
    public string IndependentPumpEvidence { get; init; } = string.Empty;
}

public static class H5056SolarStorageLossReconciliation
{
    public sealed record Resolution(bool ExcludeHeatingLoss,bool ExcludeDhwLoss,
        string HeatingLossOwnerId,string DhwLossOwnerId,string Source);
    /// <summary>Refuse to count both source-owned collector electricity and the
    /// same unnamed national storage pump. Only a proven physically distinct
    /// pump can remain in H5056's separate auxiliary row.</summary>
    public static void RequireIndependentAuxiliary(Resolution? resolution,
        H5056SolarStorageLossOwnership? evidence,
        IReadOnlyList<double> heatingStorageAux,IReadOnlyList<double> dhwStorageAux)
    {
        if(resolution is null)return;
        if(heatingStorageAux.Count!=12 || dhwStorageAux.Count!=12 ||
            heatingStorageAux.Any(x=>!double.IsFinite(x)||x<0) ||
            dhwStorageAux.Any(x=>!double.IsFinite(x)||x<0))
            throw new InvalidOperationException("EN43-6C5-AUX-VECTOR: invalid national storage pump vector");
        bool provenance=evidence?.IndependentPumpEvidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal)==true;
        if(resolution.ExcludeHeatingLoss && heatingStorageAux.Any(x=>x>1e-9) &&
            (!provenance || evidence?.HeatingStoragePumpIndependentOfCollector!=true))
            throw new InvalidOperationException("EN43-6C5-HEAT-AUX-OWNER: same tank has national heating storage auxiliary without independent pump identity");
        if(resolution.ExcludeDhwLoss && dhwStorageAux.Any(x=>x>1e-9) &&
            (!provenance || evidence?.DhwStoragePumpIndependentOfCollector!=true))
            throw new InvalidOperationException("EN43-6C5-DHW-AUX-OWNER: same tank has national DHW storage auxiliary without independent pump identity");
    }
    public static Resolution Resolve(H5056En15316Part43NativePosting.Posting posting,
        H5056SolarStorageLossOwnership? evidence,
        IReadOnlyList<double> heatingLosses,IReadOnlyList<double> dhwLosses,bool referenceComparison=false)
    {
        ArgumentNullException.ThrowIfNull(posting);
        ArgumentNullException.ThrowIfNull(heatingLosses);
        ArgumentNullException.ThrowIfNull(dhwLosses);
        if(heatingLosses.Count!=12||dhwLosses.Count!=12 ||
            heatingLosses.Any(x=>!double.IsFinite(x)||x<0)||
            dhwLosses.Any(x=>!double.IsFinite(x)||x<0))
            throw new InvalidOperationException("EN43-6C5-LOSS-VECTOR: twelve finite nonnegative loss entries required");
        var hasHeat=heatingLosses.Any(x=>x>1e-9);
        var hasDhw=dhwLosses.Any(x=>x>1e-9);
        if(!hasHeat&&!hasDhw)return new(false,false,"","","NO_OVERLAPPING_NATIONAL_STORAGE_LOSS");
        if(evidence is null||(!evidence.Evidence.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) && !(referenceComparison && evidence.Evidence.StartsWith("REF7Y:REFERENCE_PROJECTION:",StringComparison.Ordinal))))
            throw new InvalidOperationException("EN43-6C5-LOSS-EVIDENCE: nonzero national storage losses require complete owner provenance from Zone Manager");
        if(hasHeat && (!evidence.HeatingLossIsSinglePhysicalStore || string.IsNullOrWhiteSpace(evidence.HeatingLossOwnerId)))
            throw new InvalidOperationException("EN43-6C5-HEAT-OWNER: aggregated/unknown heating storage cannot be subtracted or declared independent");
        if(hasDhw && (!evidence.DhwLossIsSinglePhysicalStore || string.IsNullOrWhiteSpace(evidence.DhwLossOwnerId)))
            throw new InvalidOperationException("EN43-6C5-DHW-OWNER: aggregated/unknown DHW storage cannot be subtracted or declared independent");
        var sourceOwners=posting.Settlements.Select(x=>x.StorageOwnerId).ToHashSet(StringComparer.Ordinal);
        bool skipHeat=hasHeat&&sourceOwners.Contains(evidence.HeatingLossOwnerId);
        bool skipDhw=hasDhw&&sourceOwners.Contains(evidence.DhwLossOwnerId);
        // No partial subtraction from a national vector: replacement is all or nothing.
        return new(skipHeat,skipDhw,evidence.HeatingLossOwnerId,evidence.DhwLossOwnerId,
            evidence.Evidence+";SOURCE_OWNERS="+string.Join(",",sourceOwners.OrderBy(x=>x,StringComparer.Ordinal)));
    }
}
