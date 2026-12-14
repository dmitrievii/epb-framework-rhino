namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Formal provenance boundary for the Phase-3.26 integrated B 8110/H 5056/H 5057/H 5058/H 5050
/// calculation graph. This is not a universal H 5050-2 compatibility profile.
/// </summary>
public static class H5050IntegratedGateProfile
{
    public const string ProductionProfileId = "AT2025-H5050-IntegratedProduction-v1";
    public const string ReleaseContractId = "AT2025-H5050-IntegratedCrossStandard-GateContract-v1";

    public static IReadOnlyList<string> AuditedCombinationIds { get; } = new[]
    {
        "H5050-COMB-06", "H5050-COMB-07", "H5050-COMB-09", "H5050-COMB-12", "H5050-COMB-16",
        "H5050-COMB-23", "H5050-COMB-24", "H5050-COMB-27", "H5050-COMB-29",
        "H5050-COMB-40", "H5050-COMB-41", "H5050-COMB-42", "H5050-COMB-43"
    };

    public static IReadOnlyList<string> Decisions { get; } = new[]
    {
        "H5050-P326-SIX-STATE-MATERIALIZATION",
        "H5050-P326-CARRIER-RESOLVED-FINAL-ENERGY",
        "H5050-P326-ANNUAL-OIB-FACTORS",
        "H5050-P326-MONTHLY-FACTOR-ROUTE",
        "H5050-P326-PEB-TOTAL-PARTITION",
        "H5050-P326-CO2-CARRIER-AGGREGATION",
        "H5050-P326-H5056-PROFILE-HANDOFF",
        "H5050-P326-H5057-PROFILE-HANDOFF",
        "H5050-P326-H5058-PROFILE-HANDOFF",
        "H5050-P326-H5059-BENCHMARK-HANDOFF",
        "H5050-P326-NO-PART2-TARGET-IN-PRODUCTION",
        "H5050-P326-STRICT-PART2-ACCEPTANCE-SEPARATE",
        "H5050-P326-OIB-RL6-2025-SOURCE-REGISTRATION",
        "H5050-P326-H5058-EQ93-MAIN-AUXILIARY-CARRIER-SPLIT",
        "H5050-P326-DISTRICT-HEAT-PRESET-CARRIER-DISCRIMINATOR"
    };

    public const bool ProductionEligible = true;
    public const bool UsesH5050Part2Targets = false;
    public const bool UniversalPart2CompatibilityAvailable = false;
    public const bool FullH5050TechnologySurfaceClaimed = false;

    public const string ClaimBoundary =
        "The profile closes the compiled cross-standard hand-off and H 5050 arithmetic identities for the registered Phase-3.26 combinations. " +
        "It does not claim strict H 5050-2 acceptance, universal Part2Compatibility, or complete numerical validation of heat-pump, solar, PV, fuel-cell and every NWG technology route.";
}
