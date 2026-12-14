using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.66-phase3.30-h5057-h5050-profile-discriminator-closure";
const double monthlyTolerance = 0.011;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.30-h5057-h5050-profile-discriminator");
Directory.CreateDirectory(outDir);

var compatibilityPath = Path.Combine(root, "validation", "H5057_2_2025", "profiles", "h5057-part2-compatibility-v1.json");
var targetPath = Path.Combine(root, "validation", "H5057_2_2025", "h5057-2-alpha12-targets.json");
var oraclePath = Path.Combine(root, "validation", "AT2025_IMMUTABLE_ORACLE", "H5050_2_2025", "oracle.json");
var compatibilitySha = Sha256(compatibilityPath);
var targetSha = Sha256(targetPath);
var oracleSha = Sha256(oraclePath);
using var compatibilityDoc = JsonDocument.Parse(File.ReadAllText(compatibilityPath));
using var oracleDoc = JsonDocument.Parse(File.ReadAllText(oraclePath));
var variants = compatibilityDoc.RootElement.GetProperty("variants").EnumerateArray().ToDictionary(x => x.GetProperty("variant").GetInt32(), x => x.Clone());
var resultSets = oracleDoc.RootElement.GetProperty("resultSets").EnumerateArray().ToDictionary(x => x.GetProperty("combination").GetString()!, x => x.Clone());

H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.ReconciledProduction, validationOnlyContext: false);
H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.Part2Compatibility, validationOnlyContext: true);
var productionBlocked = false;
try { H5057ExecutionProfiles.EnsurePermitted(H5057ExecutionProfileKind.Part2Compatibility, validationOnlyContext: false); }
catch (InvalidOperationException) { productionBlocked = true; }
if (!productionBlocked) throw new InvalidOperationException("Part2Compatibility was not blocked in generic production context.");

var caseReports = new List<CaseReport>();
foreach (var spec in new[] { new CaseSpec("36", 1), new CaseSpec("37", 2) })
{
    var climateReports = new List<ClimateReport>();
    foreach (var climate in new[] { ClimateBasis.Reference, ClimateBasis.Site })
    {
        var run = Execute(root, spec, climate);
        if (run.Exception is not null) throw new InvalidOperationException($"Production execution failed for {spec.Combination}/{climate}: {run.Exception}");
        var snapshot = ReadSnapshot(variants[spec.Variant], climate);
        var productionComponents = ExtractProduction(run);
        var componentComparison = CompareComponents(productionComponents, snapshot, monthlyTolerance);
        var target = ResolveTarget(resultSets[spec.Combination], climate);
        var productionScenario = climate == ClimateBasis.Reference ? run.H5050FinalEnergy!.RealReferenceClimate! : run.H5050FinalEnergy!.RealSiteClimate!;
        var productionMetrics = Metrics.From(productionScenario);
        var productionLedger = SummarizeLedger(productionScenario.Ledger, run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres);
        var targetLedgerDecomposition = DecomposeAnnualTarget(target, productionLedger);

        // Two deliberately separated validation-only replays:
        // 1) component-only: retain B 8110 demand and replace only H 5057 result vectors;
        // 2) published-Qh*: additionally map the published H 5057-2 Qh* vector to the H 5056 demand boundary.
        // The second branch is target/snapshot semantics and is prohibited in production.
        var componentOnly = Replay(run, snapshot, mapPublishedDemand: false);
        var publishedQhStar = Replay(run, snapshot, mapPublishedDemand: true);
        var ledgerComparison = CompareLedgers(productionScenario.Ledger, publishedQhStar.Scenario.Ledger, monthlyTolerance);

        climateReports.Add(new ClimateReport(
            climate.ToString(),
            productionComponents,
            snapshot,
            componentComparison,
            FindFirstDivergence(componentComparison),
            new BranchReport("ReconciledProduction", productionMetrics, productionMetrics - target.Metrics,
                productionLedger,
                run.H5057Rlt!.ExecutionProfileId, run.H5056HeatingDhw!.Zones.Single().ExecutionProfileId,
                "Physical production path; no H 5057-2 target vector is injected."),
            new BranchReport("Part2Compatibility-ComponentsOnly", Metrics.From(componentOnly.Scenario), Metrics.From(componentOnly.Scenario) - target.Metrics,
                SummarizeLedger(componentOnly.Scenario.Ledger, run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres),
                componentOnly.H5057ProfileId, componentOnly.H5056ProfileId,
                "Validation-only replay: production B 8110 monthly demand retained; H 5057 QLF/QH/QC/QSt vectors replaced by the frozen Part-2 snapshot."),
            new BranchReport("Part2Compatibility-PublishedQhStarMapped", Metrics.From(publishedQhStar.Scenario), Metrics.From(publishedQhStar.Scenario) - target.Metrics,
                SummarizeLedger(publishedQhStar.Scenario.Ledger, run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres),
                publishedQhStar.H5057ProfileId, publishedQhStar.H5056ProfileId,
                "Validation-only discriminator replay: the published H 5057-2 Qh*/Qc vectors are mapped to the H 5056 demand boundary in addition to the frozen H 5057 system vectors. This is not a generic H 5057-1 production interpretation."),
            target,
            targetLedgerDecomposition,
            ledgerComparison,
            ledgerComparison.FirstOrDefault(x => !x.Accepted)?.FirstDivergence,
            H5056HumidificationCatalog.ResolveTable62(H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance).EndEnergyFactor,
            run.Diagnostics.Where(x => x.Severity != DiagnosticSeverity.Information).Select(x => $"{x.Code}:{x.Severity}:{x.Message}").ToArray()));
    }
    caseReports.Add(new CaseReport(spec.Combination, spec.Variant, climateReports));
}

