namespace IVANCALC.Epb.Iso14683;

/// <summary>Annex A/B policy surface. ISO 14683:2017 Annex B assigns no default catalogue or manual method.</summary>
public sealed record Iso14683ChoiceSet(
    IReadOnlyList<string> AllowedThermalBridgeCatalogues,
    IReadOnlyList<string> AllowedManualMethods)
{
    public static Iso14683ChoiceSet InformativeAnnexB { get; } = new(Array.Empty<string>(), Array.Empty<string>());
}
