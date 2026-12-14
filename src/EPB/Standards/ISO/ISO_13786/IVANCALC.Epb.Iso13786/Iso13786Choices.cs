namespace IVANCALC.Epb.Iso13786;

public sealed record Iso13786ChoiceSet(
    bool RestrictSimplifiedHeatCapacityMethod,
    bool AllowEffectiveThicknessMethod,
    bool AllowThinLayerApproximation,
    bool AllowSemiInfiniteApproximation,
    bool UseTableC1MaximumEffectiveThicknessForAllMaterials,
    string Basis)
{
    /// <summary>Informative Annex B: simplified method restricted to effective thickness, Table C.1 maxima.</summary>
    public static Iso13786ChoiceSet InformativeAnnexB { get; } = new(
        RestrictSimplifiedHeatCapacityMethod: true,
        AllowEffectiveThicknessMethod: true,
        AllowThinLayerApproximation: false,
        AllowSemiInfiniteApproximation: false,
        UseTableC1MaximumEffectiveThicknessForAllMaterials: true,
        Basis: "ISO 13786 Annex B Table B.2 informative default choices");

    /// <summary>Explicit engineering choice exposing all normative Annex C approximations.</summary>
    public static Iso13786ChoiceSet AllNormativeAnnexCMethods { get; } = new(
        RestrictSimplifiedHeatCapacityMethod: false,
        AllowEffectiveThicknessMethod: true,
        AllowThinLayerApproximation: true,
        AllowSemiInfiniteApproximation: true,
        UseTableC1MaximumEffectiveThicknessForAllMaterials: false,
        Basis: "Explicit Annex-A/profile choice; all normative Annex C methods available within their applicability limits");
}