var productionToCompatibilityCells = caseReports.SelectMany(c => c.Climates).SelectMany(x => x.ComponentComparisons).Sum(x => x.Cells.Count);
var productionMatchingPart2Cells = caseReports.SelectMany(c => c.Climates).SelectMany(x => x.ComponentComparisons).Sum(x => x.Cells.Count(c => c.WithinTolerance));
var maxCompatibilityDelta = caseReports.SelectMany(c => c.Climates).SelectMany(x => x.ComponentComparisons).Max(x => x.MaxAbsoluteDelta);
var maxCarrierIdentity = caseReports.SelectMany(c => c.Climates).SelectMany(x => new[] { x.Production, x.ComponentsOnlyReplay, x.PublishedQhStarReplay })
    .Max(x => CarrierIdentityError(x.Ledger));
var report = new Report(
    "2.0", release, DateTimeOffset.UtcNow,
    H5057ExecutionProfiles.ReconciledProduction.ProfileId,
    H5057ExecutionProfiles.Part2Compatibility.ProfileId,
    targetSha, compatibilitySha, oracleSha,
    monthlyTolerance, productionMatchingPart2Cells, productionToCompatibilityCells, maxCompatibilityDelta,
    H5056HumidificationCatalog.ResolveTable62(H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance).EndEnergyFactor,
    maxCarrierIdentity,
    caseReports,
    productionBlocked,
    "Dual integrated replay and discriminator localization for H 5050 combinations 36 and 37. ReconciledProduction remains the only production-eligible H 5057 profile. Part2Compatibility and the published-Qh* mapping are validation-only evidence branches; neither may be used as a generic H 5057-1 production route.");
var jsonPath = Path.Combine(outDir, "h5057-h5050-phase3.30-dual-integrated-replay.json");
File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
WriteFirstDivergenceCsv(Path.Combine(outDir, "h5057-h5050-phase3.30-first-divergence.csv"), caseReports);
WriteLedgerCsv(Path.Combine(outDir, "h5057-h5050-phase3.30-carrier-ledger-discriminator.csv"), caseReports);
WriteAnnualTargetLedgerCsv(Path.Combine(outDir, "h5057-h5050-phase3.30-annual-target-ledger-decomposition.csv"), caseReports);

Console.WriteLine($"REPORT | {jsonPath}");
foreach (var c in caseReports)
foreach (var x in c.Climates)
{
    var f = x.FirstComponentDivergence;
    var l = x.FirstCarrierLedgerDivergence;
    Console.WriteLine($"CASE {c.Combination} {x.Climate} | upstream={f?.Component ?? "NONE"}[{f?.Month ?? 0}] delta={R(f?.Delta ?? 0)} | ledger={l?.Use ?? "NONE"}/{l?.Carrier ?? "NONE"}[{l?.Month ?? 0}] delta={R(l?.Delta ?? 0)} | production max={x.Production.MetricDelta.MaxAbs():F9} | replay max={x.PublishedQhStarReplay.MetricDelta.MaxAbs():F9}");
}

