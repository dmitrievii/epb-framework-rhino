namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Phase 5.3 classification of conventional-generator source semantics.  The classification is
/// deliberately independent from H 5056-2 target residuals: validation targets never select a
/// production equation, coefficient, temperature, allocation or legacy table row.
/// </summary>
public enum H5056ConventionalGeneratorSemanticState
{
    SourceExactProduction,
    NamedReconciliation,
    BlockedSourceGap,
    ValidationConflictEvidenceOnly,
}

public sealed record H5056ConventionalGeneratorFinding(
    string FindingId,
    string Topic,
    H5056ConventionalGeneratorSemanticState State,
    bool ProductionExecutionAllowed,
    bool SourceSemanticsClosed,
    string ErrorCode,
    string ProductionPolicy,
    string AuthorQuestionId);

public static class H5056ConventionalGeneratorSourceSemantics
{
    public const string Eq236UndefinedPowerError = "EAW-H5056-AUX-236";
    public const string Eq114NoStorageSourceGap = "EAW-H5056-GEN-114";
    public const string CombinedBiomassSharedFeedSourceGap = "EAW-H5056-AUX-235-252";
    public const string Part2HiddenGeneratorStateConflict = "EAW-H5056-GEN-PART2-SNAPSHOT";
    public const string LegacyPipeRowEvidenceOnly = "EAW-H5056-DIST-LEGACY-024";
    public const string AnnexCTwoPipeConflict = "EAW-H5056-ANNEXC-PART2-CONFLICT";
    public const string PumpRecoveryBoundaryConflict = "EAW-H5056-RECOVERY-BOUNDARY";
    public const string PartialMonthSourceGap = "EAW-H5056-PARTIAL-MONTH";

    public static H5056ConventionalGeneratorFinding Eq236UndefinedPower { get; } = new(
        "AUD-H5056-004",
        "Eq. (236) uses undefined P_TW,BE.",
        H5056ConventionalGeneratorSemanticState.BlockedSourceGap,
        ProductionExecutionAllowed: false,
        SourceSemanticsClosed: false,
        Eq236UndefinedPowerError,
        "No binding to P_TW,KN or another power is permitted. The biomass-blower DHW route fails closed until P_TW,BE is authoritatively defined or a typed authoritative input is added.",
        "NAQ-H5056-003");

    public static H5056ConventionalGeneratorFinding Eq114NoStorage { get; } = new(
        "AUD-H5056-006",
        "Eq. (114) requires theta_TW,WS,m although selected combined-boiler validation rows have no DHW storage.",
        H5056ConventionalGeneratorSemanticState.NamedReconciliation,
        ProductionExecutionAllowed: true,
        SourceSemanticsClosed: false,
        Eq114NoStorageSourceGap,
        $"The existing {H5056HeatingGenerationInterpretationProfiles.NoStorageEq114Reconciliation} Eq. (48) analogy remains executable only as a named reconciliation. It is never source-exact and never selected from H 5056-2 targets.",
        "NAQ-H5056-005");

    public static H5056ConventionalGeneratorFinding HiddenPart2GeneratorStates { get; } = new(
        "AUD-H5056-007",
        "Published H 5056-2 combined-boiler targets require impossible or unpublished generator states.",
        H5056ConventionalGeneratorSemanticState.ValidationConflictEvidenceOnly,
        ProductionExecutionAllowed: true,
        SourceSemanticsClosed: true,
        Part2HiddenGeneratorStateConflict,
        "Production follows the visible Part-1 route (or an independently declared source-gap reconciliation). Target-inverted losses, temperatures, efficiencies and seasonal states are forbidden as production inputs.",
        "NAQ-H5056-006");

    public static H5056ConventionalGeneratorFinding CombinedBiomassSharedFeed { get; } = new(
        "AUD-H5056-008",
        "Eq. (235) and Eq. (252) do not define allocation for one physical biomass feed screw in combined operation.",
        H5056ConventionalGeneratorSemanticState.NamedReconciliation,
        ProductionExecutionAllowed: true,
        SourceSemanticsClosed: false,
        CombinedBiomassSharedFeedSourceGap,
        $"The literal separate-service Eq. (235)+Eq. (252) route remains executable only under {H5056HeatingGenerationInterpretationProfiles.CombinedBiomassAuxiliaryLiteralSplit}. Alternative merged/one-pass policies are validation evidence only.",
        "NAQ-H5056-007");

    public static H5056ConventionalGeneratorFinding LegacyPipeSnapshot { get; } = new(
        "AUD-H5056-009",
        "Selected H 5056-2 district-heating vectors carry the pre-2025 0.24 W/(m K) equal-diameter pipe row.",
        H5056ConventionalGeneratorSemanticState.ValidationConflictEvidenceOnly,
        ProductionExecutionAllowed: true,
        SourceSemanticsClosed: true,
        LegacyPipeRowEvidenceOnly,
        "AT2025 production uses the current 0.20 W/(m K) equal-diameter row. The 0.24 row remains representable only as explicitly legacy/evidence semantics and is never selected to reduce a validation residual.",
        "NAQ-H5056-008");

