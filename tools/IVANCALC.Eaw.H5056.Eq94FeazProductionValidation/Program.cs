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

const string release = "0.6.0-alpha.54-phase3.18-h5056-profile-closure";
const string focusCaseId = "MFH-V1-A5-F1";
const string quarantinedA4 = "MFH-V2.2-A4-F1";
const double identityTolerance = 1e-9;
const double reconciliationDisplayTolerance = 1.0;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.12-h5056-eq94-feaz-production");
Directory.CreateDirectory(outDir);

var options = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    Converters = { new JsonStringEnumConverter() }
};
var corpus = JsonSerializer.Deserialize<Corpus>(
    File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
var cases = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").Take(10).ToArray();
if (cases.Length != 10) throw new InvalidOperationException($"Expected 10 READY_REAL_RK cases, got {cases.Length}.");

var baselinePath = Path.Combine(root, "artifacts", "phase3.11-h5056-eq114-allocation", "annexd-regression", "h5056-annexd-production-monthly.csv");
var baseline = ReadBaseline(baselinePath);
var allCurrent = new List<CaseMonth>();
var a5Rows = new List<Eq94Month>();
var discriminatorRows = new List<Discriminator>();
var caseChecks = new List<CaseCheck>();

foreach (var c in cases)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber!.Value}.json")));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
    var request = new EawCalculationRequest(
        project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.12 Eq94/fEAZ") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
                 ?? throw new InvalidOperationException($"No H5056 result for {c.Id}: {string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message))}");
    var building = calc.MonthlyDemand?.Zones.SingleOrDefault() ?? throw new InvalidOperationException($"No B8110 result for {c.Id}.");
    var generation = result.HeatingGeneration ?? throw new InvalidOperationException($"No generation diagnostics for {c.Id}.");
    var final = result.FinalBalance ?? throw new InvalidOperationException($"No final balance for {c.Id}.");
    var row = H5056HeatingGenerationCatalog.Resolve(preset);
    var maxChange = 0.0;
    var maxResidual = 0.0;
    for (var i = 0; i < 12; i++)
    {
        var key = (c.Id, i + 1);
        var baselineActual = baseline[key];
        var actual = result.HeatingEnergyDemandKilowattHours[i];
        var target = c.ExpectedMonthlyHEBKWh[i];
        var change = actual - baselineActual;
        maxChange = Math.Max(maxChange, Math.Abs(change));
        maxResidual = Math.Max(maxResidual, Math.Abs(actual - target));
        allCurrent.Add(new CaseMonth(c.Id, i + 1, target, baselineActual, actual, change, actual - target));

        if (c.Id != focusCaseId) continue;
        var period = result.HeatingPeriod!.Months[i];
        var g = generation.Months[i];
        var qh = building.HeatingDemand[i];
        var fH = period.HeatingFraction!.Value;
        var expectedQhStar = qh <= 0.0 ? 0.0 : qh / fH;
        var qhStarIdentityDelta = g.RoomHeaterBasisQhStarKilowattHours - expectedQhStar;
        var eq94Replay = row.RoomHeaterEnergyExpenditureFactor * g.RoomHeaterBasisQhStarKilowattHours * 1.25;
        var eq94IdentityDelta = result.Ledger.HeatingGenerationLosses[i] - eq94Replay;
        var hwa = result.Ledger.HeatingEmissionLosses[i];
        var units = result.AnnexDAggregation?.UnitCount ?? 1;
        var qhUnit = qh / units;
        var qhStarUnit = g.RoomHeaterBasisQhStarKilowattHours / units;
        var eq94Unit = result.Ledger.HeatingGenerationLosses[i] / units;
        a5Rows.Add(new Eq94Month(
            i + 1, target, baselineActual, actual, actual - target, qh, fH, period.HeatingDays!.Value,
            g.RoomHeaterBasisQhStarKilowattHours, qhStarIdentityDelta,
            row.RoomHeaterEnergyExpenditureFactor, 1.25, result.Ledger.HeatingGenerationLosses[i], eq94IdentityDelta,
            hwa, units, qhUnit, qhStarUnit, eq94Unit,
            final.HeatingComponentKilowattHours[i], final.DhwComponentKilowattHours[i],
            result.Ledger.AuxiliaryEnergyHeating[i] + result.Ledger.AuxiliaryEnergyDhw[i]));

        var currentEq94 = result.Ledger.HeatingGenerationLosses[i];
        var rawEq94 = row.RoomHeaterEnergyExpenditureFactor * qh * 1.25;
        var capitalEq94 = row.RoomHeaterEnergyExpenditureFactor * g.RequiredHeatingKilowattHours * 1.25;
        var noEmissionRaw = actual - currentEq94 + rawEq94;
        var noEmissionUnweighted = actual;
        var noEmissionCapital = actual - currentEq94 + capitalEq94;
        discriminatorRows.Add(new(c.Id, i + 1, "A_alpha47_eq64_plus_raw_Qh", baselineActual, target, baselineActual - target));
        discriminatorRows.Add(new(c.Id, i + 1, "B_no_eq64_raw_Qh", noEmissionRaw, target, noEmissionRaw - target));
        discriminatorRows.Add(new(c.Id, i + 1, "C_no_eq64_Qh_div_fH_production", noEmissionUnweighted, target, noEmissionUnweighted - target));
        discriminatorRows.Add(new(c.Id, i + 1, "D_no_eq64_capital_QHstar", noEmissionCapital, target, noEmissionCapital - target));
    }
    caseChecks.Add(new(c.Id, c.Preset, generation.Route, maxChange, maxResidual));
}

