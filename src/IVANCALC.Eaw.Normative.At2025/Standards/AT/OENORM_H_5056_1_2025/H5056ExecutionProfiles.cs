namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Explicit H 5056 execution boundary. Only <see cref="ReconciledProduction"/> is eligible for
/// generic calculation. The remaining profiles are evidence-only discriminators used to explain
/// H 5056-2 generator snapshots and must never be selected as production calculation methods.
/// </summary>
public enum H5056ExecutionProfileKind
{
    ReconciledProduction,
    LegacyPre2025PipeRowEvidence,
    PartialMonthAlternativeEvidence,
    CombinedBiomassAuxiliaryEvidence,
    A7RecoveryOmissionEvidence,
    TargetImpliedHiddenStateDiagnostics,
}

public sealed record H5056ExecutionProfileDefinition(
    H5056ExecutionProfileKind Kind,
    string ProfileId,
    bool ProductionEligible,
    bool ValidationOnly,
    bool UsesPublishedGeneratorSnapshot,
    bool UsesH5056Part2Targets,
    bool ChangesPrinted2025SourceValues,
    string Scope,
    string Claim,
    IReadOnlyList<string> ApplicableCases,
    IReadOnlyList<string> DecisionIds);

public enum H5056ReleaseCoverageState
{
    ReleasedForAuditedProfile,
    ImplementedOutsideReleasedNumericalScope,
    CrossModuleValidationPending,
    RebaselineRepairRequired,
}

public sealed record H5056ReleaseCoverageItem(
    string Section,
    string Topic,
    H5056ReleaseCoverageState State,
    string ScopeBoundary);

public sealed record H5056ReleaseContractDefinition(
    string ContractId,
    string NormativeEdition,
    string ValidationEdition,
    string ProductionProfileId,
    IReadOnlyList<string> AuditedCases,
    IReadOnlyList<H5056ReleaseCoverageItem> Coverage,
    bool AuditedHeatingDhwProfileClosed,
    bool FullH5056TechnologySurfaceClaimed,
    bool UniversalPart2CompatibilityProfileAvailable,
    string StrictPart2Acceptance,
    string ClaimBoundary);

public static class H5056ExecutionProfiles
{
    /// <summary>Actual validation-only execution is never identified as the production profile.</summary>
    public const string ValidationOnlyExecutionProfileId = "AT2025-H5056-ValidationOnlyExecution-v1";

    private static readonly string[] TenAuditedCases =
    {
        "EFH-V2-A2-F1",
        "EFH-V2-A3-F1",
        "MFH-V1-A1-F1",
        "MFH-V1-A5-F1",
        "MFH-V2.1-A2-F1",
        "MFH-V2.2-A4-F1",
        "MFH-V2.2-A7-F1",
        "MFH-V2.3-A1-F1",
        "MFH-V2.3-A8-F1",
        "NWG-V2-A1-F1",
    };

    private static readonly int[] FinalRecertificationTables =
    {
        5, 6, 7, 8, 9, 10, 11,
        21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41,
        43, 44, 46, 48, 50, 54, 55, 56, 57,
    };

    private static readonly string[] FinalRecertification113 = FinalRecertificationTables
        .SelectMany(t => new[] { $"T{t}-F1", $"T{t}-F2", $"T{t}-F3" })
        .Concat(new[] { "T59-F1", "T59-F2" })
        .ToArray();


    private static readonly string[] ProductionDecisionIds =
    {
        H5056HeatingPeriodCalculator.H5050MonthStateInterpretationId,
        H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling,
        H5056HeatingCircuitInterpretationProfiles.DistrictPartialMonthSourceExact,
        H5056HeatingCircuitInterpretationProfiles.NwgEq5Eq6ThetaEdPrintedAsThetaGrSemantic,
        H5056HeatingGenerationInterpretationProfiles.NoStorageCyclingLimit,
        H5056HeatingGenerationInterpretationProfiles.NoStorageEq114Reconciliation,
        H5056HeatingGenerationInterpretationProfiles.RoomHeaterQhStarBinding,
        H5056HeatingGenerationInterpretationProfiles.RoomHeaterDedicatedLossRoute,
        H5056HeatingGenerationInterpretationProfiles.CombinedLossAllocation,
        H5056HeatingGenerationInterpretationProfiles.CombinedDhwServicePower,
        H5056HeatingGenerationInterpretationProfiles.CombinedAuxiliaryServiceRuntime,
        H5056HeatingGenerationInterpretationProfiles.CombinedBiomassAuxiliaryLiteralSplit,
        H5056CombinedHeatExchangerPowerProfiles.CombinedExchangerUsesDhwPower,
        H5056DhwLossCalculator.TwoPipeRuntimeProfileId,
        H5056AnnexDProfiles.MeanUnitFullHeb,
        H5056AnnexDProfiles.ExactMeanAreaFromWholeBuilding,
        H5056AnnexDProfiles.ActualOrVirtualDwellingUnitCount,
        H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution,
        H5056AnnexDProfiles.PointOfUseDhwBranchOnly,
    };

