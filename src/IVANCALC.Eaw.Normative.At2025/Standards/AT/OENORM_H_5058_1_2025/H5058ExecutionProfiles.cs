namespace IVANCALC.Eaw.Normative.At2025.H5058_1;

/// <summary>
/// Explicit H 5058 execution boundary. Only <see cref="ReconciledProduction"/> is eligible for
/// generic calculation. All other profiles are validation-only evidence discriminators and must
/// never be selected as production calculation methods.
/// </summary>
public enum H5058ExecutionProfileKind
{
    ReconciledProduction,
    Eq17Eq18OmissionEvidence,
    CoolingPeriodGateAlternativeEvidence,
    RltOnlyTopologyFallbackEvidence,
    UpstreamPublishedInputReplayEvidence,
    OperatingTimePumpSnapshotEvidence,
    TargetImpliedHiddenStateDiagnostics,
}

public sealed record H5058ExecutionProfileDefinition(
    H5058ExecutionProfileKind Kind,
    string ProfileId,
    bool ProductionEligible,
    bool ValidationOnly,
    bool UsesPublishedValidationSnapshot,
    bool UsesH5058Part2Targets,
    bool ChangesPrinted2025SourceValues,
    string Scope,
    string Claim,
    IReadOnlyList<string> ApplicableBranches,
    IReadOnlyList<string> DecisionIds);

public enum H5058ReleaseCoverageState
{
    ReleasedForAuditedProfile,
    ImplementedOutsideReleasedNumericalScope,
    CrossModuleValidationPending,
    NotImplementedInReleasedProfile,
}

public sealed record H5058ReleaseCoverageItem(
    string Section,
    string Topic,
    H5058ReleaseCoverageState State,
    string ScopeBoundary);

public sealed record H5058ReleaseContractDefinition(
    string ContractId,
    string NormativeEdition,
    string ValidationEdition,
    string ProductionProfileId,
    IReadOnlyList<string> AuditedBranches,
    IReadOnlyList<H5058ReleaseCoverageItem> Coverage,
    bool AuditedFourVariantEquationSurfaceClosed,
    bool FullH5058TechnologyMatrixClaimed,
    bool UniversalPart2CompatibilityProfileAvailable,
    string StrictPart2Acceptance,
    string ClaimBoundary);

public static class H5058ExecutionProfiles
{
    private static readonly string[] EightAuditedBranches =
    {
        "H5058-V1-REFERENCE",
        "H5058-V1-SITE-ZA750",
        "H5058-V2-REFERENCE",
        "H5058-V2-SITE-ZA750",
        "H5058-V3-REFERENCE",
        "H5058-V3-SITE-ZA750",
        "H5058-V4-REFERENCE",
        "H5058-V4-SITE-ZA750",
    };

    private static readonly string[] ProductionDecisionIds =
    {
        H5058CoolingCalculator.Eq1To18InterpretationProfile,
        H5058CoolingCalculator.Eq19To25InterpretationProfile,
        H5058CoolingCalculator.Eq26To31InterpretationProfile,
        H5058CoolingCalculator.Eq32To60InterpretationProfile,
        H5058CoolingCalculator.Eq61To64InterpretationProfile,
        H5058CoolingCalculator.Eq26MonthlyAllocationProfile,
        "AT2025-H5058-EQ26-MONTHLY-OPERATING-HOURS-FALLBACK-v1",
        "AT2025-H5058-EQ43-EQ44-SI-M3-PER-SECOND-BINDING-v1",
        "AT2025-H5058-ZERO-LOAD-DETERMINISTIC-POLICY-v1",
        "AT2025-H5058-TABLE11-ROOM-UNIT-EER-2025-v1",
        "AT2025-H5058-TABLE6-HEAT-REJECTION-MAPPING-2025-v1",
        "AT2025-H5058-TABLES9-12-DIRECT-ANNUAL-PLV-FR-v1",
    };

    public static H5058ExecutionProfileDefinition ReconciledProduction { get; } = new(
        H5058ExecutionProfileKind.ReconciledProduction,
        "AT2025-H5058-ReconciledProduction-v1",
        ProductionEligible: true,
        ValidationOnly: false,
        UsesPublishedValidationSnapshot: false,
        UsesH5058Part2Targets: false,
        ChangesPrinted2025SourceValues: false,
        Scope: "H 5058-1:2025 Eq. (1)-(64) routes exercised by the four H 5058-2 cooling variants in reference and ZA 750 m site climates.",
        Claim: "Source-grounded H 5058-1 execution with explicit fail-visible reconciliations for monthly allocation, zero-load digital limits and the Eq. (43)/(44) unit contradiction. H 5058-2 values are never production inputs.",
        ApplicableBranches: EightAuditedBranches,
        DecisionIds: ProductionDecisionIds);

