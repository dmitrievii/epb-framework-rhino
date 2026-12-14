using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

const string release = "0.6.0-alpha.47-phase3.11-eq114-allocation-production";
const double tolerance = 1e-9;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts", "phase3.11-h5056-eq114-allocation");
Directory.CreateDirectory(outDir);

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    Converters = { new JsonStringEnumConverter() }
};
var corpus = JsonSerializer.Deserialize<Corpus>(
    File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")),
    new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
var cases = corpus.Cases.Where(x => x.UpstreamStatus == "READY_REAL_RK").Take(10).ToArray();
if (cases.Length != 10) throw new InvalidOperationException($"Expected 10 READY_REAL_RK cases, got {cases.Length}.");

var monthly = new List<MonthEvidence>();
var caseEvidence = new List<CaseEvidence>();
foreach (var c in cases)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber!.Value}.json")));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset);
    var request = new EawCalculationRequest(
        project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.11 Eq114/allocation") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var calc = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = calc.H5056HeatingDhw?.Zones.SingleOrDefault()
                 ?? throw new InvalidOperationException($"No H5056 result for {c.Id}: {string.Join(" | ", calc.Diagnostics.Select(x => x.Message))}");
    var generation = result.HeatingGeneration ?? throw new InvalidOperationException($"No generation diagnostics for {c.Id}.");
    var route = generation.Route;
    var maxAllocationDelta = 0.0;
    for (var i = 0; i < 12; i++)
    {
        var m = generation.Months[i];
        var allocationDelta = m.CombinedGenerationLossBeforeAllocationKilowattHours
                              - m.HeatingGenerationLossKilowattHours
                              - m.DhwGenerationLossKilowattHours;
        maxAllocationDelta = Math.Max(maxAllocationDelta, Math.Abs(allocationDelta));
        monthly.Add(new MonthEvidence(
            c.Id, i + 1, route,
            c.ExpectedMonthlyHEBKWh[i], result.HeatingEnergyDemandKilowattHours[i],
            m.RequiredHeatingKilowattHours, m.RequiredDhwKilowattHours,
            m.HeatingShare, m.DhwShare,
            m.DhwTemperatureBasisCelsius, m.CombinedBoilerMeanTemperatureCelsius,
            m.CombinedBoilerDhwTemperatureBasis, m.Eq114SourceStatus,
            m.Eq114PrintedStorageTemperatureIsDefined,
            m.BoilerOrHeatExchangerLossKilowattHours,
            m.CombinedCyclingLossKilowattHours,
            m.CombinedGenerationLossBeforeAllocationKilowattHours,
            m.HeatingGenerationLossKilowattHours,
            m.DhwGenerationLossKilowattHours,
            allocationDelta,
            result.Ledger.AuxiliaryEnergyHeating[i] + result.Ledger.AuxiliaryEnergyDhw[i]));
    }
    caseEvidence.Add(new CaseEvidence(
        c.Id, c.Preset, route,
        generation.Months[0].Eq114SourceStatus,
        generation.Months[0].Eq114PrintedStorageTemperatureIsDefined,
        maxAllocationDelta,
        generation.Months.All(m => Math.Abs(m.CombinedLossAllocationIdentityDeltaKilowattHours) <= tolerance),
        result.HeatingEnergyDemandKilowattHours.ToArray().Zip(c.ExpectedMonthlyHEBKWh, (a, b) => Math.Abs(a - b)).Max()));
}

var combinedBoilers = caseEvidence.Where(x => x.Route == H5056HeatingGenerationRoute.CombinedBoiler).ToArray();
if (combinedBoilers.Length != 5) throw new InvalidOperationException($"Expected five combined-boiler cases, got {combinedBoilers.Length}.");
var noStorage = combinedBoilers.Where(x => x.Eq114SourceStatus == H5056Eq114SourceStatus.ReconciledNoStorageSourceGapEq48Analogy).ToArray();
var withStorage = combinedBoilers.Where(x => x.Eq114SourceStatus == H5056Eq114SourceStatus.SourceExactStorageTemperatureTable16).ToArray();
if (noStorage.Length != 2 || withStorage.Length != 3)
    throw new InvalidOperationException($"Expected 2 no-storage reconciliations and 3 storage-source-exact cases; got {noStorage.Length}/{withStorage.Length}.");

