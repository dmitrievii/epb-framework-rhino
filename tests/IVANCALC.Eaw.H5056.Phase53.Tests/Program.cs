using IVANCALC.Eaw.Normative.At2025.H5056_1;

var failures = new List<string>();

Run("Phase 5.3 finding registry is complete and target-independent", () =>
{
    var expected = new[] { "AUD-H5056-001", "AUD-H5056-003", "AUD-H5056-004", "AUD-H5056-006", "AUD-H5056-007", "AUD-H5056-008", "AUD-H5056-009", "AUD-H5056-010" };
    var actual = H5056ConventionalGeneratorSourceSemantics.All.Select(x => x.FindingId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
    Equal(actual, expected.OrderBy(x => x, StringComparer.Ordinal).ToArray(), "Phase 5.3 source-semantic register");
    Assert(H5056ExecutionProfiles.ReconciledProduction.ProductionEligible, "Reconciled production profile must remain executable.");
    Assert(!H5056ExecutionProfiles.ReconciledProduction.UsesH5056Part2Targets, "Production profile must never use H 5056-2 targets.");
    Assert(!H5056ExecutionProfiles.TargetImpliedHiddenStateDiagnostics.ProductionEligible && H5056ExecutionProfiles.TargetImpliedHiddenStateDiagnostics.ValidationOnly,
        "Target-implied hidden states must be evidence-only.");
    Throws<InvalidOperationException>(() => H5056ExecutionProfiles.EnsurePermitted(H5056ExecutionProfileKind.TargetImpliedHiddenStateDiagnostics, false));
});

Run("AUD-H5056-009 current 0.20 row is production; 0.24 is legacy evidence", () =>
{
    var nwg = H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.NwgDistrictHeating60_35).PreBalanceParameters
        ?? throw new InvalidOperationException("NWG district preset must expose a pre-balance row.");
    Nearly(nwg.PipeHeatEmissionWattsPerMetreKelvin, 0.20, 1e-12);
    Nearly(H5056PipeInsulationCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 20.0), 0.20, 1e-12);
    Nearly(H5056PipeInsulationCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.EqualDiameterPre2025, 20.0), 0.24, 1e-12);
    var legacy = H5056ExecutionProfiles.LegacyPre2025PipeRowEvidence;
    Assert(legacy.ValidationOnly && !legacy.ProductionEligible && legacy.ChangesPrinted2025SourceValues,
        "Legacy 0.24 profile must remain validation-only and non-production.");
});

Run("AUD-H5056-006 Eq.114 no-storage branch is an explicit non-source-closed reconciliation", () =>
{
    foreach (var preset in new[] { H5056HeatingDhwPreset.EfhGasCombination70_55, H5056HeatingDhwPreset.MfhGasCombinationPost1994 })
    {
        var row = H5056HeatingGenerationCatalog.Resolve(preset);
        Assert(row.IsCombined && !row.HasDhwStorage, $"{preset} must discriminate the no-storage combined-boiler branch.");
        Assert(row.CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy,
            $"{preset} must expose the named Eq.48-analogy basis.");
        Assert(row.Eq114SourceStatus == H5056Eq114SourceStatus.ReconciledNoStorageSourceGapEq48Analogy && !row.Eq114PrintedStorageTemperatureIsDefined,
            $"{preset} must not claim a printed Eq.114 storage temperature.");
        var finding = H5056ConventionalGeneratorSourceSemantics.ForPreset(preset).Single(x => x.FindingId == "AUD-H5056-006");
        Assert(finding.State == H5056ConventionalGeneratorSemanticState.NamedReconciliation && !finding.SourceSemanticsClosed,
            "Eq.114 no-storage semantics must remain named reconciliation / SourceClosed=false.");
    }
});

Run("AUD-H5056-008 shared biomass screw remains named reconciliation, never target-selected", () =>
{
    foreach (var preset in new[] { H5056HeatingDhwPreset.EfhPelletLowTemperature70_55, H5056HeatingDhwPreset.MfhPelletCondensing70_55 })
    {
        var aux = H5056AuxiliaryEnergyCatalog.Resolve(preset);
        Assert(aux.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw, $"{preset} must discriminate biomass screw topology.");
        var finding = H5056ConventionalGeneratorSourceSemantics.ForPreset(preset).Single(x => x.FindingId == "AUD-H5056-008");
        Assert(finding.State == H5056ConventionalGeneratorSemanticState.NamedReconciliation && finding.ProductionExecutionAllowed && !finding.SourceSemanticsClosed,
            "Combined biomass screw split must be executable only as a non-source-closed reconciliation.");
        Assert(H5056ExecutionProfiles.ReconciledProduction.DecisionIds.Contains(H5056HeatingGenerationInterpretationProfiles.CombinedBiomassAuxiliaryLiteralSplit),
            "Named literal split decision must be present in the production/reconciliation profile.");
    }
});

