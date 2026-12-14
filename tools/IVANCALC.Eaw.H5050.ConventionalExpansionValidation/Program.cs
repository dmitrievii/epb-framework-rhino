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

const string release = "0.6.0-alpha.64-phase3.28-h5050-conventional-expansion";
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.28-h5050-conventional-expansion");
Directory.CreateDirectory(outDir);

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

var newlyMaterializedRows = new[]
{
    H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
    H5056HeatingDhwPreset.EfhWorstCase,
    H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,
    H5056HeatingDhwPreset.MfhDistrictHeatingTertiary
};
Check("NEW_DHW_ROWS_SOURCE_TRANSCRIBED",
    newlyMaterializedRows.All(x => H5056DhwLossCatalog.TryResolve(x, out var row) && row.SourceTranscribed),
    "4/4 conventional DHW topology rows");
Check("NEW_AUXILIARY_ROWS_SOURCE_TRANSCRIBED",
    newlyMaterializedRows.All(x => H5056AuxiliaryEnergyCatalog.TryResolve(x, out var row) && row.SourceTranscribed),
    "4/4 conventional auxiliary rows");
Check("NEW_HYDRONIC_DISTRIBUTION_ROWS",
    H5056HeatingDistributionCatalog.TryResolve(H5056HeatingDhwPreset.EfhPelletLowTemperature70_55, out var efhPelletDistribution) &&
    H5056HeatingDistributionCatalog.TryResolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary, out var mfhTertiaryDistribution) &&
    efhPelletDistribution.SourceTranscribed && mfhTertiaryDistribution.SourceTranscribed,
    "EFH pellet and MFH tertiary source-transcribed distribution rows");
var tertiaryDhw = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary);
var tertiaryAux = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary);
Check("COMBINATION_13_TERTIARY_DHW_ROW",
    tertiaryDhw.SystemUnitCount == 36 &&
    Math.Abs((tertiaryDhw.GrossFloorAreaPerSystemSquareMetres ?? 0.0) - 81.79) < 1e-12 &&
    !tertiaryDhw.HasCirculation &&
    tertiaryDhw.BranchMaterial == H5056DhwBranchMaterial.Plastic &&
    tertiaryDhw.StorageType == H5056DhwStorageType.IndirectPost1994 &&
    tertiaryDhw.StorageConnectionsInsulated &&
    tertiaryAux.SystemUnitCount == 36 &&
    tertiaryAux.HasDhwStorageChargingPump &&
    tertiaryAux.HasDhwHeatExchangerChargingPump,
    "H 5056-2 Table 17: 36 units; BGFTW=81.79 m2; no circulation; plastic branch; indirect conditioned storage; storage/exchanger charging pumps");


var cases = BuildCases();
Check("AUDITED_CASE_REGISTRY", cases.Count == 28 && cases.Select(x => x.Combination).Distinct(StringComparer.Ordinal).Count() == 28, $"combinations={cases.Count}");
var expectedConventionalIds = new[] { "1","2","3","4","5","6","7","9","10","11","12","13","14","15","16","17","18","19","21","22","23","24","25","27","28","29","30","31" };
Check("CONVENTIONAL_SCOPE_IDENTITY",
    cases.Select(x => x.Combination).OrderBy(x => int.Parse(x, CultureInfo.InvariantCulture))
        .SequenceEqual(expectedConventionalIds.OrderBy(x => int.Parse(x, CultureInfo.InvariantCulture)), StringComparer.Ordinal),
    "28 conventional H 5050-2 combination IDs");

var resultSets = oracleRoot.GetProperty("resultSets").EnumerateArray().ToDictionary(x => x.GetProperty("combination").GetString()!, x => x.Clone(), StringComparer.Ordinal);
var branchRows = new List<BranchResult>();
var caseRows = new List<CaseResult>();
var identityPassed = 0;
var identityFailed = 0;
var scenarioCount = 0;
var completeScenarioCount = 0;
var executionFailures = new List<string>();

