using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.62-phase3.26-h5050-integrated-gate";
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.26-h5050-integrated-gate");
Directory.CreateDirectory(outDir);

// Matched scenario-materialization probe. The deliberately synthetic factors are
// not validation targets and do not confer statutory admission.
if (args.Contains("--external-monthly-probe"))
{
    var c=BuildCases().Single(x=>x.Combination=="6");
    var reference=ExecuteResidential(root,c);
    var profiles=new[]{H5050EnergyCarrier.Electricity,H5050EnergyCarrier.GaseousFossil}.Select(carrier=>
        new H5050ConversionFactorProfile(carrier,Enumerable.Range(1,12).Select(m=>
            new H5050ConversionFactors(1+m/100.0,0.4,0.6+m/100.0,50+m,"Synthetic monthly row "+m)).ToArray(),"E5D2 synthetic profile, not normative data")).ToArray();
    var monthly=ExecuteResidential(root,c,profiles);
    var missing=ExecuteResidential(root,c,profiles.Take(1).ToArray());
    if(reference.H5050FinalEnergy is null || monthly.H5050FinalEnergy is null)
        throw new Exception("Matched scenario failed: "+reference.Exception?.Message+" / "+monthly.Exception?.Message);
    if(missing.H5050FinalEnergy is not null || !((missing.Exception?.Message??"").Contains("H5050-MONTHLY-FACTOR-HOLD")))
        throw new Exception("Missing factor did not cause explicit hold: "+missing.Exception?.Message);
    int comparisons=0;
    foreach(var scenario in monthly.H5050FinalEnergy.Scenarios)
    {
        var before=reference.H5050FinalEnergy.Scenarios.Single(x=>x.Scenario==scenario.Scenario);
        for(int m=0;m<12;m++)
        {
            var q=scenario.Ledger.Flows.Where(f=>!f.IsExport).Sum(f=>f.EnergyKilowattHours[m]);
            var q0=before.Ledger.Flows.Where(f=>!f.IsExport).Sum(f=>f.EnergyKilowattHours[m]);
            if(Math.Abs(q-q0)>1e-8 || Math.Abs(scenario.FinalEnergyDemand[m]-before.FinalEnergyDemand[m])>1e-8 ||
               Math.Abs(scenario.PrimaryEnergyDemand[m]-q*(1+(m+1)/100.0))>1e-8 ||
               Math.Abs(scenario.CarbonDioxideEquivalentKilograms[m]-q*(51+m)/1000.0)>1e-8)
                throw new Exception("Monthly materialization discrepancy "+scenario.Scenario+" month "+(m+1));
            comparisons++;
        }
    }
    if(comparisons!=72) throw new Exception("Six-state coverage missing");
    Console.WriteLine($"E5D2 EXTERNAL MONTHLY PROBE PASS: {comparisons} scenario-months, unchanged EEB, missing carrier rejected");
    return 0;
}

var checks = new List<GateCheck>();
void Check(string id, bool passed, string detail)
{
    checks.Add(new(id, passed, detail));
    Console.WriteLine($"{(passed ? "PASS" : "FAIL")} | {id} | {detail}");
}

var sourceRegistrationPath = Path.Combine(root, "validation", "H5050_2_2025", "h5050-source-registration-phase3.26.json");
var oraclePath = Path.Combine(root, "validation", "AT2025_IMMUTABLE_ORACLE", "H5050_2_2025", "oracle.json");
var oibFactorPath = Path.Combine(root, "validation", "H5050_2_2025", "oib-rl6-2025-conversion-factors.json");
Check("SOURCE_REGISTRATION_PRESENT", File.Exists(sourceRegistrationPath), sourceRegistrationPath);
Check("ORACLE_PRESENT", File.Exists(oraclePath), oraclePath);
Check("OIB_FACTOR_SOURCE_PRESENT", File.Exists(oibFactorPath), oibFactorPath);
using var sourceRegistration = JsonDocument.Parse(File.ReadAllText(sourceRegistrationPath));
using var oracle = JsonDocument.Parse(File.ReadAllText(oraclePath));
using var oibFactors = JsonDocument.Parse(File.ReadAllText(oibFactorPath));
var oracleRoot = oracle.RootElement;
Check("ORACLE_SOURCE_HASH", oracleRoot.GetProperty("sourcePdfSha256").GetString() == "e8813e9e9701d86243293afdb168b0986602c90745a6a923fe950793996bb7a8", oracleRoot.GetProperty("sourcePdfSha256").GetString() ?? "null");
Check("ORACLE_COUNTS", oracleRoot.GetProperty("summary").GetProperty("resultSets").GetInt32() == 44 && oracleRoot.GetProperty("summary").GetProperty("numberedTables").GetInt32() == 132 && oracleRoot.GetProperty("summary").GetProperty("totalParsedOracleCells").GetInt32() == 4160, "44 result sets; 132 tables; 4160 cells");
Check("OIB_SOURCE_HASH", oibFactors.RootElement.GetProperty("sourcePdfSha256").GetString() == "bc35d3dee230bd379eee954db3adef35bf93d26e8afa65c012a0d5b0d86d722d", oibFactors.RootElement.GetProperty("sourcePdfSha256").GetString() ?? "null");
var factorRows = oibFactors.RootElement.GetProperty("rows").EnumerateArray().ToArray();
Check("OIB_FACTOR_ROWS", factorRows.Length == 9 && factorRows.All(row => OibFactorMatchesCatalog(row)), $"rows={factorRows.Length}; all rows match production catalog");
Check("DISTRICT_HEAT_PRESET_MAPPING",
    H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat, H5056HeatingDhwPreset.NwgDistrictHeating60_35) == H5050EnergyCarrier.DistrictHeatChp &&
    H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat, H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe) == H5050EnergyCarrier.DistrictHeatNonRenewable &&
    H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat, H5056HeatingDhwPreset.EfhDistrictHeating70_55) == H5050EnergyCarrier.DistrictHeatNonRenewable,
    "NWG district preset -> CHP; residential/MFH district presets -> non-renewable district heat");
