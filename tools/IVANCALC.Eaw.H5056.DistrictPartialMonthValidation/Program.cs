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

const string release = "0.6.0-alpha.51-phase3.15-district-partial-production";
const double identityTolerance = 1e-9;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.15-h5056-district-partial");
var legacyCsv = args.Length > 2 ? Path.GetFullPath(args[2]) : Path.Combine(outDir, "legacy-pre2025-pipe-row-replay.csv");
Directory.CreateDirectory(outDir);

var legacy = LoadResiduals(legacyCsv);
var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
using var doc = JsonDocument.Parse(File.ReadAllText(corpusPath));
var selected = new[] { "EFH-V2-A3-F1", "MFH-V2.1-A2-F1" };
var cases = doc.RootElement.GetProperty("cases").EnumerateArray()
    .Where(x => selected.Contains(x.GetProperty("id").GetString(), StringComparer.Ordinal))
    .OrderBy(x => x.GetProperty("id").GetString(), StringComparer.Ordinal).ToArray();

var rows = new List<Row>();
var maxEq5 = 0.0;
var maxEq234 = 0.0;
var maxEq121 = 0.0;
var monthDays = new[] { 31d, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

foreach (var c in cases)
{
    var id = c.GetProperty("id").GetString()!;
    var fixture = c.GetProperty("fixtureId").GetString()!;
    var hcase = c.GetProperty("b8110HeatingCaseNumber").GetInt32();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.GetProperty("preset").GetString()!);
    var targets = c.GetProperty("expectedMonthlyHEBKWh").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", fixture, $"heating-{hcase}.json")));
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.15 district partial-month") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var z = calc.H5056HeatingDhw?.Zones.Single() ?? throw new InvalidOperationException($"{id}: missing H5056 zone");
    var b = calc.MonthlyDemand?.Zones.Single() ?? throw new InvalidOperationException($"{id}: missing monthly demand");
    var dist = z.HeatingDistribution ?? throw new InvalidOperationException($"{id}: missing heating-distribution diagnostics");
    var gen = z.HeatingGeneration ?? throw new InvalidOperationException($"{id}: missing generation diagnostics");
    var lt = calc.Transmission!.Zones.Single().TotalTransmissionConductanceHeatingWattsPerKelvin;
    var lv = calc.Ventilation!.Zones.Single().TotalConductanceHeating;

    if (dist.InterpretationProfile != H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling)
        throw new InvalidOperationException($"{id}: wrong Eq.(5) profile {dist.InterpretationProfile}");

    for (var i = 0; i < 12; i++)
    {
        var m = dist.Months[i];
        var eq5 = m.HeatingLimitTemperatureCelsius is null ? 0.0 : H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(
            m.HeatingLimitTemperatureCelsius.Value, m.MonthlyOutdoorTemperatureCelsius, m.NormalOutdoorTemperatureCelsius);
        var eq5Delta = Math.Abs((m.HeatingCircuitLoad ?? 0.0) - eq5);
        maxEq5 = Math.Max(maxEq5, eq5Delta);

        var load = m.HeatingCircuitLoad ?? 0.0;
        var flow = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load, 1.3, 70.0, 20.0, 20.0);
        var ret = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load, 1.3, 55.0, 20.0, 20.0);
        var mean = H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(flow, ret);
        var eq234Delta = Math.Max(Math.Abs((m.FlowTemperatureCelsius ?? flow) - flow),
            Math.Max(Math.Abs((m.ReturnTemperatureCelsius ?? ret) - ret), Math.Abs(m.MeanHeatingCircuitTemperatureCelsius - mean)));
        maxEq234 = Math.Max(maxEq234, eq234Delta);

        var gm = gen.Months[i];
        var expectedSecondary = 0.02 * gm.RequiredCombinedKilowattHours;
        var eq121Delta = Math.Abs(gm.SecondaryHeatExchangerLossKilowattHours - expectedSecondary);
        maxEq121 = Math.Max(maxEq121, eq121Delta);

        var theoreticalDesignEnergy = (lt + lv[i]) * 1e-3 * (20.0 - m.NormalOutdoorTemperatureCelsius) * 24.0 * monthDays[i];
        var demandEquivalentLoad = theoreticalDesignEnergy > 0 ? Math.Max(0.0, b.HeatingDemand[i] / theoreticalDesignEnergy) : 0.0;
        var demandEquivalentMean = MeanTemperature(demandEquivalentLoad);
        var dividedByFhLoad = m.HeatingPeriodFraction > 1e-12 ? load / m.HeatingPeriodFraction : double.NaN;
        var dividedByFhMean = double.IsFinite(dividedByFhLoad) ? MeanTemperature(dividedByFhLoad) : double.NaN;
        var legacyDelta = legacy.TryGetValue((id, i + 1), out var old) ? old.Delta : double.NaN;
        var partial = b.HeatingDemand[i] > 1e-12 && m.HeatingPeriodFraction < 1.0 - 1e-12;
        var classification = !partial ? "NOT_PARTIAL_MONTH" :
            m.HeatingPeriodFraction <= 1e-12 && load <= 1e-12
                ? "H5050_POSITIVE_FH_ZERO_EQ5_ZERO_SOURCE_GAP"
                : load <= 1e-12
                    ? "FH_POSITIVE_EQ5_ZERO_PRINTED_BRANCH"
                    : "FH_PARTIAL_EQ5_POSITIVE_PRINTED_BRANCH";

        rows.Add(new Row(id, i + 1, targets[i], z.HeatingEnergyDemandKilowattHours[i], z.HeatingEnergyDemandKilowattHours[i] - targets[i],
            old.Actual, legacyDelta, b.HeatingDemand[i], m.HeatingPeriodFraction, m.HeatingDays,
            m.MonthlyOutdoorTemperatureCelsius, m.HeatingLimitTemperatureCelsius ?? double.NaN, load,
            m.FlowTemperatureCelsius ?? double.NaN, m.ReturnTemperatureCelsius ?? double.NaN, m.MeanHeatingCircuitTemperatureCelsius,
            m.TotalDistributionLossKilowattHours, gm.RequiredCombinedKilowattHours, gm.SecondaryHeatExchangerLossKilowattHours,
            eq5Delta, eq234Delta, eq121Delta, demandEquivalentLoad, demandEquivalentMean, dividedByFhLoad, dividedByFhMean,
            m.SourceStatus.ToString(), classification));
    }
}

