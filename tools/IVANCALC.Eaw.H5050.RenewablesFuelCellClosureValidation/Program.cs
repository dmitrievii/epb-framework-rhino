using System.Globalization;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.69-phase3.33-renewables-fuel-cell-closure";
const double tolerance = 1e-8;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.31-3.33-renewables-fuel-cell");
Directory.CreateDirectory(outDir);

var cases = new[]
{
    new SpecialCase("34", "solar-thermal + wood-chip boiler", H5056HeatingDhwPreset.EfhSolarThermalWoodChip),
    new SpecialCase("35-without-storage", "PV without battery", H5056HeatingDhwPreset.EfhPvDirectElectric),
    new SpecialCase("35-with-storage", "PV with battery", H5056HeatingDhwPreset.EfhPvDirectElectricBattery),
    new SpecialCase("35-with-storage-and-solar-mandate", "PV/battery/Solargebot", H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate),
    new SpecialCase("35-monthly-conversion-factors", "PV/battery/Solargebot/monthly factors", H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion),
    new SpecialCase("fuel-cell", "hydrogen fuel cell + gas backup", H5056HeatingDhwPreset.EfhHydrogenFuelCell),
};

var branches = new List<BranchEvidence>();
var failures = new List<string>();
foreach (var c in cases)
foreach (var basis in new[] { ClimateBasis.Reference, ClimateBasis.Site })
{
    try
    {
        var run = Execute(root, c, basis);
        var zone = run.H5056HeatingDhw?.Zones.SingleOrDefault()
            ?? throw new InvalidOperationException("H 5056 zone result is absent.");
        var h5050 = run.H5050FinalEnergy ?? throw new InvalidOperationException("H 5050 result is absent.");
        Check(h5050.Scenarios.Count == 6, $"{c.Id}/{basis}: expected six H 5050 states, got {h5050.Scenarios.Count}.", failures);
        var isPvCase = c.Id.StartsWith("35", StringComparison.Ordinal);
        if (isPvCase)
            Check(h5050.Scenarios.All(x => !x.IsComplete), $"{c.Id}/{basis}: Phase-5.7 PV validation presets must remain source-open because the Part-2 Komp/Opt partition and/or battery dispatch are not source-closed.", failures);
        else
            Check(h5050.Scenarios.All(x => x.IsComplete), $"{c.Id}/{basis}: at least one non-PV H 5050 state is incomplete.", failures);
        Check(zone.ExecutionProfileId == H5056ExecutionProfiles.ReconciledProduction.ProfileId,
            $"{c.Id}/{basis}: unexpected H 5056 profile {zone.ExecutionProfileId}.", failures);

        var scenario = basis == ClimateBasis.Reference ? h5050.RealReferenceClimate : h5050.RealSiteClimate;
        if (scenario is null) throw new InvalidOperationException($"Real {basis} H 5050 state is absent.");
        var ledger = zone.Ledger;
        var pvFlow = scenario.Ledger.Flows.Where(x => x.IsExport && x.Use is
            H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration).ToArray();
        var hydrogenFlows = scenario.Ledger.Flows.Where(x => x.Carrier == H5050EnergyCarrier.Hydrogen && !x.IsExport).ToArray();
        var gasFlows = scenario.Ledger.Flows.Where(x => x.Carrier == H5050EnergyCarrier.GaseousFossil && !x.IsExport).ToArray();
        var chpFlows = scenario.Ledger.Flows.Where(x => x.Use == H5050EnergyUse.OnSiteGeneration && x.IsExport).ToArray();
        var expectedPvExport = ExpectedPvExport(scenario.Ledger);

        branches.Add(new BranchEvidence(
            c.Id, c.Description, basis.ToString(), zone.Preset.ToString(), h5050.Scenarios.Count,
            h5050.Scenarios.Count(x => x.IsComplete), zone.AnnualHeatingEnergyDemandKilowattHours,
            ledger.SolarThermalYieldHeating.AnnualSum, ledger.SolarThermalYieldDhw.AnnualSum,
            ledger.PhotovoltaicGrossYield.AnnualSum, scenario.PhotovoltaicAllocation?.NetPhotovoltaicTotal.AnnualSum ?? 0.0,
            ledger.GenerationFinalEnergySolidBiogenicHeating.AnnualSum + ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum,
            ledger.GenerationFinalEnergyHydrogenHeating.AnnualSum + ledger.GenerationFinalEnergyHydrogenDhw.AnnualSum,
            ledger.GenerationFinalEnergyGaseousHeating.AnnualSum + ledger.GenerationFinalEnergyGaseousDhw.AnnualSum,
            ledger.ChpElectricalYield.AnnualSum, ledger.ElectricalStoragePresent,
            ledger.ElectricalStorageParametersSourceClosed, ledger.RenewableRouteProfileId,
            ledger.RenewableRouteSourceNote, pvFlow.Sum(x => x.EnergyKilowattHours.AnnualSum),
            hydrogenFlows.Sum(x => x.EnergyKilowattHours.AnnualSum), gasFlows.Sum(x => x.EnergyKilowattHours.AnnualSum),
            chpFlows.Sum(x => x.EnergyKilowattHours.AnnualSum), scenario.PhotovoltaicExportKilowattHoursPerYear,
            expectedPvExport, scenario.FinalEnergyKilowattHoursPerSquareMetreYear,
            scenario.PrimaryEnergyKilowattHoursPerSquareMetreYear,
            scenario.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,
            scenario.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear,
            scenario.CarbonDioxideEquivalentKilogramsPerSquareMetreYear,
            scenario.CompletenessNote));

        Check(Math.Abs(scenario.PhotovoltaicExportKilowattHoursPerYear - expectedPvExport) <= tolerance,
            $"{c.Id}/{basis}: PV export identity differs by {Math.Abs(scenario.PhotovoltaicExportKilowattHoursPerYear - expectedPvExport):G17} kWh.", failures);

        if (c.Id == "34")
        {
            Check(ledger.SolarThermalYieldHeating.AnnualSum + ledger.SolarThermalYieldDhw.AnnualSum > 0.0,
                $"34/{basis}: solar thermal yield is not positive.", failures);
            Check(ledger.GenerationFinalEnergySolidBiogenicHeating.AnnualSum + ledger.GenerationFinalEnergySolidBiogenicDhw.AnnualSum > 0.0,
                $"34/{basis}: wood-chip carrier is not positive.", failures);
            Check(ledger.RenewableRouteProfileId == H5056RenewableSpecialRoutes.SolarInterpretationProfileId,
                $"34/{basis}: wrong solar interpretation profile.", failures);
        }
        else if (c.Id.StartsWith("35", StringComparison.Ordinal))
        {
            Check(ledger.PhotovoltaicGrossYield.AnnualSum > 0.0, $"{c.Id}/{basis}: PV gross yield is not positive.", failures);
            Check(pvFlow.Length >= 1 && pvFlow.Length <= 3, $"{c.Id}/{basis}: expected one-to-three Phase-5.7 typed H 5050 PV partition flows, got {pvFlow.Length}.", failures);
            Check(scenario.PhotovoltaicAllocation is not null, $"{c.Id}/{basis}: Phase-5.7 PV allocation result is absent.", failures);
            Check(scenario.Ledger.Flows.All(x => x.Use != H5050EnergyUse.PhotovoltaicGeneration), $"{c.Id}/{basis}: legacy aggregate PV flow leaked into production ledger.", failures);
            Check(ledger.RenewableRouteProfileId == H5056RenewableSpecialRoutes.PvInterpretationProfileId,
                $"{c.Id}/{basis}: wrong PV interpretation profile.", failures);
            var storageExpected = c.Id != "35-without-storage";
            Check(ledger.ElectricalStoragePresent == storageExpected, $"{c.Id}/{basis}: storage-presence flag mismatch.", failures);
            if (storageExpected)
                Check(!ledger.ElectricalStorageParametersSourceClosed,
                    $"{c.Id}/{basis}: battery parameters were incorrectly promoted to source-closed.", failures);
        }
        else if (c.Id == "fuel-cell")
        {
            Check(ledger.GenerationFinalEnergyHydrogenHeating.AnnualSum + ledger.GenerationFinalEnergyHydrogenDhw.AnnualSum > 0.0,
                $"fuel-cell/{basis}: hydrogen input is not positive.", failures);
            Check(ledger.GenerationFinalEnergyGaseousHeating.AnnualSum + ledger.GenerationFinalEnergyGaseousDhw.AnnualSum >= 0.0,
                $"fuel-cell/{basis}: backup gas is invalid.", failures);
            Check(ledger.ChpElectricalYield.AnnualSum > 0.0, $"fuel-cell/{basis}: CHP electrical yield is not positive.", failures);
            Check(hydrogenFlows.Length > 0, $"fuel-cell/{basis}: H 5050 hydrogen carrier flow is absent.", failures);
            Check(chpFlows.Length > 0, $"fuel-cell/{basis}: H 5050 CHP electrical-yield flow is absent.", failures);
            Check(ledger.RenewableRouteProfileId == H5056RenewableSpecialRoutes.FuelCellInterpretationProfileId,
                $"fuel-cell/{basis}: wrong fuel-cell interpretation profile.", failures);
        }
    }
    catch (Exception ex)
    {
        failures.Add($"{c.Id}/{basis}: {ex.GetType().Name}: {ex.Message}");
    }
}