    public static H5058ExecutionProfileDefinition Eq17Eq18OmissionEvidence { get; } = new(
        H5058ExecutionProfileKind.Eq17Eq18OmissionEvidence,
        "AT2025-H5058-ValidationEvidence-Eq17Eq18Omission-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Diagnostic omission of printed static/decentral emission and distribution losses Eq. (17)/(18) for Kühlvariante 1.",
        Claim: "Conflict evidence only. Production retains Eq. (17)/(18) and Table 4 efficiencies.",
        ApplicableBranches: new[] { "H5058-V1-REFERENCE", "H5058-V1-SITE-ZA750" },
        DecisionIds: new[] { "VALIDATION-ONLY-OMIT-EQ17-EQ18" });

    public static H5058ExecutionProfileDefinition CoolingPeriodGateAlternativeEvidence { get; } = new(
        H5058ExecutionProfileKind.CoolingPeriodGateAlternativeEvidence,
        "AT2025-H5058-ValidationEvidence-CoolingPeriodGateAlternatives-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Alternative shoulder-month activation when printed Eq. (4)-(8) yields dC = 0 but H 5058-2 publishes positive cooling energy.",
        Claim: "Discriminator only. No common printed rule authorizes bypassing the source cooling-period gate.",
        ApplicableBranches: new[] { "H5058-V1-SITE-ZA750", "H5058-V3-SITE-ZA750", "H5058-V4-SITE-ZA750" },
        DecisionIds: new[] { "VALIDATION-ONLY-BYPASS-DC-ZERO-GATE" });

    public static H5058ExecutionProfileDefinition RltOnlyTopologyFallbackEvidence { get; } = new(
        H5058ExecutionProfileKind.RltOnlyTopologyFallbackEvidence,
        "AT2025-H5058-ValidationEvidence-RltOnlyTopologyFallback-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Diagnostic reassignment of unallocated corrected cooling to a non-printed fallback branch for Kühlvariante 2.",
        Claim: "Source-gap evidence only. Production does not invent a static system or RLT load when the printed topology and H 5057 transfer provide none.",
        ApplicableBranches: new[] { "H5058-V2-REFERENCE", "H5058-V2-SITE-ZA750" },
        DecisionIds: new[] { "VALIDATION-ONLY-RLT-TOPOLOGY-FALLBACK" });

    public static H5058ExecutionProfileDefinition UpstreamPublishedInputReplayEvidence { get; } = new(
        H5058ExecutionProfileKind.UpstreamPublishedInputReplayEvidence,
        "AT2025-H5058-ValidationEvidence-UpstreamPublishedInputs-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: true,
        ChangesPrinted2025SourceValues: true,
        Scope: "Replay with the published H 5058-2 Qc, QLF,c and QC,RLT base-result vectors instead of independently calculated B 8110/H 5057 transfers.",
        Claim: "Cross-standard localization only. Published upstream results are prohibited as production inputs.",
        ApplicableBranches: new[] { "H5058-V2-REFERENCE", "H5058-V2-SITE-ZA750", "H5058-V3-REFERENCE", "H5058-V3-SITE-ZA750" },
        DecisionIds: new[] { "VALIDATION-ONLY-PUBLISHED-UPSTREAM-REPLAY" });

    public static H5058ExecutionProfileDefinition OperatingTimePumpSnapshotEvidence { get; } = new(
        H5058ExecutionProfileKind.OperatingTimePumpSnapshotEvidence,
        "AT2025-H5058-ValidationEvidence-OperatingTimePumpSnapshots-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: false,
        ChangesPrinted2025SourceValues: true,
        Scope: "Alternative full-month operating-time and pump-design-state diagnostics for rejection and pump residuals.",
        Claim: "Validation-generator snapshot evidence only. Production retains Table 15 operating time and Eq. (32)-(60) defaults.",
        ApplicableBranches: new[] { "H5058-V3-REFERENCE", "H5058-V3-SITE-ZA750", "H5058-V4-REFERENCE", "H5058-V4-SITE-ZA750" },
        DecisionIds: new[] { "VALIDATION-ONLY-FULL-MONTH-OPERATING-TIME", "VALIDATION-ONLY-PUMP-DESIGN-SNAPSHOT" });

    public static H5058ExecutionProfileDefinition TargetImpliedHiddenStateDiagnostics { get; } = new(
        H5058ExecutionProfileKind.TargetImpliedHiddenStateDiagnostics,
        "AT2025-H5058-ValidationEvidence-TargetImpliedHiddenStates-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedValidationSnapshot: true,
        UsesH5058Part2Targets: true,
        ChangesPrinted2025SourceValues: true,
        Scope: "Inverse diagnostics that derive hidden period, topology, operating-hour or pump states implied by H 5058-2 result vectors.",
        Claim: "Forensic evidence only. Target-implied states and coefficients are prohibited as production inputs.",
        ApplicableBranches: EightAuditedBranches,
        DecisionIds: new[] { "VALIDATION-ONLY-TARGET-IMPLIED-H5058-STATE" });