var a2Case = cases.Single(x => x.Id == "EFH-V2-A2-F1");
var a2 = monthly.Single(x => x.CaseId == a2Case.Id && x.Month == 1);
var a2Preset = Enum.Parse<H5056HeatingDhwPreset>(a2Case.Preset);
var a2Row = H5056HeatingGenerationCatalog.Resolve(a2Preset);
var a2Meta = H5056HeatingDhwCatalog.Metadata(a2Preset);
var hh = H5056NormativeDefaults.HigherToLowerHeatingValueFactor(a2Meta.EnergyCarrier);
var a2MonthDiagnostic = GetGenerationMonth(root, a2Case, a2Preset, 0);
var totalAux = a2.TotalAuxiliaryKilowattHours;
var baseBeforeGenerationAndAux = a2.ActualHebKilowattHours - a2.CombinedGenerationLossKilowattHours - totalAux;
var targetMarginForGenerationAndAux = a2.TargetHebKilowattHours - baseBeforeGenerationAndAux;
var conservativeMinimumOperatingLoss = a2Row.SystemUnitCount * H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(
    a2MonthDiagnostic.NominalPowerPerSystemKilowatts,
    a2MonthDiagnostic.AvailableHours,
    a2MonthDiagnostic.LoadFactor,
    hh,
    a2MonthDiagnostic.Eta100,
    a2MonthDiagnostic.Eta30,
    0.0);
var conservativeMinimumHeb = baseBeforeGenerationAndAux + conservativeMinimumOperatingLoss;
var conservativeGap = conservativeMinimumHeb - a2.TargetHebKilowattHours;

var sensitivity = new List<Sensitivity>();
void AddSensitivity(string id, double? dhwBasis, double? forcedMean)
{
    var theta = forcedMean ?? H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(
        a2MonthDiagnostic.MeanHeatingCircuitTemperatureCelsius,
        dhwBasis!.Value,
        a2MonthDiagnostic.DhwShare);
    var qbb = H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(
        H5056NormativeEquationKernel.Eq325To327BoilerDefaults(
            a2MonthDiagnostic.NominalPowerPerSystemKilowatts,
            a2Row.EfficiencyA, a2Row.EfficiencyB, a2Row.EfficiencyC, a2Row.EfficiencyD, a2Row.StandbyE, a2Row.StandbyF).QbbPb,
        theta,
        a2MonthDiagnostic.GeneratorRoomTemperatureCelsius);
    var principal = a2Row.SystemUnitCount * H5056NormativeEquationKernel.Eq87Or88ModulatingBoilerLoss(
        a2MonthDiagnostic.NominalPowerPerSystemKilowatts,
        a2MonthDiagnostic.AvailableHours,
        a2MonthDiagnostic.LoadFactor,
        hh,
        a2MonthDiagnostic.Eta100,
        a2MonthDiagnostic.Eta30,
        qbb);
    var combined = principal + a2MonthDiagnostic.CombinedCyclingLossKilowattHours;
    var total = baseBeforeGenerationAndAux + combined + totalAux;
    sensitivity.Add(new(id, dhwBasis, theta, qbb, principal, combined, total, total - a2.TargetHebKilowattHours));
}
AddSensitivity("production_eq48_analogy", a2MonthDiagnostic.DhwTemperatureBasisCelsius, null);
AddSensitivity("printed_eq114_minimum_40C", null, 40.0);
AddSensitivity("hypothetical_storage_basis_55C", 55.0, null);
AddSensitivity("hypothetical_storage_basis_60C", 60.0, null);
AddSensitivity("hypothetical_direct_storage_basis_65C", 65.0, null);