Run("AUD-H5056-004 Eq.236 undefined P_TW,BE fails closed", () =>
{
    var f = H5056ConventionalGeneratorSourceSemantics.Eq236UndefinedPower;
    Assert(f.State == H5056ConventionalGeneratorSemanticState.BlockedSourceGap && !f.ProductionExecutionAllowed && !f.SourceSemanticsClosed,
        "Eq.236 source gap must be classified blocked.");
    var ex = Throws<InvalidOperationException>(() => H5056ConventionalGeneratorSourceSemantics.ThrowEq236UndefinedPower());
    Assert(ex.Message.Contains(H5056ConventionalGeneratorSourceSemantics.Eq236UndefinedPowerError, StringComparison.Ordinal),
        "Eq.236 fail-closed exception must expose the stable error code.");
});

Run("AUD-H5056-007 impossible/hidden Part-2 generator states are evidence only", () =>
{
    var f = H5056ConventionalGeneratorSourceSemantics.HiddenPart2GeneratorStates;
    Assert(f.State == H5056ConventionalGeneratorSemanticState.ValidationConflictEvidenceOnly && f.ProductionExecutionAllowed,
        "Part-2 target conflict must not replace the visible production route.");
    Assert(f.SourceSemanticsClosed, "A validation-target conflict alone must not falsify a source-exact production route.");
    Assert(H5056ExecutionProfiles.TargetImpliedHiddenStateDiagnostics.UsesH5056Part2Targets,
        "Only the forensic target-inversion profile may consume H 5056-2 targets.");
});

Run("Retained Annex-C/recovery/partial-month blockers remain machine-visible", () =>
{
    var a7 = H5056ConventionalGeneratorSourceSemantics.ForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe);
    Assert(a7.Any(x => x.FindingId == "AUD-H5056-001" && x.State == H5056ConventionalGeneratorSemanticState.BlockedSourceGap), "Annex-C conflict missing.");
    Assert(a7.Any(x => x.FindingId == "AUD-H5056-003" && x.State == H5056ConventionalGeneratorSemanticState.BlockedSourceGap), "Pump-recovery conflict missing.");
    var nwg = H5056ConventionalGeneratorSourceSemantics.ForPreset(H5056HeatingDhwPreset.NwgDistrictHeating60_35);
    Assert(nwg.Any(x => x.FindingId == "AUD-H5056-010" && !x.SourceSemanticsClosed), "Partial-month source gap missing.");
    Assert(!H5056ConventionalGeneratorSourceSemantics.SourceSemanticsClosedForPreset(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe),
        "A7 source semantics must not be promoted to closed.");
    Assert(!H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe).Readiness.ExecutionAllowed,
        "A7 generic production readiness must be blocked.");
    var blocked = Throws<InvalidOperationException>(() => H5056ConventionalGeneratorSourceSemantics.EnsureProductionExecutionAllowed(
        H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe, validationOnlyContext: false));
    Assert(blocked.Message.Contains("EAW-H5056-PH53-BLOCKED", StringComparison.Ordinal),
        "Generic-production blocker must expose the stable Phase 5.3 code.");
    H5056ConventionalGeneratorSourceSemantics.EnsureProductionExecutionAllowed(
        H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe, validationOnlyContext: true);
});

Run("Phase 5.3 release contract remains non-closure", () =>
{
    var c = H5056ExecutionProfiles.ReleaseContract;
    Assert(c.ContractId == "AT2025-H5056-Phase5.10-FinalNumericalRecertification-v1", "Unexpected final release contract ID.");
    Assert(!c.AuditedHeatingDhwProfileClosed && !c.FullH5056TechnologySurfaceClaimed && !c.UniversalPart2CompatibilityProfileAvailable,
        "The final release contract must preserve the Phase 5.3 non-closure boundary for unresolved generator semantics.");
    Assert(c.StrictPart2Acceptance.Contains("0/113", StringComparison.Ordinal), "Final strict H 5056-2 acceptance boundary must stay explicit.");
    Assert(c.ClaimBoundary.Contains("target-derived corrections", StringComparison.OrdinalIgnoreCase)
        && H5056ExecutionProfiles.ReconciledProduction.Claim.Contains("target fitting prohibited", StringComparison.OrdinalIgnoreCase),
        "Final release contract and production profile must preserve the no-target-fitting rule introduced by Phase 5.3.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"H 5056 PHASE 5.3 TESTS FAIL: {failures.Count}");
    foreach (var x in failures) Console.Error.WriteLine("FAIL | " + x);
    return 1;
}
Console.WriteLine("H 5056 PHASE 5.3 TESTS PASS: source-gap hardening + current/legacy pipe separation + target-independent conventional-generator semantics");
return 0;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS | " + name); }
    catch (Exception ex) { failures.Add(name + ": " + ex.Message); }
}

void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

void Nearly(double actual, double expected, double tolerance)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"Expected {expected:R}, got {actual:R} (tol={tolerance:R}).");
}

T Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T ex) { return ex; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

void Equal<T>(IReadOnlyList<T> actual, IReadOnlyList<T> expected, string label)
{
    if (actual.Count != expected.Count || actual.Where((x, i) => !EqualityComparer<T>.Default.Equals(x, expected[i])).Any())
        throw new InvalidOperationException($"{label}: [{string.Join(",", actual)}] != [{string.Join(",", expected)}]");
}