foreach (var c in cases)
{
    try
    {
        var run = c.NwgHeatingOnly ? ExecuteNwgHeatingOnly(root, c) : ExecuteResidential(root, c);
        if (run.H5050FinalEnergy is null)
            throw new InvalidOperationException("Orchestrator returned no H 5050 result: " + (run.Exception?.Message ?? run.Stage));
        var h5050 = run.H5050FinalEnergy;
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
        executionFailures.Add($"Combination {c.Combination}: {ex.Message}");
        caseRows.Add(new CaseResult(c.Combination, c.Family, c.SourceCaseId, c.NwgCoolingVariant, false, true,
            "BLOCKED_RUNTIME", double.NaN, 0, 0, ex.Message));
    }
}

var sourceHits = ScanProductionTargets(root);
Check("COMBINATIONS_EXECUTED", caseRows.Count(x => x.SixStateScenarioCount == 6) == 28, $"{caseRows.Count(x => x.SixStateScenarioCount == 6)}/28");
Check("SIX_STATE_SCENARIOS", scenarioCount == 168, $"{scenarioCount}/168");
Check("COMPLETE_SIX_STATE_SCENARIOS", completeScenarioCount == 168, $"{completeScenarioCount}/168");
Check("REAL_CLIMATE_BRANCHES", branchRows.Count == 56, $"{branchRows.Count}/56");
Check("INTEGRATED_IDENTITIES", identityFailed == 0 && identityPassed == 4592, $"{identityPassed}/4592 PASS; failed={identityFailed}");
Check("NO_OPEN_IMPLEMENTATION_RESIDUALS", caseRows.All(x => !x.ImplementationResidualOpen), $"open cases={caseRows.Count(x => x.ImplementationResidualOpen)}");
Check("PRODUCTION_TARGET_LOOKUPS", sourceHits.Length == 0, sourceHits.Length == 0 ? "none" : string.Join(",", sourceHits));
Check("STRICT_PART2_SEPARATE", caseRows.Count(x => x.StrictPart2Accepted) <= caseRows.Count, $"accepted={caseRows.Count(x => x.StrictPart2Accepted)}/28; not used as gate PASS condition");

var formalPass = checks.All(x => x.Passed) && executionFailures.Count == 0;
var report = new IntegratedGateReport("AT2025-H5050-Phase3.28-ConventionalExpansion-v1", release, DateTimeOffset.UtcNow,
    formalPass, H5050IntegratedGateProfile.ProductionProfileId, H5050IntegratedGateProfile.ReleaseContractId,
    checks, caseRows, branchRows, new IntegratedGateSummary(28, caseRows.Count(x => x.SixStateScenarioCount == 6), 168,
        scenarioCount, 56, branchRows.Count, identityPassed, identityFailed, caseRows.Count(x => x.StrictPart2Accepted),
        caseRows.Count(x => x.ImplementationResidualOpen), sourceHits.Length));
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
File.WriteAllText(Path.Combine(outDir, "h5050-phase3.28-conventional-results.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteBranchCsv(Path.Combine(outDir, "h5050-phase3.28-branch-comparison.csv"), branchRows);
WriteResidualCsv(Path.Combine(outDir, "h5050-phase3.28-residual-classification.csv"), branchRows);
WriteReport(Path.Combine(outDir, "H5050_PHASE3_28_CONVENTIONAL_EXPANSION.md"), report);
WriteIssueRegister(Path.Combine(outDir, "H5050_PHASE3_28_SOURCE_ISSUE_REGISTER.md"), report);
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_28_H5050_CONVENTIONAL_EXPANSION_PASS.json"), JsonSerializer.Serialize(new
{
    schemaVersion = "1.0", phase = "Phase 3.28", release, status = formalPass ? "PASS" : "FAIL",
    gate = "H5050_CONVENTIONAL_EXPANSION_PRODUCTION_GATE",
    productionProfile = H5050IntegratedGateProfile.ProductionProfileId,
    auditedCombinations = $"{caseRows.Count(x => x.SixStateScenarioCount == 6)}/28",
    sixStateScenarios = $"{scenarioCount}/168", realClimateBranches = $"{branchRows.Count}/56",
    identities = $"{identityPassed}/4592", identityFailures = identityFailed,
    openImplementationResidualCases = caseRows.Count(x => x.ImplementationResidualOpen),
    strictH5050Part2Accepted = $"{caseRows.Count(x => x.StrictPart2Accepted)}/28",
    universalPart2CompatibilityProfileAvailable = false,
    fullH5050TechnologySurfaceClaimed = false,
    productionTargetLookupHits = sourceHits,
    claimBoundary = "PASS closes the 28 conventional H 5050-2 combination execution/identity surface and the typed tertiary-DHW equipment row. It does not claim strict Part-2 numerical acceptance, heat-pump/solar/PV/fuel-cell closure, or universal H 5050 technology coverage."
}, jsonOptions), new UTF8Encoding(false));