    public static H5056ExecutionProfileDefinition ReconciledProduction { get; } = new(
        H5056ExecutionProfileKind.ReconciledProduction,
        "AT2025-H5056-ReconciledProduction-v1",
        ProductionEligible: true,
        ValidationOnly: false,
        UsesPublishedGeneratorSnapshot: false,
        UsesH5056Part2Targets: false,
        ChangesPrinted2025SourceValues: false,
        Scope: "H 5056-1:2025 heating/DHW routes exercised by the ten audited H 5056-2 READY_REAL_RK cases, including section 13 and Annex D.",
        Claim: "PHASE 5.3: deterministic production/reconciliation profile with target fitting prohibited. Current 2025 table values are authoritative for production; Eq. (114) no-storage and combined-biomass service split remain explicitly named reconciliations and therefore propagate SourceClosed=false. Published H 5056-2 targets are never calculation inputs.",
        ApplicableCases: TenAuditedCases,
        DecisionIds: ProductionDecisionIds);

    public static H5056ExecutionProfileDefinition LegacyPre2025PipeRowEvidence { get; } = new(
        H5056ExecutionProfileKind.LegacyPre2025PipeRowEvidence,
        "AT2025-H5056-ValidationEvidence-Pre2025PipeRow-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        UsesH5056Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Isolated replay of the former 3/3-insulated pipe row 0.24 W/(m K).",
        Claim: "Edition discriminator only; demonstrates that selected H 5056-2 vectors were generated with an earlier pipe table and is not an AT2025 production method.",
        ApplicableCases: new[] { "EFH-V2-A3-F1", "MFH-V2.1-A2-F1", "NWG-V2-A1-F1" },
        DecisionIds: new[] { "VALIDATION-ONLY-LEGACY-PIPE-ROW-0.24" });

    public static H5056ExecutionProfileDefinition PartialMonthAlternativeEvidence { get; } = new(
        H5056ExecutionProfileKind.PartialMonthAlternativeEvidence,
        "AT2025-H5056-ValidationEvidence-PartialMonthAlternatives-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        UsesH5056Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Diagnostic comparison of phiHT/fH, demand-derived load and other non-printed shoulder-month alternatives.",
        Claim: "Discriminator only. No tested alternative supplies a common source-prescribed residential and non-residential partial-month rule.",
        ApplicableCases: new[] { "EFH-V2-A3-F1", "MFH-V2.1-A2-F1", "NWG-V2-A1-F1" },
        DecisionIds: new[] { "VALIDATION-ONLY-PHIHT-DIVIDE-FH", "VALIDATION-ONLY-DEMAND-DERIVED-LOAD" });

    public static H5056ExecutionProfileDefinition CombinedBiomassAuxiliaryEvidence { get; } = new(
        H5056ExecutionProfileKind.CombinedBiomassAuxiliaryEvidence,
        "AT2025-H5056-ValidationEvidence-CombinedBiomassAuxiliaryAlternatives-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        UsesH5056Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Alternative one-pass and merged screw-runtime allocation discriminators for a combined pellet boiler.",
        Claim: "Evidence-only alternatives for a source gap; production retains the literal separate Eq. (235)/Eq. (252) service split only as the explicitly named reconciliation AT2025-H5056-COMBINED-BIOMASS-AUX-EQ235-EQ252-LITERAL-SPLIT-v1, never as source-exact semantics.",
        ApplicableCases: new[] { "MFH-V1-A1-F1", "MFH-V2.3-A1-F1" },
        DecisionIds: new[] { "VALIDATION-ONLY-COMBINED-BIOMASS-ONE-PASS", "VALIDATION-ONLY-COMBINED-BIOMASS-MERGED-RUNTIME" });

    public static H5056ExecutionProfileDefinition A7RecoveryOmissionEvidence { get; } = new(
        H5056ExecutionProfileKind.A7RecoveryOmissionEvidence,
        "AT2025-H5056-ValidationEvidence-A7RecoveryOmission-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        UsesH5056Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Omission of the two printed Eq. (16) half-credit recovery terms for the tertiary two-pipe discriminator.",
        Claim: "Conflict evidence only; production retains the printed Eq. (16) credits.",
        ApplicableCases: new[] { "MFH-V2.2-A7-F1" },
        DecisionIds: new[] { "VALIDATION-ONLY-A7-OMIT-EQ16-HALF-CREDITS" });

    public static H5056ExecutionProfileDefinition TargetImpliedHiddenStateDiagnostics { get; } = new(
        H5056ExecutionProfileKind.TargetImpliedHiddenStateDiagnostics,
        "AT2025-H5056-ValidationEvidence-TargetImpliedHiddenStates-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        UsesH5056Part2Targets: true,
        ChangesPrinted2025SourceValues: true,
        Scope: "Inverse diagnostics that compute hidden states implied by published H 5056-2 result vectors.",
        Claim: "Forensic evidence only. Target-implied temperatures, loads or coefficients are prohibited as production inputs.",
        ApplicableCases: TenAuditedCases,
        DecisionIds: new[] { "VALIDATION-ONLY-TARGET-IMPLIED-STATE" });