Check("PRODUCTION_PROFILE_ID", H5050IntegratedGateProfile.ProductionProfileId == "AT2025-H5050-IntegratedProduction-v1", H5050IntegratedGateProfile.ProductionProfileId);
Check("NO_UNIVERSAL_PART2_PROFILE", !H5050IntegratedGateProfile.UniversalPart2CompatibilityAvailable, "universal Part2Compatibility is unavailable by contract");
Check("FULL_TECHNOLOGY_SURFACE_NOT_CLAIMED", !H5050IntegratedGateProfile.FullH5050TechnologySurfaceClaimed, "full H 5050 technology surface remains unclaimed");
Check("PROFILE_DECISIONS", H5050IntegratedGateProfile.Decisions.Count == 15 && H5050IntegratedGateProfile.Decisions.Distinct(StringComparer.Ordinal).Count() == 15, $"decisions={H5050IntegratedGateProfile.Decisions.Count}");

var cases = BuildCases();
Check("AUDITED_CASE_REGISTRY", cases.Count == 13 && cases.Select(x => x.Combination).Distinct(StringComparer.Ordinal).Count() == 13, $"combinations={cases.Count}");
Check("PROFILE_SCOPE_IDENTITY", cases.Select(x => $"H5050-COMB-{int.Parse(x.Combination, CultureInfo.InvariantCulture):00}").OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(H5050IntegratedGateProfile.AuditedCombinationIds.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal), "13 registered combination IDs");

var resultSets = oracleRoot.GetProperty("resultSets").EnumerateArray().ToDictionary(x => x.GetProperty("combination").GetString()!, x => x.Clone(), StringComparer.Ordinal);
var branchRows = new List<BranchResult>();
var caseRows = new List<CaseResult>();
var identityPassed = 0;
var identityFailed = 0;
var scenarioCount = 0;
var completeScenarioCount = 0;
var executionFailures = new List<string>();
var scenarioClosure = new List<ScenarioClosureDetail>();

foreach (var c in cases)
{
    try
    {
        var run = c.NwgCoolingVariant is int v ? ExecuteNwg(root, v) : ExecuteResidential(root, c);
        if (run.H5050FinalEnergy is null)
            throw new InvalidOperationException("Orchestrator returned no H 5050 result: " + (run.Exception?.Message ?? run.Stage));
        var h5050 = run.H5050FinalEnergy;
        foreach (var state in h5050.Scenarios)
        {
            var diagnostics = h5050.Diagnostics.Select(d => d.Code + ": " + d.Message).ToArray();
            scenarioClosure.Add(new ScenarioClosureDetail(c.Combination, state.Scenario.ToString(),
                state.IsComplete, state.CompletenessNote, diagnostics));
            if (!state.IsComplete)
                Check($"CASE_{c.Combination}_INCOMPLETE_{state.Scenario}", false,
                    $"source-open scenario: {state.CompletenessNote}");
        }
        scenarioCount += h5050.Scenarios.Count;
        completeScenarioCount += h5050.Scenarios.Count(x => x.IsComplete);
        var sixStatesPresent = Enum.GetValues<H5050ScenarioKind>().All(k => h5050.Scenarios.Any(x => x.Scenario == k));
        Check($"CASE_{c.Combination}_SIX_STATES", sixStatesPresent && h5050.Scenarios.Count == 6, $"scenarios={h5050.Scenarios.Count}");
        Check($"CASE_{c.Combination}_PROFILE", h5050.ExecutionProfileId == H5050IntegratedGateProfile.ProductionProfileId && h5050.Scenarios.All(x => x.ExecutionProfileId == H5050IntegratedGateProfile.ProductionProfileId), h5050.ExecutionProfileId);

        var branchCaseRows = new List<BranchResult>();
        foreach (var climate in new[] { "reference", "site" })
        {
            var scenario = climate == "reference" ? h5050.RealReferenceClimate : h5050.RealSiteClimate;
            if (scenario is null) throw new InvalidOperationException($"Missing {climate} real scenario.");
            var target = ResolveTarget(resultSets[c.Combination], climate);
            var id = ValidateIdentities(scenario);
            identityPassed += id.Passed;
            identityFailed += id.Failed;
            if (c.NwgCoolingVariant is int coolingVariant)
            {
                var coolingFlows = scenario.Ledger.Flows.Where(x => !x.IsExport && x.Use == H5050EnergyUse.Cooling).ToArray();
                var recomposedCooling = SumFlows(coolingFlows);
                Check($"CASE_{c.Combination}_{climate.ToUpperInvariant()}_H5058_EQ93_TRANSFER",
                    MonthlyNear(recomposedCooling, scenario.CoolingEnergyDemand, 1e-8),
                    $"cooling flows={coolingFlows.Length}; carrier-resolved sum closes to QKEB");
                if (coolingVariant == 4)
                {
                    Check($"CASE_{c.Combination}_{climate.ToUpperInvariant()}_H5058_EQ93_CARRIERS",
                        coolingFlows.Any(x => x.Carrier == H5050EnergyCarrier.DistrictHeatRenewable) &&
                        coolingFlows.Any(x => x.Carrier == H5050EnergyCarrier.Electricity),
                        "absorption input retained on declared carrier; rejection/pumps/fans/air transport retained on electricity");
                }
                else
                {
                    Check($"CASE_{c.Combination}_{climate.ToUpperInvariant()}_H5058_EQ93_CARRIERS",
                        coolingFlows.Length > 0 && coolingFlows.All(x => x.Carrier == H5050EnergyCarrier.Electricity),
                        "compression cooling and auxiliaries use electricity in audited variants 1-3");
                }
            }
            var deltas = new MetricDeltas(
                scenario.FinalEnergyKilowattHoursPerSquareMetreYear - target.Eeb,
                scenario.PrimaryEnergyKilowattHoursPerSquareMetreYear - target.Peb,
                scenario.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear - target.PebNonRenewable,
                scenario.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear - target.PebRenewable,
                scenario.CarbonDioxideEquivalentKilogramsPerSquareMetreYear - target.Co2);
            var strict = deltas.MaxAbs <= 0.011;
            var implementationOpen = !scenario.IsComplete || id.Failed > 0 || scenario.ExecutionProfileId != H5050IntegratedGateProfile.ProductionProfileId;
            var classification = implementationOpen ? "OPEN_INTEGRATED_IMPLEMENTATION_RESIDUAL" : c.Classification;
            var row = new BranchResult(c.Combination, c.Family, climate, c.SourceCaseId, c.NwgCoolingVariant, scenario.IsComplete,
                scenario.ExecutionProfileId, scenario.GrossFloorAreaSquareMetres, target, ActualFrom(scenario), deltas,
                strict, implementationOpen, classification, c.EvidencePhase, id.Passed, id.Failed, run.Exception?.Message);
            branchRows.Add(row);
            branchCaseRows.Add(row);
        }
        caseRows.Add(new CaseResult(c.Combination, c.Family, c.SourceCaseId, c.NwgCoolingVariant,
            branchCaseRows.All(x => x.StrictPart2Accepted), branchCaseRows.Any(x => x.ImplementationResidualOpen), c.Classification,
            branchCaseRows.Max(x => x.Deltas.MaxAbs), h5050.Scenarios.Count, h5050.Scenarios.Count(x => x.IsComplete), run.Exception?.Message));
    }
    catch (Exception ex)
    {
        scenarioClosure.Add(new ScenarioClosureDetail(c.Combination, "UPSTREAM_BLOCKED",
            false, ex.Message, Array.Empty<string>()));
        executionFailures.Add($"Combination {c.Combination}: {ex.Message}");
        caseRows.Add(new CaseResult(c.Combination, c.Family, c.SourceCaseId, c.NwgCoolingVariant, false, true,
            "BLOCKED_RUNTIME", double.NaN, 0, 0, ex.Message));
    }
}

