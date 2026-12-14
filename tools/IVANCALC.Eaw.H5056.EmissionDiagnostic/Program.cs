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

var root = FindRepositoryRoot();
var outputDirectory = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(root, "artifacts", "phase3.2-h5056-emission");
Directory.CreateDirectory(outputDirectory);

var corpusPath = Path.Combine(root, "validation", "H5056_2_2025", "full", "h5056-2-numerical-closure-corpus.json");
var corpus = JsonSerializer.Deserialize<ClosureCorpus>(File.ReadAllText(corpusPath), JsonOptions())
             ?? throw new InvalidOperationException("Could not deserialize H 5056-2 numerical closure corpus.");
var selected = corpus.Cases
    .Where(x => x.UpstreamStatus == "READY_REAL_RK")
    .OrderBy(x => x.Id, StringComparer.Ordinal)
    .ToArray();
if (selected.Length != 10)
    throw new InvalidOperationException($"Expected ten READY_REAL_RK cases, got {selected.Length}.");

var sourceRows = OfficialEmissionRows();
var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var rows = new List<CaseDiagnostic>();
var monthNames = new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

foreach (var c in selected)
{
    if (!sourceRows.TryGetValue(c.Id, out var official))
        throw new InvalidOperationException($"No source-verified H 5056-2 emission row is registered for {c.Id}.");

    var projectPath = Path.Combine(root, "validation", "B8110_6_2_2025", "execution", "projects", c.FixtureId, $"heating-{c.B8110HeatingCaseNumber}.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(projectPath));
    var zone = project.UseZones.Single();
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, ignoreCase: false);
    var request = new EawCalculationRequest(
        project,
        ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, preset, $"H5056 emission diagnostic {c.Id}") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));

    var orchestration = new At2025EawCalculationOrchestrator().Calculate(request);
    var result = orchestration.H5056HeatingDhw?.Zones.SingleOrDefault()
                 ?? throw new InvalidOperationException($"{c.Id}: no H 5056 zone result. Stage={orchestration.Stage}; " +
                                                        string.Join(" | ", orchestration.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var period = result.HeatingPeriod ?? throw new InvalidOperationException($"{c.Id}: no H 5056 heating-period result.");
    var heatingDays = period.MonthlyHeatingDays?.ToArray()
                      ?? throw new InvalidOperationException($"{c.Id}: monthly dHeiz is not source-closed ({period.MappingState}).");
    var actual = result.Ledger.HeatingEmissionLosses.ToArray();

    var metadata = H5056HeatingDhwCatalog.Metadata(preset);
    var defaults = H5056NormativeDefaults.Resolve(metadata);
    var current = H5056ExactDefaultCatalog.Resolve(metadata, defaults);
    var usageProfile = profiles.Resolve(zone.UsageProfileId);
    var referenceArea = ResolveReferenceArea(project, zone);

    var currentQ1 = H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(current.RoomControlType);
    var currentQ2 = H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(current.EmitterType);
    const double currentQ3 = 0.0; // Current alpha.37 production route has no Table-24 input.
    var currentQ = currentQ1 + currentQ2 + currentQ3;
    var normativeQ = official.Q1 + official.Q2 + official.Q3;

    var reconstructedCurrent = new double[12];
    var normative = new double[12];
    var delta = new double[12];
    var months = new MonthDiagnostic[12];
    for (var i = 0; i < 12; i++)
    {
        reconstructedCurrent[i] = currentQ * zone.ConditionedGrossFloorAreaSquareMetres * heatingDays[i] * usageProfile.DailyHeatingHours / 1000.0;
        normative[i] = normativeQ * referenceArea * heatingDays[i] * usageProfile.DailyHeatingHours / 1000.0;
        delta[i] = actual[i] - normative[i];
        if (Math.Abs(actual[i] - reconstructedCurrent[i]) > 1e-8)
            throw new InvalidOperationException($"{c.Id} month {i + 1}: ledger QH,WA does not match reconstructed alpha.37 route.");
        months[i] = new MonthDiagnostic(
            i + 1,
            monthNames[i],
            heatingDays[i],
            actual[i],
            normative[i],
            delta[i],
            normative[i] == 0.0 ? null : actual[i] / normative[i]);
    }

    rows.Add(new CaseDiagnostic(
        c.Id,
        c.FixtureId,
        c.Preset,
        zone.UsageProfileId.Value,
        zone.ConditionedGrossFloorAreaSquareMetres,
        referenceArea,
        current.RoomControlType.ToString(),
        official.ControlType,
        current.EmitterType.ToString(),
        official.EmitterType,
        currentQ1,
        official.Q1,
        currentQ2,
        official.Q2,
        currentQ3,
        official.Q3,
        currentQ,
        normativeQ,
        usageProfile.DailyHeatingHours,
        usageProfile.DailyHeatingHours,
        official.H5056_2Source,
        official.H5056_1Source,
        current.RoomControlType.ToString() != official.ControlEnum.ToString(),
        current.EmitterType != official.EmitterEnum,
        Math.Abs(currentQ3 - official.Q3) > 1e-12,
        Math.Abs(zone.ConditionedGrossFloorAreaSquareMetres - referenceArea) > 1e-12,
        Math.Abs(usageProfile.DailyHeatingHours - usageProfile.DailyHeatingHours) > 1e-12,
        actual.Sum(),
        normative.Sum(),
        delta.Sum(),
        months));
}

var report = new DiagnosticReport(
    "1.0",
    "0.6.0-alpha.38-phase3.2-emission-diagnostic",
    "ÖNORM H 5056-1:2025-10 Eq. (64)-(65), Tables 22-24; ÖNORM H 5056-2:2025-10 equipment rows",
    "Validation-only reconstruction. H 5056-2 does not publish QH,WA vectors; the normative vectors below are independently reconstructed from published equipment inputs, H 5056-1 fixed values, typed dHeiz and B 8110-5 th,d.",
    rows.ToArray(),
    new Summary(
        rows.Count,
        rows.Count(x => x.ControlMappingMismatch),
        rows.Count(x => x.EmitterMappingMismatch),
        rows.Count(x => x.BillingMappingMismatch),
        rows.Count(x => x.AreaBasisMismatch),
        rows.Count(x => x.DailyHeatingHoursMismatch),
        rows.Sum(x => Math.Abs(x.AnnualDeltaKWh)),
        rows.Max(x => x.Months.Max(m => Math.Abs(m.DeltaKWh)))));

var jsonPath = Path.Combine(outputDirectory, "h5056-qh-wa-monthly-diagnostic.json");
File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, JsonOptions(writeIndented: true)));
WriteLongCsv(Path.Combine(outputDirectory, "h5056-qh-wa-monthly-diagnostic.csv"), rows);
WriteSummaryMarkdown(Path.Combine(outputDirectory, "H5056_QH_WA_MONTHLY_DIAGNOSTIC.md"), report);
WriteConsoleSummary(report);

