using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Guarded request preparation for a full monthly qualification run. The installed
/// registry is the parameter authority. No alternative numerical solver, no draft admission,
/// and no shared-device allocation inferred from zone rows.</summary>
public static class MonthlyEquipmentBinding
{
    public sealed record Prepared(EawCalculationRequest Request, string RegistryFingerprint,
        IReadOnlyList<CrossMethodEquipmentProjection.Receipt> Parameters)
    {
        public bool StatutoryAdmission => false;
    }
    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("REF3F-HOLD: " + detail);
    }
    public static Prepared Prepare(EquipmentAdmission.Snapshot snapshot,
        EawCalculationRequest request, CrossMethodEquipmentProjection.Manifest manifest)
    {
        Require(snapshot.CanonicalDraft?.Model is not null && snapshot.Issues.Length == 0 &&
            snapshot.CanonicalDraft.Issues.Length == 0, "Unresolved installed graph");
        Require(request.Project.UseZones.Count == 1 && request.HeatingDhwDefinitions.Count == 1 &&
            request.Project.UseZones.Single().Id == request.HeatingDhwDefinitions.Single().ZoneId,
            "Only an exclusive single-zone combined plant is qualified; no duplicated nameplates");
        Require(snapshot.Plants.Length == 1 && snapshot.Plants[0].Plant.Generators.Count == 1 &&
            snapshot.Storage?.Units.Count == 1 && snapshot.Curves.Length == 0 && snapshot.UnexecutedSettings.Length == 0,
            "Only one installed generator and one cylinder; unresolved equipment not admitted");
        Require(request.NativeBoilerCandidates.Count == 0 && request.NativeHeatPumpCandidates.Count == 0 &&
            request.NativeSharedHeatPumpPlantEvidence.Count == 0 && request.NativeEn48HeatingCandidates.Count == 0 &&
            request.NativeChpCandidates.Count == 0 && request.NativeDistrictEnergyCandidates.Count == 0 &&
            request.NativeSolarThermalPostingsByClimate.Count == 0 && request.NativeSharedThermalServicePlansByClimate.Count == 0 &&
            request.MonthlyEnergyNeedOverride is null && request.ClimateOverride is null && !request.UseOibReferenceBoilerCoefficientsInAllowableScenarios,
            "Competing source or diagnostic override");
        var input = request.HeatingDhwDefinitions.Single();
        Require(input.NativeGeneratorIdentity?.SystemId == snapshot.Plants[0].SetId &&
            input.HeatingStorageAuthoring is null && input.StorageTopology.Count == 1 &&
            input.DhwTopology?.LossInput.StorageType == H5056DhwStorageType.IndirectPost1994 &&
            input.DwellingUnitContext is null,
            "Only one explicitly owned indirect cylinder and matching plant identity");
        var result = CrossMethodEquipmentProjection.Project(snapshot, snapshot.CanonicalDraft!.Model!,
            request.HeatingDhwDefinitions, manifest).Single();
        Require(result.Issues.Count == 0 && result.Receipts.Count == 2 &&
            result.Receipts.Count(r => r.Unit == "kW") == 1 && result.Receipts.Count(r => r.Unit == "L") == 1,
            "Incomplete installed parameter projection: " + string.Join("; ", result.Issues));
        var candidate = result.Candidate;
        var graph = snapshot.AuthoredGraph ?? throw new InvalidOperationException("REF3F-HOLD: missing authored graph");
        var instances = snapshot.AuthoredProjection?.Instances ?? throw new InvalidOperationException("REF3F-HOLD: missing emitter instances");
        Require(graph.Circuits.Length == 1 && instances.Length == 1, "Ambiguous circuit or emitter ownership");
        var comparison = HydronicEquipmentContracts.CompareNationalHeating(graph, instances, [candidate]).Single();
        Require(comparison.Comparable && comparison.EmitterClassMatches && comparison.TemperaturesMatch,
            "Monthly emitter or circuit temperature differs from installed equipment");
        Require(InstalledEquipmentContracts.CompareNational(snapshot, snapshot.CanonicalDraft!.Model!, [candidate]).All(x => x.IdentityMatched),
            "Projected equipment identities did not reconcile");
        return new(request with { HeatingDhwDefinitions = Array.AsReadOnly(new[] { candidate }) },
            snapshot.Fingerprint, result.Receipts);
    }
}