var baselineCsv = Path.Combine(root, "artifacts", "phase3.10-h5056-residual-classification", "h5056-residual-classification-monthly.csv");
var a4Baseline = ReadBaselineActual(baselineCsv, "MFH-V2.2-A4-F1", 1);
var a4Current = monthly.Single(x => x.CaseId == "MFH-V2.2-A4-F1" && x.Month == 1).ActualHebKilowattHours;
var a4UnchangedDelta = a4Current - a4Baseline;

var maxAllocation = monthly.Where(x => IsCombined(x.Route)).Max(x => Math.Abs(x.AllocationIdentityDeltaKilowattHours));
var combinedCells = monthly.Count(x => IsCombined(x.Route));
var boilerCells = monthly.Count(x => x.Route == H5056HeatingGenerationRoute.CombinedBoiler);
var pass = combinedBoilers.All(x => x.AllocationIdentityPass)
           && maxAllocation <= tolerance
           && conservativeGap > 0.0
           && Math.Abs(a4UnchangedDelta) <= tolerance;
if (!pass) throw new InvalidOperationException("Phase3.11 Eq114/allocation formal gate failed.");

var report = new
{
    release,
    interpretationProfiles = new[]
    {
        H5056HeatingGenerationInterpretationProfiles.NoStorageEq114Reconciliation,
        H5056HeatingGenerationInterpretationProfiles.CombinedLossAllocation,
    },
    sourceConclusion = "Eq.114 is source-exact only when theta_TW,WS,m exists. For no-storage combined boilers H5056-1 has no printed substitution; Eq.48 analogy remains a fail-visible reconciliation.",
    counts = new
    {
        combinedBoilerCases = combinedBoilers.Length,
        combinedBoilerMonthlyCells = boilerCells,
        noStorageReconciledCases = noStorage.Length,
        storageSourceExactCases = withStorage.Length,
        allCombinedMonthlyCells = combinedCells,
    },
    allocation = new
    {
        maxIdentityDeltaKilowattHours = maxAllocation,
        toleranceKilowattHours = tolerance,
        equationRoute = "Eq.(9)-(12) -> Eq.(58) Qkom,WB*r_h and Eq.(27) Qkom,WB*r_tw",
    },
    a2January = new
    {
        a2.TargetHebKilowattHours,
        a2.ActualHebKilowattHours,
        a2.CombinedGenerationLossKilowattHours,
        totalAuxiliaryKilowattHours = totalAux,
        baseBeforeGenerationAndAuxiliaryKilowattHours = baseBeforeGenerationAndAux,
        targetMarginForGenerationAndAuxiliaryKilowattHours = targetMarginForGenerationAndAux,
        higherToLowerHeatingValueFactor = hh,
        a2MonthDiagnostic.Eta30,
        conservativeMinimumOperatingLossKilowattHours = conservativeMinimumOperatingLoss,
        conservativeMinimumHebKilowattHours = conservativeMinimumHeb,
        conservativeGapAboveTargetKilowattHours = conservativeGap,
        proof = "qbb=0, cycling=0 and auxiliary=0 are deliberately more favorable than the printed route; the target remains below the resulting lower bound.",
        sensitivity,
    },
    quarantinedA4 = new
    {
        baselineJanuaryHebKilowattHours = a4Baseline,
        currentJanuaryHebKilowattHours = a4Current,
        deltaKilowattHours = a4UnchangedDelta,
        targetFittingApplied = false,
    },
    cases = caseEvidence,
    monthly,
    formalPass = pass,
};

