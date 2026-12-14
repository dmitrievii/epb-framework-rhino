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

const string release = "0.6.0-alpha.40-phase3.4-distribution-production";
const string interpretationId = "AT2025-H5056-QHWV-THETA-ED-AS-HEATING-LIMIT-v1";
var root = FindRepositoryRoot();
var outputDirectory = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(root, "artifacts", "phase3.4-h5056-distribution-production");
Directory.CreateDirectory(outputDirectory);

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
};
var corpus = JsonSerializer.Deserialize<ClosureCorpus>(
                 File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")), jsonOptions)
             ?? throw new InvalidOperationException("Could not deserialize H 5056-2 numerical closure corpus.");
var selected = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
if (selected.Length != 10) throw new InvalidOperationException($"Expected ten READY_REAL_RK cases, got {selected.Length}.");

var sourceRows = SourceRows();
var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
var calendarDays = new[] { 31.0, 28.0, 31.0, 30.0, 31.0, 30.0, 31.0, 31.0, 30.0, 31.0, 30.0, 31.0 };
var cases = new List<CaseResult>();

foreach (var c in selected)
{
    if (!sourceRows.TryGetValue(c.Id, out var expected)) throw new InvalidOperationException($"No source row for {c.Id}.");
    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var request = new EawCalculationRequest(
        project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"H5056 distribution production validation {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var orchestration = new At2025EawCalculationOrchestrator().Calculate(request);
    var h5056 = orchestration.H5056HeatingDhw ?? throw new InvalidOperationException($"{c.Id}: H5056 result missing at {orchestration.Stage}.");
    var result = h5056.Zones.SingleOrDefault() ?? throw new InvalidOperationException($"{c.Id}: no H5056 zone result. " + string.Join(" | ", orchestration.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var pre = h5056.PreBalance.Zones.Single();
    var period = result.HeatingPeriod ?? throw new InvalidOperationException($"{c.Id}: heating period missing.");
    var dHeiz = period.MonthlyHeatingDays?.ToArray() ?? throw new InvalidOperationException($"{c.Id}: dHeiz is open.");
    var profile = profileService.Resolve(zone.UsageProfileId);
    var building = orchestration.MonthlyDemand!.Zones.Single(x => x.ZoneId == zone.Id);
    var climate = orchestration.Climate!;
    var transmission = orchestration.Transmission!.Zones.Single(x => x.ZoneId == zone.Id).TotalTransmissionConductanceHeatingWattsPerKelvin;
    var ventilation = orchestration.Ventilation!.Zones.Single(x => x.ZoneId == zone.Id).TotalConductanceHeating;
    var actualRow = H5056HeatingDistributionCatalog.Resolve(preset);
    var actual = result.Ledger.HeatingDistributionLosses.ToArray();
    var actualStorage = result.Ledger.HeatingStorageLosses.ToArray();
    var actualHeb = result.HeatingEnergyDemandKilowattHours.ToArray();

    var bf = ResolveReferenceArea(project, zone);
    var bgfPerUnit = zone.ConditionedGrossFloorAreaSquareMetres / expected.Units;
    var lengths = expected.HydronicDistributionApplicable ? Lengths(bf, expected.Units, expected.TwoPipe) : new LengthSet(0, 0, 0);
    var diameters = Diameters(bgfPerUnit);
    var qDist = PipeQ(expected.DistInsulation, diameters.Distribution);
    var qRiser = PipeQ(expected.RiserInsulation, diameters.Riser);
    var qBranch = PipeQ(expected.BranchInsulation, diameters.Branch);
    var fDist = Fero(PipeSection.Distribution, expected.DistInsulation, expected.DistFittingsInsulated);
    var fRiser = Fero(PipeSection.Riser, expected.RiserInsulation, expected.RiserFittingsInsulated);
    var fBranch = Fero(PipeSection.Branch, expected.BranchInsulation, expected.BranchFittingsInsulated);

    var months = new MonthResult[12];
    var passed = 0;
    for (var i = 0; i < 12; i++)
    {
        var thetaI = profile.HeatingSetpointCelsius;
        var thetaU = 0.5 * (climate.MonthlyOutdoorTemperatureCelsius[i] + thetaI);
        double thetaMean, thetaLimit, phi;
        if (expected.Mode == CircuitMode.Constant)
        {
            thetaMean = 0.5 * (expected.Flow + expected.Return);
            thetaLimit = double.NaN;
            phi = double.NaN;
        }
        else
        {
            var qg = Math.Max(0.0, building.HeatGainsHeating[i] - pre.RecoverableDhwLossesKilowattHours[i]);
            var l = transmission + ventilation[i];
            thetaLimit = thetaI - (15.0 + building.TimeConstantHeatingHours[i]) * (qg + pre.RecoverableDhwLossesKilowattHours[i]) /
                ((30.0 + building.TimeConstantHeatingHours[i]) * l * 1e-3 * 24.0 * calendarDays[i]);
            phi = Math.Max(0.0, (thetaLimit - climate.MonthlyOutdoorTemperatureCelsius[i]) /
                                    (thetaLimit - climate.NormalOutdoorTemperatureCelsius));
            var exponent = 1.3;
            var factor = Math.Pow(phi, 1.0 / exponent);
            var thetaFlow = factor * (expected.Flow - thetaI) + thetaI;
            var thetaReturn = factor * (expected.Return - thetaI) + thetaI;
            thetaMean = 0.5 * (thetaFlow + thetaReturn);
        }
        var deltaBeh = Math.Max(0.0, thetaMean - thetaI);
        var deltaU = Math.Max(0.0, thetaMean - thetaU);
        var qBeh = expected.HydronicDistributionApplicable ? deltaBeh * (
            (expected.DistLocation == PipeLocation.Conditioned ? lengths.Distribution : 0.0) * qDist * fDist +
            (expected.RiserLocation == PipeLocation.Conditioned ? lengths.Riser : 0.0) * qRiser * fRiser +
            lengths.Branch * qBranch * fBranch) : 0.0;
        var qU = expected.HydronicDistributionApplicable ? deltaU * (
            (expected.DistLocation == PipeLocation.Unconditioned ? lengths.Distribution : 0.0) * qDist * fDist +
            (expected.RiserLocation == PipeLocation.Unconditioned ? lengths.Riser : 0.0) * qRiser * fRiser) : 0.0;
        var expectedLoss = (qBeh + qU) * dHeiz[i] * profile.DailyHeatingHours / 1000.0;
        var conditionedLoss = qBeh * dHeiz[i] * profile.DailyHeatingHours / 1000.0;
        var delta = actual[i] - expectedLoss;
        var pass = Math.Abs(delta) <= 1e-9;
        if (pass) passed++;
        months[i] = new MonthResult(i + 1, monthNames[i], dHeiz[i], thetaLimit, phi, thetaMean, thetaU,
            qBeh, qU, conditionedLoss, expectedLoss, actual[i], delta, pass,
            c.ExpectedMonthlyHEBKWh[i], actualHeb[i], actualHeb[i] - c.ExpectedMonthlyHEBKWh[i]);
    }

    var metadata = H5056HeatingDhwCatalog.Metadata(preset);
    var defaults = H5056NormativeDefaults.Resolve(metadata);
    var legacy = H5056ExactDefaultCatalog.Resolve(metadata, defaults);
    var legacyMean = 0.5 * (defaults.HeatingFlowTemperatureCelsius + defaults.HeatingReturnTemperatureCelsius);
    var legacyDelta = Math.Max(0.0, legacyMean - (legacy.HeatingDistributionConditioned ? 20.0 : legacy.UnconditionedRoomTemperatureCelsius));
    var legacyQ = H5056ExactDefaultCatalog.PipeHeatEmissionWattsPerMetreKelvin(legacy.HeatingPipeInsulation);
    var legacyLength = pre.GrossFloorAreaSquareMetres * (legacy.HeatingDistributionLengthPerGrossFloorArea + legacy.HeatingRiserLengthPerGrossFloorArea);
    var legacyVector = Enumerable.Range(0, 12).Select(i => legacyDelta * legacyQ * legacyLength * dHeiz[i] * profile.DailyHeatingHours / 1000.0).ToArray();
    var maxLegacyDelta = Enumerable.Range(0, 12).Max(i => Math.Abs(legacyVector[i] - months[i].ExpectedDistributionKWh));

    var generationTopology = H5056HeatingGenerationCatalog.Resolve(preset);
    var mappingPass = RowMatches(expected, actualRow)
                      && expected.HydronicDistributionApplicable == generationTopology.HasHydronicHeatingDistribution;
    var topologyPass = !expected.HydronicDistributionApplicable
        ? actual.All(x => Math.Abs(x) <= 1e-12)
          && result.CoverageNote.Contains(H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution, StringComparison.Ordinal)
        : Math.Abs(lengths.Distribution - H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, expected.Units, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Distribution, expected.TwoPipe)) <= 1e-12
          && Math.Abs(lengths.Riser - H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, expected.Units, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Riser, expected.TwoPipe)) <= 1e-12
          && Math.Abs(lengths.Branch - H5056HeatingDistributionCatalog.DefaultLengthMetres(bf, expected.Units, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Branch, expected.TwoPipe)) <= 1e-12;
    var storageZeroPass = actualStorage.All(x => Math.Abs(x) <= 1e-12) && !metadata.Features.HasFlag(H5056SystemFeature.HeatingStorage);
    var qhWvPass = passed == 12 && mappingPass && topologyPass;
    var maxHeb = months.Max(x => Math.Abs(x.HebDeltaKWh));
    var actualAnnualSpecific = actualHeb.Sum() / c.GrossFloorAreaM2;
    var annualSpecificDelta = actualAnnualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a;
    var fullHebPass = maxHeb <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh && Math.Abs(annualSpecificDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a;

    cases.Add(new CaseResult(c.Id, c.FixtureId, c.Preset, expected.Source, interpretationId,
        mappingPass, topologyPass, storageZeroPass, qhWvPass, passed,
        bf, expected.Units, bgfPerUnit, lengths, diameters,
        actual.Sum(), months.Sum(x => x.ExpectedDistributionKWh), maxLegacyDelta,
        maxHeb, actualAnnualSpecific, c.ExpectedAnnualSpecificHEBKWhM2a, annualSpecificDelta,
        fullHebPass ? "PASS" : "FAIL_NORMATIVE_CALC", months));
}

var summary = new Summary(cases.Count, cases.Count(x => x.DistributionPass), cases.Sum(x => x.MonthlyCellsPassed),
    cases.Max(x => x.Months.Max(m => Math.Abs(m.DistributionDeltaKWh))), cases.Count(x => x.MappingPass),
    cases.Count(x => x.TopologyPass), cases.Count(x => x.StorageZeroPass), cases.Max(x => x.MaxLegacyProxyAbsDeltaKWh),
    cases.Count, cases.Count(x => x.FullHebStatus == "PASS"), cases.Max(x => x.MaxHebMonthlyAbsDeltaKWh),
    cases.Max(x => Math.Abs(x.HebAnnualSpecificDeltaKWhM2a)));
var report = new ValidationReport("1.0", release,
    "ÖNORM H 5056-1:2025-10 Eq. (1)-(7), (20), (66)-(70), Tables 2-3 and 25-28; H 5056-2:2025-10 equipment topology; B 8110-5 usage-profile th,d",
    interpretationId,
    "Production QH,WV acceptance for ten reference-climate cases. Intermediate QH,WV vectors are independently reconstructed; H 5056-2 publishes final HEB only. All ten equipment rows have no room-heating storage, so QH,WS=0 is checked structurally and numerically. Generation QH,WB remains open.",
    cases.ToArray(), summary);

File.WriteAllText(Path.Combine(outputDirectory, "h5056-distribution-production-validation.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteCsv(Path.Combine(outputDirectory, "h5056-distribution-production-monthly.csv"), report);
WriteMarkdown(Path.Combine(outputDirectory, "H5056_DISTRIBUTION_PRODUCTION_VALIDATION.md"), report);

Console.WriteLine("H5056 DISTRIBUTION PRODUCTION VALIDATION COMPLETE");
Console.WriteLine($"cases={summary.DistributionCasesPassed}/{summary.CaseCount}");
Console.WriteLine($"monthly cells={summary.DistributionMonthlyCellsPassed}/{summary.CaseCount * 12}");
Console.WriteLine($"max QH,WV |delta|={summary.MaxDistributionMonthlyAbsDeltaKWh:R} kWh");
Console.WriteLine($"mapping={summary.MappingCasesPassed}/{summary.CaseCount}; topology/lengths={summary.TopologyCasesPassed}/{summary.CaseCount}; QH,WS zero={summary.StorageZeroCasesPassed}/{summary.CaseCount}");
Console.WriteLine($"removed proxy max |delta|={summary.MaxLegacyProxyAbsDeltaKWh:R} kWh");
Console.WriteLine($"full HEB executed={summary.FullHebCasesExecuted}/{summary.CaseCount}; accepted={summary.FullHebCasesPassed}/{summary.CaseCount}");
foreach (var c in cases) Console.WriteLine($"{c.CaseId}: QH,WV={(c.DistributionPass ? "PASS" : "FAIL")}, annual={c.ActualAnnualDistributionKWh:F6}, old-proxy max |delta|={c.MaxLegacyProxyAbsDeltaKWh:F6}, full HEB={c.FullHebStatus}, max HEB |delta|={c.MaxHebMonthlyAbsDeltaKWh:F6}");
return summary.DistributionCasesPassed == 10 && summary.DistributionMonthlyCellsPassed == 120 && summary.StorageZeroCasesPassed == 10 ? 0 : 1;

static Dictionary<string, SourceRow> SourceRows() => new(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = Row(70,55,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.OneThird,false, PipeLocation.Conditioned,Insulation.OneThird,false, Insulation.None,false,1,false,"H 5056-2 Table 2, p.10"),
    ["EFH-V2-A3-F1"] = Row(70,55,CircuitMode.Sliding, PipeLocation.Conditioned,Insulation.ThreeThirds,false, PipeLocation.Conditioned,Insulation.ThreeThirds,false, Insulation.OneThird,false,1,false,"H 5056-2 Table 3, p.12"),
    ["MFH-V1-A1-F1"] = Row(60,35,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.TwoThirds,false, PipeLocation.Unconditioned,Insulation.TwoThirds,false, Insulation.None,false,1,false,"H 5056-2 Table 12, p.19"),
    ["MFH-V1-A5-F1"] = Row(90,70,CircuitMode.Constant, PipeLocation.Unconditioned,Insulation.None,false, PipeLocation.Unconditioned,Insulation.None,false, Insulation.None,false,36,false,"H 5056-2 Table 16, p.27; H 5056-1 §6.1 actual-system-parts reconciliation", false),
    ["MFH-V2.1-A2-F1"] = Row(70,55,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.ThreeThirds,false, PipeLocation.Unconditioned,Insulation.ThreeThirds,false, Insulation.None,false,1,false,"H 5056-2 Table 13, p.21"),
    ["MFH-V2.2-A4-F1"] = Row(60,35,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.None,false, PipeLocation.Unconditioned,Insulation.None,false, Insulation.TwoThirds,false,36,false,"H 5056-2 Table 15, p.25"),
    ["MFH-V2.2-A7-F1"] = Row(55,45,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.ThreeThirds,true, PipeLocation.Conditioned,Insulation.ThreeThirds,true, Insulation.TwoThirds,true,36,true,"H 5056-2 Table 18, p.31; two-pipe rule"),
    ["MFH-V2.3-A1-F1"] = Row(60,35,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.TwoThirds,false, PipeLocation.Unconditioned,Insulation.TwoThirds,false, Insulation.None,false,1,false,"H 5056-2 Table 12, p.19"),
    ["MFH-V2.3-A8-F1"] = Row(40,30,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.TwoThirds,false, PipeLocation.Unconditioned,Insulation.TwoThirds,false, Insulation.None,false,1,false,"H 5056-2 Table 19, p.33"),
    ["NWG-V2-A1-F1"] = Row(60,35,CircuitMode.Sliding, PipeLocation.Unconditioned,Insulation.ThreeThirds,false, PipeLocation.Conditioned,Insulation.ThreeThirds,false, Insulation.OneThird,false,1,false,"H 5056-2 Table 42, pp.44-45"),
};
static SourceRow Row(double f,double r,CircuitMode m,PipeLocation dl,Insulation di,bool df,PipeLocation rl,Insulation ri,bool rf,Insulation bi,bool bf,int u,bool tp,string s,bool hydronicDistributionApplicable=true) => new(f,r,m,dl,di,df,rl,ri,rf,bi,bf,u,tp,s,hydronicDistributionApplicable);
static double ResolveReferenceArea(EawProject p,EawUseZone z) => p.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding && z.ConditionedNetFloorAreaSquareMetres is { } n && n>0 ? n : 0.8*z.ConditionedGrossFloorAreaSquareMetres;
static LengthSet Lengths(double bf,int units,bool twoPipe) { var per=bf/units; return new(twoPipe?0:units*(7.5+0.048*per),twoPipe?0:units*0.10*per,units*0.70*per); }
static DiameterSet Diameters(double bgf) => new(bgf<250?20:bgf<1000?50:70,bgf<250?20:bgf<1000?30:40,20);
static double PipeQ(Insulation i,double d) => i switch { Insulation.ThreeThirds=>0.20,Insulation.TwoThirds=>0.30,Insulation.OneHalf=>0.30,Insulation.OneThird=>0.45,Insulation.None=>0.0249*d+0.344,_=>throw new ArgumentOutOfRangeException() };
static double Fero(PipeSection s,Insulation i,bool insulated) { var pair=(s,i) switch { (PipeSection.Distribution,Insulation.ThreeThirds)=>(1.70,1.50),(PipeSection.Distribution,Insulation.TwoThirds)=>(1.40,1.30),(PipeSection.Distribution,Insulation.OneHalf)=>(1.33,1.25),(PipeSection.Distribution,Insulation.OneThird)=>(1.25,1.20),(PipeSection.Distribution,Insulation.None)=>(1.20,1.15),(PipeSection.Riser,Insulation.ThreeThirds)=>(1.35,1.25),(PipeSection.Riser,Insulation.TwoThirds)=>(1.20,1.15),(PipeSection.Riser,Insulation.OneHalf)=>(1.17,1.13),(PipeSection.Riser,Insulation.OneThird)=>(1.13,1.10),(PipeSection.Riser,Insulation.None)=>(1.10,1.08),(PipeSection.Branch,Insulation.ThreeThirds)=>(1.21,1.18),(PipeSection.Branch,Insulation.TwoThirds)=>(1.13,1.09),(PipeSection.Branch,Insulation.OneHalf)=>(1.11,1.07),(PipeSection.Branch,Insulation.OneThird)=>(1.09,1.04),(PipeSection.Branch,Insulation.None)=>(1.04,1.01),_=>throw new ArgumentOutOfRangeException()}; return insulated?pair.Item2:pair.Item1; }
static bool RowMatches(SourceRow e,H5056HeatingDistributionInput a) => Math.Abs(e.Flow-a.DesignFlowTemperatureCelsius)<1e-12 && Math.Abs(e.Return-a.DesignReturnTemperatureCelsius)<1e-12 && e.Mode.ToString()==a.CircuitControlMode.ToString() && e.DistLocation.ToString()==a.DistributionLocation.ToString() && e.DistInsulation.ToString()==a.DistributionInsulation.ToString() && e.DistFittingsInsulated==a.DistributionFittingsInsulated && e.RiserLocation.ToString()==a.RiserLocation.ToString() && e.RiserInsulation.ToString()==a.RiserInsulation.ToString() && e.RiserFittingsInsulated==a.RiserFittingsInsulated && e.BranchInsulation.ToString()==a.BranchInsulation.ToString() && e.BranchFittingsInsulated==a.BranchFittingsInsulated && e.Units==a.SystemUnitCount && e.TwoPipe==a.SharedTwoPipeDistribution;
static void WriteCsv(string path,ValidationReport r) { var b=new StringBuilder(); b.AppendLine("case_id,preset,month,month_name,dHeiz,theta_limit_C,phi_HT,theta_H_m_C,theta_i_u_C,q_beh_W,q_u_W,conditioned_QHWV_kWh,expected_QHWV_kWh,production_QHWV_kWh,delta_kWh,pass,expected_HEB_kWh,production_HEB_kWh,HEB_delta_kWh"); foreach(var c in r.Cases) foreach(var m in c.Months) b.AppendLine(string.Join(',',Csv(c.CaseId),Csv(c.Preset),m.Month,Csv(m.MonthName),F(m.HeatingDays),F(m.HeatingLimitTemperatureCelsius),F(m.HeatingCircuitLoad),F(m.MeanHeatingCircuitTemperatureCelsius),F(m.UnconditionedRoomTemperatureCelsius),F(m.ConditionedEquivalentPowerWatts),F(m.UnconditionedEquivalentPowerWatts),F(m.ConditionedDistributionKWh),F(m.ExpectedDistributionKWh),F(m.ActualDistributionKWh),F(m.DistributionDeltaKWh),m.DistributionPass?"true":"false",F(m.ExpectedHebKWh),F(m.ActualHebKWh),F(m.HebDeltaKWh))); File.WriteAllText(path,b.ToString(),new UTF8Encoding(false)); }
static void WriteMarkdown(string path,ValidationReport r) { var b=new StringBuilder(); b.AppendLine("# H 5056 production distribution validation — Phase 3.4\n"); b.AppendLine(r.ClaimBoundary+"\n"); b.AppendLine("## Gate\n"); b.AppendLine($"- QH,WV cases: **{r.Summary.DistributionCasesPassed}/{r.Summary.CaseCount} PASS**"); b.AppendLine($"- monthly cells: **{r.Summary.DistributionMonthlyCellsPassed}/{r.Summary.CaseCount*12} PASS**"); b.AppendLine($"- max monthly QH,WV |Δ|: **{r.Summary.MaxDistributionMonthlyAbsDeltaKWh:R} kWh**"); b.AppendLine($"- typed topology mapping: **{r.Summary.MappingCasesPassed}/{r.Summary.CaseCount} PASS**"); b.AppendLine($"- Tables 25-28 topology/lengths: **{r.Summary.TopologyCasesPassed}/{r.Summary.CaseCount} PASS**"); b.AppendLine($"- no-storage QH,WS identity: **{r.Summary.StorageZeroCasesPassed}/{r.Summary.CaseCount} PASS**"); b.AppendLine($"- removed legacy proxy max |Δ|: **{r.Summary.MaxLegacyProxyAbsDeltaKWh:0.######} kWh**\n"); b.AppendLine("## Cases\n"); b.AppendLine("| Case | annual expected QH,WV | annual production QH,WV | max old proxy |Δ| | QH,WS | full HEB | max HEB |Δ| |"); b.AppendLine("|---|---:|---:|---:|---|---|---:|"); foreach(var c in r.Cases) b.AppendLine($"| {c.CaseId} | {c.ExpectedAnnualDistributionKWh:0.######} | {c.ActualAnnualDistributionKWh:0.######} | {c.MaxLegacyProxyAbsDeltaKWh:0.######} | {(c.StorageZeroPass?"0 PASS":"FAIL")} | {c.FullHebStatus} | {c.MaxHebMonthlyAbsDeltaKWh:0.######} |"); b.AppendLine("\n## Interpretation boundary\n"); b.AppendLine($"Eq. (5)/(6) interpretation ID: `{r.InterpretationId}`. The printed θed in Eq. (5) is bound to the heating-limit temperature calculated by Eq. (6), not to the monthly outdoor-temperature symbol used elsewhere.\n"); foreach(var c in r.Cases) { b.AppendLine($"### {c.CaseId}\n\nSource: {c.Source}\n"); b.AppendLine("| Month | dHeiz | θH,m | q*beh | q*u | expected | production | Δ | status |"); b.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---|"); foreach(var m in c.Months) b.AppendLine($"| {m.MonthName} | {m.HeatingDays:0.###} | {m.MeanHeatingCircuitTemperatureCelsius:0.######} | {m.ConditionedEquivalentPowerWatts:0.######} | {m.UnconditionedEquivalentPowerWatts:0.######} | {m.ExpectedDistributionKWh:0.######} | {m.ActualDistributionKWh:0.######} | {m.DistributionDeltaKWh:0.############} | {(m.DistributionPass?"PASS":"FAIL")} |"); b.AppendLine(); } File.WriteAllText(path,b.ToString(),new UTF8Encoding(false)); }
static string FindRepositoryRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
static string Csv(string s)=>'"'+s.Replace("\"","\"\"")+'"';
static string F(double v)=>double.IsFinite(v)?v.ToString("0.###############",CultureInfo.InvariantCulture):"";

enum CircuitMode{Sliding,Constant} enum PipeLocation{Conditioned,Unconditioned} enum Insulation{ThreeThirds,TwoThirds,OneHalf,OneThird,None} enum PipeSection{Distribution,Riser,Branch}
sealed record SourceRow(double Flow,double Return,CircuitMode Mode,PipeLocation DistLocation,Insulation DistInsulation,bool DistFittingsInsulated,PipeLocation RiserLocation,Insulation RiserInsulation,bool RiserFittingsInsulated,Insulation BranchInsulation,bool BranchFittingsInsulated,int Units,bool TwoPipe,string Source,bool HydronicDistributionApplicable);
sealed record LengthSet(double Distribution,double Riser,double Branch); sealed record DiameterSet(double Distribution,double Riser,double Branch);
sealed record ClosureCorpus(ClosureTolerance Tolerances,ClosureCase[] Cases); sealed record ClosureTolerance(double MonthlyDisplayAbsoluteKWh,double AnnualSpecificDisplayKWhPerM2a); sealed record ClosureCase(string Id,string FixtureId,string Preset,int Fall,double GrossFloorAreaM2,double[] ExpectedMonthlyHEBKWh,double ExpectedAnnualSpecificHEBKWhM2a,string UpstreamStatus,int? B8110HeatingCaseNumber,string ClimateBasis);
sealed record MonthResult(int Month,string MonthName,double HeatingDays,double HeatingLimitTemperatureCelsius,double HeatingCircuitLoad,double MeanHeatingCircuitTemperatureCelsius,double UnconditionedRoomTemperatureCelsius,double ConditionedEquivalentPowerWatts,double UnconditionedEquivalentPowerWatts,double ConditionedDistributionKWh,double ExpectedDistributionKWh,double ActualDistributionKWh,double DistributionDeltaKWh,bool DistributionPass,double ExpectedHebKWh,double ActualHebKWh,double HebDeltaKWh);
sealed record CaseResult(string CaseId,string FixtureId,string Preset,string Source,string InterpretationId,bool MappingPass,bool TopologyPass,bool StorageZeroPass,bool DistributionPass,int MonthlyCellsPassed,double ReferenceAreaM2,int SystemUnits,double GrossFloorAreaPerUnitM2,LengthSet Lengths,DiameterSet Diameters,double ActualAnnualDistributionKWh,double ExpectedAnnualDistributionKWh,double MaxLegacyProxyAbsDeltaKWh,double MaxHebMonthlyAbsDeltaKWh,double ActualHebAnnualSpecificKWhM2a,double ExpectedHebAnnualSpecificKWhM2a,double HebAnnualSpecificDeltaKWhM2a,string FullHebStatus,MonthResult[] Months);
sealed record Summary(int CaseCount,int DistributionCasesPassed,int DistributionMonthlyCellsPassed,double MaxDistributionMonthlyAbsDeltaKWh,int MappingCasesPassed,int TopologyCasesPassed,int StorageZeroCasesPassed,double MaxLegacyProxyAbsDeltaKWh,int FullHebCasesExecuted,int FullHebCasesPassed,double MaxHebMonthlyAbsDeltaKWh,double MaxHebAnnualSpecificAbsDeltaKWhM2a);
sealed record ValidationReport(string SchemaVersion,string Release,string NormativeBasis,string InterpretationId,string ClaimBoundary,CaseResult[] Cases,Summary Summary);
