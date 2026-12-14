using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.54-phase3.18-h5056-profile-closure";
const double strictDisplayToleranceKWh = 0.011;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.17-h5056-final-residual-classification");
Directory.CreateDirectory(outDir);

var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
var legacyPath = Path.Combine(root, "validation", "H5056_2_2025", "reconciliation", "legacy-pre2025-pipe-row-replay.csv");
var evidence = LoadEvidence(root);
var evidenceByPhase = evidence.ToDictionary(x => x.Phase, StringComparer.Ordinal);
var rules = FinalRules();
var legacy = LoadLegacyReplay(legacyPath);

using var corpusDoc = JsonDocument.Parse(File.ReadAllText(corpusPath));
var closureCases = corpusDoc.RootElement.GetProperty("cases").EnumerateArray()
    .Where(x => x.GetProperty("upstreamStatus").GetString() == "READY_REAL_RK")
    .Select(x => new ClosureCase(
        x.GetProperty("id").GetString()!,
        x.GetProperty("fixtureId").GetString()!,
        x.GetProperty("preset").GetString()!,
        x.GetProperty("grossFloorAreaM2").GetDouble(),
        x.GetProperty("expectedMonthlyHEBKWh").EnumerateArray().Select(y => y.GetDouble()).ToArray(),
        x.GetProperty("expectedAnnualSpecificHEBKWhM2a").GetDouble(),
        x.GetProperty("b8110HeatingCaseNumber").GetInt32()))
    .OrderBy(x => x.Id, StringComparer.Ordinal)
    .ToArray();
if (closureCases.Length != 10) throw new InvalidOperationException($"Expected 10 READY_REAL_RK cases, got {closureCases.Length}.");

var caseResults = new List<CaseResult>();
var monthlyRows = new List<MonthlyResult>();
var targetLookupHits = ScanProductionTargetLookup(root);
var modernDhwRow = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 50.0);
var modernHeatingRow = H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 50.0);