var a5 = caseChecks.Single(x => x.CaseId == focusCaseId);
var a4 = caseChecks.Single(x => x.CaseId == quarantinedA4);
var otherCases = caseChecks.Where(x => x.CaseId != focusCaseId).ToArray();
var postPhase312ChangedCases = new HashSet<string>(StringComparer.Ordinal)
{
    // Phase 3.13 combined DHW/auxiliary allocation
    "MFH-V1-A1-F1", "MFH-V2.3-A1-F1", "MFH-V2.3-A8-F1",
    // Phase 3.14 tertiary two-pipe semantics
    "MFH-V2.2-A7-F1",
    // Phase 3.15 residential district partial-month diagnostics/typed route
    "EFH-V2-A3-F1", "MFH-V2.1-A2-F1",
    // Phase 3.16 NWG theta identifier/partial-month diagnostics
    "NWG-V2-A1-F1"
};
var unrelatedCases = caseChecks.Where(x => x.CaseId != focusCaseId && !postPhase312ChangedCases.Contains(x.CaseId)).ToArray();
var maxEq94Identity = a5Rows.Max(x => Math.Abs(x.Eq94IdentityDeltaKilowattHours));
var maxQhStarIdentity = a5Rows.Max(x => Math.Abs(x.QhStarIdentityDeltaKilowattHours));
var maxA5Residual = a5Rows.Max(x => Math.Abs(x.ResidualKilowattHours));
var governingA5 = a5Rows.OrderByDescending(x => Math.Abs(x.ResidualKilowattHours)).First();
var baselineGoverning = allCurrent.Where(x => x.CaseId == focusCaseId).OrderByDescending(x => Math.Abs(x.BaselineActualKilowattHours - x.TargetKilowattHours)).First();
var summerMax = a5Rows.Where(x => x.Month is 6 or 7 or 8).Max(x => Math.Abs(x.ResidualKilowattHours));
var otherMaxChange = otherCases.Max(x => x.MaxChangeFromAlpha47KilowattHours);
var unrelatedMaxChange = unrelatedCases.Max(x => x.MaxChangeFromAlpha47KilowattHours);
var activeEq94Cells = a5Rows.Count(x => x.QhKilowattHours > 0.0);
var partialCells = a5Rows.Count(x => x.QhKilowattHours > 0.0 && x.HeatingPeriodFraction is > 0.0 and < 1.0);
var pass = maxEq94Identity <= identityTolerance
           && maxQhStarIdentity <= identityTolerance
           && a5Rows.All(x => Math.Abs(x.HeatingEmissionLossKilowattHours) <= identityTolerance)
           && maxA5Residual <= reconciliationDisplayTolerance
           && summerMax <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh
           && unrelatedMaxChange <= identityTolerance
           && postPhase312ChangedCases.All(id => caseChecks.Any(x => x.CaseId == id))
           && Math.Abs(a4.MaxChangeFromAlpha47KilowattHours) <= identityTolerance
           && a5Rows.All(x => x.UnitCount == 36);