static EawOrchestrationResult Execute(string root, CaseSpec spec, ClimateBasis climate)
{
    var loaded = LoadProject(root);
    var project = loaded with
    {
        AirTightnessDefinitions = loaded.AirTightnessDefinitions
            .Select(x => x with { AirChangeRateAt50PascalPerHour = 0.60 }).ToArray()
    };
    var m = MaterializeH5057Project(project, spec.Variant);
    project = m.Project;
    var zone = project.UseZones.Single();
    var light = new EawLightingSystemDefinition(
        new H5059LightingDefinition(zone.Id, H5059LightingMethod.Benchmark, 1.0,
            H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified,
            H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable,
            false, null, null, "H5059 office benchmark"),
        1.0, "NWG lighting");
    var request = new EawCalculationRequest(
        project, climate, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        new[] { light },
        new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.NwgDistrictHeating60_35, $"H5050 phase3.30 {spec.Combination}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault),
        rltDefinitions: new[] { m.Definition }, coolingDefinitions: Array.Empty<H5058CoolingDefinition>());
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

static ReplayResult Replay(EawOrchestrationResult run, ComponentVector snapshot, bool mapPublishedDemand)
{
    var project = run.EffectiveProject;
    var request = run.Request;
    var demand = mapPublishedDemand ? MapPublishedDemand(run.MonthlyDemand!, snapshot) : run.MonthlyDemand!;
    var rlt = BuildSnapshotRlt(run.H5057Rlt!, snapshot);
    var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
    var periods = new H5056HeatingPeriodCalculator().Calculate(project, run.H5056DhwPreBalance, demand, run.Climate!);
    var definitions = request.HeatingDhwDefinitions.Select(x => x with { ReconcilePositiveH5050DemandWithZeroHeatingFraction = true }).ToArray();
    var h5056 = new H5056HeatingDhwCalculator().CompleteSystemCalculation(
        project, definitions, run.H5056DhwPreBalance!, demand, run.Climate!, profiles,
        periods, run.Transmission!, run.Ventilation!,
        mapPublishedDemand
            ? H5056ExecutionContext.PublishedQhStarValidation("ÖNORM H 5057-2:2025-10 frozen published Qh* vector; Phase 3.30 discriminator replay only.")
            : H5056ExecutionContext.Production);
    h5056 = H5056RltCoupling.Apply(h5056, rlt, request.RltDefinitions);

    var external = request.ExternalSystemEnergy with
    {
        HouseholdOrOperationalElectricity = new H5050OperationalElectricityCalculator().Calculate(project, profiles),
        H5057FinalEnergyIntegrated = true,
        H5058FinalEnergyIntegrated = true,
        NwgBsbSourceClosed = true
    };
    var diagnostics = new List<Diagnostic>();
    var weights = profiles.Resolve(project.UseZones.Single().UsageProfileId).MonthlyUsageDays.ToArray();
    var ledger = H5050EnergyFlowFactory.Build(project, h5056, run.H5059Lighting, external, weights, diagnostics);
    if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
        throw new InvalidOperationException("Validation-only H 5050 replay ledger failed: " + string.Join(" | ", diagnostics.Select(x => x.Code + ":" + x.Message)));
    var kind = request.ClimateBasis == ClimateBasis.Reference ? H5050ScenarioKind.RealReferenceClimate : H5050ScenarioKind.RealSiteClimate;
    var lighting = run.H5059Lighting is null ? MonthlyValues<EnergyKWh>.Zero : Sum(run.H5059Lighting.Zones.Select(x => x.MonthlyLightingEnergyKilowattHours));
    var heating = Sum(h5056.Zones.Select(x => x.HeatingEnergyDemandKilowattHours));
    var baseElectricity = external.HouseholdOrOperationalElectricity ?? MonthlyValues<EnergyKWh>.Zero;
    var productionBuildingState = request.ClimateBasis == ClimateBasis.Reference
        ? run.H5050FinalEnergy!.RealReferenceClimate!.BuildingDemandState
        : run.H5050FinalEnergy!.RealSiteClimate!.BuildingDemandState;
    var input = new H5050ScenarioInput(
        kind, ledger, heating, MonthlyValues<EnergyKWh>.Zero, lighting, baseElectricity,
        project.Building.ConditionedGrossFloorAreaSquareMetres, true,
        mapPublishedDemand
            ? "Validation-only H 5057-2 published-Qh* integrated replay."
            : "Validation-only H 5057-2 system-component integrated replay with production B 8110 demand retained.",
        productionBuildingState);
    var scenario = new H5050ScenarioCalculator().Calculate(input) with
    {
        ExecutionProfileId = mapPublishedDemand
            ? "AT2025-H5050-H5057-Part2Compatibility-PublishedQhStarMapped-v1"
            : "AT2025-H5050-H5057-Part2Compatibility-ComponentsOnly-v1"
    };
    return new ReplayResult(scenario, rlt.ExecutionProfileId, h5056.Zones.Single().ExecutionProfileId);
}

static MonthlyDemandResult MapPublishedDemand(MonthlyDemandResult production, ComponentVector snapshot)
{
    var heating = new MonthlyValues<EnergyKWh>(snapshot.QhStar);
    var cooling = new MonthlyValues<EnergyKWh>(snapshot.Qc);
    if (production.Zones.Count != 1)
        throw new InvalidOperationException("The Phase 3.30 published-Qh* replay is defined only for the single-zone H 5057-2 validation building.");
    var zone = production.Zones.Single() with
    {
        HeatingDemand = heating,
        CoolingDemand = cooling,
        AnnualHeatingDemandKilowattHours = heating.AnnualSum,
        AnnualCoolingDemandKilowattHours = cooling.AnnualSum,
        HeatingBranchByMonth = Enumerable.Repeat("VALIDATION_ONLY_H5057_2_PUBLISHED_QHSTAR", 12).ToArray(),
        CoolingBranchByMonth = Enumerable.Repeat("VALIDATION_ONLY_H5057_2_PUBLISHED_QC", 12).ToArray()
    };
    return production with
    {
        HeatingDemand = heating,
        CoolingDemand = cooling,
        AnnualHeatingDemandKilowattHours = heating.AnnualSum,
        AnnualCoolingDemandKilowattHours = cooling.AnnualSum,
        Zones = new[] { zone }
    };
}

static H5057RltResult BuildSnapshotRlt(H5057RltResult production, ComponentVector snapshot)
{
    if (production.Zones.Count != 1)
        throw new InvalidOperationException("The Phase 3.30 H 5057-2 replay is defined only for the single-zone validation building.");
    var p = production.Zones.Single();
    var z = p with
    {
        FanFinalEnergyHeating = new MonthlyValues<EnergyKWh>(snapshot.QLFh),
        FanFinalEnergyCooling = new MonthlyValues<EnergyKWh>(snapshot.QLFc),
        UsefulHeatingConditioning = new MonthlyValues<EnergyKWh>(snapshot.QHrlt),
        UsefulCoolingConditioning = new MonthlyValues<EnergyKWh>(snapshot.QCrlt),
        UsefulHumidification = new MonthlyValues<EnergyKWh>(snapshot.QStrlt),
        SourceInputsClosed = true,
        CoverageNote = "Validation-only exact replay of the frozen H 5057-2 published-generator snapshot."
    };
    return production with
    {
        Zones = new[] { z },
        SourceSurfaceClosed = true,
        H5057_2NumericallyAccepted = true,
        ExecutionProfileId = H5057ExecutionProfiles.Part2Compatibility.ProfileId
    };
}

static EawProject LoadProject(string root)
{
    var path = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", "B8110_6_2_NWG_V1", "heating-3.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(path));
    if (project.Location.CadastralCommunityNumber.HasValue) return project;
    var repo = new At2025ClimateDataRepository();
    var matches = repo.FindLocationsByName(project.Location.Municipality)
        .Where(x => project.Location.ElevationMetres >= x.ElevationMinimumMetres && project.Location.ElevationMetres <= x.ElevationMaximumMetres).ToArray();
    if (matches.Length != 1) throw new InvalidOperationException($"Location resolution matches={matches.Length}");
    return project with { Location = project.Location with { CadastralCommunityNumber = matches[0].CadastralCommunityNumber } };
}

