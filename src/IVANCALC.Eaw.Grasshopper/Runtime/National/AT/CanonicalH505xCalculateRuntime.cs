using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage B: release only canonical-owner-validated numerical definitions, while preserving the
/// FINAL provider-authored H5056/H5057/H5058 payload after Phase43 transformations. In particular,
/// do not replace a solar/DHW-finalized H5056 definition with an earlier StageG snapshot.
/// The earlier snapshot remains in the adapter for traceability, not as a destructive override.
/// </summary>
public static class CanonicalH505xCalculateRuntime
{
    public const string SourceId = "STAGE-G/NUMERICAL-AUTHORITY-RECONCILIATION/7.23.12-STAGE-B";

    public static EawModel ApplyToModel(EawModel model, EawCanonicalH505xNumericalAdapterResult? adapter)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (adapter is null) return model; // Legacy non-Stage-G route remains unchanged.
        if (!adapter.IsCalculationReady)
        {
            var blocked = adapter.Capabilities
                .Where(x => x.State is EawCanonicalH505xCapabilityState.Incomplete or EawCanonicalH505xCapabilityState.Unsupported)
                .Select(x => $"{x.ProviderFamily}:{x.State}:{x.Detail}");
            throw new InvalidOperationException("Canonical numerical adapter is not calculation-ready: " + string.Join("; ", blocked));
        }

        // The existing StageC/Phase43 provider has already merged the independent DHW storage,
        // any accepted solar/PV H5056 routes, and final RLT/cooling definitions. Its typed numerical
        // values are authoritative once the stage-G owner/zone matching is proven.
        var finalizedModel = model.CoreProject is not null ||
            string.Equals(model.AuthoringRoute, "AT_NORMATIVE", StringComparison.Ordinal);
        var h5056 = Release(model.HeatingDhwDefinitions, adapter.HeatingDhwDefinitions,
            x => new[] { x.ZoneId.Value }, "H5056", uniqueOwners: true, requireFinal: finalizedModel);
        var h5057 = Release(model.RltDefinitions, adapter.RltDefinitions,
            x => new[] { x.VentilationId.Value }, "H5057", uniqueOwners: true, requireFinal: finalizedModel);
        var h5058 = Release(model.CoolingDefinitions, adapter.CoolingDefinitions,
            x => x.ZoneIds.Select(z => z.Value), "H5058", uniqueOwners: false, requireFinal: finalizedModel);

        // H5059 is provider-owned and not part of the canonical HVAC graph; exact typed parity
        // prevents a Lighting preset/zone override from being silently dropped by StageC.
        var lighting = model.LightingDefinitions;
        if (adapter.LightingProviderBound && !finalizedModel && lighting.Count == 0)
            lighting = adapter.LightingDefinitions; // Authoring-only caller, no finalized StageC model.
        if (adapter.LightingProviderBound)
        {
            if (!EquivalentMultiset(lighting, adapter.LightingDefinitions))
                throw new InvalidOperationException("H5059 numerical binding mismatch: StageC lighting definitions differ from the effective Zone Manager provider payload. No default or first-segment fallback is permitted.");
            ValidateLightingShares(lighting);
        }