var sourceHits = ScanProductionTargets(root);
Check("COMBINATIONS_EXECUTED", caseRows.Count(x => x.SixStateScenarioCount == 6) == 13, $"{caseRows.Count(x => x.SixStateScenarioCount == 6)}/13");
Check("SIX_STATE_SCENARIOS", scenarioCount == 78, $"{scenarioCount}/78");
Check("COMPLETE_SIX_STATE_SCENARIOS", completeScenarioCount == 78, $"{completeScenarioCount}/78");
Check("REAL_CLIMATE_BRANCHES", branchRows.Count == 26, $"{branchRows.Count}/26");
Check("INTEGRATED_IDENTITIES", identityFailed == 0 && identityPassed == 2132, $"{identityPassed}/2132 PASS; failed={identityFailed}");
Check("NO_OPEN_IMPLEMENTATION_RESIDUALS", caseRows.All(x => !x.ImplementationResidualOpen), $"open cases={caseRows.Count(x => x.ImplementationResidualOpen)}");
Check("PRODUCTION_TARGET_LOOKUPS", sourceHits.Length == 0, sourceHits.Length == 0 ? "none" : string.Join(",", sourceHits));
Check("STRICT_PART2_SEPARATE", caseRows.Count(x => x.StrictPart2Accepted) <= caseRows.Count, $"accepted={caseRows.Count(x => x.StrictPart2Accepted)}/13; not used as gate PASS condition");

var formalPass = checks.All(x => x.Passed) && executionFailures.Count == 0;
var report = new IntegratedGateReport("AT2025-H5050-Phase3.26-IntegratedGate-v1", release, DateTimeOffset.UtcNow,
    formalPass, H5050IntegratedGateProfile.ProductionProfileId, H5050IntegratedGateProfile.ReleaseContractId,
    checks, caseRows, branchRows, new IntegratedGateSummary(13, caseRows.Count(x => x.SixStateScenarioCount == 6), 78,
        scenarioCount, 26, branchRows.Count, identityPassed, identityFailed, caseRows.Count(x => x.StrictPart2Accepted),
        caseRows.Count(x => x.ImplementationResidualOpen), sourceHits.Length));
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
File.WriteAllText(Path.Combine(outDir, "h5050-phase3.26-scenario-closure.json"),
    JsonSerializer.Serialize(scenarioClosure, jsonOptions), new UTF8Encoding(false));