static (EawProject Project, H5057RltDefinition Definition) MaterializeH5057Project(EawProject project, int variant)
{
    var ventilation = project.VentilationDefinitions.Single();
    var heatRecovery = variant == 2 ? 0.50 : 0.0;
    var p = project with
    {
        VentilationDefinitions = new[]
        {
            ventilation with
            {
                Mode = VentilationMode.Mechanical,
                MechanicalAirFlowCubicMetresPerHour = 40000.0,
                HeatRecoveryTemperatureEfficiency = heatRecovery,
                HeatRecoveryMoistureEfficiency = 0.0,
                GroundHeatExchangerEfficiencyHeating = variant == 2 ? 0.15 : 0.0,
                GroundHeatExchangerEfficiencyCooling = 0.0,
                NightVentilationAvailable = variant == 2,
                SummerBypassAvailable = false,
                MechanicalVentilatedVolumeFraction = 1.0
            }
        }
    };
    var d = variant switch
    {
        1 => new H5057RltDefinition(ventilation.Id, H5057SystemKind.AirRenewal, H5057ConditioningKind.None,
            "H5057-2 V1", SourceInputsClosed: true, SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        2 => new H5057RltDefinition(ventilation.Id, H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.Heating,
            "H5057-2 V2", SourceInputsClosed: true, Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance,
                SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance, SourceInputsClosed: true), HeatRecoveryKind: H5057HeatRecoveryKind.Heat,
            HeatRecoveryFraction: 0.50, GroundHeatExchangerHeatingEfficiency: 0.15,
            SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
    return (p, d);
}

static ComponentVector ExtractProduction(EawOrchestrationResult run)
{
    var rlt = run.H5057Rlt!;
    return new ComponentVector(
        run.MonthlyDemand!.HeatingDemand.ToArray(), run.MonthlyDemand.CoolingDemand.ToArray(),
        rlt.FanFinalEnergyHeating.ToArray(), rlt.FanFinalEnergyCooling.ToArray(),
        rlt.UsefulHeatingConditioning.ToArray(), rlt.UsefulCoolingConditioning.ToArray(),
        rlt.UsefulHumidification.ToArray());
}

static ComponentVector ReadSnapshot(JsonElement variant, ClimateBasis climate)
{
    var node = variant.GetProperty(climate == ClimateBasis.Reference ? "reference" : "site");
    double[] V(string name) => node.GetProperty(name).EnumerateArray().Select(x => x.GetDouble()).ToArray();
    return new ComponentVector(V("QhStar"), V("Qc"), V("QLFh"), V("QLFc"), V("QHrlt"), V("QCrlt"), V("QStrlt"));
}

static IReadOnlyList<ComponentComparison> CompareComponents(ComponentVector actual, ComponentVector expected, double tolerance)
{
    var list = new List<ComponentComparison>();
    void Add(string name, IReadOnlyList<double> a, IReadOnlyList<double> e)
    {
        var cells = Enumerable.Range(0, 12).Select(i => new Cell(i + 1, a[i], e[i], a[i] - e[i], Math.Abs(a[i] - e[i]) <= tolerance)).ToArray();
        list.Add(new ComponentComparison(name, cells, cells.Max(x => Math.Abs(x.Delta)), cells.All(x => x.WithinTolerance)));
    }
    Add("QhStar", actual.QhStar, expected.QhStar); Add("Qc", actual.Qc, expected.Qc);
    Add("QLFh", actual.QLFh, expected.QLFh); Add("QLFc", actual.QLFc, expected.QLFc);
    Add("QHrlt", actual.QHrlt, expected.QHrlt); Add("QCrlt", actual.QCrlt, expected.QCrlt); Add("QStrlt", actual.QStrlt, expected.QStrlt);
    return list;
}

static FirstComponentDivergence? FindFirstDivergence(IReadOnlyList<ComponentComparison> comparisons)
{
    var order = new[] { "QhStar", "Qc", "QLFh", "QLFc", "QHrlt", "QCrlt", "QStrlt" };
    foreach (var name in order)
    {
        var c = comparisons.Single(x => x.Component == name);
        var cell = c.Cells.FirstOrDefault(x => !x.WithinTolerance);
        if (cell is not null) return new FirstComponentDivergence(name, cell.Month, cell.Actual, cell.Expected, cell.Delta);
    }
    return null;
}

static TargetReport ResolveTarget(JsonElement resultSet, ClimateBasis climate)
{
    var key = climate == ClimateBasis.Reference ? "reference" : "site";
    var table = resultSet.GetProperty("tables").GetProperty(key);
    var rows = table.GetProperty("rows");
    var certificate = resultSet.GetProperty("tables").GetProperty("certificate").GetProperty("metrics").EnumerateArray();
    var eebKey = climate == ClimateBasis.Reference ? "EEBRK" : "EEBSK";
    var eeb = certificate.First(x => x.GetProperty("quantity").GetString() == eebKey).GetProperty("value").GetDouble();
    var metrics = new Metrics(eeb,
        rows.GetProperty("PEB_total").GetProperty("EEB").GetDouble(),
        rows.GetProperty("PEB_nonrenewable").GetProperty("EEB").GetDouble(),
        rows.GetProperty("PEB_renewable").GetProperty("EEB").GetDouble(),
        rows.GetProperty("CO2eq").GetProperty("EEB").GetDouble());
    var columns = table.GetProperty("columns").EnumerateArray().Select(x => x.GetString()!).ToArray();
    var breakdown = columns.ToDictionary(
        c => c,
        c => new TargetIndicatorRow(
            rows.GetProperty("PEB_total").GetProperty(c).GetDouble(),
            rows.GetProperty("PEB_nonrenewable").GetProperty(c).GetDouble(),
            rows.GetProperty("PEB_renewable").GetProperty(c).GetDouble(),
            rows.GetProperty("CO2eq").GetProperty(c).GetDouble()));
    return new TargetReport(metrics, table.GetProperty("tableNumber").GetInt32(), breakdown);
}

static IReadOnlyList<TargetLedgerDecompositionRow> DecomposeAnnualTarget(TargetReport target, IReadOnlyList<LedgerRow> productionLedger)
{
    // H 5050-2 publishes rounded indicator contributions, not a monthly carrier ledger.
    // The final-energy target values below are therefore algebraic reconstructions from the
    // published PEB_total rows and the OIB 2025 conversion factors. They are annual and approximate.
    double Peb(string column) => target.IndicatorRows.TryGetValue(column, out var row) ? row.PebTotal : 0.0;
    double Prod(H5050EnergyUse use, H5050EnergyCarrier carrier) => productionLedger
        .Where(x => !x.IsExport && x.Use == use.ToString() && x.Carrier == carrier.ToString())
        .Sum(x => x.SpecificKilowattHoursPerSquareMetreYear);
    var electricity = H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity).PrimaryTotal;
    var districtHeat = H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.DistrictHeatChp).PrimaryTotal;
    var rows = new[]
    {
        new TargetLedgerDecompositionRow("DistrictHeatHeatingAndDhw", (Peb("HEB_TW") + Peb("HEB_RH")) / districtHeat,
            Prod(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.DistrictHeatChp), true,
            "(PEB_total[HEB_TW] + PEB_total[HEB_RH]) / 0.71; annual reconstruction from rounded H 5050-2 rows"),
        new TargetLedgerDecompositionRow("HeatingAuxiliaryElectricity", (Peb("HEB_TW_HE") + Peb("HEB_RH_HE")) / electricity,
            Prod(H5050EnergyUse.HeatingAuxiliary, H5050EnergyCarrier.Electricity), true,
            "(PEB_total[HEB_TW_HE] + PEB_total[HEB_RH_HE]) / 1.43; annual reconstruction from rounded H 5050-2 rows"),
        new TargetLedgerDecompositionRow("HumidificationElectricity", Peb("BefEB") / electricity,
            Prod(H5050EnergyUse.Humidification, H5050EnergyCarrier.Electricity), false,
            "PEB_total[BefEB] / 1.43; BefEB contributes to PEB/CO2 but is excluded from the current EEB requirement indicator"),
        new TargetLedgerDecompositionRow("OperationalElectricity", Peb("BSB") / electricity,
            Prod(H5050EnergyUse.OperationalElectricity, H5050EnergyCarrier.Electricity), true,
            "PEB_total[BSB] / 1.43; annual reconstruction from rounded H 5050-2 rows"),
        new TargetLedgerDecompositionRow("LightingElectricity", Peb("BelEB") / electricity,
            Prod(H5050EnergyUse.Lighting, H5050EnergyCarrier.Electricity), true,
            "PEB_total[BelEB] / 1.43; annual reconstruction from rounded H 5050-2 rows")
    };
    return rows.Select(x => x with { DeltaProductionMinusTarget = x.ProductionSpecificFinalEnergy - x.TargetSpecificFinalEnergy }).ToArray();
}

