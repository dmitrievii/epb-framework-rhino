using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.43-phase3.7-auxiliary-production";
var root = FindRoot();
var outDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root, "artifacts", "phase3.7-h5056-auxiliary-production");
Directory.CreateDirectory(outDir);
var options = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
};
var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(corpusPath), options)
             ?? throw new InvalidOperationException("Could not read H 5056-2 corpus.");
var cases = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (cases.Length != 10) throw new InvalidOperationException($"Expected ten reference-climate cases, got {cases.Length}.");

var baseline = new Dictionary<string, double>(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = 508.010139,
    ["EFH-V2-A3-F1"] = 98.341152,
    ["MFH-V1-A1-F1"] = 2073.114974,
    ["MFH-V1-A5-F1"] = 94787.926870,
    ["MFH-V2.1-A2-F1"] = 619.839441,
    ["MFH-V2.2-A4-F1"] = 18405.298759,
    ["MFH-V2.2-A7-F1"] = 3727.479732,
    ["MFH-V2.3-A1-F1"] = 1085.074934,
    ["MFH-V2.3-A8-F1"] = 1130.796632,
    ["NWG-V2-A1-F1"] = 1939.757141,
};

var caseResults = new List<CaseResult>();
foreach (var c in cases)
{
    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
    var request = new EawCalculationRequest(
        project,
        ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.7 {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
                 ?? throw new InvalidOperationException(c.Id + ": no H5056 result: " + string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var aux = result.AuxiliaryEnergy ?? throw new InvalidOperationException(c.Id + ": section-13 diagnostics missing.");
    var final = result.FinalBalance ?? throw new InvalidOperationException(c.Id + ": final-balance diagnostics missing.");
    var row = H5056AuxiliaryEnergyCatalog.Resolve(preset);

    var months = new MonthResult[12];
    var identityPassCount = 0;
    double maxIdentity = 0, maxLedger = 0, maxEq16 = 0, maxEq14 = 0, maxHeb = 0;
    for (var i = 0; i < 12; i++)
    {
        var m = aux.Months[i];
        var expectedDhw = m.DhwDistributionAuxiliaryKilowattHours + m.DhwStorageAuxiliaryKilowattHours
                          + m.DhwBoilerAuxiliaryKilowattHours + m.DhwOilPreheatingAuxiliaryKilowattHours
                          + m.DhwBiomassFeedAuxiliaryKilowattHours + m.DhwHeatExchangerAuxiliaryKilowattHours;
        var expectedH = m.HeatingEmissionAuxiliaryKilowattHours + m.HeatingHydronicDistributionAuxiliaryKilowattHours
                        + m.HeatingAirDistributionAuxiliaryKilowattHours + m.HeatingStorageAuxiliaryKilowattHours
                        + m.HeatingBoilerAuxiliaryKilowattHours + m.HeatingOilPreheatingAuxiliaryKilowattHours
                        + m.HeatingBiomassFeedAuxiliaryKilowattHours;
        var expectedTotal = expectedH + expectedDhw + m.HeatPumpAuxiliaryKilowattHours + m.SolarAuxiliaryKilowattHours;
        var identityDelta = MaxAbs(
            expectedDhw - m.DhwTotalAuxiliaryKilowattHours,
            expectedH - m.HeatingTotalAuxiliaryKilowattHours,
            expectedTotal - m.TotalSection13AuxiliaryKilowattHours,
            0.5 * m.DhwDistributionAuxiliaryKilowattHours - m.DhwDistributionRecoveryCreditKilowattHours,
            0.5 * m.DhwHeatExchangerAuxiliaryKilowattHours - m.DhwHeatExchangerRecoveryCreditKilowattHours);
        var ledgerDelta = MaxAbs(
            result.Ledger.AuxiliaryEnergyDhw[i] - aux.DhwTotalAuxiliary[i],
            result.Ledger.AuxiliaryEnergyHeating[i] - (aux.HeatingTotalAuxiliary[i] + aux.HeatPumpAuxiliary[i] + aux.SolarAuxiliary[i]));

        var qTwLosses = result.Ledger.DhwEmissionLosses[i] + result.Ledger.DhwDistributionLosses[i]
                        + result.Ledger.DhwStorageLosses[i] + result.Ledger.DhwGenerationLosses[i];
        var expectedEq16 = Math.Max(0.0, result.UsefulDhwHeatDemandKilowattHours[i] + qTwLosses
            - result.Ledger.SolarThermalYieldDhw[i] - result.Ledger.HeatPumpEnvironmentalYieldDhw[i]
            - 0.5 * (aux.DhwDistributionAuxiliary[i] + aux.DhwHeatExchangerAuxiliary[i]));
        var eq16Delta = expectedEq16 - final.DhwComponentKilowattHours[i];
        var expectedEq14 = final.HeatingComponentKilowattHours[i] + final.DhwComponentKilowattHours[i]
                           + aux.TotalSection13Auxiliary[i];
        var eq14Delta = expectedEq14 - result.HeatingEnergyDemandKilowattHours[i];
        var hebDelta = result.HeatingEnergyDemandKilowattHours[i] - c.ExpectedMonthlyHEBKWh[i];
        var pass = AllFinite(m) && identityDelta <= 1e-9 && ledgerDelta <= 1e-9
                   && Math.Abs(eq16Delta) <= 1e-9 && Math.Abs(eq14Delta) <= 1e-9;
        if (pass) identityPassCount++;
        maxIdentity = Math.Max(maxIdentity, identityDelta);
        maxLedger = Math.Max(maxLedger, ledgerDelta);
        maxEq16 = Math.Max(maxEq16, Math.Abs(eq16Delta));
        maxEq14 = Math.Max(maxEq14, Math.Abs(eq14Delta));
        maxHeb = Math.Max(maxHeb, Math.Abs(hebDelta));
        months[i] = new(i + 1, aux.DhwTotalAuxiliary[i], aux.HeatingTotalAuxiliary[i], aux.HeatPumpAuxiliary[i],
            aux.SolarAuxiliary[i], aux.TotalSection13Auxiliary[i], aux.DhwDistributionRecoveryCredit[i],
            aux.DhwHeatExchangerRecoveryCredit[i], identityDelta, ledgerDelta, eq16Delta, eq14Delta,
            c.ExpectedMonthlyHEBKWh[i], result.HeatingEnergyDemandKilowattHours[i], hebDelta, pass);
    }

    var actualSpecific = result.HeatingEnergyDemandKilowattHours.AnnualSum / c.GrossFloorAreaM2;
    var annualSpecificDelta = actualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a;
    var hebPass = maxHeb <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh
                  && Math.Abs(annualSpecificDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a;
    caseResults.Add(new(
        c.Id, c.Preset, row.Source, aux.SourceClosed, identityPassCount, maxIdentity, maxLedger, maxEq16, maxEq14,
        aux.DhwTotalAuxiliary.AnnualSum, aux.HeatingTotalAuxiliary.AnnualSum,
        aux.HeatPumpAuxiliary.AnnualSum, aux.SolarAuxiliary.AnnualSum, aux.TotalSection13Auxiliary.AnnualSum,
        baseline[c.Id], maxHeb, baseline[c.Id] - maxHeb, actualSpecific, annualSpecificDelta, hebPass, months));
}

var results = caseResults.ToArray();
var maxResidual = results.OrderByDescending(x => x.MaxMonthlyHebDelta).First();
var summary = new Summary(
    results.Count(x => x.SourceClosed),
    results.Count(x => x.MonthRowsPassed == 12),
    results.Sum(x => x.MonthRowsPassed),
    results.Max(x => x.MaxIdentityDelta),
    results.Max(x => x.MaxLedgerDelta),
    results.Max(x => x.MaxEq16ReplayDelta),
    results.Max(x => x.MaxEq14ReplayDelta),
    results.Length,
    results.Count(x => x.FullHebAccepted),
    maxResidual.MaxMonthlyHebDelta,
    maxResidual.Id,
    maxResidual.AnnualSpecificDelta,
    results.Max(x => x.BaselineMaxMonthlyHebDelta - x.MaxMonthlyHebDelta));
var section13Pass = summary.SourceMappingsPassed == 10 && summary.CasesPassed == 10 && summary.MonthRowsPassed == 120
                    && summary.MaxIdentityDelta <= 1e-9 && summary.MaxLedgerDelta <= 1e-9
                    && summary.MaxEq16ReplayDelta <= 1e-9 && summary.MaxEq14ReplayDelta <= 1e-9;
var report = new Report(
    "AT2025-H5056-Phase3.7-Auxiliary-v1", release,
    "ÖNORM H 5056-1:2025-10 section 13, Eq.(223)-(258), Tables 55-61; final acceptance against ÖNORM H 5056-2:2025-10 published reference-climate vectors.",
    "The formal PASS applies to the section-13 production route for the ten READY_REAL_RK cases. It does not imply full H 5056-2 numerical closure, site-climate closure, air-heating §11 closure, humidification §14 closure, solar collector-plane closure, or closure of unrelated generator/Annex-D semantics.",
    section13Pass,
    results,
    summary);

var jsonPath = Path.Combine(outDir, "h5056-auxiliary-production-validation.json");
var csvPath = Path.Combine(outDir, "h5056-auxiliary-production-monthly.csv");
var mdPath = Path.Combine(outDir, "H5056_AUXILIARY_PRODUCTION_VALIDATION.md");
var markerPath = Path.Combine(outDir, "FORMAL_PHASE3_7_H5056_AUXILIARY_PRODUCTION_PASS.json");
File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, options));
WriteCsv(csvPath, report);
WriteMarkdown(mdPath, report);
File.WriteAllText(markerPath, JsonSerializer.Serialize(new
{
    schemaVersion = "AT2025-H5056-Phase3.7-Formal-v1",
    release,
    generatedUtc = DateTimeOffset.UtcNow,
    section13Pass,
    sourceMappings = $"{summary.SourceMappingsPassed}/10",
    cases = $"{summary.CasesPassed}/10",
    monthlyRows = $"{summary.MonthRowsPassed}/120",
    maxIdentityDeltaKWh = summary.MaxIdentityDelta,
    maxLedgerDeltaKWh = summary.MaxLedgerDelta,
    maxEq16ReplayDeltaKWh = summary.MaxEq16ReplayDelta,
    maxEq14ReplayDeltaKWh = summary.MaxEq14ReplayDelta,
    fullHebAccepted = $"{summary.FullHebAccepted}/10",
    maxRemainingMonthlyHebDeltaKWh = summary.MaxRemainingMonthlyHebDelta,
    maxRemainingCase = summary.MaxRemainingCase,
    claimBoundary = report.ClaimBoundary
}, options));

Console.WriteLine($"Phase3.7 section-13 mappings: {summary.SourceMappingsPassed}/10");
Console.WriteLine($"Phase3.7 section-13 cases: {summary.CasesPassed}/10");
Console.WriteLine($"Phase3.7 monthly rows: {summary.MonthRowsPassed}/120");
Console.WriteLine($"Phase3.7 max identity/ledger/Eq16/Eq14 delta: {summary.MaxIdentityDelta:R} / {summary.MaxLedgerDelta:R} / {summary.MaxEq16ReplayDelta:R} / {summary.MaxEq14ReplayDelta:R} kWh");
Console.WriteLine($"H5056-2 final HEB acceptance: {summary.FullHebAccepted}/10; max residual {summary.MaxRemainingMonthlyHebDelta:0.######} kWh ({summary.MaxRemainingCase})");
Console.WriteLine(section13Pass ? "FORMAL PHASE3.7 H5056 AUXILIARY PRODUCTION PASS" : "FORMAL PHASE3.7 H5056 AUXILIARY PRODUCTION FAIL");
Environment.ExitCode = section13Pass ? 0 : 1;

static bool AllFinite(H5056AuxiliaryEnergyMonthDiagnostic m)
{
    foreach (var p in typeof(H5056AuxiliaryEnergyMonthDiagnostic).GetProperties())
        if (p.PropertyType == typeof(double) && !double.IsFinite((double)(p.GetValue(m) ?? double.NaN))) return false;
    return true;
}

static double MaxAbs(params double[] v) => v.Max(x => Math.Abs(x));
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
static string F(double x) => x.ToString("0.###############", CultureInfo.InvariantCulture);
static void WriteCsv(string path, Report report)
{
    var b = new StringBuilder("case,month,dhw_aux,heating_aux,heat_pump_aux,solar_aux,total_section13,dhw_distribution_credit,dhw_heat_exchanger_credit,identity_delta,ledger_delta,eq16_delta,eq14_delta,expected_HEB,actual_HEB,HEB_delta,pass\n");
    foreach (var c in report.Cases)
        foreach (var m in c.Months)
            b.AppendLine(string.Join(',', c.Id, m.Month, F(m.DhwAuxiliary), F(m.HeatingAuxiliary), F(m.HeatPumpAuxiliary), F(m.SolarAuxiliary), F(m.TotalSection13), F(m.DhwDistributionRecoveryCredit), F(m.DhwHeatExchangerRecoveryCredit), F(m.IdentityDelta), F(m.LedgerDelta), F(m.Eq16Delta), F(m.Eq14Delta), F(m.ExpectedHeb), F(m.ActualHeb), F(m.HebDelta), m.Pass));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static void WriteMarkdown(string path, Report r)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 auxiliary-energy production validation — Phase 3.7\n");
    b.AppendLine(r.ClaimBoundary + "\n");
    b.AppendLine($"- section-13 formal gate: **{(r.Section13Pass ? "PASS" : "FAIL")}**");
    b.AppendLine($"- typed source mappings: **{r.Summary.SourceMappingsPassed}/10**");
    b.AppendLine($"- production cases: **{r.Summary.CasesPassed}/10**");
    b.AppendLine($"- monthly rows: **{r.Summary.MonthRowsPassed}/120**");
    b.AppendLine($"- max identity / ledger / Eq.(16) / Eq.(14) replay: **{r.Summary.MaxIdentityDelta:R} / {r.Summary.MaxLedgerDelta:R} / {r.Summary.MaxEq16ReplayDelta:R} / {r.Summary.MaxEq14ReplayDelta:R} kWh**");
    b.AppendLine($"- final H 5056-2 HEB acceptance: **{r.Summary.FullHebAccepted}/10**");
    b.AppendLine($"- max remaining monthly HEB residual: **{r.Summary.MaxRemainingMonthlyHebDelta:0.######} kWh** ({r.Summary.MaxRemainingCase})\n");
    b.AppendLine("| Case | annual DHW aux | annual heating aux | annual total §13 | baseline max |ΔHEB| | current max |ΔHEB| | change | accepted |");
    b.AppendLine("|---|---:|---:|---:|---:|---:|---:|:---:|");
    foreach (var c in r.Cases)
        b.AppendLine($"| {c.Id} | {c.AnnualDhwAuxiliary:0.######} | {c.AnnualHeatingAuxiliary:0.######} | {c.AnnualTotalSection13:0.######} | {c.BaselineMaxMonthlyHebDelta:0.######} | {c.MaxMonthlyHebDelta:0.######} | {c.ResidualImprovement:0.######} | {(c.FullHebAccepted ? "PASS" : "FAIL")} |");
    b.AppendLine("\n## Interpretation boundaries\n");
    b.AppendLine("- `AT2025-H5056-S13-DISTRICT-HYDRONIC-PUMP-RUNTIME-EQ76-v1`: district-heating pump runtime uses the Eq.(76) default heating power because H 5056-2 does not provide a boiler nominal power for these heat-exchanger systems.");
    b.AppendLine("- `AT2025-H5056-S13-COMBINED-AUX-RUNTIME-SPLIT-v1`: combined boiler heating and DHW component runtimes are split by `QH*/Pkom` and `QTW*/Pkom`; their sum equals the combined runtime.");
    b.AppendLine("- Eq.(257) is implemented parametrically; collector-plane monthly irradiation is not source-closed by the current climate contract and no selected ten-case row uses solar thermal.");
    b.AppendLine("- Eq.(258) is implemented as a scalar kernel; activation remains fail-visible until the typed humidification pump inputs are supplied through the H 5057/H 5056 contract.");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

record MonthResult(int Month, double DhwAuxiliary, double HeatingAuxiliary, double HeatPumpAuxiliary, double SolarAuxiliary,
    double TotalSection13, double DhwDistributionRecoveryCredit, double DhwHeatExchangerRecoveryCredit,
    double IdentityDelta, double LedgerDelta, double Eq16Delta, double Eq14Delta,
    double ExpectedHeb, double ActualHeb, double HebDelta, bool Pass);
record CaseResult(string Id, string Preset, string Source, bool SourceClosed, int MonthRowsPassed,
    double MaxIdentityDelta, double MaxLedgerDelta, double MaxEq16ReplayDelta, double MaxEq14ReplayDelta,
    double AnnualDhwAuxiliary, double AnnualHeatingAuxiliary, double AnnualHeatPumpAuxiliary, double AnnualSolarAuxiliary,
    double AnnualTotalSection13, double BaselineMaxMonthlyHebDelta, double MaxMonthlyHebDelta, double ResidualImprovement,
    double ActualAnnualSpecificHeb, double AnnualSpecificDelta, bool FullHebAccepted, MonthResult[] Months);
record Summary(int SourceMappingsPassed, int CasesPassed, int MonthRowsPassed, double MaxIdentityDelta,
    double MaxLedgerDelta, double MaxEq16ReplayDelta, double MaxEq14ReplayDelta, int FullHebExecuted,
    int FullHebAccepted, double MaxRemainingMonthlyHebDelta, string MaxRemainingCase,
    double MaxRemainingAnnualSpecificDelta, double MaxResidualImprovement);
record Report(string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary,
    bool Section13Pass, CaseResult[] Cases, Summary Summary);
record Corpus(Tolerance Tolerances, ClosureCase[] Cases);
record Tolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorAreaM2,
    double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a,
    string UpstreamStatus, int? B8110HeatingCaseNumber);