var sourceFiles = new[] {
    Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5056_1", "H5056DhwLossCatalog.cs"),
    Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5056_1", "H5056HeatingDistributionCatalog.cs") };
var productionRow020 = sourceFiles.All(p => File.ReadAllText(p).Contains("H5056PipeInsulationRatio.ThreeThirds => 0.20,"));
var productionHas024 = sourceFiles.Any(p => File.ReadAllText(p).Contains("H5056PipeInsulationRatio.ThreeThirds => 0.24,"));
var productionSource = File.ReadAllText(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5056_1", "H5056FullSystemCalculator.cs"));
var noTargetLookup = !productionSource.Contains("expectedMonthlyHEB", StringComparison.OrdinalIgnoreCase)
    && !productionSource.Contains("validation/H5056_2", StringComparison.OrdinalIgnoreCase);
var partialRows = rows.Where(x => x.Classification != "NOT_PARTIAL_MONTH").ToArray();
var zeroHeatingLegacyMax = rows.Where(x => x.Qh <= 1e-12).GroupBy(x => x.Case)
    .ToDictionary(g => g.Key, g => g.Max(x => Math.Abs(x.Legacy024Delta)));
var formalPass = rows.Count == 24 && maxEq5 <= identityTolerance && maxEq234 <= identityTolerance && maxEq121 <= identityTolerance
    && productionRow020 && !productionHas024 && noTargetLookup && partialRows.Length == 6;

var report = new
{
    schemaVersion = "AT2025-H5056-Phase3.15-v1",
    release,
    formalPass,
    normativeBasis = "H 5056-1:2025 Eq.(2)-(6), Eq.(59)-(63), Eq.(66)-(70), Eq.(121), Tables 2-3 and 25-28; H 5056-2:2025 EFH Ausstattung 3 and MFH Ausstattung 2.",
    productionInterpretation = H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling,
    conclusion = "Eq.(5) is source-exact with calendar-month mean theta_e and Eq.(6) theta_ed. fH is not an Eq.(5) input. No heating-day mean outdoor temperature, division by fH or useful-demand minimum is printed. The pre-2025 0.24 pipe-row replay is isolated from this conclusion.",
    claimBoundary = "The Eq.(2)-(6) and district-secondary Eq.(121) implementation is closed. Remaining published-vector differences are not used to alter production. The EFH fH=0/Qh>0 cells expose a cross-standard source gap; the MFH fH>0/Eq5=0 cells follow the printed Eq.(5) branch. A common target-derived partial-month correction is rejected.",
    summary = new
    {
        cases = "2/2",
        monthlyCells = "24/24",
        partialCells = partialRows.Length,
        maxEq5IdentityDelta = maxEq5,
        maxEq234IdentityDelta = maxEq234,
        maxEq121IdentityDelta = maxEq121,
        productionPipeRow = "0.20 W/(m K)",
        validationOnlyLegacyPipeRow = "0.24 W/(m K)",
        zeroHeatingLegacyMaxResidualByCase = zeroHeatingLegacyMax,
        strictHebAccepted = rows.All(x => Math.Abs(x.ProductionDelta) <= 0.011)
    },
    rows
};
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
File.WriteAllText(Path.Combine(outDir, "h5056-district-partial-validation.json"), JsonSerializer.Serialize(report, jsonOptions) + Environment.NewLine, new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "h5056-district-partial-monthly.csv"), rows);
WriteMarkdown(Path.Combine(outDir, "H5056_DISTRICT_PARTIAL_MONTH_VALIDATION.md"), rows, maxEq5, maxEq234, maxEq121, zeroHeatingLegacyMax, formalPass);
WriteIssueRegister(Path.Combine(outDir, "H5056_DISTRICT_PARTIAL_SOURCE_ISSUE_REGISTER.md"), rows);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_15_H5056_DISTRICT_PARTIAL_PASS.json"),
    JsonSerializer.Serialize(new { schemaVersion = "AT2025-H5056-Phase3.15-Formal-v1", release, generatedUtc = DateTimeOffset.UtcNow,
        formalPass, sourceExactCells = "24/24", partialCells = partialRows.Length, maxEq5IdentityDelta = maxEq5,
        maxEq234IdentityDelta = maxEq234, maxEq121IdentityDelta = maxEq121, productionPipeRow020 = productionRow020,
        productionHasLegacy024 = productionHas024, targetLookupUsed = !noTargetLookup, strictHebAccepted = false }, jsonOptions) + Environment.NewLine,
    new UTF8Encoding(false));

