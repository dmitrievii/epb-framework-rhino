namespace IVANCALC.Epb.Iso13789;

public sealed record Iso13789CoverageItem(string Id, string Reference, string Status);

public static class Iso13789NormativeCoverage
{
    public static IReadOnlyList<Iso13789CoverageItem> Items { get; } = Build();
    public static int EquationSurfaceCount => Items.Count(x => x.Id.StartsWith("EQ-", StringComparison.Ordinal));
    public static int TableSurfaceCount => Items.Count(x => x.Id.StartsWith("TAB-", StringComparison.Ordinal));

    private static IReadOnlyList<Iso13789CoverageItem> Build()
    {
        var x = new List<Iso13789CoverageItem>();
        for (var i=1;i<=13;i++) x.Add(new($"EQ-{i:00}", $"Formula ({i})", "EXECUTED_COMPLETE"));
        x.Add(new("EQ-C1", "Annex C Formula (C.1)", "EXECUTED_COMPLETE"));
        x.Add(new("EQ-B6", "Annex B Table B.6 embedded default Htb formula", "EXECUTED_INFORMATIVE_DEFAULT"));
        for (var i=1;i<=8;i++) x.Add(new($"TAB-{i:00}", $"Table {i}", "DATA_OR_METADATA_COMPLETE"));
        for (var i=1;i<=9;i++) x.Add(new($"TAB-A{i}", $"Annex A Table A.{i}", "POLICY_TEMPLATE_COMPLETE"));
        for (var i=1;i<=9;i++) x.Add(new($"TAB-B{i}", $"Annex B Table B.{i}", "INFORMATIVE_DEFAULT_COMPLETE"));
        x.Add(new("CLAUSE-10", "Clause 10 report requirements", "REPORT_CHECKLIST_COMPLETE"));
        x.Add(new("EXT-ISO6946", "ISO 6946 opaque U/R", "TYPED_UPSTREAM_HANDOFF"));
        x.Add(new("EXT-ISO10077", "ISO 10077-1 window/door U", "TYPED_UPSTREAM_HANDOFF"));
        x.Add(new("EXT-ISO13370", "ISO 13370 ground coefficients and hourly ground quantities", "TYPED_UPSTREAM_HANDOFF"));
        x.Add(new("EXT-ISO14683", "ISO 14683 linear thermal bridges", "TYPED_UPSTREAM_HANDOFF"));
        x.Add(new("EXT-ISO10211", "ISO 10211 detailed thermal bridges/point bridges", "EXTERNAL_DETAILED_ROUTE"));
        x.Add(new("EXT-ISO12631", "ISO 12631 curtain wall U", "EXTERNAL_PROPERTY_ROUTE"));
        x.Add(new("EXT-EN16798-7", "Annex B Table B.8 airflow determination", "EXTERNAL_AIRFLOW_OWNER"));
        x.Add(new("SRC-001", Iso13789Standard.SourceIssueAnnexB9TableReference, "SOURCE_ISSUE_EXPLICIT"));
        x.Add(new("SRC-002", Iso13789Standard.SourceIssueAirHeatCapacity, "SOURCE_ISSUE_EXPLICIT"));
        x.Add(new("VAL-001", Iso13789Standard.ValidationIssueTrAnnexM3, "VALIDATION_DIFFERENCE_EXPLICIT"));
        return x;
    }
}
