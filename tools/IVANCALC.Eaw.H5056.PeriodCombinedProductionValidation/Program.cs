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
const string periodProfile = "AT2025-H5056-PERIOD-H5050-MONTH-STATE-EQ59-v1";
const string noStorageTemperatureProfile = "AT2025-H5056-QHWB-EQ114-NO-STORAGE-EQ48-ANALOGY-v1";
const double replayTolerance = 1e-9;
var root = FindRoot();
var outDir = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(root, "artifacts", "phase3.9-h5056-period-combined-production");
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
var selected = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (selected.Length != 10) throw new InvalidOperationException($"Expected ten reference-climate cases, got {selected.Length}.");

var baselinePath = Path.Combine(root, "artifacts", "phase3.8-h5056-annexd-production", "h5056-annexd-production-validation.json");
using var baselineDoc = JsonDocument.Parse(File.ReadAllText(baselinePath));
var baselineByCase = baselineDoc.RootElement.GetProperty("Cases").EnumerateArray().ToDictionary(
    x => x.GetProperty("Id").GetString()!,
    x => new BaselineCase(
        x.GetProperty("MaxMonthlyHebDelta").GetDouble(),
        x.GetProperty("AnnualSpecificDelta").GetDouble(),
        x.GetProperty("Months").EnumerateArray().Select(m => m.GetProperty("ActualHeb").GetDouble()).ToArray()),
    StringComparer.Ordinal);