File.WriteAllText(Path.Combine(outDir, "h5056-eq114-allocation-validation.json"), JsonSerializer.Serialize(report, jsonOptions));
WriteCsv(Path.Combine(outDir, "h5056-eq114-allocation-monthly.csv"), monthly);
WriteSensitivityCsv(Path.Combine(outDir, "h5056-eq114-a2-january-sensitivity.csv"), sensitivity);
File.WriteAllText(Path.Combine(outDir, "H5056_EQ114_ALLOCATION_VALIDATION.md"), BuildMarkdown(release, combinedBoilers, noStorage, withStorage, maxAllocation, a2, baseBeforeGenerationAndAux, targetMarginForGenerationAndAux, conservativeMinimumOperatingLoss, conservativeMinimumHeb, conservativeGap, sensitivity, a4Baseline, a4Current, a4UnchangedDelta));
var marker = new
{
    release,
    status = "PASS",
    combinedBoilerCases = "5/5",
    combinedBoilerMonthlyCells = "60/60",
    noStorageReconciliations = "2/2",
    storageSourceExact = "3/3",
    allCombinedAllocationCells = $"{combinedCells}/{combinedCells}",
    maxAllocationIdentityDeltaKilowattHours = maxAllocation,
    a2JanuaryConservativeGapAboveTargetKilowattHours = conservativeGap,
    a4JanuaryProductionChangeKilowattHours = a4UnchangedDelta,
};
File.WriteAllText(Path.Combine(outDir, "FORMAL_PHASE3_11_H5056_EQ114_ALLOCATION_PASS.json"), JsonSerializer.Serialize(marker, jsonOptions));
Console.WriteLine($"PHASE3.11 PASS | combined boiler 5/5 | cells 60/60 | allocation max {maxAllocation:R} kWh | A2 lower-bound gap {conservativeGap:R} kWh | A4 change {a4UnchangedDelta:R} kWh");
Console.WriteLine($"REPORT | {Path.Combine(outDir, "H5056_EQ114_ALLOCATION_VALIDATION.md")}");

static bool IsCombined(H5056HeatingGenerationRoute route) => route is H5056HeatingGenerationRoute.CombinedBoiler or H5056HeatingGenerationRoute.CombinedDistrictSecondary or H5056HeatingGenerationRoute.CombinedDistrictTertiary;

static H5056HeatingGenerationMonthDiagnostic GetGenerationMonth(string root, ClosureCase c, H5056HeatingDhwPreset preset, int month)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber!.Value}.json")));
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.11 proof") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    return new At2025EawCalculationOrchestrator().Calculate(request).H5056HeatingDhw!.Zones.Single().HeatingGeneration!.Months[month];
}

static double ReadBaselineActual(string path, string caseId, int month)
{
    foreach (var line in File.ReadLines(path).Skip(1))
    {
        var p = ParseCsv(line);
        if (p.Count >= 4 && p[0] == caseId && int.Parse(p[1], CultureInfo.InvariantCulture) == month)
            return double.Parse(p[3], CultureInfo.InvariantCulture);
    }
    throw new InvalidOperationException($"Baseline {caseId} month {month} not found.");
}

static List<string> ParseCsv(string line)
{
    var values = new List<string>(); var sb = new StringBuilder(); var quoted = false;
    for (var i = 0; i < line.Length; i++)
    {
        var ch = line[i];
        if (ch == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else quoted = !quoted; }
        else if (ch == ',' && !quoted) { values.Add(sb.ToString()); sb.Clear(); }
        else sb.Append(ch);
    }
    values.Add(sb.ToString()); return values;
}