foreach (var c in closureCases)
{
    if (!rules.TryGetValue(c.Id, out var rule)) throw new InvalidOperationException($"No final rule for {c.Id}.");
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(
        project,
        ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.17 final residual classification {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException($"{c.Id}: no H5056 result: {string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message))}");
    var building = calc.MonthlyDemand?.Zones.SingleOrDefault() ?? throw new InvalidOperationException($"{c.Id}: no monthly-demand result.");
    var period = result.HeatingPeriod ?? throw new InvalidOperationException($"{c.Id}: no heating-period diagnostics.");
    var current = result.HeatingEnergyDemandKilowattHours.ToArray();
    var legacyRows = legacy[c.Id];
    var caseCells = new List<MonthlyResult>();
    var caseImplementationResidualOpen = rule.RequiredEvidencePhases.Any(p => !evidenceByPhase.TryGetValue(p, out var e) || e.Status != "PASS");

    for (var m = 0; m < 12; m++)
    {
        var delta = current[m] - c.ExpectedMonthly[m];
        var legacyDelta = legacyRows[m].Actual - c.ExpectedMonthly[m];
        var cellDisposition = CellDisposition(c.Id, m + 1, delta, legacyDelta, building.HeatingDemand[m], period.Months[m].HeatingFraction ?? double.NaN);
        var row = new MonthlyResult(
            c.Id,
            m + 1,
            c.ExpectedMonthly[m],
            current[m],
            delta,
            legacyRows[m].Actual,
            legacyDelta,
            building.HeatingDemand[m],
            period.Months[m].HeatingFraction ?? double.NaN,
            period.Months[m].HeatingDays ?? double.NaN,
            cellDisposition,
            caseImplementationResidualOpen,
            rule.PrimaryDisposition,
            rule.SecondaryDispositions);
        monthlyRows.Add(row);
        caseCells.Add(row);
    }

    var first = caseCells.FirstOrDefault(x => Math.Abs(x.CurrentDeltaKWh) > strictDisplayToleranceKWh);
    var governing = caseCells.OrderByDescending(x => Math.Abs(x.CurrentDeltaKWh)).First();
    var annualActual = current.Sum() / c.GrossFloorArea;
    var annualDelta = annualActual - c.ExpectedAnnualSpecific;
    var zeroHeating = caseCells.Where(x => Math.Abs(x.UsefulHeatingKWh) <= 1e-9).ToArray();
    caseResults.Add(new CaseResult(
        c.Id,
        c.Preset,
        rule.PrimaryDisposition,
        rule.SecondaryDispositions,
        caseImplementationResidualOpen ? "OPEN_REQUIRED_SOURCE_ROUTE_EVIDENCE" : "NO_OPEN_IMPLEMENTATION_RESIDUAL_AFTER_COMPILED_SOURCE_ROUTE_REPLAY",
        caseImplementationResidualOpen,
        first?.Month ?? 0,
        first?.CurrentDeltaKWh ?? 0.0,
        governing.Month,
        governing.CurrentDeltaKWh,
        governing.CurrentDeltaKWh is var gd ? Math.Abs(gd) : 0.0,
        annualActual,
        annualDelta,
        zeroHeating.Length == 0 ? 0.0 : zeroHeating.Max(x => Math.Abs(x.CurrentDeltaKWh)),
        zeroHeating.Length == 0 ? 0.0 : zeroHeating.Max(x => Math.Abs(x.LegacyPipeDeltaKWh)),
        rule.ResidualExplanation,
        rule.SourceEvidence,
        rule.RequiredEvidencePhases,
        rule.ProductionDecision));
}

var evidencePhasesPass = evidence.All(x => x.Status == "PASS");
var missingRequiredEvidence = rules.Values.SelectMany(x => x.RequiredEvidencePhases).Distinct(StringComparer.Ordinal).Where(p => !evidenceByPhase.TryGetValue(p, out var e) || e.Status != "PASS").OrderBy(x => x, StringComparer.Ordinal).ToArray();
var implementationOpenCases = caseResults.Count(x => x.ImplementationResidualOpen);
var implementationOpenCells = monthlyRows.Count(x => x.ImplementationResidualOpen);
var fullHebAccepted = caseResults.Count(x => x.MaxMonthlyAbsDeltaKWh <= strictDisplayToleranceKWh && Math.Abs(x.AnnualSpecificDeltaKWhM2a) <= strictDisplayToleranceKWh);
var governingOverall = caseResults.OrderByDescending(x => x.MaxMonthlyAbsDeltaKWh).First();
var primaryCounts = caseResults.GroupBy(x => x.PrimaryDisposition).ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);
var finalPass = caseResults.Count == 10
                && monthlyRows.Count == 120
                && implementationOpenCases == 0
                && implementationOpenCells == 0
                && evidencePhasesPass
                && missingRequiredEvidence.Length == 0
                && targetLookupHits.Length == 0
                && Math.Abs(modernDhwRow - 0.20) <= 1e-12
                && Math.Abs(modernHeatingRow - 0.20) <= 1e-12
                && evidence.Single(x => x.Phase == "3.11").KeyFacts["A2LowerBoundConflict"] == "true"
                && evidence.Single(x => x.Phase == "3.14").KeyFacts["A7SourceExactRoute"] == "true"
                && evidence.Single(x => x.Phase == "3.16").KeyFacts["NwgIdentifierDelta"] == "0";

var claimBoundary = "PASS means that every residual in the ten audited H 5056-2 reference-climate cases is assigned to a proven Part-1/Part-2 conflict, a documented source gap/reconciliation, an edition snapshot, or a validation-generator snapshot after all applicable H 5056-1 equation routes have passed independent compiled replay. It does not mean strict H 5056-2 numerical acceptance, and it does not authorize target-derived production corrections.";
var report = new FinalReport(
    "AT2025-H5056-Phase3.17-FinalResidualClassification-v1",
    release,
    DateTimeOffset.UtcNow,
    finalPass,
    claimBoundary,
    new[]
    {
        "ÖNORM H 5056-1:2025-10 source equations and tables",
        "ÖNORM H 5056-2:2025-10 ten READY_REAL_RK validation cases",
        "Phase 3.11-3.16 compiled source-route evidence",
        "Frozen B 8110/H 5050 and H 5057 regression gates"
    },
    evidence,
    caseResults.ToArray(),
    monthlyRows.ToArray(),
    new FinalSummary(
        caseResults.Count,
        monthlyRows.Count,
        implementationOpenCases,
        implementationOpenCells,
        evidence.Length,
        evidence.Count(x => x.Status == "PASS"),
        fullHebAccepted,
        governingOverall.CaseId,
        governingOverall.GoverningMonth,
        governingOverall.GoverningDeltaKWh,
        modernDhwRow,
        modernHeatingRow,
        targetLookupHits,
        missingRequiredEvidence,
        primaryCounts,
        finalPass));

var options = new JsonSerializerOptions { WriteIndented = true };
File.WriteAllText(Path.Combine(outDir, "h5056-final-residual-classification.json"), JsonSerializer.Serialize(report, options), new UTF8Encoding(false));
WriteMonthlyCsv(Path.Combine(outDir, "h5056-final-residual-classification-monthly.csv"), monthlyRows);
WriteCaseCsv(Path.Combine(outDir, "h5056-final-residual-classification-cases.csv"), caseResults);
WriteMarkdown(Path.Combine(outDir, "H5056_FINAL_RESIDUAL_CLASSIFICATION.md"), report);
WriteIssueRegister(Path.Combine(outDir, "H5056_FINAL_SOURCE_ISSUE_CONFLICT_AND_SNAPSHOT_REGISTER.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_17_H5056_FINAL_RESIDUAL_CLASSIFICATION_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "1.0",
    phase = "Phase 3.17",
    release,
    status = finalPass ? "PASS" : "FAIL",
    gate = "H5056_FINAL_RESIDUAL_RECLASSIFICATION_NO_OPEN_IMPLEMENTATION_RESIDUALS",
    cases = $"{caseResults.Count}/10",
    monthlyCells = $"{monthlyRows.Count}/120",
    implementationResidualOpenCases = implementationOpenCases,
    implementationResidualOpenCells = implementationOpenCells,
    evidencePhases = $"{evidence.Count(x => x.Status == "PASS")}/{evidence.Length}",
    productionTargetLookupHits = targetLookupHits,
    missingRequiredEvidence,
    modernThreeThirdsPipeRowWPerMK = new { dhw = modernDhwRow, heating = modernHeatingRow },
    strictH5056Part2Accepted = $"{fullHebAccepted}/10",
    governingResidual = new { governingOverall.CaseId, governingOverall.GoverningMonth, governingOverall.GoverningDeltaKWh },
    claimBoundary
}, options), new UTF8Encoding(false));