var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
var calendarDays = new[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
var results = new List<CaseResult>();
foreach (var c in selected)
{
    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var profile = profileService.Resolve(zone.UsageProfileId);
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var request = new EawCalculationRequest(
        project,
        ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"Phase3.9 {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException(c.Id + ": no H5056 result: " + string.Join(" | ", calc.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var building = calc.MonthlyDemand?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException(c.Id + ": no monthly-demand result.");
    var pre = calc.H5056DhwPreBalance?.Zones.SingleOrDefault()
        ?? throw new InvalidOperationException(c.Id + ": no H5056 pre-balance result.");
    var climate = calc.Climate ?? throw new InvalidOperationException(c.Id + ": no climate result.");
    var period = result.HeatingPeriod ?? throw new InvalidOperationException(c.Id + ": no heating-period diagnostics.");
    var final = result.FinalBalance ?? throw new InvalidOperationException(c.Id + ": no final-balance diagnostics.");
    var generation = result.HeatingGeneration ?? throw new InvalidOperationException(c.Id + ": no generation diagnostics.");
    var generationRow = H5056HeatingGenerationCatalog.Resolve(preset);
    var systemDefaults = H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(preset));
    var baseline = baselineByCase[c.Id];

    var replayResolvedGamma = period.Months.Select(x => x.RawGammaH).ToArray();
    if (!ReplaceNegativeGamma(replayResolvedGamma)) throw new InvalidOperationException(c.Id + ": no positive gamma for cyclic replacement replay.");
    var annualHeatingDays = period.Months.Sum(x => x.HeatingDays ?? 0.0);
    var annualRequiredHeatingPerSystem = generation.RequiredHeatingEnergy.AnnualSum / generationRow.SystemUnitCount;
    var bfPerSystem = pre.ReferenceFloorAreaSquareMetres / generationRow.SystemUnitCount;
    var directCombined = generationRow.Route == H5056HeatingGenerationRoute.CombinedBoiler;
    var months = new MonthResult[12];
    for (var i = 0; i < 12; i++)
    {
        var pm = period.Months[i];
        var gm = generation.Months[i];
        var gammaLimit = (building.NumericalParameterHeating[i] + 1.0) / building.NumericalParameterHeating[i];
        var gammaBegin = 0.5 * (replayResolvedGamma[(i + 11) % 12] + replayResolvedGamma[i]);
        var gammaEnd = 0.5 * (replayResolvedGamma[i] + replayResolvedGamma[(i + 1) % 12]);
        var gamma1 = Math.Min(gammaBegin, gammaEnd);
        var gamma2 = Math.Max(gammaBegin, gammaEnd);
        var (fReplay, branchReplay) = HeatingFraction(replayResolvedGamma[i], gammaLimit, gamma1, gamma2);
        var dReplay = building.HeatingDemand[i] > 1e-12 ? calendarDays[i] : 0.0;
        var periodDelta = MaxAbs(
            pm.ResolvedGammaH - replayResolvedGamma[i],
            (pm.GammaLimit ?? double.NaN) - gammaLimit,
            (pm.GammaAtMonthBeginning ?? double.NaN) - gammaBegin,
            (pm.GammaAtMonthEnd ?? double.NaN) - gammaEnd,
            (pm.Gamma1 ?? double.NaN) - gamma1,
            (pm.Gamma2 ?? double.NaN) - gamma2,
            (pm.HeatingFraction ?? double.NaN) - fReplay,
            (pm.HeatingDays ?? double.NaN) - dReplay);
        var branchPass = string.Equals(pm.HeatingFractionBranch, branchReplay, StringComparison.Ordinal);

        var fH = final.HeatingPeriodFractions[i];
        var qLossFH = Math.Max(0.0, building.HeatTransferHeating[i] * fH);
        var qGainFH = Math.Max(0.0, final.BaseBuildingGainsKilowattHours[i] * fH);
        var gammaHT = qLossFH == 0.0
            ? (qGainFH + final.RecoverableHeatingLossesKilowattHours[i] + result.RecoverableDhwLossesKilowattHours[i] == 0.0 ? 0.0 : double.PositiveInfinity)
            : (qGainFH + final.RecoverableHeatingLossesKilowattHours[i] + result.RecoverableDhwLossesKilowattHours[i]) / qLossFH;
        var etaReplay = double.IsPositiveInfinity(gammaHT)
            ? 0.0
            : Utilization(gammaHT, building.NumericalParameterHeating[i]);
        var etaDelta = final.UtilizationFactors[i] - etaReplay;

        var combinedReplay = directCombined
            ? ReplayCombinedBoiler(generationRow, gm, profile.MonthlyUsageDays[i], pm.HeatingDays ?? 0.0,
                annualHeatingDays, annualRequiredHeatingPerSystem, bfPerSystem, profile.DailyDhwHeatDemandWhPerSquareMetre, systemDefaults.HigherToLowerHeatingValueFactor)
            : CombinedReplay.NotApplicable;
        var actual = result.HeatingEnergyDemandKilowattHours[i];
        var target = c.ExpectedMonthlyHEBKWh[i];
        months[i] = new MonthResult(
            i + 1,
            monthNames[i],
            target,
            actual,
            actual - target,
            baseline.MonthlyActual[i],
            actual - baseline.MonthlyActual[i],
            building.HeatTransferHeating[i],
            building.HeatGainsHeating[i],
            building.HeatingDemand[i],
            building.NumericalParameterHeating[i],
            pm.RawGammaH,
            pm.ResolvedGammaH,
            gammaLimit,
            gammaBegin,
            gammaEnd,
            gamma1,
            gamma2,
            pm.HeatingFractionBranch ?? string.Empty,
            fH,
            fReplay,
            pm.HeatingDays ?? double.NaN,
            dReplay,
            pm.OutsideHeatingPeriodVetoApplied,
            pm.CrossStandardHeatingMonthContradiction,
            periodDelta,
            branchPass,
            gammaHT,
            final.UtilizationFactors[i],
            etaReplay,
            etaDelta,
            gm.RequiredHeatingKilowattHours,
            gm.RequiredDhwKilowattHours,
            generationRow.Route.ToString(),
            gm.AvailableHours,
            gm.LoadFactor,
            gm.RuntimeHours,
            gm.StandbyHours,
            gm.MeanHeatingCircuitTemperatureCelsius,
            gm.DhwTemperatureBasisCelsius,
            gm.CombinedBoilerMeanTemperatureCelsius,
            gm.GeneratorRoomTemperatureCelsius,
            gm.CombinedBoilerDhwTemperatureBasis.ToString(),
            gm.Eta100,
            gm.Eta30,
            gm.StandbyLossFraction,
            gm.BoilerOrHeatExchangerLossKilowattHours,
            gm.HeatingCyclingLossKilowattHours,
            gm.DhwCyclingLossKilowattHours,
            gm.CombinedCyclingLossKilowattHours,
            gm.HeatingGenerationLossKilowattHours,
            gm.DhwGenerationLossKilowattHours,
            combinedReplay.MaxDelta,
            combinedReplay.Branch,
            combinedReplay.Applies);
    }

    var maxHeb = months.Max(x => Math.Abs(x.HebDelta));
    var actualAnnualSpecific = result.HeatingEnergyDemandKilowattHours.AnnualSum / c.GrossFloorAreaM2;
    var annualDelta = actualAnnualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a;
    var fullAccepted = maxHeb <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh
                       && Math.Abs(annualDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a;
    var firstDivergent = months.FirstOrDefault(x => Math.Abs(x.HebDelta) > corpus.Tolerances.MonthlyDisplayAbsoluteKWh);
    results.Add(new CaseResult(
        c.Id,
        c.Preset,
        generationRow.Route.ToString(),
        generationRow.Source,
        directCombined,
        generationRow.CombinedBoilerDhwTemperatureBasis.ToString(),
        months.Count(x => x.PeriodMaxDelta <= replayTolerance && x.PeriodBranchPass),
        months.Count(x => Math.Abs(x.UtilizationDelta) <= replayTolerance),
        months.Count(x => !x.CombinedReplayApplies || x.CombinedReplayMaxDelta <= replayTolerance),
        months.Count(x => x.OutsideHeatingPeriodVetoApplied),
        months.Count(x => x.CrossStandardHeatingMonthContradiction),
        baseline.MaxMonthlyResidual,
        maxHeb,
        baseline.MaxMonthlyResidual - maxHeb,
        baseline.AnnualSpecificDelta,
        annualDelta,
        fullAccepted,
        firstDivergent?.Month ?? 0,
        firstDivergent?.HebDelta ?? 0.0,
        months));
}

var array = results.ToArray();
var combinedCases = array.Where(x => x.IsCombinedBoiler).ToArray();
var noStorageCases = combinedCases.Where(x => x.CombinedDhwTemperatureBasis == nameof(H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy)).ToArray();
var a4 = array.Single(x => x.Id == "MFH-V2.2-A4-F1");
var a4Conflict = BuildA4ConflictProof(root, selected.Single(x => x.Id == a4.Id), a4, options);
var governing = array.OrderByDescending(x => x.MaxMonthlyHebResidual).First();
var formalPass = array.Length == 10
                 && array.Sum(x => x.PeriodCellsPassed) == 120
                 && array.Sum(x => x.UtilizationCellsPassed) == 120
                 && combinedCases.Length == 5
                 && combinedCases.Sum(x => x.CombinedReplayCellsPassed) == 60
                 && noStorageCases.Length == 2
                 && array.SelectMany(x => x.Months).Where(x => x.UsefulHeating > 1e-12).All(x => Math.Abs(x.HeatingDays - calendarDays[x.Month - 1]) <= replayTolerance)
                 && array.SelectMany(x => x.Months).Where(x => x.UsefulHeating <= 1e-12).All(x => Math.Abs(x.HeatingDays) <= replayTolerance)
                 && a4Conflict.TargetBelowVisibleLowerBound;
var summary = new Summary(
    array.Length,
    array.Sum(x => x.PeriodCellsPassed),
    array.Sum(x => x.UtilizationCellsPassed),
    combinedCases.Length,
    combinedCases.Sum(x => x.CombinedReplayCellsPassed),
    noStorageCases.Length,
    array.Sum(x => x.OutsideMonthVetoCount),
    array.Sum(x => x.CrossStandardContradictionCount),
    array.Length,
    array.Count(x => x.FullHebAccepted),
    governing.MaxMonthlyHebResidual,
    governing.Id,
    array.Max(x => Math.Abs(x.AnnualSpecificResidual)),
    formalPass);
var report = new Report(
    "AT2025-H5056-Phase3.10-PeriodCombinedRegression-v1",
    release,
    "ÖNORM H 5056-1:2025-10 Eq. (17)-(19), (59)-(63), (100)-(118), Tables 16, 19, 35, 65-67; H 5056-2:2025-10 Table 15 and ten READY_REAL_RK result vectors.",
    "PASS covers independent monthly replay of the H 5056 heating-period fractions/dHeiz contract, Eq. (17)-(19) utilization, and combined-boiler Eq. (109), (114)-(118) runtime/load/temperature/loss branches. It does not assert that the published H 5056-2 HEB vectors are internally compatible with all printed equipment rows; full H 5056-2 closure remains separately open.",
    new[] { periodProfile, noStorageTemperatureProfile },
    formalPass,
    a4Conflict,
    array,
    summary);

File.WriteAllText(Path.Combine(outDir, "h5056-period-combined-validation.json"), JsonSerializer.Serialize(report, options), new UTF8Encoding(false));
WriteCsv(Path.Combine(outDir, "h5056-period-combined-monthly.csv"), report);
WriteMarkdown(Path.Combine(outDir, "H5056_PERIOD_COMBINED_VALIDATION.md"), report);
WriteIssues(Path.Combine(outDir, "H5056_SOURCE_ISSUE_REGISTER.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_9_H5056_PERIOD_COMBINED_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "AT2025-H5056-Phase3.9-Formal-v1",
    release,
    generatedUtc = DateTimeOffset.UtcNow,
    status = formalPass ? "PASS" : "FAIL",
    gate = "H5056_HEATING_PERIOD_UTILIZATION_AND_COMBINED_BOILER_SEMANTICS",
    heatingPeriodCells = $"{summary.PeriodCellsPassed}/120",
    utilizationCells = $"{summary.UtilizationCellsPassed}/120",
    combinedBoilerCases = $"{summary.CombinedBoilerCases}/5",
    combinedBoilerCells = $"{summary.CombinedReplayCellsPassed}/60",
    noStorageEq114Cases = $"{summary.NoStorageEq114Cases}/2",
    outsideMonthVetoCells = summary.OutsideMonthVetoCells,
    crossStandardContradictionWarnings = summary.CrossStandardContradictionWarnings,
    a4JanuaryVisibleLowerBoundKWh = a4Conflict.VisibleLowerBoundKWh,
    a4JanuaryPublishedTargetKWh = a4Conflict.PublishedTargetKWh,
    a4JanuaryIncompatibilityMarginKWh = a4Conflict.IncompatibilityMarginKWh,
    fullHebAccepted = $"{summary.FullHebAccepted}/{summary.FullHebExecuted}",
    maxRemainingMonthlyHebDeltaKWh = summary.MaxRemainingMonthlyHebDelta,
    governingCase = summary.GoverningCase,
    interpretationProfiles = report.InterpretationProfiles,
    claimBoundary = report.ClaimBoundary
}, options), new UTF8Encoding(false));

Console.WriteLine($"H5056 period Eq59-63 cells: {summary.PeriodCellsPassed}/120");
Console.WriteLine($"H5056 utilization Eq17-19 cells: {summary.UtilizationCellsPassed}/120");
Console.WriteLine($"Combined boiler Eq109/114-118: {summary.CombinedReplayCellsPassed}/60 across {summary.CombinedBoilerCases}/5 cases");
Console.WriteLine($"No-storage Eq114 reconciliation: {summary.NoStorageEq114Cases}/2 cases");
Console.WriteLine($"A4 January visible lower bound: {a4Conflict.VisibleLowerBoundKWh:0.######} kWh > target {a4Conflict.PublishedTargetKWh:0.######} kWh by {a4Conflict.IncompatibilityMarginKWh:0.######} kWh");
Console.WriteLine($"H5056-2 final HEB acceptance: {summary.FullHebAccepted}/{summary.FullHebExecuted}; governing residual {summary.MaxRemainingMonthlyHebDelta:0.######} kWh ({summary.GoverningCase})");
Console.WriteLine(formalPass ? "FORMAL PHASE3.10 H5056 PERIOD/COMBINED PRODUCTION PASS" : "FORMAL PHASE3.10 H5056 PERIOD/COMBINED PRODUCTION FAIL");
Environment.ExitCode = formalPass ? 0 : 1;

static CombinedReplay ReplayCombinedBoiler(
    H5056HeatingGenerationInput row,
    H5056HeatingGenerationMonthDiagnostic m,
    double usageDays,
    double heatingDays,
    double annualHeatingDays,
    double annualRequiredHeatingPerSystem,
    double referenceAreaPerSystem,
    double dailyDhwWhPerSquareMetre,
    double higherToLowerHeatingValueFactor)
{
    var nominal = m.NominalPowerPerSystemKilowatts;
    var tablePower = Math.Clamp(nominal, 10.0, 400.0);
    var log = Math.Log10(tablePower);
    var eta100 = (row.EfficiencyA + row.EfficiencyB * log) / 100.0;
    var eta30 = (row.EfficiencyC + row.EfficiencyD * log) / 100.0;
    var qbbPb = (row.StandbyE - row.StandbyF * log) / 100.0;
    var thetaKom = Math.Max(40.0, m.MeanHeatingCircuitTemperatureCelsius
        + (m.DhwTemperatureBasisCelsius - m.MeanHeatingCircuitTemperatureCelsius) * m.DhwShare);
    var qbb = Math.Max(0.0, qbbPb * (thetaKom - m.GeneratorRoomTemperatureCelsius) / 50.0);
    var available = Math.Max(usageDays, heatingDays) * 24.0;
    var qPer = m.RequiredCombinedKilowattHours / row.SystemUnitCount;
    var load = available <= 0.0 ? 0.0 : Math.Min(1.0, qPer / (available * nominal));
    var runtime = qPer / nominal;
    var standby = Math.Max(0.0, available - runtime);
    var fLoad = Math.Clamp(load, 0.0, 1.0);
    double bracket;
    string branch;
    if (fLoad > 0.3)
    {
        bracket = (fLoad - 0.3) / 0.7 * (higherToLowerHeatingValueFactor / eta100 - 0.3 * higherToLowerHeatingValueFactor / eta30 - 0.7)
                  + 0.3 * higherToLowerHeatingValueFactor / eta30 - 0.3;
        branch = "EQ115_ABOVE_0_3";
    }
    else
    {
        bracket = fLoad * (higherToLowerHeatingValueFactor / eta30 - 1.0 - qbb / 0.3) + qbb;
        branch = "EQ116_AT_OR_BELOW_0_3";
    }
    var principal = row.SystemUnitCount * Math.Max(0.0, nominal * available * bracket);
    var carrier = row.Fuel switch { H5056BoilerFuel.Gas => 0.25, H5056BoilerFuel.Oil => 0.35, H5056BoilerFuel.Solid => 0.50, _ => 0.0 };
    var overheat = row.Modulating ? 0.50 : 0.70;
    var hFeh = Math.Min(0.5, 150.0 / Math.Pow(1.25 * referenceAreaPerSystem, 0.90));
    var storageVolume = row.HasDhwStorage ? Math.Max(175.0, 1.75 * referenceAreaPerSystem) : 0.0;
    var dhwNominalPower = row.HasDhwStorage
        ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(referenceAreaPerSystem, dailyDhwWhPerSquareMetre)
        : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(referenceAreaPerSystem, dailyDhwWhPerSquareMetre);
    var bridge = H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(storageVolume, dhwNominalPower);
    var twLow = Math.Min(0.8, 5.0 / Math.Pow(1.25 * referenceAreaPerSystem, 0.35));
    var twFeh = bridge > 20.0 ? 0.0 : bridge >= 5.0 ? twLow * (20.0 - bridge) / 15.0 : twLow;
    var cycHPer = annualHeatingDays <= 0.0 ? 0.0 : carrier * overheat * hFeh * heatingDays / annualHeatingDays * annualRequiredHeatingPerSystem;
    var cycTwPer = carrier * overheat * twFeh * (m.RequiredDhwKilowattHours / row.SystemUnitCount);
    var cycH = row.SystemUnitCount * cycHPer;
    var cycTw = row.SystemUnitCount * cycTwPer;
    var cycCombined = 0.60 * (cycH + cycTw);
    var total = principal + cycCombined;
    var hLoss = total * m.HeatingShare;
    var twLoss = total * m.DhwShare;
    var maxDelta = MaxAbs(
        m.AvailableHours - available,
        m.LoadFactor - load,
        m.RuntimeHours - runtime,
        m.StandbyHours - standby,
        m.Eta100 - eta100,
        m.Eta30 - eta30,
        m.CombinedBoilerMeanTemperatureCelsius - thetaKom,
        m.StandbyLossFraction - qbb,
        m.BoilerOrHeatExchangerLossKilowattHours - principal,
        m.HeatingCyclingLossKilowattHours - cycH,
        m.DhwCyclingLossKilowattHours - cycTw,
        m.CombinedCyclingLossKilowattHours - cycCombined,
        m.HeatingGenerationLossKilowattHours - hLoss,
        m.DhwGenerationLossKilowattHours - twLoss);
    return new CombinedReplay(true, branch, maxDelta);
}

static A4ConflictProof BuildA4ConflictProof(string root, ClosureCase c, CaseResult a4, JsonSerializerOptions options)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json")));
    var zone = project.UseZones.Single();
    var january = a4.Months[0];
    const int units = 36;
    var bf = 0.8 * zone.ConditionedGrossFloorAreaSquareMetres;
    var perUnitBgf = zone.ConditionedGrossFloorAreaSquareMetres / units;
    var distributionLength = units * (7.5 + 0.048 * (bf / units));
    var riserLength = units * 0.10 * (bf / units);
    var diameter = perUnitBgf < 250.0 ? 20.0 : perUnitBgf < 1000.0 ? 50.0 : 70.0;
    var q = 0.0249 * diameter + 0.344;
    var climatePath = Path.Combine(root, "artifacts", "phase3.4-h5056-distribution-production", "h5056-distribution-production-validation.json");
    using var distDoc = JsonDocument.Parse(File.ReadAllText(climatePath));
    var oldMonth = distDoc.RootElement.GetProperty("Cases").EnumerateArray()
        .Single(x => x.GetProperty("CaseId").GetString() == c.Id)
        .GetProperty("Months")[0];
    // Mean circuit temperature is unchanged in January; use the independently reconstructed Phase-3.4 source row.
    var thetaMean = january.MeanHeatingCircuitTemperature;
    var thetaUnconditioned = oldMonth.GetProperty("UnconditionedRoomTemperatureCelsius").GetDouble();
    var qUnconditionedWatts = Math.Max(0.0, thetaMean - thetaUnconditioned)
        * (distributionLength * q * 1.20 + riserLength * q * 1.10);
    var unconditionedDistribution = qUnconditionedWatts * january.HeatingDays * 24.0 / 1000.0;
    // Strict lower bound: eta <= 1, all conditioned heating losses, generator losses and auxiliaries are omitted.
    var netBuildingCore = Math.Max(0.0, january.HeatTransferHeating * january.HeatingFraction - january.HeatGainsHeating * january.HeatingFraction);
    var visibleLowerBound = netBuildingCore + unconditionedDistribution + january.RequiredDhw;
    var margin = visibleLowerBound - january.ExpectedHeb;
    return new A4ConflictProof(
        c.Id,
        1,
        "H 5056-2 Table 15 explicit unconditioned distribution/riser and Table 35 January target",
        january.ExpectedHeb,
        netBuildingCore,
        unconditionedDistribution,
        january.RequiredDhw,
        visibleLowerBound,
        margin,
        margin > 0.0,
        "The bound omits all conditioned heating losses, all boiler losses and all section-13 auxiliaries. It therefore cannot be explained by the still-open positive-loss branches.");
}

