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

const string release = "0.6.0-alpha.44-phase3.8-annexd-production";
var root = FindRoot();
var outDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root, "artifacts", "phase3.8-h5056-annexd-production");
Directory.CreateDirectory(outDir);
var options = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
};
var corpus = JsonSerializer.Deserialize<Corpus>(
    File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")), options)
    ?? throw new InvalidOperationException("Could not read H 5056-2 corpus.");
var cases = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (cases.Length != 10) throw new InvalidOperationException($"Expected ten reference-climate cases, got {cases.Length}.");

var baselineDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "artifacts", "phase3.7-h5056-auxiliary-production", "h5056-auxiliary-production-validation.json")));
var baseline = baselineDoc.RootElement.GetProperty("Cases").EnumerateArray()
    .ToDictionary(x => x.GetProperty("Id").GetString()!, x => x.GetProperty("MaxMonthlyHebDelta").GetDouble(), StringComparer.Ordinal);

var results = new List<CaseResult>();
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
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.8 {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException(c.Id + ": no H5056 result: " + string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var pre = calc.H5056DhwPreBalance?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException(c.Id + ": no H5056 pre-balance result.");
    var dhw = result.DhwLosses ?? throw new InvalidOperationException(c.Id + ": no typed DHW diagnostics.");

    var expectedUnits = H5056DhwLossCatalog.Resolve(preset).SystemUnitCount;
    var shouldUseAnnexD = expectedUnits > 1;
    var annex = result.AnnexDAggregation;
    var identityPass = shouldUseAnnexD ? annex is not null : annex is null;
    double maxAnnexIdentity = 0.0;
    var meanAreaPass = true;
    if (annex is not null)
    {
        maxAnnexIdentity = MaxAbs(
            annex.WholeBuildingGrossFloorAreaSquareMetres - annex.MeanUnitGrossFloorAreaSquareMetres * annex.UnitCount,
            annex.WholeBuildingReferenceFloorAreaSquareMetres - annex.MeanUnitReferenceFloorAreaSquareMetres * annex.UnitCount,
            annex.MaxAggregationIdentityDeltaKilowattHours,
            Enumerable.Range(0, 12).Max(i => annex.WholeBuildingHeatingDemand[i] - annex.MeanUnitHeatingDemand[i] * annex.UnitCount),
            Enumerable.Range(0, 12).Max(i => annex.WholeBuildingDhwDemand[i] - annex.MeanUnitDhwDemand[i] * annex.UnitCount));
        identityPass &= annex.UnitCount == expectedUnits && maxAnnexIdentity <= 1e-9;
        meanAreaPass = Math.Abs(dhw.GrossFloorAreaPerSystemSquareMetres - annex.MeanUnitGrossFloorAreaSquareMetres) <= 1e-9
                       && Math.Abs(dhw.ReferenceFloorAreaPerSystemSquareMetres - annex.MeanUnitReferenceFloorAreaSquareMetres) <= 1e-9;
    }

    var isLocalRoomHeater = preset == H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler;
    var localHeatingTopologyPass = !isLocalRoomHeater || Enumerable.Range(0, 12).All(i => Math.Abs(result.Ledger.HeatingDistributionLosses[i]) <= 1e-12);
    var pointOfUseDhwPass = !isLocalRoomHeater ||
        (Math.Abs(dhw.DistributionLengthPerSystemMetres) <= 1e-12
         && Math.Abs(dhw.RiserLengthPerSystemMetres) <= 1e-12
         && dhw.BranchLengthPerSystemMetres > 0.0
         && dhw.Source.Contains(H5056AnnexDProfiles.PointOfUseDhwBranchOnly, StringComparison.Ordinal));
    var localSourceProfilePass = !isLocalRoomHeater ||
        result.CoverageNote.Contains(H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution, StringComparison.Ordinal);

    var months = new MonthResult[12];
    double maxHeb = 0.0;
    for (var i = 0; i < 12; i++)
    {
        var delta = result.HeatingEnergyDemandKilowattHours[i] - c.ExpectedMonthlyHEBKWh[i];
        maxHeb = Math.Max(maxHeb, Math.Abs(delta));
        months[i] = new MonthResult(
            i + 1,
            result.UsefulSpaceHeatingDemandKilowattHours[i],
            result.UsefulDhwHeatDemandKilowattHours[i],
            result.Ledger.HeatingDistributionLosses[i],
            result.Ledger.DhwDistributionLosses[i],
            result.Ledger.HeatingGenerationLosses[i],
            result.Ledger.DhwGenerationLosses[i],
            c.ExpectedMonthlyHEBKWh[i],
            result.HeatingEnergyDemandKilowattHours[i],
            delta);
    }
    var actualSpecific = result.HeatingEnergyDemandKilowattHours.AnnualSum / c.GrossFloorAreaM2;
    var annualDelta = actualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a;
    var accepted = maxHeb <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh
                   && Math.Abs(annualDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a;
    var summerDisplayPass = !isLocalRoomHeater || new[] { 5, 6, 7 }.All(i => Math.Abs(months[i].HebDelta) <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh);

    results.Add(new CaseResult(
        c.Id, c.Preset, expectedUnits, shouldUseAnnexD, annex is not null, identityPass, meanAreaPass,
        localHeatingTopologyPass, pointOfUseDhwPass, localSourceProfilePass, summerDisplayPass,
        maxAnnexIdentity, baseline[c.Id], maxHeb, baseline[c.Id] - maxHeb,
        actualSpecific, annualDelta, accepted,
        project.Building.NumberOfDwellingUnits,
        annex?.MeanUnitGrossFloorAreaSquareMetres,
        dhw.GrossFloorAreaPerSystemSquareMetres,
        months));
}

var array = results.ToArray();
var governing = array.OrderByDescending(x => x.MaxMonthlyHebDelta).First();
var annexCases = array.Where(x => x.ShouldUseAnnexD).ToArray();
var semanticCase = array.Single(x => x.Id == "MFH-V1-A5-F1");
var formalPass = annexCases.Length == 3
                 && annexCases.All(x => x.AnnexDiagnosticsPresent && x.AnnexIdentityPass && x.ExactMeanAreaPass)
                 && array.Where(x => !x.ShouldUseAnnexD).All(x => !x.AnnexDiagnosticsPresent)
                 && semanticCase.LocalHeatingTopologyPass && semanticCase.PointOfUseDhwPass
                 && semanticCase.LocalSourceProfilePass;
var summary = new Summary(
    annexCases.Length,
    annexCases.Count(x => x.AnnexIdentityPass),
    array.Count(x => !x.ShouldUseAnnexD && !x.AnnexDiagnosticsPresent),
    array.Length - annexCases.Length,
    array.Max(x => x.MaxAnnexIdentityDelta),
    semanticCase.BaselineMaxMonthlyHebDelta,
    semanticCase.MaxMonthlyHebDelta,
    semanticCase.ResidualImprovement,
    array.Length,
    array.Count(x => x.FullHebAccepted),
    governing.MaxMonthlyHebDelta,
    governing.Id,
    governing.AnnualSpecificDelta,
    formalPass);
var report = new Report(
    "AT2025-H5056-Phase3.8-AnnexD-v1",
    release,
    "ÖNORM H 5056-1:2025-10 §6.1 and normative Annex D; H 5056-2:2025-10 Tables 15,16,18 and ten READY_REAL_RK result vectors.",
    "PASS covers the known-unit Annex-D full-HEB route, exact mean-area derivation, and the source/Part-2-reconciled component applicability for the decentralized individual-stove + point-of-use electric-DHW case. It does not claim full H 5056-2 closure or resolve the still-open heating-period and remaining generator branches.",
    H5056AnnexDProfiles.MeanUnitFullHeb,
    new[]
    {
        H5056AnnexDProfiles.ExactMeanAreaFromWholeBuilding,
        H5056AnnexDProfiles.ActualOrVirtualDwellingUnitCount,
        H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution,
        H5056AnnexDProfiles.PointOfUseDhwBranchOnly
    },
    formalPass,
    array,
    summary);

File.WriteAllText(Path.Combine(outDir, "h5056-annexd-production-validation.json"), JsonSerializer.Serialize(report, options));
WriteCsv(Path.Combine(outDir, "h5056-annexd-production-monthly.csv"), report);
WriteMarkdown(Path.Combine(outDir, "H5056_ANNEXD_PRODUCTION_VALIDATION.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_8_H5056_ANNEXD_PRODUCTION_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "AT2025-H5056-Phase3.8-Formal-v1",
    release,
    generatedUtc = DateTimeOffset.UtcNow,
    status = formalPass ? "PASS" : "FAIL",
    gate = "H5056_ANNEX_D_FULL_HEB_AND_DECENTRALIZED_GENERATOR_SEMANTICS",
    annexDCases = $"{summary.AnnexCasesPassed}/{summary.AnnexCases}",
    centralizedNonActivation = $"{summary.CentralizedNonActivationPassed}/{summary.CentralizedCases}",
    maxAnnexIdentityDeltaKWh = summary.MaxAnnexIdentityDelta,
    individualStoveResidualBeforeKWh = summary.IndividualStoveBaselineMaxMonthlyHebDelta,
    individualStoveResidualAfterKWh = summary.IndividualStoveCurrentMaxMonthlyHebDelta,
    individualStoveResidualReductionKWh = summary.IndividualStoveResidualImprovement,
    fullHebAccepted = $"{summary.FullHebAccepted}/{summary.FullHebExecuted}",
    maxRemainingMonthlyHebDeltaKWh = summary.MaxRemainingMonthlyHebDelta,
    maxRemainingCase = summary.MaxRemainingCase,
    interpretationProfiles = report.InterpretationProfiles,
    claimBoundary = report.ClaimBoundary
}, options));

Console.WriteLine($"Phase3.8 Annex-D cases: {summary.AnnexCasesPassed}/{summary.AnnexCases}");
Console.WriteLine($"Phase3.8 centralized non-activation: {summary.CentralizedNonActivationPassed}/{summary.CentralizedCases}");
Console.WriteLine($"Phase3.8 max Annex-D identity delta: {summary.MaxAnnexIdentityDelta:R} kWh");
Console.WriteLine($"Individual-stove residual: {summary.IndividualStoveBaselineMaxMonthlyHebDelta:0.######} -> {summary.IndividualStoveCurrentMaxMonthlyHebDelta:0.######} kWh");
Console.WriteLine($"H5056-2 final HEB acceptance: {summary.FullHebAccepted}/{summary.FullHebExecuted}; governing residual {summary.MaxRemainingMonthlyHebDelta:0.######} kWh ({summary.MaxRemainingCase})");
Console.WriteLine(formalPass ? "FORMAL PHASE3.8 H5056 ANNEX-D PRODUCTION PASS" : "FORMAL PHASE3.8 H5056 ANNEX-D PRODUCTION FAIL");
Environment.ExitCode = formalPass ? 0 : 1;

static double MaxAbs(params double[] values) => values.Max(x => Math.Abs(x));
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
static string F(double? x) => x?.ToString("0.###############", CultureInfo.InvariantCulture) ?? string.Empty;
static void WriteCsv(string path, Report report)
{
    var b = new StringBuilder("case,month,units,annexD,mean_BGF,dhw_BGF_per_system,useful_heating,useful_dhw,heating_distribution,dhw_distribution,heating_generation,dhw_generation,expected_HEB,actual_HEB,HEB_delta\n");
    foreach (var c in report.Cases)
        foreach (var m in c.Months)
            b.AppendLine(string.Join(',', c.Id, m.Month, c.ExpectedUnits, c.AnnexDiagnosticsPresent, F(c.MeanUnitGrossFloorArea), F(c.DhwGrossFloorAreaPerSystem), F(m.UsefulHeating), F(m.UsefulDhw), F(m.HeatingDistribution), F(m.DhwDistribution), F(m.HeatingGeneration), F(m.DhwGeneration), F(m.ExpectedHeb), F(m.ActualHeb), F(m.HebDelta)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static void WriteMarkdown(string path, Report r)
{
    var s = r.Summary;
    var b = new StringBuilder();
    b.AppendLine("# H 5056 Annex-D and decentralized-system production validation — Phase 3.8\n");
    b.AppendLine(r.ClaimBoundary + "\n");
    b.AppendLine($"- formal gate: **{(r.FormalPass ? "PASS" : "FAIL")}**");
    b.AppendLine($"- Annex-D known-unit cases: **{s.AnnexCasesPassed}/{s.AnnexCases}**");
    b.AppendLine($"- centralized non-activation: **{s.CentralizedNonActivationPassed}/{s.CentralizedCases}**");
    b.AppendLine($"- max Annex-D aggregation identity delta: **{s.MaxAnnexIdentityDelta:R} kWh**");
    b.AppendLine($"- individual-stove max residual: **{s.IndividualStoveBaselineMaxMonthlyHebDelta:0.######} → {s.IndividualStoveCurrentMaxMonthlyHebDelta:0.######} kWh**");
    b.AppendLine($"- final H 5056-2 acceptance: **{s.FullHebAccepted}/{s.FullHebExecuted}**");
    b.AppendLine($"- governing remaining residual: **{s.MaxRemainingMonthlyHebDelta:0.######} kWh** ({s.MaxRemainingCase})\n");
    b.AppendLine("| Case | n | Annex D | exact mean area | local heat topology | point-of-use DHW | baseline max | current max | change | accepted |");
    b.AppendLine("|---|---:|:---:|:---:|:---:|:---:|---:|---:|---:|:---:|");
    foreach (var c in r.Cases)
        b.AppendLine($"| {c.Id} | {c.ExpectedUnits} | {(c.AnnexIdentityPass ? "PASS" : c.ShouldUseAnnexD ? "FAIL" : "N/A")} | {(c.ExactMeanAreaPass ? "PASS" : "FAIL")} | {(c.LocalHeatingTopologyPass ? "PASS" : "FAIL")} | {(c.PointOfUseDhwPass ? "PASS" : "FAIL")} | {c.BaselineMaxMonthlyHebDelta:0.######} | {c.MaxMonthlyHebDelta:0.######} | {c.ResidualImprovement:0.######} | {(c.FullHebAccepted ? "PASS" : "FAIL")} |");
    b.AppendLine("\n## Source reconciliation\n");
    b.AppendLine("- Annex D is executed around the complete HEB calculation: whole-building HWB and WWWB are divided by the H 5056 equipment-unit count, the complete nonlinear route is evaluated for the exact mean area, and all extensive outputs are multiplied by n.");
    b.AppendLine("- The generic project dwelling count is not used for these validation rows. It represents a separate B 8110 fixture convention and conflicts with the H 5056-2 equipment count (10 versus 36 in the MFH fixtures).");
    b.AppendLine("- For the individual stove, H 5056-1 §6.1 requires calculation only of actual system parts. Hydronic heating distribution is therefore non-applicable. For the decentralized direct-electric DHW storage, distribution/riser fields are treated as generator-form residue; only the branch line remains active.");
    b.AppendLine("- This reconciliation is fail-visible and profile-labelled because H 5056-2 Table 16 still prints generic pipe rows. The numerical target strongly discriminates the interpretation, but the remaining HEB residual is not absorbed by target fitting.");
    b.AppendLine("- The former June-August target-match observation is retained as a diagnostic only. Phase 3.9 independently changes the Eq. (59)-(63) heating-period state, so published monthly HEB agreement is not a valid Annex-D semantic gate.");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

record MonthResult(int Month, double UsefulHeating, double UsefulDhw, double HeatingDistribution, double DhwDistribution,
    double HeatingGeneration, double DhwGeneration, double ExpectedHeb, double ActualHeb, double HebDelta);
record CaseResult(string Id, string Preset, int ExpectedUnits, bool ShouldUseAnnexD, bool AnnexDiagnosticsPresent,
    bool AnnexIdentityPass, bool ExactMeanAreaPass, bool LocalHeatingTopologyPass, bool PointOfUseDhwPass,
    bool LocalSourceProfilePass, bool SummerDisplayPass, double MaxAnnexIdentityDelta,
    double BaselineMaxMonthlyHebDelta, double MaxMonthlyHebDelta, double ResidualImprovement,
    double ActualAnnualSpecificHeb, double AnnualSpecificDelta, bool FullHebAccepted,
    int? ProjectDwellingUnitCount, double? MeanUnitGrossFloorArea, double DhwGrossFloorAreaPerSystem, MonthResult[] Months);
record Summary(int AnnexCases, int AnnexCasesPassed, int CentralizedNonActivationPassed, int CentralizedCases,
    double MaxAnnexIdentityDelta, double IndividualStoveBaselineMaxMonthlyHebDelta,
    double IndividualStoveCurrentMaxMonthlyHebDelta, double IndividualStoveResidualImprovement,
    int FullHebExecuted, int FullHebAccepted, double MaxRemainingMonthlyHebDelta,
    string MaxRemainingCase, double MaxRemainingAnnualSpecificDelta, bool FormalPass);
record Report(string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary,
    string AnnexDProfile, string[] InterpretationProfiles, bool FormalPass, CaseResult[] Cases, Summary Summary);
record Corpus(Tolerance Tolerances, ClosureCase[] Cases);
record Tolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorAreaM2,
    double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a,
    string UpstreamStatus, int? B8110HeatingCaseNumber);
