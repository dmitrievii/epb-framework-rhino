namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

public sealed record H5050CoverageItem(string Id, string Source, bool Executable, bool SourceInputsClosed, string Note);

/// <summary>Explicit source-surface register; H 5050-2 acceptance remains an independent numerical gate.</summary>
public static class H5050NormativeCoverage
{
    public static IReadOnlyList<H5050CoverageItem> Items { get; } = new H5050CoverageItem[]
    {
        new("H5050-5-HHSB", "H 5050-1 section 5.2", true, true, "Residential HHSB default and monthly allocation"),
        new("H5050-5-BSB", "H 5050-1 section 5.3 / B 8110-5 use profiles", true, true, "Equation (4) is evaluated from the typed B 8110-5 usage-profile heat-gain data for every non-residential zone; no free BSB fallback is used."),
        new("H5050-6", "H 5050-1 section 6", true, true, "Heating/cooling energy-effort indicators"),
        new("H5050-7.2", "H 5050-1 section 7.2", true, false, "Phase 1 corrects Eq.(9) reference ventilation, but §7.2.7 NWG routing and source gain-state conflicts remain open under the AT2025 profile."),
        new("H5050-7.4", "H 5050-1 section 7.4", true, false, "Scenario states are explicit, but §7.4 contains unresolved cross-state gain/gamma identifiers; source closure is intentionally false."),
        new("H5050-7.5", "H 5050-1 section 7.5", true, false, "Site states are explicit, but the same unresolved state-variable conflicts prevent source closure."),
        new("H5050-7.6", "H 5050-1 section 7.6", true, true, "Carrier-resolved final-energy aggregation"),
        new("H5050-8", "H 5050-1 section 8", true, false, "NWG routing remains partially open: §7.2.7 and H5050-2 §6.1 overlay must be integrated without contaminating generic production semantics."),
        new("H5050-9.1", "H 5050-1 section 9.1", true, true, "Annual and monthly primary-energy aggregation"),
        new("H5050-9.2", "H 5050-1 section 9.2", true, true, "Annual and monthly CO2-equivalent aggregation"),
        new("H5050-9.3", "H 5050-1 section 9.3", true, false, "Monthly helper equations exist, but zero-denominator and PV/allocation dependencies remain explicit profile gates."),
        new("OIB-7", "OIB-Richtlinie 6:2025 section 7", true, true, "2026–2035 conversion factors"),
        new("OIB-8", "OIB-Richtlinie 6:2025 section 8", true, false, "Reference equipment plan represented; independent executable equipment and combined service expenditure are not admitted"),
    };

    public static bool IsExecutableSourceSurfaceClosed => Items.Count > 0 && Items.All(x => x.Executable);
    public static bool IsSourceSurfaceClosed => Items.Count > 0 && Items.All(x => x.Executable && x.SourceInputsClosed);
    public static bool IsNumericallyAccepted => false;
}