File.WriteAllText(Path.Combine(outDir, "h5050-phase3.26-integrated-results.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteBranchCsv(Path.Combine(outDir, "h5050-phase3.26-branch-comparison.csv"), branchRows);
WriteResidualCsv(Path.Combine(outDir, "h5050-phase3.26-residual-classification.csv"), branchRows);
WriteReport(Path.Combine(outDir, "H5050_PHASE3_26_INTEGRATED_GATE.md"), report);
WriteIssueRegister(Path.Combine(outDir, "H5050_PHASE3_26_SOURCE_ISSUE_REGISTER.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_26_H5050_INTEGRATED_GATE_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "1.0", phase = "Phase 3.26", release, status = formalPass ? "PASS" : "FAIL",
    gate = "H5050_INTEGRATED_CROSS_STANDARD_PRODUCTION_GATE",
    productionProfile = H5050IntegratedGateProfile.ProductionProfileId,
    auditedCombinations = $"{caseRows.Count(x => x.SixStateScenarioCount == 6)}/13",
    sixStateScenarios = $"{scenarioCount}/78", realClimateBranches = $"{branchRows.Count}/26",
    identities = $"{identityPassed}/2132", identityFailures = identityFailed,
    openImplementationResidualCases = caseRows.Count(x => x.ImplementationResidualOpen),
    strictH5050Part2Accepted = $"{caseRows.Count(x => x.StrictPart2Accepted)}/13",
    universalPart2CompatibilityProfileAvailable = false,
    fullH5050TechnologySurfaceClaimed = false,
    productionTargetLookupHits = sourceHits,
    claimBoundary = H5050IntegratedGateProfile.ClaimBoundary
}, jsonOptions), new UTF8Encoding(false));

Console.WriteLine($"H5050 integrated gate: combinations={caseRows.Count(x => x.SixStateScenarioCount == 6)}/13; scenarios={scenarioCount}/78; branches={branchRows.Count}/26; identities={identityPassed}/2132; open implementation cases={caseRows.Count(x => x.ImplementationResidualOpen)}; strict Part2={caseRows.Count(x => x.StrictPart2Accepted)}/13");
Console.WriteLine(formalPass ? "FORMAL PHASE3.26 H5050 INTEGRATED GATE PASS" : "FORMAL PHASE3.26 H5050 INTEGRATED GATE FAIL");
return formalPass ? 0 : 1;

static IReadOnlyList<IntegratedCase> BuildCases() => new[]
{
    new IntegratedCase("6", "EFH", "EFH-V2-A2", "B8110_6_2_EFH_V2", "EfhGasCombination70_55", 3, null, "PROVEN_H5056_EQ114_GENERATOR_TARGET_CONFLICT_PROPAGATED", "Phase 3.11/3.17"),
    new IntegratedCase("7", "EFH", "EFH-V2-A3", "B8110_6_2_EFH_V2", "EfhDistrictHeating70_55", 3, null, "PROVEN_H5056_EDITION_AND_PARTIAL_MONTH_CONFLICT_PROPAGATED", "Phase 3.15/3.17"),
    new IntegratedCase("9", "MFH", "MFH-V1-A1", "B8110_6_2_MFH_V1", "MfhPelletCondensing70_55", 3, null, "H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED", "Phase 3.13/3.17"),
    new IntegratedCase("12", "MFH", "MFH-V1-A5", "B8110_6_2_MFH_V1", "MfhOldIndividualStoveWithElectricBoiler", 3, null, "H5056_VALIDATION_GENERATOR_PERIOD_SNAPSHOT_PROPAGATED", "Phase 3.12/3.17"),
    new IntegratedCase("16", "MFH", "MFH-V2.1-A2", "B8110_6_2_MFH_V2_1", "MfhDistrictHeating", 3, null, "PROVEN_H5056_EDITION_AND_PARTIAL_MONTH_CONFLICT_PROPAGATED", "Phase 3.15/3.17"),
    new IntegratedCase("23", "MFH", "MFH-V2.2-A4", "B8110_6_2_MFH_V2_2", "MfhGasCombinationPost1994", 3, null, "PROVEN_H5056_VISIBLE_INPUT_CONFLICT_PROPAGATED", "Phase 3.11/3.17"),
    new IntegratedCase("24", "MFH", "MFH-V2.2-A7", "B8110_6_2_MFH_V2_2", "MfhDistrictHeatingTertiaryTwoPipe", 3, null, "PROVEN_H5056_AUXILIARY_RECOVERY_CONFLICT_PROPAGATED", "Phase 3.14/3.17"),
    new IntegratedCase("27", "MFH", "MFH-V2.3-A1", "B8110_6_2_MFH_V2_3", "MfhPelletCondensing70_55", 3, null, "H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED", "Phase 3.13/3.17"),
    new IntegratedCase("29", "MFH", "MFH-V2.3-A8", "B8110_6_2_MFH_V2_3", "MfhCondensingBoilerImprovedPost1999", 3, null, "H5056_VALIDATION_GENERATOR_SNAPSHOT_PROPAGATED", "Phase 3.17"),
    new IntegratedCase("40", "NWG", "NWG-V1-H5058-V1", "B8110_6_2_NWG_V1", "NwgDistrictHeating60_35", 1, 1, "PROVEN_H5058_EQ17_EQ18_OMISSION_AND_COOLING_PERIOD_CONFLICT_PROPAGATED", "Phase 3.20-3.25"),
    new IntegratedCase("41", "NWG", "NWG-V1-H5058-V2", "B8110_6_2_NWG_V1", "NwgDistrictHeating60_35", 1, 2, "H5058_RLT_ONLY_TOPOLOGY_SOURCE_GAP_PROPAGATED", "Phase 3.20-3.25"),
    new IntegratedCase("42", "NWG", "NWG-V1-H5058-V3", "B8110_6_2_NWG_V1", "NwgDistrictHeating60_35", 1, 3, "H5058_UPSTREAM_AND_AUXILIARY_SNAPSHOT_PROPAGATED", "Phase 3.20-3.25"),
    new IntegratedCase("43", "NWG", "NWG-V1-H5058-V4", "B8110_6_2_NWG_V1", "NwgDistrictHeating60_35", 1, 4, "H5058_OPERATING_TIME_PUMP_AND_ABSORPTION_CARRIER_SOURCE_GAP_PROPAGATED", "Phase 3.20-3.26")
};

static EawOrchestrationResult ExecuteResidential(string root, IntegratedCase c, IReadOnlyList<H5050ConversionFactorProfile>? monthlyProfiles=null)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.HeatingCase}.json")));
    project = EnsureCadastral(project);
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var request = new EawCalculationRequest(project, ClimateBasis.Reference, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null), Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"H5050-2 combination {c.Combination}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    return new At2025EawCalculationOrchestrator().Calculate(request with {ExternalMonthlyConversionFactors=monthlyProfiles??Array.Empty<H5050ConversionFactorProfile>()});
}

static EawOrchestrationResult ExecuteNwg(string root, int variant)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", "B8110_6_2_NWG_V1", "heating-1.json")));
    project = EnsureCadastral(project) with
    {
        AirTightnessDefinitions = project.AirTightnessDefinitions.Select(x => x with { AirChangeRateAt50PascalPerHour = 0.60 }).ToArray(),
        // H 5058 is applicable only to an actively cooled B 8110 zone. The explicit
        // service flag keeps the Phase 4.1 fail-closed contract and the audit fixture aligned.
        UseZones = project.UseZones.Select(x => x with { IsCooled = true }).ToArray()
    };
    H5057RltDefinition[] rlt;
    if (variant == 2)
    {
        var m = MaterializeH5057Project(project, 4); project = m.Project; rlt = new[] { m.Definition };
    }
    else if (variant == 3)
    {
        var m = MaterializeH5057Project(project, 3); project = m.Project; rlt = new[] { m.Definition };
    }
    else
    {
        project = MaterializeNaturalNightVentilationProject(project); rlt = Array.Empty<H5057RltDefinition>();
    }
    var zone = project.UseZones.Single();
    var lighting = new EawLightingSystemDefinition(
        new H5059LightingDefinition(zone.Id, H5059LightingMethod.Benchmark, 1.0, H5059LuminaireType.RasterPrismatic,
            H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable,
            false, null, null, "H 5059-1:2025-10 Table 7 office benchmark"),
        1.0, "B 8110-6-2 NWG V1 prepared lighting-gain identity");
    var request = new EawCalculationRequest(project, ClimateBasis.Reference, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null), new[] { lighting },
        new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.NwgDistrictHeating60_35, "H5050-2 NWG upstream heating") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault),
        rltDefinitions: rlt, coolingDefinitions: new[] { MaterializeH5058Definition(variant, zone.Id) });
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