foreach (var basis in new[] { "Reference", "Site" })
{
    var pv = branches.Where(x => x.Climate == basis && x.Id.StartsWith("35", StringComparison.Ordinal)).ToArray();
    if (pv.Length != 4) { failures.Add($"{basis}: expected four PV branches, got {pv.Length}."); continue; }
    var noStorage = pv.Single(x => x.Id == "35-without-storage");
    foreach (var x in pv.Skip(1))
        Check(Math.Abs(x.AnnualHeatingEnergyDemand - noStorage.AnnualHeatingEnergyDemand) <= tolerance,
            $"{basis}: H 5056 HEB changed between PV variants ({x.Id}).", failures);
    var mandate = pv.Single(x => x.Id == "35-with-storage-and-solar-mandate");
    var monthly = pv.Single(x => x.Id == "35-monthly-conversion-factors");
    var expectedRatio = 6.44 / 5.00;
    Check(Math.Abs(mandate.PvGrossYield / noStorage.PvGrossYield - expectedRatio) <= tolerance,
        $"{basis}: Solargebot PV ratio is not 6.44/5.00.", failures);
    Check(Math.Abs(monthly.PvGrossYield - mandate.PvGrossYield) <= tolerance,
        $"{basis}: monthly-factor variant changed PV generation.", failures);
}

