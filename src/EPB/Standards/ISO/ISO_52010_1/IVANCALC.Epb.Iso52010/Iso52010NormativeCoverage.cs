namespace IVANCALC.Epb.Iso52010;

public enum Iso52010CoverageStatus
{
    Implemented,
    ImplementedData,
    ExternalDependency,
    InformativeDefault,
    SourceIssuePreserved,
}

public sealed record Iso52010CoverageItem(string Id, string Clause, Iso52010CoverageStatus Status, string Implementation);

public static class Iso52010NormativeCoverage
{
    public static IReadOnlyList<Iso52010CoverageItem> Items { get; } = Build();

    public static int NumberedEquationCount => Items.Count(x => x.Id.StartsWith("EQ-", StringComparison.Ordinal));
    public static int TableSurfaceCount => Items.Count(x => x.Id.StartsWith("TABLE-", StringComparison.Ordinal));

    private static IReadOnlyList<Iso52010CoverageItem> Build()
    {
        var items = new List<Iso52010CoverageItem>();
        for (var i = 1; i <= 43; i++)
        {
            var clause = i <= 21 ? "6.4.1" : i <= 25 ? "6.4.2" : i <= 39 ? "6.4.4" : i <= 42 ? "6.4.5" : "6.4.6";
            var status = i is 24 or 27 ? Iso52010CoverageStatus.SourceIssuePreserved : Iso52010CoverageStatus.Implemented;
            items.Add(new($"EQ-{i:00}", clause, status, $"Iso52010Equations Formula ({i})"));
        }

        items.Add(new("PROC-6.2-AGGREGATION", "6.2", Iso52010CoverageStatus.Implemented, "Hourly -> daily/monthly/yearly sums and means with hourly irradiance converted to kWh/m2"));
        items.Add(new("PROC-6.4.2-DIRECT-HORIZONTAL", "6.4.2", Iso52010CoverageStatus.Implemented, "Direct horizontal beam -> direct normal conversion by division through sin(alpha_sol), with zero-altitude fail-closed semantics"));
        items.Add(new("QUALITY-7", "7", Iso52010CoverageStatus.Implemented, "Practical-range warning checks; signed incidental low-angle solar values are not silently clamped"));
        items.Add(new("COMPLIANCE-8", "8", Iso52010CoverageStatus.ImplementedData, "Weather dataset application-range/type/source documentation retained in EpbWeatherDatasetMetadata"));
        items.Add(new("EXT-ISO15927-4", "6.3.2", Iso52010CoverageStatus.ExternalDependency, "Weather-source preparation/compliance remains owned by ISO 15927-4; EPW provider makes no compliance claim"));
        items.Add(new("EXT-ISO52016", "6.4.5.3", Iso52010CoverageStatus.ExternalDependency, "Detailed direct+diffuse shading delegated to ISO 52016-1"));

        // 26 table surfaces: Tables 1..9, Annex-A Tables A.1..A.9 and Annex-B Tables B.1..B.5/B.7..B.9.
        items.Add(new("TABLE-1", "Introduction", Iso52010CoverageStatus.ImplementedData, "EpbStandardDescriptor -> M1-13"));
        items.Add(new("TABLE-2", "6.1", Iso52010CoverageStatus.ImplementedData, "Climate-dataset metadata contract"));
        items.Add(new("TABLE-3", "6.1", Iso52010CoverageStatus.ImplementedData, "Iso52010HourlyResult calculated solar outputs"));
        items.Add(new("TABLE-4", "6.1", Iso52010CoverageStatus.ImplementedData, "Pass-through external climate outputs"));
        items.Add(new("TABLE-5", "6.3.3", Iso52010CoverageStatus.ImplementedData, "Hourly GHI/DNI/DHI/direct-horizontal + albedo contract"));
        items.Add(new("TABLE-6", "6.3.4", Iso52010CoverageStatus.ImplementedData, "EpbSolarSurfaceOrientation"));
        items.Add(new("TABLE-7", "6.3.4", Iso52010CoverageStatus.ImplementedData, "Iso52010DistantShadingGeometry"));
        items.Add(new("TABLE-8", "6.3.5", Iso52010CoverageStatus.ImplementedData, "Eight Perez clearness classes"));
        items.Add(new("TABLE-9", "6.3.5", Iso52010CoverageStatus.SourceIssuePreserved, "pi, Gsol,c=1370 W/m2, K=1.014 rad^-3, Kv=115 lm/W; demo K=1.104 isolated"));

        items.Add(new("TABLE-A.1", "Annex A.2", Iso52010CoverageStatus.ImplementedData, "No selectable cross-EPB reference rows in this document; external dependencies are separately registered"));
        items.Add(new("TABLE-A.2", "Annex A.3", Iso52010CoverageStatus.ImplementedData, "EpbWeatherDatasetMetadata + station coordinates/time-zone/source provenance"));
        items.Add(new("TABLE-A.3", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "Iso52010BeamSplitMethod"));
        items.Add(new("TABLE-A.4", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "Iso52010GroundReflectivityMode"));
        items.Add(new("TABLE-A.5", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "FixedGroundReflectivity 0..1"));
        items.Add(new("TABLE-A.6", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "Condition-dependent albedo supplied explicitly per weather sample or local resolved condition; no hidden condition classifier"));
        items.Add(new("TABLE-A.7", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "Iso52010ShadingMethod"));
        items.Add(new("TABLE-A.8", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "SkylineSegmentMaximum + SkylineSegmentsFixedWidth"));
        items.Add(new("TABLE-A.9", "Annex A.4", Iso52010CoverageStatus.ImplementedData, "Iso52010IlluminanceMethod"));

        items.Add(new("TABLE-B.1", "Annex B.2", Iso52010CoverageStatus.InformativeDefault, "No alternate EPB reference choice"));
        items.Add(new("TABLE-B.2", "Annex B.3", Iso52010CoverageStatus.InformativeDefault, "DRYCOLD.TMY / Denver validation-climate metadata is informative and not a production station default"));
        items.Add(new("TABLE-B.3", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Beam split Method 1"));
        items.Add(new("TABLE-B.4", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Fixed ground reflectivity"));
        items.Add(new("TABLE-B.5", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Fixed ground reflectivity 0.20"));
        items.Add(new("TABLE-B.7", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Shading not calculated in ISO 52010-1 by default; simplified method is the allowed native fallback"));
        items.Add(new("TABLE-B.8", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Skyline maximum 15; fixed width = No"));
        items.Add(new("TABLE-B.9", "Annex B.4", Iso52010CoverageStatus.InformativeDefault, "Illuminance Method 1"));
        return items;
    }
}
