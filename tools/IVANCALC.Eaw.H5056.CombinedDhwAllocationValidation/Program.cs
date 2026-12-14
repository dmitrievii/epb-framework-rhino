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

const string release = "0.6.0-alpha.49-phase3.13-combined-dhw-allocation-production";
const double tol = 1e-9;
var root = FindRoot();
var outDir = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root, "artifacts", "phase3.13-h5056-combined-dhw-allocation");
Directory.CreateDirectory(outDir);
var jsonOptions = new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
var corpus = JsonSerializer.Deserialize<Corpus>(File.ReadAllText(Path.Combine(root,"validation","H5056_2_2025","full","h5056-2-numerical-closure-corpus.json")), jsonOptions)!;
var baseline = JsonSerializer.Deserialize<Baseline>(File.ReadAllText(Path.Combine(root,"validation","H5056_2_2025","phase3_13","alpha48-combined-dhw-baseline.json")), jsonOptions)!;
var baselineMap = baseline.Cases.ToDictionary(x => x.CaseId, x => x.MonthlyHebKWh, StringComparer.Ordinal);
var selectedIds = new HashSet<string>(StringComparer.Ordinal){"MFH-V1-A1-F1","MFH-V2.3-A1-F1","MFH-V2.3-A8-F1"};
var selected = corpus.Cases.Where(x => selectedIds.Contains(x.Id)).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (selected.Length != 3) throw new InvalidOperationException($"Expected three selected cases, got {selected.Length}.");
var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
var caseResults = new List<CaseResult>();
var sourceRowsPassed = 0;
var monthlyRowsPassed = 0;
var maxSourceDelta = 0.0;
var maxFanIdentity = 0.0;
var maxAllocationIdentity = 0.0;