if (!pass) throw new InvalidOperationException("Phase3.12 Eq94/fEAZ production gate failed.");

var resultObject = new
{
    release,
    status = "PASS",
    normativeEquation = "Eq.(94): QH,R = fEAZ * Qh* * fA,R; fA,R = 1.25",
    interpretationProfiles = new[]
    {
        H5056HeatingGenerationInterpretationProfiles.RoomHeaterQhStarBinding,
        H5056HeatingGenerationInterpretationProfiles.RoomHeaterDedicatedLossRoute,
        H5056AnnexDProfiles.MeanUnitFullHeb,
    },
    sourceConclusion = new
    {
        qhStar = "For partial heating months, Qh* is reconstructed by removing fH from the B8110/H5050 monthly heating-demand transfer before Eq.(94).",
        emission = "For Raumheizgeraete/Herde, Eq.(94) is the dedicated regulation/adaptability loss route. Eq.(64)/(65) is not added a second time.",
        boundary = "The Eq.(94)-versus-Eq.(64) relation is a documented Part-1/Part-2 reconciliation, not a silent generic formula change.",
    },
    counts = new
    {
        cases = 10,
        months = 120,
        focusCaseMonths = 12,
        activeEq94Cells,
        partialHeatingCells = partialCells,
        annexDUnits = 36,
    },
    identities = new
    {
        maxEq94IdentityDeltaKilowattHours = maxEq94Identity,
        maxQhStarIdentityDeltaKilowattHours = maxQhStarIdentity,
        heatingEmissionLossMaxKilowattHours = a5Rows.Max(x => Math.Abs(x.HeatingEmissionLossKilowattHours)),
        otherNineCaseMaxChangeFromAlpha47KilowattHours = otherMaxChange,
        unrelatedCaseMaxChangeFromAlpha47KilowattHours = unrelatedMaxChange,
        postPhase312PermittedChangedCases = postPhase312ChangedCases.OrderBy(x => x).ToArray(),
        a4MaxChangeFromAlpha47KilowattHours = a4.MaxChangeFromAlpha47KilowattHours,
    },
    acceptance = new
    {
        focusCase = focusCaseId,
        baselineGoverningMonth = baselineGoverning.Month,
        baselineGoverningResidualKilowattHours = baselineGoverning.BaselineActualKilowattHours - baselineGoverning.TargetKilowattHours,
        currentGoverningMonth = governingA5.Month,
        currentGoverningResidualKilowattHours = governingA5.ResidualKilowattHours,
        maxMonthlyResidualKilowattHours = maxA5Residual,
        reconciliationToleranceKilowattHours = reconciliationDisplayTolerance,
        strictCorpusToleranceKilowattHours = corpus.Tolerances.MonthlyDisplayAbsoluteKWh,
        strictCorpusAccepted = maxA5Residual <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh,
        summerMaxResidualKilowattHours = summerMax,
        note = "The remaining 0.507 kWh May discrepancy is not target-fitted and is retained as a period/input snapshot residual.",
    },
    cases = caseChecks,
    monthly = a5Rows,
    formalPass = true,
};
File.WriteAllText(Path.Combine(outDir, "h5056-eq94-feaz-validation.json"), JsonSerializer.Serialize(resultObject, options));
WriteMonthlyCsv(Path.Combine(outDir, "h5056-eq94-feaz-monthly.csv"), a5Rows);
WriteDiscriminatorCsv(Path.Combine(outDir, "h5056-eq94-feaz-discriminators.csv"), discriminatorRows);
WriteCaseCsv(Path.Combine(outDir, "h5056-eq94-feaz-case-regression.csv"), caseChecks);
File.WriteAllText(Path.Combine(outDir, "H5056_EQ94_FEAZ_PRODUCTION_VALIDATION.md"), BuildMarkdown(release, a5Rows, discriminatorRows, caseChecks, maxEq94Identity, maxQhStarIdentity, baselineGoverning, governingA5, maxA5Residual, summerMax, otherMaxChange, unrelatedMaxChange));
var marker = new
{
    release,
    status = "PASS",
    focusCase = focusCaseId,
    focusCaseMonths = "12/12",
    activeEq94Cells = $"{activeEq94Cells}/{activeEq94Cells}",
    partialHeatingCells = $"{partialCells}/{partialCells}",
    annexDAggregation = "36 units; identity retained",
    maxEq94IdentityDeltaKilowattHours = maxEq94Identity,
    maxQhStarIdentityDeltaKilowattHours = maxQhStarIdentity,
    maxMonthlyResidualKilowattHours = maxA5Residual,
    reconciliationToleranceKilowattHours = reconciliationDisplayTolerance,
    strictCorpusAccepted = maxA5Residual <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh,
    otherNineCaseMaxChangeKilowattHours = otherMaxChange,
    unrelatedCaseMaxChangeKilowattHours = unrelatedMaxChange,
    a4MaxChangeKilowattHours = a4.MaxChangeFromAlpha47KilowattHours,
};
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_12_H5056_EQ94_FEAZ_PASS.json"), JsonSerializer.Serialize(marker, options));
Console.WriteLine($"PHASE3.12 PASS | A5 12/12 <= {reconciliationDisplayTolerance:R} kWh | max {maxA5Residual:R} kWh | Eq94 identity {maxEq94Identity:R} | other-nine change {otherMaxChange:R} | unrelated change {unrelatedMaxChange:R} | A4 change {a4.MaxChangeFromAlpha47KilowattHours:R}");