var monthlyProfile = H5050MonthlyConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity);
Check(!H5050MonthlyConversionFactorCatalog.SourceInputsClosed, "Monthly conversion-factor source gap was incorrectly promoted to closed.", failures);
Check(monthlyProfile.Source.Contains(H5050MonthlyConversionFactorCatalog.ProfileId, StringComparison.Ordinal),
    "Monthly conversion-factor profile ID is absent.", failures);
var hydrogenFactors = H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Hydrogen);
Check(Math.Abs(hydrogenFactors.PrimaryTotal - 1.0) <= tolerance && Math.Abs(hydrogenFactors.PrimaryNonRenewable) <= tolerance
      && Math.Abs(hydrogenFactors.PrimaryRenewable - 1.0) <= tolerance && Math.Abs(hydrogenFactors.CarbonDioxideEquivalentGramsPerKilowattHour) <= tolerance,
    "Hydrogen conversion-factor row is not 1/0/1/0.", failures);

var targetLookupHits = ScanProductionTargets(root);
Check(targetLookupHits.Length == 0, $"Production target lookup hits: {string.Join(", ", targetLookupHits)}", failures);
var passed = failures.Count == 0 && branches.Count == 12;
var summary = new Summary(cases.Length, branches.Count, branches.Sum(x => x.ScenarioCount), branches.Sum(x => x.CompleteScenarioCount),
    targetLookupHits.Length, failures.Count, H5050MonthlyConversionFactorCatalog.SourceInputsClosed,
    "Battery capacity/efficiency/dispatch and twelve monthly factor rows remain explicit source gaps; no H 5050-2 target is used.");