Console.WriteLine($"District partial source route: {rows.Count}/24; partial cells {partialRows.Length}; Eq5/Eq234/Eq121 max {maxEq5:R}/{maxEq234:R}/{maxEq121:R}");
Console.WriteLine($"Production pipe row 0.20: {productionRow020}; legacy 0.24 in production: {productionHas024}");
Console.WriteLine(formalPass ? "FORMAL PHASE3.15 H5056 DISTRICT PARTIAL PASS" : "FORMAL PHASE3.15 H5056 DISTRICT PARTIAL FAIL");
Environment.ExitCode = formalPass ? 0 : 1;

static double MeanTemperature(double load)
{
    var f = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load, 1.3, 70.0, 20.0, 20.0);
    var r = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(load, 1.3, 55.0, 20.0, 20.0);
    return H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(f, r);
}
static Dictionary<(string Case,int Month),(double Actual,double Delta)> LoadResiduals(string path)
{
    if (!File.Exists(path)) throw new FileNotFoundException("Legacy replay CSV is required", path);
    var d = new Dictionary<(string,int),(double,double)>();
    foreach (var line in File.ReadLines(path).Skip(1))
    {
        var a=line.Split(','); if(a.Length<5) continue;
        d[(a[0].Trim('"'), int.Parse(a[1],CultureInfo.InvariantCulture))] =
            (double.Parse(a[3],CultureInfo.InvariantCulture), double.Parse(a[4],CultureInfo.InvariantCulture));
    }
    return d;
}
static string F(double x) => double.IsFinite(x) ? x.ToString("0.###############",CultureInfo.InvariantCulture) : "";
static void WriteCsv(string path, IEnumerable<Row> rows)
{
    var b=new StringBuilder("case,month,target,production,production_delta,legacy_024,legacy_024_delta,Qh,fH,dHeiz,theta_e,theta_ed,phi_eq5,theta_flow,theta_return,theta_mean,QH_WV,Qkom_star,QWT_secondary,eq5_delta,eq234_delta,eq121_delta,demand_equivalent_phi,demand_equivalent_theta_mean,phi_div_fH,theta_mean_div_fH,source_status,classification\n");
    foreach(var x in rows) b.AppendLine(string.Join(',',x.Case,x.Month,F(x.Target),F(x.Production),F(x.ProductionDelta),F(x.Legacy024),F(x.Legacy024Delta),F(x.Qh),F(x.Fh),F(x.DHeiz),F(x.ThetaE),F(x.ThetaEd),F(x.PhiEq5),F(x.ThetaFlow),F(x.ThetaReturn),F(x.ThetaMean),F(x.QhWv),F(x.QkomStar),F(x.QwtSecondary),F(x.Eq5Delta),F(x.Eq234Delta),F(x.Eq121Delta),F(x.DemandEquivalentPhi),F(x.DemandEquivalentThetaMean),F(x.PhiDivFh),F(x.ThetaMeanDivFh),x.SourceStatus,x.Classification));
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteMarkdown(string path,List<Row> rows,double e5,double e234,double e121,IReadOnlyDictionary<string,double> zero,bool pass)
{
    var b=new StringBuilder(); b.AppendLine("# H 5056 district-heating partial-month semantics — Phase 3.15\n");
    b.AppendLine($"- source-route gate: **{(pass?"PASS":"FAIL")}**");
    b.AppendLine($"- Eq. (5) identity max delta: **{e5:R}**");
    b.AppendLine($"- Eq. (2)–(4) identity max delta: **{e234:R} °C**");
    b.AppendLine($"- Eq. (121) identity max delta: **{e121:R} kWh**");
    b.AppendLine("- production Table 27 row: **0.20 W/(m·K)**");
    b.AppendLine("- validation-only edition discriminator: **0.24 W/(m·K)**\n");
    b.AppendLine("## Normative resolution\n");
    b.AppendLine("Eq. (5) uses the calendar-month mean outdoor temperature `θe` from B 8110-5 and the heating-limit temperature `θed` from Eq. (6). `fH` is calculated separately by Eq. (60)–(63) and is not an input to Eq. (5). H 5056-1 does not specify division of `φHT` by `fH`, a heating-day mean outdoor temperature, or a minimum load derived from `Qh`. Production therefore retains the literal Eq. (2)–(6) route.\n");
    b.AppendLine("## Partial cells after isolating the pipe-edition snapshot\n");
    b.AppendLine("| Case | Month | Qh | fH | θe | θed | φHT | production Δ | legacy-0.24 Δ | classification |");
    b.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---|");
    foreach(var x in rows.Where(x=>x.Classification!="NOT_PARTIAL_MONTH"))
        b.AppendLine($"| {x.Case} | {x.Month} | {x.Qh:0.######} | {x.Fh:0.######} | {x.ThetaE:0.###} | {x.ThetaEd:0.######} | {x.PhiEq5:0.######} | {x.ProductionDelta:0.######} | {x.Legacy024Delta:0.######} | {x.Classification} |");
    b.AppendLine("\n## Validation-only discriminators\n");
    b.AppendLine("| Case | Month | φ Eq.(5) | θH,m Eq.(2)–(6) | φ from Qh/design energy | corresponding θH,m | φ/fH | corresponding θH,m |");
    b.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
    foreach(var x in rows.Where(x=>x.Classification!="NOT_PARTIAL_MONTH"))
        b.AppendLine($"| {x.Case} | {x.Month} | {x.PhiEq5:0.######} | {x.ThetaMean:0.######} | {x.DemandEquivalentPhi:0.######} | {x.DemandEquivalentThetaMean:0.######} | {(double.IsFinite(x.PhiDivFh)?x.PhiDivFh.ToString("0.######",CultureInfo.InvariantCulture):"—")} | {(double.IsFinite(x.ThetaMeanDivFh)?x.ThetaMeanDivFh.ToString("0.######",CultureInfo.InvariantCulture):"—")} |");
    b.AppendLine("\nThe two alternatives are evidence-only. Neither is prescribed by H 5056-1, and neither is enabled in production. In particular, division by `fH` is undefined in the EFH April/October cells and therefore cannot be a complete common rule.\n");
    b.AppendLine("## Separation of effects\n");
    foreach(var kv in zero) b.AppendLine($"- `{kv.Key}`: maximum May–September residual in the isolated legacy-0.24 replay = **{kv.Value:0.######} kWh**.");
    b.AppendLine("\nThe near-closure of zero-heating months proves the separate pre-2025 pipe-row snapshot. The remaining partial-cell differences are not resolved by a source-prescribed alternative formula. In EFH April/October, H 5050 reports positive useful heating while H 5056 gives `fH=0` and Eq. (5) gives `φHT=0`; this is a cross-standard source gap. In MFH April/October, `fH>0` but Eq. (5) still gives `φHT=0` because `θe>θed`; that is the printed branch, not an implementation omission.\n");
    b.AppendLine("## Claim boundary\n");
    b.AppendLine("The production equations are not changed to fit H 5056-2 targets. The Eq. (2)–(6) circuit-temperature route and Eq. (121) district-secondary loss are closed. The remaining published-vector differences are retained as validation-generator partial-month snapshot residuals pending clarification from the standard authors.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteIssueRegister(string path,List<Row> rows)
{
    var efh=rows.Where(x=>x.Case=="EFH-V2-A3-F1"&&x.Classification!="NOT_PARTIAL_MONTH").ToArray();
    var mfh=rows.Where(x=>x.Case=="MFH-V2.1-A2-F1"&&x.Classification!="NOT_PARTIAL_MONTH").ToArray();
    var b=new StringBuilder("# H 5056 district partial-month source issue register\n\n");
    b.AppendLine("## H5056-SRC-2025-05 — Eq. (5) partial-month cross-standard state\n");
    b.AppendLine("H 5056-1 prints a complete Eq. (5) using monthly `θe` and Eq. (6) `θed`, while Eq. (59) delegates the heated-month decision to H 5050 and Eq. (60)–(63) independently calculate `fH`. No rule connects `fH` back into Eq. (5).\n");
    b.AppendLine($"- EFH affected cells: {string.Join(", ",efh.Select(x=>$"M{x.Month}: Qh={x.Qh:0.######}, fH={x.Fh:0.######}, phi={x.PhiEq5:0.######}"))}");
    b.AppendLine($"- MFH affected cells: {string.Join(", ",mfh.Select(x=>$"M{x.Month}: Qh={x.Qh:0.######}, fH={x.Fh:0.######}, phi={x.PhiEq5:0.######}"))}\n");
    b.AppendLine("**Status:** source-exact production route closed; validation-generator partial-month snapshot unresolved. No target-derived compatibility formula is enabled.\n");
    b.AppendLine("## H5056-CONFLICT-2025-02 — pre-2025 3/3 pipe row\n");
    b.AppendLine("The H 5056-2 validation vectors are independently consistent with the former `0.24 W/(m·K)` 3/3-insulation row in zero-heating months, while H 5056-1:2025 prints `0.20 W/(m·K)`. This remains a proven edition-snapshot conflict and is not merged with the partial-month issue.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
record Row(string Case,int Month,double Target,double Production,double ProductionDelta,double Legacy024,double Legacy024Delta,double Qh,double Fh,double DHeiz,double ThetaE,double ThetaEd,double PhiEq5,double ThetaFlow,double ThetaReturn,double ThetaMean,double QhWv,double QkomStar,double QwtSecondary,double Eq5Delta,double Eq234Delta,double Eq121Delta,double DemandEquivalentPhi,double DemandEquivalentThetaMean,double PhiDivFh,double ThetaMeanDivFh,string SourceStatus,string Classification);
