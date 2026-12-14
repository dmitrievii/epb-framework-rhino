using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.46-phase3.10-residual-classification-production";
const double displayTolerance = 0.011;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.10-h5056-residual-classification");
Directory.CreateDirectory(outDir);

var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
var reconDir = Path.Combine(root, "validation", "H5056_2_2025", "reconciliation");
var baselinePath = Path.Combine(reconDir, "phase3.9-alpha45-production-monthly.csv");
var legacyPath = Path.Combine(reconDir, "legacy-pre2025-pipe-row-replay.csv");
var baselineValidationPath = Path.Combine(reconDir, "phase3.9-alpha45-production-validation.json");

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

var baseline = LoadPhase39Baseline(baselinePath);
var legacy = LoadScratchReplay(legacyPath);
using var phase39Doc = JsonDocument.Parse(File.ReadAllText(baselineValidationPath));
var a4ProofElement = phase39Doc.RootElement.GetProperty("A4Conflict");
var a4Proof = new ConflictProof(
    "H5056-CONFLICT-2025-01",
    a4ProofElement.GetProperty("CaseId").GetString()!,
    a4ProofElement.GetProperty("Month").GetInt32(),
    a4ProofElement.GetProperty("PublishedTargetKWh").GetDouble(),
    a4ProofElement.GetProperty("VisibleLowerBoundKWh").GetDouble(),
    a4ProofElement.GetProperty("IncompatibilityMarginKWh").GetDouble(),
    a4ProofElement.GetProperty("TargetBelowVisibleLowerBound").GetBoolean(),
    "H 5056-2 Table 15 visible topology versus Table 35 January target; lower bound omits all positive conditioned/generator/auxiliary losses.");

var rules = Rules();
var caseResults = new List<CaseClassification>();
var monthlyRows = new List<MonthlyClassification>();
var periodStateCells = 0;
var periodStatePass = 0;
var twoPipeCells = 0;
var twoPipePass = 0;

foreach (var c in closureCases)
{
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
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.10 residual classification {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException($"{c.Id}: no H5056 result: {string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message))}");
    var building = calc.MonthlyDemand?.Zones.SingleOrDefault() ?? throw new InvalidOperationException($"{c.Id}: no monthly-demand result.");
    var period = result.HeatingPeriod ?? throw new InvalidOperationException($"{c.Id}: no heating-period diagnostics.");
    var current = result.HeatingEnergyDemandKilowattHours.ToArray();
    var baseRows = baseline[c.Id];
    var legacyRows = legacy[c.Id];
    var rule = rules[c.Id];

    for (var m = 0; m < 12; m++)
    {
        var expectedDays = building.HeatingDemand[m] > 1e-12 ? Phase310Constants.CalendarDays[m] : 0.0;
        periodStateCells++;
        if (Math.Abs((period.Months[m].HeatingDays ?? double.NaN) - expectedDays) <= 1e-9) periodStatePass++;
        if (result.DhwLosses?.TwoPipe is { } tp)
        {
            twoPipeCells++;
            var lhs = tp.WeightedConditionedSharedLosses[m] + tp.WeightedUnconditionedSharedLosses[m]
                      + result.DhwLosses.BranchTemperatureChangeLosses[m];
            if (Math.Abs(lhs - result.DhwLosses.DistributionLosses[m]) <= 1e-8) twoPipePass++;
        }
        monthlyRows.Add(new MonthlyClassification(
            c.Id, m + 1, c.ExpectedMonthly[m], current[m], current[m] - c.ExpectedMonthly[m],
            baseRows[m].Actual, baseRows[m].Actual - c.ExpectedMonthly[m],
            legacyRows[m].Actual, legacyRows[m].Actual - c.ExpectedMonthly[m],
            building.HeatingDemand[m], period.Months[m].HeatingFraction ?? double.NaN,
            period.Months[m].HeatingDays ?? double.NaN,
            baseRows[m].HeatingDays,
            result.DhwLosses?.TwoPipe?.RuntimeFractions[m],
            rule.Classifications));
    }

    var caseMonths = monthlyRows.Where(x => x.CaseId == c.Id).ToArray();
    var first = caseMonths.FirstOrDefault(x => Math.Abs(x.CurrentDeltaKWh) > displayTolerance);
    var governing = caseMonths.OrderByDescending(x => Math.Abs(x.CurrentDeltaKWh)).First();
    var baselineMax = caseMonths.Max(x => Math.Abs(x.Phase39DeltaKWh));
    var currentMax = Math.Abs(governing.CurrentDeltaKWh);
    var legacyMax = caseMonths.Max(x => Math.Abs(x.LegacyPipeDeltaKWh));
    var zeroHeating = caseMonths.Where(x => Math.Abs(x.UsefulHeatingKWh) <= 1e-9).ToArray();
    var modernZeroHeatMax = zeroHeating.Length == 0 ? 0.0 : zeroHeating.Max(x => Math.Abs(x.CurrentDeltaKWh));
    var legacyZeroHeatMax = zeroHeating.Length == 0 ? 0.0 : zeroHeating.Max(x => Math.Abs(x.LegacyPipeDeltaKWh));
    var changedPeriodCells = caseMonths.Count(x => Math.Abs(x.HeatingDays - x.Phase39HeatingDays) > 1e-9);
    var editionDiscriminatorPass = rule.ExpectEditionConflict
        ? modernZeroHeatMax > 20.0 && legacyZeroHeatMax < 10.0
        : false;
    var firstMonth = first?.Month ?? 0;
    var firstDelta = first?.CurrentDeltaKWh ?? 0.0;
    caseResults.Add(new CaseClassification(
        c.Id,
        c.Preset,
        rule.Classifications,
        firstMonth,
        firstDelta,
        governing.Month,
        governing.CurrentDeltaKWh,
        baselineMax,
        currentMax,
        baselineMax - currentMax,
        legacyMax,
        modernZeroHeatMax,
        legacyZeroHeatMax,
        editionDiscriminatorPass,
        changedPeriodCells,
        result.DhwLosses?.TwoPipe is not null,
        rule.FixedImplementation,
        rule.ProvenConflict,
        rule.RemainingOpen,
        rule.FirstOpenVariable,
        rule.Discriminator,
        rule.SourceBasis));
}

var modernDhwRow = H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 50.0);
var modernHeatingRow = H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.ThreeThirds, 50.0);
var targetLiteralInProduction = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
    .Any(p => File.ReadAllText(p).Contains("22738.43", StringComparison.Ordinal));