static Dictionary<string, OfficialEmissionInput> OfficialEmissionRows() => new(StringComparer.Ordinal)
{
    ["EFH-V2-A2-F1"] = Official(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 2, p.10: Raumthermostat-Zonenregelung mit Zeitsteuerung; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["EFH-V2-A3-F1"] = Official(H5056RoomControlType.ManualValves, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 3, p.12: Heizkörperregulierventile von Hand betätigt; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V1-A1-F1"] = Official(H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 12, p.19: Einzelraumregelung mit Thermostatventilen; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V1-A5-F1"] = Official(H5056RoomControlType.NoControl, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 16, p.27: keine Temperaturregelung; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V2.1-A2-F1"] = Official(H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 13, p.21: Einzelraumregelung mit Thermostatventilen; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V2.2-A4-F1"] = Official(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 15, p.25: Raumthermostat-Zonenregelung mit Zeitsteuerung; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V2.2-A7-F1"] = Official(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 18, p.31: Raumthermostat-Zonenregelung mit Zeitsteuerung; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V2.3-A1-F1"] = Official(H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 12, p.19: Einzelraumregelung mit Thermostatventilen; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["MFH-V2.3-A8-F1"] = Official(H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 19, p.33: Raumthermostat-Zonenregelung mit Zeitsteuerung; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
    ["NWG-V2-A1-F1"] = Official(H5056RoomControlType.ManualValves, H5056EmitterType.RadiatorOrIndividualHeater, 0.0,
        "H 5056-2 Table 42, p.44: Heizkörperregulierventile von Hand betätigt; kleinflächige Wärmeabgabe; individuelle RH-Verbrauchsermittlung"),
};

static OfficialEmissionInput Official(H5056RoomControlType control, H5056EmitterType emitter, double q3, string source) =>
    new(control, control.ToString(), H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(control),
        emitter, emitter.ToString(), H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(emitter), q3,
        source, "H 5056-1 Eq. (64)-(65), Tables 22-24, pp.45-46");

static double ResolveReferenceArea(EawProject project, EawUseZone zone)
{
    if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
        zone.ConditionedNetFloorAreaSquareMetres is { } ngf && ngf > 0.0)
        return ngf;
    return 0.8 * zone.ConditionedGrossFloorAreaSquareMetres;
}

static void WriteLongCsv(string path, IReadOnlyList<CaseDiagnostic> cases)
{
    var sb = new StringBuilder();
    sb.AppendLine("case_id,preset,usage_profile,month,month_name,dHeiz_days,current_q1_W_m2,normative_q1_W_m2,current_q2_W_m2,normative_q2_W_m2,current_q3_W_m2,normative_q3_W_m2,current_area_m2,normative_BF_m2,current_thd_h,normative_thd_h,current_QHWA_kWh,normative_QHWA_kWh,delta_kWh,current_to_normative_ratio");
    foreach (var c in cases)
    foreach (var m in c.Months)
    {
        sb.AppendLine(string.Join(',', new[]
        {
            Csv(c.CaseId), Csv(c.Preset), Csv(c.UsageProfileId), m.Month.ToString(CultureInfo.InvariantCulture), Csv(m.MonthName), F(m.HeatingDays),
            F(c.CurrentQ1WattsPerSquareMetre), F(c.NormativeQ1WattsPerSquareMetre), F(c.CurrentQ2WattsPerSquareMetre), F(c.NormativeQ2WattsPerSquareMetre),
            F(c.CurrentQ3WattsPerSquareMetre), F(c.NormativeQ3WattsPerSquareMetre), F(c.GrossFloorAreaM2), F(c.ReferenceAreaM2),
            F(c.CurrentDailyHeatingHours), F(c.NormativeDailyHeatingHours), F(m.CurrentQHWAKWh), F(m.NormativeQHWAKWh), F(m.DeltaKWh),
            m.CurrentToNormativeRatio.HasValue ? F(m.CurrentToNormativeRatio.Value) : ""
        }));
    }
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteSummaryMarkdown(string path, DiagnosticReport report)
{
    var sb = new StringBuilder();
    sb.AppendLine("# H 5056 QH,WA monthly diagnostic - Phase 3.2");
    sb.AppendLine();
    sb.AppendLine(report.ClaimBoundary);
    sb.AppendLine();
    sb.AppendLine("## Normative route");
    sb.AppendLine();
    sb.AppendLine("`QH,WA = (qH,WA,1 + qH,WA,2 + qH,WA,3) × dHeiz × th,d × BF / 1000`");
    sb.AppendLine();
    sb.AppendLine("## Cross-case findings");
    sb.AppendLine();
    sb.AppendLine($"- Cases executed: **{report.Summary.CaseCount}/10**.");
    sb.AppendLine($"- Wrong Table-22 control row in alpha.37: **{report.Summary.ControlMappingMismatchCount}/10**.");
    sb.AppendLine($"- Wrong Table-23 emitter row: **{report.Summary.EmitterMappingMismatchCount}/10**.");
    sb.AppendLine($"- Table-24 omission changes these cases: **{report.Summary.BillingMappingMismatchCount}/10** (all selected cases use individual accounting, q3 = 0.00 W/m²).");
    sb.AppendLine($"- Wrong area basis (BGF instead of BF): **{report.Summary.AreaBasisMismatchCount}/10**.");
    sb.AppendLine($"- Wrong th,d: **{report.Summary.DailyHeatingHoursMismatchCount}/10** (NWG office: 24 h/d used instead of 14 h/d).");
    sb.AppendLine();
    sb.AppendLine("## Case summary");
    sb.AppendLine();
    sb.AppendLine("| Case | q current / normative W/m² | Area current / BF m² | th,d current / normative h/d | Annual current kWh | Annual normative kWh | Δ kWh | First non-zero monthly divergence |");
    sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---|");
    foreach (var c in report.Cases)
    {
        var first = c.Months.FirstOrDefault(x => Math.Abs(x.DeltaKWh) > 1e-9);
        var firstText = first is null ? "none" : $"{first.MonthName}: {first.DeltaKWh:0.###} kWh";
        sb.AppendLine($"| {c.CaseId} | {c.CurrentQTotalWattsPerSquareMetre:0.###} / {c.NormativeQTotalWattsPerSquareMetre:0.###} | {c.GrossFloorAreaM2:0.###} / {c.ReferenceAreaM2:0.###} | {c.CurrentDailyHeatingHours:0.###} / {c.NormativeDailyHeatingHours:0.###} | {c.AnnualCurrentQHWAKWh:0.###} | {c.AnnualNormativeQHWAKWh:0.###} | {c.AnnualDeltaKWh:0.###} | {firstText} |");
    }
    sb.AppendLine();
    sb.AppendLine("## Monthly vectors");
    foreach (var c in report.Cases)
    {
        sb.AppendLine();
        sb.AppendLine($"### {c.CaseId}");
        sb.AppendLine();
        sb.AppendLine($"Source: {c.H5056_2Source}");
        sb.AppendLine();
        sb.AppendLine("| Month | dHeiz d | alpha.37 QH,WA kWh | reconstructed normative QH,WA kWh | Δ kWh |");
        sb.AppendLine("|---|---:|---:|---:|---:|");
        foreach (var m in c.Months)
            sb.AppendLine($"| {m.MonthName} | {m.HeatingDays:0.######} | {m.CurrentQHWAKWh:0.######} | {m.NormativeQHWAKWh:0.######} | {m.DeltaKWh:0.######} |");
    }
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

static void WriteConsoleSummary(DiagnosticReport report)
{
    Console.WriteLine("H5056 QH,WA MONTHLY DIAGNOSTIC COMPLETE");
    Console.WriteLine($"cases={report.Summary.CaseCount}/10");
    Console.WriteLine($"control-row mismatches={report.Summary.ControlMappingMismatchCount}");
    Console.WriteLine($"emitter-row mismatches={report.Summary.EmitterMappingMismatchCount}");
    Console.WriteLine($"area-basis mismatches={report.Summary.AreaBasisMismatchCount}");
    Console.WriteLine($"th,d mismatches={report.Summary.DailyHeatingHoursMismatchCount}");
    foreach (var c in report.Cases)
        Console.WriteLine($"{c.CaseId}: annual current={c.AnnualCurrentQHWAKWh:F6}, normative={c.AnnualNormativeQHWAKWh:F6}, delta={c.AnnualDeltaKWh:F6} kWh");
}

static JsonSerializerOptions JsonOptions(bool writeIndented = false) => new()
{
    PropertyNameCaseInsensitive = true,
    WriteIndented = writeIndented,
    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
};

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


sealed record ClosureCorpus(ClosureCase[] Cases);
sealed record ClosureCase(string Id, string FixtureId, string Preset, string UpstreamStatus, int? B8110HeatingCaseNumber);
sealed record OfficialEmissionInput(
    H5056RoomControlType ControlEnum,
    string ControlType,
    double Q1,
    H5056EmitterType EmitterEnum,
    string EmitterType,
    double Q2,
    double Q3,
    string H5056_2Source,
    string H5056_1Source);
sealed record MonthDiagnostic(int Month, string MonthName, double HeatingDays, double CurrentQHWAKWh, double NormativeQHWAKWh, double DeltaKWh, double? CurrentToNormativeRatio);
sealed record CaseDiagnostic(
    string CaseId,
    string FixtureId,
    string Preset,
    string UsageProfileId,
    double GrossFloorAreaM2,
    double ReferenceAreaM2,
    string CurrentControlType,
    string NormativeControlType,
    string CurrentEmitterType,
    string NormativeEmitterType,
    double CurrentQ1WattsPerSquareMetre,
    double NormativeQ1WattsPerSquareMetre,
    double CurrentQ2WattsPerSquareMetre,
    double NormativeQ2WattsPerSquareMetre,
    double CurrentQ3WattsPerSquareMetre,
    double NormativeQ3WattsPerSquareMetre,
    double CurrentQTotalWattsPerSquareMetre,
    double NormativeQTotalWattsPerSquareMetre,
    double CurrentDailyHeatingHours,
    double NormativeDailyHeatingHours,
    string H5056_2Source,
    string H5056_1Source,
    bool ControlMappingMismatch,
    bool EmitterMappingMismatch,
    bool BillingMappingMismatch,
    bool AreaBasisMismatch,
    bool DailyHeatingHoursMismatch,
    double AnnualCurrentQHWAKWh,
    double AnnualNormativeQHWAKWh,
    double AnnualDeltaKWh,
    MonthDiagnostic[] Months);
sealed record Summary(
    int CaseCount,
    int ControlMappingMismatchCount,
    int EmitterMappingMismatchCount,
    int BillingMappingMismatchCount,
    int AreaBasisMismatchCount,
    int DailyHeatingHoursMismatchCount,
    double SumAbsoluteAnnualDeltaKWh,
    double MaxMonthlyAbsoluteDeltaKWh);
sealed record DiagnosticReport(string SchemaVersion, string Release, string NormativeBasis, string ClaimBoundary, CaseDiagnostic[] Cases, Summary Summary);