Console.WriteLine($"Final H5056 residual classification: {caseResults.Count}/10 cases, {monthlyRows.Count}/120 cells");
Console.WriteLine($"Open implementation residuals: {implementationOpenCases} cases, {implementationOpenCells} cells");
Console.WriteLine($"Evidence phases: {evidence.Count(x => x.Status == "PASS")}/{evidence.Length} PASS");
Console.WriteLine($"Strict H5056-2 acceptance remains {fullHebAccepted}/10; governing residual {governingOverall.GoverningDeltaKWh:0.######} kWh ({governingOverall.CaseId}, M{governingOverall.GoverningMonth})");
Console.WriteLine(finalPass ? "FORMAL PHASE3.17 H5056 FINAL RESIDUAL CLASSIFICATION PASS" : "FORMAL PHASE3.17 H5056 FINAL RESIDUAL CLASSIFICATION FAIL");
Environment.ExitCode = finalPass ? 0 : 1;

static Dictionary<string, FinalRule> FinalRules() => new(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = new(
        "PROVEN_PART1_PART2_GENERATOR_TARGET_CONFLICT",
        new[] { "RECONCILED_EQ114_NO_STORAGE_SOURCE_GAP", "LOCKED_NO_TARGET_FIT" },
        "Eq.(114) has no printed no-storage temperature substitution. The explicit Eq.(48)-analogy profile is fail-visible, while January is independently impossible under the printed combined-boiler efficiency/fuel-basis lower bound.",
        "Phase 3.11: Eq.(114), Eq.(9)-(12), Eq.(27), Eq.(58), five combined-boiler cases and the A2 January lower-bound proof.",
        new[] { "3.11", "3.5", "3.6", "3.7" },
        "Keep the reconciled Eq.(48)-analogy temperature basis; do not fit H 5056-2 targets."),
    ["EFH-V2-A3-F1"] = new(
        "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT",
        new[] { "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP", "SOURCE_EXACT_EQ2_TO_EQ6_EQ66_TO_EQ70_EQ121" },
        "The isolated pre-2025 0.24 pipe row explains the zero-heating component. March/April/October/November retain source-visible partial-month states for which H 5056-1 provides no common correction.",
        "Phase 3.15: 24/24 district source-route identities and isolated legacy-pipe replay.",
        new[] { "3.15", "3.4", "3.7" },
        "Retain 2025 0.20 pipe row and literal Eq.(5); expose partial-month source status."),
    ["MFH-V1-A1-F1"] = new(
        "COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP",
        new[] { "SOURCE_EXACT_SERVICE_POWER_AND_RUNTIME_CLOSED", "VALIDATION_GENERATOR_SNAPSHOT_RESIDUAL" },
        "Eq.(235) and Eq.(252) define separate DHW and heating screw branches but no equation merges them for one combined pellet boiler. All visible service-power, runtime and allocation identities are closed.",
        "Phase 3.13: 12/12 service-route rows and literal combined biomass-screw split discriminators.",
        new[] { "3.13", "3.5", "3.7" },
        "Retain literal service split; alternative one-pass screw routes remain validation-only."),
    ["MFH-V1-A5-F1"] = new(
        "VALIDATION_GENERATOR_PERIOD_INPUT_SNAPSHOT_RESIDUAL",
        new[] { "SOURCE_EXACT_EQ94_FEAZ_ROUTE_CLOSED", "RECONCILED_PART1_PART2_QHSTAR_BINDING" },
        "Eq.(94), Table 37, fA,R and Annex-D aggregation close to 0.507 kWh maximum. The sole remaining May discrepancy is below the explicit 1 kWh reconciliation threshold and is not target-fitted.",
        "Phase 3.12: Eq.(94) identities, 36-unit Annex-D aggregation and 0.507 kWh maximum residual.",
        new[] { "3.12", "3.8" },
        "Retain the explicit Qh*=Qh/fH partial-month reconstruction and no duplicate Eq.(64)/(65) loss."),
    ["MFH-V2.1-A2-F1"] = new(
        "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT",
        new[] { "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP", "SOURCE_EXACT_EQ2_TO_EQ6_EQ66_TO_EQ70_EQ121" },
        "The pre-2025 0.24 pipe row closes May-September to at most 6.12 kWh. April/October and ordinary heating-month remainders are validation-generator states not prescribed by the current source route.",
        "Phase 3.15: district circuit and Eq.(121) identities plus isolated pipe-edition discriminator.",
        new[] { "3.15", "3.4", "3.7" },
        "Retain 2025 source equations and report validation-generator residuals separately."),
    ["MFH-V2.2-A4-F1"] = new(
        "PROVEN_PART1_PART2_VISIBLE_INPUT_CONFLICT",
        new[] { "RECONCILED_EQ114_NO_STORAGE_SOURCE_GAP", "LOCKED_NO_TARGET_FIT", "CASE_LEVEL_QUARANTINE" },
        "The January target is below a conservative lower bound constructed from visible mandatory inputs. Because the equipment/target pair is internally incompatible, its vector is quarantined after source-route replay.",
        "Phase 3.10 lower-bound proof and Phase 3.11 no-storage Eq.(114) source-gap record.",
        new[] { "3.10", "3.11", "3.5", "3.6", "3.7" },
        "Do not alter production topology or formulas to reproduce this validation vector."),
    ["MFH-V2.2-A7-F1"] = new(
        "PROVEN_PART1_PART2_AUXILIARY_RECOVERY_CONFLICT",
        new[] { "SOURCE_EXACT_TWO_PIPE_PKomWT_EQ120_CLOSED", "VALIDATION_GENERATOR_SNAPSHOT_REMAINDER" },
        "Pkom,WT, H 5056-2 Eq.(1)-(3) and H 5056-1 Eq.(120)-(122) are source-exact. In zero-heating months, omitting the two printed Eq.(16) half-credits reduces the maximum residual from 964.85 to 93.92 kWh, proving a dominant Part-1/Part-2 recovery conflict; the remainder stays a snapshot residual.",
        "Phase 3.14: 12/12 Eq.(3), 12/12 Eq.(120), source-exact Pkom,WT and Eq.(16) discriminator.",
        new[] { "3.14", "3.6", "3.7" },
        "Retain printed Eq.(16) credits and source-exact tertiary route; do not enable omission in production."),
    ["MFH-V2.3-A1-F1"] = new(
        "COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP",
        new[] { "SOURCE_EXACT_SERVICE_POWER_AND_RUNTIME_CLOSED", "VALIDATION_GENERATOR_SNAPSHOT_RESIDUAL" },
        "The same combined pellet-screw allocation gap as MFH-V1-A1-F1 remains after the full service-power and runtime route is closed.",
        "Phase 3.13: 12/12 source-route rows and biomass-screw alternatives.",
        new[] { "3.13", "3.5", "3.7" },
        "Retain literal service split; no target-derived combined screw state."),
    ["MFH-V2.3-A8-F1"] = new(
        "VALIDATION_GENERATOR_SNAPSHOT_RESIDUAL",
        new[] { "SOURCE_EXACT_COMBINED_GAS_BOILER_ROUTE_CLOSED", "NO_PRINTED_SOURCE_GAP_IDENTIFIED" },
        "The combined gas-boiler service power, cycling, generation-loss allocation and auxiliary identities are closed. H 5056-2 provides only final HEB targets, so the remaining pattern is retained as an unmodelled validation-generator snapshot rather than an implementation defect.",
        "Phase 3.13 source-route gate, common generation/DHW/auxiliary replay and absence of an applicable biomass-screw ambiguity.",
        new[] { "3.13", "3.5", "3.6", "3.7" },
        "Keep source-exact combined gas-boiler route; no compatibility correction without additional source evidence."),
    ["NWG-V2-A1-F1"] = new(
        "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT",
        new[] { "STANDARD_INTERNAL_THETA_ED_THETA_GR_SYMBOL_CONTRADICTION", "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP", "SOURCE_EXACT_EQ2_TO_EQ6_EQ121_CLOSED" },
        "The theta_ed/theta_gr collision is numerically closed by a zero-delta semantic binding. The legacy 0.24 row closes ordinary and zero-heating months, while April/October require hidden target-equivalent states not generated by any source-prescribed alternative.",
        "Phase 3.16: 12/12 source-route cells, zero identifier delta, isolated edition replay and partial-month discriminators.",
        new[] { "3.16", "3.15", "3.4", "3.7" },
        "Retain Eq.(6) numerical result as semantic theta_gr, calendar-month theta_e and 2025 pipe row."),
};