    public static IReadOnlyList<H5058ExecutionProfileDefinition> All { get; } = new[]
    {
        ReconciledProduction,
        Eq17Eq18OmissionEvidence,
        CoolingPeriodGateAlternativeEvidence,
        RltOnlyTopologyFallbackEvidence,
        UpstreamPublishedInputReplayEvidence,
        OperatingTimePumpSnapshotEvidence,
        TargetImpliedHiddenStateDiagnostics,
    };

    public static H5058ExecutionProfileDefinition Resolve(H5058ExecutionProfileKind kind) => kind switch
    {
        H5058ExecutionProfileKind.ReconciledProduction => ReconciledProduction,
        H5058ExecutionProfileKind.Eq17Eq18OmissionEvidence => Eq17Eq18OmissionEvidence,
        H5058ExecutionProfileKind.CoolingPeriodGateAlternativeEvidence => CoolingPeriodGateAlternativeEvidence,
        H5058ExecutionProfileKind.RltOnlyTopologyFallbackEvidence => RltOnlyTopologyFallbackEvidence,
        H5058ExecutionProfileKind.UpstreamPublishedInputReplayEvidence => UpstreamPublishedInputReplayEvidence,
        H5058ExecutionProfileKind.OperatingTimePumpSnapshotEvidence => OperatingTimePumpSnapshotEvidence,
        H5058ExecutionProfileKind.TargetImpliedHiddenStateDiagnostics => TargetImpliedHiddenStateDiagnostics,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static void EnsurePermitted(H5058ExecutionProfileKind kind, bool validationOnlyContext)
    {
        var profile = Resolve(kind);
        if (profile.ValidationOnly && !validationOnlyContext)
            throw new InvalidOperationException($"H5058 profile '{profile.ProfileId}' is validation-only and cannot be used for generic production calculation.");
    }

    public static H5058ReleaseContractDefinition ReleaseContract { get; } = new(
        "AT2025-H5058-AuditedFourVariant-ReleaseContract-v1",
        "ÖNORM H 5058-1:2025-10",
        "ÖNORM H 5058-2:2025-10",
        ReconciledProduction.ProfileId,
        EightAuditedBranches,
        new H5058ReleaseCoverageItem[]
        {
            new("5.3-5.5", "Regulation correction, cooling shares and cooling-period route", H5058ReleaseCoverageState.ReleasedForAuditedProfile, "Released for the four H 5058-2 topologies and both audited climate branches."),
            new("6-8", "RLT/static delivery, emission, distribution and storage losses", H5058ReleaseCoverageState.ReleasedForAuditedProfile, "Only the typed multisplit, central RLT, RLT+fan-coil and activated-slab routes are included."),
            new("9", "Compression, absorption, district-cooling equation kernel and direct annual part-load tables", H5058ReleaseCoverageState.ReleasedForAuditedProfile, "Numerically released for the machines exercised by Variants 1-4; Eq. (20) multiple-machine allocation has a compiled probe but no H 5058-2 multi-machine fixture."),
            new("9.6", "District cooling", H5058ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Eq. (25) is implemented and identity-tested; no H 5058-2 audited district-cooling branch exists."),
            new("9.7-10", "Heat rejection, room fans and hydraulic pumps", H5058ReleaseCoverageState.ReleasedForAuditedProfile, "Released for components and defaults exercised by Variants 1-4; missing source rows remain fail-closed."),
            new("11-12", "QKEB and KEB/KTEB indicators", H5058ReleaseCoverageState.ReleasedForAuditedProfile, "Eight branches and the complete Eq. (61)-(64) ledger are released."),
            new("5.2.4", "Passive cooling systems and earth-register free cooling", H5058ReleaseCoverageState.CrossModuleValidationPending, "Requires dedicated B 8110/H 5057 fixtures not present in H 5058-2."),
            new("Tables 5-16", "Untested refrigerants, compressor/control combinations and equipment matrix", H5058ReleaseCoverageState.ImplementedOutsideReleasedNumericalScope, "Table selectors may be executable, but only rows reached by the four audited variants are part of this numerical release."),
            new("Annex A", "Approximate maximum cooling-load method", H5058ReleaseCoverageState.NotImplementedInReleasedProfile, "Not part of the H 5058-2 energy-demand validation example and not claimed by this release."),
        },
        AuditedFourVariantEquationSurfaceClosed: true,
        FullH5058TechnologyMatrixClaimed: false,
        UniversalPart2CompatibilityProfileAvailable: false,
        StrictPart2Acceptance: "0/4 H 5058-2 cooling variants",
        ClaimBoundary: "Closure applies to the audited ReconciledProduction Eq. (1)-(64) profile for four H 5058-2 variants in reference and ZA 750 m site climates. It is not a claim of H 5058-2 numerical acceptance, not a universal Part2Compatibility method and not numerical release of every passive-cooling, refrigerant, compressor, control, multi-machine or hydraulic configuration represented by H 5058-1.");
}