    public static H5056ConventionalGeneratorFinding AnnexCConflict { get; } = new(
        "AUD-H5056-001",
        "Shared two-pipe functional topology verified from H 5056-1 §8.3 / Annex C and H 5056-2 Table 18; temperature/runtime semantics still non-identifiable.",
        H5056ConventionalGeneratorSemanticState.BlockedSourceGap,
        ProductionExecutionAllowed: false,
        SourceSemanticsClosed: false,
        AnnexCTwoPipeConflict,
        "Shared distribution/risers are assigned once to DHW and local heating branches are separate; no pumps/control are inferred. A first-law counterexample establishes that monthly loads do not identify time-integrated shared-pipe loss. No ordinary production preset may claim both temperature/runtime methods as source-exact.",
        "NAQ-H5056-001");

    public static H5056ConventionalGeneratorFinding PumpRecoveryConflict { get; } = new(
        "AUD-H5056-003",
        "Eq. (16), Eq. (22)-(24), Eq. (225) and the auxiliary-gain text do not define one consistent recovery boundary.",
        H5056ConventionalGeneratorSemanticState.BlockedSourceGap,
        ProductionExecutionAllowed: false,
        SourceSemanticsClosed: false,
        PumpRecoveryBoundaryConflict,
        "No recovery policy may be chosen by validation residual. The affected two-pipe/recovery route remains non-closed pending authoritative balance-boundary clarification.",
        "NAQ-H5056-002");

    public static H5056ConventionalGeneratorFinding PartialMonthConflict { get; } = new(
        "AUD-H5056-010",
        "H 5056-1 does not provide one common rule for the disputed district/NWG shoulder-month states seen in Part 2.",
        H5056ConventionalGeneratorSemanticState.BlockedSourceGap,
        ProductionExecutionAllowed: true,
        SourceSemanticsClosed: false,
        PartialMonthSourceGap,
        "The printed Eq. (2)-(6) route is retained without target-derived shoulder-month corrections; strict Part-2 compatibility remains blocked.",
        "NAQ-H5056-009");

    public static IReadOnlyList<H5056ConventionalGeneratorFinding> All { get; } = new[]
    {
        Eq236UndefinedPower,
        Eq114NoStorage,
        HiddenPart2GeneratorStates,
        CombinedBiomassSharedFeed,
        LegacyPipeSnapshot,
        AnnexCConflict,
        PumpRecoveryConflict,
        PartialMonthConflict,
    };

    /// <summary>Confirmed functional topology only; never a pump/device count or control authorization.</summary>
    public static H5056TwoPipeFunctionalTopologyEvidence? ConfirmedFunctionalTopologyForPreset(H5056HeatingDhwPreset preset) =>
        preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe
            ? H5056TwoPipeFunctionalTopologyEvidence.NormativeCombination24
            : null;

    public static IReadOnlyList<H5056ConventionalGeneratorFinding> ForPreset(H5056HeatingDhwPreset preset)
    {
        var findings = new List<H5056ConventionalGeneratorFinding>();
        switch (preset)
        {
            case H5056HeatingDhwPreset.EfhGasCombination70_55:
            case H5056HeatingDhwPreset.MfhGasCombinationPost1994:
                findings.Add(Eq114NoStorage);
                findings.Add(HiddenPart2GeneratorStates);
                break;

            case H5056HeatingDhwPreset.EfhPelletLowTemperature70_55:
            case H5056HeatingDhwPreset.MfhPelletCondensing70_55:
            case H5056HeatingDhwPreset.EfhSolarThermalWoodChip:
                findings.Add(CombinedBiomassSharedFeed);
                findings.Add(HiddenPart2GeneratorStates);
                break;

            case H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999:
                findings.Add(HiddenPart2GeneratorStates);
                break;

            case H5056HeatingDhwPreset.EfhDistrictHeating70_55:
            case H5056HeatingDhwPreset.MfhDistrictHeating:
            case H5056HeatingDhwPreset.NwgDistrictHeating60_35:
                findings.Add(LegacyPipeSnapshot);
                findings.Add(PartialMonthConflict);
                break;

            case H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe:
                findings.Add(AnnexCConflict);
                findings.Add(PumpRecoveryConflict);
                break;
        }
        return findings;
    }

    public static bool SourceSemanticsClosedForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).All(x => x.SourceSemanticsClosed);

    public static IReadOnlyList<string> OpenFindingIdsForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).Where(x => !x.SourceSemanticsClosed).Select(x => x.FindingId).Distinct(StringComparer.Ordinal).ToArray();

    public static bool ProductionExecutionAllowedForPreset(H5056HeatingDhwPreset preset) =>
        ForPreset(preset).All(x => x.ProductionExecutionAllowed);

    public static void EnsureProductionExecutionAllowed(H5056HeatingDhwPreset preset, bool validationOnlyContext)
    {
        if (validationOnlyContext) return;
        var blockers = ForPreset(preset).Where(x => !x.ProductionExecutionAllowed).ToArray();
        if (blockers.Length == 0) return;
        throw new H5056SourceUnavailableException(
            $"EAW-H5056-PH53-BLOCKED: preset '{preset}' is not eligible for generic production while {string.Join(", ", blockers.Select(x => x.FindingId + "/" + x.ErrorCode))} remain unresolved. Use an explicit validation-only context only for forensic replay.");
    }

    public static void ThrowEq236UndefinedPower() =>
        throw new InvalidOperationException($"{Eq236UndefinedPowerError}: H 5056-1 Eq. (236) uses P_TW,BE, but no authoritative definition/binding is available. The previous P_TW,KN substitution is prohibited by Phase 5.3.");
}