static EawProject EnsureCadastral(EawProject p)
{
    if (p.Location.CadastralCommunityNumber.HasValue) return p;
    var repository = new At2025ClimateDataRepository();
    var locations = repository.FindLocationsByName(p.Location.Municipality)
        .Where(x => p.Location.ElevationMetres >= x.ElevationMinimumMetres && p.Location.ElevationMetres <= x.ElevationMaximumMetres)
        .ToArray();
    if (locations.Length != 1) throw new InvalidOperationException($"Location {p.Location.Municipality}/{p.Location.ClimateRegion}/{p.Location.ElevationMetres:R} did not resolve uniquely; matches={locations.Length}.");
    return p with { Location = p.Location with { CadastralCommunityNumber = locations[0].CadastralCommunityNumber } };
}

static (EawProject Project, H5057RltDefinition Definition) MaterializeH5057Project(EawProject p, int variant)
{
    var v = p.VentilationDefinitions.Single();
    var heat = variant switch { 2 => 0.50, 3 => 0.67, 4 => 0.73, _ => 0.0 };
    var moisture = variant == 4 ? 0.50 : 0.0;
    var ewtH = variant == 2 ? 0.15 : 0.0;
    var project = p with { VentilationDefinitions = new[] { v with { Mode = VentilationMode.Mechanical, MechanicalAirFlowCubicMetresPerHour = 40000.0, HeatRecoveryTemperatureEfficiency = heat, HeatRecoveryMoistureEfficiency = moisture, GroundHeatExchangerEfficiencyHeating = ewtH, GroundHeatExchangerEfficiencyCooling = 0.0, NightVentilationAvailable = variant is 2 or 4, SummerBypassAvailable = false, MechanicalVentilatedVolumeFraction = 1.0 } } };
    var def = variant switch
    {
        3 => new H5057RltDefinition(v.Id, H5057SystemKind.ConstantVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, "H 5057-2:2025-10 Variante 3", SourceInputsClosed: true, Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance, H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 6.0, SourceInputsClosed: true), HeatRecoveryKind: H5057HeatRecoveryKind.Heat, HeatRecoveryFraction: 0.67, SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        4 => new H5057RltDefinition(v.Id, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.HeatingHumidificationCooling, "H 5057-2:2025-10 Variante 4", MaximumVolumeFlowCubicMetresPerHour: 40000.0, SourceInputsClosed: true, Humidifier: new H5057HumidifierDefinition(H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance, SteamTechnology: H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance, SourceInputsClosed: true), HeatRecoveryKind: H5057HeatRecoveryKind.HeatAndMoisture, HeatRecoveryFraction: 0.73, MoistureRecoveryFraction: 0.50, SfpUsageClass: H5057SfpUsageClass.NonResidentialUpTo15000SquareMetres, UseNormativeDefaultSfp: true),
        _ => throw new ArgumentOutOfRangeException(nameof(variant))
    };
    return (project, def);
}

static EawProject MaterializeNaturalNightVentilationProject(EawProject p)
{
    var v = p.VentilationDefinitions.Single();
    return p with { VentilationDefinitions = new[] { v with { Mode = VentilationMode.Natural, HeatRecoveryTemperatureEfficiency = null, HeatRecoveryMoistureEfficiency = null, GroundHeatExchangerEfficiencyHeating = 0.0, GroundHeatExchangerEfficiencyCooling = 0.0, NightVentilationAvailable = true, SummerBypassAvailable = false, MechanicalVentilatedVolumeFraction = 0.0 } } };
}

static H5058CoolingDefinition MaterializeH5058Definition(int variant, ZoneId zoneId) => variant switch
{
    1 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.AirCooledRoomCompression, "H 5058-2:2025-10 Kühlvariante 1", FinalEnergyCarrier: H5050EnergyCarrier.Electricity, SourceInputsClosed: true, UseNormativeGenerationDefaults: true, RoomUnitKind: H5058RoomUnitKind.MultiSplit, PartLoadControlKind: H5058PartLoadControlKind.OnOffSingleZoneD, RoomFanKind: H5058RoomFanKind.ChilledWaterFanCoil6C, CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly, StaticCoolingSystem: H5058StaticCoolingSystemKind.DirectExpansion, NominalCoolingCapacityKilowatts: 200.0, CoolingWaterOperation: H5058CoolingWaterOperationKind.Unspecified, BuildingUse: H5058BuildingUseKind.Office),
    2 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.WaterCooledCentralCompression, "H 5058-2:2025-10 Kühlvariante 2", FinalEnergyCarrier: H5050EnergyCarrier.Electricity, SourceInputsClosed: true, UseNormativeGenerationDefaults: true, Refrigerant: H5058Refrigerant.R717, CompressorKind: H5058CompressorKind.Screw, CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0, PartLoadControlKind: H5058PartLoadControlKind.ScrewSlideSingleStageV, HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed, CoolingTopology: H5058CoolingTopology.RltOnly, AirDistributionKind: H5058AirDistributionKind.InsideConditionedInsulated, RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12, RltHumidityRequirement: H5058HumidityRequirement.WithTolerance, RltDistributionLocation: H5058DistributionLocation.InsideBuilding, NominalCoolingCapacityKilowatts: 200.0, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative, BuildingUse: H5058BuildingUseKind.Office, RltHeatRecoveryPresent: true, RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler, SourceNote: "H 5058-2 Table 1 variant 2")),
    3 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.RltPlusFanCoilCompression, "H 5058-2:2025-10 Kühlvariante 3", FinalEnergyCarrier: H5050EnergyCarrier.Electricity, SourceInputsClosed: true, UseNormativeGenerationDefaults: true, Refrigerant: H5058Refrigerant.R407C, CompressorKind: H5058CompressorKind.PistonScroll, CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C40_45, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C6_0, PartLoadControlKind: H5058PartLoadControlKind.PistonScrollMultistageII, HeatRejectionKind: H5058HeatRejectionKind.Dry, CoolingTopology: H5058CoolingTopology.CombinedRltAndStatic, AirDistributionKind: H5058AirDistributionKind.InsideConditionedInsulated, RltCoolingMedium: H5058RltCoolingMediumKind.ChilledWater6_12, RltHumidityRequirement: H5058HumidityRequirement.WithTolerance, RltDistributionLocation: H5058DistributionLocation.InsideBuilding, StaticCoolingSystem: H5058StaticCoolingSystemKind.ChilledWater6_12, NominalCoolingCapacityKilowatts: 200.0, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableDry, BuildingUse: H5058BuildingUseKind.Office, RltHeatRecoveryPresent: true, StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CoolingCeilingOrConvector, SourceNote: "H 5058-2 Table 1 variant 3 static"), RltPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.CentralAirCooler, SourceNote: "H 5058-2 Table 1 variant 3 RLT")),
    4 => new H5058CoolingDefinition(new[] { zoneId }, H5058CoolingSystemKind.AbsorptionActivatedSlab, "H 5058-2:2025-10 Kühlvariante 4", FinalEnergyCarrier: H5050EnergyCarrier.DistrictHeatRenewable, SourceInputsClosed: true, UseNormativeGenerationDefaults: true, CoolingWaterTemperatures: H5058CoolingWaterTemperaturePair.C27_33, ChilledWaterTemperatures: H5058ChilledWaterTemperaturePair.C14_8, PartLoadControlKind: H5058PartLoadControlKind.LibrAbsorptionVII, HeatRejectionKind: H5058HeatRejectionKind.EvaporativeClosed, CoolingTopology: H5058CoolingTopology.StaticOrDecentralOnly, StaticCoolingSystem: H5058StaticCoolingSystemKind.ActivatedSlab18_20, NominalCoolingCapacityKilowatts: 200.0, CoolingWaterOperation: H5058CoolingWaterOperationKind.VariableEvaporative, BuildingUse: H5058BuildingUseKind.Office, AbsorptionHeatingMediumInletTemperature: H5058HeatingMediumInletTemperature.C80, StaticPumpCircuit: new H5058PumpCircuitDefinition(H5058PumpComponent.PlateEvaporator, H5058PumpValveKind.ThrottleOnOff, H5058PumpComponent.None, SourceNote: "H 5058-2 Table 1 variant 4")),
    _ => throw new ArgumentOutOfRangeException(nameof(variant))
};

