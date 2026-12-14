namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>
/// Explicit execution boundary for H 5057. Part2Compatibility is validation-only and must never be
/// selected as an ordinary production calculation profile.
/// </summary>
public enum H5057ExecutionProfileKind
{
    ReconciledProduction,
    Part2Compatibility,
}

public sealed record H5057ExecutionProfileDefinition(
    H5057ExecutionProfileKind Kind,
    string ProfileId,
    bool ProductionEligible,
    bool ValidationOnly,
    bool UsesPublishedGeneratorSnapshot,
    string Claim,
    IReadOnlyList<string> DecisionIds);

public static class H5057ExecutionProfiles
{
    public static H5057ExecutionProfileDefinition ReconciledProduction { get; } = new(
        H5057ExecutionProfileKind.ReconciledProduction,
        "AT2025-H5057-ReconciledProduction-v1",
        ProductionEligible: true,
        ValidationOnly: false,
        UsesPublishedGeneratorSnapshot: false,
        Claim: "Source-grounded H5057-1 execution with explicitly documented Part1/Part2 reconciliations; V2/V4 hidden generator states remain fail-visible.",
        DecisionIds: new[] { "AT25-H57-003", "AT25-H57-007", "AT25-H57-008", "AT25-H57-009", "AT25-H57-010", "AT25-H57-011" });

    public static H5057ExecutionProfileDefinition Part2Compatibility { get; } = new(
        H5057ExecutionProfileKind.Part2Compatibility,
        "AT2025-H5057-Part2Compatibility-v1",
        ProductionEligible: false,
        ValidationOnly: true,
        UsesPublishedGeneratorSnapshot: true,
        Claim: "Exact compatibility with the published H5057-2 validation-generator output; not a generic H5057-1 calculation method.",
        DecisionIds: new[] { "AT25-H57-008", "AT25-H57-010", "AT25-H57-011" });

    public static H5057ExecutionProfileDefinition Resolve(H5057ExecutionProfileKind kind) => kind switch
    {
        H5057ExecutionProfileKind.ReconciledProduction => ReconciledProduction,
        H5057ExecutionProfileKind.Part2Compatibility => Part2Compatibility,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static void EnsurePermitted(H5057ExecutionProfileKind kind, bool validationOnlyContext)
    {
        var profile = Resolve(kind);
        if (profile.ValidationOnly && !validationOnlyContext)
            throw new InvalidOperationException($"H5057 profile '{profile.ProfileId}' is validation-only and cannot be used for generic production calculation.");
    }
}