foreach (var c in selected)
{
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
    var generationRow = H5056HeatingGenerationCatalog.Resolve(preset);
    var auxiliaryRow = H5056AuxiliaryEnergyCatalog.Resolve(preset);
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.FixtureId,$"heating-{c.B8110HeatingCaseNumber}.json")));
    var zone = project.UseZones.Single();
    var profile = profileService.Resolve(zone.UsageProfileId);
    var request = new EawCalculationRequest(project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[]{new H5056HeatingDhwDefinition(zone.Id,preset,$"Phase3.13 {c.Id}")},
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var z = calc.H5056HeatingDhw?.Zones.SingleOrDefault() ?? throw new InvalidOperationException(c.Id+": missing H5056 result.");
    var gen = z.HeatingGeneration ?? throw new InvalidOperationException(c.Id+": missing generation diagnostics.");
    var aux = z.AuxiliaryEnergy ?? throw new InvalidOperationException(c.Id+": missing auxiliary diagnostics.");
    var bf = ResolveBF(project, zone);
    var units = generationRow.SystemUnitCount;
    var bfPerSystem = bf / units;
    var pTw = generationRow.HasDhwStorage
        ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(bfPerSystem, profile.DailyDhwHeatDemandWhPerSquareMetre)
        : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bfPerSystem, profile.DailyDhwHeatDemandWhPerSquareMetre);
    var volume = generationRow.HasDhwStorage ? Math.Max(175.0, 1.75 * bfPerSystem) : 0.0;
    var bridge = H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(volume, pTw);
    var expectedFeh = H5056NormativeEquationKernel.Table19DhwCyclingFactor(bfPerSystem, bridge);
    var from2004 = auxiliaryRow.ComponentAge == H5056AuxiliaryComponentAge.From2004;
    var solid = auxiliaryRow.BurnerFanType == H5056AuxiliaryBurnerFanType.SolidFuel;
    var hasFan = auxiliaryRow.BurnerFanType != H5056AuxiliaryBurnerFanType.None;
    var pKom = generationRow.NominalPowerPerSystemKilowatts;
    var hFanPower = H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(pKom, from2004, solid, hasFan);
    var feedPower = auxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw
        ? H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(pKom, from2004, true)
        : 0.0;
    var storagePumpPower = 0.001 * (44.0 + 0.076 * bfPerSystem);
    var months = new MonthResult[12];
    var sourcePassCount = 0;
    for (var i=0;i<12;i++)
    {
        var gm = gen.Months[i];
        var am = aux.Months[i];
        var expectedRuntimeTw = gm.RequiredDhwKilowattHours / (pTw * units);
        var expectedCombinedRuntime = gm.RequiredCombinedKilowattHours / (pKom * units);
        var expectedSharedFan = units * H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(hFanPower, expectedCombinedRuntime, generationRow.Modulating);
        var actualSharedFan = am.HeatingBoilerAuxiliaryKilowattHours + am.DhwBoilerAuxiliaryKilowattHours;
        var fanIdentity = actualSharedFan - expectedSharedFan;
        var sourceDelta = MaxAbs(
            gm.DhwNominalPowerPerSystemKilowatts-pTw,
            gm.DhwStorageBridgeMinutes-bridge,
            gm.DhwCyclingFactor-expectedFeh,
            am.DhwRuntimeHours-expectedRuntimeTw,
            am.DhwRuntimePowerTotalKilowatts-pTw*units,
            am.CombinedGeneratorRuntimeHours-expectedCombinedRuntime);
        var allocationDelta = gm.CombinedLossAllocationIdentityDeltaKilowattHours;
        var sourcePass = sourceDelta <= tol && Math.Abs(fanIdentity) <= tol && Math.Abs(allocationDelta) <= tol;
        if (sourcePass) { sourcePassCount++; monthlyRowsPassed++; }
        maxSourceDelta = Math.Max(maxSourceDelta, sourceDelta);
        maxFanIdentity = Math.Max(maxFanIdentity, Math.Abs(fanIdentity));
        maxAllocationIdentity = Math.Max(maxAllocationIdentity, Math.Abs(allocationDelta));

        var target = c.ExpectedMonthlyHEBKWh[i];
        var actual = z.HeatingEnergyDemandKilowattHours[i];
        var oldActual = baselineMap[c.Id][i];
        var currentBiomass = am.HeatingBiomassFeedAuxiliaryKilowattHours + am.DhwBiomassFeedAuxiliaryKilowattHours;
        var combinedScrewInflated = auxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw
            ? units * feedPower * (generationRow.Modulating ? 1.5 : 1.0) * expectedCombinedRuntime : currentBiomass;
        var combinedScrewRuntimeOnly = auxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw
            ? units * feedPower * expectedCombinedRuntime : currentBiomass;
        var altInflatedHeb = actual + combinedScrewInflated - currentBiomass;
        var altRuntimeOnlyHeb = actual + combinedScrewRuntimeOnly - currentBiomass;
        var legacyEq235Runtime = gm.RequiredDhwKilowattHours / (pKom * units);
        var legacyDhwBio = auxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw
            ? units * H5056NormativeEquationKernel.Eq235DhwBiomassScrewAuxiliary(storagePumpPower, generationRow.Modulating ? 1.5 : 1.0, legacyEq235Runtime) : 0.0;
        var legacyAuxHeb = actual + legacyDhwBio - am.DhwBiomassFeedAuxiliaryKilowattHours;
        months[i] = new MonthResult(i+1,target,oldActual,oldActual-target,actual,actual-target,actual-oldActual,
            gm.RequiredHeatingKilowattHours,gm.RequiredDhwKilowattHours,pKom,pTw,bridge,expectedFeh,
            gm.RuntimeHours,am.HeatingRuntimeHours,am.DhwRuntimeHours,am.CombinedGeneratorRuntimeHours,
            gm.DhwCyclingLossKilowattHours,gm.CombinedCyclingLossKilowattHours,
            am.HeatingBoilerAuxiliaryKilowattHours,am.DhwBoilerAuxiliaryKilowattHours,
            am.HeatingBiomassFeedAuxiliaryKilowattHours,am.DhwBiomassFeedAuxiliaryKilowattHours,
            fanIdentity,allocationDelta,sourceDelta,sourcePass,
            altInflatedHeb,altInflatedHeb-target,altRuntimeOnlyHeb,altRuntimeOnlyHeb-target,legacyAuxHeb,legacyAuxHeb-target);
    }
    if (sourcePassCount==12) sourceRowsPassed++;
    var summer = months.Where(x=>x.Month is >=6 and <=8).ToArray();
    var classification = auxiliaryRow.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw
        ? "SOURCE_EXACT_SERVICE_POWER_FIXED; COMBINED_BIOMASS_AUXILIARY_SOURCE_GAP"
        : "SOURCE_EXACT_SERVICE_POWER_FIXED; SMALL_GENERATOR_SNAPSHOT_RESIDUAL";
    caseResults.Add(new CaseResult(c.Id,c.Preset,generationRow.Source,classification,sourcePassCount,
        months.Max(x=>Math.Abs(x.OldDelta)),months.Max(x=>Math.Abs(x.ProductionDelta)),
        summer.Max(x=>Math.Abs(x.OldDelta)),summer.Max(x=>Math.Abs(x.ProductionDelta)),
        months.Max(x=>Math.Abs(x.CombinedScrewInflatedDelta)),months.Max(x=>Math.Abs(x.CombinedScrewRuntimeOnlyDelta)),months));
}

