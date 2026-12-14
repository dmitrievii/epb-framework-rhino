using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Stage J.4: one physical EN 16798-5-1 air-transport energy vector and one
/// existing H5050 carrier ledger. H5057 is a NATIONAL METHOD / classification
/// authority, not a second fan model. An EN16798 physical fan replaces the
/// COMPLETE set of H5057 zonal fan-transport aggregates, never an invented
/// zonal fan allocation or an additive electrical receipt.
/// This method does not certify national equivalence under H5057-1 §5.3;
/// applicability and generator/coil ownership require separate closure.
/// </summary>
public static class H5050UnifiedVentilationEnergy
{
    public sealed record Fan(string DeviceId, MonthlyValues<EnergyKWh> Electricity,
        string IndependentPhysicalSource, string FrozenEquipmentEvidence);
    public sealed record CommitResult(H5050ScenarioInput Input,
        IReadOnlyList<string> ReplacedH5057AggregatePaths,
        IReadOnlyList<string> PhysicalDevices,
        double NationalFanKilowattHours, double PhysicalFanKilowattHours,
        string Status);

    private static void Hold(bool ok, string why)
    { if (!ok) throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: " + why); }
    private static bool Near(double a,double b) =>
        Math.Abs(a-b) <= 1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static bool IsFrozenSource(string? value) =>
        value is not null && (value.StartsWith("MODEL:",StringComparison.Ordinal) ||
        value.StartsWith("MEASURED:",StringComparison.Ordinal) ||
        value.StartsWith("PRODUCT:",StringComparison.Ordinal));
    private static bool IsH5057FanAggregate(H5050MonthlyEnergyFlow row) =>
        !row.IsExport && row.Carrier==H5050EnergyCarrier.Electricity &&
        row.Use==H5050EnergyUse.Ventilation && row.NativeAuxiliaryComponents.Count==1 &&
        row.NativeAuxiliaryComponents[0] is { } c &&
        c.SourceComponentPath.StartsWith("H5057/",StringComparison.Ordinal) &&
        c.SourceComponentPath.EndsWith("/AIR_TRANSPORT_FAN_TRANSFER",StringComparison.Ordinal) &&
        c.Owner=="VENTILATION" && !c.IsSingleDeviceVerified &&
        string.IsNullOrWhiteSpace(c.PhysicalDeviceId);

    /// <summary>
    /// FULL-COVERAGE operation. Caller proves every fan in the frozen AHU topology
    /// is represented in the physical source-year, including zero-energy devices.
    /// The only allowed displaced H5050 rows are the pure H5057 ventilation-fan
    /// aggregates. Other ventilation electricity (controls, separate AHUs, etc.)
    /// is blocked until it has a distinct non-overlapping source-backed boundary.
    /// </summary>
    public static CommitResult Commit(H5050ScenarioInput original,
        IReadOnlyList<Fan> executedFans)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(executedFans);
        Hold(original.SourceInputsClosed, "national source inputs not closed");
        Hold(original.Scenario is H5050ScenarioKind.RealSiteClimate or
            H5050ScenarioKind.RealReferenceClimate, "not a real physical climate scenario");
        Hold(executedFans.Count>0, "empty completed physical AHU fan roster");
        Hold(executedFans.All(f=>!string.IsNullOrWhiteSpace(f.DeviceId) &&
            IsFrozenSource(f.FrozenEquipmentEvidence) &&
            IsFrozenSource(f.IndependentPhysicalSource) &&
            Enumerable.Range(0,12).All(m=>double.IsFinite(f.Electricity[m]) && f.Electricity[m]>=0)),
            "invalid energy, source identity or immutable equipment evidence");
        Hold(executedFans.Select(f=>f.DeviceId).Distinct(StringComparer.Ordinal).Count()==executedFans.Count,
            "duplicated physical fan DeviceId");
        var before=original.Ledger.Flows;
        // If already materialized, do not add again. Require exact per-month
        // equality and an exclusive roster; differences are a conflicting post.
        var existing=before.Where(r=>!r.IsExport &&
            r.SourceId.StartsWith("EN16798-5-1/DEVICE:",StringComparison.Ordinal)).ToArray();
        if(existing.Length>0)
        {
            Hold(existing.Length==executedFans.Count &&
                !before.Any(IsH5057FanAggregate),"partial or conflicting second physical posting");
            var byId=executedFans.ToDictionary(f=>f.DeviceId,StringComparer.Ordinal);
            foreach(var row in existing)
            {
                var id=row.SourceId["EN16798-5-1/DEVICE:".Length..];
                Hold(byId.TryGetValue(id,out var f) && f is not null &&
                    row.Use==H5050EnergyUse.Ventilation &&
                    row.Carrier==H5050EnergyCarrier.Electricity &&
                    row.NativeAuxiliaryComponents.Count==1 &&
                    row.NativeAuxiliaryComponents[0].PhysicalDeviceId==id &&
                    Enumerable.Range(0,12).All(m=>Near(row.EnergyKilowattHours[m],f.Electricity[m])),
                    "repeat submission differs from the committed physical fan source");
            }
            Hold(before.Where(r=>!r.IsExport && r.Use==H5050EnergyUse.Ventilation)
                .Count()==existing.Length,"another ventilation electricity stream overlaps physical fans");
            return new(original,Array.Empty<string>(),byId.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
                0,executedFans.Sum(f=>f.Electricity.AnnualSum),"IDEMPOTENT_SAME_PHYSICAL_SOURCE");
        }
        Hold(!before.Any(r=>!r.IsExport &&
            r.SourceId.StartsWith("EN16798-5-1/DEVICE:",StringComparison.Ordinal)),
            "partial previously posted ventilation devices");
        var originalFanRows=before.Where(IsH5057FanAggregate).ToArray();
        Hold(originalFanRows.Length>0,
            "no source-identified H5057 fan aggregates to replace (do not add blind energy)");
        // This intentionally rejects an unmapped 2nd system, non-electric fan
        // carrier, or mixed-controls ventilation row instead of guessing shares.
        Hold(before.Where(r=>!r.IsExport && r.Use==H5050EnergyUse.Ventilation)
                .All(IsH5057FanAggregate),
            "unidentified ventilation carrier or device outside the complete fan replacement boundary");
        foreach(var row in originalFanRows)
        {
            var c=row.NativeAuxiliaryComponents[0];
            try { H5050NativeAuxiliaryProvenance.Validate(row.EnergyKilowattHours,row.NativeAuxiliaryComponents); }
            catch (InvalidOperationException e)
            { throw new InvalidOperationException("STAGEJ4-UNIFIED-VENTILATION-HOLD: invalid original H5057 fan aggregate: "+e.Message,e); }
            Hold(Enumerable.Range(0,12).All(m=>double.IsFinite(row.EnergyKilowattHours[m]) &&
                row.EnergyKilowattHours[m]>=0),"non-finite source monthly H5057 fan balance");
            Hold(!string.IsNullOrWhiteSpace(c.NormativeSource),"unattributed national source");
        }
        var paths=originalFanRows.Select(r=>r.NativeAuxiliaryComponents[0].SourceComponentPath).ToArray();
        Hold(paths.Distinct(StringComparer.Ordinal).Count()==paths.Length,
            "national H5057 zone fan aggregate occurs twice");
        var fanIds=executedFans.Select(f=>f.DeviceId).ToHashSet(StringComparer.Ordinal);
        Hold(!before.SelectMany(r=>r.NativeAuxiliaryComponents)
            .Any(c=>fanIds.Contains(c.PhysicalDeviceId)),
            "the same physical fan already appears in another national auxiliary component");
        var physicalRows=executedFans.OrderBy(f=>f.DeviceId,StringComparer.Ordinal).Select(f=>
            new H5050MonthlyEnergyFlow(H5050EnergyUse.Ventilation,H5050EnergyCarrier.Electricity,
                f.Electricity,"EN16798-5-1/DEVICE:"+f.DeviceId)
            {
                NativeAuxiliaryComponents=new[]{new H5050NativeAuxiliaryComponent(
                    "EN16798-5-1/DEVICE:"+f.DeviceId,"VENTILATION",f.Electricity,
                    f.IndependentPhysicalSource,true)
                    {PhysicalDeviceId=f.DeviceId,FrozenDeviceEvidence=f.FrozenEquipmentEvidence}}
            }).ToArray();
        foreach(var row in physicalRows)
            H5050NativeAuxiliaryProvenance.Validate(row.EnergyKilowattHours,row.NativeAuxiliaryComponents);
        var changed=before.Where(r=>!IsH5057FanAggregate(r)).Concat(physicalRows).ToArray();
        var ledger=original.Ledger with {Flows=Array.AsReadOnly(changed)};
        var former=originalFanRows.Sum(r=>r.EnergyKilowattHours.AnnualSum);
        var physical=executedFans.Sum(f=>f.Electricity.AnnualSum);
        Hold(Near(ledger.AnnualImportedKilowattHours-original.Ledger.AnnualImportedKilowattHours,
            physical-former),"H5050 mass/energy delta differs from the displaced national fan energy");
        var result=original with {Ledger=ledger,SourceNote=original.SourceNote+
            " | EN16798-5-1 physical AHU fans; H5057-1 national classification, full aggregate substitution (national equivalence NOT certified)"};
        return new(result,paths,executedFans.Select(f=>f.DeviceId).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            former,physical,"PHYSICAL_AHU_FANS_POSTED_ONCE_TO_EXISTING_H5050; H5057_EQUIVALENCE_REQUIRES_SEPARATE_CHECK");
    }
}