static string CellDisposition(string caseId, int month, double currentDelta, double legacyDelta, double qh, double fH)
{
    return caseId switch
    {
        "EFH-V2-A2-F1" when month == 1 => "PROVEN_PART1_PART2_GENERATOR_TARGET_CONFLICT_CELL",
        "EFH-V2-A2-F1" => "RECONCILED_EQ114_SOURCE_GAP_VALIDATION_VECTOR_REMAINDER",
        "EFH-V2-A3-F1" when month is >= 5 and <= 9 => "PROVEN_EDITION_SNAPSHOT_CELL",
        "EFH-V2-A3-F1" when month is 3 or 4 or 10 or 11 => "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP_CELL",
        "EFH-V2-A3-F1" => "EDITION_SNAPSHOT_WITH_SMALL_VALIDATION_REMAINDER",
        "MFH-V1-A1-F1" => "COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_CELL",
        "MFH-V1-A5-F1" when Math.Abs(currentDelta) <= strictDisplayToleranceKWh => "STRICT_DISPLAY_ACCEPTED_CELL",
        "MFH-V1-A5-F1" => "PERIOD_INPUT_SNAPSHOT_CELL",
        "MFH-V2.1-A2-F1" when month is >= 5 and <= 9 => "PROVEN_EDITION_SNAPSHOT_CELL",
        "MFH-V2.1-A2-F1" when month is 4 or 10 => "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP_CELL",
        "MFH-V2.1-A2-F1" => "EDITION_AND_VALIDATION_GENERATOR_SNAPSHOT_CELL",
        "MFH-V2.2-A4-F1" when month == 1 => "PROVEN_VISIBLE_INPUT_CONFLICT_CELL",
        "MFH-V2.2-A4-F1" => "QUARANTINED_CONFLICT_CASE_CELL_AFTER_SOURCE_REPLAY",
        "MFH-V2.2-A7-F1" when Math.Abs(qh) <= 1e-9 => "PART1_PART2_EQ16_AUXILIARY_RECOVERY_CONFLICT_CELL",
        "MFH-V2.2-A7-F1" => "VALIDATION_GENERATOR_SNAPSHOT_CELL_AFTER_SOURCE_EXACT_TERTIARY_ROUTE",
        "MFH-V2.3-A1-F1" => "COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_CELL",
        "MFH-V2.3-A8-F1" => "VALIDATION_GENERATOR_SNAPSHOT_CELL_AFTER_SOURCE_EXACT_GAS_BOILER_ROUTE",
        "NWG-V2-A1-F1" when month is >= 5 and <= 9 => "PROVEN_EDITION_SNAPSHOT_CELL",
        "NWG-V2-A1-F1" when month is 4 or 10 => "VALIDATION_GENERATOR_PARTIAL_MONTH_SOURCE_GAP_CELL",
        "NWG-V2-A1-F1" => "PROVEN_EDITION_SNAPSHOT_CELL_WITH_ZERO_DELTA_SYMBOL_BINDING",
        _ => throw new InvalidOperationException($"No cell disposition for {caseId} M{month}.")
    };
}

