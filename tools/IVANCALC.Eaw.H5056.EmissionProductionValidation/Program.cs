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

const string release = "0.6.0-alpha.48-phase3.12-eq94-feaz-production";
var root = FindRepositoryRoot();
var outputDirectory = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(root, "artifacts", "phase3.3-h5056-emission-production");
Directory.CreateDirectory(outputDirectory);

var jsonOptions = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
};
var corpus = JsonSerializer.Deserialize<ClosureCorpus>(
                 File.ReadAllText(Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json")),
                 jsonOptions)
             ?? throw new InvalidOperationException("Could not deserialize H 5056-2 numerical closure corpus.");
var selected = corpus.Cases
    .Where(x => x.UpstreamStatus == "READY_REAL_RK")
    .OrderBy(x => x.Id, StringComparer.Ordinal)
    .ToArray();
if (selected.Length != 10)
    throw new InvalidOperationException($"Expected ten READY_REAL_RK cases, got {selected.Length}.");

var sourceRows = SourceRows();
var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
var cases = new List<CaseResult>();

foreach (var c in selected)
{
    if (!sourceRows.TryGetValue(c.Id, out var expected))
        throw new InvalidOperationException($"No independent source row registered for {c.Id}.");

    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, false);
    var request = new EawCalculationRequest(
        project,
        ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"H5056 emission production validation {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));

    var orchestration = new At2025EawCalculationOrchestrator().Calculate(request);
    var h5056 = orchestration.H5056HeatingDhw
                ?? throw new InvalidOperationException($"{c.Id}: H 5056 result is missing. Stage={orchestration.Stage}.");
    var result = h5056.Zones.SingleOrDefault()
                 ?? throw new InvalidOperationException($"{c.Id}: no H 5056 zone result. " +
                                                        string.Join(" | ", orchestration.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var pre = h5056.PreBalance.Zones.Single();
    var period = result.HeatingPeriod ?? throw new InvalidOperationException($"{c.Id}: heating-period result is missing.");
    var heatingDays = period.MonthlyHeatingDays?.ToArray()
                      ?? throw new InvalidOperationException($"{c.Id}: dHeiz is not source-closed ({period.MappingState}).");
    var profile = profileService.Resolve(zone.UsageProfileId);
    var expectedBf = ResolveReferenceArea(project, zone);
    var actualEmission = result.Ledger.HeatingEmissionLosses.ToArray();
    var actualHeb = result.HeatingEnergyDemandKilowattHours.ToArray();
    var exact = H5056ExactDefaultCatalog.Resolve(H5056HeatingDhwCatalog.Metadata(preset), H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(preset)));

    var expectedSpecific = expected.Q1 + expected.Q2 + expected.Q3;
    var dedicatedEq94Route = H5056HeatingGenerationCatalog.Resolve(preset).UsesDedicatedRoomHeaterEq94LossRoute;
    var months = new MonthResult[12];
    var emissionCellsPassed = 0;
    for (var i = 0; i < 12; i++)
    {
        var expectedEmission = dedicatedEq94Route
            ? 0.0
            : expectedSpecific * heatingDays[i] * profile.DailyHeatingHours * expectedBf / 1000.0;
        var delta = actualEmission[i] - expectedEmission;
        var pass = Math.Abs(delta) <= 1e-9;
        if (pass) emissionCellsPassed++;
        months[i] = new MonthResult(i + 1, monthNames[i], heatingDays[i], expectedEmission, actualEmission[i], delta,
            c.ExpectedMonthlyHEBKWh[i], actualHeb[i], actualHeb[i] - c.ExpectedMonthlyHEBKWh[i], pass);
    }

    var mappingPass = exact.RoomControlType == expected.Control &&
                      exact.EmitterType == expected.Emitter &&
                      exact.HeatingCostAccountingType == expected.Accounting;
    var areaPass = Math.Abs(pre.ReferenceFloorAreaSquareMetres - expectedBf) <= 1e-12;
    var hoursPass = Math.Abs(profile.DailyHeatingHours - expected.DailyHeatingHours) <= 1e-12;
    var emissionPass = mappingPass && areaPass && hoursPass && emissionCellsPassed == 12;
    var maxHebMonthly = months.Max(x => Math.Abs(x.HebDeltaKWh));
    var actualAnnualSpecific = actualHeb.Sum() / c.GrossFloorAreaM2;
    var annualSpecificDelta = actualAnnualSpecific - c.ExpectedAnnualSpecificHEBKWhM2a;
    var fullHebPass = maxHebMonthly <= corpus.Tolerances.MonthlyDisplayAbsoluteKWh &&
                      Math.Abs(annualSpecificDelta) <= corpus.Tolerances.AnnualSpecificDisplayKWhPerM2a;

    cases.Add(new CaseResult(
        c.Id, c.FixtureId, c.Preset, zone.UsageProfileId.Value, expected.Source,
        expected.Control.ToString(), exact.RoomControlType.ToString(), expected.Q1,
        expected.Emitter.ToString(), exact.EmitterType.ToString(), expected.Q2,
        expected.Accounting.ToString(), exact.HeatingCostAccountingType.ToString(), expected.Q3,
        expectedBf, pre.ReferenceFloorAreaSquareMetres, expected.DailyHeatingHours, profile.DailyHeatingHours,
        emissionCellsPassed, emissionPass, mappingPass, areaPass, hoursPass,
        actualEmission.Sum(), months.Sum(x => x.ExpectedEmissionKWh),
        maxHebMonthly, actualAnnualSpecific, c.ExpectedAnnualSpecificHEBKWhM2a, annualSpecificDelta,
        fullHebPass ? "PASS" : "FAIL_NORMATIVE_CALC", months));
}

var report = new ValidationReport(
    "1.0", release,
    "ÖNORM H 5056-1:2025-10 Eq. (64)-(65), Eq. (94), Tables 22-24 and 37; H 5056-2:2025-10 equipment rows; B 8110-5 usage-profile th,d",
    "Production QH,WA acceptance. Raumheizgeräte/Herde use the dedicated Eq. (94) regulation/adaptability route and therefore do not receive Eq. (64)/(65) a second time. H 5056-2 does not publish intermediate QH,WA vectors.",
    cases.ToArray(),
    new Summary(
        cases.Count,
        cases.Count(x => x.EmissionPass),
        cases.Sum(x => x.EmissionCellsPassed),
        cases.Max(x => x.Months.Max(m => Math.Abs(m.EmissionDeltaKWh))),
        cases.Count(x => x.MappingPass),
        cases.Count(x => x.AreaPass),
        cases.Count(x => x.HoursPass),
        cases.Count(x => x.FullHebStatus != "BLOCKED_RUNTIME"),
        cases.Count(x => x.FullHebStatus == "PASS"),
        cases.Max(x => x.MaxHebMonthlyAbsDeltaKWh),
        cases.Max(x => Math.Abs(x.HebAnnualSpecificDeltaKWhM2a))));

File.WriteAllText(Path.Combine(outputDirectory, "h5056-emission-production-validation.json"), JsonSerializer.Serialize(report, jsonOptions), new UTF8Encoding(false));
WriteCsv(Path.Combine(outputDirectory, "h5056-emission-production-monthly.csv"), report);
WriteMarkdown(Path.Combine(outputDirectory, "H5056_EMISSION_PRODUCTION_VALIDATION.md"), report);

Console.WriteLine("H5056 EMISSION PRODUCTION VALIDATION COMPLETE");
Console.WriteLine($"cases={report.Summary.EmissionCasesPassed}/{report.Summary.CaseCount}");
Console.WriteLine($"monthly cells={report.Summary.EmissionMonthlyCellsPassed}/{report.Summary.CaseCount * 12}");
Console.WriteLine($"max emission |delta|={report.Summary.MaxEmissionMonthlyAbsDeltaKWh:R} kWh");
Console.WriteLine($"mapping={report.Summary.MappingCasesPassed}/{report.Summary.CaseCount}; BF={report.Summary.AreaCasesPassed}/{report.Summary.CaseCount}; th,d={report.Summary.HoursCasesPassed}/{report.Summary.CaseCount}");
Console.WriteLine($"full HEB executed={report.Summary.FullHebCasesExecuted}/{report.Summary.CaseCount}; accepted={report.Summary.FullHebCasesPassed}/{report.Summary.CaseCount}");
foreach (var c in report.Cases)
    Console.WriteLine($"{c.CaseId}: QHWA={(c.EmissionPass ? "PASS" : "FAIL")}, annual={c.ActualAnnualEmissionKWh:F6} kWh, full HEB={c.FullHebStatus}, max |delta|={c.MaxHebMonthlyAbsDeltaKWh:F6} kWh");

return report.Summary.EmissionCasesPassed == 10 && report.Summary.EmissionMonthlyCellsPassed == 120 ? 0 : 1;

static Dictionary<string, SourceRow> SourceRows() => new(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = Row(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, 0.88, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 2, p. 10", 24.0),
    ["EFH-V2-A3-F1"] = Row(H5056RoomControlType.ManualValves, 1.83, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 3, p. 12", 24.0),
    ["MFH-V1-A1-F1"] = Row(H5056RoomControlType.ThermostaticValves, 1.25, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 12, p. 19", 24.0),
    ["MFH-V1-A5-F1"] = Row(H5056RoomControlType.NoControl, 2.91, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 16, p. 27", 24.0),
    ["MFH-V2.1-A2-F1"] = Row(H5056RoomControlType.ThermostaticValves, 1.25, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 13, p. 21", 24.0),
    ["MFH-V2.2-A4-F1"] = Row(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, 0.88, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 15, p. 25", 24.0),
    ["MFH-V2.2-A7-F1"] = Row(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, 0.88, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 18, p. 31", 24.0),
    ["MFH-V2.3-A1-F1"] = Row(H5056RoomControlType.ThermostaticValves, 1.25, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 12, p. 19", 24.0),
    ["MFH-V2.3-A8-F1"] = Row(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, 0.88, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 19, p. 33", 24.0),
    ["NWG-V2-A1-F1"] = Row(H5056RoomControlType.ManualValves, 1.83, H5056EmitterType.RadiatorOrIndividualHeater, 0.25, "H 5056-2 Table 42, p. 44", 14.0),
};

static SourceRow Row(H5056RoomControlType control, double q1, H5056EmitterType emitter, double q2, string source, double hours) =>
    new(control, q1, emitter, q2, H5056HeatingCostAccountingType.Individual, 0.0, source, hours);

static double ResolveReferenceArea(EawProject project, EawUseZone zone)
{
    if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
        zone.ConditionedNetFloorAreaSquareMetres is { } ngf && ngf > 0.0)
        return ngf;
    return 0.8 * zone.ConditionedGrossFloorAreaSquareMetres;
}

static void WriteCsv(string path, ValidationReport report)
{
    var sb = new StringBuilder();
    sb.AppendLine("case_id,preset,month,month_name,dHeiz_days,expected_QHWA_kWh,production_QHWA_kWh,emission_delta_kWh,emission_pass,expected_HEB_kWh,production_HEB_kWh,HEB_delta_kWh");
    foreach (var c in report.Cases)
    foreach (var m in c.Months)
        sb.AppendLine(string.Join(',', Csv(c.CaseId), Csv(c.Preset), m.Month.ToString(CultureInfo.InvariantCulture), Csv(m.MonthName), F(m.HeatingDays),
            F(m.ExpectedEmissionKWh), F(m.ActualEmissionKWh), F(m.EmissionDeltaKWh), m.EmissionPass ? "true" : "false",
            F(m.ExpectedHebKWh), F(m.ActualHebKWh), F(m.HebDeltaKWh)));
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteMarkdown(string path, ValidationReport report)
{
    var sb = new StringBuilder();
    sb.AppendLine("# H 5056 production emission validation — Phase 3.3");
    sb.AppendLine();
    sb.AppendLine(report.ClaimBoundary);
    sb.AppendLine();
    sb.AppendLine("## Gate");
    sb.AppendLine();
    sb.AppendLine($"- QH,WA cases: **{report.Summary.EmissionCasesPassed}/{report.Summary.CaseCount} PASS**");
    sb.AppendLine($"- monthly cells: **{report.Summary.EmissionMonthlyCellsPassed}/{report.Summary.CaseCount * 12} PASS**");
    sb.AppendLine($"- max monthly emission |Δ|: **{report.Summary.MaxEmissionMonthlyAbsDeltaKWh:R} kWh**");
    sb.AppendLine($"- typed Tables 22-24 mapping: **{report.Summary.MappingCasesPassed}/{report.Summary.CaseCount} PASS**");
    sb.AppendLine($"- BF transfer: **{report.Summary.AreaCasesPassed}/{report.Summary.CaseCount} PASS**");
    sb.AppendLine($"- B 8110-5 th,d transfer: **{report.Summary.HoursCasesPassed}/{report.Summary.CaseCount} PASS**");
    sb.AppendLine();
    sb.AppendLine("## Full HEB status after the emission repair");
    sb.AppendLine();
    sb.AppendLine($"All **{report.Summary.FullHebCasesExecuted}/{report.Summary.CaseCount}** reference cases execute. Full H 5056-2 acceptance remains **{report.Summary.FullHebCasesPassed}/{report.Summary.CaseCount}** because QH,WV, QH,WS and QH,WB are not yet reconstructed.");
    sb.AppendLine();
    sb.AppendLine("| Case | Tables 22-24 | BF m² | th,d h/d | annual QH,WA kWh | QH,WA cells | full HEB | max HEB |Δ| kWh |");
    sb.AppendLine("|---|---|---:|---:|---:|---:|---|---:|");
    foreach (var c in report.Cases)
        sb.AppendLine($"| {c.CaseId} | {c.ActualControlType} + {c.ActualEmitterType} + {c.ActualAccountingType} | {c.ActualReferenceAreaM2:0.###} | {c.ActualDailyHeatingHours:0.###} | {c.ActualAnnualEmissionKWh:0.######} | {c.EmissionCellsPassed}/12 | {c.FullHebStatus} | {c.MaxHebMonthlyAbsDeltaKWh:0.######} |");
    sb.AppendLine();
    sb.AppendLine("## Monthly QH,WA vectors");
    foreach (var c in report.Cases)
    {
        sb.AppendLine();
        sb.AppendLine($"### {c.CaseId}");
        sb.AppendLine();
        sb.AppendLine($"Source: {c.Source}");
        sb.AppendLine();
        sb.AppendLine("| Month | dHeiz | expected kWh | production kWh | Δ kWh | status |");
        sb.AppendLine("|---|---:|---:|---:|---:|---|");
        foreach (var m in c.Months)
            sb.AppendLine($"| {m.MonthName} | {m.HeatingDays:0.######} | {m.ExpectedEmissionKWh:0.######} | {m.ActualEmissionKWh:0.######} | {m.EmissionDeltaKWh:0.############} | {(m.EmissionPass ? "PASS" : "FAIL")} |");
    }
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static string FindRepositoryRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        if (File.Exists(Path.Combine(d.FullName, "IVANCALC.Eaw.sln"))) return d.FullName;
        d = d.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate IVANCALC.Eaw.sln.");
}

static string Csv(string value) => '"' + value.Replace("\"", "\"\"") + '"';
static string F(double value) => value.ToString("0.###############", CultureInfo.InvariantCulture);

sealed record ClosureCorpus(ClosureTolerance Tolerances, ClosureCase[] Cases);
sealed record ClosureTolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
sealed record ClosureCase(string Id, string FixtureId, string Preset, int Fall, double GrossFloorAreaM2, double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a, string UpstreamStatus, int? B8110HeatingCaseNumber, string ClimateBasis);
sealed record SourceRow(H5056RoomControlType Control, double Q1, H5056EmitterType Emitter, double Q2, H5056HeatingCostAccountingType Accounting, double Q3, string Source, double DailyHeatingHours);
sealed record MonthResult(int Month, string MonthName, double HeatingDays, double ExpectedEmissionKWh, double ActualEmissionKWh, double EmissionDeltaKWh, double ExpectedHebKWh, double ActualHebKWh, double HebDeltaKWh, bool EmissionPass);
sealed record CaseResult(
    string CaseId, string FixtureId, string Preset, string UsageProfileId, string Source,
    string ExpectedControlType, string ActualControlType, double Q1WattsPerSquareMetre,
    string ExpectedEmitterType, string ActualEmitterType, double Q2WattsPerSquareMetre,
    string ExpectedAccountingType, string ActualAccountingType, double Q3WattsPerSquareMetre,
    double ExpectedReferenceAreaM2, double ActualReferenceAreaM2, double ExpectedDailyHeatingHours, double ActualDailyHeatingHours,
    int EmissionCellsPassed, bool EmissionPass, bool MappingPass, bool AreaPass, bool HoursPass,
    double ActualAnnualEmissionKWh, double ExpectedAnnualEmissionKWh,
    double MaxHebMonthlyAbsDeltaKWh, double ActualHebAnnualSpecificKWhM2a, double ExpectedHebAnnualSpecificKWhM2a,
    double HebAnnualSpecificDeltaKWhM2a, string FullHebStatus, MonthResult[] Months);
sealed record Summary(
    int CaseCount, int EmissionCasesPassed, int EmissionMonthlyCellsPassed, double MaxEmissionMonthlyAbsDeltaKWh,
    int MappingCasesPassed, int AreaCasesPassed, int HoursCasesPassed,
    int FullHebCasesExecuted, int FullHebCasesPassed, double MaxHebMonthlyAbsDeltaKWh, double MaxHebAnnualSpecificAbsDeltaKWhM2a);
sealed record ValidationReport(string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary, CaseResult[] Cases, Summary Summary);