static (double Fraction, string Branch) HeatingFraction(double current, double limit, double gamma1, double gamma2)
{
    if (gamma2 < limit) return (1.0, "FULL_MONTH_EQ60_CONDITION_C");
    if (gamma1 > limit) return (0.0, "OUTSIDE_HEATING_PERIOD_EQ60_CONDITION_D");
    if (current > limit) return (Math.Clamp(0.5 * (limit - gamma1) / (current - gamma1), 0.0, 1.0), "EQ62");
    return (Math.Clamp(0.5 + 0.5 * (limit - current) / (gamma2 - current), 0.0, 1.0), "EQ63");
}
static double Utilization(double gamma, double a)
{
    if (Math.Abs(gamma - 1.0) <= 1e-12) return a / (a + 1.0);
    return (1.0 - Math.Pow(gamma, a)) / (1.0 - Math.Pow(gamma, a + 1.0));
}
static bool ReplaceNegativeGamma(double[] values)
{
    for (var i = 0; i < values.Length; i++)
    {
        if (values[i] >= 0.0) continue;
        var found = false;
        for (var offset = 1; offset <= values.Length; offset++)
        {
            var candidate = values[(i + offset) % values.Length];
            if (double.IsFinite(candidate) && candidate > 0.0)
            {
                values[i] = candidate;
                found = true;
                break;
            }
        }
        if (!found) return false;
    }
    return true;
}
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
static string F(double value) => double.IsFinite(value) ? value.ToString("0.###############", CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);
static string Csv(string value) => '"' + value.Replace("\"", "\"\"") + '"';
static void WriteCsv(string path, Report report)
{
    var b = new StringBuilder();
    b.AppendLine("case,month,target_HEB,actual_HEB,HEB_delta,baseline_actual,change_from_phase3_8,Ql,Qg,Qh,a,raw_gamma,resolved_gamma,gamma_limit,gamma_begin,gamma_end,gamma1,gamma2,period_branch,fH,fH_replay,dHeiz,dHeiz_replay,outside_veto,cross_standard_warning,period_max_delta,gammaHT,etaHT,etaHT_replay,eta_delta,required_H,required_TW,generation_route,available_h,load_factor,runtime_h,standby_h,theta_H_m,theta_DHW_basis,theta_combined_boiler,theta_generator_room,DHW_temperature_basis,eta100,eta30,qbb,principal_loss,cycling_H,cycling_TW,cycling_combined,generation_H,generation_TW,combined_replay_delta,combined_branch");
    foreach (var c in report.Cases)
    foreach (var m in c.Months)
        b.AppendLine(string.Join(',', Csv(c.Id), m.Month, F(m.ExpectedHeb), F(m.ActualHeb), F(m.HebDelta), F(m.BaselineActualHeb), F(m.ChangeFromPhase38), F(m.HeatTransferHeating), F(m.HeatGainsHeating), F(m.UsefulHeating), F(m.NumericalParameterA), F(m.RawGamma), F(m.ResolvedGamma), F(m.GammaLimit), F(m.GammaBegin), F(m.GammaEnd), F(m.Gamma1), F(m.Gamma2), Csv(m.PeriodBranch), F(m.HeatingFraction), F(m.HeatingFractionReplay), F(m.HeatingDays), F(m.HeatingDaysReplay), m.OutsideHeatingPeriodVetoApplied, m.CrossStandardHeatingMonthContradiction, F(m.PeriodMaxDelta), F(m.GammaHT), F(m.UtilizationFactor), F(m.UtilizationReplay), F(m.UtilizationDelta), F(m.RequiredHeating), F(m.RequiredDhw), Csv(m.GenerationRoute), F(m.AvailableHours), F(m.LoadFactor), F(m.RuntimeHours), F(m.StandbyHours), F(m.MeanHeatingCircuitTemperature), F(m.DhwTemperatureBasis), F(m.CombinedBoilerMeanTemperature), F(m.GeneratorRoomTemperature), Csv(m.CombinedDhwTemperatureBasis), F(m.Eta100), F(m.Eta30), F(m.StandbyLossFraction), F(m.PrincipalGenerationLoss), F(m.HeatingCyclingLoss), F(m.DhwCyclingLoss), F(m.CombinedCyclingLoss), F(m.HeatingGenerationLoss), F(m.DhwGenerationLoss), F(m.CombinedReplayMaxDelta), Csv(m.CombinedReplayBranch)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static void WriteMarkdown(string path, Report r)
{
    var s = r.Summary;
    var a = r.A4Conflict;
    var b = new StringBuilder();
    b.AppendLine("# H 5056 heating-period/utilization and combined-boiler validation — Phase 3.10 regression\n");
    b.AppendLine(r.ClaimBoundary + "\n");
    b.AppendLine("## Formal gate\n");
    b.AppendLine($"- heating-period Eq. (59)–(63): **{s.PeriodCellsPassed}/120 PASS**");
    b.AppendLine($"- utilization Eq. (17)–(19): **{s.UtilizationCellsPassed}/120 PASS**");
    b.AppendLine($"- combined-boiler Eq. (109), (114)–(118): **{s.CombinedReplayCellsPassed}/60 PASS** across **{s.CombinedBoilerCases}/5** cases");
    b.AppendLine($"- no-storage Eq. (114) reconciliation: **{s.NoStorageEq114Cases}/2** cases");
    b.AppendLine($"- Eq. (60) outside-month veto cells: **{s.OutsideMonthVetoCells}**");
    b.AppendLine($"- fH>0 / H5050-Qh=0 cross-standard warnings: **{s.CrossStandardContradictionWarnings}**");
    b.AppendLine($"- full H 5056-2 HEB acceptance: **{s.FullHebAccepted}/{s.FullHebExecuted}**");
    b.AppendLine($"- governing residual: **{s.MaxRemainingMonthlyHebDelta:0.######} kWh** ({s.GoverningCase})\n");
    b.AppendLine("## MFH-V2.2-A4-F1 — first divergent cell\n");
    b.AppendLine($"January target: **{a.PublishedTargetKWh:0.######} kWh**. A source-visible lower bound is **{a.VisibleLowerBoundKWh:0.######} kWh**, exceeding the target by **{a.IncompatibilityMarginKWh:0.######} kWh**.\n");
    b.AppendLine("The lower bound contains only:");
    b.AppendLine($"- net building core with utilization bounded by η≤1: {a.NetBuildingCoreKWh:0.######} kWh;");
    b.AppendLine($"- explicit unconditioned heating distribution/riser from Table 15: {a.UnconditionedHeatingDistributionKWh:0.######} kWh;");
    b.AppendLine($"- QTW* before generator losses: {a.RequiredDhwBeforeGenerationKWh:0.######} kWh.\n");
    b.AppendLine(a.Note + "\n");
    b.AppendLine("## Cases\n");
    b.AppendLine("| Case | route | period | utilization | combined replay | Phase3.8 max | current max | change | annual specific Δ | HEB | first divergent month |");
    b.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|:---:|---:|");
    foreach (var c in r.Cases)
        b.AppendLine($"| {c.Id} | {c.GenerationRoute} | {c.PeriodCellsPassed}/12 | {c.UtilizationCellsPassed}/12 | {(c.IsCombinedBoiler ? c.CombinedReplayCellsPassed + "/12" : "N/A")} | {c.BaselineMaxMonthlyHebResidual:0.######} | {c.MaxMonthlyHebResidual:0.######} | {c.ResidualImprovement:0.######} | {c.AnnualSpecificResidual:0.######} | {(c.FullHebAccepted ? "PASS" : "FAIL")} | {c.FirstDivergentMonth} | ");
    b.AppendLine("\n## Interpretation boundary\n");
    b.AppendLine($"- `AT2025-H5056-PERIOD-H5050-MONTH-STATE-EQ59-v1`: H 5056-1 §8.1 delegates the heated/not-heated month decision to H 5050-1; Eq. (59) assigns the full calendar month when the upstream useful-heating state is positive. Eq. (60)-(63) independently supplies fH and does not veto dHeiz.");
    b.AppendLine($"- `AT2025-H5056-QHWB-EQ114-NO-STORAGE-EQ48-ANALOGY-v1`: Eq. (114) requires θTW,WS,m although the combi-boiler rows explicitly have no DHW storage. Production uses θTW,m by analogy with Eq. (48), followed by the printed 40 °C lower bound. This is a reconciled interpretation, not a claim that the source text is complete.");
    b.AppendLine("- No H 5056-2 target vector is read by production. The published HEB values are used only by this validation runner.");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}
static void WriteIssues(string path, Report r)
{
    var a = r.A4Conflict;
    var b = new StringBuilder();
    b.AppendLine("# H 5056 source and cross-standard issue register — Phase 3.10 regression\n");
    b.AppendLine("## H5056-ISSUE-2025-01 — Eq. (114) no-storage temperature is undefined\n");
    b.AppendLine("Eq. (114) uses θTW,WS,m, while H 5056-2 Tables 2 and 15 specify combined boilers without DHW storage and H 5056-1 Table 16 contains no no-storage row. The production profile uses θTW,m by Eq. (48) analogy and then applies the printed minimum 40 °C. Status: **reconciled, clarification required**.\n");
    b.AppendLine("## H5056-ISSUE-2025-02 — Table 15 equipment row conflicts with Table 35 January target\n");
    b.AppendLine($"For MFH-V2.2-A4-F1 January, the visible-input lower bound is {a.VisibleLowerBoundKWh:0.######} kWh, while Table 35 publishes {a.PublishedTargetKWh:0.######} kWh. Margin: {a.IncompatibilityMarginKWh:0.######} kWh. The bound omits conditioned emission/distribution, all boiler losses and all auxiliaries; therefore those positive branches cannot reconcile the target. Status: **generator snapshot/input inconsistency; do not mask in production**.\n");
    b.AppendLine("## H5056-ISSUE-2025-03 — H 5056 period state and upstream useful-heating state can disagree\n");
    b.AppendLine($"The ten-case corpus contains {r.Summary.CrossStandardContradictionWarnings} month cells where the H 5050/B 8110 heated-month state and the independently calculated H 5056 fH state disagree. Production retains both states: Eq. (59) follows the H 5050 month decision, while warning EAW-H5056-PERIOD-010 records the disagreement. Status: **cross-standard contract clarification required**.\n");
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

sealed record BaselineCase(double MaxMonthlyResidual, double AnnualSpecificDelta, double[] MonthlyActual);
sealed record CombinedReplay(bool Applies, string Branch, double MaxDelta)
{
    public static CombinedReplay NotApplicable { get; } = new(false, "N/A", 0.0);
}
sealed record MonthResult(
    int Month, string MonthName, double ExpectedHeb, double ActualHeb, double HebDelta,
    double BaselineActualHeb, double ChangeFromPhase38,
    double HeatTransferHeating, double HeatGainsHeating, double UsefulHeating, double NumericalParameterA,
    double RawGamma, double ResolvedGamma, double GammaLimit, double GammaBegin, double GammaEnd, double Gamma1, double Gamma2,
    string PeriodBranch, double HeatingFraction, double HeatingFractionReplay, double HeatingDays, double HeatingDaysReplay,
    bool OutsideHeatingPeriodVetoApplied, bool CrossStandardHeatingMonthContradiction, double PeriodMaxDelta, bool PeriodBranchPass,
    double GammaHT, double UtilizationFactor, double UtilizationReplay, double UtilizationDelta,
    double RequiredHeating, double RequiredDhw, string GenerationRoute,
    double AvailableHours, double LoadFactor, double RuntimeHours, double StandbyHours,
    double MeanHeatingCircuitTemperature, double DhwTemperatureBasis, double CombinedBoilerMeanTemperature,
    double GeneratorRoomTemperature, string CombinedDhwTemperatureBasis,
    double Eta100, double Eta30, double StandbyLossFraction, double PrincipalGenerationLoss,
    double HeatingCyclingLoss, double DhwCyclingLoss, double CombinedCyclingLoss,
    double HeatingGenerationLoss, double DhwGenerationLoss,
    double CombinedReplayMaxDelta, string CombinedReplayBranch, bool CombinedReplayApplies);
sealed record CaseResult(
    string Id, string Preset, string GenerationRoute, string Source, bool IsCombinedBoiler,
    string CombinedDhwTemperatureBasis, int PeriodCellsPassed, int UtilizationCellsPassed, int CombinedReplayCellsPassed,
    int OutsideMonthVetoCount, int CrossStandardContradictionCount,
    double BaselineMaxMonthlyHebResidual, double MaxMonthlyHebResidual, double ResidualImprovement,
    double BaselineAnnualSpecificResidual, double AnnualSpecificResidual, bool FullHebAccepted,
    int FirstDivergentMonth, double FirstDivergentDelta, MonthResult[] Months);
sealed record A4ConflictProof(
    string CaseId, int Month, string Source, double PublishedTargetKWh, double NetBuildingCoreKWh,
    double UnconditionedHeatingDistributionKWh, double RequiredDhwBeforeGenerationKWh,
    double VisibleLowerBoundKWh, double IncompatibilityMarginKWh, bool TargetBelowVisibleLowerBound, string Note);
sealed record Summary(
    int CaseCount, int PeriodCellsPassed, int UtilizationCellsPassed, int CombinedBoilerCases,
    int CombinedReplayCellsPassed, int NoStorageEq114Cases, int OutsideMonthVetoCells,
    int CrossStandardContradictionWarnings, int FullHebExecuted, int FullHebAccepted,
    double MaxRemainingMonthlyHebDelta, string GoverningCase, double MaxAnnualSpecificAbsDelta, bool FormalPass);
sealed record Report(
    string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary,
    string[] InterpretationProfiles, bool FormalPass, A4ConflictProof A4Conflict, CaseResult[] Cases, Summary Summary);
sealed record Corpus(Tolerance Tolerances, ClosureCase[] Cases);
sealed record Tolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
sealed record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorAreaM2,
    double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a,
    string UpstreamStatus, int? B8110HeatingCaseNumber);