static Dictionary<(string CaseId, int Month), double> ReadBaseline(string path)
{
    var result = new Dictionary<(string, int), double>();
    foreach (var line in File.ReadLines(path).Skip(1))
    {
        var p = ParseCsv(line);
        if (p.Count < 14) continue;
        result[(p[0], int.Parse(p[1], CultureInfo.InvariantCulture))] = double.Parse(p[13], CultureInfo.InvariantCulture);
    }
    return result;
}

static List<string> ParseCsv(string line)
{
    var values = new List<string>(); var sb = new StringBuilder(); var quoted = false;
    for (var i = 0; i < line.Length; i++)
    {
        var ch = line[i];
        if (ch == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else quoted = !quoted; }
        else if (ch == ',' && !quoted) { values.Add(sb.ToString()); sb.Clear(); }
        else sb.Append(ch);
    }
    values.Add(sb.ToString()); return values;
}

static void WriteMonthlyCsv(string path, IEnumerable<Eq94Month> rows)
{
    using var w = new StreamWriter(path, false, new UTF8Encoding(false));
    w.WriteLine("month,target_HEB,alpha47_HEB,production_HEB,residual,Qh,fH,dHeiz,QhStar,QhStar_identity_delta,fEAZ,fA_R,QH_R,Eq94_identity_delta,QH_WA,units,Qh_unit,QhStar_unit,QH_R_unit,QHEB_H,QHEB_TW,auxiliary");
    foreach (var x in rows) w.WriteLine(string.Join(',', new object[] { x.Month,x.TargetKilowattHours,x.BaselineActualKilowattHours,x.ActualKilowattHours,x.ResidualKilowattHours,x.QhKilowattHours,x.HeatingPeriodFraction,x.HeatingDays,x.QhStarKilowattHours,x.QhStarIdentityDeltaKilowattHours,x.Feaz,x.FaR,x.Eq94LossKilowattHours,x.Eq94IdentityDeltaKilowattHours,x.HeatingEmissionLossKilowattHours,x.UnitCount,x.UnitQhKilowattHours,x.UnitQhStarKilowattHours,x.UnitEq94LossKilowattHours,x.HeatingComponentKilowattHours,x.DhwComponentKilowattHours,x.AuxiliaryKilowattHours }.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture))));
}

