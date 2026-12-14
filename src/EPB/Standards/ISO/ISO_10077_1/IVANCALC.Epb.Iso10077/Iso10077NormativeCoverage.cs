namespace IVANCALC.Epb.Iso10077;

public enum Iso10077CoverageStatus
{
    ImplementedEquation,
    ImplementedTable,
    InformativeAuthoringDefault,
    ExternalDetailedRoute,
    NotInPhaseScope,
}

public sealed record Iso10077CoverageItem(string Id, string Clause, string Surface, Iso10077CoverageStatus Status, string ImplementationSurface);

public static class Iso10077NormativeCoverage
{
    public static IReadOnlyList<Iso10077CoverageItem> Part1Equations { get; } = new[]
    {
        new Iso10077CoverageItem("EQ-1", "6.3.2.3.1", "Eq. (1) single glazing", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq1SingleGlazingU)),
        new Iso10077CoverageItem("EQ-2", "6.4.2.1.1", "Eq. (2) glazed window", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq2WindowU)),
        new Iso10077CoverageItem("EQ-3", "6.4.2.1.1", "Eq. (3) window with panels", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq3WindowWithPanelsU)),
        new Iso10077CoverageItem("EQ-4", "6.4.2.1.2", "Eq. (4) double window", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq4DoubleWindowSystemU)),
        new Iso10077CoverageItem("EQ-5", "6.4.2.1.3", "Eq. (5) combined glazing", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq5CombinedGlazingU)),
        new Iso10077CoverageItem("EQ-6", "6.4.2.2", "Eq. (6) closed shutter", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq6ClosedShutterU)),
        new Iso10077CoverageItem("EQ-7", "6.4.2.3.1", "Eq. (7) glazed door", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq7FullyGlazedDoorU)),
        new Iso10077CoverageItem("EQ-8", "6.4.2.3.2", "Eq. (8) door with panels", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.Eq8DoorWithPanelsU)),
        new Iso10077CoverageItem("EQ-F1", "F.4", "Eq. (F.1) metal frame", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.F1MetalFrameU)),
        new Iso10077CoverageItem("EQ-G1", "G.3", "Eq. (G.1) improved spacer criterion", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.G1ImprovedSpacerCriterion)),
        new Iso10077CoverageItem("GEO-AREA", "6.3.1.5", "Product area rule", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.ProductArea)),
        new Iso10077CoverageItem("GEO-FRAME", "6.3.1.4", "Frame area projection rule", Iso10077CoverageStatus.ImplementedEquation, nameof(Iso10077Equations.FrameAreaFromProjections)),
    };

    public static IReadOnlyList<Iso10077CoverageItem> DataSurfaces { get; } = new[]
    {
        new Iso10077CoverageItem("F.1", "Annex F", "Approximate frame Uf defaults", Iso10077CoverageStatus.ImplementedTable, nameof(Iso10077Tables.AnnexFTableF1)),
        new Iso10077CoverageItem("F.2/F.4", "Annex F", "Wood/general metal graphical Uf curves", Iso10077CoverageStatus.ExternalDetailedRoute, "Require explicit Uf; graphs are not silently digitized"),
        new Iso10077CoverageItem("G.1/G.2", "Annex G", "Glass-frame Ψg defaults", Iso10077CoverageStatus.ImplementedTable, nameof(Iso10077Tables.AnnexGPsiG)),
        new Iso10077CoverageItem("G.3/G.4", "Annex G", "Glazing-bar Ψgb defaults", Iso10077CoverageStatus.ImplementedTable, nameof(Iso10077Tables.AnnexGPsiGb)),
        new Iso10077CoverageItem("H.1-H.4", "Annex H", "Reference-window Uw tables", Iso10077CoverageStatus.ImplementedTable, nameof(Iso10077Tables.AnnexHReferenceWindows)),
        new Iso10077CoverageItem("TR-A.1", "ISO/TR 52022-2 Annex A", "Typical double/triple glazing Ug authoring catalogue", Iso10077CoverageStatus.InformativeAuthoringDefault, nameof(Iso10077Tables.Tr52022AnnexAGlazingDefaults)),
        new Iso10077CoverageItem("TR-B.1/B.2", "ISO/TR 52022-2 Annex B", "Closed-shutter ΔR authoring defaults", Iso10077CoverageStatus.InformativeAuthoringDefault, nameof(Iso10077Tables.Tr52022AnnexBShutterDefaults)),
        new Iso10077CoverageItem("PART2-2D", "EN ISO 10077-2", "2D numerical frame solver", Iso10077CoverageStatus.NotInPhaseScope, "External Uf/Ψ values accepted; no 2D solver claim in Phase 7.2"),
    };

    public static int Part1EquationCount => Part1Equations.Count;
}