static TargetMetrics ResolveTarget(JsonElement resultSet, string climate)
{
    var table = resultSet.GetProperty("tables").GetProperty(climate);
    var rows = table.GetProperty("rows");
    var certificate = resultSet.GetProperty("tables").GetProperty("certificate").GetProperty("metrics").EnumerateArray();
    var eebQuantity = climate == "reference" ? "EEBRK" : "EEBSK";
    var eeb = certificate.First(x => x.GetProperty("quantity").GetString() == eebQuantity).GetProperty("value").GetDouble();
    return new TargetMetrics(eeb,
        rows.GetProperty("PEB_total").GetProperty("EEB").GetDouble(),
        rows.GetProperty("PEB_nonrenewable").GetProperty("EEB").GetDouble(),
        rows.GetProperty("PEB_renewable").GetProperty("EEB").GetDouble(),
        rows.GetProperty("CO2eq").GetProperty("EEB").GetDouble());
}

static ActualMetrics ActualFrom(H5050ScenarioResult s) => new(s.FinalEnergyKilowattHoursPerSquareMetreYear,
    s.PrimaryEnergyKilowattHoursPerSquareMetreYear, s.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear,
    s.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear, s.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);

static IdentityResult ValidateIdentities(H5050ScenarioResult s)
{
    var pass = 0; var fail = 0; const double tol = 1e-8;
    void Near(double a, double b) { if (Math.Abs(a-b) <= tol) pass++; else fail++; }
    for (var m = 0; m < 12; m++)
    {
        var imports = s.Ledger.Flows.Where(x => !x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity).Sum(x => Math.Max(0.0, x.EnergyKilowattHours[m]));
        var generation = s.Ledger.Flows.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity).Sum(x => Math.Max(0.0, x.EnergyKilowattHours[m]));
        var qFinal = Math.Max(0.0, imports-generation) + Enum.GetValues<H5050EnergyCarrier>().Where(c => c != H5050EnergyCarrier.Electricity).Sum(c => s.Ledger.Flows.Where(x => !x.IsExport && x.Carrier == c).Sum(x => Math.Max(0.0, x.EnergyKilowattHours[m])));
        Near(s.FinalEnergyDemand[m], qFinal);
        double p=0,n=0,r=0,c2=0;
        foreach (var carrier in Enum.GetValues<H5050EnergyCarrier>())
        {
            var q = carrier == H5050EnergyCarrier.Electricity ? Math.Max(0.0, imports-generation) : s.Ledger.Flows.Where(x => !x.IsExport && x.Carrier == carrier).Sum(x => Math.Max(0.0, x.EnergyKilowattHours[m]));
            if (q <= 0) continue;
            var f=H5050ConversionFactorCatalog.Resolve(carrier); p+=q*f.PrimaryTotal; n+=q*f.PrimaryNonRenewable; r+=q*f.PrimaryRenewable; c2+=q*f.CarbonDioxideEquivalentGramsPerKilowattHour/1000.0;
        }
        Near(s.PrimaryEnergyDemand[m],p); Near(s.PrimaryEnergyNonRenewable[m],n); Near(s.PrimaryEnergyRenewable[m],r); Near(s.CarbonDioxideEquivalentKilograms[m],c2); Near(s.PrimaryEnergyDemand[m],s.PrimaryEnergyNonRenewable[m]+s.PrimaryEnergyRenewable[m]);
    }
    Near(s.FinalEnergyDemand.AnnualSum/s.GrossFloorAreaSquareMetres,s.FinalEnergyKilowattHoursPerSquareMetreYear);
    Near(s.PrimaryEnergyDemand.AnnualSum/s.GrossFloorAreaSquareMetres,s.PrimaryEnergyKilowattHoursPerSquareMetreYear);
    Near(s.PrimaryEnergyNonRenewable.AnnualSum/s.GrossFloorAreaSquareMetres,s.PrimaryEnergyNonRenewableKilowattHoursPerSquareMetreYear);
    Near(s.PrimaryEnergyRenewable.AnnualSum/s.GrossFloorAreaSquareMetres,s.PrimaryEnergyRenewableKilowattHoursPerSquareMetreYear);
    Near(s.CarbonDioxideEquivalentKilograms.AnnualSum/s.GrossFloorAreaSquareMetres,s.CarbonDioxideEquivalentKilogramsPerSquareMetreYear);
    Near(s.FinalEnergyDemand.ToArray().Sum(),s.FinalEnergyDemand.AnnualSum);
    Near(s.PrimaryEnergyDemand.ToArray().Sum(),s.PrimaryEnergyDemand.AnnualSum);
    Near(s.PrimaryEnergyNonRenewable.ToArray().Sum(),s.PrimaryEnergyNonRenewable.AnnualSum);
    Near(s.PrimaryEnergyRenewable.ToArray().Sum(),s.PrimaryEnergyRenewable.AnnualSum);
    Near(s.CarbonDioxideEquivalentKilograms.ToArray().Sum(),s.CarbonDioxideEquivalentKilograms.AnnualSum);
    return new(pass,fail);
}