        if (string.Equals(adapter.NumericalBindingStatus, "ZONE_MANAGER_STATIC_FINAL", StringComparison.Ordinal))
        {
            if (!Equivalent(h5056, adapter.FinalHeatingDhwDefinitions ?? Array.Empty<H5056HeatingDhwDefinition>())
                || !Equivalent(h5057, adapter.FinalRltDefinitions ?? Array.Empty<H5057RltDefinition>())
                || !Equivalent(h5058, adapter.FinalCoolingDefinitions ?? Array.Empty<H5058CoolingDefinition>()))
                throw new InvalidOperationException("EAW-STATIC-FINAL-902: StageC changed Zone Manager's finalized H505x physical definitions; calculate is blocked.");
        }
        var effectiveAdapter = adapter with
        {
            FinalHeatingDhwDefinitions = h5056,
            FinalRltDefinitions = h5057,
            FinalCoolingDefinitions = h5058,
            FinalLightingDefinitions = lighting,
            NumericalBindingStatus = "FINAL_PROVIDER_PAYLOAD_OWNER_VALIDATED",
        };
        return model with
        {
            HeatingDhwDefinitions = h5056,
            RltDefinitions = h5057,
            CoolingDefinitions = h5058,
            LightingDefinitions = lighting,
            CanonicalH505xNumericalAdapter = effectiveAdapter,
            ValueFingerprint = EawFingerprint.Of(new
            {
                model.ValueFingerprint,
                CanonicalH505x = effectiveAdapter.SchemaVersion,
                effectiveAdapter.NumericalBindingStatus,
                H5056 = h5056,
                H5057 = h5057,
                H5058 = h5058,
                H5059 = lighting,
            }),
        };
    }

    // Finalize a lossless imported H5056 payload at authoring time. The early
    // graph snapshot is retained as provenance: it must not claim a second
    // heating owner. Final rows, partition rows and Calculate now share the
    // same input. A stored legacy declaration is still needed for the
    // assessment and compatibility admission, not for replacing these rows.
    public const string ImportedHeatingBindingStatus = "FINAL_IMPORTED_PHYSICAL_HEATING_OWNER_VALIDATED";

    public static EawModel ReleaseImportedHeating(EawModel model,BuildingModelSnapshot building)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(building);
        if(model.InstalledPhysicalSelection is null&&model.InstalledT59ApSelection is null)return model;
        if(model.CanonicalH505xNumericalAdapter is not {} adapter)return model;
        AssertCalculatePayload(model);
        if(adapter.NumericalBindingStatus==ImportedHeatingBindingStatus)return model;
        if(adapter.HeatingDhwDefinitions.Count!=0||(adapter.FinalHeatingDhwDefinitions??adapter.HeatingDhwDefinitions).Count!=0||
           model.HeatingDhwDefinitions.Count!=1)
            throw new InvalidOperationException("Imported local heating cannot displace an existing canonical heating owner.");
        var final=adapter with {
            FinalHeatingDhwDefinitions=model.HeatingDhwDefinitions,
            NumericalBindingStatus=ImportedHeatingBindingStatus};
        // Recompute the real static projection rather than updating the
        // fingerprint of an old empty heating snapshot.
        var staticSnapshot=model.StaticPhysicalSystemSnapshot is null?null:
            StaticPhysicalSystemResolver.Resolve(building,final,model.Systems);
        var bound=model with {CanonicalH505xNumericalAdapter=final,StaticPhysicalSystemSnapshot=staticSnapshot,
            ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,final.NumericalBindingStatus,final.FinalHeatingDhwDefinitions,
                Static=staticSnapshot?.ValueFingerprint})};
        AssertCalculatePayload(bound);
        return bound;
    }

    internal static EawCalculationRequest ReleaseMonthlyServices(EawModel model,EawCalculationRequest request)
    {
        AssertCalculatePayload(model);
        var adapter=model.CanonicalH505xNumericalAdapter;
        if(adapter is null)return request;
        var heating=adapter.FinalHeatingDhwDefinitions??adapter.HeatingDhwDefinitions;
        var air=adapter.FinalRltDefinitions??adapter.RltDefinitions;
        var cooling=adapter.FinalCoolingDefinitions??adapter.CoolingDefinitions;
        // Older archive imports predate final heating rows. Only the verified
        // import boundary may supply their missing local declaration.
        if(heating.Count==0&&(model.InstalledPhysicalSelection is not null||model.InstalledT59ApSelection is not null))
            return request;
        if(!Equivalent(request.HeatingDhwDefinitions,heating)||!Equivalent(request.RltDefinitions,air)||
           !Equivalent(request.CoolingDefinitions,cooling))
            throw new InvalidOperationException("Monthly service request diverged from the final EPB Model graph.");
        return request with {HeatingDhwDefinitions=heating,RltDefinitions=air,CoolingDefinitions=cooling};
    }

    public static void AssertCalculatePayload(EawModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var adapter = model.CanonicalH505xNumericalAdapter;
        if (adapter is null) return;
        // Static inputs are already resolved in StageG. Forbid stale static tables being
        // carried beside a different numerical payload. This is a one-way invariant.
        if(model.StaticPhysicalSystemSnapshot is { } staticSnapshot &&
            staticSnapshot.NumericalPayloadFingerprint != StaticPhysicalSystemResolver.NumericalFingerprint(adapter))
            throw new InvalidOperationException("Calculate blocked: static Zone Manager parameters are stale relative to the H505x numerical authoring payload.");
        if (!adapter.IsCalculationReady) throw new InvalidOperationException("Calculate blocked: canonical numerical adapter is not ready.");
        // The generic EPW input owns a resolved hourly M2 payload, not a prematurely
        // materialized AT monthly/H505x model. The immutable adapter and static fingerprint
        // are still verified above. H505x definitions must remain empty until the Stage-H
        // monthly bridge projects the FINAL provider definitions (not the early snapshot).
        if (string.Equals(model.AuthoringRoute, "HOURLY_EPW", StringComparison.Ordinal)
            && model.CoreProject is null && model.ResolvedEpbModel is not null)
        {
            if (model.HeatingDhwDefinitions.Count != 0 || model.RltDefinitions.Count != 0
                || model.CoolingDefinitions.Count != 0 || model.LightingDefinitions.Count != 0)
                throw new InvalidOperationException("Calculate blocked: HOURLY_EPW authoring model contains prematurely materialized H505x definitions; only the Stage-H monthly bridge may release them.");
            return;
        }
        var graphHeating = adapter.FinalHeatingDhwDefinitions ?? adapter.HeatingDhwDefinitions;
        // Older serialized inputs can still have an empty final adapter. Newly
        // authored imports own final rows, but never masquerade as original
        // Stage-G graph nodes. Verify the declaration against the finalized input.
        var imported=adapter.NumericalBindingStatus==ImportedHeatingBindingStatus;
        if(imported&&(model.InstalledPhysicalSelection is null)==(model.InstalledT59ApSelection is null))
            throw new InvalidOperationException("Imported local heating requires exactly one physical declaration.");
        bool ImportedOrLegacyRowsMatch()=>adapter.HeatingDhwDefinitions.Count==0&&
            (imported?graphHeating.Count==1&&Equivalent(model.HeatingDhwDefinitions,graphHeating):graphHeating.Count==0);
        var heatingMatches = Equivalent(model.HeatingDhwDefinitions, graphHeating);
        if (model.InstalledPhysicalSelection is {} source)
        {
            var frozen = source.Freeze();
            var zones = model.CoreProject?.UseZones;
            if(model.HeatingDhwDefinitions.Count!=1)throw new InvalidOperationException("A single finalized heating row is required.");
            frozen.RequireBoundDefinition(model.HeatingDhwDefinitions[0]);
            heatingMatches = ImportedOrLegacyRowsMatch()
                && zones is {Count:1} && zones[0].Id == frozen.ZoneId
                && zones[0].UsageProfileId.Value == frozen.Equipment.UsageProfileId
                && EawFingerprint.Of(source.ClimateAndAssessment) == EawFingerprint.Of(frozen.ClimateAndAssessment)
                && (model.InstalledCatalogInputs is null ||
                    EawFingerprint.Of(model.InstalledCatalogInputs) == EawFingerprint.Of(frozen.ClimateAndAssessment));
            PhysicalAuthoringRuntime.RequirePartitionParity(model);
        }
        if(model.InstalledT59ApSelection is {} t59)
        {
            heatingMatches=ImportedOrLegacyRowsMatch()&&Equivalent(model.HeatingDhwDefinitions,new[]{T59AuthoringRuntime.Definition(t59)});
            PhysicalAuthoringRuntime.RequirePartitionParity(model);
        }
        if (!heatingMatches
            || !Equivalent(model.RltDefinitions, adapter.FinalRltDefinitions ?? adapter.RltDefinitions)
            || !Equivalent(model.CoolingDefinitions, adapter.FinalCoolingDefinitions ?? adapter.CoolingDefinitions))
            throw new InvalidOperationException("Calculate blocked: EPB Model numerical definitions diverged from the owner-validated effective H505x payload.");
        if (adapter.LightingProviderBound && !EquivalentMultiset(model.LightingDefinitions,
                adapter.FinalLightingDefinitions ?? adapter.LightingDefinitions))
            throw new InvalidOperationException("Calculate blocked: EPB Model H5059 lighting definitions diverged from the typed provider payload.");
    }

    private static IReadOnlyList<T> Release<T>(IReadOnlyList<T> finalized, IReadOnlyList<T> canonical,
        Func<T, IEnumerable<string>> owners, string family, bool uniqueOwners, bool requireFinal)
    {
        if (finalized.Count == 0)
        {
            if (requireFinal && canonical.Count != 0)
                throw new InvalidOperationException($"{family} missing finalized StageC definitions; refusing to replace missing provider output with an early canonical snapshot.");
            return canonical; // Backwards-compatible empty-model handoff used by authoring-only callers.
        }
        var expected = canonical.SelectMany(owners).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var actual = finalized.SelectMany(owners).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (expected.Length == 0 || !actual.SequenceEqual(expected, StringComparer.Ordinal))
            throw new InvalidOperationException($"{family} canonical ownership mismatch: StageC finalized zones/services [{string.Join(",", actual)}] differ from validated StageG [{string.Join(",", expected)}].");
        if (uniqueOwners && actual.Length != actual.Distinct(StringComparer.Ordinal).Count())
            throw new InvalidOperationException($"{family} multiple finalized numerical definitions claim the same owner. No implicit load allocation is supported.");
        return finalized;
    }

    private static void ValidateLightingShares(IReadOnlyList<EawLightingSystemDefinition> definitions)
    {
        foreach (var group in definitions.GroupBy(x => x.H5059.ZoneId.Value, StringComparer.Ordinal))
        {
            var share = group.Sum(x => x.H5059.AreaFraction);
            if (!double.IsFinite(share) || Math.Abs(share - 1.0) > 0.000001 || group.Any(x => !double.IsFinite(x.H5059.AreaFraction) || x.H5059.AreaFraction <= 0))
                throw new InvalidOperationException($"H5059 lighting area-share invalid for zone {group.Key}: {share:G17}.");
        }
    }

    private static bool Equivalent<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) =>
        string.Equals(EawFingerprint.Of(a), EawFingerprint.Of(b), StringComparison.Ordinal);

    private static bool EquivalentMultiset<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) =>
        a.Count == b.Count && a.Select(x => EawFingerprint.Of(x)).OrderBy(x => x, StringComparer.Ordinal)
            .SequenceEqual(b.Select(x => EawFingerprint.Of(x)).OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);
}