    public static IReadOnlyList<H5056ExecutionProfileDefinition> All { get; } = new[]
    {
        ReconciledProduction,
        LegacyPre2025PipeRowEvidence,
        PartialMonthAlternativeEvidence,
        CombinedBiomassAuxiliaryEvidence,
        A7RecoveryOmissionEvidence,
        TargetImpliedHiddenStateDiagnostics,
    };

    public static H5056ExecutionProfileDefinition Resolve(H5056ExecutionProfileKind kind) => kind switch
    {
        H5056ExecutionProfileKind.ReconciledProduction => ReconciledProduction,
        H5056ExecutionProfileKind.LegacyPre2025PipeRowEvidence => LegacyPre2025PipeRowEvidence,
        H5056ExecutionProfileKind.PartialMonthAlternativeEvidence => PartialMonthAlternativeEvidence,
        H5056ExecutionProfileKind.CombinedBiomassAuxiliaryEvidence => CombinedBiomassAuxiliaryEvidence,
        H5056ExecutionProfileKind.A7RecoveryOmissionEvidence => A7RecoveryOmissionEvidence,
        H5056ExecutionProfileKind.TargetImpliedHiddenStateDiagnostics => TargetImpliedHiddenStateDiagnostics,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static void EnsurePermitted(H5056ExecutionProfileKind kind, bool validationOnlyContext)
    {
        var profile = Resolve(kind);
        if (profile.ValidationOnly && !validationOnlyContext)
            throw new InvalidOperationException($"H5056 profile '{profile.ProfileId}' is validation-only and cannot be used for generic production calculation.");
    }

    public static H5056ReleaseContractDefinition ReleaseContract { get; } = new(
        "AT2025-H5056-Phase5.10-FinalNumericalRecertification-v1",
        "ÖNORM H 5056-1:2025-10",
        "ÖNORM H 5056-2:2025-10",
        ReconciledProduction.ProfileId,
        FinalRecertification113,
        new H5056ReleaseCoverageItem[]
        {
            new("5-8", "Object data, heating period, DHW and space-heating losses/generation", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Repair waves 5.2/5.3 are compiled and regression-tested. Source-exact routes are equation-chain recertified; Eq.(114), partial-month, Annex-C/recovery and biomass-shared-auxiliary gaps remain explicit."),
            new("9-10", "Heat pumps and solar thermal", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Phase 5.4/5.5 calculation surfaces are compiled. Table-41 period, combined HP runtime, bivalence/storage and solar monthly-cap/register ambiguities prevent universal source closure."),
            new("11-12", "Air heating and photovoltaics", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Phase 5.6/5.7 repaired H5057 handoff, frost/humidification and three-part PV allocation. Direct/combined air-heating and battery/xOpt semantics remain source-open where the standard is incomplete."),
            new("13-16", "Auxiliary energy, humidification, CHP/fuel cell and electricity yields", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Phase 5.6/5.8 are compiled. Table-58 modulating fuel-cell execution remains blocked because required 50%-load data are absent."),
            new("17-18", "Indicators and defaults", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Eq.(322)-(327) and all 42 Tables-65-67 rows are typed/compiled; upstream source gaps continue to govern affected systems."),
            new("Annex A-B", "Surface heating and absorption refrigeration", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Phase 5.9 cross-standard coupling is compiled and regression-tested."),
            new("Annex C-D/E", "Two-pipe, decentralized aggregation and Annex-E status", H5056ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Annex D is repaired; Annex C/recovery remains source-conflicted; Annex E editorial status remains registered and fail-visible."),
        },
        AuditedHeatingDhwProfileClosed: false,
        FullH5056TechnologySurfaceClaimed: false,
        UniversalPart2CompatibilityProfileAvailable: false,
        StrictPart2Acceptance: "0/113 official H 5056-2 vectors classified as SOURCE_EXACT_PASS in Phase 5.10; 113/113 are obligatorily classified as SOURCE_EXACT_PASS, SOURCE_CONFLICT, SOURCE_GAP or VALIDATION_CONFLICT. No target fitting is permitted.",
        ClaimBoundary: "PHASE 5.10 FINAL RECERTIFICATION: all 113 official H 5056-2 vectors are present in the mandatory release gate. Software defects repaired in Phase 5.2-5.9 remain fixed and source-exact equation chains are promoted only to EquationChainRecertified. Part-2 numerical acceptance is independent. Remaining source conflicts/gaps and validation conflicts are explicit; none may be converted into production formulas, legacy rows, hidden generator states or target-derived corrections. Native Rhino 8 loading remains a separate platform gate.");

}