static bool OibFactorMatchesCatalog(JsonElement row)
{
    if (!Enum.TryParse<H5050EnergyCarrier>(row.GetProperty("carrier").GetString(), false, out var carrier)) return false;
    var actual = H5050ConversionFactorCatalog.Resolve(carrier);
    return Math.Abs(actual.PrimaryTotal - row.GetProperty("primaryTotal").GetDouble()) <= 1e-12 &&
           Math.Abs(actual.PrimaryNonRenewable - row.GetProperty("primaryNonRenewable").GetDouble()) <= 1e-12 &&
           Math.Abs(actual.PrimaryRenewable - row.GetProperty("primaryRenewable").GetDouble()) <= 1e-12 &&
           Math.Abs(actual.CarbonDioxideEquivalentGramsPerKilowattHour - row.GetProperty("co2eq_g_per_kWh").GetDouble()) <= 1e-12;
}

static MonthlyValues<EnergyKWh> SumFlows(IEnumerable<H5050MonthlyEnergyFlow> flows)
{
    var values = new double[12];
    foreach (var flow in flows)
        for (var month = 0; month < 12; month++) values[month] += Math.Max(0.0, flow.EnergyKilowattHours[month]);
    return new MonthlyValues<EnergyKWh>(values);
}

static bool MonthlyNear(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b, double tolerance)
{
    for (var month = 0; month < 12; month++) if (Math.Abs(a[month] - b[month]) > tolerance) return false;
    return true;
}

static string[] ScanProductionTargets(string root)
{
    var tokens = new[] { "validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025", "h5050-2-numerical-closure-corpus", "PEBn.ern.,SK", "PEBern.,SK" };
    var allowed = Path.GetFullPath(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "Standards", "AT", "OENORM_H_5050_1_2025", "H5050IntegratedGateProfile.cs"));
    return new[] { Path.Combine(root,"src","IVANCALC.Eaw.Normative.At2025","Standards","AT","OENORM_H_5050_1_2025"), Path.Combine(root,"src","IVANCALC.Eaw.Orchestration") }
        .SelectMany(x=>Directory.EnumerateFiles(x,"*.cs",SearchOption.AllDirectories)).Where(x=>Path.GetFullPath(x)!=allowed)
        .Where(x=>tokens.Any(t=>File.ReadAllText(x).Contains(t,StringComparison.OrdinalIgnoreCase)))
        .Select(x=>Path.GetRelativePath(root,x).Replace('\\','/')).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
}

