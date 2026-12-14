namespace IVANCALC.Epb.Iso13370;

public sealed record Iso13370CoverageItem(string Id, string Clause, string Surface, string Status);

public static class Iso13370NormativeCoverage
{
    public static IReadOnlyList<Iso13370CoverageItem> Items { get; } = Build();
    public static int EquationProcedureCount => Items.Count(x => x.Id.StartsWith("EQ-") || x.Id.StartsWith("PROC-"));

    private static IReadOnlyList<Iso13370CoverageItem> Build()
    {
        var items = new List<Iso13370CoverageItem>();
        for (var i = 1; i <= 20; i++) items.Add(new($"EQ-{i:00}", i <= 2 ? "5/6" : "7", $"Formula ({i})", "Implemented"));
        items.Add(new("PROC-7.5", "7.5", "Partly heated basement area-weighted procedure", "Implemented"));
        for (var i = 1; i <= 15; i++) items.Add(new($"EQ-C{i:00}", "Annex C", $"Formula (C.{i})", "Implemented"));
        for (var i = 1; i <= 6; i++) items.Add(new($"EQ-D{i:00}", "Annex D", $"Formula (D.{i})", "Implemented"));
        for (var i = 1; i <= 4; i++) items.Add(new($"EQ-E{i:00}", "Annex E", $"Formula (E.{i})", "Implemented"));
        for (var i = 1; i <= 3; i++) items.Add(new($"EQ-F{i:00}", "Annex F", $"Formula (F.{i})", i == 3 ? "ImplementedExternalNumericalInput" : "Implemented"));
        for (var i = 1; i <= 7; i++) items.Add(new($"EQ-G{i:00}", "Annex G", $"Formula (G.{i})", "Implemented"));
        for (var i = 1; i <= 11; i++) items.Add(new($"EQ-H{i:00}", "Annex H", $"Formula (H.{i})", "Implemented"));
        items.Add(new("TAB-7", "6.4.1", "Ground thermal properties", "ImplementedAsData"));
        items.Add(new("TAB-8", "7.2", "Wind shielding factors", "ImplementedAsData"));
        items.Add(new("TAB-H1", "H.2", "Periodic penetration depth", "ImplementedAsData"));
        items.Add(new("TAB-H2", "H.3", "Phase differences", "ImplementedAsData"));
        items.Add(new("ANNEX-A", "Annex A", "Method/input selection template", "ExplicitChoiceSetSurface"));
        items.Add(new("ANNEX-B", "Annex B", "Informative default choices", "ImplementedAsChoiceSet"));
        return items;
    }
}
