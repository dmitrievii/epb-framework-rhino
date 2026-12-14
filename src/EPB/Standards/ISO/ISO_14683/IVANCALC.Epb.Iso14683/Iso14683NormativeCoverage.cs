namespace IVANCALC.Epb.Iso14683;

public sealed record Iso14683CoverageItem(string Id, string Reference, string Status);

public static class Iso14683NormativeCoverage
{
    public static IReadOnlyList<Iso14683CoverageItem> Items { get; } = new[]
    {
        new Iso14683CoverageItem("EQ-1", "Formula (1)", "EXECUTED_COMPLETE"),
        new Iso14683CoverageItem("EQ-2", "Formula (2)", "EXECUTED_COMPLETE"),
        new Iso14683CoverageItem("EQ-3", "Formula (3)", "EXECUTED_COMPLETE"),
        new Iso14683CoverageItem("TABLE-C1", "Annex C Table C.1", "DATA_COMPLETE"),
        new Iso14683CoverageItem("TABLE-C2", "Annex C Table C.2 — 76 default details", "DATA_COMPLETE"),
        new Iso14683CoverageItem("ANNEX-A", "Annex A method/input template", "POLICY_COMPLETE"),
        new Iso14683CoverageItem("ANNEX-B", "Annex B informative defaults", "POLICY_COMPLETE"),
        new Iso14683CoverageItem("ISO10211", "Clause 6.5 detailed numerical method", "EXTERNAL_DETAILED_ROUTE"),
    };
}