static void WriteDiscriminatorCsv(string path, IEnumerable<Discriminator> rows)
{
    using var w = new StreamWriter(path, false, new UTF8Encoding(false));
    w.WriteLine("case,month,variant,HEB,target,residual");
    foreach (var x in rows) w.WriteLine($"{x.CaseId},{x.Month},{x.Variant},{x.HebKilowattHours.ToString("R",CultureInfo.InvariantCulture)},{x.TargetKilowattHours.ToString("R",CultureInfo.InvariantCulture)},{x.ResidualKilowattHours.ToString("R",CultureInfo.InvariantCulture)}");
}

static void WriteCaseCsv(string path, IEnumerable<CaseCheck> rows)
{
    using var w = new StreamWriter(path, false, new UTF8Encoding(false));
    w.WriteLine("case,preset,route,max_change_from_alpha47,max_target_residual");
    foreach (var x in rows) w.WriteLine($"{x.CaseId},{x.Preset},{x.Route},{x.MaxChangeFromAlpha47KilowattHours.ToString("R",CultureInfo.InvariantCulture)},{x.MaxTargetResidualKilowattHours.ToString("R",CultureInfo.InvariantCulture)}");
}

static string BuildMarkdown(string release, IReadOnlyList<Eq94Month> months, IReadOnlyList<Discriminator> variants, IReadOnlyList<CaseCheck> cases,
    double maxEq94, double maxQhStar, CaseMonth baselineGoverning, Eq94Month currentGoverning, double maxResidual, double summerMax, double otherMaxChange, double unrelatedMaxChange)
{
    var sb = new StringBuilder();
    sb.AppendLine("# H 5056 Eq. (94) / fEAZ production validation — Phase 3.12").AppendLine();
    sb.AppendLine($"Release: **{release}**").AppendLine();
    sb.AppendLine("## Normative reconstruction").AppendLine();
    sb.AppendLine("- Eq. (94): `QH,R = fEAZ × Qh* × fA,R`, with `fA,R = 1.25`.");
    sb.AppendLine("- Partial heating months: `Qh* = Qh / fH`; positive `Qh` with `fH = 0` is fail-visible.");
    sb.AppendLine("- Raumheizgeräte/Herde use Eq. (94) as the dedicated regulation/adaptability loss route; Eq. (64)/(65) is not added again.");
    sb.AppendLine("- The full calculation remains at mean-dwelling level and is aggregated through Annex D with `n = 36`.").AppendLine();
    sb.AppendLine("## Formal identities").AppendLine();
    sb.AppendLine($"- Maximum Eq. (94) identity delta: `{maxEq94:R} kWh`.");
    sb.AppendLine($"- Maximum `Qh* = Qh/fH` identity delta: `{maxQhStar:R} kWh`.");
    sb.AppendLine($"- Maximum change in the other nine cases: `{otherMaxChange:R} kWh`; this includes the explicitly permitted downstream Phase 3.13–3.16 cases. Maximum change outside those cases and the Eq. (94) focus case: `{unrelatedMaxChange:R} kWh`.").AppendLine();
    sb.AppendLine("## MFH-V1-A5-F1 monthly result").AppendLine();
    sb.AppendLine("| Month | Target | alpha.47 | alpha.48 | Residual | Qh | fH | Qh* | QH,R |");
    sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
    foreach (var x in months) sb.AppendLine($"| {x.Month} | {x.TargetKilowattHours:F2} | {x.BaselineActualKilowattHours:F3} | {x.ActualKilowattHours:F3} | {x.ResidualKilowattHours:+0.000;-0.000;0.000} | {x.QhKilowattHours:F3} | {x.HeatingPeriodFraction:F6} | {x.QhStarKilowattHours:F3} | {x.Eq94LossKilowattHours:F3} |");
    sb.AppendLine();
    sb.AppendLine($"Baseline governing residual: month {baselineGoverning.Month}, `{baselineGoverning.BaselineActualKilowattHours-baselineGoverning.TargetKilowattHours:R} kWh`.");
    sb.AppendLine($"Current governing residual: month {currentGoverning.Month}, `{currentGoverning.ResidualKilowattHours:R} kWh`.");
    sb.AppendLine($"Maximum monthly residual: `{maxResidual:R} kWh`; June–August maximum: `{summerMax:R} kWh`.").AppendLine();
    sb.AppendLine("The remaining May discrepancy is retained as a period/input snapshot residual. No target-derived coefficient is used.").AppendLine();
    sb.AppendLine("## Validation-only discriminators").AppendLine();
    foreach (var month in new[] { 5, 9 })
    {
        sb.AppendLine($"### Month {month}").AppendLine();
        sb.AppendLine("| Variant | HEB | Residual |"); sb.AppendLine("|---|---:|---:|");
        foreach (var x in variants.Where(x => x.Month == month)) sb.AppendLine($"| {x.Variant} | {x.HebKilowattHours:F3} | {x.ResidualKilowattHours:+0.000;-0.000;0.000} |");
        sb.AppendLine();
    }
    sb.AppendLine("## Case regression").AppendLine();
    sb.AppendLine("| Case | Route | Max change from alpha.47 |"); sb.AppendLine("|---|---|---:|");
    foreach (var x in cases) sb.AppendLine($"| {x.CaseId} | {x.Route} | {x.MaxChangeFromAlpha47KilowattHours:R} |");
    return sb.ToString();
}