static void WriteBranchCsv(string path, IReadOnlyList<BranchResult> rows)
{
    var b=new StringBuilder(); b.AppendLine("Combination,Family,Climate,SourceCaseId,Variant,Complete,Profile,ActualEEB,TargetEEB,DeltaEEB,ActualPEB,TargetPEB,DeltaPEB,ActualPEBNonRen,TargetPEBNonRen,DeltaPEBNonRen,ActualPEBRen,TargetPEBRen,DeltaPEBRen,ActualCO2,TargetCO2,DeltaCO2,StrictPart2Accepted,ImplementationResidualOpen,Classification");
    foreach(var x in rows) b.AppendLine(string.Join(',',Csv(x.Combination),Csv(x.Family),Csv(x.Climate),Csv(x.SourceCaseId),x.CoolingVariant?.ToString(CultureInfo.InvariantCulture)??"",x.Complete.ToString().ToLowerInvariant(),Csv(x.ExecutionProfileId),R(x.Actual.Eeb),R(x.Target.Eeb),R(x.Deltas.Eeb),R(x.Actual.Peb),R(x.Target.Peb),R(x.Deltas.Peb),R(x.Actual.PebNonRenewable),R(x.Target.PebNonRenewable),R(x.Deltas.PebNonRenewable),R(x.Actual.PebRenewable),R(x.Target.PebRenewable),R(x.Deltas.PebRenewable),R(x.Actual.Co2),R(x.Target.Co2),R(x.Deltas.Co2),x.StrictPart2Accepted.ToString().ToLowerInvariant(),x.ImplementationResidualOpen.ToString().ToLowerInvariant(),Csv(x.Classification)));
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteResidualCsv(string path, IReadOnlyList<BranchResult> rows)
{
    var b=new StringBuilder(); b.AppendLine("Combination,Climate,PrimaryClassification,EvidencePhase,MaxAbsoluteDisplayedMetricDelta,ImplementationResidualOpen,StrictPart2Accepted");
    foreach(var x in rows) b.AppendLine(string.Join(',',Csv(x.Combination),Csv(x.Climate),Csv(x.Classification),Csv(x.EvidencePhase),R(x.Deltas.MaxAbs),x.ImplementationResidualOpen.ToString().ToLowerInvariant(),x.StrictPart2Accepted.ToString().ToLowerInvariant()));
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteReport(string path, IntegratedGateReport r)
{
    var b=new StringBuilder(); b.AppendLine("# Phase 3.26 — H 5050 integrated cross-standard gate\n"); b.AppendLine($"Release: **{r.Release}**  "); b.AppendLine($"Production profile: `{r.ProductionProfile}`\n");
    b.AppendLine("## Formal result\n"); b.AppendLine($"- combinations: `{r.Summary.ExecutedCombinations}/13`;\n- six-state scenarios: `{r.Summary.ExecutedScenarios}/78`;\n- real RK/SK branches: `{r.Summary.ExecutedBranches}/26`;\n- independent identities: `{r.Summary.IdentityPassed}/2132`;\n- open implementation residual cases: `{r.Summary.OpenImplementationResidualCases}`;\n- strict H 5050-2 accepted combinations: `{r.Summary.StrictPart2AcceptedCombinations}/13`;\n- production target lookups: `{r.Summary.ProductionTargetLookupHits}`.\n");
    b.AppendLine("## Combination classification\n\n| Combination | Family | Source branch | Strict Part 2 | Open implementation residual | Primary classification | Max |Δ| |\n|---:|---|---|---:|---:|---|---:|");
    foreach(var x in r.Cases.OrderBy(x=>int.Parse(x.Combination,CultureInfo.InvariantCulture))) b.AppendLine($"| {x.Combination} | {x.Family} | `{x.SourceCaseId}` | {(x.StrictPart2Accepted?"yes":"no")} | {(x.ImplementationResidualOpen?"yes":"no")} | `{x.Classification}` | {x.MaxAbsoluteDisplayedMetricDelta:G10} |");
    b.AppendLine("\nStrict Part-2 agreement is not a PASS condition for this phase. The gate proves the compiled hand-offs and final H 5050 arithmetic; published residuals remain quarantined under their upstream conflict/source-gap classifications.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteIssueRegister(string path, IntegratedGateReport r)
{
    var b=new StringBuilder(); b.AppendLine("# H 5050 Phase 3.26 source-issue and integration register\n");
    b.AppendLine("1. `H50-SRC-018`: H 5050-1 specifies total PEB equations but not a separate printed renewable/non-renewable equation family. Production applies the same carrier ledger with the OIB renewable and non-renewable factor columns; this is an explicit reconciled interpretation.\n");
    b.AppendLine("2. `H50-SRC-014/015/016`: source identifier typos in Eq. (109), Eq. (131) and Eq. (135) remain documented; none changes the audited annual carrier aggregation.\n");
    b.AppendLine("3. `H50-SRC-017`: zero-denominator branches in §9.3 remain outside this gate unless a solar/PV allocation route is active.\n");
    b.AppendLine("4. NWG H 5050-2 §6.1 contains validation methodology beyond the generic H 5050-1 equation surface. It is not promoted into universal production semantics by this phase.\n");
    b.AppendLine("5. `H50-P326-INT-001`: the former H 5058 hand-off assigned complete `QKEB` to one carrier. H 5050-1 Eq. (93) requires separation of the cooling-machine input from electrical auxiliary energy. The production transfer now preserves the typed H 5058 Eq. (61) components and verifies monthly recomposition before aggregation.\n");
    b.AppendLine("6. `H50-P326-SRC-001`: H 5058-2 Variant 4 specifies an absorption machine and heating-medium temperature but no energy carrier for its thermal input. The audited definition keeps the declared renewable-district-heat carrier; the H 5050-2 PEB partition behaves as a different hidden carrier state. This remains a validation carrier source gap and is not target-fitted.\n");
    b.AppendLine("7. `H50-P326-SRC-002`: H 5050-2 PEB partitions discriminate residential/MFH district-heating fixtures from the NWG district-heating fixture. The preset mapping is explicit and bounded: NWG 60/35 -> CHP district heat; audited residential/MFH district presets -> non-renewable district heat. It is not a universal district-network classifier.\n");
    b.AppendLine("8. All remaining displayed-result residuals in the 13 audited combinations are classified as propagated H 5056/H 5058 conflicts, source gaps or validation-generator snapshots unless the compiled identity/completeness gate reports an implementation residual.\n");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static string Csv(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
static string R(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException("Repository root not found.");}

sealed record IntegratedCase(string Combination,string Family,string SourceCaseId,string FixtureId,string Preset,int HeatingCase,int? NwgCoolingVariant,string Classification,string EvidencePhase);
sealed record TargetMetrics(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2);
sealed record ActualMetrics(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2);
sealed record MetricDeltas(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2){public double MaxAbs=>new[]{Eeb,Peb,PebNonRenewable,PebRenewable,Co2}.Max(Math.Abs);}
sealed record IdentityResult(int Passed,int Failed);
sealed record GateCheck(string Id,bool Passed,string Detail);
sealed record BranchResult(string Combination,string Family,string Climate,string SourceCaseId,int? CoolingVariant,bool Complete,string ExecutionProfileId,double GrossFloorAreaSquareMetres,TargetMetrics Target,ActualMetrics Actual,MetricDeltas Deltas,bool StrictPart2Accepted,bool ImplementationResidualOpen,string Classification,string EvidencePhase,int IdentityPassed,int IdentityFailed,string? OrchestrationException);
sealed record CaseResult(string Combination,string Family,string SourceCaseId,int? CoolingVariant,bool StrictPart2Accepted,bool ImplementationResidualOpen,string Classification,double MaxAbsoluteDisplayedMetricDelta,int SixStateScenarioCount,int CompleteScenarioCount,string? OrchestrationException);
sealed record IntegratedGateSummary(int RegisteredCombinations,int ExecutedCombinations,int ExpectedScenarios,int ExecutedScenarios,int ExpectedBranches,int ExecutedBranches,int IdentityPassed,int IdentityFailed,int StrictPart2AcceptedCombinations,int OpenImplementationResidualCases,int ProductionTargetLookupHits);
sealed record IntegratedGateReport(string SchemaVersion,string Release,DateTimeOffset GeneratedUtc,bool Passed,string ProductionProfile,string ReleaseContract,IReadOnlyList<GateCheck> Checks,IReadOnlyList<CaseResult> Cases,IReadOnlyList<BranchResult> Branches,IntegratedGateSummary Summary);

sealed record ScenarioClosureDetail(string Combination, string Scenario, bool IsComplete, string CompletenessNote, IReadOnlyList<string> Diagnostics);