static void WriteCsv(string path, IReadOnlyList<MonthEvidence> rows)
{
    var sb = new StringBuilder();
    sb.AppendLine("case,month,route,target_HEB,actual_HEB,required_H,required_TW,r_h,r_tw,dhw_temperature_basis,theta_kom,eq114_basis,eq114_source_status,printed_storage_temperature_defined,principal_loss,combined_cycling,total_Qkom_WB,allocated_H,allocated_TW,allocation_delta,total_auxiliary");
    foreach (var x in rows)
        sb.AppendLine(string.Join(',', Q(x.CaseId), x.Month, x.Route, F(x.TargetHebKilowattHours), F(x.ActualHebKilowattHours), F(x.RequiredHeatingKilowattHours), F(x.RequiredDhwKilowattHours), F(x.HeatingShare), F(x.DhwShare), F(x.DhwTemperatureBasisCelsius), F(x.CombinedBoilerMeanTemperatureCelsius), x.Eq114Basis, x.Eq114SourceStatus, x.Eq114PrintedStorageTemperatureIsDefined, F(x.PrincipalGenerationLossKilowattHours), F(x.CombinedCyclingLossKilowattHours), F(x.CombinedGenerationLossKilowattHours), F(x.HeatingAllocatedGenerationLossKilowattHours), F(x.DhwAllocatedGenerationLossKilowattHours), F(x.AllocationIdentityDeltaKilowattHours), F(x.TotalAuxiliaryKilowattHours)));
    File.WriteAllText(path, sb.ToString());
}

static void WriteSensitivityCsv(string path, IReadOnlyList<Sensitivity> rows)
{
    var sb = new StringBuilder("scenario,dhw_basis_C,theta_kom_C,qbb,principal_loss_kWh,combined_loss_kWh,total_HEB_kWh,delta_to_target_kWh\n");
    foreach (var x in rows) sb.AppendLine(string.Join(',', Q(x.Id), x.DhwBasisCelsius is null ? "" : F(x.DhwBasisCelsius.Value), F(x.CombinedMeanTemperatureCelsius), F(x.StandbyLossFraction), F(x.PrincipalLossKilowattHours), F(x.CombinedLossKilowattHours), F(x.TotalHebKilowattHours), F(x.DeltaToTargetKilowattHours)));
    File.WriteAllText(path, sb.ToString());
}

static string BuildMarkdown(string release, IReadOnlyList<CaseEvidence> boilers, IReadOnlyList<CaseEvidence> noStorage, IReadOnlyList<CaseEvidence> storage, double maxAllocation, MonthEvidence a2, double baseValue, double targetMargin, double minLoss, double minHeb, double minGap, IReadOnlyList<Sensitivity> sensitivity, double a4Baseline, double a4Current, double a4Delta)
{
    var b = new StringBuilder();
    b.AppendLine("# H 5056 Eq. (114) and combined-generation allocation — Phase 3.11").AppendLine();
    b.AppendLine($"Release: **{release}**").AppendLine();
    b.AppendLine("## Source conclusion").AppendLine();
    b.AppendLine("Eq. (114) explicitly requires `θTW,WS,m`. H 5056-1 Table 16 provides that value only for storage types, while the H 5056-2 combi-boiler rows under review explicitly specify **no DHW storage**. Therefore there is no source-exact no-storage substitution to transcribe. Production retains the Eq. (48) `θTW,m` analogy followed by the printed 40 °C floor as a machine-visible reconciliation; it is not labelled source-exact.").AppendLine();
    b.AppendLine("## Allocation").AppendLine();
    b.AppendLine("`Qkom,WB` is calculated once. Eq. (9)–(12) supplies `r_h/r_tw`; Eq. (58) receives `Qkom,WB·r_h` and Eq. (27) receives `Qkom,WB·r_tw`. The split is accounting only and cannot change total HEB.").AppendLine();
    b.AppendLine($"- combined-boiler cases: **{boilers.Count}/5**");
    b.AppendLine($"- no-storage reconciliations: **{noStorage.Count}/2**");
    b.AppendLine($"- source-exact storage routes: **{storage.Count}/3**");
    b.AppendLine($"- maximum allocation identity delta: **{maxAllocation:R} kWh**").AppendLine();
    b.AppendLine("## EFH-V2-A2-F1 January lower-bound proof").AppendLine();
    b.AppendLine("| Quantity | kWh |").AppendLine("|---|---:|");
    b.AppendLine($"| Published target HEB | {a2.TargetHebKilowattHours:F6} |");
    b.AppendLine($"| Production HEB | {a2.ActualHebKilowattHours:F6} |");
    b.AppendLine($"| Base before generation and auxiliary | {baseValue:F6} |");
    b.AppendLine($"| Target margin available for generation + auxiliary | {targetMargin:F6} |");
    b.AppendLine($"| Conservative minimum Eq. (116) operating loss (`qbb=0`) | {minLoss:F6} |");
    b.AppendLine($"| Conservative minimum HEB (cycling and auxiliaries omitted) | {minHeb:F6} |");
    b.AppendLine($"| Minimum result above target | **{minGap:F6}** |").AppendLine();
    b.AppendLine("The proof is more favorable than the standard: standby loss is forced to zero and both cycling and auxiliary energy are omitted. The target still lies below the result. Eq. (114) and the H/TW allocation therefore cannot be used to close this cell without violating Eq. (116), Table 18 or Table 65.").AppendLine();
    b.AppendLine("## Eq. (114) sensitivity").AppendLine();
    b.AppendLine("| Scenario | θkom, K,m °C | Total HEB kWh | Δ target kWh |").AppendLine("|---|---:|---:|---:|");
    foreach (var x in sensitivity) b.AppendLine($"| {x.Id} | {x.CombinedMeanTemperatureCelsius:F6} | {x.TotalHebKilowattHours:F6} | {x.DeltaToTargetKilowattHours:F6} |");
    b.AppendLine().AppendLine("## A4 quarantine guard").AppendLine();
    b.AppendLine($"MFH-V2.2-A4-F1 January remained unchanged: baseline `{a4Baseline:R}`, current `{a4Current:R}`, delta `{a4Delta:R}` kWh. No target-fitting branch was added.");
    return b.ToString();
}

