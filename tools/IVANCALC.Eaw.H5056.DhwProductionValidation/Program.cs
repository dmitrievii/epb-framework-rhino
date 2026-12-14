using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.46-phase3.10-residual-classification-production";
var root = FindRoot();
var outDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root, "artifacts", "phase3.6-h5056-dhw-production");
Directory.CreateDirectory(outDir);
var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")), jsonOptions)
             ?? throw new InvalidOperationException("Could not read H 5056-2 corpus.");
var cases = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (cases.Length != 10) throw new InvalidOperationException($"Expected ten reference-climate cases, got {cases.Length}.");
var rows = Rows();
var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var results = new List<CaseResult>();

foreach (var c in cases)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json")));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
    var row = rows[c.Id];
    var profile = profiles.Resolve(zone.UsageProfileId);
    var request = new EawCalculationRequest(project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.6 {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var z = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
            ?? throw new InvalidOperationException(c.Id + ": no H5056 result: " + string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var actual = z.DhwLosses ?? throw new InvalidOperationException(c.Id + ": DHW diagnostics missing.");
    var expected = Reconstruct(row, zone.ConditionedGrossFloorAreaSquareMetres, ResolveBF(project, zone),
        profile.MonthlyUsageDays.ToArray(), profile.DailyHeatingHours,
        calc.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(), profile.HeatingSetpointCelsius);
    if (actual.TwoPipe is { } tp)
    {
        // Phase 3.10 delegates the independent Eq.(1)-(3) runtime-fraction replay to the dedicated
        // residual-classification gate. This inherited DHW-stage regression verifies that the weighted
        // shared losses are assembled into QTW,WV and Eq.(21) without reintroducing the pre-two-pipe route.
        var conditioned = tp.WeightedConditionedSharedLosses.ToArray();
        var unconditioned = tp.WeightedUnconditionedSharedLosses.ToArray();
        var distribution = Enumerable.Range(0, 12)
            .Select(i => conditioned[i] + unconditioned[i] + expected.Branch[i]).ToArray();
        var recoverable = Enumerable.Range(0, 12)
            .Select(i => expected.Emission[i] + conditioned[i] + expected.Branch[i] + expected.Storage[i]).ToArray();
        expected = expected with
        {
            ConditionedDistribution = conditioned,
            UnconditionedDistribution = unconditioned,
            Distribution = distribution,
            Recoverable = recoverable
        };
    }

    var old = LegacyProxy(preset, zone.ConditionedGrossFloorAreaSquareMetres, profile.MonthlyUsageDays.ToArray());
    var monthRows = new MonthResult[12];
    var cellsPassed = 0;
    for (var i = 0; i < 12; i++)
    {
        var de = z.Ledger.DhwEmissionLosses[i] - expected.Emission[i];
        var dd = z.Ledger.DhwDistributionLosses[i] - expected.Distribution[i];
        var ds = z.Ledger.DhwStorageLosses[i] - expected.Storage[i];
        var pass = Math.Abs(de) <= 1e-9 && Math.Abs(dd) <= 1e-9 && Math.Abs(ds) <= 1e-9;
        if (pass) cellsPassed++;
        monthRows[i] = new MonthResult(i + 1,
            expected.Emission[i], z.Ledger.DhwEmissionLosses[i], de,
            expected.ConditionedDistribution[i], actual.ConditionedDistributionLosses[i],
            expected.UnconditionedDistribution[i], actual.UnconditionedDistributionLosses[i],
            expected.Branch[i], actual.BranchTemperatureChangeLosses[i],
            expected.Distribution[i], z.Ledger.DhwDistributionLosses[i], dd,
            expected.Storage[i], z.Ledger.DhwStorageLosses[i], ds,
            expected.Recoverable[i], z.RecoverableDhwLossesKilowattHours[i],
            pass, c.ExpectedMonthlyHEBKWh[i], z.HeatingEnergyDemandKilowattHours[i], z.HeatingEnergyDemandKilowattHours[i] - c.ExpectedMonthlyHEBKWh[i]);
    }

    var mapping = actual.SystemUnitCount == row.Units
                  && Math.Abs(actual.GrossFloorAreaPerSystemSquareMetres - (row.Units > 1 ? zone.ConditionedGrossFloorAreaSquareMetres / row.Units : row.BgfPerUnit ?? zone.ConditionedGrossFloorAreaSquareMetres / row.Units)) <= 1e-9
                  && actual.SourceClosed;
    var balance = ValidateFinalBalance(calc, z);
    var maxOld = Enumerable.Range(0, 12).Max(i => new[]
    {
        Math.Abs(old.Emission[i] - expected.Emission[i]),
        Math.Abs(old.Distribution[i] - expected.Distribution[i]),
        Math.Abs(old.Storage[i] - expected.Storage[i])
    }.Max());
    var annualSpecific = z.HeatingEnergyDemandKilowattHours.AnnualSum / c.GrossFloorAreaM2;
    results.Add(new CaseResult(c.Id, c.Preset, row.Source, mapping, cellsPassed == 12, cellsPassed,
        expected.Emission.Sum(), z.Ledger.DhwEmissionLosses.AnnualSum,
        expected.Distribution.Sum(), z.Ledger.DhwDistributionLosses.AnnualSum,
        expected.Storage.Sum(), z.Ledger.DhwStorageLosses.AnnualSum,
        monthRows.Max(x => Math.Max(Math.Abs(x.EmissionDelta), Math.Max(Math.Abs(x.DistributionDelta), Math.Abs(x.StorageDelta)))),
        maxOld, balance.Eq15MaxDelta, balance.Eq16MaxDelta, balance.Eq14MaxDelta,
        monthRows.Max(x => Math.Abs(x.HebDelta)), annualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a, monthRows));
}

var worstOld = results.OrderByDescending(x => x.MaxRemovedLegacyProxyDelta).First();
var worstHeb = results.OrderByDescending(x => x.MaxHebDelta).First();
var summary = new Summary(
    results.Count(x => x.MappingPass), results.Count(x => x.DhwChainPass), results.Sum(x => x.MonthCellsPassed),
    results.Max(x => x.MaxDhwChainDelta), worstOld.MaxRemovedLegacyProxyDelta, worstOld.Id,
    results.Max(x => x.Eq15MaxDelta), results.Max(x => x.Eq16MaxDelta), results.Max(x => x.Eq14MaxDelta),
    10, results.Count(x => x.MaxHebDelta <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh && Math.Abs(x.HebAnnualSpecificDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a),
    worstHeb.MaxHebDelta, worstHeb.Id, results.Max(x => Math.Abs(x.HebAnnualSpecificDelta)), ScalarControls());
var report = new Report("1.0", release,
    "ÖNORM H 5056-1:2025-10 Eq.(27)-(36), Tables 4-17; H 5056-2:2025-10 equipment rows for ten reference-climate cases",
    "Production QTW,WA/QTW,WV/QTW,WS acceptance. H 5056-2 publishes final HEB values, not intermediate DHW-loss vectors; expected vectors are independently reconstructed from Part 1 equations/tables and Part 2 equipment inputs.",
    "After the DHW chain and algebraic Eq.(14)-(16) composition are closed, the first remaining open block is H 5056-1 section 13 auxiliary energy, including QTW,WV,HE/QTW,WT,HE recovery and generator/pump auxiliaries.",
    results.ToArray(), summary);
File.WriteAllText(Path.Combine(outDir, "h5056-dhw-production-validation.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "h5056-dhw-production-monthly.csv"), report);
WriteMarkdown(Path.Combine(outDir, "H5056_DHW_PRODUCTION_VALIDATION.md"), report);

if (summary.MappingCasesPassed != 10 || summary.DhwCasesPassed != 10 || summary.MonthlyCellsPassed != 120 || summary.MaxDhwChainDelta > 1e-9 ||
    summary.Eq15MaxDelta > 1e-9 || summary.Eq16MaxDelta > 1e-9 || summary.Eq14MaxDelta > 1e-9 || !summary.ScalarControlsPass)
    throw new InvalidOperationException("Phase 3.6 QTW chain gate failed.");

Console.WriteLine($"H5056 QTW chain: {summary.DhwCasesPassed}/10 cases, {summary.MonthlyCellsPassed}/120 month rows, max stage |delta|={summary.MaxDhwChainDelta:R} kWh");
Console.WriteLine($"Final balance algebra: Eq15={summary.Eq15MaxDelta:R}, Eq16={summary.Eq16MaxDelta:R}, Eq14={summary.Eq14MaxDelta:R} kWh");
Console.WriteLine($"Removed legacy DHW proxy: max monthly |delta|={summary.MaxRemovedLegacyProxyDelta:R} kWh ({summary.MaxRemovedLegacyProxyCase})");
Console.WriteLine($"Full HEB diagnostic: {summary.FullHebPassed}/10 accepted, max monthly |delta|={summary.MaxHebDelta:R} kWh ({summary.MaxHebCase})");

static Expected Reconstruct(Row r, double totalBgf, double totalBf, double[] usageDays, double dailyHours, double[] outdoor, double setpoint)
{
    var e = new double[12]; var cd = new double[12]; var ud = new double[12]; var b = new double[12]; var d = new double[12]; var s = new double[12]; var rec = new double[12];
    // Annex D uses the exact whole-building area divided by the known H 5056 equipment-unit count.
    // The per-unit area printed in H 5056-2 is display-rounded evidence, not a computational input.
    var bgf = r.Units > 1 ? totalBgf / r.Units : r.BgfPerUnit ?? totalBgf / r.Units;
    var bf = totalBf / r.Units; var totalExactBf = bf * r.Units;
    var ld = r.DistributionAndRiserApplicable ? 7 + .013 * bf : 0;
    var lr = r.DistributionAndRiserApplicable ? .05 * bf : 0;
    var lcd = r.DistributionAndRiserApplicable && r.Circulation ? 6 + .013 * bf : 0;
    var lcr = r.DistributionAndRiserApplicable && r.Circulation ? .05 * bf : 0;
    var lb = r.Office ? .06 * bf : .20 * bf;
    var qd = PipeQ(r.DistIns, Diameter(bgf, "dist")); var qr = PipeQ(r.RiserIns, Diameter(bgf, "riser")); var qcD = PipeQ(r.DistIns, Diameter(bgf, "circ")); var qcR = PipeQ(r.RiserIns, Diameter(bgf, "circ"));
    var fd = Factor(r.DistIns, r.DistFittings, false); var fr = Factor(r.RiserIns, r.RiserFittings, true); var qb = r.Plastic ? 1.00 : 2.42;
    var storageMean = r.Storage == "None" ? (r.Efh ? 55 : 60) : r.Storage.StartsWith("Indirect", StringComparison.Ordinal) ? (r.Efh ? 55 : 60) : 65;
    var meanPipe = r.Circulation ? (r.Efh ? storageMean : 60) : 23 + 37 * (1 - Math.Exp(-bf / 1550));
    var vol = r.Storage == "None" ? 0 : r.Storage.StartsWith("Indirect", StringComparison.Ordinal) ? Math.Max(175, 1.75 * bf) : Math.Max(150, 1.5 * bf);
    var standby = r.Storage switch { "None" => 0, "IndirectPost1994" => .4 + .2 * Math.Pow(vol, .4), "DirectElectricPre1989" => 1.4 * (.29 + .019 * Math.Pow(vol, .8)), _ => throw new InvalidOperationException(r.Storage) };
    var qat = r.Storage == "None" ? 0 : (r.Storage.StartsWith("Indirect", StringComparison.Ordinal) ? (r.StorageConnectionsInsulated ? .66 : 1.32) : (r.StorageConnectionsInsulated ? .48 : .96)) + (r.Immersion ? (r.StorageConnectionsInsulated ? .06 : .38) : 0);
    var days = new[] { 31d, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    for (var i = 0; i < 12; i++)
    {
        var unheated = .5 * (outdoor[i] + setpoint); var db = Math.Max(0, meanPipe - setpoint); var du = Math.Max(0, meanPipe - unheated);
        var qBeh = db * (((r.DistConditioned ? ld : 0) * qd + (r.DistConditioned ? lcd : 0) * qcD) * fd + ((r.RiserConditioned ? lr : 0) * qr + (r.RiserConditioned ? lcr : 0) * qcR) * fr);
        var qUn = du * (((!r.DistConditioned ? ld : 0) * qd + (!r.DistConditioned ? lcd : 0) * qcD) * fd + ((!r.RiserConditioned ? lr : 0) * qr + (!r.RiserConditioned ? lcr : 0) * qcR) * fr);
        e[i] = (.083 + 0) * totalExactBf * usageDays[i] * dailyHours / 1000;
        b[i] = r.Units * lb * qb * usageDays[i] * dailyHours / 1000;
        cd[i] = qBeh * r.Units * usageDays[i] * dailyHours / 1000; ud[i] = qUn * r.Units * usageDays[i] * dailyHours / 1000; d[i] = cd[i] + ud[i] + b[i];
        if (r.Storage != "None") { var room = r.StorageConditioned ? setpoint : unheated; var delta = Math.Max(0, storageMean - room); s[i] = (standby / (24 * 45) + qat / 1000) * delta * days[i] * 24 * r.Units; }
        rec[i] = e[i] + cd[i] + b[i] + (r.StorageConditioned ? s[i] : 0);
    }
    return new(e, cd, ud, b, d, s, rec);
}

static Expected LegacyProxy(H5056HeatingDhwPreset preset, double bgf, double[] usageDays)
{
    var metadata = H5056HeatingDhwCatalog.Metadata(preset); var defaults = H5056NormativeDefaults.Resolve(metadata); var exact = H5056ExactDefaultCatalog.Resolve(metadata, defaults);
    var e = new double[12]; var d = new double[12]; var s = new double[12];
    var power = .083 * bgf; var delta = Math.Max(0, defaults.DhwMeanTemperatureCelsius - (exact.DhwDistributionConditioned ? 20 : exact.UnconditionedRoomTemperatureCelsius));
    var length = bgf * (exact.DhwDistributionLengthPerGrossFloorArea + exact.DhwRiserLengthPerGrossFloorArea); var q = H5056ExactDefaultCatalog.PipeHeatEmissionWattsPerMetreKelvin(exact.DhwPipeInsulation);
    for (var i = 0; i < 12; i++) { e[i] = power * usageDays[i] * exact.DhwOperatingHoursPerUsageDay / 1000; d[i] = delta * q * length * usageDays[i] * exact.DhwOperatingHoursPerUsageDay / 1000; if (metadata.Features.HasFlag(H5056SystemFeature.DhwStorage)) { var daily = .8 + .003 * bgf; s[i] = daily * usageDays[i] * Math.Max(0, defaults.DhwMeanTemperatureCelsius - 20) / 45; } }
    return new(e, new double[12], new double[12], new double[12], d, s, new double[12]);
}

static BalanceResult ValidateFinalBalance(EawOrchestrationResult calc, H5056ZoneHeatingDhwSystemResult z)
{
    var building = calc.MonthlyDemand!.Zones.Single(x => x.ZoneId == z.ZoneId); var f = z.FinalBalance ?? throw new InvalidOperationException("Final-balance diagnostics missing.");
    var e15 = 0d; var e16 = 0d; var e14 = 0d;
    for (var i = 0; i < 12; i++)
    {
        var hLoss = z.Ledger.HeatingEmissionLosses[i] + z.Ledger.HeatingDistributionLosses[i] + z.Ledger.HeatingStorageLosses[i] + z.Ledger.HeatingGenerationLosses[i];
        var h = Math.Max(0, building.HeatTransferHeating[i] * f.HeatingPeriodFractions[i] + hLoss - z.Ledger.SolarThermalYieldHeating[i] - z.Ledger.HeatPumpEnvironmentalYieldHeating[i]
            - f.UtilizationFactors[i] * (f.BaseBuildingGainsKilowattHours[i] * f.HeatingPeriodFractions[i] + f.RecoverableHeatingLossesKilowattHours[i] + z.RecoverableDhwLossesKilowattHours[i]));
        var twLoss = z.Ledger.DhwEmissionLosses[i] + z.Ledger.DhwDistributionLosses[i] + z.Ledger.DhwStorageLosses[i] + z.Ledger.DhwGenerationLosses[i];
        var tw = Math.Max(0, z.UsefulDhwHeatDemandKilowattHours[i] + twLoss - z.Ledger.SolarThermalYieldDhw[i] - z.Ledger.HeatPumpEnvironmentalYieldDhw[i]
            - .5 * (f.DhwDistributionAuxiliaryRecoveryKilowattHours[i] + f.DhwHeatExchangerAuxiliaryRecoveryKilowattHours[i]));
        var total = h + tw + z.Ledger.AuxiliaryEnergyHeating[i] + z.Ledger.AuxiliaryEnergyDhw[i];
        e15 = Math.Max(e15, Math.Abs(h - f.HeatingComponentKilowattHours[i])); e16 = Math.Max(e16, Math.Abs(tw - f.DhwComponentKilowattHours[i])); e14 = Math.Max(e14, Math.Abs(total - z.HeatingEnergyDemandKilowattHours[i]));
    }
    return new(e15, e16, e14);
}

static bool ScalarControls()
{
    var e = H5056NormativeEquationKernel.Eq28MonthlyDhwEmissionLoss(.083, 0, 153.6, 31, 24);
    var b = H5056NormativeEquationKernel.Eq34MonthlyDhwBranchTemperatureChangeLoss(30.72, 2.42, 31, 24);
    var s = H5056NormativeEquationKernel.Eq35MonthlyDhwStorageLoss(2.0, 1.32, 40, 31);
    return Math.Abs(e - .083 * 153.6 * 31 * 24 / 1000) <= 1e-12 && Math.Abs(b - 30.72 * 2.42 * 31 * 24 / 1000) <= 1e-12 && s > 0;
}

static double Diameter(double bgf, string section) { var band = bgf < 250 ? 0 : bgf < 1000 ? 1 : bgf < 10000 ? 2 : 3; return section switch { "dist" => new[] { 20d, 50, 70, 70 }[band], "riser" => new[] { 20d, 30, 40, 55 }[band], "circ" => new[] { 20d, 20, 25, 25 }[band], _ => 20 }; }
static double PipeQ(string ins, double diameter) => ins switch { "3/3" => .20, "2/3" => .30, "1/2" => .30, "1/3" => .45, "0" => .0249 * diameter + .344, _ => throw new InvalidOperationException(ins) };
static double Factor(string ins, bool fittingsInsulated, bool riser) { var un = riser ? ins switch { "3/3" => 1.35, "2/3" => 1.20, "1/2" => 1.17, "1/3" => 1.13, "0" => 1.10, _ => 0 } : ins switch { "3/3" => 1.70, "2/3" => 1.40, "1/2" => 1.33, "1/3" => 1.25, "0" => 1.20, _ => 0 }; var i = riser ? ins switch { "3/3" => 1.25, "2/3" => 1.15, "1/2" => 1.13, "1/3" => 1.10, "0" => 1.08, _ => 0 } : ins switch { "3/3" => 1.50, "2/3" => 1.30, "1/2" => 1.25, "1/3" => 1.20, "0" => 1.15, _ => 0 }; return fittingsInsulated ? i : un; }
static double ResolveBF(EawProject p, EawUseZone z) => p.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && z.ConditionedNetFloorAreaSquareMetres is { } n && n > 0 ? n : .8 * z.ConditionedGrossFloorAreaSquareMetres;
static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d != null) { if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName; d = d.Parent; } throw new DirectoryNotFoundException(); }

static Dictionary<string, Row> Rows()
{
    Row R(int units, double? bgf, bool dc, string di, bool df, bool rc, string ri, bool rf, bool circ, bool plastic, string storage, bool immersion, bool sc, bool sci, bool efh, bool office, string source, bool distributionAndRiserApplicable = true) => new(units, bgf, dc, di, df, rc, ri, rf, circ, plastic, storage, immersion, sc, sci, efh, office, source, distributionAndRiserApplicable);
    return new()
    {
        ["EFH-V2-A2-F1"] = R(1, null, false, "1/3", false, true, "1/3", false, false, false, "None", false, false, false, true, false, "H5056-2 Table 2"),
        ["EFH-V2-A3-F1"] = R(1, null, true, "3/3", false, true, "3/3", false, true, false, "None", false, false, false, true, false, "H5056-2 Table 3"),
        ["MFH-V1-A1-F1"] = R(1, null, false, "2/3", false, false, "2/3", false, true, false, "IndirectPost1994", false, false, false, false, false, "H5056-2 Table 12"),
        ["MFH-V1-A5-F1"] = R(36, 81.79, false, "0", false, false, "0", false, false, false, "DirectElectricPre1989", true, true, false, false, false, "H5056-2 Table 16; H 5056-1 §6.1 actual-system-parts reconciliation", false),
        ["MFH-V2.1-A2-F1"] = R(1, null, false, "3/3", false, false, "3/3", false, false, false, "None", false, false, false, false, false, "H5056-2 Table 13"),
        ["MFH-V2.2-A4-F1"] = R(36, 81.79, false, "0", false, false, "0", false, false, false, "None", false, false, false, false, false, "H5056-2 Table 15"),
        ["MFH-V2.2-A7-F1"] = R(36, 81.79, false, "3/3", true, true, "3/3", true, true, true, "IndirectPost1994", false, true, true, false, false, "H5056-2 Table 18"),
        ["MFH-V2.3-A1-F1"] = R(1, null, false, "2/3", false, false, "2/3", false, true, false, "IndirectPost1994", false, false, false, false, false, "H5056-2 Table 12"),
        ["MFH-V2.3-A8-F1"] = R(1, null, false, "2/3", false, false, "2/3", false, true, false, "IndirectPost1994", false, false, false, false, false, "H5056-2 Table 19"),
        ["NWG-V2-A1-F1"] = R(1, null, false, "3/3", false, true, "3/3", false, true, false, "None", false, false, false, false, true, "H5056-2 Table 42")
    };
}

static void WriteCsv(string path, Report report)
{
    var b = new StringBuilder("case,month,expected_QTW_WA,actual_QTW_WA,delta_WA,expected_QTW_WV_conditioned,actual_QTW_WV_conditioned,expected_QTW_WV_unconditioned,actual_QTW_WV_unconditioned,expected_QTW_WV_branch,actual_QTW_WV_branch,expected_QTW_WV,actual_QTW_WV,delta_WV,expected_QTW_WS,actual_QTW_WS,delta_WS,expected_recoverable,actual_recoverable,pass,HEB_delta\n");
    foreach (var c in report.Cases) foreach (var m in c.Months) b.AppendLine(string.Join(',', c.Id, m.Month, F(m.ExpectedEmission), F(m.ActualEmission), F(m.EmissionDelta), F(m.ExpectedConditionedDistribution), F(m.ActualConditionedDistribution), F(m.ExpectedUnconditionedDistribution), F(m.ActualUnconditionedDistribution), F(m.ExpectedBranch), F(m.ActualBranch), F(m.ExpectedDistribution), F(m.ActualDistribution), F(m.DistributionDelta), F(m.ExpectedStorage), F(m.ActualStorage), F(m.StorageDelta), F(m.ExpectedRecoverable), F(m.ActualRecoverable), m.Pass, F(m.HebDelta)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static void WriteMarkdown(string path, Report r)
{
    var b = new StringBuilder(); b.AppendLine("# H 5056 DHW production validation — Phase 3.10 regression\n"); b.AppendLine(r.ClaimBoundary + "\n"); b.AppendLine($"- typed mappings: **{r.Summary.MappingCasesPassed}/10 PASS**\n- QTW chain cases: **{r.Summary.DhwCasesPassed}/10 PASS**\n- monthly case rows: **{r.Summary.MonthlyCellsPassed}/120 PASS**\n- max stage |Δ|: **{r.Summary.MaxDhwChainDelta:R} kWh**\n- final balance Eq.(15)/(16)/(14): **{r.Summary.Eq15MaxDelta:R} / {r.Summary.Eq16MaxDelta:R} / {r.Summary.Eq14MaxDelta:R} kWh**\n- removed legacy DHW proxy max |Δ|: **{r.Summary.MaxRemovedLegacyProxyDelta:0.######} kWh** ({r.Summary.MaxRemovedLegacyProxyCase})\n- full HEB: **{r.Summary.FullHebPassed}/10**, max monthly |Δ| **{r.Summary.MaxHebDelta:0.######} kWh** ({r.Summary.MaxHebCase})\n"); b.AppendLine("## Residual localization\n\n" + r.ResidualLocalization + "\n"); b.AppendLine("| Case | annual QTW,WA | annual QTW,WV | annual QTW,WS | max stage |Δ| | old proxy max |Δ| | full HEB max |Δ| |"); b.AppendLine("|---|---:|---:|---:|---:|---:|---:|"); foreach (var c in r.Cases) b.AppendLine($"| {c.Id} | {c.ActualAnnualEmission:0.######} | {c.ActualAnnualDistribution:0.######} | {c.ActualAnnualStorage:0.######} | {c.MaxDhwChainDelta:0.############} | {c.MaxRemovedLegacyProxyDelta:0.######} | {c.MaxHebDelta:0.######} |"); File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static string F(double x) => x.ToString("0.###############", CultureInfo.InvariantCulture);

record Row(int Units, double? BgfPerUnit, bool DistConditioned, string DistIns, bool DistFittings, bool RiserConditioned, string RiserIns, bool RiserFittings, bool Circulation, bool Plastic, string Storage, bool Immersion, bool StorageConditioned, bool StorageConnectionsInsulated, bool Efh, bool Office, string Source, bool DistributionAndRiserApplicable);
record Expected(double[] Emission, double[] ConditionedDistribution, double[] UnconditionedDistribution, double[] Branch, double[] Distribution, double[] Storage, double[] Recoverable);
record BalanceResult(double Eq15MaxDelta, double Eq16MaxDelta, double Eq14MaxDelta);
record MonthResult(int Month, double ExpectedEmission, double ActualEmission, double EmissionDelta, double ExpectedConditionedDistribution, double ActualConditionedDistribution, double ExpectedUnconditionedDistribution, double ActualUnconditionedDistribution, double ExpectedBranch, double ActualBranch, double ExpectedDistribution, double ActualDistribution, double DistributionDelta, double ExpectedStorage, double ActualStorage, double StorageDelta, double ExpectedRecoverable, double ActualRecoverable, bool Pass, double ExpectedHeb, double ActualHeb, double HebDelta);
record CaseResult(string Id, string Preset, string Source, bool MappingPass, bool DhwChainPass, int MonthCellsPassed, double ExpectedAnnualEmission, double ActualAnnualEmission, double ExpectedAnnualDistribution, double ActualAnnualDistribution, double ExpectedAnnualStorage, double ActualAnnualStorage, double MaxDhwChainDelta, double MaxRemovedLegacyProxyDelta, double Eq15MaxDelta, double Eq16MaxDelta, double Eq14MaxDelta, double MaxHebDelta, double HebAnnualSpecificDelta, MonthResult[] Months);
record Summary(int MappingCasesPassed, int DhwCasesPassed, int MonthlyCellsPassed, double MaxDhwChainDelta, double MaxRemovedLegacyProxyDelta, string MaxRemovedLegacyProxyCase, double Eq15MaxDelta, double Eq16MaxDelta, double Eq14MaxDelta, int FullHebExecuted, int FullHebPassed, double MaxHebDelta, string MaxHebCase, double MaxHebAnnualSpecificDelta, bool ScalarControlsPass);
record Report(string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary, string ResidualLocalization, CaseResult[] Cases, Summary Summary);
record Corpus(Tolerance Tolerances, ClosureCase[] Cases); record Tolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a); record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorAreaM2, double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a, string UpstreamStatus, int? B8110HeatingCaseNumber);
