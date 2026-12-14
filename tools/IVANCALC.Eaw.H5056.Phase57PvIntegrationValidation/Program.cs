using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
const double tol = 1e-7;
var cases = new[]
{
    ("no-battery", H5056HeatingDhwPreset.EfhPvDirectElectric, 0.60, false, false),
    ("battery", H5056HeatingDhwPreset.EfhPvDirectElectricBattery, 0.70, true, false),
    ("battery-solargebot", H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate, 0.70, true, true),
    ("battery-solargebot-monthly", H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion, 0.70, true, true),
};
var results = new Dictionary<(string Id, ClimateBasis Basis), H5050ScenarioResult>();
var zones = new Dictionary<(string Id, ClimateBasis Basis), H5056ZoneHeatingDhwSystemResult>();

foreach (var c in cases)
foreach (var basis in new[] { ClimateBasis.Reference, ClimateBasis.Site })
{
    var run = Execute(root, c.Item2, basis);
    var zone = run.H5056HeatingDhw?.Zones.Single() ?? throw new Exception($"{c.Item1}/{basis}: H5056 absent");
    var h5050 = run.H5050FinalEnergy ?? throw new Exception($"{c.Item1}/{basis}: H5050 absent");
    if (h5050.Scenarios.Count != 6) throw new Exception($"{c.Item1}/{basis}: scenarios={h5050.Scenarios.Count}");
    var scenario = basis == ClimateBasis.Reference ? h5050.RealReferenceClimate! : h5050.RealSiteClimate!;
    var pv = scenario.PhotovoltaicAllocation ?? throw new Exception($"{c.Item1}/{basis}: PV allocation absent");
    Near($"{c.Item1}/{basis}/xmax", pv.MaximumCoverageFraction, c.Item3, tol);
    True($"{c.Item1}/{basis}/battery", pv.ElectricalStoragePresent == c.Item4);
    True($"{c.Item1}/{basis}/battery-dispatch-zero", pv.StorageCharge.AnnualSum == 0 && pv.StorageDischarge.AnnualSum == 0);
    if (c.Item4) True($"{c.Item1}/{basis}/battery-source-open", !pv.BatteryDispatchSourceClosed);
    Near($"{c.Item1}/{basis}/gross-sum", pv.GrossTotal.AnnualSum,
        pv.GrossSolargebot.AnnualSum + pv.GrossCompensation.AnnualSum + pv.GrossOptimization.AnnualSum, tol);
    Near($"{c.Item1}/{basis}/H5056-H5050-gross", zone.Ledger.PhotovoltaicGrossYield.AnnualSum, pv.GrossTotal.AnnualSum, tol);
    True($"{c.Item1}/{basis}/usable-not-false-zero", zone.Ledger.PhotovoltaicUsableYield is null);
    True($"{c.Item1}/{basis}/no-legacy-pv", scenario.Ledger.Flows.All(x => x.Use != H5050EnergyUse.PhotovoltaicGeneration));
    True($"{c.Item1}/{basis}/pv-source-open", !scenario.IsComplete);
    True($"{c.Item1}/{basis}/storage-positive", zone.Ledger.DhwStorageLosses.AnnualSum > 800.0);
    Near($"{c.Item1}/{basis}/storage-annual", zone.Ledger.DhwStorageLosses.AnnualSum, 857.0279970006179, 1e-6);
    for (var m = 0; m < 12; m++)
    {
        var gross = pv.GrossTotal[m];
        var net = pv.NetPhotovoltaicTotal[m];
        if (net > pv.MaximumCoverableDemand[m] + tol || net > gross + tol) throw new Exception($"{c.Item1}/{basis}/m{m+1}: xmax/net violation");
        Near($"{c.Item1}/{basis}/m{m+1}/export", pv.Export[m], 0.8 * Math.Max(0, gross-net), tol);
    }
    if (c.Item5) True($"{c.Item1}/{basis}/solargebot-positive", pv.GrossSolargebot.AnnualSum > 0);
    else Near($"{c.Item1}/{basis}/solargebot-zero", pv.GrossSolargebot.AnnualSum, 0, tol);
    results[(c.Item1,basis)] = scenario;
    zones[(c.Item1,basis)] = zone;
}

foreach (var basis in new[] { ClimateBasis.Reference, ClimateBasis.Site })
{
    var noBat = results[("no-battery",basis)];
    var bat = results[("battery",basis)];
    var mandate = results[("battery-solargebot",basis)];
    var monthly = results[("battery-solargebot-monthly",basis)];
    var z0 = zones[("no-battery",basis)];
    foreach (var id in cases.Select(x => x.Item1).Skip(1))
        Near($"{basis}/{id}/HEB-invariant", zones[(id,basis)].AnnualHeatingEnergyDemandKilowattHours, z0.AnnualHeatingEnergyDemandKilowattHours, tol);
    True($"{basis}/battery-xmax-benefit", bat.FinalEnergyKilowattHoursPerSquareMetreYear < noBat.FinalEnergyKilowattHoursPerSquareMetreYear);
    True($"{basis}/solargebot-path1-benefit", mandate.FinalEnergyKilowattHoursPerSquareMetreYear < bat.FinalEnergyKilowattHoursPerSquareMetreYear);
    Near($"{basis}/solargebot-path2-invariant", mandate.CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear,
        bat.CompensationOnlyFinalEnergyKilowattHoursPerSquareMetreYear, 1e-7);
    Near($"{basis}/monthly-pv-gross-invariant", monthly.PhotovoltaicAllocation!.GrossTotal.AnnualSum,
        mandate.PhotovoltaicAllocation!.GrossTotal.AnnualSum, tol);
}

Console.WriteLine("PHASE 5.7 PV END-TO-END INTEGRATION PASS: 4 presets x 2 climates; 48 H5050 states materialized; source gaps retained fail-closed.");

static EawOrchestrationResult Execute(string root, H5056HeatingDhwPreset preset, ClimateBasis basis)
{
    var project = LoadProject(root);
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(
        project, basis, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase 5.7 PV integration") },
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
static void Near(string id, double a, double e, double t) { if (Math.Abs(a-e)>t) throw new Exception($"{id}: {a:G17} != {e:G17}"); Console.WriteLine($"PASS {id}: {a:G12}"); }
static void True(string id, bool v) { if (!v) throw new Exception(id); Console.WriteLine("PASS " + id); }
static string FindRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null) { if (File.Exists(Path.Combine(d.FullName,"Phase57.All.sln"))) return d.FullName; d=d.Parent; }
    throw new DirectoryNotFoundException("Phase57.All.sln root not found.");
}