static IReadOnlyList<LedgerComparison> CompareLedgers(H5050EnergyCarrierLedger production, H5050EnergyCarrierLedger replay, double tolerance)
{
    var keys = production.Flows.Concat(replay.Flows).Select(x => (x.Use, x.Carrier, x.IsExport)).Distinct()
        .OrderBy(x => x.Use).ThenBy(x => x.Carrier).ThenBy(x => x.IsExport).ToArray();
    var result = new List<LedgerComparison>();
    foreach (var key in keys)
    {
        var a = Monthly(production, key.Use, key.Carrier, key.IsExport);
        var b = Monthly(replay, key.Use, key.Carrier, key.IsExport);
        var cells = Enumerable.Range(0, 12).Select(i => new Cell(i + 1, a[i], b[i], a[i] - b[i], Math.Abs(a[i] - b[i]) <= tolerance)).ToArray();
        var first = cells.FirstOrDefault(x => !x.WithinTolerance);
        result.Add(new LedgerComparison(key.Use.ToString(), key.Carrier.ToString(), key.IsExport, cells,
            cells.Max(x => Math.Abs(x.Delta)), cells.All(x => x.WithinTolerance),
            first is null ? null : new FirstLedgerDivergence(key.Use.ToString(), key.Carrier.ToString(), key.IsExport, first.Month, first.Actual, first.Expected, first.Delta)));
    }
    return result;
}