static string F(double x) => x.ToString("R", CultureInfo.InvariantCulture);
static string Q(string x) => '"' + x.Replace("\"", "\"\"") + '"';
static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d!=null){if(File.Exists(Path.Combine(d.FullName,"IVANCALC.Eaw.sln")))return d.FullName;d=d.Parent;}throw new Exception("Root not found.");}

sealed record Corpus(Tolerance Tolerances, ClosureCase[] Cases);
sealed record Tolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
sealed record ClosureCase(string Id, string FixtureId, string Preset, double GrossFloorAreaM2, double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a, string UpstreamStatus, int? B8110HeatingCaseNumber);
sealed record MonthEvidence(string CaseId, int Month, H5056HeatingGenerationRoute Route, double TargetHebKilowattHours, double ActualHebKilowattHours, double RequiredHeatingKilowattHours, double RequiredDhwKilowattHours, double HeatingShare, double DhwShare, double DhwTemperatureBasisCelsius, double CombinedBoilerMeanTemperatureCelsius, H5056CombinedBoilerDhwTemperatureBasis Eq114Basis, H5056Eq114SourceStatus Eq114SourceStatus, bool Eq114PrintedStorageTemperatureIsDefined, double PrincipalGenerationLossKilowattHours, double CombinedCyclingLossKilowattHours, double CombinedGenerationLossKilowattHours, double HeatingAllocatedGenerationLossKilowattHours, double DhwAllocatedGenerationLossKilowattHours, double AllocationIdentityDeltaKilowattHours, double TotalAuxiliaryKilowattHours);
sealed record CaseEvidence(string CaseId, string Preset, H5056HeatingGenerationRoute Route, H5056Eq114SourceStatus Eq114SourceStatus, bool Eq114PrintedStorageTemperatureIsDefined, double MaxAllocationIdentityDeltaKilowattHours, bool AllocationIdentityPass, double MaxHebResidualKilowattHours);
sealed record Sensitivity(string Id, double? DhwBasisCelsius, double CombinedMeanTemperatureCelsius, double StandbyLossFraction, double PrincipalLossKilowattHours, double CombinedLossKilowattHours, double TotalHebKilowattHours, double DeltaToTargetKilowattHours);