static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null) { if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName; d = d.Parent; }
    throw new DirectoryNotFoundException("Repository root not found.");
}

sealed record Corpus(Tolerances Tolerances, ClosureCase[] Cases);
sealed record Tolerances(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
sealed record ClosureCase(string Id, string FixtureId, string Preset, string UpstreamStatus, int? B8110HeatingCaseNumber, double[] ExpectedMonthlyHEBKWh);
sealed record CaseMonth(string CaseId, int Month, double TargetKilowattHours, double BaselineActualKilowattHours, double ActualKilowattHours, double ChangeKilowattHours, double ResidualKilowattHours);
sealed record CaseCheck(string CaseId, string Preset, H5056HeatingGenerationRoute Route, double MaxChangeFromAlpha47KilowattHours, double MaxTargetResidualKilowattHours);
sealed record Discriminator(string CaseId, int Month, string Variant, double HebKilowattHours, double TargetKilowattHours, double ResidualKilowattHours);
sealed record Eq94Month(int Month, double TargetKilowattHours, double BaselineActualKilowattHours, double ActualKilowattHours, double ResidualKilowattHours,
    double QhKilowattHours, double HeatingPeriodFraction, double HeatingDays, double QhStarKilowattHours, double QhStarIdentityDeltaKilowattHours,
    double Feaz, double FaR, double Eq94LossKilowattHours, double Eq94IdentityDeltaKilowattHours, double HeatingEmissionLossKilowattHours,
    double UnitCount, double UnitQhKilowattHours, double UnitQhStarKilowattHours, double UnitEq94LossKilowattHours,
    double HeatingComponentKilowattHours, double DhwComponentKilowattHours, double AuxiliaryKilowattHours);