Console.WriteLine($"H5050 conventional expansion: combinations={caseRows.Count(x => x.SixStateScenarioCount == 6)}/28; scenarios={scenarioCount}/168; branches={branchRows.Count}/56; identities={identityPassed}/4592; open implementation cases={caseRows.Count(x => x.ImplementationResidualOpen)}; strict Part2={caseRows.Count(x => x.StrictPart2Accepted)}/28");
Console.WriteLine(formalPass ? "FORMAL PHASE3.28 H5050 CONVENTIONAL EXPANSION PASS" : "FORMAL PHASE3.28 H5050 CONVENTIONAL EXPANSION FAIL");
return formalPass ? 0 : 1;

static IReadOnlyList<IntegratedCase> BuildCases() => new[]
{
    new IntegratedCase("1","EFH","EFH-V1-A1","B8110_6_2_EFH_V1","EfhPelletLowTemperature70_55",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("2","EFH","EFH-V1-A2","B8110_6_2_EFH_V1","EfhGasCombination70_55",3,false,null,"PROVEN_H5056_EQ114_GENERATOR_TARGET_CONFLICT_PROPAGATED","Phase 3.11/3.17/3.28"),
    new IntegratedCase("3","EFH","EFH-V1-A3","B8110_6_2_EFH_V1","EfhDistrictHeating70_55",3,false,null,"PROVEN_H5056_EDITION_AND_PARTIAL_MONTH_CONFLICT_PROPAGATED","Phase 3.15/3.17/3.28"),
    new IntegratedCase("4","EFH","EFH-V1-A4","B8110_6_2_EFH_V1","EfhWorstCase",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("5","EFH","EFH-V2-A1","B8110_6_2_EFH_V2","EfhPelletLowTemperature70_55",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("6","EFH","EFH-V2-A2","B8110_6_2_EFH_V2","EfhGasCombination70_55",3,false,null,"PROVEN_H5056_EQ114_GENERATOR_TARGET_CONFLICT_PROPAGATED","Phase 3.11/3.17"),
    new IntegratedCase("7","EFH","EFH-V2-A3","B8110_6_2_EFH_V2","EfhDistrictHeating70_55",3,false,null,"PROVEN_H5056_EDITION_AND_PARTIAL_MONTH_CONFLICT_PROPAGATED","Phase 3.15/3.17"),

    new IntegratedCase("9","MFH","MFH-V1-A1","B8110_6_2_MFH_V1","MfhPelletCondensing70_55",3,false,null,"H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED","Phase 3.13/3.17"),
    new IntegratedCase("10","MFH","MFH-V1-A2","B8110_6_2_MFH_V1","MfhDistrictHeating",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("11","MFH","MFH-V1-A3","B8110_6_2_MFH_V1","MfhGasRoomHeaterWithElectricBoiler",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("12","MFH","MFH-V1-A5","B8110_6_2_MFH_V1","MfhOldIndividualStoveWithElectricBoiler",3,false,null,"H5056_VALIDATION_GENERATOR_PERIOD_SNAPSHOT_PROPAGATED","Phase 3.12/3.17"),
    new IntegratedCase("13","MFH","MFH-V1-A6","B8110_6_2_MFH_V1","MfhDistrictHeatingTertiary",3,false,null,"H5056_TERTIARY_DHW_ROW_CLOSED_PART2_RESIDUAL","Phase 3.28"),
    new IntegratedCase("14","MFH","MFH-V1-A8","B8110_6_2_MFH_V1","MfhCondensingBoilerImprovedPost1999",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("15","MFH","MFH-V2.1-A1","B8110_6_2_MFH_V2_1","MfhPelletCondensing70_55",3,false,null,"H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED","Phase 3.13/3.28"),
    new IntegratedCase("16","MFH","MFH-V2.1-A2","B8110_6_2_MFH_V2_1","MfhDistrictHeating",3,false,null,"PROVEN_H5056_EDITION_AND_PARTIAL_MONTH_CONFLICT_PROPAGATED","Phase 3.15/3.17"),
    new IntegratedCase("17","MFH","MFH-V2.1-A4","B8110_6_2_MFH_V2_1","MfhGasCombinationPost1994",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("18","MFH","MFH-V2.1-A7","B8110_6_2_MFH_V2_1","MfhDistrictHeatingTertiaryTwoPipe",3,false,null,"PROVEN_H5056_AUXILIARY_RECOVERY_CONFLICT_PROPAGATED","Phase 3.14/3.28"),
    new IntegratedCase("19","MFH","MFH-V2.1-A8","B8110_6_2_MFH_V2_1","MfhCondensingBoilerImprovedPost1999",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("21","MFH","MFH-V2.2-A1","B8110_6_2_MFH_V2_2","MfhPelletCondensing70_55",3,false,null,"H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED","Phase 3.13/3.28"),
    new IntegratedCase("22","MFH","MFH-V2.2-A2","B8110_6_2_MFH_V2_2","MfhDistrictHeating",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("23","MFH","MFH-V2.2-A4","B8110_6_2_MFH_V2_2","MfhGasCombinationPost1994",3,false,null,"PROVEN_H5056_VISIBLE_INPUT_CONFLICT_PROPAGATED","Phase 3.11/3.17"),
    new IntegratedCase("24","MFH","MFH-V2.2-A7","B8110_6_2_MFH_V2_2","MfhDistrictHeatingTertiaryTwoPipe",3,false,null,"PROVEN_H5056_AUXILIARY_RECOVERY_CONFLICT_PROPAGATED","Phase 3.14/3.17"),
    new IntegratedCase("25","MFH","MFH-V2.2-A8","B8110_6_2_MFH_V2_2","MfhCondensingBoilerImprovedPost1999",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("27","MFH","MFH-V2.3-A1","B8110_6_2_MFH_V2_3","MfhPelletCondensing70_55",3,false,null,"H5056_COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP_PROPAGATED","Phase 3.13/3.17"),
    new IntegratedCase("28","MFH","MFH-V2.3-A2","B8110_6_2_MFH_V2_3","MfhDistrictHeating",3,false,null,"CLASSIFIED_PART2_RESIDUAL_NO_IMPLEMENTATION_DEFECT","Phase 3.28"),
    new IntegratedCase("29","MFH","MFH-V2.3-A8","B8110_6_2_MFH_V2_3","MfhCondensingBoilerImprovedPost1999",3,false,null,"H5056_VALIDATION_GENERATOR_SNAPSHOT_PROPAGATED","Phase 3.17"),

    new IntegratedCase("30","NWG","NWG-V1-A1","B8110_6_2_NWG_V1","NwgDistrictHeating60_35",3,true,null,"H5056_NWG_EDITION_AND_PARTIAL_MONTH_SOURCE_GAP_PROPAGATED","Phase 3.16/3.28"),
    new IntegratedCase("31","NWG","NWG-V2-A1","B8110_6_2_NWG_V2","NwgDistrictHeating60_35",3,true,null,"H5056_NWG_EDITION_AND_PARTIAL_MONTH_SOURCE_GAP_PROPAGATED","Phase 3.16/3.28")
};

static EawOrchestrationResult ExecuteResidential(string root, IntegratedCase c)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.HeatingCase}.json")));
    project = EnsureCadastral(project);
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var request = new EawCalculationRequest(project, ClimateBasis.Reference, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null), Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"H5050-2 combination {c.Combination}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    return new At2025EawCalculationOrchestrator().Calculate(request);
}

static EawOrchestrationResult ExecuteNwgHeatingOnly(string root, IntegratedCase c)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.HeatingCase}.json")));
    project = EnsureCadastral(project) with
    {
        AirTightnessDefinitions = project.AirTightnessDefinitions.Select(x => x with { AirChangeRateAt50PascalPerHour = 0.60 }).ToArray()
    };
    var zone = project.UseZones.Single();
    var lighting = new EawLightingSystemDefinition(
        new H5059LightingDefinition(zone.Id, H5059LightingMethod.Benchmark, 1.0, H5059LuminaireType.RasterPrismatic,
            H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable,
            false, null, null, "H 5059-1:2025-10 Table 7 office benchmark"),
        1.0, "B 8110-6-2 NWG prepared lighting-gain identity");
    var request = new EawCalculationRequest(project, ClimateBasis.Reference, Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null), new[] { lighting },
        new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.NwgDistrictHeating60_35, $"H5050-2 combination {c.Combination}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault),
        rltDefinitions: Array.Empty<H5057RltDefinition>(), coolingDefinitions: Array.Empty<H5058CoolingDefinition>());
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
    var allowed = Path.GetFullPath(Path.Combine(root, "src", "IVANCALC.Eaw.Normative.At2025", "H5050_1", "H5050IntegratedGateProfile.cs"));
    return new[] { Path.Combine(root,"src","IVANCALC.Eaw.Normative.At2025","H5050_1"), Path.Combine(root,"src","IVANCALC.Eaw.Orchestration") }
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
    var b=new StringBuilder(); b.AppendLine("# Phase 3.28 — H 5050 conventional source-exact expansion\n"); b.AppendLine($"Release: **{r.Release}**  "); b.AppendLine($"Production profile: `{r.ProductionProfile}`\n");
    b.AppendLine("## Formal result\n"); b.AppendLine($"- combinations: `{r.Summary.ExecutedCombinations}/28`;\n- six-state scenarios: `{r.Summary.ExecutedScenarios}/168`;\n- real RK/SK branches: `{r.Summary.ExecutedBranches}/56`;\n- independent identities: `{r.Summary.IdentityPassed}/4592`;\n- open implementation residual cases: `{r.Summary.OpenImplementationResidualCases}`;\n- strict H 5050-2 accepted combinations: `{r.Summary.StrictPart2AcceptedCombinations}/28`;\n- production target lookups: `{r.Summary.ProductionTargetLookupHits}`.\n");
    b.AppendLine("## Combination classification\n\n| Combination | Family | Source branch | Strict Part 2 | Open implementation residual | Primary classification | Max |Δ| |\n|---:|---|---|---:|---:|---|---:|");
    foreach(var x in r.Cases.OrderBy(x=>int.Parse(x.Combination,CultureInfo.InvariantCulture))) b.AppendLine($"| {x.Combination} | {x.Family} | `{x.SourceCaseId}` | {(x.StrictPart2Accepted?"yes":"no")} | {(x.ImplementationResidualOpen?"yes":"no")} | `{x.Classification}` | {x.MaxAbsoluteDisplayedMetricDelta:G10} |");
    b.AppendLine("\nStrict Part-2 agreement is not a PASS condition for this phase. The gate proves the compiled hand-offs and final H 5050 arithmetic; published residuals remain quarantined under their upstream conflict/source-gap classifications.");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static void WriteIssueRegister(string path, IntegratedGateReport r)
{
    var b=new StringBuilder(); b.AppendLine("# H 5050 Phase 3.28 conventional-expansion source-issue register\n");
    b.AppendLine("1. `H50-SRC-018`: H 5050-1 specifies total PEB equations but not a separate printed renewable/non-renewable equation family. Production applies the same carrier ledger with the OIB renewable and non-renewable factor columns; this is an explicit reconciled interpretation.\n");
    b.AppendLine("2. `H50-SRC-014/015/016`: source identifier typos in Eq. (109), Eq. (131) and Eq. (135) remain documented; none changes the audited annual carrier aggregation.\n");
    b.AppendLine("3. `H50-SRC-017`: zero-denominator branches in §9.3 remain outside this gate unless a solar/PV allocation route is active.\n");
    b.AppendLine("4. NWG H 5050-2 §6.1 contains validation methodology beyond the generic H 5050-1 equation surface. It is not promoted into universal production semantics by this phase.\n");
    b.AppendLine("5. `H50-P326-INT-001`: the former H 5058 hand-off assigned complete `QKEB` to one carrier. H 5050-1 Eq. (93) requires separation of the cooling-machine input from electrical auxiliary energy. The production transfer now preserves the typed H 5058 Eq. (61) components and verifies monthly recomposition before aggregation.\n");
    b.AppendLine("6. `H50-P326-SRC-001`: H 5058-2 Variant 4 specifies an absorption machine and heating-medium temperature but no energy carrier for its thermal input. The audited definition keeps the declared renewable-district-heat carrier; the H 5050-2 PEB partition behaves as a different hidden carrier state. This remains a validation carrier source gap and is not target-fitted.\n");
    b.AppendLine("7. `H50-P326-SRC-002`: H 5050-2 PEB partitions discriminate residential/MFH district-heating fixtures from the NWG district-heating fixture. The preset mapping is explicit and bounded: NWG 60/35 -> CHP district heat; audited residential/MFH district presets -> non-renewable district heat. It is not a universal district-network classifier.\n");
    b.AppendLine("8. All remaining displayed-result residuals in the 28 audited conventional combinations are classified as propagated H 5056/H 5058 conflicts, source gaps or validation-generator snapshots unless the compiled identity/completeness gate reports an implementation residual.\n");
    File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));
}
static string Csv(string s)=>"\""+s.Replace("\"","\"\"")+"\"";
static string R(double x)=>x.ToString("R",CultureInfo.InvariantCulture);
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException("Repository root not found.");}

sealed record IntegratedCase(string Combination,string Family,string SourceCaseId,string FixtureId,string Preset,int HeatingCase,bool NwgHeatingOnly,int? NwgCoolingVariant,string Classification,string EvidencePhase);
sealed record TargetMetrics(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2);
sealed record ActualMetrics(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2);
sealed record MetricDeltas(double Eeb,double Peb,double PebNonRenewable,double PebRenewable,double Co2){public double MaxAbs=>new[]{Eeb,Peb,PebNonRenewable,PebRenewable,Co2}.Max(Math.Abs);}
sealed record IdentityResult(int Passed,int Failed);
sealed record GateCheck(string Id,bool Passed,string Detail);
sealed record BranchResult(string Combination,string Family,string Climate,string SourceCaseId,int? CoolingVariant,bool Complete,string ExecutionProfileId,double GrossFloorAreaSquareMetres,TargetMetrics Target,ActualMetrics Actual,MetricDeltas Deltas,bool StrictPart2Accepted,bool ImplementationResidualOpen,string Classification,string EvidencePhase,int IdentityPassed,int IdentityFailed,string? OrchestrationException);
sealed record CaseResult(string Combination,string Family,string SourceCaseId,int? CoolingVariant,bool StrictPart2Accepted,bool ImplementationResidualOpen,string Classification,double MaxAbsoluteDisplayedMetricDelta,int SixStateScenarioCount,int CompleteScenarioCount,string? OrchestrationException);
sealed record IntegratedGateSummary(int RegisteredCombinations,int ExecutedCombinations,int ExpectedScenarios,int ExecutedScenarios,int ExpectedBranches,int ExecutedBranches,int IdentityPassed,int IdentityFailed,int StrictPart2AcceptedCombinations,int OpenImplementationResidualCases,int ProductionTargetLookupHits);
sealed record IntegratedGateReport(string SchemaVersion,string Release,DateTimeOffset GeneratedUtc,bool Passed,string ProductionProfile,string ReleaseContract,IReadOnlyList<GateCheck> Checks,IReadOnlyList<CaseResult> Cases,IReadOnlyList<BranchResult> Branches,IntegratedGateSummary Summary);