var editionConflictCases = caseResults.Where(x => x.EditionDiscriminatorPass).Select(x => x.CaseId).ToArray();
var a7 = caseResults.Single(x => x.CaseId == "MFH-V2.2-A7-F1");
var v23a1 = caseResults.Single(x => x.CaseId == "MFH-V2.3-A1-F1");
var v23a8 = caseResults.Single(x => x.CaseId == "MFH-V2.3-A8-F1");
var formalPass = caseResults.Count == 10
                 && monthlyRows.Count == 120
                 && periodStatePass == periodStateCells
                 && twoPipeCells == 12 && twoPipePass == 12
                 && Math.Abs(modernDhwRow - 0.20) <= 1e-12
                 && Math.Abs(modernHeatingRow - 0.20) <= 1e-12
                 && !targetLiteralInProduction
                 && a4Proof.TargetBelowLowerBound
                 && editionConflictCases.OrderBy(x => x).SequenceEqual(new[] { "EFH-V2-A3-F1", "MFH-V2.1-A2-F1", "NWG-V2-A1-F1" }.OrderBy(x => x))
                 && a7.CurrentMaxAbsDeltaKWh < a7.Phase39MaxAbsDeltaKWh
                 && v23a1.CurrentMaxAbsDeltaKWh < v23a1.Phase39MaxAbsDeltaKWh
                 && v23a8.CurrentMaxAbsDeltaKWh < v23a8.Phase39MaxAbsDeltaKWh;

