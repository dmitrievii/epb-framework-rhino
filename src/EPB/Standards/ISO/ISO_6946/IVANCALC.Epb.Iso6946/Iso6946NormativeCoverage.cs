namespace IVANCALC.Epb.Iso6946;

public enum Iso6946CoverageStatus
{
    ImplementedEquation,
    ImplementedCalculationData,
    RepresentedByTypedContract,
    RepresentedByChoicePolicy,
    InformativeContext,
}

public sealed record Iso6946CoverageItem(
    string Id,
    string Clause,
    string Kind,
    Iso6946CoverageStatus Status,
    string ImplementationSurface);

/// <summary>
/// Machine-readable census of the ISO 6946:2017 corrected-2021-12 equation/table surface used by Phase 7.1.
/// External dependencies (ISO 10211, ISO 10456, ISO 13789) are deliberately not counted as ISO-6946-owned
/// equation implementations and remain typed fail-closed routes.
/// </summary>
public static class Iso6946NormativeCoverage
{
    public static IReadOnlyList<Iso6946CoverageItem> Equations { get; } = new[]
    {
        E("EQ-1", "6.5.2", "Iso6946Equations.Eq1UValue"),
        E("EQ-2", "6.6", "Iso6946Equations.Eq2ComponentResistance"),
        E("EQ-3", "6.7.1.1", "Iso6946Equations.Eq3LayerResistance"),
        E("EQ-4", "6.7.1.2", "Iso6946Equations.Eq4TotalResistance"),
        E("EQ-5", "6.7.2.2", "Iso6946Equations.Eq5InhomogeneousMean"),
        E("EQ-6", "6.7.2.3", "Iso6946Equations.Eq6UpperLimit"),
        E("EQ-7", "6.7.2.4", "Iso6946Equations.Eq7EquivalentLayerResistance"),
        E("EQ-8", "6.7.2.4", "Iso6946Equations.Eq8EquivalentLayerResistanceFromConductivity"),
        E("EQ-9", "6.7.2.4", "Iso6946Equations.Eq9EquivalentConductivity"),
        E("EQ-10", "6.7.2.5", "Iso6946Equations.Eq10MaximumRelativeErrorPercent"),
        E("EQ-11", "6.9.3", "Iso6946Equations.Eq11SlightlyVentilated / policy-aware calculator route"),
        E("EQ-12", "6.10.3", "Iso6946Equations.Eq12UnheatedSpaceResistance / policy-aware calculator route"),
        E("EQ-C1", "Annex C.1", "Iso6946Equations.C1SurfaceResistance"),
        E("EQ-C2", "Annex C.1", "Iso6946Equations.C2RadiativeCoefficient"),
        E("EQ-C3", "Annex C.1", "Iso6946Equations.C3BlackBodyRadiativeCoefficient"),
        E("EQ-C4", "Annex C.1", "Iso6946Equations.C4InteriorConvectiveCoefficient"),
        E("EQ-C5", "Annex C.1", "Iso6946Equations.C5ExteriorConvectiveCoefficient"),
        E("EQ-C6", "Annex C.1", "Iso6946Equations.C6ExteriorConvectiveCoefficientFromWind"),
        E("EQ-C7", "Annex C.2", "Iso6946Equations.C7ProjectedSurfaceResistance"),
        E("EQ-D1", "Annex D.2", "Iso6946Equations.D1AirspaceResistance"),
        E("EQ-D2", "Annex D.2", "Iso6946Equations.D2InclinedAirspaceConvectiveCoefficient"),
        E("EQ-D3", "Annex D.2", "Iso6946Equations.D3AirspaceRadiativeCoefficient"),
        E("EQ-D4", "Annex D.2", "Iso6946Equations.D4RadiationExchangeFactor"),
        E("EQ-D5", "Annex D.4", "Iso6946Equations.D5SmallAirVoidResistance"),
        E("EQ-D6", "Annex D.4", "Iso6946Equations.D6SmallAirVoidRadiativeCoefficient"),
        E("EQ-E1", "Annex E.2.1", "Iso6946Equations.E1TaperedRectangularU"),
        E("EQ-E2", "Annex E.2.2", "Iso6946Equations.E2TriangleThickestAtApexU"),
        E("EQ-E3", "Annex E.2.3", "Iso6946Equations.E3TriangleThinnestAtApexU"),
        E("EQ-E4", "Annex E.2.4", "Iso6946Equations.E4TriangleThreeThicknessesU"),
        E("EQ-E5", "Annex E.3", "Iso6946Equations.E5MeanTaperedLayerResistance"),
        E("EQ-E6", "Annex E.3", "Iso6946Equations.E6MaximumTaperedLayerResistance"),
        E("EQ-E7", "Annex E.3", "Iso6946Equations.E7AreaWeightedU"),
        E("EQ-E8", "Annex E.3", "Iso6946Equations.E8TotalResistanceFromU"),
        E("EQ-F1", "Annex F.1", "Iso6946Equations.F1CorrectedU"),
        E("EQ-F2", "Annex F.1", "Iso6946Equations.F2TotalCorrection"),
        E("EQ-F3", "Annex F.2.2", "Iso6946Equations.F3AirGapCorrection"),
        E("EQ-F4", "Annex F.3.1", "Iso6946Equations.F4MechanicalFastenerDetailed"),
        E("EQ-F5", "Annex F.3.2", "Iso6946Equations.F5MechanicalFastenerApproximate (corrected d0 denominator)"),
        E("EQ-F6", "Annex F.4.2", "Iso6946Equations.F6InvertedRoofRainwaterCorrection"),
    };

