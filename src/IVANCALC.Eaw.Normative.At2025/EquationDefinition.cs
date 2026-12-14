using System.Reflection;
using System.Text.Json;

namespace IVANCALC.Eaw.Normative.At2025;

/// <summary>Machine-readable, reviewed transcription of one numbered normative equation.</summary>
public sealed record EquationDefinition(
    string FormulaId,
    string DocumentId,
    string EquationNumber,
    string SourcePage,
    string ResultSymbol,
    string CanonicalAscii,
    string LatexExpression,
    string ExpressionKind,
    string ApplicabilityCondition,
    string InputPreconditions,
    string SpecialNumericRule,
    string OutputUnit,
    string TranscriptionStatus,
    string ReviewStatus);

public static class At2025EquationCatalog
{
    private static readonly Lazy<IReadOnlyList<EquationDefinition>> Definitions = new(LoadCore);

    public static IReadOnlyList<EquationDefinition> All => Definitions.Value;

    public static EquationDefinition Get(string formulaId) =>
        All.Single(x => string.Equals(x.FormulaId, formulaId, StringComparison.Ordinal));

    private static IReadOnlyList<EquationDefinition> LoadCore()
    {
        var assembly = typeof(At2025EquationCatalog).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(x => x.EndsWith("equation-specification.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"Missing resource '{resource}'.");
        return JsonSerializer.Deserialize<List<EquationDefinition>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Equation specification resource is empty.");
    }
}
