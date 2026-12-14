namespace IVANCALC.Epb.En16798;

public enum En16798CoverageStatus
{
    Implemented,
    ImplementedData,
    InformativeDefault,
    NationalTemplateExternalChoice,
    ExternalDependency,
    NoCodeContext,
    SourceIssuePreserved,
}

public sealed record En16798CoverageItem(string Id, string Clause, En16798CoverageStatus Status, string Implementation);

public static class En16798NormativeCoverage
{
    public static IReadOnlyList<En16798CoverageItem> Items { get; } = Build();

    public static int EquationProcedureCount => Items.Count(x => x.Id.StartsWith("EQ-", StringComparison.Ordinal));
    public static int TableProfileSurfaceCount => Items.Count(x => x.Id.StartsWith("TABLE-", StringComparison.Ordinal));

    private static IReadOnlyList<En16798CoverageItem> Build()
    {
        var items = new List<En16798CoverageItem>
        {
            new("EQ-01", "6.3.2.2 Formula (1)", En16798CoverageStatus.Implemented, "En16798Equations.PerceivedAirQualityTotalVentilationLps"),
            new("EQ-02", "6.3.2.3 Formula (2)", En16798CoverageStatus.Implemented, "En16798Equations.SubstanceDilutionVentilationM3s"),
            new("EQ-03", "A.2.2 Formula (A.1)", En16798CoverageStatus.NationalTemplateExternalChoice, "Annex A is a normative national-choice template; generic B.1-equivalent function exists but no Austrian value is invented"),
            new("EQ-04", "B.2.2 Formula (B.1)", En16798CoverageStatus.InformativeDefault, "En16798Equations.RunningMeanOutdoorTemperatureC"),
            new("EQ-05", "B.2.2 Formula (B.2)", En16798CoverageStatus.InformativeDefault, "En16798Equations.ApproximateRunningMean7DayC"),
            new("EQ-06", "B.2.2 Formula (B.3)", En16798CoverageStatus.InformativeDefault, "En16798Equations.OptimalOperativeTemperatureC"),
            new("EQ-07", "B.2.2 Figure B.1 Category I", En16798CoverageStatus.InformativeDefault, "En16798Equations.AdaptiveTemperatureLimits"),
            new("EQ-08", "B.2.2 Figure B.1 Category II", En16798CoverageStatus.InformativeDefault, "En16798Equations.AdaptiveTemperatureLimits"),
            new("EQ-09", "B.2.2 Figure B.1 Category III", En16798CoverageStatus.InformativeDefault, "En16798Equations.AdaptiveTemperatureLimits"),
            new("EQ-10", "B.3.1.4 higher-of procedure", En16798CoverageStatus.InformativeDefault, "En16798Equations.PredefinedDesignVentilationLps"),
            new("EQ-11", "B.3.2.3 extract multiplier", En16798CoverageStatus.InformativeDefault, "En16798Equations.ResidentialExtractAirflowByCategoryLps"),
        };

        items.Add(new("TABLE-001", "Table 1", En16798CoverageStatus.NoCodeContext, "M1-6 ownership registered in EpbStandardDescriptor"));
        items.Add(new("TABLE-002", "Table 2", En16798CoverageStatus.NoCodeContext, "Symbols/units reflected by typed quantities and API names"));
        items.Add(new("TABLE-003", "Table 3", En16798CoverageStatus.NoCodeContext, "Abbreviations retained in reporting/contract terminology"));
        items.Add(new("TABLE-004", "Table 4", En16798CoverageStatus.ImplementedData, "En16798Tables.ExpectationLevel"));

        for (var i = 1; i <= 22; i++)
            items.Add(new($"TABLE-A{i:00}", i == 22 ? "Annex A Table 22" : $"Table A.{i}", En16798CoverageStatus.NationalTemplateExternalChoice,
                "Normative Annex-A national/project template represented by En16798NationalChoiceDataSheet; no Annex-B values copied into Austrian choices"));

        for (var i = 1; i <= 21; i++)
            items.Add(new($"TABLE-B{i:00}", $"Table B.{i}", En16798CoverageStatus.InformativeDefault, "En16798Tables traceable default data"));

        for (var i = 1; i <= 10; i++)
            items.Add(new($"TABLE-C{i:00}", $"Annex C profile {i}", En16798CoverageStatus.InformativeDefault, "En16798Schedules 24-hour weekday/weekend profiles; missing source values stay null"));

        items.Add(new("EXT-ISO7730", "6.2.1", En16798CoverageStatus.ExternalDependency, "PMV/PPD formula body remains owned by EN ISO 7730; EN 16798 stores acceptance bands only"));
        items.Add(new("EXT-EN16798-3", "6.3.2.3", En16798CoverageStatus.ExternalDependency, "Ventilation effectiveness/system semantics remain external"));
        items.Add(new("EXT-EN16798-7", "7.3", En16798CoverageStatus.ExternalDependency, "Actual natural ventilation airflow remains external; requirements are not actual flow"));
        items.Add(new("EXT-EN15193", "7.5", En16798CoverageStatus.ExternalDependency, "Lighting energy remains external; lux is never converted to W/m2 without a lighting-system provider"));
        items.Add(new("SRC-001", "Annex C / supplied XLSM", En16798CoverageStatus.SourceIssuePreserved, "Standard-derived Office single weekday schedules remain production source; XLSM hourly distribution difference retained as secondary-validation issue"));
        return items;
    }
}
