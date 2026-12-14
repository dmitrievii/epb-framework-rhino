using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Parameters;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Epb.Core.Building;
#if !GRASSHOPPER_STUBS
using System.Drawing.Drawing2D;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel.Attributes;
#endif

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed record EawChartSeriesData(string Name, string Unit, IReadOnlyList<double> Values, double? TotalOverride = null)
{
    public double AnnualOrTotal => TotalOverride ?? Values.Sum();
}

internal sealed record EawGainsUtilizationVisualData(
    IReadOnlyList<double> SolarGross,
    IReadOnlyList<double> InternalGross,
    IReadOnlyList<double> SolarUtilized,
    IReadOnlyList<double> InternalUtilized,
    IReadOnlyList<double> UtilizationFactor);

/// <summary>Visual ownership for a system-chain chart. Need-side segments form the thermal requirement stack; final-energy segments form the end-energy stack.</summary>
internal sealed record EawSystemFlowVisualData(
    string Service,
    IReadOnlyList<EawChartSeriesData> NeedSideSegments,
    IReadOnlyList<EawChartSeriesData> FinalEnergySegments,
    IReadOnlyList<double> NeedSideTotal,
    IReadOnlyList<double> FinalEnergyTotal,
    IReadOnlyList<double> ReconciledLedgerTotal,
    IReadOnlyList<double> ReconciliationResidual,
    IReadOnlyList<double?> ConversionRatio,
    IReadOnlyList<string?> ConversionLabel);

internal sealed record EawChartSnapshot(
    string ChartType,
    string Title,
    IReadOnlyList<string> Categories,
    IReadOnlyList<EawChartSeriesData> Series,
    bool IsRose,
    bool IsStacked,
    string Unit,
    string Note,
    bool IsEnvironmentalDashboard = false,
    bool IsSummaryDashboard = false,
    bool IsPvFlowDiagram = false,
    bool IsGainsUtilizationDiagram = false,
    EawGainsUtilizationVisualData? GainsUtilizationVisual = null,
    bool IsSystemFlowDiagram = false,
    EawSystemFlowVisualData? SystemFlowVisual = null)
{
    public static EawChartSnapshot Empty { get; } = new("", "Energy Charts", Array.Empty<string>(), Array.Empty<EawChartSeriesData>(), false, false, "", "");
}

/// <summary>
/// Policy evidence is extracted exclusively from the executed hourly materializer's
/// zone-specific diagnostic receipts, never from a Zone Manager setting or chart shape.
/// A result without receipts is unverified, not implicitly ideal or actual.
/// </summary>
internal sealed record EawChartThermalPolicy(string Mode, IReadOnlyList<string> Details)
{
    public bool IsActual => Mode == "ACTUAL_CAPACITY";
    public bool IsIdeal => Mode == "IDEAL_LOAD";
    public string Description => Mode switch
    {
        "ACTUAL_CAPACITY" => "Actual zone-side heating/cooling delivered within capacity limits",
        "IDEAL_LOAD" => "Ideal-load heating/cooling reference needed to meet temperature criteria",
        "MONTHLY_NEEDS" => "Monthly useful thermal needs from the selected monthly method",
        _ => "Unverified hourly HVAC policy; no actual-operation claim is supported",
    };

    // The materializer writes exactly one capacity receipt per zone. Missing or
    // contradictory receipts must never be interpreted as qualified actual HVAC.
    private static readonly Regex ActualReceipt = new(
        @"^HOURLY_INSTALLED_CAPACITY_LIMIT:(?<zone>[^:]+):PH=(?<ph>[-+0-9.eE]+)\s*W;PC=(?<pc>[-+0-9.eE]+)\s*W\.?$",
        RegexOptions.CultureInvariant);
    private const string ActualPrefix = "HOURLY_INSTALLED_CAPACITY_LIMIT:";
    private const string IdealPrefix = "HOURLY_IDEAL_LOAD_NEEDS_MODE:";

    public static EawChartThermalPolicy Resolve(EpbThermalBalanceResult result, IReadOnlyList<EpbThermalBalanceZoneResult> zones)
    {
        if (result.Method != EpbThermalBalanceMethod.Hourly)
            return new("MONTHLY_NEEDS", new[] { "Monthly thermal-balance output; no hourly HVAC policy asserted." });
        var requested = zones.Select(z => z.ZoneId).ToHashSet(StringComparer.Ordinal);
        var receipts = new Dictionary<string, (string Kind, string Evidence)>(StringComparer.Ordinal);
        foreach (var diagnostic in result.Diagnostics)
        {
            var actual = diagnostic.StartsWith(ActualPrefix, StringComparison.Ordinal);
            var ideal = diagnostic.StartsWith(IdealPrefix, StringComparison.Ordinal);
            if (!actual && !ideal) continue;
            string zoneId;
            string detail;
            if (actual)
            {
                var match = ActualReceipt.Match(diagnostic);
                if (!match.Success)
                    throw new InvalidOperationException("EAW-R7G-CHART-POLICY-MALFORMED: invalid installed-capacity receipt: " + diagnostic);
                zoneId = match.Groups["zone"].Value;
                if (!double.TryParse(match.Groups["ph"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var heating) ||
                    !double.TryParse(match.Groups["pc"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var cooling) ||
                    !double.IsFinite(heating) || !double.IsFinite(cooling) || heating < 0 || cooling < 0)
                    throw new InvalidOperationException("EAW-R7G-CHART-POLICY-MALFORMED: non-finite or negative capacity: " + diagnostic);
                detail = $"{zoneId}: heating capacity={heating.ToString("R",CultureInfo.InvariantCulture)} W; cooling capacity={cooling.ToString("R",CultureInfo.InvariantCulture)} W";
            }
            else
            {
                var rest = diagnostic[IdealPrefix.Length..];
                var separator = rest.IndexOf(':');
                if (separator <= 0)
                    throw new InvalidOperationException("EAW-R7G-CHART-POLICY-MALFORMED: invalid ideal-load receipt: " + diagnostic);
                zoneId = rest[..separator];
                detail = zoneId + ": ideal thermal-need calculation (capacity not binding)";
            }
            if (!requested.Contains(zoneId)) continue;
            if (!receipts.TryAdd(zoneId, (actual ? "ACTUAL_CAPACITY" : "IDEAL_LOAD", detail)))
                throw new InvalidOperationException("EAW-R7G-CHART-POLICY-CONFLICT: duplicate or contradictory HVAC policy receipt for zone " + zoneId);
        }
        if (receipts.Count == 0)
            return new("UNVERIFIED", new[] { "The connected thermal result contains no per-zone HVAC capacity-mode evidence." });
        if (receipts.Count != requested.Count)
            throw new InvalidOperationException("EAW-R7G-CHART-POLICY-INCOMPLETE: HVAC policy receipts do not cover every chart zone. Missing: " +
                string.Join(", ", requested.Where(id => !receipts.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal)));
        var modes = receipts.Values.Select(v => v.Kind).Distinct(StringComparer.Ordinal).ToArray();
        if (modes.Length != 1)
            throw new InvalidOperationException("EAW-R7G-CHART-POLICY-CONFLICT: mixed ideal and actual modes in the same chart selection. Select a single zone or recalculate consistently.");
        return new(modes[0], receipts.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value.Evidence).ToArray());
    }
}

/// <summary>Canvas-native result visualization; all plotted values come from the materialized EAW result, never from a second calculation path.</summary>
public sealed class EnergyChartsComponent : GH_Component
{
    private EawChartSnapshot _snapshot = EawChartSnapshot.Empty;
    private bool _showChart = true;
    private string _lastDiagramAvailabilityKey = string.Empty;

    public EnergyChartsComponent() : base(
        "Energy Charts", "Charts",
        "Generates monthly and annual thermal/final-energy balances, transparent heating/DHW/cooling system-flow charts, utilization-aware heat balances, envelope/carrier breakdowns and an orientation rose from the exact EAW calculation result.",
        "EAW", UiNormalization.ResultsPanel) { }