    public static IReadOnlyList<Iso6946CoverageItem> Tables { get; } = new[]
    {
        T("TABLE-1", "Introduction", Iso6946CoverageStatus.InformativeContext, "Iso6946Standard descriptor / EPB M2-5 registry"),
        T("TABLE-2", "6.1", Iso6946CoverageStatus.RepresentedByTypedContract, "EpbConstructionThermalPerformance"),
        T("TABLE-3", "6.3", Iso6946CoverageStatus.RepresentedByTypedContract, "EpbOpaqueConstruction / EpbMaterialLayer"),
        T("TABLE-4", "6.3", Iso6946CoverageStatus.RepresentedByTypedContract, "EpbMaterialThermalProperty"),
        T("TABLE-5", "6.3", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables + Annex-C/D routes"),
        T("TABLE-6", "6.3", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.StefanBoltzmannConstant"),
        T("TABLE-7", "6.8", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.SurfaceResistancesTable7"),
        T("TABLE-8", "6.9.2", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.StillAirLayerResistanceTable8"),
        T("TABLE-9", "6.10.2", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.RoofSpaceResistanceTable9"),
        T("TABLE-A1", "Annex A.2", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946Standard / explicit dependency registry"),
        T("TABLE-A2", "Annex A.4", Iso6946CoverageStatus.RepresentedByTypedContract, "EpbMaterialThermalProperty provenance contract"),
        T("TABLE-A3", "Annex A.3", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.AllowSimplifiedInhomogeneousMethod"),
        T("TABLE-A4", "Annex A.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.RequireMaximumErrorEstimate"),
        T("TABLE-A5", "Annex A.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.UseAnnexCForSpecificBoundaryConditions"),
        T("TABLE-A6", "Annex A.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet ventilation/unheated-space choices"),
        T("TABLE-A7", "Annex A.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.AverageRainfallMillimetresPerDay"),
        T("TABLE-B1", "Annex B.2", Iso6946CoverageStatus.InformativeContext, "Iso6946ChoiceSet.InformativeAnnexB provenance"),
        T("TABLE-B2", "Annex B.4", Iso6946CoverageStatus.RepresentedByTypedContract, "EpbMaterialThermalProperty source/provenance boundary"),
        T("TABLE-B3", "Annex B.3", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.InformativeAnnexB"),
        T("TABLE-B4", "Annex B.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.InformativeAnnexB"),
        T("TABLE-B5", "Annex B.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.InformativeAnnexB"),
        T("TABLE-B6", "Annex B.4", Iso6946CoverageStatus.RepresentedByChoicePolicy, "Iso6946ChoiceSet.InformativeAnnexB"),
        T("TABLE-B7", "Annex B.4", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.InformativeAverageRainfallTableB7"),
        T("TABLE-C1", "Annex C.1", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.InteriorConvectiveCoefficientTableC1"),
        T("TABLE-D1", "Annex D.2", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Equations.TableD1ConvectiveCoefficient"),
        T("TABLE-D2", "Annex D.2", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Equations.TableD2ConvectiveCoefficient"),
        T("TABLE-E1", "Annex E.1", Iso6946CoverageStatus.RepresentedByTypedContract, "Annex-E equation method parameters / geometry decomposition supplied explicitly"),
        T("TABLE-F1", "Annex F.2.2", Iso6946CoverageStatus.ImplementedCalculationData, "Iso6946Tables.AirGapCorrectionLevelTableF1"),
    };

    public static int EquationCount => Equations.Count;
    public static int TableCount => Tables.Count;

    private static Iso6946CoverageItem E(string id, string clause, string implementation) =>
        new(id, clause, "Equation", Iso6946CoverageStatus.ImplementedEquation, implementation);

    private static Iso6946CoverageItem T(string id, string clause, Iso6946CoverageStatus status, string implementation) =>
        new(id, clause, "Table", status, implementation);
}