static double[] Monthly(H5050EnergyCarrierLedger ledger, H5050EnergyUse use, H5050EnergyCarrier carrier, bool export)
{
    var values = new double[12];
    foreach (var flow in ledger.Flows.Where(x => x.Use == use && x.Carrier == carrier && x.IsExport == export))
        for (var i = 0; i < 12; i++) values[i] += flow.EnergyKilowattHours[i];
    return values;
}

static IReadOnlyList<LedgerRow> SummarizeLedger(H5050EnergyCarrierLedger ledger, double area) =>
    ledger.Flows.GroupBy(x => new { x.Use, x.Carrier, x.IsExport })
        .Select(g => new LedgerRow(g.Key.Use.ToString(), g.Key.Carrier.ToString(), g.Key.IsExport,
            g.Sum(x => x.EnergyKilowattHours.AnnualSum), g.Sum(x => x.EnergyKilowattHours.AnnualSum) / area,
            g.Select(x => x.SourceId).Distinct().OrderBy(x => x).ToArray()))
        .OrderBy(x => x.Use).ThenBy(x => x.Carrier).ToArray();

static double CarrierIdentityError(IReadOnlyList<LedgerRow> rows)
{
    // Ledger rows are direct group sums; this guard detects non-finite or negative imported rows.
    var max = 0.0;
    foreach (var row in rows)
    {
        if (!double.IsFinite(row.AnnualKilowattHours) || !double.IsFinite(row.SpecificKilowattHoursPerSquareMetreYear)) return double.PositiveInfinity;
        if (!row.IsExport) max = Math.Max(max, Math.Max(0.0, -row.AnnualKilowattHours));
    }
    return max;
}