var formalPass = sourceRowsPassed==3 && monthlyRowsPassed==36 && maxSourceDelta<=tol && maxFanIdentity<=tol && maxAllocationIdentity<=tol;
var report = new Report("AT2025-H5056-Phase3.13-v1",release,
    "ÖNORM H 5056-1:2025-10 Eq.(42)-(53), Eq.(100)-(118), Eq.(231)-(255), Tables 19, 55 and 57; H 5056-2 Tables 12 and 19.",
    new[]{H5056HeatingGenerationInterpretationProfiles.CombinedDhwServicePower,H5056HeatingGenerationInterpretationProfiles.CombinedAuxiliaryServiceRuntime,H5056HeatingGenerationInterpretationProfiles.CombinedBiomassAuxiliaryLiteralSplit,H5056HeatingGenerationInterpretationProfiles.CombinedLossAllocation},
    "The formal PASS covers the source-exact separation of Pkom,KN and PTW,KN, the DHW cycling/runtime route, shared burner-fan allocation identity, and combined generation-loss allocation. It does not claim that the published H 5056-2 HEB snapshots uniquely resolve the combined biomass-screw auxiliary route.",
    formalPass,caseResults.ToArray(),new Summary(sourceRowsPassed,monthlyRowsPassed,maxSourceDelta,maxFanIdentity,maxAllocationIdentity));
WriteJson(Path.Combine(outDir,"h5056-combined-dhw-allocation-validation.json"),report,jsonOptions);
WriteCsv(Path.Combine(outDir,"h5056-combined-dhw-allocation-monthly.csv"),report);
WriteMarkdown(Path.Combine(outDir,"H5056_COMBINED_DHW_ALLOCATION_VALIDATION.md"),report);
WriteJson(Path.Combine(outDir,"FORMAL_PHASE3_13_H5056_COMBINED_DHW_ALLOCATION_PASS.json"),new{
    schemaVersion="AT2025-H5056-Phase3.13-Formal-v1",release,generatedUtc=DateTimeOffset.UtcNow,formalPass,
    sourceCases=$"{sourceRowsPassed}/3",monthlyRows=$"{monthlyRowsPassed}/36",maxSourceDelta,maxFanIdentity,maxAllocationIdentity,
    claimBoundary=report.ClaimBoundary},jsonOptions);