    public override Guid ComponentGuid => new("822247D2-0929-4653-A6A8-72C7C87AF8F7");
    public override GH_Exposure Exposure => GH_Exposure.primary;

#if !GRASSHOPPER_STUBS
    public override void CreateAttributes() => m_attributes = new EnergyChartAttributes(this, () => _snapshot, () => _showChart);
#endif

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Result", "Result", "Complete Calculation Result or EpbThermalBalanceResult.", GH_ParamAccess.item);
        p.AddTextParameter("Diagram Type", "Diagram", "Thermal Need, Energy Balance, Heating System Flow, DHW System Flow, Cooling System Flow, Thermal Temperatures, Thermal Loads, Thermal Humidity, Thermal Moisture Loads, Thermal Solar Gains, Electricity Balance, PV Flows, Gains Utilization, Environmental Indicators, Summary Indicators, Heating Balance, Cooling Balance, Orientation Rose, Zone Comparison, Envelope Loss Breakdown, Energy Carrier Mix or Energy Carrier by Service.", GH_ParamAccess.item);
        p.AddTextParameter("Aggregation", "Aggregation", "Temporal aggregation: Hourly, Monthly or Annual. Hourly is available only for thermal diagrams with hourly vectors; H505x system/final-energy diagrams remain monthly/annual.", GH_ParamAccess.item);
        p.AddTextParameter("Scenario", "Scenario", "H 5050 scenario; default Real_SK.", GH_ParamAccess.item);
        p.AddTextParameter("Zone", "Zone", "All, stable ZoneId, zone name or zero-based zone index.", GH_ParamAccess.item);
        p.AddBooleanParameter("Normalize", "Normalize", "Normalize energy charts to floor-area-specific values. Orientation Rose becomes percent of total vertical facade area.", GH_ParamAccess.item);
        p.AddBooleanParameter("Show Chart", "Show", "Display the chart beside the component on the Grasshopper canvas.", GH_ParamAccess.item);
        for (var i = 1; i < 7; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddTextParameter("Categories", "Categories", "Month, direction, zone or carrier labels.", GH_ParamAccess.list);
        p.AddTextParameter("Series Names", "Series", "Series names in display order.", GH_ParamAccess.list);
        p.AddGenericParameter("Series Data", "Data", "Machine-readable EawChartSeriesData rows.", GH_ParamAccess.list);
        p.AddNumberParameter("Totals", "Totals", "Annual/total value for each series.", GH_ParamAccess.list);
        p.AddTextParameter("Report", "Report", "Chart source and selection report.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Diagram Type", DiagramSpecs(new[] { "Thermal Need" }, "Thermal Need"));
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Aggregation", new[]
        {
            Item("Hourly", "Hourly", false), Item("Monthly", "Monthly", true), Item("Annual", "Annual", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 3, "Scenario", new[]
        {
            Item("Real · Site", "Real_SK", true), Item("Real · Reference", "Real_RK", false),
            Item("Reference · Site", "Reference_SK", false), Item("Reference · Reference", "Reference_RK", false),
            Item("Allowable · Site", "Allowable_SK", false), Item("Allowable · Reference", "Allowable_RK", false),
        });
        EawCanvasControlFactory.EnsureTextPanel(document, this, 4, "Zone", "All", new PointF((Attributes?.Pivot.X ?? 0)-210, (Attributes?.Pivot.Y ?? 0)+104));
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 5, "Normalize", false);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 6, "Show Chart", true);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var raw = Unwrap(EawDataAccess.Object(da, 0));
        var diagram = EawDataAccess.Text(da, 1, "Thermal Need");
        var sixState = raw is EawResult { Data.SixStateProduction: not null };
        var availableDiagrams = AvailableDiagramTypes(raw);
        var diagramKey = string.Join("|", availableDiagrams);
        if (!string.Equals(_lastDiagramAvailabilityKey, diagramKey, StringComparison.Ordinal))
        {
            _lastDiagramAvailabilityKey = diagramKey;
            var selected = availableDiagrams.Contains(diagram, StringComparer.OrdinalIgnoreCase) ? diagram : availableDiagrams.FirstOrDefault() ?? "Thermal Need";
            EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(), this, 1, "Diagram Type", DiagramSpecs(availableDiagrams, selected));
        }
        if (availableDiagrams.Count > 0 && !availableDiagrams.Contains(diagram, StringComparer.OrdinalIgnoreCase))
        {
            var requested = diagram;
            if (sixState)
            {
                _snapshot = EawChartSnapshot.Empty;
                da.SetDataList(0, Array.Empty<string>());
                da.SetDataList(1, Array.Empty<string>());
                da.SetDataList(2, Array.Empty<object>());
                da.SetDataList(3, Array.Empty<double>());
                da.SetData(4, $"EAW-CHART-UNAVAILABLE: '{requested}' has no source dataset in this monthly result. No substitute diagram or zero data was generated.");
                AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, $"'{requested}' is not available in the connected monthly result.");
#if !GRASSHOPPER_STUBS
                ExpirePreview(true);
#endif
                return;
            }
            diagram = availableDiagrams.Contains("Thermal Need", StringComparer.OrdinalIgnoreCase) ? "Thermal Need" : availableDiagrams[0];
            AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, $"Diagram '{requested}' requires hourly result vectors that are not present. Switched to monthly-safe '{diagram}'.");
        }
        var aggregation = EawDataAccess.Text(da, 2, "Monthly");
        var scenarioId = EawDataAccess.Text(da, 3, "Real_SK");
        var zoneSelector = EawDataAccess.Text(da, 4, "All");
        var normalize = EawDataAccess.Boolean(da, 5, false);
        _showChart = EawDataAccess.Boolean(da, 6, true);
        var annual = string.Equals(aggregation, "Annual", StringComparison.OrdinalIgnoreCase);
        var hourlyAggregation = string.Equals(aggregation, "Hourly", StringComparison.OrdinalIgnoreCase);

        try
        {
            string reportContext;
            if (raw is EpbThermalBalanceResult thermal)
            {
                thermal.Validate();
                var thermalDiagram = diagram is "Energy Balance" ? "Thermal Need" : diagram;
                _snapshot = BuildThermalDiagram(thermal, thermalDiagram, zoneSelector, normalize, aggregation);
                var policy = EawChartThermalPolicy.Resolve(thermal, SelectThermalZones(thermal, zoneSelector));
                reportContext = $"Source: EpbThermalBalanceResult (direct)\nZone: {zoneSelector}\nInitialization: excluded from reporting aggregation\nMethod: {thermal.Method} / {thermal.MethodOwner}\nHVAC calculation policy: {policy.Mode}\n{string.Join("\n", policy.Details)}\nCalculation fingerprint: unavailable (direct thermal result, not a Calculate wrapper)\nSource-model fingerprint: unavailable\nFreshness: cannot compare against current Zone Manager state; connect the current Calculate Result output.";
            }
            else if (raw is EawResult result && result.Data is not null)
            {
                if (IsThermalDiagram(diagram))
                {
                    var thermalBalance = result.Data.ThermalBalance ?? throw new InvalidOperationException($"Diagram '{diagram}' requires ThermalBalance in the result.");
                    _snapshot = BuildThermalDiagram(thermalBalance, diagram, zoneSelector, normalize, aggregation);
                    var policy = EawChartThermalPolicy.Resolve(thermalBalance, SelectThermalZones(thermalBalance, zoneSelector));
                    reportContext = $"Source: Complete Calculation Result / ThermalBalance\nMethod: {thermalBalance.Method} / {thermalBalance.MethodOwner}\nScenario: ignored for thermal diagram\nZone: {zoneSelector}\nHVAC calculation policy: {policy.Mode}\n{string.Join("\n", policy.Details)}\nCalculation fingerprint: {result.Data.CalculationFingerprint}\nSource-model fingerprint: {result.Data.SourceModelFingerprint ?? result.Data.ModelFingerprint}\nCompleted at UTC: {result.Data.CompletedAtUtc.ToString("O", CultureInfo.InvariantCulture)}\nCalculation status: {result.Data.Status}; complete={result.Data.IsComplete}; cache-hit={result.Data.WasCacheHit}\nFreshness: compare the calculation and source-model fingerprints with the current Calculate output; the chart does not read live Zone Manager settings.";
                }
                else
                {
                    if (hourlyAggregation)
                        throw new InvalidOperationException($"Hourly aggregation is available only for thermal diagrams. '{diagram}' is owned by monthly/annual AT system or final-energy results; no synthetic hourly H505x series is generated.");
                    var mapped = result.Data.Scenarios.FirstOrDefault(x => string.Equals(x.ScenarioId, scenarioId, StringComparison.OrdinalIgnoreCase));
                    // The annual summary is an output projection of the same state as H5050 Results and CSV.
                    // Do not infer missing data from legacy scenario metrics.
                    var kind = mapped?.CoreScenario;
                    if(kind is null && Enum.TryParse<IVANCALC.Eaw.Grasshopper.Enums.CalculationScenario>(scenarioId,true,out var selected) && Enum.IsDefined(selected))
                        kind=H5050ProductionReporting.Core(selected);
                    var state=kind is {} k?result.Data.SixStateProduction?.States.SingleOrDefault(x=>x.Scenario==k):null;
                    var scenario = kind is {} sk
                        ? H5050ProductionReporting.Select(result.Data,sk) : mapped;
                    if(scenario is null)throw new InvalidOperationException($"Scenario '{scenarioId}' is not present in the result. "+string.Join("; ",state?.Holds??Array.Empty<string>()));
                    _snapshot = diagram switch
                    {
                        "Heating Balance" => BuildHeatBalance(result.Data, true, zoneSelector, normalize, annual),
                        "Cooling Balance" => BuildHeatBalance(result.Data, false, zoneSelector, normalize, annual),
                        "Heating System Flow" => BuildSystemFlow(scenario, "HEATING", normalize, annual, sixState),
                        "DHW System Flow" => BuildSystemFlow(scenario, "DHW", normalize, annual, sixState),
                        "Cooling System Flow" => BuildSystemFlow(scenario, "COOLING", normalize, annual, sixState),
                        "Electricity Balance" => BuildElectricityBalance(scenario, normalize, annual),
                        "PV Flows" => sixState && !HasPhysicalPvFlows(scenario) ? BuildReportedPv(scenario, normalize, annual) : BuildPvFlows(scenario, normalize, annual),
                        "Gains Utilization" => BuildGainsUtilization(result.Data, zoneSelector, normalize, annual),
                        "Environmental Indicators" => sixState && !HasPhysicalPvFlows(scenario) ? BuildReportedEnvironment(scenario, normalize, annual) : BuildEnvironmentalIndicators(scenario, normalize, annual),
                        "Summary Indicators" => BuildSummaryIndicators(scenario,state?.SourceClosed??scenario.IsComplete),
                        "Energy Balance" => annual ? Annualize(BuildMonthlyEnergy(scenario, normalize), "Annual final-energy balance") : BuildMonthlyEnergy(scenario, normalize),
                        "Orientation Rose" => BuildOrientationRose(result.Data, normalize),
                        "Zone Comparison" => BuildZoneComparison(result.Data, normalize),
                        "Envelope Loss Breakdown" => BuildEnvelopeLoss(result.Data, zoneSelector, normalize),
                        "Energy Carrier Mix" => BuildCarrierMix(scenario, normalize),
                        "Energy Carrier by Service" => BuildCarrierByService(scenario, normalize),
                        _ => BuildMonthlyEnergy(scenario, normalize),
                    };
                    var physicalDiagram = diagram is "Heating Balance" or "Cooling Balance" or "Gains Utilization" or "Orientation Rose" or "Zone Comparison" or "Envelope Loss Breakdown";
                    var scope = physicalDiagram ? "Stored building physical analysis; independent of scenario selector (not a Ref/Zul balance)." : scenarioId;
                    reportContext = $"Source: Complete Calculation Result\nScenario: {scope}\nZone: {zoneSelector}\nCalculation fingerprint: {result.Data.CalculationFingerprint}\nSource-model fingerprint: {result.Data.SourceModelFingerprint??result.Data.ModelFingerprint}\nMethodology admission: {state?.MethodologyAdmission??"Legacy result"}\nStatutory source closure: {state?.SourceClosed??scenario.IsComplete}\n{string.Join("; ",state?.Holds??Array.Empty<string>())}";
                }
            }
            else throw new InvalidOperationException("Result must be a Complete Calculation Result or EpbThermalBalanceResult.");

            da.SetDataList(0, _snapshot.Categories);
            da.SetDataList(1, _snapshot.Series.Select(x => x.Name));
            da.SetDataList(2, _snapshot.Series.Cast<object>());
            da.SetDataList(3, _snapshot.Series.Select(x => x.AnnualOrTotal));
            da.SetData(4, $"{_snapshot.Title}\nDiagram: {diagram}\nAggregation: {aggregation}\n{reportContext}\nSeries: {_snapshot.Series.Count}\n{_snapshot.Note}");
#if !GRASSHOPPER_STUBS
            Message = _snapshot.ChartType;
            ExpirePreview(true);
#endif
        }
        catch (Exception ex)
        {
            // A policy conflict or stale input must not leave old curves or Totals
            // available on downstream Grasshopper wires after this solution fails.
            _snapshot = EawChartSnapshot.Empty;
            da.SetDataList(0, Array.Empty<string>());
            da.SetDataList(1, Array.Empty<string>());
            da.SetDataList(2, Array.Empty<object>());
            da.SetDataList(3, Array.Empty<double>());
            da.SetData(4, "EAW-R7G-CHART-ERROR: " + ex.Message);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
        }
    }

    public static IReadOnlyList<string> AvailableDiagramTypes(object? raw)
    {
        raw = Unwrap(raw);
        EpbThermalBalanceResult? thermal = raw switch
        {
            EpbThermalBalanceResult t => t,
            EawResult r => r.Data?.ThermalBalance,
            _ => null,
        };
        var scopedMonthly = raw is EawResult { Data.SixStateProduction: not null };
        var rows = new List<string>();
        if (!scopedMonthly || thermal is not null) rows.Add("Thermal Need");
        if (thermal is not null)
        {
            var hourly = thermal.Zones.Count > 0 && thermal.Zones.All(z => z.Hourly is not null);
            if (hourly)
            {
                rows.Add("Thermal Temperatures");
                rows.Add("Thermal Loads");
                rows.Add("Thermal Solar Gains");
                if (thermal.Zones.All(z => z.Hourly?.RelativeHumidityPercent is not null)) rows.Add("Thermal Humidity");
                if (thermal.Zones.All(z => z.Hourly?.HumidificationLoadWatts is not null && z.Hourly?.DehumidificationLoadWatts is not null)) rows.Add("Thermal Moisture Loads");
            }
        }
        if (raw is EawResult { Data: not null } wrapped)
        {
            var data=wrapped.Data!;
            // System/final-energy diagrams require actual H5050 scenarios. Generic SIA/EPW thermal
            // results intentionally contain ThermalBalance only and must not advertise Real_SK etc.
            if(data.Scenarios.Count>0)
            {
                rows.AddRange(new[]
                {
                    "Energy Balance", "Electricity Balance", "PV Flows", "Gains Utilization", "Environmental Indicators",
                    "Summary Indicators", "Heating Balance", "Cooling Balance", "Heating System Flow", "DHW System Flow", "Cooling System Flow", "Orientation Rose", "Zone Comparison",
                    "Envelope Loss Breakdown", "Energy Carrier Mix", "Energy Carrier by Service",
                });
                if (scopedMonthly && data.PhysicalAnalysis is null)
                    rows.RemoveAll(x=>x is "Gains Utilization" or "Heating Balance" or "Cooling Balance" or "Orientation Rose" or "Zone Comparison" or "Envelope Loss Breakdown");
            }
        }
        return rows.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static EawValueListItemSpec[] DiagramSpecs(IEnumerable<string> available, string selected)
    {
        var labels = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Thermal Need"]="Thermal need", ["Energy Balance"]="Energy balance", ["Thermal Temperatures"]="Thermal temperatures",
            ["Thermal Loads"]="Thermal loads", ["Thermal Humidity"]="Relative humidity", ["Thermal Moisture Loads"]="Moisture loads",
            ["Thermal Solar Gains"]="Solar gains", ["Electricity Balance"]="Electricity balance", ["PV Flows"]="PV flows",
            ["Gains Utilization"]="Gains utilization", ["Environmental Indicators"]="Environmental indicators", ["Summary Indicators"]="Summary indicators",
            ["Heating Balance"]="Heating heat balance", ["Cooling Balance"]="Cooling heat balance",
            ["Heating System Flow"]="Heating system flow", ["DHW System Flow"]="DHW system flow", ["Cooling System Flow"]="Cooling system flow", ["Orientation Rose"]="Construction orientation rose",
            ["Zone Comparison"]="Zone comparison", ["Envelope Loss Breakdown"]="Envelope loss breakdown", ["Energy Carrier Mix"]="Energy carrier mix",
            ["Energy Carrier by Service"]="Energy carrier by service",
        };
        return available.Select(x => Item(labels.TryGetValue(x,out var label)?label:x, x, string.Equals(x,selected,StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    private static bool IsThermalDiagram(string diagram) => diagram is
        "Thermal Need" or "Thermal Temperatures" or "Thermal Loads" or "Thermal Humidity" or "Thermal Moisture Loads" or "Thermal Solar Gains";

    private static EawChartSnapshot BuildThermalDiagram(EpbThermalBalanceResult result, string diagram, string zoneSelector, bool normalize, string aggregation)
    {
        var hourly = string.Equals(aggregation, "Hourly", StringComparison.OrdinalIgnoreCase);
        var annual = string.Equals(aggregation, "Annual", StringComparison.OrdinalIgnoreCase);
        if (hourly)
        {
            if (!result.Zones.All(z => z.Hourly is not null))
                throw new InvalidOperationException($"Hourly aggregation requires hourly vectors, but thermal method {result.Method} provides monthly-only data.");
            return diagram switch
            {
                "Thermal Need" or "Thermal Loads" => BuildThermalLoadsHourly(result, zoneSelector, normalize && diagram == "Thermal Need"),
                "Thermal Temperatures" => BuildThermalTemperaturesHourly(result, zoneSelector),
                "Thermal Humidity" => BuildThermalHumidityHourly(result, zoneSelector),
                "Thermal Moisture Loads" => BuildThermalMoistureLoadsHourly(result, zoneSelector),
                "Thermal Solar Gains" => BuildThermalSolarGainsHourly(result, zoneSelector),
                _ => throw new InvalidOperationException($"Hourly aggregation is not supported for '{diagram}'."),
            };
        }
        return diagram switch
        {
            "Thermal Temperatures" => BuildThermalTemperatures(result, zoneSelector, annual),
            "Thermal Loads" => BuildThermalLoads(result, zoneSelector, annual),
            "Thermal Humidity" => BuildThermalHumidity(result, zoneSelector, annual),
            "Thermal Moisture Loads" => BuildThermalMoistureLoads(result, zoneSelector, annual),
            "Thermal Solar Gains" => BuildThermalSolarGains(result, zoneSelector, annual),
            _ => BuildThermalNeed(result, zoneSelector, normalize, annual),
        };
    }

    private static EawChartSnapshot BuildThermalLoadsHourly(EpbThermalBalanceResult result, string zoneSelector, bool normalize)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var h = ReadSelectedHourlyAdditive(result, zones, EpbResultQuantity.HeatingLoad);
        var c = ReadSelectedHourlyAdditive(result, zones, EpbResultQuantity.CoolingLoad);
        var area = 1d;
        var unit = "W";
        if (normalize)
        {
            area = SelectedFloorArea(result, zones);
            h = h.Select(x => x / area).ToArray();
            c = c.Select(x => x / area).ToArray();
            unit = "W/m²";
        }
        var categories = HourCategories(h.Count);
        var policy = EawChartThermalPolicy.Resolve(result, zones);
        var loadType = policy.IsActual ? "delivered" : policy.IsIdeal ? "ideal required" : "thermal";
        return new EawChartSnapshot("Thermal Loads", normalize ? $"Hourly {loadType} heating and cooling load — specific" : $"Hourly {loadType} heating and cooling load", categories,
            new[] { new EawChartSeriesData("Heating", unit, h), new EawChartSeriesData("Cooling", unit, c) }, false, false, unit,
            (normalize ? $"Reporting-hour load normalized by selected floor area ({area:0.###} m²). " : "") +
            $"{policy.Description}. Initialization excluded; W denotes thermal power, not generator electricity.");
    }

    private static EawChartSnapshot BuildThermalTemperaturesHourly(EpbThermalBalanceResult result, string zoneSelector)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        if (zones.Count != 1) throw new InvalidOperationException("Hourly temperature charts require one explicit ZoneId for multi-zone results.");
        var z = zones[0];
        var rows = new List<EawChartSeriesData>();
        foreach (var (q, name) in new[]
        {
            (EpbResultQuantity.OperativeTemperature, "Operative temperature"),
            (EpbResultQuantity.AirTemperature, "Air temperature"),
            (EpbResultQuantity.MeanRadiantTemperature, "Mean radiant temperature"),
        })
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, z.ZoneId, q);
            var values = ts.ReportingValues();
            rows.Add(new EawChartSeriesData(name, "°C", values, values.Average()));
        }
        if (z.Hourly?.FreeFloatingOperativeTemperatureCelsius is not null)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, z.ZoneId, EpbResultQuantity.FreeFloatingOperativeTemperature);
            var values = ts.ReportingValues();
            rows.Add(new EawChartSeriesData("Free-floating operative temperature", "°C", values, values.Average()));
        }
        var policy = EawChartThermalPolicy.Resolve(result, zones);
        return new EawChartSnapshot("Thermal Temperatures", $"Hourly temperature response — {z.ZoneId}", HourCategories(rows[0].Values.Count), rows, false, false, "°C",
            $"{policy.Description}; annual Totals are reporting-hour mean °C. Free-floating operative temperature, when present, is a pre-conditioning hourly reference, not a separate no-HVAC trajectory.");
    }

    private static EawChartSnapshot BuildThermalHumidityHourly(EpbThermalBalanceResult result, string zoneSelector)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        if (zones.Count != 1) throw new InvalidOperationException("Hourly relative-humidity charts require one explicit ZoneId for multi-zone results.");
        var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zones[0].ZoneId, EpbResultQuantity.RelativeHumidity);
        var values = ts.ReportingValues();
        return new EawChartSnapshot("Thermal Humidity", $"Hourly relative humidity — {zones[0].ZoneId}", HourCategories(values.Count), new[] { new EawChartSeriesData("Relative humidity", "%", values, values.Average()) }, false, false, "%", "Reporting-hour relative humidity; Totals is the annual mean %, initialization excluded.");
    }

    private static EawChartSnapshot BuildThermalMoistureLoadsHourly(EpbThermalBalanceResult result, string zoneSelector)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var humid = ReadSelectedHourlyAdditive(result, zones, EpbResultQuantity.HumidificationLoad);
        var dehumid = ReadSelectedHourlyAdditive(result, zones, EpbResultQuantity.DehumidificationLoad);
        return new EawChartSnapshot("Thermal Moisture Loads", "Hourly moisture loads", HourCategories(humid.Count),
            new[] { new EawChartSeriesData("Humidification", "W", humid), new EawChartSeriesData("Dehumidification", "W", dehumid) }, false, false, "W", "Reporting-hour moisture loads; initialization excluded.");
    }

    private static EawChartSnapshot BuildThermalSolarGainsHourly(EpbThermalBalanceResult result, string zoneSelector)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var values = ReadSelectedHourlyAdditive(result, zones, EpbResultQuantity.SolarGain);
        return new EawChartSnapshot("Thermal Solar Gains", "Hourly solar gains", HourCategories(values.Count),
            new[] { new EawChartSeriesData("Solar gain", "W", values) }, false, false, "W", "Reporting-hour solar gains; initialization excluded.");
    }

    private static IReadOnlyList<double> ReadSelectedHourlyAdditive(EpbThermalBalanceResult result, IReadOnlyList<EpbThermalBalanceZoneResult> zones, EpbResultQuantity quantity)
    {
        if (!EpbThermalBalanceSeriesReader.IsAdditive(quantity)) throw new InvalidOperationException($"Quantity '{quantity}' is not additive.");
        var rows = zones.Select(z => EpbThermalBalanceSeriesReader.ReadZone(result, z.ZoneId, quantity).ReportingValues().ToArray()).ToArray();
        if (rows.Length == 0) return Array.Empty<double>();
        var n = rows[0].Length;
        if (rows.Any(x => x.Length != n)) throw new InvalidOperationException("Selected zone hourly vectors are not aligned.");
        var total = new double[n];
        foreach (var row in rows) for (var i = 0; i < n; i++) total[i] += row[i];
        return total;
    }

    private static double SelectedFloorArea(EpbThermalBalanceResult result, IReadOnlyList<EpbThermalBalanceZoneResult> zones)
    {
        var area = 0d;
        foreach (var zone in zones)
        {
            if (!result.ZoneMetadataByZoneId.TryGetValue(zone.ZoneId, out var metadata) || !(metadata.FloorAreaSquareMetres > 0d))
                throw new InvalidOperationException($"Normalization requires a resolved floor area for zone '{zone.ZoneId}'.");
            area += metadata.FloorAreaSquareMetres;
        }
        if (!(area > 0d)) throw new InvalidOperationException("Normalization floor area is zero or unavailable.");
        return area;
    }

    private static IReadOnlyList<string> HourCategories(int count) => Enumerable.Range(1, count).Select(i => $"H{i:0000}").ToArray();

    private static EawChartSnapshot BuildThermalNeed(EpbThermalBalanceResult result, string zoneSelector, bool normalize, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var h = Enumerable.Range(1, 12).Select(m => zones.Sum(z => z.Months.Single(x => x.Month == m).HeatingNeedKilowattHours)).ToArray();
        var c = Enumerable.Range(1, 12).Select(m => zones.Sum(z => z.Months.Single(x => x.Month == m).CoolingNeedKilowattHours)).ToArray();
        var area = 0.0;
        if (normalize)
        {
            foreach (var zone in zones)
            {
                if (!result.ZoneMetadataByZoneId.TryGetValue(zone.ZoneId, out var metadata) || !(metadata.FloorAreaSquareMetres > 0.0))
                    throw new InvalidOperationException($"Thermal Need normalization requires a resolved floor area for zone '{zone.ZoneId}'. Re-materialize the EPB Model/Calculate result; no fallback area is invented.");
                area += metadata.FloorAreaSquareMetres;
            }
            if (!(area > 0.0)) throw new InvalidOperationException("Thermal Need normalization area is zero or unavailable.");
            for (var m = 0; m < 12; m++) { h[m] /= area; c[m] /= area; }
        }
        var unit = normalize ? "kWh/m²" : "kWh";
        var policy = EawChartThermalPolicy.Resolve(result, zones);
        var energyType = policy.IsActual ? "Delivered zone heating and cooling" : policy.IsIdeal ? "Ideal useful heating and cooling need" : "Heating and cooling thermal energy";
        var title = normalize ? energyType + " — specific" : energyType;
        var snapshot = new EawChartSnapshot("Thermal Need", title, Months,
            new[] { new EawChartSeriesData("Heating", unit, h), new EawChartSeriesData("Cooling", unit, c) }, false, true, unit,
            (normalize ? $"Values normalized by the selected zones' resolved floor area ({area:0.###} m²). " : "") +
            $"{policy.Description}. Values are room-side thermal energy before COP/efficiency/carrier conversion; initialization hours excluded.");
        return annual ? Annualize(snapshot, "Annual " + title) : snapshot;
    }

    private static EawChartSnapshot BuildThermalTemperatures(EpbThermalBalanceResult result, string zoneSelector, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        if (zones.Count != 1) throw new InvalidOperationException("Thermal temperature charts require one explicit ZoneId when the result contains multiple zones; no silent building-temperature averaging is performed.");
        var zone = zones[0];
        if (zone.Hourly is null) throw new InvalidOperationException($"Zone '{zone.ZoneId}' has no hourly temperature vectors.");
        var quantities = new[]
        {
            (EpbResultQuantity.OperativeTemperature, "Operative temperature"),
            (EpbResultQuantity.AirTemperature, "Air temperature"),
            (EpbResultQuantity.MeanRadiantTemperature, "Mean radiant temperature"),
        };
        var series = new List<EawChartSeriesData>();
        foreach (var (quantity, name) in quantities)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, quantity);
            series.Add(new EawChartSeriesData(name, "°C", ts.MonthlyAggregate(), ts.ReportingValues().Average()));
        }
        if (zone.Hourly.FreeFloatingOperativeTemperatureCelsius is not null)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, EpbResultQuantity.FreeFloatingOperativeTemperature);
            series.Add(new EawChartSeriesData("Free-floating operative temperature", "°C", ts.MonthlyAggregate(), ts.ReportingValues().Average()));
        }
        var policy = EawChartThermalPolicy.Resolve(result, zones);
        var snapshot = new EawChartSnapshot("Thermal Temperatures", $"Monthly means of hourly temperature response — {zone.ZoneId}", Months, series, false, false, "°C",
            $"{policy.Description}. Monthly arithmetic means aggregated from hourly response; annual Totals are reporting-hour mean °C, initialization excluded. Free-floating operative temperature is a pre-conditioning hourly reference, not an independently integrated no-HVAC trajectory.");
        if (!annual) return snapshot;
        var annualSeries = new List<EawChartSeriesData>();
        foreach (var (quantity, name) in quantities)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, quantity);
            var mean = ts.ReportingValues().Average();
            annualSeries.Add(new EawChartSeriesData(name, "°C", new[] { mean }, mean));
        }
        if (zone.Hourly.FreeFloatingOperativeTemperatureCelsius is not null)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, EpbResultQuantity.FreeFloatingOperativeTemperature);
            var mean = ts.ReportingValues().Average();
            annualSeries.Add(new EawChartSeriesData("Free-floating operative temperature", "°C", new[] { mean }, mean));
        }
        return new EawChartSnapshot("Thermal Temperatures", $"Annual mean temperatures — {zone.ZoneId}", new[] { "Annual mean" }, annualSeries, false, false, "°C", snapshot.Note);
    }

    private static EawChartSnapshot BuildThermalLoads(EpbThermalBalanceResult result, string zoneSelector, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var heating = MonthlyPowerEnergy(result, zones, EpbResultQuantity.HeatingLoad);
        var cooling = MonthlyPowerEnergy(result, zones, EpbResultQuantity.CoolingLoad);
        var policy = EawChartThermalPolicy.Resolve(result, zones);
        var title = policy.IsActual ? "Delivered heating and cooling load" : policy.IsIdeal ? "Ideal required heating and cooling load" : "Heating and cooling thermal load";
        var snapshot = new EawChartSnapshot("Thermal Loads", title, Months,
            new[] { new EawChartSeriesData("Heating", "kWh", heating), new EawChartSeriesData("Cooling", "kWh", cooling) }, false, false, "kWh",
            $"{policy.Description}. Reporting-hour thermal power integrated to monthly kWh; initialization excluded.");
        return annual ? Annualize(snapshot, "Annual " + title.ToLowerInvariant()) : snapshot;
    }

    private static EawChartSnapshot BuildThermalHumidity(EpbThermalBalanceResult result, string zoneSelector, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        if (zones.Count != 1) throw new InvalidOperationException("Relative-humidity charts require one explicit ZoneId for multi-zone results; no silent building RH averaging is performed.");
        var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zones[0].ZoneId, EpbResultQuantity.RelativeHumidity);
        if (annual)
        {
            var mean = ts.ReportingValues().Average();
            return new EawChartSnapshot("Thermal Humidity", $"Annual mean relative humidity — {zones[0].ZoneId}", new[] { "Annual mean" },
                new[] { new EawChartSeriesData("Relative humidity", "%", new[] { mean }, mean) }, false, false, "%",
                "Reporting-period arithmetic mean only; initialization hours are excluded.");
        }
        return new EawChartSnapshot("Thermal Humidity", $"Monthly relative humidity — {zones[0].ZoneId}", Months,
            new[] { new EawChartSeriesData("Relative humidity", "%", ts.MonthlyAggregate()) }, false, false, "%",
            "Monthly arithmetic means from reporting hours only; initialization hours are excluded.");
    }

    private static EawChartSnapshot BuildThermalMoistureLoads(EpbThermalBalanceResult result, string zoneSelector, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var hu = MonthlyPowerEnergy(result, zones, EpbResultQuantity.HumidificationLoad);
        var dhu = MonthlyPowerEnergy(result, zones, EpbResultQuantity.DehumidificationLoad);
        var snapshot = new EawChartSnapshot("Thermal Moisture Loads", "Humidification and dehumidification loads", Months,
            new[] { new EawChartSeriesData("Humidification", "kWh", hu), new EawChartSeriesData("Dehumidification", "kWh", dhu) }, false, false, "kWh",
            "Reporting-hour moisture-control power integrated to kWh. Missing solver vectors fail visibly; no synthetic zero loads are generated.");
        return annual ? Annualize(snapshot, "Annual humidification and dehumidification loads") : snapshot;
    }

    private static EawChartSnapshot BuildThermalSolarGains(EpbThermalBalanceResult result, string zoneSelector, bool annual)
    {
        var zones = SelectThermalZones(result, zoneSelector);
        var solar = MonthlyPowerEnergy(result, zones, EpbResultQuantity.SolarGain);
        var snapshot = new EawChartSnapshot("Thermal Solar Gains", "Solar gains", Months,
            new[] { new EawChartSeriesData("Solar gains", "kWh", solar) }, false, false, "kWh",
            "Reporting-hour solar gains integrated to monthly kWh; initialization hours are excluded.");
        return annual ? Annualize(snapshot, "Annual solar gains") : snapshot;
    }

    private static double[] MonthlyPowerEnergy(EpbThermalBalanceResult result, IReadOnlyList<EpbThermalBalanceZoneResult> zones, EpbResultQuantity quantity)
    {
        var totals = new double[12];
        foreach (var zone in zones)
        {
            var ts = EpbThermalBalanceSeriesReader.ReadZone(result, zone.ZoneId, quantity);
            var monthly = ts.MonthlyAggregate(energyFromPower: true);
            for (var m = 0; m < 12; m++) totals[m] += monthly[m];
        }
        return totals;
    }

    private static IReadOnlyList<EpbThermalBalanceZoneResult> SelectThermalZones(EpbThermalBalanceResult result, string selector)
    {
        if (string.IsNullOrWhiteSpace(selector) || string.Equals(selector, "All", StringComparison.OrdinalIgnoreCase)) return result.Zones;
        var zone = result.Zones.SingleOrDefault(x => string.Equals(x.ZoneId, selector, StringComparison.OrdinalIgnoreCase));
        if (zone is null && int.TryParse(selector, out var index) && index >= 0 && index < result.Zones.Count) zone = result.Zones[index];
        return zone is null ? throw new InvalidOperationException($"Zone '{selector}' is not present in the thermal-balance result.") : new[] { zone };
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 5 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }

    private static EawChartSnapshot BuildMonthlyEnergy(EawScenarioResultData scenario, bool normalize)
    {
        var rows = scenario.CarrierLedger.Where(x => !x.IsExport).ToArray();
        var scale = normalize && scenario.GrossFloorAreaSquareMetres > 0.0 ? 1.0 / scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";
        EawChartSeriesData G(string name, params H5050EnergyUse[] uses) => ScaleSeries(GroupUses(rows, name, uses), scale, unit);
        EawChartSeriesData GP(string name, Func<EawCarrierLedgerRowData,bool> predicate) =>
            new(name, unit, SumLedgerRows(rows.Where(predicate)).Select(x => x * scale).ToArray());

        // H 5058 carries cooling-period air-transport electricity inside QKEB, but H 5050 correctly
        // classifies that electricity under Ventilation. Split the chart by source ownership so the
        // physical cooling-system total remains visible without changing the normative H 5050 ledger.
        static bool CoolingGenerator(EawCarrierLedgerRowData x) => x.Use==H5050EnergyUse.Cooling &&
            x.SourceId.Contains("generation/district-cooling input",StringComparison.OrdinalIgnoreCase);
        static bool CoolingAux(EawCarrierLedgerRowData x) => x.Use==H5050EnergyUse.Cooling &&
            x.SourceId.Contains("electrical cooling auxiliaries",StringComparison.OrdinalIgnoreCase);
        static bool CoolingAirTransport(EawCarrierLedgerRowData x) => x.Use==H5050EnergyUse.Ventilation &&
            x.SourceId.Contains("cooling-period air-transport electricity",StringComparison.OrdinalIgnoreCase);
        var detailedCooling = rows.Any(CoolingGenerator) || rows.Any(CoolingAux) || rows.Any(CoolingAirTransport);

        var seriesList = new List<EawChartSeriesData>
        {
            G("Heating", H5050EnergyUse.SpaceHeating),
            G("Heating/DHW system auxiliaries", H5050EnergyUse.HeatingAuxiliary),
        };
        if(detailedCooling)
        {
            seriesList.Add(GP("Cooling",CoolingGenerator));
            seriesList.Add(GP("Cooling auxiliaries",CoolingAux));
            seriesList.Add(GP("Cooling other",x=>x.Use==H5050EnergyUse.Cooling&&!CoolingGenerator(x)&&!CoolingAux(x)));
            seriesList.Add(GP("Cooling air transport",CoolingAirTransport));
        }
        else seriesList.Add(G("Cooling",H5050EnergyUse.Cooling));
        seriesList.Add(G("Domestic hot water", H5050EnergyUse.DomesticHotWater));
        seriesList.Add(G("Appliances / operational electricity", H5050EnergyUse.HouseholdElectricity, H5050EnergyUse.OperationalElectricity));
        seriesList.Add(G("Lighting", H5050EnergyUse.Lighting));
        seriesList.Add(detailedCooling
            ? GP("Mechanical ventilation motors other",x=>x.Use==H5050EnergyUse.Ventilation&&!CoolingAirTransport(x))
            : G("Mechanical ventilation motors",H5050EnergyUse.Ventilation));
        seriesList.Add(G("Humidification", H5050EnergyUse.Humidification));

        var pvValues = GetPvGenerationValues(scenario);
        if (pvValues.Any(x => Math.Abs(x) > 1e-12))
            seriesList.Add(new EawChartSeriesData("PV generation", unit, pvValues.Select(x => -x * scale).ToArray()));
        var series = seriesList.Where(x => x.Values.Any(v => Math.Abs(v) > 1e-12)).ToArray();

        var reconciliation="";
        if(detailedCooling && scenario.Metrics.TryGetValue("SYS.COOLING.FINAL",out var systemFinal))
        {
            var h5050Cooling=SumLedgerRows(rows.Where(x=>x.Use==H5050EnergyUse.Cooling));
            var coolingFan=SumLedgerRows(rows.Where(CoolingAirTransport));
            var maxResidual=Enumerable.Range(0,12).Select(i=>Math.Abs(systemFinal.Values[i]-(h5050Cooling[i]+coolingFan[i]))).Max();
            reconciliation=$" Cooling-system reconciliation: max |H5058 QKEB − (H5050 Cooling + cooling-period air transport)| = {maxResidual:G4} kWh.";
        }
        return new EawChartSnapshot("Monthly Energy", normalize ? "Monthly final-energy balance — specific" : "Monthly final-energy balance", Months, series, false, true, unit,
            "Stacked service columns come directly from the H 5050 carrier-resolved ledger. Cooling is decomposed into generator input, H 5058 electrical auxiliaries and cooling-period air transport; the latter remains normatively classified as H 5050 Ventilation but is labelled explicitly so the physical cooling-system total can be reconciled. Phase 6.7 PV gross generation is shown below zero as physical on-site generation."+reconciliation);
    }

    // A six-state settlement may publish final carrier input without the detailed
    // generation/distribution/emission losses. Present only the owned ledger rows;
    // do not reconstruct an unavailable Sankey or split jointly owned auxiliaries.
    private static EawChartSnapshot BuildReportedServiceLedger(EawScenarioResultData scenario, string service, bool normalize, bool annual)
    {
        var use = service switch { "HEATING"=>H5050EnergyUse.SpaceHeating, "DHW"=>H5050EnergyUse.DomesticHotWater, "COOLING"=>H5050EnergyUse.Cooling, _=>throw new ArgumentOutOfRangeException(nameof(service)) };
        var scale=normalize && scenario.GrossFloorAreaSquareMetres>0 ? 1.0/scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit=normalize ? "kWh/m²" : "kWh";
        var rows=scenario.CarrierLedger.Where(r=>!r.IsExport && r.Use==use).GroupBy(r=>r.Carrier).OrderBy(g=>g.Key.ToString(),StringComparer.Ordinal);
        var series=rows.Select(g=>S("Reported carrier input — "+CarrierLabel(g.Key),SumLedgerRows(g).Select(v=>v*scale).ToArray(),unit)).ToArray();
        var note="SCOPED_SERVICE_LEDGER: Only final energy directly posted to this service in the H5050 carrier ledger is shown. Detailed useful heat, emission, distribution, storage and generation losses are unavailable. Shared heating/DHW plant input, joint auxiliaries and separately classified ventilation are not assigned to a service here. No row means unposted, not proven zero.";
        var snapshot=new EawChartSnapshot("Reported Service Ledger",service+" — reported carrier input (limited)",Months,series,false,true,unit,note);
        return annual?Annualize(snapshot,service+" — annual reported carrier input (limited)"):snapshot;
    }

    private static EawChartSnapshot BuildSystemFlow(EawScenarioResultData scenario, string service, bool normalize, bool annual, bool allowReportedLedgerFallback = false)
    {
        var scale = normalize && scenario.GrossFloorAreaSquareMetres > 0.0 ? 1.0 / scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";
        double[] Metric(string key) => scenario.Metrics.TryGetValue(key,out var metric)
            ? metric.Values.Select(x=>x*scale).ToArray() : new double[12];
        EawChartSeriesData SMetric(string key,string label)=>new(label,unit,Metric(key));
        EawChartSeriesData SValues(string label,IReadOnlyList<double> values)=>new(label,unit,values.ToArray());
        var ledgerRows=scenario.CarrierLedger.Where(x=>!x.IsExport).ToArray();
        double[] Ledger(H5050EnergyUse use)=>SumLedgerRows(ledgerRows.Where(x=>x.Use==use)).Select(x=>x*scale).ToArray();

        if(service=="HEATING"&&scenario.Metrics.ContainsKey("SYS.CHP.REQUIRED_HEAT"))
        {
            var rows=scenario.Metrics.Where(kv=>kv.Key.StartsWith("SYS.CHP.",StringComparison.Ordinal)).OrderBy(kv=>kv.Key,StringComparer.Ordinal)
                .Select(kv=>SMetric(kv.Key,kv.Key[8..].Replace('_',' '))).ToArray();
            var chp=new EawChartSnapshot("CHP physical generation","CHP and backup — declared monthly generation",Months,rows,false,false,unit,
                "DECLARED_CHP_COMPONENTS: Non-additive physical generation and electricity-settlement rows; heat, HHV fuel, electricity and losses have separate boundaries. Not a complete building thermal balance or statutory result.");
            return annual?Annualize(chp,"Annual declared CHP and backup generation"):chp;
        }
        var rawDefs = service switch
        {
            "HEATING" => new (string Key,string Label)[]
            {
                ("SYS.HEATING.USEFUL","Useful heating"), ("SYS.HEATING.EMISSION_LOSS","Emission losses"),
                ("SYS.HEATING.DISTRIBUTION_LOSS","Distribution losses"), ("SYS.HEATING.STORAGE_LOSS","Storage losses"),
                ("SYS.HEATING.GENERATION_LOSS","Generation losses"), ("SYS.HEATING.GENERATOR_FINAL","Generator final-energy input (H5056)"),
                ("SYS.HEATING.POSTED_FINAL","Posted carrier input (H5050)"),("SYS.HEATING.GENERATOR_USEFUL","Required heat at generator"),
                ("SYS.HEATING.AUXILIARY","System auxiliaries"), ("SYS.HEATING.ENVIRONMENTAL_YIELD","Environmental heat yield"),
                ("SYS.HEATING.SOLAR_YIELD","Solar-thermal yield"), ("SYS.HEATING.HEB","Heating energy demand HEB"),
                ("SYS.HEATING.HTEB","Heating-technology energy demand HTEB"),
            },
            "DHW" => new (string Key,string Label)[]
            {
                ("SYS.DHW.USEFUL","Useful DHW heat"), ("SYS.DHW.EMISSION_LOSS","Emission losses"),
                ("SYS.DHW.DISTRIBUTION_LOSS","Distribution losses"), ("SYS.DHW.STORAGE_LOSS","Storage losses"),
                ("SYS.DHW.GENERATION_LOSS","Generation losses"), ("SYS.DHW.GENERATOR_FINAL","Generator final-energy input (H5056)"),
                ("SYS.DHW.POSTED_FINAL","Posted carrier input (H5050)"),("SYS.DHW.GENERATOR_USEFUL","Required DHW heat at generator"),
                ("SYS.DHW.AUXILIARY","System auxiliaries"), ("SYS.DHW.ENVIRONMENTAL_YIELD","Environmental heat yield"),
                ("SYS.DHW.SOLAR_YIELD","Solar-thermal yield"),
            },
            "COOLING" => new (string Key,string Label)[]
            {
                ("SYS.COOLING.USEFUL","Useful cooling"), ("SYS.COOLING.CORRECTED","Corrected cooling demand"),
                ("SYS.COOLING.EMISSION_LOSS","Emission losses"), ("SYS.COOLING.DISTRIBUTION_LOSS","Distribution losses"),
                ("SYS.COOLING.STORAGE_LOSS","Storage losses"), ("SYS.COOLING.GENERATOR_USEFUL","Cooling required at generator"),
                ("SYS.COOLING.COMPRESSOR_ELECTRICITY","Compressor electricity"), ("SYS.COOLING.ABSORPTION_HEAT","Absorption driving heat"),
                ("SYS.COOLING.DISTRICT","District-cooling input"), ("SYS.COOLING.HEAT_REJECTION","Heat-rejection electricity"),
                ("SYS.COOLING.STATIC_PUMP","Static-system pumps"), ("SYS.COOLING.RLT_PUMP","RLT pumps"),
                ("SYS.COOLING.ROOM_FAN","Room-unit fans"), ("SYS.COOLING.AIR_TRANSPORT","Air-transport electricity"),
                ("SYS.COOLING.FINAL","Final cooling energy"),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(service)),
        };
        var rawSeries=rawDefs.Where(x=>scenario.Metrics.ContainsKey(x.Key)).Select(x=>SMetric(x.Key,x.Label))
            .Where(x=>x.Values.Any(v=>Math.Abs(v)>1e-12)).ToArray();
        if (rawSeries.Length == 0 && allowReportedLedgerFallback)
            return BuildReportedServiceLedger(scenario, service, normalize, annual);
        if(rawSeries.Length==0) throw new InvalidOperationException($"The selected scenario does not contain the {service.ToLowerInvariant()} system-flow ledger. Re-run Complete Calculation with the current runtime.");

        var needSegments=new List<EawChartSeriesData>();
        var finalSegments=new List<EawChartSeriesData>();
        var needTotal=new double[12];
        var finalTotal=new double[12];
        var reconciled=new double[12];
        var conversionRatio=new double?[12];
        var conversionLabel=new string?[12];

        if(service=="COOLING")
        {
            var useful=Metric("SYS.COOLING.USEFUL");
            var corrected=Metric("SYS.COOLING.CORRECTED");
            var emission=Metric("SYS.COOLING.EMISSION_LOSS");
            var distribution=Metric("SYS.COOLING.DISTRIBUTION_LOSS");
            var storage=Metric("SYS.COOLING.STORAGE_LOSS");
            var generatorUseful=Metric("SYS.COOLING.GENERATOR_USEFUL");
            needSegments.Add(SValues("Useful cooling",useful));
            var correction=Enumerable.Range(0,12).Select(i=>corrected[i]-useful[i]).ToArray();
            if(correction.Any(x=>Math.Abs(x)>1e-12)) needSegments.Add(SValues("Demand correction",correction));
            if(emission.Any(x=>Math.Abs(x)>1e-12)) needSegments.Add(SValues("Emission losses",emission));
            if(distribution.Any(x=>Math.Abs(x)>1e-12)) needSegments.Add(SValues("Distribution losses",distribution));
            if(storage.Any(x=>Math.Abs(x)>1e-12)) needSegments.Add(SValues("Storage losses",storage));
            var modeled=Enumerable.Range(0,12).Select(i=>corrected[i]+emission[i]+distribution[i]+storage[i]).ToArray();
            var other=Enumerable.Range(0,12).Select(i=>generatorUseful[i]-modeled[i]).ToArray();
            if(other.Any(x=>Math.Abs(x)>1e-9)) needSegments.Add(SValues("Other generator-side adjustment",other));
            Array.Copy(generatorUseful,needTotal,12);

            foreach(var d in new[]{
                ("SYS.COOLING.COMPRESSOR_ELECTRICITY","Compressor electricity"),("SYS.COOLING.ABSORPTION_HEAT","Absorption driving heat"),
                ("SYS.COOLING.DISTRICT","District-cooling input"),("SYS.COOLING.HEAT_REJECTION","Heat-rejection electricity"),
                ("SYS.COOLING.STATIC_PUMP","Static-system pumps"),("SYS.COOLING.RLT_PUMP","RLT pumps"),
                ("SYS.COOLING.ROOM_FAN","Room-unit fans"),("SYS.COOLING.AIR_TRANSPORT","Air-transport electricity")})
            {
                var row=SMetric(d.Item1,d.Item2); if(row.Values.Any(v=>Math.Abs(v)>1e-12))finalSegments.Add(row);
            }
            finalTotal=Metric("SYS.COOLING.FINAL");
            var compressor=Metric("SYS.COOLING.COMPRESSOR_ELECTRICITY");
            var absorption=Metric("SYS.COOLING.ABSORPTION_HEAT");
            var district=Metric("SYS.COOLING.DISTRICT");
            var generatorInput=Enumerable.Range(0,12).Select(i=>compressor[i]+absorption[i]+district[i]).ToArray();
            for(var i=0;i<12;i++)
            {
                if(generatorInput[i]<=1e-12)continue;
                conversionRatio[i]=generatorUseful[i]/generatorInput[i];
                // EER is meaningful only for a compression-machine branch. District cooling and
                // absorption heat are final-energy inputs but are not compressor EER/COP values.
                if(compressor[i]>1e-12 && absorption[i]<=1e-12 && district[i]<=1e-12)
                    conversionLabel[i]=$"EER {conversionRatio[i]!.Value:0.##}";
            }
            var ledgerCooling=SumLedgerRows(ledgerRows.Where(x=>x.Use==H5050EnergyUse.Cooling));
            var air=SumLedgerRows(ledgerRows.Where(x=>x.Use==H5050EnergyUse.Ventilation&&x.SourceId.Contains("cooling-period air-transport electricity",StringComparison.OrdinalIgnoreCase)));
            reconciled=Enumerable.Range(0,12).Select(i=>(ledgerCooling[i]+air[i])*scale).ToArray();

            var stackResidual=Enumerable.Range(0,12).Select(i=>finalTotal[i]-finalSegments.Sum(x=>x.Values[i])).ToArray();
            var maxStackResidual=stackResidual.Select(Math.Abs).DefaultIfEmpty().Max();
            if(maxStackResidual>1e-6)throw new InvalidOperationException($"Cooling System Flow does not close to H5058 QKEB: max final-stack residual={maxStackResidual:G6} {unit}.");
        }
        else
        {
            var prefix=service=="HEATING"?"SYS.HEATING":"SYS.DHW";
            var useful=Metric($"{prefix}.USEFUL");
            var emission=Metric($"{prefix}.EMISSION_LOSS");
            var distribution=Metric($"{prefix}.DISTRIBUTION_LOSS");
            var storage=Metric($"{prefix}.STORAGE_LOSS");
            needSegments.Add(SValues(service=="HEATING"?"Useful heating":"Useful DHW heat",useful));
            if(emission.Any(x=>Math.Abs(x)>1e-12))needSegments.Add(SValues("Emission losses",emission));
            if(distribution.Any(x=>Math.Abs(x)>1e-12))needSegments.Add(SValues("Distribution losses",distribution));
            if(storage.Any(x=>Math.Abs(x)>1e-12))needSegments.Add(SValues("Storage losses",storage));
            needTotal=Enumerable.Range(0,12).Select(i=>useful[i]+emission[i]+distribution[i]+storage[i]).ToArray();

            var inletAvailable=scenario.Metrics.ContainsKey(prefix+".GENERATOR_USEFUL");
            if(inletAvailable)
            {
                var inlet=Metric(prefix+".GENERATOR_USEFUL");
                var adjustment=Enumerable.Range(0,12).Select(i=>inlet[i]-needTotal[i]).ToArray();
                if(adjustment.Any(x=>Math.Abs(x)>1e-9))needSegments.Add(SValues("Net balance adjustment (incl. recovery)",adjustment));
                needTotal=inlet;
            }
            var h5050Use=service=="HEATING"?H5050EnergyUse.SpaceHeating:H5050EnergyUse.DomesticHotWater;
            var ledgerGenerator=Ledger(h5050Use);
            var metricGenerator=Metric($"{prefix}.GENERATOR_FINAL");
            var generatorFinal=ledgerGenerator.Any(x=>Math.Abs(x)>1e-12)?ledgerGenerator:metricGenerator;
            if(generatorFinal.Any(x=>Math.Abs(x)>1e-12))finalSegments.Add(SValues("Final energy input",generatorFinal));
            var auxiliary=Metric($"{prefix}.AUXILIARY");
            if(auxiliary.Any(x=>Math.Abs(x)>1e-12))finalSegments.Add(SValues("System auxiliaries",auxiliary));
            finalTotal=Enumerable.Range(0,12).Select(i=>generatorFinal[i]+auxiliary[i]).ToArray();
            reconciled=finalTotal.ToArray();
            var environmental=Metric($"{prefix}.ENVIRONMENTAL_YIELD");
            for(var i=0;i<12;i++)
            {
                if(generatorFinal[i]<=1e-12||!inletAvailable||!scenario.IsComplete)continue;
                if(environmental[i]>1e-12)
                {
                    // For heat-pump branches, derive COP from delivered generator heat = drive input
                    // + environmental yield. Do not infer COP merely because thermal/final ratio > 1.
                    conversionRatio[i]=(generatorFinal[i]+environmental[i])/generatorFinal[i];
                    conversionLabel[i]=$"COP {conversionRatio[i]!.Value:0.##}";
                }
                else
                {
                    var eta=needTotal[i]/generatorFinal[i];
                    // Conventional/district systems can contain solar or other upstream credits.
                    // If the simple ratio exceeds unity it is not an efficiency and must not be
                    // relabelled as COP. Show eta only on a physically interpretable 0..1 branch.
                    if(eta>0d && eta<=1.000001d)
                    {
                        conversionRatio[i]=eta;
                        conversionLabel[i]=$"η {eta:0.##}";
                    }
                }
            }
        }

        var residual=Enumerable.Range(0,12).Select(i=>finalTotal[i]-reconciled[i]).ToArray();
        if(service=="COOLING")
        {
            var maxLedgerResidual=residual.Select(Math.Abs).DefaultIfEmpty().Max();
            if(maxLedgerResidual>1e-6)throw new InvalidOperationException($"Cooling System Flow does not reconcile to Final Energy Balance: max |H5058 QKEB-(H5050 Cooling+cooling-period air transport)|={maxLedgerResidual:G6} {unit}.");
        }

        var visual=new EawSystemFlowVisualData(service,needSegments,finalSegments,needTotal,finalTotal,reconciled,residual,conversionRatio,conversionLabel);
        var title=service switch{"HEATING"=>"Heating system energy chain","DHW"=>"Domestic-hot-water system energy chain",_=>"Cooling system energy chain"};
        if(normalize)title+=" — specific";
        var note=service switch
        {
            "COOLING" => "Left bar: useful cooling plus demand correction and system losses = cooling required at the generator. EER is shown only for an actual compression-machine branch. Right bar: generator final-energy input plus cooling auxiliaries = Endenergie. Cooling-period air transport remains H5050 Ventilation accounting but stays inside the physical cooling-system end-energy stack.",
            "HEATING" => "Left bar: Nutzenergie plus emission/distribution/storage losses = thermal energy required from the generator. COP is shown only when an environmental heat-pump yield is present; conventional branches show η only when the ratio is physically an efficiency. Right bar: final-energy input plus auxiliaries = Endenergie.",
            _ => "Left bar: useful DHW heat plus emission/distribution/storage losses = thermal energy required from the generator. COP is shown only for a heat-pump branch; conventional branches show η only when physically meaningful. Right bar: final-energy input plus auxiliaries = Endenergie.",
        };
        if(service!="COOLING"&&!scenario.IsComplete)
            note="SCOPED_COMPONENT_LEDGER: Actual computed H5056 loss/recovery rows and separately posted H5050 service inputs. These rows are not additive across accounting boundaries; joint auxiliaries and shared plant allocation are not inferred. No independent physical closure or conversion-efficiency claim. Where the required generator inlet is absent, the left bar is gross useful heat plus losses.";
        var snapshot=new EawChartSnapshot(service+" System Flow",title,Months,rawSeries,false,false,unit,note,IsSystemFlowDiagram:true,SystemFlowVisual:visual);
        return annual?Annualize(snapshot,"Annual "+title.ToLowerInvariant()):snapshot;
    }

    private static EawChartSnapshot BuildHeatBalance(EawCalculationResultData result, bool heating, string zoneSelector, bool normalize, bool annual)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain physical-analysis utilization data. Re-run Complete Calculation with the Phase 6.13 Hotfix4 GHA.");
        var zones = SelectZones(p.Zones, zoneSelector);
        var area = zones.Sum(z => z.GrossFloorAreaSquareMetres);
        var scale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";
        double[] Sum(Func<EawZonePhysicalBalanceData,IReadOnlyList<double>> pick) => SumSeries(zones.Select(pick)).Select(v => v * scale).ToArray();

        if (heating)
        {
            double[] Utilized(Func<EawZonePhysicalBalanceData,IReadOnlyList<double>> source)
            {
                var r = new double[12];
                foreach (var z in zones)
                    for (var m = 0; m < 12; m++)
                    {
                        var gross = m < source(z).Count ? source(z)[m] : 0.0;
                        var eta = m < z.UtilizationFactorHeating.Count ? z.UtilizationFactorHeating[m] : 0.0;
                        r[m] += gross * Math.Clamp(eta, 0.0, 1.0) * scale;
                    }
                return r;
            }

            var internalGross = Sum(z => z.InternalGainsHeating);
            var solarGross = Sum(z => z.SolarGainsHeating);
            var totalGross = Sum(z => z.TotalGainsHeating);
            var internalUtil = Utilized(z => z.InternalGainsHeating);
            var solarUtil = Utilized(z => z.SolarGainsHeating);
            var totalUtil = new double[12];
            foreach (var z in zones)
                for (var m = 0; m < 12; m++)
                {
                    var qg = m < z.TotalGainsHeating.Count ? z.TotalGainsHeating[m] : 0.0;
                    var eta = m < z.UtilizationFactorHeating.Count ? z.UtilizationFactorHeating[m] : 0.0;
                    totalUtil[m] += qg * Math.Clamp(eta, 0.0, 1.0) * scale;
                }
            var otherUtil = Enumerable.Range(0,12).Select(m => totalUtil[m] - internalUtil[m] - solarUtil[m]).ToArray();

            var baseSeries = new List<EawChartSeriesData>
            {
                S("Internal gains (utilized)", internalUtil, unit),
                S("Solar gains (utilized)", solarUtil, unit),
            };
            if (otherUtil.Any(x => Math.Abs(x) > 1e-9))
                baseSeries.Add(S("Other gains (utilized)", otherUtil, unit));
            baseSeries.AddRange(new[]
            {
                S("Walls", Neg(Sum(x=>x.WallTransmissionHeating)), unit),
                S("Roofs", Neg(Sum(x=>x.RoofTransmissionHeating)), unit),
                S("Ground / foundation", Neg(Sum(x=>x.GroundTransmissionHeating)), unit),
                S("Floors over outdoor", Neg(Sum(x=>x.ExteriorFloorTransmissionHeating)), unit),
                S("Windows", Neg(Sum(x=>x.TransparentTransmissionHeating)), unit),
                S("Other opaque", Neg(Sum(x=>x.OtherOpaqueTransmissionHeating)), unit),
                S("Thermal bridges", Neg(Sum(x=>x.ThermalBridgeTransmissionHeating)), unit),
                S("Ventilation", Neg(Sum(x=>x.VentilationTransmissionHeating)), unit),
                S("Infiltration", Neg(Sum(x=>x.InfiltrationTransmissionHeating)), unit),
                S("Useful heating demand", Sum(x=>x.HeatingDemand), unit),
            });

            // In the ordinary B 8110 balance branch Qh = Qloss - eta*Qg, so the chart now closes
            // with utilized gains directly. A non-zero correction is retained only for explicit
            // zero-demand/special branches; it is no longer the place where thermal mass is hidden.
            var correction = new double[12];
            for (var month = 0; month < 12; month++)
                correction[month] = -baseSeries.Sum(series => month < series.Values.Count ? series.Values[month] : 0.0);
            if (correction.Any(x => Math.Abs(x) > 1e-7))
                baseSeries.Add(S("Demand branch correction", correction, unit));

            var visible = baseSeries.Where(x => x.Values.Any(v => Math.Abs(v) > 1e-12)).ToArray();
            var note = p.TransmissionSplitMethod + " Heating gains are utilization-aware: internal and solar gains are multiplied by the exact B 8110 monthly eta_h from the demand kernel before entering the balance. Gross gains are intentionally not used as balancing flows; inspect Gains Utilization for gross/utilized/unutilized values and eta_h. Any remaining Demand branch correction is limited to explicit zero-demand/special equation branches.";
            var snapshot = new EawChartSnapshot("Heating Balance", "Monthly heating heat balance", Months, visible, false, true, unit, note);
            return annual ? Annualize(snapshot, "Annual heating heat balance") : snapshot;
        }

        // Cooling retains the released cooling-balance policy and its explicit reconciliation term.
        // eta_c and the cooling correction factor are materialized in the result, but the printed
        // AT2025 cooling expression has different sign semantics from the physical heat-removal view.
        var coolingSeries = new[]
        {
            S("Internal gains", Sum(x=>x.InternalGainsCooling), unit), S("Solar gains", Sum(x=>x.SolarGainsCooling), unit),
            S("Walls", Neg(Sum(x=>x.WallTransmissionCooling)), unit), S("Roofs", Neg(Sum(x=>x.RoofTransmissionCooling)), unit),
            S("Ground / foundation", Neg(Sum(x=>x.GroundTransmissionCooling)), unit), S("Floors over outdoor", Neg(Sum(x=>x.ExteriorFloorTransmissionCooling)), unit),
            S("Windows", Neg(Sum(x=>x.TransparentTransmissionCooling)), unit), S("Other opaque", Neg(Sum(x=>x.OtherOpaqueTransmissionCooling)), unit),
            S("Thermal bridges", Neg(Sum(x=>x.ThermalBridgeTransmissionCooling)), unit),
            S("Ventilation", Neg(Sum(x=>x.VentilationTransmissionCooling)), unit),
            S("Infiltration", Neg(Sum(x=>x.InfiltrationTransmissionCooling)), unit),
            S("Useful cooling demand", Neg(Sum(x=>x.CoolingDemand)), unit),
        };
        var coolingResidual = new double[12];
        for (var month = 0; month < 12; month++)
            coolingResidual[month] = -coolingSeries.Sum(series => month < series.Values.Count ? series.Values[month] : 0.0);
        var coolingVisible = coolingSeries
            .Append(S("Cooling utilization / correction balance", coolingResidual, unit))
            .Where(x => x.Values.Any(v => Math.Abs(v) > 1e-12)).ToArray();
        var coolingNote = p.TransmissionSplitMethod + " Cooling remains a signed physical heat-removal view. The released B 8110 cooling utilization/correction policy is therefore exposed as an explicit reconciliation term rather than silently changing the sign semantics of useful cooling demand.";
        var coolingSnapshot = new EawChartSnapshot("Cooling Balance", "Monthly cooling heat balance", Months, coolingVisible, false, true, unit, coolingNote);
        return annual ? Annualize(coolingSnapshot, "Annual cooling heat balance") : coolingSnapshot;
    }

    private static EawChartSnapshot BuildGainsUtilization(EawCalculationResultData result, string zoneSelector, bool normalize, bool annual)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain physical-analysis utilization data. Re-run Complete Calculation with the Phase 6.13 Hotfix4 GHA.");
        var zones = SelectZones(p.Zones, zoneSelector);
        var area = zones.Sum(z => z.GrossFloorAreaSquareMetres);
        var scale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";

        var solarGross = new double[12];
        var internalGross = new double[12];
        var solarUtil = new double[12];
        var internalUtil = new double[12];
        var etaWeightedNumerator = new double[12];
        var etaWeightedDenominator = new double[12];
        foreach (var z in zones)
        {
            for (var m = 0; m < 12; m++)
            {
                var solar = m < z.SolarGainsHeating.Count ? Math.Max(0.0, z.SolarGainsHeating[m]) : 0.0;
                var internalGain = m < z.InternalGainsHeating.Count ? Math.Max(0.0, z.InternalGainsHeating[m]) : 0.0;
                var etaMonth = m < z.UtilizationFactorHeating.Count ? Math.Clamp(z.UtilizationFactorHeating[m], 0.0, 1.0) : 0.0;
                solarGross[m] += solar * scale;
                internalGross[m] += internalGain * scale;
                solarUtil[m] += solar * etaMonth * scale;
                internalUtil[m] += internalGain * etaMonth * scale;
                etaWeightedNumerator[m] += (solar + internalGain) * etaMonth;
                etaWeightedDenominator[m] += solar + internalGain;
            }
        }
        var utilized = Enumerable.Range(0,12).Select(m => solarUtil[m] + internalUtil[m]).ToArray();
        var gross = Enumerable.Range(0,12).Select(m => solarGross[m] + internalGross[m]).ToArray();
        var unutilized = Enumerable.Range(0,12).Select(m => Math.Max(0.0, gross[m] - utilized[m])).ToArray();
        var eta = Enumerable.Range(0,12).Select(m => etaWeightedDenominator[m] > 1e-12 ? etaWeightedNumerator[m] / etaWeightedDenominator[m] : 0.0).ToArray();

        if (annual)
        {
            var sg = solarGross.Sum();
            var ig = internalGross.Sum();
            var su = solarUtil.Sum();
            var iu = internalUtil.Sum();
            var ug = su + iu;
            var gg = sg + ig;
            var annualEta = etaWeightedDenominator.Sum() > 1e-12 ? etaWeightedNumerator.Sum() / etaWeightedDenominator.Sum() : 0.0;
            var visual = new EawGainsUtilizationVisualData(new[]{sg}, new[]{ig}, new[]{su}, new[]{iu}, new[]{annualEta});
            return new EawChartSnapshot(
                "Gains Utilization", normalize ? "Annual heating-gains utilization — specific" : "Annual heating-gains utilization",
                new[]{"Annual"}, new[]
                {
                    S("Solar gains (gross)", new[]{sg}, unit + "/a"),
                    S("Internal gains (gross)", new[]{ig}, unit + "/a"),
                    S("Utilized gains", new[]{ug}, unit + "/a"),
                    S("Unutilized gains", new[]{Math.Max(0.0,gg-ug)}, unit + "/a"),
                    new EawChartSeriesData("Utilization factor η", "-", new[]{annualEta}, annualEta),
                }, false, true, unit + "/a",
                "Gross solar and internal gains are stacked as source envelopes. Solid fill is the part utilized with the exact B 8110 heating utilization factor eta_h; hatched remainder is unutilized. Annual eta is gain-energy-weighted, not an arithmetic mean of monthly factors.",
                IsGainsUtilizationDiagram: true, GainsUtilizationVisual: visual);
        }

        var monthlyVisual = new EawGainsUtilizationVisualData(solarGross, internalGross, solarUtil, internalUtil, eta);
        var weightedAnnualEta = etaWeightedDenominator.Sum() > 1e-12 ? etaWeightedNumerator.Sum() / etaWeightedDenominator.Sum() : 0.0;
        return new EawChartSnapshot(
            "Gains Utilization", normalize ? "Monthly heating-gains utilization — specific" : "Monthly heating-gains utilization",
            Months, new[]
            {
                S("Solar gains (gross)", solarGross, unit),
                S("Internal gains (gross)", internalGross, unit),
                S("Utilized gains", utilized, unit),
                S("Unutilized gains", unutilized, unit),
                new EawChartSeriesData("Utilization factor η", "-", eta, weightedAnnualEta),
            }, false, true, unit,
            $"Gross solar and internal gains are stacked. Solid fill = utilized; hatched = unutilized; outer source outlines = gross. eta_h is shown for every month. Gain-weighted annual eta={weightedAnnualEta:0.###}. Thermal mass affects this factor through the B 8110 time constant; it does not change gross solar/internal gains themselves.",
            IsGainsUtilizationDiagram: true, GainsUtilizationVisual: monthlyVisual);
    }

    private static EawChartSnapshot BuildElectricityBalance(EawScenarioResultData scenario, bool normalize, bool annual)
    {
        var rows = scenario.CarrierLedger
            .Where(x => !x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity)
            .ToArray();
        var scale = normalize && scenario.GrossFloorAreaSquareMetres > 0.0 ? 1.0 / scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";
        EawChartSeriesData G(string name, params H5050EnergyUse[] uses) => ScaleSeries(GroupUses(rows, name, uses), scale, unit);
        var series = new List<EawChartSeriesData>
        {
            G("Heating", H5050EnergyUse.SpaceHeating),
            G("Cooling", H5050EnergyUse.Cooling),
            G("Domestic hot water", H5050EnergyUse.DomesticHotWater),
            G("Appliances / operational electricity", H5050EnergyUse.HouseholdElectricity, H5050EnergyUse.OperationalElectricity),
            G("Lighting", H5050EnergyUse.Lighting),
            G("Mechanical ventilation motors", H5050EnergyUse.Ventilation),
            G("Heating/DHW system auxiliaries", H5050EnergyUse.HeatingAuxiliary),
            G("Humidification", H5050EnergyUse.Humidification),
        };
        var pv = GetPvGenerationValues(scenario);
        if (pv.Any(x => Math.Abs(x) > 1e-12))
            series.Add(new EawChartSeriesData("PV generation", unit, pv.Select(x => -x * scale).ToArray()));
        var visible = series.Where(x => x.Values.Any(v => Math.Abs(v) > 1e-12)).ToArray();
        string gridNote = scenario.Metrics.TryGetValue("GridElectricityImport", out var grid)
            ? $"Grid import: {grid.Values.Sum() * scale:0.##} {unit}{(annual ? string.Empty : "/a")}."
            : "Grid import metric is not materialized in this scenario.";
        var snapshot = new EawChartSnapshot("Electricity Balance", normalize ? "Monthly electricity balance — specific" : "Monthly electricity balance", Months, visible, false, true, unit,
            "Only final-energy ledger rows carried by electricity are included, so electric heating/cooling/DHW already reflect generator efficiency or heat-pump COP. PV gross generation is shown below zero and can offset electricity only. " + gridNote);
        return annual ? Annualize(snapshot, normalize ? "Annual electricity balance — specific" : "Annual electricity balance") : snapshot;
    }

    private static bool HasPhysicalPvFlows(EawScenarioResultData s) =>
        new[]{"PVGeneration","PVSelfConsumed","PVTechnicalExport","GridElectricityImport","BatteryChargeTechnical","BatteryDischargeTechnical"}.All(s.Metrics.ContainsKey);

    private static EawChartSnapshot BuildReportedPv(EawScenarioResultData scenario,bool normalize,bool annual)
    {
        var scale=normalize && scenario.GrossFloorAreaSquareMetres>0 ? 1.0/scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit=normalize ? "kWh/m²" : "kWh";
        var defs=new[]{("PVGross","PV gross (assessment)"),("PVCoverable","PV-coverable demand (assessment)"),("PVNet","PV net credit (assessment)"),("PVExport","PV export (assessment)")};
        var series=defs.Where(d=>scenario.Metrics.ContainsKey(d.Item1)).Select(d=>S(d.Item2,scenario.Metrics[d.Item1].Values.Select(v=>v*scale).ToArray(),unit)).ToArray();
        var snapshot=new EawChartSnapshot("Reported PV Indicators","PV assessment indicators (limited)",Months,series,false,false,unit,"SCOPED_PV_INDICATORS: Only reported assessment metrics are shown. Physical PV/self-consumption/grid/battery dispatch is unavailable; no synthetic flows, zero placeholders or SCR/SSR are generated.");
        return annual?Annualize(snapshot,"Annual PV assessment indicators (limited)") with {IsStacked=false}:snapshot;
    }

    private static EawChartSnapshot BuildReportedEnvironment(EawScenarioResultData scenario,bool normalize,bool annual)
    {
        var scale=normalize && scenario.GrossFloorAreaSquareMetres>0 ? 1.0/scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit=normalize ? "kWh/m²" : "kWh";
        var carbon=normalize ? "kgCO₂e/m²" : "kgCO₂e";
        var defs=new[]{("PEBnr","Primary non-renewable",unit),("PEBr","Primary renewable",unit),("CO2eq","CO₂e (assessment)",carbon)};
        var series=defs.Where(d=>scenario.Metrics.ContainsKey(d.Item1)).Select(d=>{var values=scenario.Metrics[d.Item1].Values;return S(d.Item2,annual?new[]{values.Sum()*scale}:values.Select(v=>v*scale).ToArray(),d.Item3+(annual?"/a":""));}).ToArray();
        return new EawChartSnapshot("Reported Environmental Indicators",annual?"Annual environmental assessment indicators":"Monthly environmental assessment indicators",annual?new[]{"Annual"}:Months,series,false,false,"mixed","SCOPED_ENVIRONMENT: H5050 assessment primary energy and CO₂e. Physical PV dispatch and derived offsets/ratios are not available and are omitted.",IsEnvironmentalDashboard:true);
    }

    private static EawChartSnapshot BuildPvFlows(EawScenarioResultData scenario, bool normalize, bool annual)
    {
        var area = scenario.GrossFloorAreaSquareMetres;
        var scale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var unit = normalize ? "kWh/m²" : "kWh";
        var pvGeneration = MetricValues(scenario, "PVGeneration");
        if (!pvGeneration.Any(x => Math.Abs(x) > 1e-12)) pvGeneration = GetPvGenerationValues(scenario);
        var pvDirect = MetricValues(scenario, "PVSelfConsumed");
        var pvGridOut = MetricValues(scenario, "PVTechnicalExport");
        var gridImport = MetricValues(scenario, "GridElectricityImport");
        var batteryCharge = MetricValues(scenario, "BatteryChargeTechnical");
        var batteryDischarge = MetricValues(scenario, "BatteryDischargeTechnical");
        var batteryLoss = MetricValues(scenario, "BatteryLossTechnical");
        var buildingDemand = Enumerable.Range(0, 12)
            .Select(i => Math.Max(0.0, pvDirect[i] + batteryDischarge[i] + gridImport[i]))
            .ToArray();
        // Close the PV-side physical partition explicitly. Battery conversion loss is NOT an
        // additional PV-generation slice: it is already contained in gross battery charge and
        // occurs later in the storage path. Any remaining generation is curtailment/unallocated
        // technical energy rather than a fictitious battery loss.
        var pvUnallocated = Enumerable.Range(0, 12)
            .Select(i => Math.Max(0.0, pvGeneration[i] - pvDirect[i] - batteryCharge[i] - pvGridOut[i]))
            .ToArray();

        double[] Values(IReadOnlyList<double> x, bool negative = false) => x.Select(v => (negative ? -v : v) * scale).ToArray();
        IReadOnlyList<string> categories;
        EawChartSeriesData[] series;
        if (annual)
        {
            categories = new[] { "Annual" };
            double A(IReadOnlyList<double> x) => x.Sum() * scale;
            series = new[]
            {
                S("Building electricity demand (outline)", new[]{ A(buildingDemand) }, unit + "/a"),
                S("Grid import", new[]{ A(gridImport) }, unit + "/a"),
                S("PV direct to building", new[]{ A(pvDirect) }, unit + "/a"),
                S("Battery discharge to building", new[]{ A(batteryDischarge) }, unit + "/a"),
                S("PV generation (outline)", new[]{ -A(pvGeneration) }, unit + "/a"),
                S("PV direct self-consumption", new[]{ -A(pvDirect) }, unit + "/a"),
                S("PV charged to battery", new[]{ -A(batteryCharge) }, unit + "/a"),
                S("PV grid out", new[]{ -A(pvGridOut) }, unit + "/a"),
                S("PV curtailed / unallocated", new[]{ -A(pvUnallocated) }, unit + "/a"),
            };
        }
        else
        {
            categories = Months;
            series = new[]
            {
                S("Building electricity demand (outline)", Values(buildingDemand), unit),
                S("Grid import", Values(gridImport), unit),
                S("PV direct to building", Values(pvDirect), unit),
                S("Battery discharge to building", Values(batteryDischarge), unit),
                S("PV generation (outline)", Values(pvGeneration, true), unit),
                S("PV direct self-consumption", Values(pvDirect, true), unit),
                S("PV charged to battery", Values(batteryCharge, true), unit),
                S("PV grid out", Values(pvGridOut, true), unit),
                S("PV curtailed / unallocated", Values(pvUnallocated, true), unit),
            };
        }

        var annualGeneration = pvGeneration.Sum();
        var annualSelfAtPvSide = pvDirect.Sum() + batteryCharge.Sum();
        var annualSelfAtLoadSide = pvDirect.Sum() + batteryDischarge.Sum();
        var annualDemand = buildingDemand.Sum();
        var scr = annualGeneration > 1e-12 ? Math.Clamp(100.0 * annualSelfAtPvSide / annualGeneration, 0.0, 100.0) : 0.0;
        var ssr = annualDemand > 1e-12 ? Math.Clamp(100.0 * annualSelfAtLoadSide / annualDemand, 0.0, 100.0) : 0.0;
        var hasBattery = MetricValues(scenario, "BatteryUsableCapacity").Any(x => x > 1e-12);
        var batteryDispatchAvailable = batteryCharge.Any(x => x > 1e-12) || batteryDischarge.Any(x => x > 1e-12);
        var batteryNote = hasBattery
            ? batteryDispatchAvailable
                ? $" Battery charge/discharge are shown; storage conversion loss is {batteryLoss.Sum() * scale:0.##} {unit} and is not double-counted as an extra PV-generation slice."
                : " A battery capacity is declared by advanced/manual authoring, but AT2025/monthly result data do not provide a source-closed sub-monthly battery dispatch; no fictitious storage benefit is drawn."
            : string.Empty;
        return new EawChartSnapshot(
            "PV Flows", normalize ? (annual ? "Annual PV utilization — specific" : "Monthly PV utilization — specific") : (annual ? "Annual PV utilization" : "Monthly PV utilization"),
            categories, series, false, true, annual ? unit + "/a" : unit,
            $"Positive outline = building electricity demand; only grid import is filled, while direct PV/battery coverage remains white. Negative outline = gross PV generation; direct self-use, battery charging, grid export and curtailment/unallocated energy form a closed physical partition. SCR={scr:0.#}% (self-consumption ratio); SSR={ssr:0.#}% (self-sufficiency ratio).{batteryNote}",
            IsPvFlowDiagram: true);
    }

    private static EawChartSnapshot BuildEnvironmentalIndicators(EawScenarioResultData scenario, bool normalize, bool annual)
    {
        var area = scenario.GrossFloorAreaSquareMetres;
        var energyScale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var carbonScale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var energyUnit = normalize ? "kWh/m²" : "kWh";
        var carbonUnit = normalize ? "kgCO₂e/m²" : "kgCO₂e";
        var peNon = MetricValues(scenario, "PEBnr");
        var peRen = MetricValues(scenario, "PEBr");
        var technicalCo2 = MetricValues(scenario, "CO2eqTechnical");
        if (!technicalCo2.Any(x => Math.Abs(x) > 1e-12)) technicalCo2 = MetricValues(scenario, "CO2eq");
        var pvSelf = MetricValues(scenario, "PVSelfConsumed");
        var batteryCharge = MetricValues(scenario, "BatteryChargeTechnical");
        var batteryDischarge = MetricValues(scenario, "BatteryDischargeTechnical");
        var pvGeneration = MetricValues(scenario, "PVGeneration");
        if (!pvGeneration.Any(x => Math.Abs(x) > 1e-12)) pvGeneration = GetPvGenerationValues(scenario);
        var gridImport = MetricValues(scenario, "GridElectricityImport");
        var demand = Enumerable.Range(0, 12).Select(i => pvSelf[i] + batteryDischarge[i] + gridImport[i]).ToArray();
        var electricityCo2 = H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity).CarbonDioxideEquivalentGramsPerKilowattHour / 1000.0;
        var pvAvoidedCo2 = Enumerable.Range(0, 12).Select(i => Math.Max(0.0, pvSelf[i] + batteryDischarge[i]) * electricityCo2).ToArray();
        var scrMonthly = Enumerable.Range(0, 12).Select(i => pvGeneration[i] > 1e-12
            ? Math.Clamp(100.0 * (pvSelf[i] + batteryCharge[i]) / pvGeneration[i], 0.0, 100.0)
            : 0.0).ToArray();
        var ssrMonthly = Enumerable.Range(0, 12).Select(i => demand[i] > 1e-12
            ? Math.Clamp(100.0 * (pvSelf[i] + batteryDischarge[i]) / demand[i], 0.0, 100.0)
            : 0.0).ToArray();

        IReadOnlyList<string> categories;
        EawChartSeriesData[] series;
        if (annual)
        {
            categories = new[] { "Annual" };
            var annualGeneration = pvGeneration.Sum();
            var annualSelfPvSide = pvSelf.Sum() + batteryCharge.Sum();
            var annualSelfLoadSide = pvSelf.Sum() + batteryDischarge.Sum();
            var annualDemand = demand.Sum();
            series = new[]
            {
                S("Primary non-renewable", new[]{peNon.Sum() * energyScale}, energyUnit + "/a"),
                S("Primary renewable", new[]{peRen.Sum() * energyScale}, energyUnit + "/a"),
                S("CO₂e uncompensated", new[]{technicalCo2.Sum() * carbonScale}, carbonUnit + "/a"),
                S("CO₂e offset by PV", new[]{pvAvoidedCo2.Sum() * carbonScale}, carbonUnit + "/a"),
                S("PV SCR — Self-consumption ratio", new[]{annualGeneration > 1e-12 ? Math.Clamp(100.0 * annualSelfPvSide / annualGeneration, 0.0, 100.0) : 0.0}, "%"),
                S("PV SSR — Self-sufficiency ratio", new[]{annualDemand > 1e-12 ? Math.Clamp(100.0 * annualSelfLoadSide / annualDemand, 0.0, 100.0) : 0.0}, "%"),
            };
        }
        else
        {
            categories = Months;
            series = new[]
            {
                S("Primary non-renewable", peNon.Select(x => x * energyScale).ToArray(), energyUnit),
                S("Primary renewable", peRen.Select(x => x * energyScale).ToArray(), energyUnit),
                S("CO₂e uncompensated", technicalCo2.Select(x => x * carbonScale).ToArray(), carbonUnit),
                S("CO₂e offset by PV", pvAvoidedCo2.Select(x => x * carbonScale).ToArray(), carbonUnit),
                S("PV SCR — Self-consumption ratio", scrMonthly, "%"),
                S("PV SSR — Self-sufficiency ratio", ssrMonthly, "%"),
            };
        }
        return new EawChartSnapshot(
            "Environmental Indicators",
            annual ? "Annual environmental and PV indicators" : "Monthly environmental and PV indicators",
            categories, series, false, false, "mixed",
            "Primary energy is the normative H 5050 split. Uncompensated CO₂e is the physical technical operational indicator when available; PV avoided CO₂e is on-site PV electricity serving building demand multiplied by the released OIB electricity CO₂e factor. SCR = self-consumption ratio; SSR = self-sufficiency ratio. Both are bounded to 0…100%.",
            IsEnvironmentalDashboard: true);
    }

    private static EawChartSnapshot BuildSummaryIndicators(EawScenarioResultData scenario,bool sourceClosed)
    {
        var series=new List<EawChartSeriesData>();var unavailable=new List<string>();
        void Add(string id,string label,string unit)
        {
            var value=H5050ProductionReporting.Specific(scenario,id);
            if(value is {} v && double.IsFinite(v))series.Add(S(label,new[]{v},unit));else unavailable.Add(id);
        }
        Add("HWB","HWB — Heating demand / Heizwärmebedarf","kWh/(m²·a)");
        Add("KB","KB — Cooling demand / Kühlbedarf","kWh/(m²·a)");
        Add("HEB","HEB — Heating energy demand / Heizenergiebedarf","kWh/(m²·a)");
        Add("HTEB","HTEB — Heating technology demand / Heiztechnikenergiebedarf","kWh/(m²·a)");
        Add("KEB","KEB — Cooling energy demand / Kühlenergiebedarf","kWh/(m²·a)");
        Add("KTEB","KTEB — Cooling technology demand / Kühltechnikenergiebedarf","kWh/(m²·a)");
        Add("BelEB","BelEB — Lighting energy demand / Beleuchtungsenergiebedarf","kWh/(m²·a)");
        Add("BefEB","BefEB — Humidification energy demand / Befeuchtungsenergiebedarf","kWh/(m²·a)");
        Add("EEB","EEB — Final energy demand / Endenergiebedarf","kWh/(m²·a)");
        Add("PEB","PEB — Primary energy demand / Primärenergiebedarf","kWh/(m²·a)");
        Add("PEBnr","PEBnr — Non-renewable primary energy / nicht erneuerbare Primärenergie","kWh/(m²·a)");
        Add("PEBr","PEBr — Renewable primary energy / erneuerbare Primärenergie","kWh/(m²·a)");
        Add("CO2eq","CO₂e — CO₂-equivalent emissions / CO₂-Äquivalent","kg/(m²·a)");
        Add("PVExport","PV export (legal)","kWh/(m²·a)");
        Add("PVGeneration","PV generation","kWh/(m²·a)");
        Add("PVSelfConsumed","PV self-consumed","kWh/(m²·a)");
        Add("PVTechnicalExport","PV grid out (technical)","kWh/(m²·a)");
        Add("GridElectricityImport","Grid electricity import","kWh/(m²·a)");
        double? Annual(string key)=>scenario.Metrics.TryGetValue(key,out var v)&&double.IsFinite(v.Annual)?v.Annual:null;
        var pv=Annual("PVGeneration");var self=Annual("PVSelfConsumed");var charge=Annual("BatteryChargeTechnical");
        var discharge=Annual("BatteryDischargeTechnical");var grid=Annual("GridElectricityImport");
        if(pv is >0 && self is {} ss && charge is {} cc)series.Add(S("PV SCR — Self-consumption ratio",new[]{Math.Clamp(100*(ss+cc)/pv.Value,0,100)},"%"));else unavailable.Add("PV SCR");
        if(self is {} s && discharge is {} d && grid is {} g && s+d+g>0)series.Add(S("PV SSR — Self-sufficiency ratio",new[]{Math.Clamp(100*(s+d)/(s+d+g),0,100)},"%"));else unavailable.Add("PV SSR");
        Add("CO2eqTechnical","Technical CO₂e","kg/(m²·a)");
        if(sourceClosed && scenario.RequirementChecks.Count>0)series.Add(S("Compliant",new[]{scenario.AutomaticCompliance?1.0:0.0},"bool"));else unavailable.Add("Compliance not evaluated");
        return new EawChartSnapshot("Summary Indicators",$"{scenario.ScenarioId} — summary indicators",new[]{"Annual"},series,false,false,"mixed",
            "Annual values use the H5050 Results projection. Unavailable (not zero): "+string.Join(", ",unavailable)+". "+scenario.CompletenessNote,IsSummaryDashboard:true);
    }

    private static double[] MetricValues(EawScenarioResultData scenario, string id)
    {
        if (!scenario.Metrics.TryGetValue(id, out var metric)) return new double[12];
        return metric.Values.Take(12).Concat(Enumerable.Repeat(0.0, 12)).Take(12).ToArray();
    }

    private static double[] GetPvGenerationValues(EawScenarioResultData scenario)
    {
        if (scenario.Metrics.TryGetValue("PVGeneration", out var metric) && metric.Values.Any(x => Math.Abs(x) > 1e-12))
            return metric.Values.Take(12).Concat(Enumerable.Repeat(0.0, 12)).Take(12).ToArray();
        var technical = scenario.CarrierLedger.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && x.Use == H5050EnergyUse.PhotovoltaicTechnicalGeneration).ToArray();
        if (technical.Length > 0) return SumSeries(technical.Select(x => x.Values));
        var legalUses = new HashSet<H5050EnergyUse>
        {
            H5050EnergyUse.PhotovoltaicGeneration, H5050EnergyUse.PhotovoltaicSolargebotGeneration,
            H5050EnergyUse.PhotovoltaicCompensationGeneration, H5050EnergyUse.PhotovoltaicOptimizationGeneration
        };
        return SumSeries(scenario.CarrierLedger.Where(x => x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity && legalUses.Contains(x.Use)).Select(x => x.Values));
    }

    private static EawChartSnapshot Annualize(EawChartSnapshot monthly, string title)
    {
        var unit = monthly.Unit.EndsWith("/a", StringComparison.Ordinal) ? monthly.Unit : monthly.Unit + "/a";
        EawChartSeriesData AnnualSeries(EawChartSeriesData x)=>new(x.Name,unit,new[]{x.Values.Sum()});
        var series = monthly.Series.Select(AnnualSeries).ToArray();
        EawSystemFlowVisualData? systemVisual = null;
        if (monthly.SystemFlowVisual is not null)
        {
            var validRatios = monthly.SystemFlowVisual.ConversionRatio.Where(x => x.HasValue).Select(x => x!.Value).ToArray();
            double? annualRatio = validRatios.Length == 0 ? null : validRatios.Average();
            string? annualConversionLabel = null;
            if (annualRatio.HasValue)
            {
                var prefixes = monthly.SystemFlowVisual.ConversionLabel
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x!.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries)[0])
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (prefixes.Length == 1)
                    annualConversionLabel = $"{prefixes[0]} {annualRatio.Value:0.00}";
            }

            systemVisual = new EawSystemFlowVisualData(
                monthly.SystemFlowVisual.Service,
                monthly.SystemFlowVisual.NeedSideSegments.Select(AnnualSeries).ToArray(),
                monthly.SystemFlowVisual.FinalEnergySegments.Select(AnnualSeries).ToArray(),
                new[]{monthly.SystemFlowVisual.NeedSideTotal.Sum()},
                new[]{monthly.SystemFlowVisual.FinalEnergyTotal.Sum()},
                new[]{monthly.SystemFlowVisual.ReconciledLedgerTotal.Sum()},
                new[]{monthly.SystemFlowVisual.ReconciliationResidual.Sum()},
                new double?[]{annualRatio},
                new string?[]{annualConversionLabel});
        }
        return new EawChartSnapshot(monthly.ChartType + " Annual", title, new[] { "Annual" }, series, false, monthly.IsSystemFlowDiagram?false:true, unit, monthly.Note,
            IsSystemFlowDiagram:monthly.IsSystemFlowDiagram,SystemFlowVisual:systemVisual);
    }

    private static EawChartSnapshot BuildOrientationRose(EawCalculationResultData result, bool normalize)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain Phase 6.3 physical-analysis data.");
        var categories = p.OrientationBuckets.Select(x => x.Direction).ToArray();
        var facadeArea = p.OrientationBuckets.Sum(x => x.OpaqueAreaSquareMetres + x.TransparentAreaSquareMetres);
        var scale = normalize && facadeArea > 0.0 ? 100.0 / facadeArea : 1.0;
        var unit = normalize ? "%" : "m²";
        var opaque = S("Opaque constructions", p.OrientationBuckets.Select(x=>x.OpaqueAreaSquareMetres * scale).ToArray(), unit);
        var windows = S("Windows", p.OrientationBuckets.Select(x=>x.TransparentAreaSquareMetres * scale).ToArray(), unit);
        var windowArea = p.OrientationBuckets.Sum(x=>x.TransparentAreaSquareMetres);
        var opaqueArea = p.OrientationBuckets.Sum(x=>x.OpaqueAreaSquareMetres);
        var wwr = facadeArea > 0.0 ? 100.0 * windowArea / facadeArea : 0.0;
        var opaqueShare = facadeArea > 0.0 ? 100.0 * opaqueArea / facadeArea : 0.0;
        var summary = normalize
            ? $"Vertical facade={(facadeArea > 0.0 ? "100%" : "0%")}; opaque={opaqueShare:0.#}%; windows={wwr:0.#}%. Horizontal up={p.HorizontalUpAreaSquareMetres:0.#} m²; down={p.HorizontalDownAreaSquareMetres:0.#} m²."
            : $"Vertical facade={facadeArea:0.#} m²; opaque={opaqueArea:0.#} m²; windows={windowArea:0.#} m²; WWR={wwr:0.#}%. Horizontal up={p.HorizontalUpAreaSquareMetres:0.#} m²; down={p.HorizontalDownAreaSquareMetres:0.#} m².";
        return new EawChartSnapshot("Orientation Rose", normalize ? "Construction distribution by orientation — share" : "Construction distribution by orientation", categories, new[]{opaque,windows}, true, false, unit, summary);
    }

    private static EawChartSnapshot BuildZoneComparison(EawCalculationResultData result, bool normalize)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain Phase 6.3 physical-analysis data.");
        var categories = p.Zones.Select(x => x.ZoneName).ToArray();
        double V(EawZonePhysicalBalanceData z, IReadOnlyList<double> values) => normalize && z.GrossFloorAreaSquareMetres > 0 ? values.Sum()/z.GrossFloorAreaSquareMetres : values.Sum();
        var unit = normalize ? "kWh/(m²·a)" : "kWh/a";
        var h = S("Heating demand", p.Zones.Select(z=>V(z,z.HeatingDemand)).ToArray(), unit);
        var c = S("Cooling demand", p.Zones.Select(z=>V(z,z.CoolingDemand)).ToArray(), unit);
        return new EawChartSnapshot("Zone Comparison", normalize ? "Zone demand comparison — specific" : "Zone demand comparison", categories, new[]{h,c}, false, false, unit, "Each zone is the original stable BuildingCreator thermal zone; no whole-building redistribution is used.");
    }

    private static EawChartSnapshot BuildEnvelopeLoss(EawCalculationResultData result, string zoneSelector, bool normalize)
    {
        var p = result.PhysicalAnalysis ?? throw new InvalidOperationException("This result does not contain Phase 6.3 physical-analysis data.");
        var zones = SelectZones(p.Zones, zoneSelector);
        var area = zones.Sum(z => z.GrossFloorAreaSquareMetres);
        var scale = normalize && area > 0.0 ? 1.0 / area : 1.0;
        var unit = normalize ? "kWh/(m²·a)" : "kWh/a";
        double Annual(Func<EawZonePhysicalBalanceData,IReadOnlyList<double>> pick) => zones.Sum(z=>pick(z).Sum()) * scale;
        var categories = new[]{"Walls","Roofs","Ground / foundation","Floors over outdoor","Windows","Other opaque","Thermal bridges","Ventilation","Infiltration"};
        var values = new[]{Annual(z=>z.WallTransmissionHeating),Annual(z=>z.RoofTransmissionHeating),Annual(z=>z.GroundTransmissionHeating),Annual(z=>z.ExteriorFloorTransmissionHeating),Annual(z=>z.TransparentTransmissionHeating),Annual(z=>z.OtherOpaqueTransmissionHeating),Annual(z=>z.ThermalBridgeTransmissionHeating),Annual(z=>z.VentilationTransmissionHeating),Annual(z=>z.InfiltrationTransmissionHeating)};
        return new EawChartSnapshot("Envelope Loss", normalize ? "Annual heating heat-loss breakdown — specific" : "Annual heating heat-loss breakdown", categories, new[]{S("Heat transfer",values,unit)}, false, false, unit,
            p.TransmissionSplitMethod + " Ventilation is thermal heat transfer from the ventilation airflow only; explicitly additive infiltration is shown as its own category. Fan electricity is never mixed into Heat Loss. For natural-ventilation branches where infiltration is already embedded in the prescribed natural air-change rate, the separate infiltration category remains zero to avoid double counting.");
    }

    private static EawChartSnapshot BuildCarrierMix(EawScenarioResultData scenario, bool normalize)
    {
        var groups = scenario.CarrierLedger.Where(x=>!x.IsExport && x.Use is not H5050EnergyUse.OnSiteGeneration and not H5050EnergyUse.PhotovoltaicGeneration and not H5050EnergyUse.PhotovoltaicSolargebotGeneration and not H5050EnergyUse.PhotovoltaicCompensationGeneration and not H5050EnergyUse.PhotovoltaicOptimizationGeneration)
            .GroupBy(x=>x.Carrier).OrderBy(x=>x.Key.ToString(),StringComparer.Ordinal).ToArray();
        var scale = normalize && scenario.GrossFloorAreaSquareMetres > 0.0 ? 1.0 / scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit = normalize ? "kWh/(m²·a)" : "kWh/a";
        var categories = groups.Select(x=>CarrierLabel(x.Key)).ToArray();
        var values = groups.Select(g=>g.Sum(x=>x.Values.Sum()) * scale).ToArray();
        return new EawChartSnapshot("Carrier Mix", normalize ? "Annual final-energy carrier mix — specific" : "Annual final-energy carrier mix", categories, new[]{S("Final energy",values,unit)}, false, false, unit, "Values come directly from the H 5050 final-energy ledger.");
    }

    private static EawChartSnapshot BuildCarrierByService(EawScenarioResultData scenario, bool normalize)
    {
        var rows = scenario.CarrierLedger.Where(x => !x.IsExport && x.Use is not
            H5050EnergyUse.OnSiteGeneration and not H5050EnergyUse.PhotovoltaicGeneration and not
            H5050EnergyUse.PhotovoltaicSolargebotGeneration and not H5050EnergyUse.PhotovoltaicCompensationGeneration and not
            H5050EnergyUse.PhotovoltaicOptimizationGeneration and not H5050EnergyUse.PhotovoltaicTechnicalGeneration).ToArray();
        var carriers = rows.Select(x => x.Carrier).Distinct().OrderBy(x => x.ToString(), StringComparer.Ordinal).ToArray();
        var scale = normalize && scenario.GrossFloorAreaSquareMetres > 0.0 ? 1.0 / scenario.GrossFloorAreaSquareMetres : 1.0;
        var unit = normalize ? "kWh/(m²·a)" : "kWh/a";
        double[] ByCarrier(params H5050EnergyUse[] uses)
        {
            var set = uses.ToHashSet();
            return carriers.Select(c => rows.Where(x => x.Carrier == c && set.Contains(x.Use)).Sum(x => x.Values.Sum()) * scale).ToArray();
        }
        var series = new[]
        {
            S("Heating", ByCarrier(H5050EnergyUse.SpaceHeating), unit),
            S("Cooling", ByCarrier(H5050EnergyUse.Cooling), unit),
            S("Domestic hot water", ByCarrier(H5050EnergyUse.DomesticHotWater), unit),
            S("Appliances / operational electricity", ByCarrier(H5050EnergyUse.HouseholdElectricity, H5050EnergyUse.OperationalElectricity), unit),
            S("Lighting", ByCarrier(H5050EnergyUse.Lighting), unit),
            S("Mechanical ventilation motors", ByCarrier(H5050EnergyUse.Ventilation), unit),
            S("Heating/DHW system auxiliaries", ByCarrier(H5050EnergyUse.HeatingAuxiliary), unit),
            S("Humidification", ByCarrier(H5050EnergyUse.Humidification), unit),
        }.Where(x => x.Values.Any(v => Math.Abs(v) > 1e-12)).ToArray();
        return new EawChartSnapshot(
            "Carrier by Service", normalize ? "Annual final energy — carrier × service (specific)" : "Annual final energy — carrier × service",
            carriers.Select(CarrierLabel).ToArray(), series, false, true, unit,
            "Each carrier column is split by end-use service from the H 5050 final-energy ledger. This is the service-resolved counterpart of Energy Carrier Mix and already reflects generator efficiency/COP.");
    }

    private static double[] SumLedgerRows(IEnumerable<EawCarrierLedgerRowData> rows)
    {
        var values=new double[12];
        foreach(var row in rows) for(var i=0;i<Math.Min(12,row.Values.Count);i++) values[i]+=row.Values[i];
        return values;
    }

    private static EawChartSeriesData GroupUses(IReadOnlyList<EawCarrierLedgerRowData> rows, string name, params H5050EnergyUse[] uses)
    {
        var set = uses.ToHashSet();
        var values = new double[12];
        foreach (var row in rows.Where(x=>set.Contains(x.Use))) for (var i=0;i<Math.Min(12,row.Values.Count);i++) values[i]+=row.Values[i];
        return S(name,values);
    }

    private static IReadOnlyList<EawZonePhysicalBalanceData> SelectZones(IReadOnlyList<EawZonePhysicalBalanceData> zones, string selector)
    {
        if (string.IsNullOrWhiteSpace(selector) || string.Equals(selector,"All",StringComparison.OrdinalIgnoreCase)) return zones;
        if (int.TryParse(selector,out var i) && i>=0 && i<zones.Count) return new[]{zones[i]};
        var z = zones.FirstOrDefault(x=>string.Equals(x.ZoneId,selector,StringComparison.OrdinalIgnoreCase) || string.Equals(x.ZoneName,selector,StringComparison.OrdinalIgnoreCase));
        return z is null ? throw new ArgumentException($"Zone '{selector}' was not found. Use All, stable ZoneId, exact zone name or zero-based index.") : new[]{z};
    }

    private static double[] SumSeries(IEnumerable<IReadOnlyList<double>> series)
    {
        var r=new double[12]; foreach(var s in series) for(var i=0;i<Math.Min(12,s.Count);i++) r[i]+=s[i]; return r;
    }
    private static double[] Neg(IReadOnlyList<double> x)=>x.Select(v=>-v).ToArray();
    private static EawChartSeriesData ScaleSeries(EawChartSeriesData source,double scale,string unit)=>new(source.Name,unit,source.Values.Select(v=>v*scale).ToArray());
    private static EawChartSeriesData S(string name,IReadOnlyList<double> values,string unit="kWh")=>new(name,unit,values.ToArray());
    private static EawValueListItemSpec Item(string label,string value,bool selected)=>new(label,$"\"{value.Replace("\\","\\\\").Replace("\"","\\\"")}\"",selected);
    private static readonly string[] Months={"Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov","Dec"};
    private static string CarrierLabel(H5050EnergyCarrier c)=>c switch
    {
        H5050EnergyCarrier.Electricity=>"Electricity", H5050EnergyCarrier.GaseousFossil=>"Gas", H5050EnergyCarrier.LiquidFossil=>"Heating oil",
        H5050EnergyCarrier.SolidFossil=>"Solid fossil", H5050EnergyCarrier.SolidBiogenic=>"Biogenic solid", H5050EnergyCarrier.Hydrogen=>"Hydrogen",
        H5050EnergyCarrier.DistrictHeatRenewable=>"District heat — renewable", H5050EnergyCarrier.DistrictHeatNonRenewable=>"District heat — non-renewable",
        H5050EnergyCarrier.DistrictHeatChp=>"District heat — CHP", H5050EnergyCarrier.WasteHeat=>"Waste heat",
        H5050EnergyCarrier.DistrictCoolingUnrated=>"District cooling — physical kWh (H5050 factor HOLD)", _=>c.ToString()
    };