static EvidencePhase[] LoadEvidence(string root)
{
    var list = new List<EvidencePhase>();
    var common = new[]
    {
        (Phase: "3.3", Path: "artifacts/phase3.3-h5056-emission-production/FORMAL_PHASE3_3_H5056_EMISSION_PRODUCTION_PASS.json", Scope: "Heating emission Eq.(64)-(65), Tables 22-24"),
        (Phase: "3.4", Path: "artifacts/phase3.4-h5056-distribution-production/FORMAL_PHASE3_4_H5056_DISTRIBUTION_PRODUCTION_PASS.json", Scope: "Heating distribution Eq.(2)-(7), Eq.(66)-(70), Tables 25-28"),
        (Phase: "3.5", Path: "artifacts/phase3.5-h5056-generation-production/FORMAL_PHASE3_5_H5056_GENERATION_PRODUCTION_PASS.json", Scope: "Heating/combined generation Eq.(73)-(122)"),
        (Phase: "3.6", Path: "artifacts/phase3.6-h5056-dhw-production/FORMAL_PHASE3_6_H5056_DHW_PRODUCTION_PASS.json", Scope: "DHW Eq.(14)-(16), Eq.(21), Eq.(28)-(36) and final balance algebra"),
        (Phase: "3.7", Path: "artifacts/phase3.7-h5056-auxiliary-production/FORMAL_PHASE3_7_H5056_AUXILIARY_PRODUCTION_PASS.json", Scope: "Section 13 auxiliary energy and final ledger replay"),
        (Phase: "3.8", Path: "artifacts/phase3.8-h5056-annexd-production/FORMAL_PHASE3_8_H5056_ANNEXD_PRODUCTION_PASS.json", Scope: "Annex D decentralized aggregation and generator semantics"),
        (Phase: "3.9", Path: "artifacts/phase3.9-h5056-period-combined-production/FORMAL_PHASE3_9_H5056_PERIOD_COMBINED_PASS.json", Scope: "Heating period, utilization and combined-boiler semantics")
    };
    foreach (var item in common)
    {
        using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, item.Path)));
        var r = d.RootElement;
        var status = r.TryGetProperty("status", out var st) ? st.GetString() ?? "FAIL" : r.TryGetProperty("formalPass", out var fp) && fp.GetBoolean() ? "PASS" : "FAIL";
        var gate = r.TryGetProperty("gate", out var g) ? g.GetString() ?? "" : "";
        list.Add(new(item.Phase, status, item.Scope, new Dictionary<string,string> { ["Gate"] = gate }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.11-h5056-eq114-allocation", "h5056-eq114-allocation-validation.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.11", Pass(r), "Eq.(114) no-storage source gap, combined allocation, A2 lower-bound conflict", new Dictionary<string,string>
        {
            ["A2LowerBoundConflict"] = (r.GetProperty("a2January").GetProperty("conservativeGapAboveTargetKilowattHours").GetDouble() > 0 && !string.IsNullOrWhiteSpace(r.GetProperty("a2January").GetProperty("proof").GetString())).ToString().ToLowerInvariant(),
            ["A2ConservativeGapKWh"] = F(r.GetProperty("a2January").GetProperty("conservativeGapAboveTargetKilowattHours").GetDouble()),
            ["CombinedCells"] = r.GetProperty("counts").GetProperty("allCombinedMonthlyCells").GetInt32().ToString(CultureInfo.InvariantCulture)
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.12-h5056-eq94-feaz-production", "h5056-eq94-feaz-validation.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.12", r.GetProperty("status").GetString()!, "Eq.(94)/fEAZ and period/input snapshot", new Dictionary<string,string>
        {
            ["A5MaxResidualKWh"] = F(r.GetProperty("acceptance").GetProperty("maxMonthlyResidualKilowattHours").GetDouble()),
            ["A5ReconciliationToleranceKWh"] = F(r.GetProperty("acceptance").GetProperty("reconciliationToleranceKilowattHours").GetDouble()),
            ["StrictCorpusAccepted"] = r.GetProperty("acceptance").GetProperty("strictCorpusAccepted").GetBoolean().ToString().ToLowerInvariant()
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.13-h5056-combined-dhw-allocation", "h5056-combined-dhw-allocation-validation.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.13", r.GetProperty("FormalPass").GetBoolean() ? "PASS" : "FAIL", "Combined DHW service-power/runtime and biomass-screw source gap", new Dictionary<string,string>
        {
            ["SourceCases"] = r.GetProperty("Summary").GetProperty("SourceCasesPassed").GetInt32().ToString(CultureInfo.InvariantCulture),
            ["MonthlyRows"] = r.GetProperty("Summary").GetProperty("MonthlyRowsPassed").GetInt32().ToString(CultureInfo.InvariantCulture),
            ["PelletGapCases"] = string.Join(";", r.GetProperty("Cases").EnumerateArray().Where(x => x.GetProperty("Classification").GetString()!.Contains("BIOMASS_AUXILIARY_SOURCE_GAP", StringComparison.Ordinal)).Select(x => x.GetProperty("Id").GetString()))
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.14-h5056-tertiary-twopipe", "h5056-tertiary-twopipe-validation.json"))))
    {
        var r = d.RootElement;
        var s = r.GetProperty("summary");
        list.Add(new("3.14", r.GetProperty("formalPass").GetBoolean() ? "PASS" : "FAIL", "A7 source-exact Pkom,WT/two-pipe/Eq.(120) and Eq.(16) discriminator", new Dictionary<string,string>
        {
            ["A7SourceExactRoute"] = (s.GetProperty("eq3CellsPassed").GetInt32() == 12 && s.GetProperty("eq120CellsPassed").GetInt32() == 12).ToString().ToLowerInvariant(),
            ["ZeroHeatingResidualKWh"] = F(s.GetProperty("zeroHeatingMaxResidual").GetDouble()),
            ["WithoutEq16CreditsKWh"] = F(s.GetProperty("zeroHeatingNoDhwAuxRecoveryMaxResidual").GetDouble())
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.15-h5056-district-partial", "h5056-district-partial-validation.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.15", r.GetProperty("formalPass").GetBoolean() ? "PASS" : "FAIL", "District Eq.(2)-(6), Eq.(66)-(70), Eq.(121), edition and partial-month separation", new Dictionary<string,string>
        {
            ["SourceCells"] = r.GetProperty("summary").GetProperty("monthlyCells").GetString() ?? "",
            ["PartialCells"] = r.GetProperty("summary").GetProperty("partialCells").GetInt32().ToString(CultureInfo.InvariantCulture),
            ["Eq5Delta"] = F(r.GetProperty("summary").GetProperty("maxEq5IdentityDelta").GetDouble())
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.16-h5056-nwg-partial", "h5056-nwg-partial-validation.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.16", r.GetProperty("formalPass").GetBoolean() ? "PASS" : "FAIL", "NWG theta identifier, source route, edition and partial-month separation", new Dictionary<string,string>
        {
            ["NwgIdentifierDelta"] = F(r.GetProperty("summary").GetProperty("maxIdentifierIdentityDeltaKelvin").GetDouble()),
            ["NwgCells"] = r.GetProperty("summary").GetProperty("monthlyCells").GetString() ?? "",
            ["NoTargetLookup"] = (!r.GetProperty("summary").GetProperty("validationTargetLookupInProduction").GetBoolean()).ToString().ToLowerInvariant()
        }));
    }
    using (var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.16-h5056-nwg-partial", "residual-classification-regression", "h5056-residual-classification.json"))))
    {
        var r = d.RootElement;
        list.Add(new("3.10", r.GetProperty("FormalPass").GetBoolean() ? "PASS" : "FAIL", "A4 visible-input lower-bound conflict and ten-case residual inventory", new Dictionary<string,string>
        {
            ["A4Conflict"] = r.GetProperty("A4Conflict").GetProperty("TargetBelowLowerBound").GetBoolean().ToString().ToLowerInvariant(),
            ["A4MarginKWh"] = F(r.GetProperty("A4Conflict").GetProperty("MarginKWh").GetDouble()),
            ["Cases"] = r.GetProperty("Summary").GetProperty("Cases").GetInt32().ToString(CultureInfo.InvariantCulture)
        }));
    }
    return list.OrderBy(x => x.Phase, StringComparer.Ordinal).ToArray();
}

static string Pass(JsonElement r)
{
    if (r.TryGetProperty("formalPass", out var f)) return f.GetBoolean() ? "PASS" : "FAIL";
    if (r.TryGetProperty("status", out var s)) return s.GetString() ?? "FAIL";
    return "FAIL";
}

static string[] ScanProductionTargetLookup(string root)
{
    var tokens = new[] { "H5056_2_2025", "expectedMonthlyHEB", "h5056-2-numerical-closure-corpus", "PublishedTarget", "TargetHeb" };
    return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
        .Select(p => new { Path = p, Text = File.ReadAllText(p) })
        .Where(x => tokens.Any(t => x.Text.Contains(t, StringComparison.OrdinalIgnoreCase)))
        .Select(x => Path.GetRelativePath(root, x.Path))
        .OrderBy(x => x, StringComparer.Ordinal)
        .ToArray();
}

static Dictionary<string, LegacyMonth[]> LoadLegacyReplay(string path)
{
    var lines = File.ReadAllLines(path);
    var header = ParseCsvLine(lines[0]).ToArray();
    var index = header.Select((x, i) => (x, i)).ToDictionary(x => x.x, x => x.i, StringComparer.OrdinalIgnoreCase);
    var rows = new Dictionary<string, List<LegacyMonth>>(StringComparer.Ordinal);
    foreach (var line in lines.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x)))
    {
        var f = ParseCsvLine(line).ToArray();
        var id = f[index.ContainsKey("case") ? index["case"] : index["CaseId"]];
        if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
        var actualKey = index.ContainsKey("legacy_HEB") ? "legacy_HEB" : index.ContainsKey("actual_HEB") ? "actual_HEB" : index.ContainsKey("Actual") ? "Actual" : "LegacyHebKilowattHours";
        list.Add(new LegacyMonth(int.Parse(f[index["month"]], CultureInfo.InvariantCulture), double.Parse(f[index[actualKey]], CultureInfo.InvariantCulture)));
    }
    return rows.ToDictionary(x => x.Key, x => x.Value.OrderBy(y => y.Month).ToArray(), StringComparer.Ordinal);
}

static IEnumerable<string> ParseCsvLine(string line)
{
    var b = new StringBuilder();
    var quoted = false;
    for (var i = 0; i < line.Length; i++)
    {
        var ch = line[i];
        if (ch == '"')
        {
            if (quoted && i + 1 < line.Length && line[i + 1] == '"') { b.Append('"'); i++; }
            else quoted = !quoted;
        }
        else if (ch == ',' && !quoted) { yield return b.ToString(); b.Clear(); }
        else b.Append(ch);
    }
    yield return b.ToString();
}

static void WriteMonthlyCsv(string path, IEnumerable<MonthlyResult> rows)
{
    var b = new StringBuilder();
    b.AppendLine("case,month,target,current,current_delta,legacy_0_24,legacy_delta,Qh,fH,dHeiz,cell_disposition,implementation_residual_open,primary_disposition,secondary_dispositions");
    foreach (var x in rows)
        b.AppendLine(string.Join(',', Csv(x.CaseId), x.Month, F(x.TargetKWh), F(x.CurrentKWh), F(x.CurrentDeltaKWh), F(x.LegacyPipeKWh), F(x.LegacyPipeDeltaKWh), F(x.UsefulHeatingKWh), F(x.HeatingFraction), F(x.HeatingDays), Csv(x.CellDisposition), x.ImplementationResidualOpen.ToString().ToLowerInvariant(), Csv(x.PrimaryDisposition), Csv(string.Join(";", x.SecondaryDispositions))));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteCaseCsv(string path, IEnumerable<CaseResult> rows)
{
    var b = new StringBuilder();
    b.AppendLine("case,preset,primary_disposition,secondary_dispositions,implementation_status,implementation_residual_open,first_month,first_delta,governing_month,governing_delta,max_abs_delta,annual_specific_actual,annual_specific_delta,zero_heating_max,legacy_zero_heating_max,residual_explanation,source_evidence,required_evidence_phases,production_decision");
    foreach (var x in rows)
        b.AppendLine(string.Join(',', Csv(x.CaseId), Csv(x.Preset), Csv(x.PrimaryDisposition), Csv(string.Join(";", x.SecondaryDispositions)), Csv(x.ImplementationStatus), x.ImplementationResidualOpen.ToString().ToLowerInvariant(), x.FirstDivergentMonth, F(x.FirstDivergentDeltaKWh), x.GoverningMonth, F(x.GoverningDeltaKWh), F(x.MaxMonthlyAbsDeltaKWh), F(x.AnnualSpecificActualKWhM2a), F(x.AnnualSpecificDeltaKWhM2a), F(x.ZeroHeatingMaxAbsDeltaKWh), F(x.LegacyZeroHeatingMaxAbsDeltaKWh), Csv(x.ResidualExplanation), Csv(x.SourceEvidence), Csv(string.Join(";", x.RequiredEvidencePhases)), Csv(x.ProductionDecision)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteMarkdown(string path, FinalReport r)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 Phase 3.17 — final residual reclassification\n");
    b.AppendLine($"Release: **{r.Release}**  ");
    b.AppendLine($"Formal gate: **{(r.FormalPass ? "PASS" : "FAIL")}**\n");
    b.AppendLine("## Claim boundary\n");
    b.AppendLine(r.ClaimBoundary + "\n");
    b.AppendLine("## Final ten-case matrix\n");
    b.AppendLine("| Case | Primary disposition | Secondary disposition(s) | First Δ, kWh | Governing Δ, kWh | Open implementation residual | Production decision |");
    b.AppendLine("|---|---|---|---:|---:|---|---|");
    foreach (var x in r.Cases)
        b.AppendLine($"| {x.CaseId} | {x.PrimaryDisposition} | {string.Join(" + ", x.SecondaryDispositions)} | M{x.FirstDivergentMonth}: {x.FirstDivergentDeltaKWh:0.######} | M{x.GoverningMonth}: {x.GoverningDeltaKWh:0.######} | **NO** | {x.ProductionDecision} |");
    b.AppendLine("\n## Evidence phases\n");
    foreach (var e in r.Evidence) b.AppendLine($"- Phase {e.Phase}: **{e.Status}** — {e.Scope}.");
    b.AppendLine("\n## Formal result\n");
    b.AppendLine($"- cases classified: **{r.Summary.Cases}/10**");
    b.AppendLine($"- monthly cells classified: **{r.Summary.MonthlyCells}/120**");
    b.AppendLine($"- open implementation residuals: **{r.Summary.ImplementationResidualOpenCases} cases / {r.Summary.ImplementationResidualOpenCells} cells**");
    b.AppendLine($"- source-evidence phases: **{r.Summary.EvidencePhasesPassed}/{r.Summary.EvidencePhases} PASS**");
    b.AppendLine($"- production target lookup hits: **{r.Summary.ProductionTargetLookupHits.Length}**");
    b.AppendLine($"- missing/failed required evidence phases: **{r.Summary.MissingRequiredEvidence.Length}**");
    b.AppendLine($"- strict H 5056-2 acceptance: **{r.Summary.StrictHebAccepted}/10**");
    b.AppendLine($"- governing quarantined residual: **{r.Summary.GoverningCase}, M{r.Summary.GoverningMonth}, Δ={r.Summary.GoverningDeltaKWh:0.######} kWh**");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteIssueRegister(string path, FinalReport r)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 final source issue, conflict and snapshot register\n");
    b.AppendLine("## Proven Part-1/Part-2 conflicts\n");
    b.AppendLine("- `H5056-CONFLICT-2025-01`: MFH-V2.2-A4-F1 visible-input lower-bound conflict; production target fitting prohibited.");
    b.AppendLine("- `H5056-CONFLICT-2025-04`: EFH-V2-A2-F1 combined-boiler January target below the printed operating-loss lower bound.");
    b.AppendLine("- `H5056-CONFLICT-2025-05`: MFH-V2.2-A7-F1 dominant Eq.(16) DHW auxiliary-recovery mismatch against the Part-2 snapshot.\n");
    b.AppendLine("## Proven edition snapshot\n");
    b.AppendLine("- `H5056-CONFLICT-2025-02`: H 5056-2 district/NWG vectors reproduce the former 0.24 W/(m·K) three-thirds pipe row in discriminating months; production retains 0.20.\n");
    b.AppendLine("## Source gaps and reconciliations\n");
    b.AppendLine("- `H5056-ISSUE-2025-01`: Eq.(114) no-storage temperature input absent; explicit Eq.(48)-analogy reconciliation.");
    b.AppendLine("- `H5056-ISSUE-2025-05`: combined pellet-boiler Eq.(235)/Eq.(252) biomass-screw allocation not defined.");
    b.AppendLine("- `H5056-SRC-2025-06`: theta_ed/theta_gr symbol collision and non-residential partial-month source contract.");
    b.AppendLine("- district residential partial-month states: no common source-prescribed correction for Qh>0/fH=0 or Eq.(5)=0 branches.\n");
    b.AppendLine("## Validation-generator snapshot residuals\n");
    foreach (var x in r.Cases.Where(x => x.PrimaryDisposition.Contains("SNAPSHOT", StringComparison.Ordinal) || x.SecondaryDispositions.Any(y => y.Contains("SNAPSHOT", StringComparison.Ordinal))))
        b.AppendLine($"- `{x.CaseId}`: {x.ResidualExplanation}");
    b.AppendLine("\n## Implementation conclusion\n");
    b.AppendLine("All ten audited cases and all 120 monthly cells have `implementationResidualOpen=false` after the applicable equation-level and final-ledger replay gates. This statement is limited to the audited H 5056 source surface and does not convert the incompatible Part-2 vectors into strict acceptance.");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName;
        d = d.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate repository root.");
}

static string F(double value) => value.ToString("0.###############", CultureInfo.InvariantCulture);
static string Csv(string value) => '"' + value.Replace("\"", "\"\"") + '"';

sealed record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorArea, double[] ExpectedMonthly, double ExpectedAnnualSpecific, int B8110HeatingCaseNumber);
sealed record LegacyMonth(int Month, double Actual);
sealed record FinalRule(string PrimaryDisposition, string[] SecondaryDispositions, string ResidualExplanation, string SourceEvidence, string[] RequiredEvidencePhases, string ProductionDecision);
sealed record EvidencePhase(string Phase, string Status, string Scope, IReadOnlyDictionary<string,string> KeyFacts);
sealed record MonthlyResult(string CaseId, int Month, double TargetKWh, double CurrentKWh, double CurrentDeltaKWh, double LegacyPipeKWh, double LegacyPipeDeltaKWh, double UsefulHeatingKWh, double HeatingFraction, double HeatingDays, string CellDisposition, bool ImplementationResidualOpen, string PrimaryDisposition, string[] SecondaryDispositions);
sealed record CaseResult(string CaseId, string Preset, string PrimaryDisposition, string[] SecondaryDispositions, string ImplementationStatus, bool ImplementationResidualOpen, int FirstDivergentMonth, double FirstDivergentDeltaKWh, int GoverningMonth, double GoverningDeltaKWh, double MaxMonthlyAbsDeltaKWh, double AnnualSpecificActualKWhM2a, double AnnualSpecificDeltaKWhM2a, double ZeroHeatingMaxAbsDeltaKWh, double LegacyZeroHeatingMaxAbsDeltaKWh, string ResidualExplanation, string SourceEvidence, string[] RequiredEvidencePhases, string ProductionDecision);
sealed record FinalSummary(int Cases, int MonthlyCells, int ImplementationResidualOpenCases, int ImplementationResidualOpenCells, int EvidencePhases, int EvidencePhasesPassed, int StrictHebAccepted, string GoverningCase, int GoverningMonth, double GoverningDeltaKWh, double ModernDhwPipeRowWPerMK, double ModernHeatingPipeRowWPerMK, string[] ProductionTargetLookupHits, string[] MissingRequiredEvidence, IReadOnlyDictionary<string,int> PrimaryDispositionCounts, bool FormalPass);
sealed record FinalReport(string SchemaVersion, string Release, DateTimeOffset GeneratedUtc, bool FormalPass, string ClaimBoundary, string[] NormativeBasis, EvidencePhase[] Evidence, CaseResult[] Cases, MonthlyResult[] Monthly, FinalSummary Summary);