var report = new Report("1.0", release, DateTimeOffset.UtcNow, passed, summary, branches, failures,
    new[]
    {
        "Phase 3.31: H 5056-1 Eq. (160)-(177), Tables 47-51/67, solar thermal plus wood-chip carrier route.",
        "Phase 3.32: H 5056-1 Eq. (197)-(222), 5.00/6.44 kW S45 PV, H 5050 allocation/export, battery and monthly-factor source-gap isolation.",
        "Phase 3.33: H 5056-1 Table 68/Eq. (328),(330),(332), hydrogen/gas split and CHP electricity-yield transfer."
    });
var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
File.WriteAllText(Path.Combine(outDir, "h5050-phase3.31-3.33-results.json"), JsonSerializer.Serialize(report, options), new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "h5050-phase3.31-3.33-carrier-comparison.csv"), branches);
WriteClosureReport(Path.Combine(outDir, "H5050_PHASE3_31_33_RENEWABLES_FUEL_CELL_CLOSURE.md"), report);
WriteIssueRegister(Path.Combine(outDir, "H5050_PHASE3_31_33_SOURCE_ISSUE_REGISTER.md"));
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_31_33_RENEWABLES_FUEL_CELL_PASS.json"),
    JsonSerializer.Serialize(new { schemaVersion = "1.0", release, passed, summary, failures, claimBoundary = summary.ClaimBoundary }, options),
    new UTF8Encoding(false));

Console.WriteLine($"SUMMARY | cases={summary.Cases}; branches={summary.Branches}; scenarios={summary.Scenarios}; complete={summary.CompleteScenarios}; targetLookups={summary.ProductionTargetLookupHits}; failures={summary.Failures}; passed={passed}");
foreach (var f in failures) Console.Error.WriteLine("FAIL | " + f);
if (!passed) Environment.ExitCode = 1;

static EawOrchestrationResult Execute(string root, SpecialCase c, ClimateBasis basis)
{
    var project = LoadProject(root);
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(
        project, basis, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, c.Preset, $"Phase 3.31-3.33 {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

static EawProject LoadProject(string root)
{
    var path = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", "B8110_6_2_EFH_V2", "heating-3.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(path));
    if (project.Location.CadastralCommunityNumber.HasValue) return project;
    var repository = new At2025ClimateDataRepository();
    var matches = repository.FindLocationsByName(project.Location.Municipality)
        .Where(x => project.Location.ElevationMetres >= x.ElevationMinimumMetres && project.Location.ElevationMetres <= x.ElevationMaximumMetres).ToArray();
    if (matches.Length != 1) throw new InvalidOperationException($"Location resolution matches={matches.Length}.");
    return project with { Location = project.Location with { CadastralCommunityNumber = matches[0].CadastralCommunityNumber } };
}

static double ExpectedPvExport(H5050EnergyCarrierLedger ledger)
{
    if (ledger.PhotovoltaicMaximumCoverageFraction is not { } xmax) return 0.0;
    var total = 0.0;
    for (var month = 0; month < 12; month++)
    {
        var demand = ledger.Flows.Where(x => !x.IsExport && x.Use != H5050EnergyUse.Humidification)
            .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month]));
        var pv = ledger.Flows.Where(x => x.IsExport && x.Use is
                H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration or H5050EnergyUse.PhotovoltaicOptimizationGeneration)
            .Sum(x => Math.Max(0.0, x.EnergyKilowattHours[month]));
        var net = Math.Min(pv, demand * xmax);
        total += 0.80 * Math.Max(0.0, pv - net);
    }
    return total;
}

