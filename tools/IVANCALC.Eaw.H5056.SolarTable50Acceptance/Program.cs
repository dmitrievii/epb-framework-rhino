using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.83-phase5.5-h5056-solar-thermal-balance-auxiliary";
const double displayToleranceKWh = 0.00501;
const double annualSpecificTolerance = 0.00501;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase5.5-h5056-solar-thermal-balance-auxiliary", "table50-compatibility");
Directory.CreateDirectory(outDir);

var fixturePath = Path.Combine(root, "validation", "H5056_2_2025", "phase5_5", "h5056-2-table50-solar-validation.json");
using var fixtureDoc = JsonDocument.Parse(File.ReadAllText(fixturePath));
var fixture = fixtureDoc.RootElement;
if (!fixture.GetProperty("validationOnly").GetBoolean() || !fixture.GetProperty("productionLookupForbidden").GetBoolean())
    throw new InvalidOperationException("Table-50 fixture must remain validation-only and production-lookup-forbidden.");

var expected = fixture.GetProperty("vectors").EnumerateArray()
    .ToDictionary(x => x.GetProperty("semanticCase").GetString()!, x => new ExpectedVector(
        x.GetProperty("fall").GetInt32(),
        x.GetProperty("semanticCase").GetString()!,
        x.GetProperty("monthlyHEBKWh").EnumerateArray().Select(v => v.GetDouble()).ToArray(),
        x.GetProperty("annualSpecificHEBKWhM2a").GetDouble()), StringComparer.Ordinal);

var results = new List<CaseResult>();
foreach (var (semantic, basis) in new[] { ("REAL_REFERENCE", ClimateBasis.Reference), ("REAL_SITE", ClimateBasis.Site) })
{
    var exp = expected[semantic];
    var run = Execute(root, basis);
    var zone = run.H5056HeatingDhw?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException($"{semantic}: H 5056 zone result is absent.");
    var actual = zone.HeatingEnergyDemandKilowattHours.ToArray();
    var months = new MonthResult[12];
    var passed = 0;
    for (var i = 0; i < 12; i++)
    {
        var delta = actual[i] - exp.Monthly[i];
        var cellPass = Math.Abs(delta) <= displayToleranceKWh;
        if (cellPass) passed++;
        months[i] = new MonthResult(i + 1, exp.Monthly[i], actual[i], delta, cellPass);
    }
    var annual = actual.Sum() / 192.0;
    var annualDelta = annual - exp.AnnualSpecific;
    results.Add(new CaseResult(exp.Fall, semantic, basis.ToString(), passed, months.Max(x => Math.Abs(x.Delta)), annual, exp.AnnualSpecific, annualDelta,
        passed == 12 && Math.Abs(annualDelta) <= annualSpecificTolerance, zone.Readiness.SourceInputsClosed, zone.Ledger.RenewableRouteProfileId, months));
}

// MAX_REFERENCE is preserved and checked for immutable-vector integrity here. Its end-to-end
// materialization belongs to the final Phase-5.10 H5056 compatibility matrix, not to this source-repair phase.
var maxRef = expected["MAX_REFERENCE"];
var maxRaw = maxRef.Monthly.Sum();
var maxAggregationPass = Math.Abs(maxRaw / 192.0 - maxRef.AnnualSpecific) <= annualSpecificTolerance;
var all24 = results.Sum(x => x.MonthlyCellsPassed);
var compatibilityPass = results.All(x => x.CompatibilityPass);
var report = new
{
    schemaVersion = "1.0",
    release,
    standard = "ÖNORM H 5056-2:2025-10 Table 50",
    compatibilityPass,
    realReferenceAndSiteMonthlyCellsPassed = all24,
    realReferenceAndSiteMonthlyCellsTotal = 24,
    maxReferenceVectorIntegrity = new { maxRef.Fall, maxRef.Semantic, rawMonthlySumKWh = maxRaw, maxRef.AnnualSpecific, pass = maxAggregationPass },
    claimBoundary = "This is a strict validation-only compatibility gate. Failure does not authorize target-fitting. Phase 5.5 source correctness is certified separately; MAX_REFERENCE end-to-end execution remains Phase 5.10.",
    cases = results
};
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
File.WriteAllText(Path.Combine(outDir, "H5056_TABLE50_SOLAR_COMPATIBILITY.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "H5056_TABLE50_SOLAR_COMPATIBILITY.csv"), results);
Console.WriteLine($"TABLE50 SOLAR COMPATIBILITY | cells={all24}/24 | cases={results.Count(x => x.CompatibilityPass)}/2 | MAX_REFERENCE vector integrity={(maxAggregationPass ? "PASS" : "FAIL")} | compatibility={(compatibilityPass ? "PASS" : "FAIL")}");
foreach (var c in results)
    Console.WriteLine($"{c.Semantic}: cells={c.MonthlyCellsPassed}/12, max|delta|={c.MaxAbsDeltaKWh:R} kWh, annual delta={c.AnnualSpecificDelta:R} kWh/(m2a), sourceClosed={c.SourceInputsClosed}");
return compatibilityPass && maxAggregationPass ? 0 : 1;

static EawOrchestrationResult Execute(string root, ClimateBasis basis)
{
    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", "B8110_6_2_EFH_V2", "heating-3.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    if (!project.Location.CadastralCommunityNumber.HasValue)
    {
        var repo = new At2025ClimateDataRepository();
        var matches = repo.FindLocationsByName(project.Location.Municipality)
            .Where(x => project.Location.ElevationMetres >= x.ElevationMinimumMetres && project.Location.ElevationMetres <= x.ElevationMaximumMetres).ToArray();
        if (matches.Length != 1) throw new InvalidOperationException($"Location resolution matches={matches.Length}.");
        project = project with { Location = project.Location with { CadastralCommunityNumber = matches[0].CadastralCommunityNumber } };
    }
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(
        project, basis, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.EfhSolarThermalWoodChip, $"Phase 5.5 Table50 {basis}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

static void WriteCsv(string path, IEnumerable<CaseResult> cases)
{
    var b = new StringBuilder("fall,semantic,basis,month,expected_kWh,actual_kWh,delta_kWh,pass\n");
    foreach (var c in cases)
    foreach (var m in c.Months)
        b.AppendLine(string.Join(',', c.Fall, c.Semantic, c.Basis, m.Month, F(m.Expected), F(m.Actual), F(m.Delta), m.Pass ? "true" : "false"));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static string F(double x) => x.ToString("R", CultureInfo.InvariantCulture);
static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        if (File.Exists(Path.Combine(d.FullName, "Directory.Build.props"))) return d.FullName;
        d = d.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}

sealed record ExpectedVector(int Fall, string Semantic, double[] Monthly, double AnnualSpecific);
sealed record MonthResult(int Month, double Expected, double Actual, double Delta, bool Pass);
sealed record CaseResult(int Fall, string Semantic, string Basis, int MonthlyCellsPassed, double MaxAbsDeltaKWh,
    double AnnualSpecificActual, double AnnualSpecificExpected, double AnnualSpecificDelta, bool CompatibilityPass,
    bool SourceInputsClosed, string RenewableRouteProfileId, MonthResult[] Months);