static void WriteFirstDivergenceCsv(string path, IReadOnlyList<CaseReport> reports)
{
    var b = new StringBuilder("Combination,Variant,Climate,UpstreamComponent,UpstreamMonth,Production,Part2Compatibility,UpstreamDelta,LedgerUse,LedgerCarrier,LedgerMonth,ProductionLedgerKWh,ReplayLedgerKWh,LedgerDeltaKWh,ProductionMaxMetricDelta,PublishedReplayMaxMetricDelta\n");
    foreach (var c in reports)
    foreach (var x in c.Climates)
    {
        var u = x.FirstComponentDivergence; var l = x.FirstCarrierLedgerDivergence;
        b.AppendLine(string.Join(',', c.Combination, c.Variant, x.Climate, Csv(u?.Component ?? "NONE"), u?.Month ?? 0,
            R(u?.Production ?? 0), R(u?.Part2Compatibility ?? 0), R(u?.Delta ?? 0), Csv(l?.Use ?? "NONE"), Csv(l?.Carrier ?? "NONE"), l?.Month ?? 0,
            R(l?.Production ?? 0), R(l?.Replay ?? 0), R(l?.Delta ?? 0), R(x.Production.MetricDelta.MaxAbs()), R(x.PublishedQhStarReplay.MetricDelta.MaxAbs())));
    }
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteLedgerCsv(string path, IReadOnlyList<CaseReport> reports)
{
    var b = new StringBuilder("Combination,Variant,Climate,Use,Carrier,IsExport,Month,ProductionKWh,Part2PublishedQhStarReplayKWh,DeltaKWh,WithinTolerance\n");
    foreach (var c in reports)
    foreach (var x in c.Climates)
    foreach (var row in x.ProductionToPublishedReplayLedgerComparison)
    foreach (var cell in row.Cells)
        b.AppendLine(string.Join(',', c.Combination, c.Variant, x.Climate, Csv(row.Use), Csv(row.Carrier), row.IsExport, cell.Month,
            R(cell.Actual), R(cell.Expected), R(cell.Delta), cell.WithinTolerance));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static void WriteAnnualTargetLedgerCsv(string path, IReadOnlyList<CaseReport> reports)
{
    var b = new StringBuilder("Combination,Variant,Climate,SourceTable,Category,IncludedInCurrentEEBIndicator,TargetSpecificFinalEnergyApprox,ProductionSpecificFinalEnergy,DeltaProductionMinusTarget,Derivation\n");
    foreach (var c in reports)
    foreach (var x in c.Climates)
    foreach (var row in x.AnnualTargetLedgerDecomposition)
        b.AppendLine(string.Join(',', c.Combination, c.Variant, x.Climate, x.H5050Target.SourceTableNumber, Csv(row.Category),
            row.IncludedInCurrentEebIndicator.ToString().ToLowerInvariant(), R(row.TargetSpecificFinalEnergy),
            R(row.ProductionSpecificFinalEnergy), R(row.DeltaProductionMinusTarget), Csv(row.Derivation)));
    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
}

static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
{
    var values = new double[12];
    foreach (var vector in vectors) for (var i = 0; i < 12; i++) values[i] += vector[i];
    return new MonthlyValues<EnergyKWh>(values);
}

static string Sha256(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
static string R(double value) => value.ToString("R", CultureInfo.InvariantCulture);
static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (d is not null) { if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName; d = d.Parent; } throw new DirectoryNotFoundException(); }

sealed record CaseSpec(string Combination, int Variant);
sealed record ComponentVector(double[] QhStar, double[] Qc, double[] QLFh, double[] QLFc, double[] QHrlt, double[] QCrlt, double[] QStrlt);
sealed record Cell(int Month, double Actual, double Expected, double Delta, bool WithinTolerance);
sealed record ComponentComparison(string Component, IReadOnlyList<Cell> Cells, double MaxAbsoluteDelta, bool Accepted);
sealed record FirstComponentDivergence(string Component, int Month, double Production, double Part2Compatibility, double Delta);
sealed record FirstLedgerDivergence(string Use, string Carrier, bool IsExport, int Month, double Production, double Replay, double Delta);
sealed record LedgerComparison(string Use, string Carrier, bool IsExport, IReadOnlyList<Cell> Cells, double MaxAbsoluteDelta, bool Accepted, FirstLedgerDivergence? FirstDivergence);
sealed record LedgerRow(string Use, string Carrier, bool IsExport, double AnnualKilowattHours, double SpecificKilowattHoursPerSquareMetreYear, IReadOnlyList<string> Sources);
sealed record Metrics(double Eeb, double Peb, double NonRenewable, double Renewable, double Co2)
{
    public static Metrics From(H5050ScenarioResult x) => new(x.FinalEnergyKilowattHoursPerSquareMetreYear, x.PrimaryEnergyKilowattHoursPerSquareMetreYear, x.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear, x.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear, x.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
    public static Metrics operator -(Metrics a, Metrics b) => new(a.Eeb-b.Eeb, a.Peb-b.Peb, a.NonRenewable-b.NonRenewable, a.Renewable-b.Renewable, a.Co2-b.Co2);
    public double MaxAbs() => new[] { Eeb, Peb, NonRenewable, Renewable, Co2 }.Max(Math.Abs);
}
sealed record TargetIndicatorRow(double PebTotal, double PebNonRenewable, double PebRenewable, double Co2);
sealed record TargetReport(Metrics Metrics, int SourceTableNumber, IReadOnlyDictionary<string, TargetIndicatorRow> IndicatorRows);
sealed record TargetLedgerDecompositionRow(
    string Category,
    double TargetSpecificFinalEnergy,
    double ProductionSpecificFinalEnergy,
    bool IncludedInCurrentEebIndicator,
    string Derivation,
    double DeltaProductionMinusTarget = 0.0);
sealed record BranchReport(string Branch, Metrics Metrics, Metrics MetricDelta, IReadOnlyList<LedgerRow> Ledger, string H5057ProfileId, string H5056ProfileId, string ClaimBoundary);
sealed record ReplayResult(H5050ScenarioResult Scenario, string H5057ProfileId, string H5056ProfileId);
sealed record ClimateReport(
    string Climate,
    ComponentVector ProductionComponents,
    ComponentVector Part2CompatibilityComponents,
    IReadOnlyList<ComponentComparison> ComponentComparisons,
    FirstComponentDivergence? FirstComponentDivergence,
    BranchReport Production,
    BranchReport ComponentsOnlyReplay,
    BranchReport PublishedQhStarReplay,
    TargetReport H5050Target,
    IReadOnlyList<TargetLedgerDecompositionRow> AnnualTargetLedgerDecomposition,
    IReadOnlyList<LedgerComparison> ProductionToPublishedReplayLedgerComparison,
    FirstLedgerDivergence? FirstCarrierLedgerDivergence,
    double SteamHumidificationEndEnergyFactor,
    IReadOnlyList<string> Diagnostics);
sealed record CaseReport(string Combination, int Variant, IReadOnlyList<ClimateReport> Climates);
sealed record Report(
    string SchemaVersion,
    string Release,
    DateTimeOffset GeneratedUtc,
    string ProductionProfileId,
    string CompatibilityProfileId,
    string H5057TargetCorpusSha256,
    string CompatibilityPayloadSha256,
    string H5050OracleSha256,
    double MonthlyToleranceKWh,
    int ProductionMatchingPart2CellsForSelectedCases,
    int ProductionToPart2CellsForSelectedCases,
    double MaxProductionToCompatibilityComponentDeltaKWh,
    double SteamHumidificationEndEnergyFactor,
    double MaxCarrierIdentityErrorKWh,
    IReadOnlyList<CaseReport> Cases,
    bool CompatibilityBlockedInProductionContext,
    string ClaimBoundary);