static void Check(bool condition, string message, List<string> failures) { if (!condition) failures.Add(message); }

static string[] ScanProductionTargets(string root)
{
    var tokens = new[] { "validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025", "h5050-2-numerical-closure-corpus", "PEBn.ern.,SK", "PEBern.,SK" };
    return new[] { Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5050_1"), Path.Combine(root, "src", "IVANCALC.Eaw.Orchestration") }
        .SelectMany(x => Directory.EnumerateFiles(x, "*.cs", SearchOption.AllDirectories))
        .Where(x => tokens.Any(t => File.ReadAllText(x).Contains(t, StringComparison.OrdinalIgnoreCase)))
        .Select(x => Path.GetRelativePath(root, x)).ToArray();
}

static void WriteCsv(string path, IEnumerable<BranchEvidence> branches)
{
    var b = new StringBuilder("Id,Description,Climate,ScenarioCount,CompleteScenarioCount,HEB,SolarHeating,SolarDhw,PvGross,PvUsable,SolidBiogenic,Hydrogen,NaturalGas,ChpElectricity,StoragePresent,StorageParametersSourceClosed,PvLedgerFlow,HydrogenLedgerFlow,GasLedgerFlow,ChpLedgerFlow,PvExport,ExpectedPvExport,EEB,PEB,PEBnr,PEBr,CO2,RouteProfile,SourceNote\n");
    foreach (var x in branches)
        b.AppendLine(string.Join(',', Csv(x.Id), Csv(x.Description), x.Climate, x.ScenarioCount, x.CompleteScenarioCount,
            R(x.AnnualHeatingEnergyDemand), R(x.SolarThermalHeating), R(x.SolarThermalDhw), R(x.PvGrossYield), R(x.PvUsableYield),
            R(x.SolidBiogenicFinalEnergy), R(x.HydrogenFinalEnergy), R(x.NaturalGasFinalEnergy), R(x.ChpElectricalYield),
            x.StoragePresent.ToString().ToLowerInvariant(), x.StorageParametersSourceClosed.ToString().ToLowerInvariant(),
            R(x.PvLedgerFlow), R(x.HydrogenLedgerFlow), R(x.GasLedgerFlow), R(x.ChpLedgerFlow), R(x.PvExport), R(x.ExpectedPvExport),
            R(x.Eeb), R(x.Peb), R(x.PebNonRenewable), R(x.PebRenewable), R(x.Co2), Csv(x.RouteProfile), Csv(x.SourceNote)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteClosureReport(string path, Report report)
{
    var b = new StringBuilder();
    b.AppendLine("# Phase 3.31-3.33 - renewable and fuel-cell closure\n");
    b.AppendLine($"Release: **{report.Release}**\n");
    b.AppendLine("## Formal gate\n");
    b.AppendLine($"- result: `{(report.Passed ? "PASS" : "FAIL")}`;");
    b.AppendLine($"- special cases: `{report.Summary.Cases}/6`;");
    b.AppendLine($"- reference/site branches: `{report.Summary.Branches}/12`;");
    b.AppendLine($"- six-state scenarios: `{report.Summary.CompleteScenarios}/{report.Summary.Scenarios}`;");
    b.AppendLine($"- production H 5050-2 target lookups: `{report.Summary.ProductionTargetLookupHits}`;");
    b.AppendLine($"- validation failures: `{report.Summary.Failures}`.\n");
    b.AppendLine("## Claim boundary\n");
    b.AppendLine(report.Summary.ClaimBoundary + "\n");
    b.AppendLine("| Case | Climate | HEB kWh | Solar kWh | PV gross kWh | H2 kWh | Gas kWh | CHP el. kWh | PV export kWh | Storage source closed |");
    b.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|");
    foreach (var x in report.Branches)
        b.AppendLine($"| `{x.Id}` | {x.Climate} | {x.AnnualHeatingEnergyDemand:F6} | {(x.SolarThermalHeating+x.SolarThermalDhw):F6} | {x.PvGrossYield:F6} | {x.HydrogenFinalEnergy:F6} | {x.NaturalGasFinalEnergy:F6} | {x.ChpElectricalYield:F6} | {x.PvExport:F6} | {(x.StorageParametersSourceClosed ? "yes" : "no")} |");
    if (report.Failures.Count > 0) { b.AppendLine("\n## Failures\n"); foreach (var x in report.Failures) b.AppendLine("- " + x); }
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteIssueRegister(string path)
{
    var text = """
# Phase 3.31-3.33 source issue register

## Classified source dependencies

1. **Combination 34 collector-pipe row** - H 5056-2 Table 49 does not print a dedicated collector-pipe insulation/emission row. The route uses the named `0.20 W/(m K)` reconciliation and exposes it in the interpretation profile; it is not fitted to Part-2 outputs.
2. **Combination 35 electrical storage** - H 5056-2 states only that a storage system is present. No capacity, charge/discharge efficiency, standing loss, power limit or dispatch rule is supplied by the provided H 5056-1/H 5056-2 corpus. The binary presence is retained, storage parameters remain `SourceClosed=false`, and no battery benefit is invented.
3. **Combination 35 monthly conversion factors** - H 5050-1 defines monthly aggregation equations, while the supplied standards and OIB-Richtlinie 6:2025 factor table do not provide twelve monthly rows. The typed resolver therefore exposes a source-open annual-row fallback and cannot be promoted to strict monthly-factor numerical acceptance.

## Closed implementation routes

- Solar-thermal gross/net yield, pipe losses, heating-first allocation and wood-chip carrier mapping.
- PV 5.00/6.44 kW S45 generation, H 5050 import offset and 80% residual export.
- Hydrogen fuel-cell input, natural-gas backup, CHP electricity co-product and independent hydrogen conversion-factor row.

No H 5050-2 validation target is read by production code.
""";
    File.WriteAllText(path, text, new UTF8Encoding(false));
}

static string Csv(string x) => "\"" + x.Replace("\"", "\"\"") + "\"";
static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);
static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null) { if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName; d = d.Parent; }
    throw new DirectoryNotFoundException();
}

sealed record SpecialCase(string Id, string Description, H5056HeatingDhwPreset Preset);
sealed record BranchEvidence(
    string Id, string Description, string Climate, string Preset, int ScenarioCount, int CompleteScenarioCount,
    double AnnualHeatingEnergyDemand, double SolarThermalHeating, double SolarThermalDhw, double PvGrossYield,
    double PvUsableYield, double SolidBiogenicFinalEnergy, double HydrogenFinalEnergy, double NaturalGasFinalEnergy,
    double ChpElectricalYield, bool StoragePresent, bool StorageParametersSourceClosed, string RouteProfile,
    string SourceNote, double PvLedgerFlow, double HydrogenLedgerFlow, double GasLedgerFlow, double ChpLedgerFlow,
    double PvExport, double ExpectedPvExport, double Eeb, double Peb, double PebNonRenewable, double PebRenewable,
    double Co2, string CompletenessNote);
sealed record Summary(int Cases, int Branches, int Scenarios, int CompleteScenarios, int ProductionTargetLookupHits,
    int Failures, bool MonthlyFactorSourceInputsClosed, string ClaimBoundary);
sealed record Report(string SchemaVersion, string Release, DateTimeOffset GeneratedUtc, bool Passed, Summary Summary,
    IReadOnlyList<BranchEvidence> Branches, IReadOnlyList<string> Failures, IReadOnlyList<string> ClosedRoutes);