#if !GRASSHOPPER_STUBS
    private sealed class EnergyChartAttributes : GH_ComponentAttributes
    {
        private readonly Func<EawChartSnapshot> _get;
        private readonly Func<bool> _show;
        private RectangleF _component;
        private RectangleF _panel;
        public EnergyChartAttributes(IGH_Component owner, Func<EawChartSnapshot> get, Func<bool> show) : base(owner) { _get=get; _show=show; }
        protected override void Layout()
        {
            base.Layout(); _component=Bounds;
            if(!_show()){_panel=RectangleF.Empty;return;}
            var snapshot=_get();
            var panelHeight=snapshot.IsEnvironmentalDashboard?720:snapshot.IsSummaryDashboard?760:470;
            _panel=new RectangleF(_component.Right+24,_component.Top,820,panelHeight); Bounds=RectangleF.Union(_component,_panel);
        }
        protected override void Render(GH_Canvas canvas, Graphics g, GH_CanvasChannel channel)
        {
            var all=Bounds; Bounds=_component; base.Render(canvas,g,channel); Bounds=all;
            if(channel!=GH_CanvasChannel.Objects||_panel.IsEmpty)return;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using var bg=new SolidBrush(Color.FromArgb(250,251,252)); using var border=new Pen(Color.FromArgb(150,155,160));
            g.FillRectangle(bg,_panel); g.DrawRectangle(border,_panel.X,_panel.Y,_panel.Width,_panel.Height);
            var s=_get(); using var tf=new Font("Segoe UI",11f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel); using var f=new Font("Segoe UI",7.5f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel); using var brush=new SolidBrush(Color.FromArgb(35,40,45));
            g.DrawString(s.Title,tf,brush,_panel.X+16,_panel.Y+12);
            if(s.Series.Count==0){g.DrawString("No chart data",f,brush,_panel.X+16,_panel.Y+48);return;}
            if(s.IsEnvironmentalDashboard)
            {
                DrawEnvironmentalDashboard(g,_panel,s,f,brush);
                return;
            }
            if(s.IsSummaryDashboard)
            {
                DrawSummaryDashboard(g,_panel,s,f,brush);
                return;
            }
            if(s.IsPvFlowDiagram)
            {
                var pvLegendBottom=DrawPvLegend(g,s,f,brush,_panel.X+16,_panel.Y+40,_panel.Width-32);
                var pvPlotTop=Math.Max(_panel.Y+92,pvLegendBottom+10);
                var pvPlot=new RectangleF(_panel.X+92,pvPlotTop,_panel.Width-120,Math.Max(120,_panel.Bottom-88-pvPlotTop));
                g.DrawString(s.Unit,f,brush,pvPlot.Left,pvPlot.Top-22);
                DrawPvFlowDiagram(g,pvPlot,s,f,brush);
                g.DrawString(s.Note,f,brush,new RectangleF(_panel.X+18,pvPlot.Bottom+34,_panel.Width-36,46));
                return;
            }
            if(s.IsGainsUtilizationDiagram)
            {
                var gainsLegendBottom=DrawGainsUtilizationLegend(g,s,f,brush,_panel.X+16,_panel.Y+40,_panel.Width-32);
                var gainsPlotTop=Math.Max(_panel.Y+96,gainsLegendBottom+10);
                var gainsPlot=new RectangleF(_panel.X+92,gainsPlotTop,_panel.Width-120,Math.Max(120,_panel.Bottom-98-gainsPlotTop));
                g.DrawString(s.Unit,f,brush,gainsPlot.Left,gainsPlot.Top-22);
                DrawGainsUtilizationDiagram(g,gainsPlot,s,f,brush);
                g.DrawString(s.Note,f,brush,new RectangleF(_panel.X+18,gainsPlot.Bottom+36,_panel.Width-36,52));
                return;
            }
            if(s.IsSystemFlowDiagram && s.SystemFlowVisual is not null)
            {
                var chainLegendBottom=DrawSystemFlowLegend(g,s,f,brush,_panel.X+16,_panel.Y+40,_panel.Width-32);
                var chainPlotTop=Math.Max(_panel.Y+104,chainLegendBottom+10);
                var chainPlot=new RectangleF(_panel.X+92,chainPlotTop,_panel.Width-120,Math.Max(120,_panel.Bottom-108-chainPlotTop));
                g.DrawString(s.Unit,f,brush,chainPlot.Left,chainPlot.Top-22);
                DrawSystemFlowDiagram(g,chainPlot,s,f,brush);
                g.DrawString(s.Note,f,brush,new RectangleF(_panel.X+18,chainPlot.Bottom+38,_panel.Width-36,62));
                return;
            }

            var legendBottom=DrawLegend(g,s,f,brush,_panel.X+16,_panel.Y+40,_panel.Width-32);
            var plotTop=Math.Max(_panel.Y+92,legendBottom+12);
            var bottomReserve=s.IsRose?72:70;
            var plot=new RectangleF(_panel.X+92,plotTop,_panel.Width-120,Math.Max(120,_panel.Bottom-bottomReserve-plotTop));
            g.DrawString(s.Unit,f,brush,plot.Left,plot.Top-22);
            if(s.IsRose) DrawRose(g,plot,s,f,brush);
            else if(s.ChartType=="Thermal Temperatures") DrawLines(g,plot,s,f,brush);
            else DrawBars(g,plot,s,f,brush);
        }

        private static float DrawLegend(Graphics g,EawChartSnapshot s,Font f,Brush text,float left,float top,float width)
        {
            if(s.Series.Count<=1 && s.ChartType is "Envelope Loss" or "Carrier Mix") return top;
            var x=left; var y=top; const float swatch=10f; const float row=16f;
            for(var j=0;j<s.Series.Count;j++)
            {
                var label=s.Series[j].Name;
                var labelWidth=g.MeasureString(label,f).Width;
                var itemWidth=swatch+6+labelWidth+18;
                if(x>left && x+itemWidth>left+width){x=left;y+=row;}
                FillSeriesRectangle(g, new RectangleF(x,y+1,swatch,swatch), label, ColorForSeries(label,j));
                g.DrawString(label,f,text,x+swatch+5,y-1);
                x+=itemWidth;
            }
            return y+row;
        }

        private static float DrawPvLegend(Graphics g,EawChartSnapshot s,Font f,Brush text,float left,float top,float width)
        {
            var entries = new[]
            {
                ("Demand outline", Color.FromArgb(75,80,85), true),
                ("Grid import", ColorForSeries("Grid import", 0), false),
                ("White demand gap = direct PV + battery discharge", Color.White, true),
                ("PV generation outline", Color.FromArgb(190,150,25), true),
                ("Direct PV self-consumption", ColorForSeries("PV direct self-consumption", 1), false),
                ("PV → battery", ColorForSeries("PV charged to battery", 2), false),
                ("PV grid out", ColorForSeries("PV grid out", 3), false),
                ("PV curtailed / unallocated", ColorForSeries("PV curtailed / unallocated", 4), false),
            };
            var x=left; var y=top; const float swatch=10f; const float row=16f;
            foreach(var entry in entries)
            {
                var labelWidth=g.MeasureString(entry.Item1,f).Width;
                var itemWidth=swatch+6+labelWidth+18;
                if(x>left && x+itemWidth>left+width){x=left;y+=row;}
                var rect=new RectangleF(x,y+1,swatch,swatch);
                if(entry.Item3)
                {
                    using var fill=new SolidBrush(Color.White); using var pen=new Pen(entry.Item2,1.2f);
                    g.FillRectangle(fill,rect); g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
                }
                else
                {
                    using var fill=new SolidBrush(entry.Item2); g.FillRectangle(fill,rect);
                }
                g.DrawString(entry.Item1,f,text,x+swatch+5,y-1); x+=itemWidth;
            }
            return y+row;
        }
        private static float DrawGainsUtilizationLegend(Graphics g,EawChartSnapshot s,Font f,Brush text,float left,float top,float width)
        {
            var entries = new[]
            {
                ("Solar gains gross outline", ColorForSeries("Solar gains (gross)",0), 0),
                ("Internal gains gross outline", ColorForSeries("Internal gains (gross)",1), 0),
                ("Solid = utilized", Color.FromArgb(105,145,115), 1),
                ("Hatched = unutilized", Color.FromArgb(165,165,165), 2),
                ("η = B 8110 utilization factor", Color.FromArgb(65,85,105), 3),
            };
            var x=left; var y=top; const float swatch=10f; const float row=16f;
            foreach(var entry in entries)
            {
                var labelWidth=g.MeasureString(entry.Item1,f).Width;
                var itemWidth=swatch+6+labelWidth+18;
                if(x>left && x+itemWidth>left+width){x=left;y+=row;}
                var rect=new RectangleF(x,y+1,swatch,swatch);
                if(entry.Item3==0)
                {
                    using var white=new SolidBrush(Color.White); using var pen=new Pen(entry.Item2,1.4f);
                    g.FillRectangle(white,rect); g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
                }
                else if(entry.Item3==2)
                {
                    using var hatch=new HatchBrush(HatchStyle.ForwardDiagonal,Color.FromArgb(95,95,95),Color.White);
                    using var pen=new Pen(Color.FromArgb(135,135,135)); g.FillRectangle(hatch,rect); g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
                }
                else if(entry.Item3==3)
                {
                    using var pen=new Pen(entry.Item2,1.4f); g.DrawLine(pen,rect.Left,rect.Top+rect.Height/2,rect.Right,rect.Top+rect.Height/2);
                }
                else
                {
                    using var fill=new SolidBrush(entry.Item2); g.FillRectangle(fill,rect);
                }
                g.DrawString(entry.Item1,f,text,x+swatch+5,y-1); x+=itemWidth;
            }
            return y+row;
        }

        private static void DrawGainsUtilizationDiagram(Graphics g, RectangleF plot, EawChartSnapshot s, Font f, Brush text)
        {
            var v=s.GainsUtilizationVisual;
            if(v is null){DrawBars(g,plot,s,f,text);return;}
            var n=Math.Max(1,s.Categories.Count);
            var grossTotals=Enumerable.Range(0,n).Select(i =>
                (i<v.SolarGross.Count?v.SolarGross[i]:0.0)+(i<v.InternalGross.Count?v.InternalGross[i]:0.0)).ToArray();
            var rawMax=Math.Max(1e-9,grossTotals.DefaultIfEmpty(0.0).Max());
            var axisRange=NiceAxis(0.0,rawMax,5); var max=axisRange.Max; var step=axisRange.Step;
            using var gridPen=new Pen(Color.FromArgb(225,228,231)); using var axis=new Pen(Color.FromArgb(115,120,125),1.2f);
            for(var value=0.0;value<=max+step*0.25;value+=step)
            {
                var y=plot.Bottom-(float)(value/max*plot.Height); g.DrawLine(gridPen,plot.Left,y,plot.Right,y);
                var label=FormatAxisValue(value,step); var size=g.MeasureString(label,f); g.DrawString(label,f,text,plot.Left-size.Width-8,y-size.Height/2);
            }
            g.DrawLine(axis,plot.Left,plot.Top,plot.Left,plot.Bottom); g.DrawLine(axis,plot.Left,plot.Bottom,plot.Right,plot.Bottom);
            var categoryWidth=plot.Width/n; var barWidth=Math.Max(7f,categoryWidth*0.58f);
            var solarColor=ColorForSeries("Solar gains (gross)",0); var internalColor=ColorForSeries("Internal gains (gross)",1);
            float Y(double value)=>plot.Bottom-(float)(value/max*plot.Height);
            for(var i=0;i<n;i++)
            {
                var sg=i<v.SolarGross.Count?Math.Max(0.0,v.SolarGross[i]):0.0;
                var ig=i<v.InternalGross.Count?Math.Max(0.0,v.InternalGross[i]):0.0;
                var su=i<v.SolarUtilized.Count?Math.Clamp(v.SolarUtilized[i],0.0,sg):0.0;
                var iu=i<v.InternalUtilized.Count?Math.Clamp(v.InternalUtilized[i],0.0,ig):0.0;
                var eta=i<v.UtilizationFactor.Count?Math.Clamp(v.UtilizationFactor[i],0.0,1.0):0.0;
                var x=plot.Left+(i+.5f)*categoryWidth-barWidth/2f;
                DrawSourceSegment(0.0,sg,su,solarColor);
                DrawSourceSegment(sg,ig,iu,internalColor);
                var total=sg+ig;
                if(total>1e-12)
                {
                    var etaLabel=$"η={eta:0.00}"; using var etaFont=new Font(f.FontFamily,Math.Max(6.0f,f.Size),FontStyle.Bold,GraphicsUnit.Pixel);
                    var size=g.MeasureString(etaLabel,etaFont); g.DrawString(etaLabel,etaFont,text,x+(barWidth-size.Width)/2f,Y(total)-size.Height-3f);
                }
                DrawCategoryLabel(g,s.Categories[i],f,text,plot.Left+(i+.5f)*categoryWidth,plot.Bottom+6);

                void DrawSourceSegment(double baseValue,double grossValue,double utilizedValue,Color sourceColor)
                {
                    if(grossValue<=1e-12)return;
                    var bottom=Y(baseValue); var top=Y(baseValue+grossValue); var rect=new RectangleF(x,top,barWidth,Math.Max(1f,bottom-top));
                    using(var white=new SolidBrush(Color.White)) g.FillRectangle(white,rect);
                    if(utilizedValue>1e-12)
                    {
                        var utilTop=Y(baseValue+utilizedValue); var utilRect=new RectangleF(x,utilTop,barWidth,Math.Max(1f,bottom-utilTop));
                        using var fill=new SolidBrush(Color.FromArgb(215,sourceColor)); g.FillRectangle(fill,utilRect);
                    }
                    var unutilized=Math.Max(0.0,grossValue-utilizedValue);
                    if(unutilized>1e-12)
                    {
                        var hatchTop=Y(baseValue+grossValue); var hatchBottom=Y(baseValue+utilizedValue);
                        var hatchRect=new RectangleF(x,hatchTop,barWidth,Math.Max(1f,hatchBottom-hatchTop));
                        using var hatch=new HatchBrush(HatchStyle.ForwardDiagonal,Color.FromArgb(135,sourceColor),Color.White); g.FillRectangle(hatch,hatchRect);
                    }
                    using var outline=new Pen(sourceColor,1.6f); g.DrawRectangle(outline,rect.X,rect.Y,rect.Width,rect.Height);
                }
            }
        }

        private static void DrawEnvironmentalDashboard(Graphics g, RectangleF panel, EawChartSnapshot s, Font f, Brush text)
        {
            var left = panel.Left + 82f;
            var width = panel.Width - 108f;
            var top = panel.Top + 48f;
            var available = panel.Bottom - top - 20f;
            var rowHeight = Math.Max(155f, available / 3f);
            DrawEnvironmentalPanel(g, new RectangleF(left, top, width, rowHeight - 14f), s, f, text,
                "Primary energy", s.Series.Take(2).ToArray(), s.Series.FirstOrDefault()?.Unit ?? "kWh", true);
            DrawEnvironmentalPanel(g, new RectangleF(left, top + rowHeight, width, rowHeight - 14f), s, f, text,
                "CO₂e", s.Series.Skip(2).Take(2).ToArray(), s.Series.Skip(2).FirstOrDefault()?.Unit ?? "kgCO₂e", true);
            DrawEnvironmentalPanel(g, new RectangleF(left, top + 2f * rowHeight, width, rowHeight - 14f), s, f, text,
                "PV self-use ratios", s.Series.Skip(4).Take(2).ToArray(), "%", false);
        }

        private static void DrawEnvironmentalPanel(
            Graphics g, RectangleF rect, EawChartSnapshot parent, Font f, Brush text,
            string title, IReadOnlyList<EawChartSeriesData> series, string unit, bool stacked)
        {
            using var titleFont = new Font("Segoe UI",8f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel);
            g.DrawString(title, titleFont, text, rect.Left, rect.Top);
            if (series.Count == 0) return;
            var temp = new EawChartSnapshot(parent.ChartType, title, parent.Categories, series, false, stacked, unit, string.Empty);
            var legendBottom = DrawLegend(g, temp, f, text, rect.Left, rect.Top + 18f, rect.Width);
            var plot = new RectangleF(rect.Left, legendBottom + 10f, rect.Width, Math.Max(80f, rect.Bottom - legendBottom - 32f));
            g.DrawString(unit, f, text, plot.Left, plot.Top - 14f);
            DrawBars(g, plot, temp, f, text);
        }

        private static void DrawSummaryDashboard(Graphics g, RectangleF panel, EawChartSnapshot s, Font f, Brush text)
        {
            using var header = new Font("Segoe UI",8f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel);
            using var explanationFont = new Font("Segoe UI",7.2f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel);
            var rows = s.Series.ToArray();
            var colWidth = panel.Width - 36f;
            var rowHeight = 23f;
            var top = panel.Top + 50f;
            for (var i = 0; i < rows.Length; i++)
            {
                var x = panel.Left + 18f;
                var y = top + i * rowHeight;
                var series = rows[i];
                var value = series.Values.Count > 0 ? series.Values[0] : 0.0;
                var display = series.Name == "Compliant"
                    ? (value >= 0.5 ? "PASS" : "FAIL")
                    : $"{FormatDataLabel(value)} {series.Unit}";
                var size = g.MeasureString(display, header);
                var valueX = x + colWidth - size.Width;
                var nameRect = new RectangleF(x, y, Math.Max(80f, valueX - x - 12f), rowHeight - 2f);
                g.DrawString(series.Name, f, text, nameRect);
                g.DrawString(display, header, text, valueX, y);
                using var line = new Pen(Color.FromArgb(232, 234, 236));
                g.DrawLine(line, x, y + rowHeight - 3f, x + colWidth, y + rowHeight - 3f);
            }
            var noteTop = top + rows.Length * rowHeight + 10f;
            g.DrawString("How to read these indicators", header, text, panel.Left + 18f, noteTop);
            g.DrawString(s.Note, explanationFont, text,
                new RectangleF(panel.Left + 18f, noteTop + 20f, panel.Width - 36f, Math.Max(48f, panel.Bottom - noteTop - 32f)));
        }

        private static float DrawSystemFlowLegend(Graphics g,EawChartSnapshot s,Font f,Brush text,float left,float top,float width)
        {
            var v=s.SystemFlowVisual!;var x=left;var y=top;const float swatch=10f;const float row=16f;
            using var groupFont=new Font(f.FontFamily,f.Size,FontStyle.Bold,GraphicsUnit.Pixel);
            var legendColorIndex=0;
            DrawGroup("NEED / GENERATOR",v.NeedSideSegments);
            x=left;y+=row;
            DrawGroup("END ENERGY",v.FinalEnergySegments);
            var bottom=y+row;
            return bottom;

            void DrawGroup(string title,IReadOnlyList<EawChartSeriesData> rows)
            {
                var titleWidth=g.MeasureString(title,groupFont).Width+14;
                if(x>left&&x+titleWidth>left+width){x=left;y+=row;}
                g.DrawString(title,groupFont,text,x,y-1);x+=titleWidth;
                foreach(var segment in rows)
                {
                    var label=segment.Name;var itemWidth=swatch+6+g.MeasureString(label,f).Width+18;
                    if(x>left&&x+itemWidth>left+width){x=left;y+=row;}
                    FillSeriesRectangle(g,new RectangleF(x,y+1,swatch,swatch),label,ColorForSeries(label,legendColorIndex++));
                    g.DrawString(label,f,text,x+swatch+5,y-1);x+=itemWidth;
                }
            }
        }

        private static void DrawSystemFlowDiagram(Graphics g,RectangleF plot,EawChartSnapshot s,Font f,Brush text)
        {
            var v=s.SystemFlowVisual!;var n=Math.Max(1,s.Categories.Count);
            var cumulativeValues=new List<double>{0d};
            for(var i=0;i<n;i++)
            {
                var cursor=0d;
                foreach(var seg in v.NeedSideSegments)
                {
                    var value=i<seg.Values.Count?seg.Values[i]:0d;
                    cumulativeValues.Add(cursor);cursor+=value;cumulativeValues.Add(cursor);
                }
            }
            cumulativeValues.AddRange(v.NeedSideTotal);cumulativeValues.AddRange(v.FinalEnergyTotal);
            var rawMin=Math.Min(0d,cumulativeValues.DefaultIfEmpty(0d).Min());
            var rawMax=Math.Max(0d,cumulativeValues.DefaultIfEmpty(0d).Max());
            var axisRange=NiceAxis(rawMin,rawMax,5);var min=axisRange.Min;var max=axisRange.Max;var step=axisRange.Step;
            using var gridPen=new Pen(Color.FromArgb(225,228,231));using var axis=new Pen(Color.FromArgb(115,120,125),1.2f);
            for(var value=min;value<=max+step*.25;value+=step)
            {
                var y=plot.Bottom-(float)((value-min)/(max-min)*plot.Height);g.DrawLine(gridPen,plot.Left,y,plot.Right,y);
                var label=FormatAxisValue(value,step);var size=g.MeasureString(label,f);g.DrawString(label,f,text,plot.Left-size.Width-8,y-size.Height/2);
            }
            var zero=plot.Bottom-(float)((0-min)/(max-min)*plot.Height);g.DrawLine(axis,plot.Left,plot.Top,plot.Left,plot.Bottom);g.DrawLine(axis,plot.Left,zero,plot.Right,zero);
            var categoryWidth=plot.Width/n;var barWidth=Math.Max(6f,Math.Min(categoryWidth*.25f,22f));var gap=Math.Max(4f,categoryWidth*.08f);
            float Y(double value)=>plot.Bottom-(float)((value-min)/(max-min)*plot.Height);
            using var needOutline=new Pen(Color.FromArgb(45,50,55),1.5f);
            using var endOutline=new Pen(Color.FromArgb(25,30,35),1.8f);
            using var small=new Font(f.FontFamily,Math.Max(5.6f,f.Size-.4f),FontStyle.Bold,GraphicsUnit.Pixel);
            using var tiny=new Font(f.FontFamily,Math.Max(5.2f,f.Size-.8f),FontStyle.Regular,GraphicsUnit.Pixel);

            for(var i=0;i<n;i++)
            {
                var cx=plot.Left+(i+.5f)*categoryWidth;
                var needX=cx-gap/2f-barWidth;var endX=cx+gap/2f;
                var cursor=0d;
                for(var j=0;j<v.NeedSideSegments.Count;j++)
                {
                    var seg=v.NeedSideSegments[j];var value=i<seg.Values.Count?seg.Values[i]:0d;if(Math.Abs(value)<=1e-12)continue;
                    var next=cursor+value;var y1=Y(cursor);var y2=Y(next);var rect=new RectangleF(needX,Math.Min(y1,y2),barWidth,Math.Max(1f,Math.Abs(y2-y1)));
                    var color=ColorForSeries(seg.Name,j);FillSeriesRectangle(g,rect,seg.Name,color);DrawSegmentValue(g,rect,value,f,text,color);cursor=next;
                }
                var need=i<v.NeedSideTotal.Count?v.NeedSideTotal[i]:cursor;
                if(Math.Abs(need)>1e-12)
                {
                    var rect=new RectangleF(needX,Math.Min(Y(need),zero),barWidth,Math.Max(1f,Math.Abs(zero-Y(need))));
                    g.DrawRectangle(needOutline,rect.X,rect.Y,rect.Width,rect.Height);DrawOutlineValue(g,rect,need,f,text,true);
                }

                var endCursor=0d;
                for(var j=0;j<v.FinalEnergySegments.Count;j++)
                {
                    var seg=v.FinalEnergySegments[j];var value=i<seg.Values.Count?seg.Values[i]:0d;if(Math.Abs(value)<=1e-12)continue;
                    var next=endCursor+value;var y1=Y(endCursor);var y2=Y(next);var rect=new RectangleF(endX,Math.Min(y1,y2),barWidth,Math.Max(1f,Math.Abs(y2-y1)));
                    var color=ColorForSeries(seg.Name,j+v.NeedSideSegments.Count);FillSeriesRectangle(g,rect,seg.Name,color);DrawSegmentValue(g,rect,value,f,text,color);endCursor=next;
                }
                var end=i<v.FinalEnergyTotal.Count?v.FinalEnergyTotal[i]:endCursor;
                if(Math.Abs(end)>1e-12)
                {
                    var rect=new RectangleF(endX,Math.Min(Y(end),zero),barWidth,Math.Max(1f,Math.Abs(zero-Y(end))));
                    g.DrawRectangle(endOutline,rect.X,rect.Y,rect.Width,rect.Height);DrawOutlineValue(g,rect,end,f,text,true);
                }

                if(i<v.ConversionLabel.Count&&v.ConversionLabel[i] is { Length:>0 } label)
                {
                    var size=g.MeasureString(label,small);var top=Math.Min(Y(need),Y(end));var labelY=Math.Max(plot.Top,top-size.Height-3f);
                    using var bg=new SolidBrush(Color.FromArgb(235,250,251,252));g.FillRectangle(bg,cx-size.Width/2f-2,labelY-1,size.Width+4,size.Height+2);
                    g.DrawString(label,small,text,cx-size.Width/2f,labelY);
                }

                // Per-month "Need"/"End" captions caused collisions on a 12-month chart. The two
                // stacks are identified once in the legend; keep the x-axis exclusively for months.
                DrawCategoryLabel(g,s.Categories[i],f,text,cx,plot.Bottom+6f);
            }
        }

        private static void DrawPvFlowDiagram(Graphics g, RectangleF plot, EawChartSnapshot s, Font f, Brush text)
        {
            EawChartSeriesData? Series(string name) => s.Series.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.Ordinal));
            var demand = Series("Building electricity demand (outline)");
            var grid = Series("Grid import");
            var pvGeneration = Series("PV generation (outline)");
            var pvDirect = Series("PV direct self-consumption");
            var batteryCharge = Series("PV charged to battery");
            var pvGridOut = Series("PV grid out");
            var pvUnallocated = Series("PV curtailed / unallocated");
            if (demand is null || pvGeneration is null) { DrawBars(g, plot, s, f, text); return; }

            var n = Math.Max(1, s.Categories.Count);
            var rawMax = demand.Values.DefaultIfEmpty(0.0).Max();
            var rawMin = pvGeneration.Values.DefaultIfEmpty(0.0).Min();
            var axisRange = NiceAxis(Math.Min(0.0, rawMin), Math.Max(0.0, rawMax), 5);
            var min=axisRange.Min; var max=axisRange.Max; var step=axisRange.Step;
            using var gridPen=new Pen(Color.FromArgb(225,228,231));
            using var axis=new Pen(Color.FromArgb(115,120,125),1.2f);
            using var demandPen=new Pen(Color.FromArgb(75,80,85),1.6f);
            using var pvPen=new Pen(Color.FromArgb(190,150,25),1.6f);
            for(var value=min;value<=max+step*0.25;value+=step)
            {
                var y=plot.Bottom-(float)((value-min)/(max-min)*plot.Height);
                g.DrawLine(gridPen,plot.Left,y,plot.Right,y);
                var label=FormatAxisValue(value,step); var size=g.MeasureString(label,f);
                g.DrawString(label,f,text,plot.Left-size.Width-8,y-size.Height/2);
            }
            var zero=plot.Bottom-(float)((0-min)/(max-min)*plot.Height);
            g.DrawLine(axis,plot.Left,plot.Top,plot.Left,plot.Bottom);
            g.DrawLine(axis,plot.Left,zero,plot.Right,zero);

            var categoryWidth=plot.Width/n;
            var barWidth=Math.Max(5f,categoryWidth*0.58f);
            for(var i=0;i<n;i++)
            {
                var x=plot.Left+(i+.5f)*categoryWidth-barWidth/2f;
                var d=i<demand.Values.Count?Math.Max(0.0,demand.Values[i]):0.0;
                var gi=grid is not null && i<grid.Values.Count?Math.Max(0.0,grid.Values[i]):0.0;
                var pg=i<pvGeneration.Values.Count?Math.Min(0.0,pvGeneration.Values[i]):0.0;

                float Y(double v)=>plot.Bottom-(float)((v-min)/(max-min)*plot.Height);
                if(d>1e-12)
                {
                    var top=Y(d); var outline=new RectangleF(x,top,barWidth,Math.Max(1f,zero-top));
                    // Demand itself is deliberately white. Only grid import is coloured; the
                    // remaining white gap directly reads as PV/battery coverage.
                    using var white=new SolidBrush(Color.White); g.FillRectangle(white,outline);
                    if(gi>1e-12)
                    {
                        var gy=Y(Math.Min(d,gi));
                        var rect=new RectangleF(x,gy,barWidth,Math.Max(1f,zero-gy));
                        var gridColor=ColorForSeries("Grid import",0);
                        using var fill=new SolidBrush(gridColor); g.FillRectangle(fill,rect);
                        DrawSegmentValue(g,rect,gi,f,text,gridColor);
                    }
                    g.DrawRectangle(demandPen,outline.X,outline.Y,outline.Width,outline.Height);
                    DrawOutlineValue(g,outline,d,f,text,true);
                }
                if(pg<-1e-12)
                {
                    var bottom=Y(pg); var outline=new RectangleF(x,zero,barWidth,Math.Max(1f,bottom-zero));
                    using var white=new SolidBrush(Color.White); g.FillRectangle(white,outline);
                    var cursor=0.0;
                    foreach(var entry in new[]
                    {
                        (pvDirect, "PV direct self-consumption"),
                        (batteryCharge, "PV charged to battery"),
                        (pvGridOut, "PV grid out"),
                        (pvUnallocated, "PV curtailed / unallocated"),
                    })
                    {
                        var magnitude=entry.Item1 is not null && i<entry.Item1.Values.Count?Math.Abs(entry.Item1.Values[i]):0.0;
                        if(magnitude<=1e-12) continue;
                        var next=Math.Min(Math.Abs(pg),cursor+magnitude);
                        var y1=Y(-cursor); var y2=Y(-next);
                        var rect=new RectangleF(x,Math.Min(y1,y2),barWidth,Math.Max(1f,Math.Abs(y2-y1)));
                        var segmentColor=ColorForSeries(entry.Item2,1);
                        using var fill=new SolidBrush(segmentColor); g.FillRectangle(fill,rect);
                        DrawSegmentValue(g,rect,-magnitude,f,text,segmentColor);
                        cursor=next;
                    }
                    g.DrawRectangle(pvPen,outline.X,outline.Y,outline.Width,outline.Height);
                    DrawOutlineValue(g,outline,pg,f,text,false);
                }
                DrawCategoryLabel(g,s.Categories[i],f,text,plot.Left+(i+.5f)*categoryWidth,plot.Bottom+6);
            }
        }

        private static void DrawOutlineValue(Graphics g, RectangleF rect, double value, Font f, Brush text, bool above)
        {
            if(Math.Abs(value)<=1e-12) return;
            var label=FormatDataLabel(value); using var small=new Font(f.FontFamily,Math.Max(5.5f,f.Size-0.5f),FontStyle.Bold,GraphicsUnit.Pixel);
            var size=g.MeasureString(label,small); var x=rect.Left+(rect.Width-size.Width)/2f;
            var y=above?rect.Top-size.Height-1f:rect.Bottom+1f;
            g.DrawString(label,small,text,x,y);
        }

        private static void DrawLines(Graphics g,RectangleF plot,EawChartSnapshot s,Font f,Brush text)
        {
            var n=Math.Max(1,s.Categories.Count);
            var all=s.Series.SelectMany(x=>x.Values).Where(double.IsFinite).ToArray();
            var rawMin=all.Length==0?0d:all.Min();
            var rawMax=all.Length==0?1d:all.Max();
            if(Math.Abs(rawMax-rawMin)<1e-12){var p=Math.Max(1d,Math.Abs(rawMax)*0.05d);rawMin-=p;rawMax+=p;}
            else {var p=(rawMax-rawMin)*0.08d;rawMin-=p;rawMax+=p;}
            var axisRange=NiceFloatingAxis(rawMin,rawMax,5);
            var min=axisRange.Min;var max=axisRange.Max;var step=axisRange.Step;
            using var grid=new Pen(Color.FromArgb(225,228,231));
            using var axis=new Pen(Color.FromArgb(115,120,125),1.2f);
            for(var value=min;value<=max+step*0.25;value+=step)
            {
                var y=plot.Bottom-(float)((value-min)/(max-min)*plot.Height);
                g.DrawLine(grid,plot.Left,y,plot.Right,y);
                var label=FormatAxisValue(value,step);var size=g.MeasureString(label,f);
                g.DrawString(label,f,text,plot.Left-size.Width-8,y-size.Height/2);
            }
            g.DrawLine(axis,plot.Left,plot.Top,plot.Left,plot.Bottom);
            g.DrawLine(axis,plot.Left,plot.Bottom,plot.Right,plot.Bottom);

            var denom=Math.Max(1,n-1);
            for(var j=0;j<s.Series.Count;j++)
            {
                var values=s.Series[j].Values;
                var points=new List<PointF>(Math.Min(n,values.Count));
                for(var i=0;i<Math.Min(n,values.Count);i++)
                {
                    var v=values[i];if(!double.IsFinite(v))continue;
                    var x=plot.Left+(float)(i/(double)denom*plot.Width);
                    var y=plot.Bottom-(float)((v-min)/(max-min)*plot.Height);
                    points.Add(new PointF(x,y));
                }
                var color=ColorForSeries(s.Series[j].Name,j);
                using var pen=new Pen(color,1.8f);
                if(points.Count>=2)g.DrawLines(pen,points.ToArray());
                else if(points.Count==1){using var fill=new SolidBrush(color);g.FillEllipse(fill,points[0].X-2.5f,points[0].Y-2.5f,5f,5f);}
            }

            var maxLabels=n<=18?n:12;
            var stride=Math.Max(1,(int)Math.Ceiling(n/(double)maxLabels));
            for(var i=0;i<n;i+=stride)
            {
                var x=plot.Left+(float)(i/(double)denom*plot.Width);
                DrawCategoryLabel(g,s.Categories[i],f,text,x,plot.Bottom+6);
            }
            if(n>1 && (n-1)%stride!=0)DrawCategoryLabel(g,s.Categories[n-1],f,text,plot.Right,plot.Bottom+6);
        }

        private static (double Min,double Max,double Step) NiceFloatingAxis(double min,double max,int targetTicks)
        {
            if(!double.IsFinite(min)||!double.IsFinite(max))return(0,1,0.2);
            if(Math.Abs(max-min)<1e-12){var pad=Math.Max(1.0,Math.Abs(max)*0.1);min-=pad;max+=pad;}
            var rawStep=Math.Abs(max-min)/Math.Max(1,targetTicks);
            var power=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(rawStep,1e-12))));
            var fraction=rawStep/power;
            var niceFraction=fraction<=1?1:fraction<=2?2:fraction<=2.5?2.5:fraction<=5?5:10;
            var step=niceFraction*power;
            var niceMin=Math.Floor(min/step)*step;var niceMax=Math.Ceiling(max/step)*step;
            if(Math.Abs(niceMax-niceMin)<1e-12)niceMax=niceMin+step;
            return(niceMin,niceMax,step);
        }

        private static void DrawBars(Graphics g,RectangleF plot,EawChartSnapshot s,Font f,Brush text)
        {
            var n=Math.Max(1,s.Categories.Count);
            double rawMin, rawMax;
            if(s.IsStacked)
            {
                rawMin=0.0; rawMax=0.0;
                for(var i=0;i<n;i++)
                {
                    var pos=0.0; var neg=0.0;
                    foreach(var series in s.Series)
                    {
                        var v=i<series.Values.Count?series.Values[i]:0.0;
                        if(v>=0) pos+=v; else neg+=v;
                    }
                    rawMax=Math.Max(rawMax,pos); rawMin=Math.Min(rawMin,neg);
                }
            }
            else
            {
                var all=s.Series.SelectMany(x=>x.Values).DefaultIfEmpty(0.0).ToArray();
                rawMin=Math.Min(0,all.Min()); rawMax=Math.Max(0,all.Max());
            }
            var axisRange=NiceAxis(rawMin,rawMax,5);
            var min=axisRange.Min; var max=axisRange.Max; var step=axisRange.Step;
            using var grid=new Pen(Color.FromArgb(225,228,231));
            using var axis=new Pen(Color.FromArgb(115,120,125),1.2f);
            for(var value=min;value<=max+step*0.25;value+=step)
            {
                var y=plot.Bottom-(float)((value-min)/(max-min)*plot.Height);
                g.DrawLine(grid,plot.Left,y,plot.Right,y);
                var label=FormatAxisValue(value,step);
                var size=g.MeasureString(label,f);
                g.DrawString(label,f,text,plot.Left-size.Width-8,y-size.Height/2);
            }
            var zero=plot.Bottom-(float)((0-min)/(max-min)*plot.Height);
            g.DrawLine(axis,plot.Left,plot.Top,plot.Left,plot.Bottom);
            g.DrawLine(axis,plot.Left,zero,plot.Right,zero);

            var categoryWidth=plot.Width/n;
            if(s.IsStacked)
            {
                var barWidth=Math.Max(3,categoryWidth*0.58f);
                for(var i=0;i<n;i++)
                {
                    var x=plot.Left+(i+.5f)*categoryWidth-barWidth/2;
                    double positive=0.0, negative=0.0;
                    for(var j=0;j<s.Series.Count;j++)
                    {
                        var v=i<s.Series[j].Values.Count?s.Series[j].Values[i]:0.0;
                        var from=v>=0?positive:negative;
                        var to=from+v;
                        if(v>=0) positive=to; else negative=to;
                        var y1=plot.Bottom-(float)((from-min)/(max-min)*plot.Height);
                        var y2=plot.Bottom-(float)((to-min)/(max-min)*plot.Height);
                        var top=Math.Min(y1,y2); var h=Math.Max(1,Math.Abs(y2-y1));
                        var rect=new RectangleF(x,top,barWidth,h);
                        var segmentColor=ColorForBar(s,i,j);
                        FillSeriesRectangle(g, rect, s.Series[j].Name, segmentColor);
                        DrawSegmentValue(g,rect,v,f,text,segmentColor);
                    }
                    DrawCategoryLabel(g,s.Categories[i],f,text,plot.Left+(i+.5f)*categoryWidth,plot.Bottom+6);
                }
                return;
            }

            var groupWidth=Math.Max(3,categoryWidth*0.68f);
            var seriesCount=Math.Max(1,s.Series.Count);
            var slotWidth=groupWidth/seriesCount;
            var groupedBarWidth=Math.Max(1,slotWidth-2f);
            for(var i=0;i<n;i++)
            {
                var groupLeft=plot.Left+i*categoryWidth+(categoryWidth-groupWidth)/2;
                for(var j=0;j<s.Series.Count;j++)
                {
                    var v=i<s.Series[j].Values.Count?s.Series[j].Values[i]:0;
                    var y=(float)(plot.Bottom-((v-min)/(max-min))*plot.Height);
                    var top=Math.Min(y,zero); var h=Math.Max(1,Math.Abs(zero-y));
                    var rect=new RectangleF(groupLeft+j*slotWidth+(slotWidth-groupedBarWidth)/2,top,groupedBarWidth,h);
                    var segmentColor=ColorForBar(s,i,j);
                    FillSeriesRectangle(g, rect, s.Series[j].Name, segmentColor);
                    DrawSegmentValue(g,rect,v,f,text,segmentColor);
                }
                if(n<=16) DrawCategoryLabel(g,s.Categories[i],f,text,plot.Left+(i+.5f)*categoryWidth,plot.Bottom+6);
            }
        }

        private static void DrawSegmentValue(Graphics g, RectangleF rect, double value, Font f, Brush text, Color? background = null)
        {
            if (Math.Abs(value) <= 1e-12 || rect.Height < 4.5f || rect.Width < 7f) return;
            var label = FormatDataLabel(value);
            var preferred = Math.Min(f.Size, Math.Max(4.5f, Math.Min(rect.Height * 0.64f, rect.Width / Math.Max(2.0f, label.Length * 0.54f))));
            for (var sizePt = preferred; sizePt >= 4.5f; sizePt -= 0.5f)
            {
                using var dynamicFont = new Font(f.FontFamily, sizePt, FontStyle.Bold, GraphicsUnit.Pixel);
                var size = g.MeasureString(label, dynamicFont);
                if (size.Width + 1f > rect.Width || size.Height > rect.Height + 1f) continue;
                var x = rect.Left + (rect.Width - size.Width) / 2f;
                var y = rect.Top + (rect.Height - size.Height) / 2f;
                // No backing rectangle. Choose black/white text from the actual segment luminance
                // and add a one-pixel opposite halo so monthly labels remain readable on every
                // service colour while preserving the uninterrupted stacked column.
                var bg = background ?? Color.White;
                var luminance = 0.2126 * bg.R + 0.7152 * bg.G + 0.0722 * bg.B;
                var fgColor = luminance < 145.0 ? Color.White : Color.FromArgb(25, 28, 30);
                var haloColor = luminance < 145.0 ? Color.FromArgb(150, 20, 20, 20) : Color.FromArgb(155, 255, 255, 255);
                using var halo = new SolidBrush(haloColor);
                using var fg = new SolidBrush(fgColor);
                g.DrawString(label, dynamicFont, halo, x - 0.6f, y);
                g.DrawString(label, dynamicFont, halo, x + 0.6f, y);
                g.DrawString(label, dynamicFont, halo, x, y - 0.6f);
                g.DrawString(label, dynamicFont, halo, x, y + 0.6f);
                g.DrawString(label, dynamicFont, fg, x, y);
                return;
            }
        }

        private static string FormatDataLabel(double value)
        {
            var a = Math.Abs(value);
            if (a >= 10000) return value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            if (a >= 1000) return value.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            if (a >= 100) return value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            if (a >= 10) return value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            if (a >= 1) return value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void FillSeriesRectangle(Graphics g, RectangleF rect, string seriesName, Color color)
        {
            if (rect.Width <= 0 || rect.Height <= 0) return;
            if (string.Equals(seriesName, "PV generation", StringComparison.OrdinalIgnoreCase))
            {
                using var hatch = new HatchBrush(HatchStyle.ForwardDiagonal, Color.FromArgb(105,80,12), color);
                g.FillRectangle(hatch, rect);
                return;
            }
            using var fill = new SolidBrush(color);
            g.FillRectangle(fill, rect);
        }

        private static void DrawRose(Graphics g,RectangleF plot,EawChartSnapshot s,Font f,Brush text)
        {
            var cx=plot.Left+plot.Width/2; var cy=plot.Top+plot.Height/2; var maxR=Math.Min(plot.Width,plot.Height)*0.39f;
            var rawMax=Math.Max(1e-9,s.Series.SelectMany(x=>x.Values).DefaultIfEmpty(0).Max());
            var axis=NiceAxis(0,rawMax,4); var max=axis.Max;
            using var grid=new Pen(Color.FromArgb(190,195,200));
            using var spoke=new Pen(Color.FromArgb(220,223,226));
            for(var r=1;r<=4;r++)
            {
                var radius=maxR*r/4;
                g.DrawEllipse(grid,cx-radius,cy-radius,2*radius,2*radius);
                var value=max*r/4;
                var label=FormatAxisValue(value,max/4);
                g.DrawString(label,f,text,cx+4,cy-radius-2);
            }
            var sector=360f/Math.Max(1,s.Categories.Count); var occupied=sector*.72f;
            for(var i=0;i<s.Categories.Count;i++)
            {
                // The wedge bisector is the actual orientation axis. Opaque and window areas are
                // deliberately co-directional and overlaid rather than angularly offset.
                var center=(float)(i*360.0/s.Categories.Count-90);
                var ar=center*Math.PI/180.0;
                g.DrawLine(spoke,cx,cy,cx+(float)Math.Cos(ar)*maxR,cy+(float)Math.Sin(ar)*maxR);
                var rows=s.Series.Select((series,j)=>(series,j,value:i<series.Values.Count?Math.Max(0,series.Values[i]):0d))
                    .Where(x=>x.value>0d).OrderByDescending(x=>x.value).ToArray();
                foreach(var row in rows)
                {
                    var radius=(float)(maxR*row.value/max);
                    if(radius <= 0.001f) continue;
                    var start=center-occupied/2f;
                    var baseColor=ColorForSeries(row.series.Name,row.j);
                    using var fill=new SolidBrush(Color.FromArgb(92,baseColor));
                    using var outline=new Pen(Color.FromArgb(205,baseColor),1.35f);
                    g.FillPie(fill,cx-radius,cy-radius,2*radius,2*radius,start,occupied);
                    g.DrawPie(outline,cx-radius,cy-radius,2*radius,2*radius,start,occupied);
                }
                var a=(center+90)*Math.PI/180; var tx=cx+(float)Math.Sin(a)*(maxR+17); var ty=cy-(float)Math.Cos(a)*(maxR+17);
                var cat=s.Categories[i]; var size=g.MeasureString(cat,f); g.DrawString(cat,f,text,tx-size.Width/2,ty-size.Height/2);
            }
            var noteRect=new RectangleF(plot.Left-54,plot.Bottom+30,plot.Width+108,38);
            g.DrawString(s.Note,f,text,noteRect);
        }

        private static void DrawCategoryLabel(Graphics g,string label,Font f,Brush text,float centerX,float topY)
        {
            var wrapped=label switch
            {
                "Ground / foundation"=>"Ground /\nfoundation",
                "Floors over outdoor"=>"Floors over\noutdoor",
                "Thermal bridges"=>"Thermal\nbridges",
                "Other opaque"=>"Other\nopaque",
                _=>label,
            };
            var size=g.MeasureString(wrapped,f);
            g.DrawString(wrapped,f,text,centerX-size.Width/2,topY);
        }

        private static (double Min,double Max,double Step) NiceAxis(double min,double max,int targetTicks)
        {
            if(!double.IsFinite(min)||!double.IsFinite(max)) return (0,1,0.2);
            if(Math.Abs(max-min)<1e-12){var pad=Math.Max(1.0,Math.Abs(max)*0.1);min-=pad;max+=pad;}
            var rawStep=Math.Abs(max-min)/Math.Max(1,targetTicks);
            var power=Math.Pow(10,Math.Floor(Math.Log10(Math.Max(rawStep,1e-12))));
            var fraction=rawStep/power;
            var niceFraction=fraction<=1?1:fraction<=2?2:fraction<=2.5?2.5:fraction<=5?5:10;
            var step=niceFraction*power;
            var niceMin=Math.Floor(min/step)*step;
            var niceMax=Math.Ceiling(max/step)*step;
            if(niceMin>0) niceMin=0; if(niceMax<0) niceMax=0;
            if(Math.Abs(niceMax-niceMin)<1e-12) niceMax=niceMin+step;
            return (niceMin,niceMax,step);
        }

        private static string FormatAxisValue(double value,double step)
        {
            var a=Math.Abs(value);
            if(a>=1_000_000) return (value/1_000_000d).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"M";
            if(a>=1_000) return (value/1_000d).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"k";
            var decimals=step>=1?0:Math.Min(3,(int)Math.Ceiling(-Math.Log10(Math.Max(step,1e-12))));
            return value.ToString("F"+decimals,System.Globalization.CultureInfo.InvariantCulture);
        }

        private static Color ColorForBar(EawChartSnapshot s,int categoryIndex,int seriesIndex)
        {
            if(s.ChartType=="Envelope Loss") return s.Categories[categoryIndex] switch
            {
                "Walls"=>Color.FromArgb(105,105,110), "Roofs"=>Color.FromArgb(130,90,70), "Ground / foundation"=>Color.FromArgb(145,110,75),
                "Floors over outdoor"=>Color.FromArgb(90,110,125), "Windows"=>Color.FromArgb(70,150,190), "Other opaque"=>Color.FromArgb(75,75,80),
                "Thermal bridges"=>Color.FromArgb(150,80,120), "Ventilation"=>Color.FromArgb(120,175,105), "Infiltration"=>Color.FromArgb(105,145,120), _=>Color.FromArgb(120,120,120)
            };
            if(s.ChartType=="Carrier Mix") return s.Categories[categoryIndex] switch
            {
                "Electricity"=>Color.FromArgb(225,190,45), "Gas"=>Color.FromArgb(85,120,160), "Heating oil"=>Color.FromArgb(125,95,70),
                "Solid fossil"=>Color.FromArgb(80,80,80), "Biogenic solid"=>Color.FromArgb(95,155,85), "Hydrogen"=>Color.FromArgb(80,175,190),
                "District heat — renewable"=>Color.FromArgb(205,105,55), "District heat — non-renewable"=>Color.FromArgb(175,75,55),
                "District heat — CHP"=>Color.FromArgb(195,90,65), "Waste heat"=>Color.FromArgb(225,145,70), _=>Color.FromArgb(120,120,120)
            };
            return ColorForSeries(s.Series[seriesIndex].Name,seriesIndex);
        }

        private static Color ColorForSeries(string name,int fallbackIndex)
        {
            if(name.StartsWith("PV SCR",StringComparison.OrdinalIgnoreCase)) return Color.FromArgb(190,145,75);
            if(name.StartsWith("PV SSR",StringComparison.OrdinalIgnoreCase)) return Color.FromArgb(80,155,175);
            return name switch
            {
            "Heating" or "Heating demand" or "Useful heating demand" => Color.FromArgb(198,52,48),
            "Cooling" or "Cooling demand" or "Useful cooling demand" => Color.FromArgb(55,110,180),
            "Domestic hot water" => Color.FromArgb(230,126,34),
            "Appliances / operational electricity" => Color.FromArgb(120,125,130),
            "Lighting" => Color.FromArgb(232,196,45),
            "PV generation" => Color.FromArgb(190,150,25),
            "PV self-consumed" => Color.FromArgb(214,170,35),
            "PV grid out (technical)" => Color.FromArgb(165,125,25),
            "PV export (legal)" => Color.FromArgb(205,155,50),
            "Grid electricity import" => Color.FromArgb(95,125,165),
            "Building electricity demand" => Color.FromArgb(120,125,130),
            "Grid import" => Color.FromArgb(95,125,165),
            "PV direct self-consumption" => Color.FromArgb(214,170,35),
            "PV charged to battery" => Color.FromArgb(120,170,105),
            "PV grid out" => Color.FromArgb(165,125,25),
            "PV curtailed / unallocated" => Color.FromArgb(170,170,170),
            "Battery conversion losses" => Color.FromArgb(145,145,145),
            "Primary non-renewable" => Color.FromArgb(105,105,110),
            "Primary renewable" => Color.FromArgb(105,165,105),
            "CO₂e uncompensated" => Color.FromArgb(115,115,120),
            "CO₂e offset by PV" => Color.FromArgb(190,150,25),
            "Mechanical ventilation motors" => Color.FromArgb(145,196,125),
            "Heating/DHW system auxiliaries" => Color.FromArgb(139,87,125),
            "Humidification" => Color.FromArgb(85,160,165),
            "Solar gains" or "Solar gains (gross)" or "Solar gains (utilized)" => Color.FromArgb(244,174,80),
            "Internal gains" or "Internal gains (gross)" or "Internal gains (utilized)" => Color.FromArgb(155,105,175),
            "Utilized gains" => Color.FromArgb(90,150,105),
            "Unutilized gains" => Color.FromArgb(170,170,170),
            "Utilization factor η" => Color.FromArgb(65,85,105),
            "Other gains (utilized)" => Color.FromArgb(95,145,165),
            "Demand branch correction" => Color.FromArgb(125,125,130),
            "Cooling utilization / correction balance" => Color.FromArgb(105,145,165),
            "Walls" => Color.FromArgb(105,105,110),
            "Roofs" => Color.FromArgb(130,90,70),
            "Ground / foundation" => Color.FromArgb(145,110,75),
            "Floors over outdoor" => Color.FromArgb(90,110,125),
            "Windows" => Color.FromArgb(70,150,190),
            "Other opaque" => Color.FromArgb(75,75,80),
            "Thermal bridges" => Color.FromArgb(150,80,120),
            "Ventilation" => Color.FromArgb(120,175,105),
            "Infiltration" => Color.FromArgb(105,145,120),
            "Useful heating" => Color.FromArgb(198,52,48),
            "Useful DHW heat" => Color.FromArgb(230,126,34),
            "Useful cooling" => Color.FromArgb(55,110,180),
            "Demand correction" => Color.FromArgb(92,145,200),
            "Emission losses" => Color.FromArgb(225,170,70),
            "Distribution losses" => Color.FromArgb(205,125,65),
            "Storage losses" => Color.FromArgb(155,105,75),
            "Other generator-side adjustment" => Color.FromArgb(135,135,140),
            "Final energy input" => Color.FromArgb(65,95,145),
            "System auxiliaries" => Color.FromArgb(139,87,125),
            "Compressor electricity" => Color.FromArgb(55,110,180),
            "Absorption driving heat" => Color.FromArgb(205,125,65),
            "District-cooling input" => Color.FromArgb(80,145,175),
            "Heat-rejection electricity" => Color.FromArgb(145,95,135),
            "Static-system pumps" => Color.FromArgb(95,145,120),
            "RLT pumps" => Color.FromArgb(115,165,120),
            "Room-unit fans" => Color.FromArgb(140,180,130),
            "Air-transport electricity" => Color.FromArgb(165,195,145),
            "Opaque constructions" => Color.FromArgb(105,105,110),
            _ => Fallback(fallbackIndex),
            };
        }

        private static Color Fallback(int i)
        {
            var colors=new[]{
                Color.FromArgb(90,125,165),Color.FromArgb(170,110,90),Color.FromArgb(105,155,115),Color.FromArgb(155,115,165),
                Color.FromArgb(190,145,75),Color.FromArgb(80,155,175),Color.FromArgb(135,135,135),Color.FromArgb(170,95,125)};
            return colors[Math.Abs(i)%colors.Length];
        }
    }
#endif
}