Console.WriteLine($"Phase3.13 source cases: {sourceRowsPassed}/3");
Console.WriteLine($"Phase3.13 monthly source rows: {monthlyRowsPassed}/36");
Console.WriteLine($"Phase3.13 max source/fan/allocation delta: {maxSourceDelta:R} / {maxFanIdentity:R} / {maxAllocationIdentity:R}");
foreach(var c in caseResults) Console.WriteLine($"{c.Id}: max HEB |delta| {c.OldMaxAbsDelta:0.######} -> {c.ProductionMaxAbsDelta:0.######}; summer {c.OldSummerMaxAbsDelta:0.######} -> {c.ProductionSummerMaxAbsDelta:0.######}");
Console.WriteLine(formalPass?"FORMAL PHASE3.13 H5056 COMBINED DHW ALLOCATION PASS":"FORMAL PHASE3.13 H5056 COMBINED DHW ALLOCATION FAIL");
Environment.ExitCode=formalPass?0:1;

static double ResolveBF(EawProject p,EawUseZone z)=>p.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&z.ConditionedNetFloorAreaSquareMetres is { } n&&n>0?n:.8*z.ConditionedGrossFloorAreaSquareMetres;
static double MaxAbs(params double[] v)=>v.Max(Math.Abs);
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
static string F(double x)=>x.ToString("0.###############",CultureInfo.InvariantCulture);
static void WriteJson(string p,object o,JsonSerializerOptions options)=>File.WriteAllText(p,JsonSerializer.Serialize(o,options)+Environment.NewLine,new UTF8Encoding(false));
static void WriteCsv(string path,Report r){var b=new StringBuilder("case,month,target,alpha48,alpha48_delta,production,production_delta,production_change,required_H,required_TW,Pkom_KN,PTW_KN,tSD,feh_TW,tkom,tH_aux,tTW_aux,tkom_aux,Q_TW_WB_eh,Qkom_WB_eh,H_boiler_aux,TW_boiler_aux,H_biomass_aux,TW_biomass_aux,fan_identity_delta,allocation_identity_delta,source_delta,source_pass,combined_screw_1p5_HEB,combined_screw_1p5_delta,combined_screw_1p0_HEB,combined_screw_1p0_delta,legacy_Pkom_Eq235_HEB,legacy_Pkom_Eq235_delta\n");foreach(var c in r.Cases)foreach(var m in c.Months)b.AppendLine(string.Join(',',c.Id,m.Month,F(m.Target),F(m.OldActual),F(m.OldDelta),F(m.ProductionActual),F(m.ProductionDelta),F(m.ProductionChange),F(m.RequiredH),F(m.RequiredTw),F(m.Pkom),F(m.Ptw),F(m.StorageBridgeMinutes),F(m.DhwCyclingFactor),F(m.GenerationCombinedRuntime),F(m.HeatingAuxRuntime),F(m.DhwAuxRuntime),F(m.AuxCombinedRuntime),F(m.DhwCyclingLoss),F(m.CombinedCyclingLoss),F(m.HeatingBoilerAux),F(m.DhwBoilerAux),F(m.HeatingBiomassAux),F(m.DhwBiomassAux),F(m.FanIdentityDelta),F(m.AllocationIdentityDelta),F(m.SourceDelta),m.SourcePass,F(m.CombinedScrewInflatedHeb),F(m.CombinedScrewInflatedDelta),F(m.CombinedScrewRuntimeOnlyHeb),F(m.CombinedScrewRuntimeOnlyDelta),F(m.LegacyPkomEq235Heb),F(m.LegacyPkomEq235Delta)));File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));}
static void WriteMarkdown(string path,Report r){var b=new StringBuilder();b.AppendLine("# H 5056 combined-boiler DHW generator/auxiliary allocation — Phase 3.13\n");b.AppendLine(r.ClaimBoundary+"\n");b.AppendLine($"- formal source-route gate: **{(r.FormalPass?"PASS":"FAIL")}**");b.AppendLine($"- source cases: **{r.Summary.SourceCasesPassed}/3**");b.AppendLine($"- monthly source rows: **{r.Summary.MonthlyRowsPassed}/36**");b.AppendLine($"- max source/fan/allocation identity delta: **{r.Summary.MaxSourceDelta:R} / {r.Summary.MaxFanIdentityDelta:R} / {r.Summary.MaxAllocationIdentityDelta:R}**\n");b.AppendLine("| Case | classification | alpha.48 max |ΔHEB| | production max |ΔHEB| | alpha.48 summer | production summer | combined screw 1.5 max | combined screw 1.0 max |");b.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|");foreach(var c in r.Cases)b.AppendLine($"| {c.Id} | {c.Classification} | {c.OldMaxAbsDelta:0.######} | {c.ProductionMaxAbsDelta:0.######} | {c.OldSummerMaxAbsDelta:0.######} | {c.ProductionSummerMaxAbsDelta:0.######} | {c.CombinedScrewInflatedMaxAbsDelta:0.######} | {c.CombinedScrewRuntimeOnlyMaxAbsDelta:0.######} |");b.AppendLine("\n## Interpretation boundary\n");b.AppendLine("- `Pkom,KN` remains the power basis of the combined generator equations.");b.AppendLine("- `PTW,KN` is independently reconstructed by Eq. (43)/(44) for Eq. (42), Eq. (53), Table 19 and the DHW auxiliary runtime.");b.AppendLine("- Shared burner-fan auxiliary energy is allocation-invariant: the service split reproduces the one-pass combined total.");b.AppendLine("- For a combined pellet boiler, Eq. (235) and Eq. (252) prescribe different biomass-screw power bases and H 5056-1 gives no combined allocation equation. Production retains the literal service split; the alternative combined-screw routes are validation-only discriminators.");File.WriteAllText(path,b.ToString(),new UTF8Encoding(false));}
record Baseline(string SchemaVersion,string SourceRelease,string SourcePackageSha256,BaselineCase[] Cases);record BaselineCase(string CaseId,double[] MonthlyHebKWh);
record MonthResult(int Month,double Target,double OldActual,double OldDelta,double ProductionActual,double ProductionDelta,double ProductionChange,double RequiredH,double RequiredTw,double Pkom,double Ptw,double StorageBridgeMinutes,double DhwCyclingFactor,double GenerationCombinedRuntime,double HeatingAuxRuntime,double DhwAuxRuntime,double AuxCombinedRuntime,double DhwCyclingLoss,double CombinedCyclingLoss,double HeatingBoilerAux,double DhwBoilerAux,double HeatingBiomassAux,double DhwBiomassAux,double FanIdentityDelta,double AllocationIdentityDelta,double SourceDelta,bool SourcePass,double CombinedScrewInflatedHeb,double CombinedScrewInflatedDelta,double CombinedScrewRuntimeOnlyHeb,double CombinedScrewRuntimeOnlyDelta,double LegacyPkomEq235Heb,double LegacyPkomEq235Delta);
record CaseResult(string Id,string Preset,string Source,string Classification,int SourceRowsPassed,double OldMaxAbsDelta,double ProductionMaxAbsDelta,double OldSummerMaxAbsDelta,double ProductionSummerMaxAbsDelta,double CombinedScrewInflatedMaxAbsDelta,double CombinedScrewRuntimeOnlyMaxAbsDelta,MonthResult[] Months);
record Summary(int SourceCasesPassed,int MonthlyRowsPassed,double MaxSourceDelta,double MaxFanIdentityDelta,double MaxAllocationIdentityDelta);
record Report(string SchemaVersion,string Release,string NormativeBasis,string[] InterpretationProfiles,string ClaimBoundary,bool FormalPass,CaseResult[] Cases,Summary Summary);
record Corpus(Tolerance Tolerances,ClosureCase[] Cases);record Tolerance(double MonthlyDisplayAbsoluteKWh,double AnnualSpecificDisplayKWhPerM2a);record ClosureCase(string Id,string FixtureId,string Preset,double GrossFloorAreaM2,double[] ExpectedMonthlyHEBKWh,double ExpectedAnnualSpecificHEBKWhM2a,string UpstreamStatus,int? B8110HeatingCaseNumber);