var governingOverall = caseResults.OrderByDescending(x => x.CurrentMaxAbsDeltaKWh).First();
var report = new Report(
    "AT2025-H5056-Phase3.10-ResidualClassification-v1",
    release,
    DateTimeOffset.UtcNow,
    formalPass,
    "ÖNORM H 5056-1:2025-10 §8.1 Eq.(59), Eq.(17)-(21), Eq.(66)-(70), Eq.(94), Eq.(109), Eq.(114)-(118), Tables 10 and 27; ÖNORM H 5056-2:2025-10 ten reference-climate equipment/HEB vectors and §5.2.17 Eq.(1)-(3).",
    "The report separates demonstrated Part-1/Part-2 or edition-snapshot incompatibilities from repaired and still-open implementation residuals. Published HEB targets are never used by production formulas. A4 remains a locked conflict case and is not target-fitted.",
    new[]
    {
        H5056HeatingPeriodCalculator.H5050MonthStateInterpretationId,
        H5056DhwLossCalculator.TwoPipeRuntimeProfileId,
        H5056DhwLossCalculator.TwoPipePowerInterpretationId,
        "AT2025-H5056-VALIDATION-LEGACY-PRE2025-PIPE-ROW-ISOLATED-v1"
    },
    a4Proof,
    caseResults.ToArray(),
    new Summary(
        caseResults.Count,
        monthlyRows.Count,
        periodStatePass,
        periodStateCells,
        twoPipePass,
        twoPipeCells,
        editionConflictCases,
        caseResults.Count(x => x.ProvenConflict is not null),
        caseResults.Count(x => x.FixedImplementation is not null),
        caseResults.Count(x => x.RemainingOpen is not null),
        modernDhwRow,
        modernHeatingRow,
        targetLiteralInProduction,
        governingOverall.CaseId,
        governingOverall.CurrentMaxAbsDeltaKWh,
        caseResults.Count(x => x.CurrentMaxAbsDeltaKWh <= displayTolerance),
        formalPass));

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
File.WriteAllText(Path.Combine(outDir, "h5056-residual-classification.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteMonthlyCsv(Path.Combine(outDir, "h5056-residual-classification-monthly.csv"), monthlyRows);
WriteCaseCsv(Path.Combine(outDir, "h5056-residual-classification-cases.csv"), caseResults);
WriteMarkdown(Path.Combine(outDir, "H5056_RESIDUAL_CLASSIFICATION.md"), report);
WriteIssueRegister(Path.Combine(outDir, "H5056_PART1_PART2_CONFLICT_AND_IMPLEMENTATION_REGISTER.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_10_H5056_RESIDUAL_CLASSIFICATION_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "AT2025-H5056-Phase3.10-Formal-v1",
    release,
    generatedUtc = DateTimeOffset.UtcNow,
    status = formalPass ? "PASS" : "FAIL",
    gate = "H5056_CONFLICT_VS_IMPLEMENTATION_RESIDUAL_CLASSIFICATION",
    cases = $"{caseResults.Count}/10",
    monthlyCells = $"{monthlyRows.Count}/120",
    h5050MonthStateCells = $"{periodStatePass}/{periodStateCells}",
    twoPipeEq1To3Cells = $"{twoPipePass}/{twoPipeCells}",
    provenEditionSnapshotCases = editionConflictCases,
    a4Conflict = a4Proof,
    currentProductionThreeThirdsPipeRowWPerMK = modernDhwRow,
    targetLiteralInProductionSource = targetLiteralInProduction,
    fullHebAccepted = $"{report.Summary.FullHebAccepted}/10",
    governingResidual = new { report.Summary.GoverningCase, report.Summary.GoverningMaxMonthlyAbsDeltaKWh },
    claimBoundary = report.ClaimBoundary
}, jsonOptions), new UTF8Encoding(false));

Console.WriteLine($"H5056 residual classifier: {caseResults.Count}/10 cases, {monthlyRows.Count}/120 months");
Console.WriteLine($"H5050 month-state/dHeiz replay: {periodStatePass}/{periodStateCells}");
Console.WriteLine($"H5056-2 two-pipe Eq.(1)-(3): {twoPipePass}/{twoPipeCells}");
Console.WriteLine($"Edition-snapshot discriminators: {string.Join(", ", editionConflictCases)}");
Console.WriteLine($"A4 target below visible lower bound by {a4Proof.MarginKWh:0.######} kWh");
Console.WriteLine($"Full HEB acceptance remains {report.Summary.FullHebAccepted}/10; governing residual {report.Summary.GoverningMaxMonthlyAbsDeltaKWh:0.######} kWh ({report.Summary.GoverningCase})");
Console.WriteLine(formalPass ? "FORMAL PHASE3.10 H5056 RESIDUAL CLASSIFICATION PASS" : "FORMAL PHASE3.10 H5056 RESIDUAL CLASSIFICATION FAIL");
Environment.ExitCode = formalPass ? 0 : 1;

static Dictionary<string, Rule> Rules() => new(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = new(
        Classifications: new[] { "SOURCE_AMBIGUITY", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: false,
        FixedImplementation: null,
        ProvenConflict: null,
        RemainingOpen: "The no-storage combined-boiler Eq.(114) temperature basis remains a reconciled Eq.(48) analogy; the first residual is not affected by the modern/pre-2025 pipe-row discriminator.",
        FirstOpenVariable: "theta_TW,m / theta_kom,K,m and downstream combined-boiler DHW/heating loss allocation",
        Discriminator: "January is first; May-August isolate a DHW-only residual with Qh=0.",
        SourceBasis: "H 5056-1 Eq.(114) references theta_TW,WS,m although H 5056-2 Table 2 specifies no DHW storage."),
    ["EFH-V2-A3-F1"] = new(
        Classifications: new[] { "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: true,
        FixedImplementation: null,
        ProvenConflict: "The zero-heating months discriminate the printed 2025 0.20 W/(m K) row from a validation-only replay of the pre-2025 0.24 row.",
        RemainingOpen: "A smaller heat-exchanger/partial-month residual remains after the edition component is isolated.",
        FirstOpenVariable: "heat-exchanger and partial-month temperature semantics after the pipe-edition component",
        Discriminator: "May-September remove heating-generation ambiguity and expose the pipe-row edition directly.",
        SourceBasis: "H 5056-1 Tables 10/27 explicitly distinguish 0.20 (from 2025) and 0.24 (before 2025)."),
    ["MFH-V1-A1-F1"] = new(
        Classifications: new[] { "IMPLEMENTATION_FIXED", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: false,
        FixedImplementation: "H5050 month-state now controls dHeiz independently of fH; the maximum residual is reduced relative to alpha.45.",
        ProvenConflict: null,
        RemainingOpen: "A common DHW-only summer residual is shared with MFH-V2.3-A1-F1, while May changes sign; this isolates the remaining error below the already closed heating-period wrapper.",
        FirstOpenVariable: "combined pellet-boiler DHW-only generator/auxiliary split and shoulder-month allocation",
        Discriminator: "June-August have Qh=0 and therefore isolate QTW,WB / QTW,WB,HE from heating losses.",
        SourceBasis: "H 5056-1 Eq.(109),(114)-(118), Eq.(223)-(255); no intermediate H 5056-2 generator vector is published."),
    ["MFH-V1-A5-F1"] = new(
        Classifications: new[] { "IMPLEMENTATION_FIXED", "PART1_PART2_RECONCILIATION", "PERIOD_SNAPSHOT_RESIDUAL" },
        ExpectEditionConflict: false,
        FixedImplementation: "Eq.(94) now uses Qh*=Qh/fH for partial heating months and is treated as the dedicated room-heater regulation/adaptability loss route; Eq.(64)/(65) is not added a second time.",
        ProvenConflict: null,
        RemainingOpen: "A 0.507 kWh May residual remains below the Phase3.12 reconciliation tolerance but above the strict 0.011 kWh corpus tolerance; no target fitting is applied.",
        FirstOpenVariable: "May heating-period/input snapshot precision after the Eq.(94) route is closed",
        Discriminator: "September closes from +4095.166 kWh to +0.009 kWh; the sole partial month May closes to -0.507 kWh while June-August remain unchanged.",
        SourceBasis: "H 5056-1 Eq.(94), Table 37, fA,R=1.25 and the Qh* symbol definition; H 5056-2 Table 16 executable target semantics."),
    ["MFH-V2.1-A2-F1"] = new(
        Classifications: new[] { "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: true,
        FixedImplementation: null,
        ProvenConflict: "The pre-2025 0.24 replay reduces the zero-heating-month residual from about 200 kWh to about 6 kWh without changing production.",
        RemainingOpen: "A smaller district-heating heat-exchanger/partial-month residual remains after the edition component is isolated.",
        FirstOpenVariable: "district-heating heat-exchanger and partial-month state after the pipe-edition component",
        Discriminator: "May-September are the edition discriminator; January remains the first chronological residual.",
        SourceBasis: "H 5056-1 Tables 10/27 modern versus pre-2025 rows; H 5056-2 target snapshot."),
    ["MFH-V2.2-A4-F1"] = new(
        Classifications: new[] { "PROVEN_PART1_PART2_VISIBLE_INPUT_CONFLICT", "LOCKED_NO_TARGET_FIT" },
        ExpectEditionConflict: false,
        FixedImplementation: null,
        ProvenConflict: "The published January target is below a conservative lower bound built only from visible mandatory inputs.",
        RemainingOpen: null,
        FirstOpenVariable: "none: case is quarantined as a source conflict; production topology and formulas remain unchanged",
        Discriminator: "January lower-bound proof.",
        SourceBasis: "H 5056-2 Table 15 topology and Table 35 January target."),
    ["MFH-V2.2-A7-F1"] = new(
        Classifications: new[] { "IMPLEMENTATION_FIXED", "PART1_PART2_SNAPSHOT_RESIDUAL" },
        ExpectEditionConflict: false,
        FixedImplementation: "H 5056-2 §5.2.17 Eq.(1)-(3) applies shared temperature=max(thetaTW,thetaH) and runtime-weighted shared distribution/riser losses; H 5056-1 §8.5.7 resolves Pkom,WT=PTW,WT; Eq.(120) adds the Eq.(121) secondary and Eq.(122) tertiary losses.",
        ProvenConflict: null,
        RemainingOpen: "The remaining Table-36 residual is downstream of the source-exact Pkom,WT and Eq.(120) routes. In zero-heating months its dominant discriminator is the H 5056-1 Eq.(16) half-credit for QTW,WV,HE and QTW,WT,HE, with an additional edition/snapshot remainder.",
        FirstOpenVariable: "Part-1/Part-2 auxiliary-recovery and validation-generator snapshot semantics; Pkom,WT is no longer open",
        Discriminator: "The complete twelve-month source-exact Pkom,WT/Eq.(120) route is compared against immutable alpha.49, while production retains the printed Eq.(16) recovery credits.",
        SourceBasis: "H 5056-1 §8.5.7 prose Pkom=PTW,WT and Eq.(120)-(122); H 5056-2 §5.2.17 Eq.(1)-(3), Table 18 and Table 36."),
    ["MFH-V2.3-A1-F1"] = new(
        Classifications: new[] { "IMPLEMENTATION_FIXED", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: false,
        FixedImplementation: "Correct H5050 month-state/dHeiz semantics removes the former October governing error.",
        ProvenConflict: null,
        RemainingOpen: "The remaining summer residual is identical to MFH-V1-A1-F1, isolating a shared pellet DHW/generator/auxiliary branch.",
        FirstOpenVariable: "combined pellet-boiler DHW-only generator/auxiliary split",
        Discriminator: "June-August Qh=0; March is the current governing residual.",
        SourceBasis: "H 5056-1 combined boiler and Section-13 routes; H 5056-2 publishes only final HEB."),
    ["MFH-V2.3-A8-F1"] = new(
        Classifications: new[] { "IMPLEMENTATION_FIXED", "IMPLEMENTATION_RESIDUAL_OPEN" },
        ExpectEditionConflict: false,
        FixedImplementation: "Correct H5050 month-state/dHeiz semantics removes most of the former October residual.",
        ProvenConflict: null,
        RemainingOpen: "Qh=0 summer months retain a nearly constant positive residual, isolating the combined DHW generator/auxiliary route from heating distribution.",
        FirstOpenVariable: "improved condensing-boiler DHW-only generation and auxiliary allocation",
        Discriminator: "June-August isolate the DHW-only route; March is the current governing residual.",
        SourceBasis: "H 5056-1 Eq.(100)-(118), Eq.(223)-(255); no intermediate target is published."),
    ["NWG-V2-A1-F1"] = new(
        Classifications: new[] { "PROVEN_PART1_PART2_EDITION_SNAPSHOT_CONFLICT", "SOURCE_AMBIGUITY" },
        ExpectEditionConflict: true,
        FixedImplementation: null,
        ProvenConflict: "The pre-2025 0.24 replay closes ordinary and zero-heating months to a few kWh, while April/October remain separate shoulder-month residuals.",
        RemainingOpen: "April and October remain an independent partial-month temperature residual after the pipe-edition component is isolated.",
        FirstOpenVariable: "Eq.(5) theta_ed/theta_gr symbol binding and resulting theta_H,m / QH,WV in partial months",
        Discriminator: "May-September prove the pipe-edition mismatch; April and October isolate the independent partial-month problem.",
        SourceBasis: "H 5056-1 Eq.(5)-(6) identifier collision is already machine-visible; Tables 10/27 distinguish modern/pre-2025 pipe rows.")
};

static Dictionary<string, BaselineMonth[]> LoadPhase39Baseline(string path)
{
    var lines = File.ReadAllLines(path);
    var header = ParseCsvLine(lines[0]).ToArray();
    var index = header.Select((x, i) => (x, i)).ToDictionary(x => x.x, x => x.i, StringComparer.OrdinalIgnoreCase);
    var rows = new Dictionary<string, List<BaselineMonth>>(StringComparer.Ordinal);
    foreach (var line in lines.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x)))
    {
        var f = ParseCsvLine(line).ToArray();
        var id = f[index["case"]];
        if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
        list.Add(new BaselineMonth(
            I(f[index["month"]]),
            D(f[index["actual_HEB"]]),
            D(f[index["dHeiz"]])));
    }
    return rows.ToDictionary(x => x.Key, x => x.Value.OrderBy(y => y.Month).ToArray(), StringComparer.Ordinal);
}

static Dictionary<string, LegacyMonth[]> LoadScratchReplay(string path)
{
    var lines = File.ReadAllLines(path);
    var header = ParseCsvLine(lines[0]).ToArray();
    var index = header.Select((x, i) => (x, i)).ToDictionary(x => x.x, x => x.i, StringComparer.OrdinalIgnoreCase);
    var rows = new Dictionary<string, List<LegacyMonth>>(StringComparer.Ordinal);
    foreach (var line in lines.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x)))
    {
        var f = ParseCsvLine(line).ToArray();
        var id = f[index["Case"]];
        if (!rows.TryGetValue(id, out var list)) rows[id] = list = new();
        list.Add(new LegacyMonth(I(f[index["Month"]]), D(f[index["Actual"]])));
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

static void WriteMonthlyCsv(string path, IEnumerable<MonthlyClassification> rows)
{
    var b = new StringBuilder();
    b.AppendLine("case,month,target,current,current_delta,phase3_9,phase3_9_delta,legacy_pre2025_pipe,legacy_delta,Qh,fH,dHeiz,phase3_9_dHeiz,two_pipe_runtime_fraction,classifications");
    foreach (var x in rows)
        b.AppendLine(string.Join(',', Csv(x.CaseId), x.Month, F(x.TargetKWh), F(x.CurrentKWh), F(x.CurrentDeltaKWh), F(x.Phase39KWh), F(x.Phase39DeltaKWh), F(x.LegacyPipeKWh), F(x.LegacyPipeDeltaKWh), F(x.UsefulHeatingKWh), F(x.HeatingFraction), F(x.HeatingDays), F(x.Phase39HeatingDays), x.TwoPipeRuntimeFraction.HasValue ? F(x.TwoPipeRuntimeFraction.Value) : "", Csv(string.Join(";", x.Classifications))));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteCaseCsv(string path, IEnumerable<CaseClassification> rows)
{
    var b = new StringBuilder();
    b.AppendLine("case,preset,classifications,first_month,first_delta,governing_month,governing_delta,phase3_9_max,current_max,improvement,legacy_max,modern_zero_heat_max,legacy_zero_heat_max,edition_discriminator,period_cells_changed,two_pipe,fixed_implementation,proven_conflict,remaining_open,first_open_variable");
    foreach (var x in rows)
        b.AppendLine(string.Join(',', Csv(x.CaseId), Csv(x.Preset), Csv(string.Join(";", x.Classifications)), x.FirstDivergentMonth, F(x.FirstDivergentDeltaKWh), x.GoverningMonth, F(x.GoverningDeltaKWh), F(x.Phase39MaxAbsDeltaKWh), F(x.CurrentMaxAbsDeltaKWh), F(x.ImplementationImprovementKWh), F(x.LegacyPipeMaxAbsDeltaKWh), F(x.ModernZeroHeatingMaxAbsDeltaKWh), F(x.LegacyZeroHeatingMaxAbsDeltaKWh), x.EditionDiscriminatorPass, x.PeriodCellsChangedFromPhase39, x.TwoPipeRouteActive, Csv(x.FixedImplementation ?? ""), Csv(x.ProvenConflict ?? ""), Csv(x.RemainingOpen ?? ""), Csv(x.FirstOpenVariable)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteMarkdown(string path, Report r)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 Phase 3.10 — conflict versus implementation residual classification\n");
    b.AppendLine($"Release: **{r.Release}**  ");
    b.AppendLine($"Formal gate: **{(r.FormalPass ? "PASS" : "FAIL")}**\n");
    b.AppendLine("## Classification boundary\n");
    b.AppendLine(r.ClaimBoundary + "\n");
    b.AppendLine("## Case matrix\n");
    b.AppendLine("| Case | Classification | First cell Δ, kWh | Governing Δ, kWh | alpha.45 max | Current max | Legacy 0.24 zero-heat max | First open variable |");
    b.AppendLine("|---|---|---:|---:|---:|---:|---:|---|");
    foreach (var x in r.Cases)
        b.AppendLine($"| {x.CaseId} | {string.Join(" + ", x.Classifications)} | M{x.FirstDivergentMonth}: {x.FirstDivergentDeltaKWh:0.######} | M{x.GoverningMonth}: {x.GoverningDeltaKWh:0.######} | {x.Phase39MaxAbsDeltaKWh:0.######} | {x.CurrentMaxAbsDeltaKWh:0.######} | {x.LegacyZeroHeatingMaxAbsDeltaKWh:0.######} | {x.FirstOpenVariable} |");
    b.AppendLine("\n## Sequential findings\n");
    foreach (var x in r.Cases)
    {
        b.AppendLine($"### {x.CaseId}\n");
        b.AppendLine($"- First divergent cell: month {x.FirstDivergentMonth}, Δ = {x.FirstDivergentDeltaKWh:0.######} kWh.");
        b.AppendLine($"- Governing residual: month {x.GoverningMonth}, Δ = {x.GoverningDeltaKWh:0.######} kWh.");
        if (!string.IsNullOrWhiteSpace(x.FixedImplementation)) b.AppendLine($"- Repaired implementation: {x.FixedImplementation}");
        if (!string.IsNullOrWhiteSpace(x.ProvenConflict)) b.AppendLine($"- Proven conflict: {x.ProvenConflict}");
        if (!string.IsNullOrWhiteSpace(x.RemainingOpen)) b.AppendLine($"- Remaining open: {x.RemainingOpen}");
        b.AppendLine($"- Discriminator: {x.Discriminator}");
        b.AppendLine($"- First open variable: `{x.FirstOpenVariable}`.");
        b.AppendLine($"- Source basis: {x.SourceBasis}\n");
    }
    b.AppendLine("## Locked A4 conflict\n");
    b.AppendLine($"`{r.A4Conflict.CaseId}` month {r.A4Conflict.Month}: visible lower bound **{r.A4Conflict.LowerBoundKWh:0.######} kWh**, target **{r.A4Conflict.TargetKWh:0.######} kWh**, incompatibility margin **{r.A4Conflict.MarginKWh:0.######} kWh**. Production was not changed to reproduce that target.\n");
    b.AppendLine("## Formal checks\n");
    b.AppendLine($"- H5050 month-state/dHeiz: **{r.Summary.PeriodStateCellsPassed}/{r.Summary.PeriodStateCells}**");
    b.AppendLine($"- H5056-2 two-pipe Eq.(1)-(3): **{r.Summary.TwoPipeCellsPassed}/{r.Summary.TwoPipeCells}**");
    b.AppendLine($"- Production 3/3 row: DHW **{r.Summary.ModernDhwPipeRowWPerMK:0.00}**, heating **{r.Summary.ModernHeatingPipeRowWPerMK:0.00} W/(m·K)**");
    b.AppendLine($"- Edition-snapshot discriminator cases: **{string.Join(", ", r.Summary.EditionConflictCases)}**");
    b.AppendLine($"- Full HEB acceptance: **{r.Summary.FullHebAccepted}/10**");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteIssueRegister(string path, Report r)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 Part-1/Part-2 conflict and implementation residual register\n");
    b.AppendLine("## Proven source/validation conflicts\n");
    b.AppendLine($"### H5056-CONFLICT-2025-01 — A4 visible-input lower-bound conflict\n\n{r.A4Conflict.Note} Margin: {r.A4Conflict.MarginKWh:0.######} kWh. Status: **PROVEN; production target fitting prohibited**.\n");
    b.AppendLine("### H5056-CONFLICT-2025-02 — modern versus pre-2025 3/3 pipe row\n\nH 5056-1 Tables 10 and 27 print `0.20 W/(m·K)` for the row from 2025 and `0.24 W/(m·K)` for the pre-2025 row. A validation-only 0.24 replay reduces the zero-heating residual below 10 kWh in three independent district-heating cases: " + string.Join(", ", r.Summary.EditionConflictCases) + ". Production remains at 0.20. Status: **PROVEN generator-snapshot edition mismatch for these discriminators**.\n");
    b.AppendLine("## Repaired implementation defects\n");
    b.AppendLine("### H5056-IMP-2025-01 — dHeiz was incorrectly vetoed by fH\n\nH 5056-1 §8.1 delegates the month decision to H 5050-1 and Eq.(59) assigns the full calendar month. Production now uses the H5050/B8110 useful-heating month state; fH remains independent. Status: **FIXED and compiled**.\n");
    b.AppendLine("### H5056-IMP-2025-02 — H 5056-2 two-pipe Eq.(1)-(3) omitted\n\nShared distribution/riser temperature and runtime weighting for Ausstattung 7 are now applied before the full HEB route. Branch temperature-change loss remains unweighted. Status: **FIXED and compiled**.\n");
    b.AppendLine("## Open source ambiguities and implementation residuals\n");
    b.AppendLine("- `H5056-OPEN-2025-01`: Eq.(114) no-storage DHW temperature basis.");
    b.AppendLine("- `H5056-OPEN-2025-02`: Eq.(94) lowercase `Qh*` binding for room heaters/stoves.");
    b.AppendLine("- `H5056-OPEN-2025-03`: H 5056-2 §5.2.17 `Pkom,WT` default is not separately specified.");
    b.AppendLine("- `H5056-OPEN-2025-04`: Eq.(5)-(6) `theta_ed/theta_gr` identifier binding in partial months.");
    b.AppendLine("- `H5056-OPEN-2025-05`: combined-boiler DHW-only generation/auxiliary allocation in cases A1/A8.");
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

static int I(string value) => int.Parse(value, CultureInfo.InvariantCulture);
static double D(string value) => double.Parse(value, CultureInfo.InvariantCulture);
static string F(double value) => value.ToString("0.###############", CultureInfo.InvariantCulture);
static string Csv(string value) => '"' + value.Replace("\"", "\"\"") + '"';

sealed record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorArea, double[] ExpectedMonthly, double ExpectedAnnualSpecific, int B8110HeatingCaseNumber);
sealed record BaselineMonth(int Month, double Actual, double HeatingDays);
sealed record LegacyMonth(int Month, double Actual);
sealed record Rule(string[] Classifications, bool ExpectEditionConflict, string? FixedImplementation, string? ProvenConflict, string? RemainingOpen, string FirstOpenVariable, string Discriminator, string SourceBasis);
sealed record ConflictProof(string Id, string CaseId, int Month, double TargetKWh, double LowerBoundKWh, double MarginKWh, bool TargetBelowLowerBound, string Note);
sealed record MonthlyClassification(string CaseId, int Month, double TargetKWh, double CurrentKWh, double CurrentDeltaKWh, double Phase39KWh, double Phase39DeltaKWh, double LegacyPipeKWh, double LegacyPipeDeltaKWh, double UsefulHeatingKWh, double HeatingFraction, double HeatingDays, double Phase39HeatingDays, double? TwoPipeRuntimeFraction, string[] Classifications);
sealed record CaseClassification(string CaseId, string Preset, string[] Classifications, int FirstDivergentMonth, double FirstDivergentDeltaKWh, int GoverningMonth, double GoverningDeltaKWh, double Phase39MaxAbsDeltaKWh, double CurrentMaxAbsDeltaKWh, double ImplementationImprovementKWh, double LegacyPipeMaxAbsDeltaKWh, double ModernZeroHeatingMaxAbsDeltaKWh, double LegacyZeroHeatingMaxAbsDeltaKWh, bool EditionDiscriminatorPass, int PeriodCellsChangedFromPhase39, bool TwoPipeRouteActive, string? FixedImplementation, string? ProvenConflict, string? RemainingOpen, string FirstOpenVariable, string Discriminator, string SourceBasis);
sealed record Summary(int Cases, int MonthlyCells, int PeriodStateCellsPassed, int PeriodStateCells, int TwoPipeCellsPassed, int TwoPipeCells, string[] EditionConflictCases, int ProvenConflictCases, int FixedImplementationCases, int OpenResidualCases, double ModernDhwPipeRowWPerMK, double ModernHeatingPipeRowWPerMK, bool TargetLiteralInProductionSource, string GoverningCase, double GoverningMaxMonthlyAbsDeltaKWh, int FullHebAccepted, bool FormalPass);
sealed record Report(string SchemaVersion, string Release, DateTimeOffset GeneratedUtc, bool FormalPass, string NormativeBasis, string ClaimBoundary, string[] InterpretationProfiles, ConflictProof A4Conflict, CaseClassification[] Cases, Summary Summary);

static class Phase310Constants
{
    public static readonly double[] CalendarDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
}
