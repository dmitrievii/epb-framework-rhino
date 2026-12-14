namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056CoverageState
{
    Implemented,
    ImplementedParametric,
    RegisteredFailClosed,
    ValidationPending,
}

public sealed record H5056CoverageItem(
    string Id,
    string Section,
    string Topic,
    H5056CoverageState State,
    string Implementation,
    string ValidationEvidence);

/// <summary>
/// Machine-auditable coverage register for the H 5056-1:2025 normative calculation surface.
/// Phase 5.0 rebaseline: states are claim-boundary markers, not a declaration that an equation family is numerically correct. Confirmed audit defects downgrade affected families to ValidationPending until repaired and independently revalidated.
/// </summary>
public static class H5056NormativeCoverage
{
    public static IReadOnlyList<H5056CoverageItem> Items { get; } = new H5056CoverageItem[]
    {
        new("H5056-S05", "5", "Object data, heating-circuit temperatures, DHW demand, demand shares", H5056CoverageState.ImplementedParametric, "H5056NormativeEquationKernel + pre-balance", "Eq. 8 and demand-share controls"),
        new("H5056-S06", "6", "Monthly/annual heating energy demand and total-loss utilization", H5056CoverageState.ValidationPending, "Eq. 13, 15-21 kernel", "Scalar oracle controls; full H5056-2 HEB vectors pending"),
        new("H5056-S07", "7", "DHW emission, distribution, storage and generation losses", H5056CoverageState.ValidationPending, "Pre-balance + equation kernel", "H5056-2 Eq.21 acceptance for EFH/MFH/NWG A1"),
        new("H5056-S08", "8", "Space-heating emission, distribution, storage and generation losses", H5056CoverageState.ValidationPending, "Equation kernel and typed system contract", "H5056-2 full HEB acceptance pending"),
        new("H5056-S09-AW", "9", "Heat pumps — outdoor-air/water source family", H5056CoverageState.ValidationPending, "Typed Table 41/43/45 air/water route; bivalent-alternative boundary is named reconciliation", "Runtime overload repaired; exact-bivalence, combined-operation and Table-41 Part-2 year semantics remain explicitly non-closed"),
        new("H5056-S09-WW", "9", "Heat pumps — groundwater/surface-water to water source family", H5056CoverageState.ValidationPending, "Typed Table 41/43/45 water/water route with +10 °C groundwater source", "Monovalent runtime source route executable; exact Table-41 construction period required for source-closed f0 selection"),
        new("H5056-S09-BRINE", "9", "Heat pumps — brine/water source family", H5056CoverageState.RegisteredFailClosed, "Typed Table-41 family registered; complete Table-43/45 production route intentionally absent", "Unsupported family throws EAW-H5056-HP-TECHNOLOGY; no water/water fallback"),
        new("H5056-S09-DX", "9", "Heat pumps — direct-exchange ground/water source family", H5056CoverageState.RegisteredFailClosed, "Typed Table-41 family registered; complete Table-43/45 production route intentionally absent", "Unsupported family throws EAW-H5056-HP-TECHNOLOGY; no air/water fallback"),
        new("H5056-S09-WASTE", "9", "Heat pumps — wastewater source family", H5056CoverageState.RegisteredFailClosed, "Typed Table-41 family registered; Table 42/43/45 integration pending", "Unsupported family throws EAW-H5056-HP-TECHNOLOGY"),
        new("H5056-S09-DHW-COMPACT", "9.5", "Heat pumps — compact air/water DHW unit", H5056CoverageState.RegisteredFailClosed, "Typed Table-41 family registered; §9.5 production topology pending", "No generic heat-pump fallback"),
        new("H5056-S09-BIV-ALT", "9.4.1", "Heat pumps — bivalent-alternative operation", H5056CoverageState.ValidationPending, "Eq.146-151 route retained with explicit HP-inclusive exact-Bp reconciliation", "Combined RH/DHW and modulating-duration source semantics remain non-closed"),
        new("H5056-S09-BIV-PAR", "9.4.2", "Heat pumps — bivalent-parallel operation", H5056CoverageState.ValidationPending, "Dedicated typed Eq.152-159 HGT allocation route", "Equation allocation implemented source-exact; complete equipment/carrier end-to-end recertification pending"),
        new("H5056-S10", "10", "Solar thermal monthly yield, allocation, pipe losses and recoverable heated-envelope losses", H5056CoverageState.ValidationPending, "Eq.25 + Eq.160-177 typed solar route; S45 collector yield separated from printed I_S/I_S,ges runtime weighting", "Table-49 topology repaired; collector-pipe qRo and monthly 20% curtailment remain named source-open reconciliations; Table-50 compatibility tracked separately"),
        new("H5056-S11", "11", "Air heating", H5056CoverageState.ValidationPending, "Phase-5.6 typed H5057→H5056 handoff; source-exact pure-indirect Eq.178-184/188 route; explicit frost Eq.190-196 boundary", "Direct/combined Qcorr,h, mixed-air/recirculation and automatic frost-duration semantics remain fail-closed"),
        new("H5056-S12", "12", "Photovoltaics and OIB RL6:2025 compensation/coverage", H5056CoverageState.ValidationPending, "Phase-5.7 typed Eq.197-222 SolG/Komp/Opt partition, residential xmax and path-aware H5050 allocation", "Battery dispatch and xOpt source gaps remain explicit; H5056-2 PV targets are validation-only, not production lookup"),
        new("H5056-S13", "13", "Auxiliary energy for DHW, heating, HP and solar", H5056CoverageState.ValidationPending, "Typed Eq.223-258 production route with Tables 55-61, DHW/heating pump recovery credits, solar Eq.257 and H5057 Eq.244 coupling slot", "Solar Table-49 row now reaches Eq.257 with 180.03 kWh/a source identity; full H5056-2 HEB acceptance tracked separately"),
        new("H5056-S14", "14", "Humidification final energy", H5056CoverageState.ValidationPending, "Phase-5.6 typed Table61 evaporative Eq.258/260 and Table62 steam Eq.259 technology/carrier routes", "Five Table-62 factors are carrier-resolved; district-steam H5050 conversion mapping remains fail-closed"),
        new("H5056-S15", "15", "CHP / fuel cell thermal losses, auxiliary and electricity yield", H5056CoverageState.ValidationPending, "Phase-5.8 typed §15 source boundary: Table-68 full-load identity plus non-modulating combined Eq.285/292/297/306 and carrier conservation", "H5056-2 Table-58 modulating fuel-cell execution is blocked by EAW-H5056-CHP-044 because Table 68 lacks required 50%-load C/D data; full Eq.261-310 Table-59 acceptance is not claimed"),
        new("H5056-S16", "16", "Electricity yields in the building", H5056CoverageState.ValidationPending, "Phase-5.8 Eq.311-316 aggregate CHP+PV building-electricity balance with direct use and technical surplus/export", "Aggregate surplus is source-exact; technology attribution of simultaneous CHP+PV export remains source-open because no priority split is printed"),
        new("H5056-S17", "17", "Annual/specific energy indicators and HTEB", H5056CoverageState.ValidationPending, "Eq.317-324 equation kernel and public H5056Section17Indicators result surface", "Eq.322-324 are now materialized; full cross-standard numerical certification remains separate"),
        new("H5056-S18", "18", "Standard efficiencies/default tables", H5056CoverageState.ImplementedParametric, "Phase-5.9 complete typed 42-row Tables 65-67 selector plus Eq.(325)-(327) and 10..400 kW power clipping; no nearest-row heuristic", "All 42 printed rows are represented; three historical hand-fed rows remain fail-closed for η30 because C/D are not printed; full-system execution still requires a compatible authored fuel/topology"),
        new("H5056-A", "Annex A", "Surface-heating transmission correction", H5056CoverageState.ImplementedParametric, "Phase-5.9 Eq.A.1/A.2 coupling applied to explicitly associated opaque OutdoorAir transmission elements before B 8110 monthly heating demand", "Scalar A.1/A.2 discriminators plus orchestration/H5050-scenario integration; unsupported boundary classes remain fail-closed rather than reinterpreting θe"),
        new("H5056-B", "Annex B", "Absorption refrigeration machines", H5056CoverageState.ImplementedParametric, "Phase-5.9 two-pass H5058→H5056 generation-only feedback: 1.05·QAbs, second generation-loss evaluation, cooling-attributed ΔQWB returned to H5058", "Main orchestrator and six-state H5050 scenario path execute the same two-pass coupling; carrier-conversion ambiguity remains a downstream H5050 issue"),
        new("H5056-C", "Annex C", "Two-pipe system", H5056CoverageState.ValidationPending, "TwoPipeDemandShares + MFH two-pipe system branch", "H5056-2 MFH Ausstattung 7 evidence registered; numerical acceptance tracked separately"),
        new("H5056-D", "Annex D", "Decentralized heat-generation systems", H5056CoverageState.ValidationPending, "Annex-D mean-unit full-HEB calculation and multiplication by n", "Known H5056-2 dwelling-unit counts; complete HEB route, not generator-only weighting"),
        new("H5056-E", "Annex E", "Editorial normative/informative status conflict", H5056CoverageState.RegisteredFailClosed, "No production obligation is inferred from Annex E while the 2025 foreword conflicts with the contents/annex heading; interim treatment is informative/optional only", "NAQ-H5056-025 / AUD-H5056-052 remains open; no validation target or inferred equation is used to resolve the source conflict"),
    };

    /// <summary>True when every registered H 5056-1 section/annex family has an executable source branch.</summary>
    public static bool IsExecutableSourceSurfaceClosed => false; // Phase-1 audit: executable family presence is not source closure while proxy arithmetic remains.

    /// <summary>
    /// Full normative acceptance additionally requires every registered H 5056-2 equipment family to have
    /// independent numerical acceptance. Alpha.5 intentionally keeps this false until that gate is passed.
    /// </summary>
    public static bool IsFullNormativeCoverage => false; // Requires replacement of audited proxies and 113/113 H5056-2 acceptance.

    /// <summary>True only for the ten-case heating/DHW ReconciledProduction release contract closed in Phase 3.18.</summary>
    public static bool IsAuditedHeatingDhwReleaseProfileClosed => false; // Phase 5.0 rebaseline: prior ten-case closure claim is withdrawn pending repair/re-certification.

    public static int ImplementedCount => Items.Count(x => x.State is H5056CoverageState.Implemented or H5056CoverageState.ImplementedParametric);
    public static int TotalCount => Items.Count;
}
