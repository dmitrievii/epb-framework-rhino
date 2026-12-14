namespace IVANCALC.Epb.Iso6946;

/// <summary>
/// Explicit ISO 6946 Annex-A style method-selection/data-sheet contract. Informative Annex-B defaults
/// are available through <see cref="InformativeAnnexB"/> but are never injected invisibly by equation functions.
/// </summary>
public sealed record Iso6946ChoiceSet(
    bool AllowSimplifiedInhomogeneousMethod,
    bool RequireMaximumErrorEstimate,
    double? MaximumPermittedErrorPercent,
    bool UseAnnexCForSpecificBoundaryConditions,
    bool AllowSlightlyVentilatedApproximation,
    bool AllowSimplifiedUnheatedSpaceTreatment,
    double? AverageRainfallMillimetresPerDay,
    string ChoiceSource)
{
    public static Iso6946ChoiceSet InformativeAnnexB { get; } = new(
        AllowSimplifiedInhomogeneousMethod: true,
        RequireMaximumErrorEstimate: false,
        MaximumPermittedErrorPercent: null,
        UseAnnexCForSpecificBoundaryConditions: false,
        AllowSlightlyVentilatedApproximation: true,
        AllowSimplifiedUnheatedSpaceTreatment: true,
        AverageRainfallMillimetresPerDay: 3.0,
        ChoiceSource: "EN ISO 6946:2017 Annex B informative standard choices; Table B.7 rainfall = 3 mm/day");

    public void Validate()
    {
        if (MaximumPermittedErrorPercent is { } e && (e < 0.0 || !double.IsFinite(e)))
            throw new ArgumentOutOfRangeException(nameof(MaximumPermittedErrorPercent));
        if (AverageRainfallMillimetresPerDay is { } p && (p < 0.0 || !double.IsFinite(p)))
            throw new ArgumentOutOfRangeException(nameof(AverageRainfallMillimetresPerDay));
    }
}
