using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

var failures = new List<string>();
void Check(bool ok, string name, string detail = "") { if (!ok) failures.Add(name + (detail.Length > 0 ? ": " + detail : "")); }

var months = Enumerable.Range(1, 12).Select(m => new EpbThermalBalanceMonthResult(Month:m, HeatingNeedKilowattHours:m, CoolingNeedKilowattHours:m*0.25, HeatTransferHeatingKilowattHours:null, HeatTransferCoolingKilowattHours:null, HeatGainsHeatingKilowattHours:null, HeatGainsCoolingKilowattHours:null, HeatingGainUtilizationFactor:null, CoolingHeatTransferUtilizationFactor:null, HeatingTimeConstantHours:null, CoolingTimeConstantHours:null, CoolingIntermittencyReductionFactor:null, NationalCoolingCorrectionFactor:null)).ToArray();
EpbThermalBalanceZoneResult Zone(string id, double factor)
{
    var init = 2;
    var report = 24;
    var n = init + report;
    var signed = Enumerable.Range(0, n).Select(i => i < init ? 9000d : (i % 3 == 0 ? -200d * factor : 400d * factor)).ToArray();
    var op = Enumerable.Range(0, n).Select(i => i < init ? 99d : 20d + factor + (i % 4) * .1).ToArray();
    var air = op.Select(x => x - .3).ToArray();
    var rad = op.Select(x => x + .3).ToArray();
    var solar = Enumerable.Range(0, n).Select(i => i < init ? 9999d : 100d * factor).ToArray();
    var monthIndex = Enumerable.Range(0, n).Select(i => i < 14 ? 1 : 2).ToArray();
    var hourly = new EpbThermalBalanceHourlyResult(signed, op, air, rad, solar, init, report)
    {
        FreeFloatingOperativeTemperatureCelsius = op.Select(x => x + .5).ToArray(),
        RelativeHumidityPercent = Enumerable.Repeat(50d + factor, n).ToArray(),
        HumidificationLoadWatts = Enumerable.Repeat(10d * factor, n).ToArray(),
        DehumidificationLoadWatts = Enumerable.Repeat(5d * factor, n).ToArray(),
        MonthIndexOneBased = monthIndex,
    };
    var scaledMonths = months.Select(x => x with { HeatingNeedKilowattHours = x.HeatingNeedKilowattHours * factor, CoolingNeedKilowattHours = x.CoolingNeedKilowattHours * factor }).ToArray();
    return new EpbThermalBalanceZoneResult(id, scaledMonths, scaledMonths.Sum(x => x.HeatingNeedKilowattHours), scaledMonths.Sum(x => x.CoolingNeedKilowattHours), Hourly: hourly);
}

var z1 = Zone("Z1", 1d);
var z2 = Zone("Z2", 2d);
var result = new EpbThermalBalanceResult("ISO52016", EpbThermalBalanceMethod.Hourly, "hourly", "ISO 52016-1", new[] { z1, z2 }, z1.AnnualHeatingNeedKilowattHours + z2.AnnualHeatingNeedKilowattHours, z1.AnnualCoolingNeedKilowattHours + z2.AnnualCoolingNeedKilowattHours, Array.Empty<string>(), Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>())
{
    ZoneMetadataByZoneId = new Dictionary<string,EpbThermalBalanceZoneMetadata>(StringComparer.Ordinal)
    {
        ["Z1"] = new("Z1","Zone 1","TEST","TEST","TEST",100),
        ["Z2"] = new("Z2","Zone 2","TEST","TEST","TEST",200),
    }
};
result.Validate();
var model = new BuildingModelSnapshot
{
    ModelId = "MODEL_RESULTS", IsValid = true,
    Zones = new[]
    {
        new ZoneRecord { ZoneId = "Z1", BuildingId = "B", FloorAreaM2 = 100, VolumeM3 = 300 },
        new ZoneRecord { ZoneId = "Z2", BuildingId = "B", FloorAreaM2 = 200, VolumeM3 = 600 },
    },
};

var ts = EpbThermalBalanceSeriesReader.ReadZone(result, "Z1", EpbResultQuantity.OperativeTemperature);
Check(ts.Values.Count == 26 && ts.ReportingValues().Count == 24, "initialization carried but excluded", $"all={ts.Values.Count}; reporting={ts.ReportingValues().Count}");
Check(ts.ReportingValues().All(x => x < 30), "initialization excluded from reporting values", string.Join(",", ts.ReportingValues().Take(3)));
var heatingBuilding = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.HeatingLoad);
Check(heatingBuilding.ScopeKind == EpbResultScopeKind.Building && heatingBuilding.ReportingCount == 24, "building additive scope");
var buildingTempRejected = false;
try { _ = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.OperativeTemperature); }
catch (InvalidOperationException) { buildingTempRejected = true; }
Check(buildingTempRejected, "multi-zone building temperature rejected");

var readerDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Zone").WithInput(2, "Z1").WithInput(3, "OperativeTemperature").WithInput(4, "HOURLY").WithInput(5, "MEAN").WithInput(6, false);
new ThermalBalanceResultsComponent().TestSolve(readerDa);
Check(readerDa.Data.TryGetValue(1, out var readerValues) && Count(readerValues) == 24, "reader HOURLY/MEAN excludes initialization", $"count={Count(readerValues)}");
Check(readerDa.Data.TryGetValue(2, out var readerUnit) && readerUnit?.ToString()=="°C", "reader HOURLY/MEAN unit", readerUnit?.ToString()??"");
var readerMonthlyDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Zone").WithInput(2, "Z1").WithInput(3, "OperativeTemperature").WithInput(4, "MONTHLY").WithInput(5, "MEAN");
new ThermalBalanceResultsComponent().TestSolve(readerMonthlyDa);
Check(readerMonthlyDa.Data.TryGetValue(1, out var readerMonthly) && Count(readerMonthly) == 12, "reader MONTHLY/MEAN 12");
var readerHeatingDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Building").WithInput(3, "HeatingLoad").WithInput(4, "MONTHLY").WithInput(5, "SUM");
new ThermalBalanceResultsComponent().TestSolve(readerHeatingDa);
Check(readerHeatingDa.Data.TryGetValue(1,out var readerHeating)&&Count(readerHeating)==12,"reader Heating MONTHLY/SUM yields 12 useful-energy rows");
Check(readerHeatingDa.Data.TryGetValue(2,out var readerHeatingUnit)&&readerHeatingUnit?.ToString()=="kWh","reader Heating MONTHLY/SUM unit kWh",readerHeatingUnit?.ToString()??"");
Check(readerHeatingDa.Data.TryGetValue(4,out var availableRaw)&&availableRaw is System.Collections.IEnumerable available&& !available.Cast<object?>().Any(x=>x?.ToString() is "HeatingNeed" or "CoolingNeed"),"reader hides separate HeatingNeed/CoolingNeed quantities");
var readerAnnualDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Building").WithInput(3, "CoolingLoad").WithInput(4, "ANNUAL").WithInput(5, "SUM");
new ThermalBalanceResultsComponent().TestSolve(readerAnnualDa);
Check(readerAnnualDa.Data.TryGetValue(1,out var readerAnnual)&&Count(readerAnnual)==1,"reader Cooling ANNUAL/SUM yields one annual value");
var readerInvalidSumDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Zone").WithInput(2, "Z1").WithInput(3, "OperativeTemperature").WithInput(4, "ANNUAL").WithInput(5, "SUM");
new ThermalBalanceResultsComponent().TestSolve(readerInvalidSumDa);
Check(!readerInvalidSumDa.Data.ContainsKey(1),"reader rejects SUM for temperature");

var chartDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Thermal Need").WithInput(2, "Monthly").WithInput(4, "All").WithInput(5, false).WithInput(6, false);
new EnergyChartsComponent().TestSolve(chartDa);
Check(chartDa.Data.TryGetValue(1, out var names) && Count(names) == 2, "thermal chart separate heating cooling");
if (names is System.Collections.IEnumerable ne)
{
    var labels = ne.Cast<object>().Select(x => x?.ToString()).ToArray();
    Check(labels.SequenceEqual(new[] { "Heating", "Cooling" }), "thermal chart names", string.Join("|", labels));
}
var hourlyChartDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Thermal Loads").WithInput(2, "Hourly").WithInput(4, "All").WithInput(5, false).WithInput(6, false);
new EnergyChartsComponent().TestSolve(hourlyChartDa);
Check(hourlyChartDa.Data.TryGetValue(0,out var hourlyCategories)&&Count(hourlyCategories)==24,"Charts Thermal Loads supports Hourly aggregation",$"count={Count(hourlyCategories)}");
Check(hourlyChartDa.Data.TryGetValue(2,out var hourlySeriesRaw)&&hourlySeriesRaw is System.Collections.IEnumerable hourlySeries&&hourlySeries.Cast<object?>().Any(x=>x?.ToString()?.Contains("W",StringComparison.Ordinal)==true),"Charts hourly thermal load remains W");
var emptyScenarioData = new EawCalculationResultData("test","m","c","Completed",DateTimeOffset.UnixEpoch,false,false,"Test","Test",Array.Empty<EawScenarioResultData>(),new EawSourceClosureData(false,"M2Only",Array.Empty<EawModuleClosureData>(),Array.Empty<string>(),""),Array.Empty<EawDiagnosticEntry>(),"test") { ThermalBalance=result };
var emptyScenarioResult = new EawResult("thermal-only","fp",false){Data=emptyScenarioData};
var scenarioIndependentDa = new GH_TestDataAccess().WithInput(0, emptyScenarioResult).WithInput(1, "Thermal Loads").WithInput(2, "Hourly").WithInput(3, "Real_SK").WithInput(4, "All").WithInput(6, false);
new EnergyChartsComponent().TestSolve(scenarioIndependentDa);
Check(scenarioIndependentDa.Data.TryGetValue(0,out var scenarioIndependentCategories)&&Count(scenarioIndependentCategories)==24,"thermal Charts ignore missing Scenario and render hourly result");
var staleSystemChartDa = new GH_TestDataAccess().WithInput(0, emptyScenarioResult).WithInput(1, "Energy Balance").WithInput(2, "Monthly").WithInput(3, "Real_SK").WithInput(4, "All").WithInput(6, false);
new EnergyChartsComponent().TestSolve(staleSystemChartDa);
Check(staleSystemChartDa.Data.TryGetValue(4,out var staleSystemReport)&&staleSystemReport?.ToString()?.Contains("Diagram: Thermal Need",StringComparison.Ordinal)==true,"thermal-only wrapped result rejects stale H5050/Real_SK chart selection and falls back to Thermal Need",staleSystemReport?.ToString()??"");
var normalizedChartDa = new GH_TestDataAccess().WithInput(0, result).WithInput(1, "Thermal Need").WithInput(2, "Monthly").WithInput(4, "All").WithInput(5, true).WithInput(6, false);
new EnergyChartsComponent().TestSolve(normalizedChartDa);
Check(normalizedChartDa.Data.TryGetValue(4,out var normalizedReport)&&normalizedReport?.ToString()?.Contains("300 m²",StringComparison.Ordinal)==true,"Thermal Need normalization uses resolved selected-zone floor area",normalizedReport?.ToString()??"");
Check(normalizedChartDa.Data.TryGetValue(2,out var normalizedSeriesRaw)&&normalizedSeriesRaw is System.Collections.IEnumerable normalizedSeries&&normalizedSeries.Cast<object?>().Any(x=>x?.ToString()?.Contains("kWh/m²",StringComparison.Ordinal)==true),"Thermal Need normalization exposes kWh/m² series");

var r7gTempChartDa=new GH_TestDataAccess().WithInput(0,result).WithInput(1,"Thermal Temperatures")
    .WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(5,false).WithInput(6,false);
new EnergyChartsComponent().TestSolve(r7gTempChartDa);
var r7gMeanOp=EpbThermalBalanceSeriesReader.ReadZone(result,"Z1",EpbResultQuantity.OperativeTemperature).ReportingValues().Average();
var r7gTempTotals=(r7gTempChartDa.Data[3] as System.Collections.IEnumerable)?.Cast<object>().Select(x=>Convert.ToDouble(x)).ToArray();
Check(r7gTempTotals is {Length:4}&&Math.Abs(r7gTempTotals[0]-r7gMeanOp)<1e-10,
    "R7G monthly temperature chart reports hourly-weighted annual mean instead of sum of twelve degC");

// R7G R1 HF1: chart policy must come from the executed materializer's
// zone receipts, not from Zone Manager or an apparent 21/26 C clamp.
var actualThermal=result with { Diagnostics=new[] {
    "HOURLY_INSTALLED_CAPACITY_LIMIT:Z1:PH=0.1 W;PC=0 W.",
    "HOURLY_INSTALLED_CAPACITY_LIMIT:Z2:PH=0 W;PC=0 W."
} };
var actualData=emptyScenarioData with {
    ThermalBalance=actualThermal, CalculationFingerprint="R7G_CHART_TEST_CALC",
    SourceModelFingerprint="R7G_CHART_TEST_MODEL", IsComplete=true
};
var actualWrapped=emptyScenarioResult with { Data=actualData };
var actualChart=new GH_TestDataAccess().WithInput(0,actualWrapped).WithInput(1,"Thermal Temperatures")
    .WithInput(2,"Hourly").WithInput(4,"Z1").WithInput(6,false);
new EnergyChartsComponent().TestSolve(actualChart);
var actualReport=actualChart.Data.TryGetValue(4,out var ar)?ar?.ToString()??"":"";
Check(actualReport.Contains("HVAC calculation policy: ACTUAL_CAPACITY",StringComparison.Ordinal) &&
    actualReport.Contains("heating capacity=0.1 W; cooling capacity=0 W",StringComparison.Ordinal),
    "R7G chart policy and true per-service capacity receipts",actualReport);
Check(actualReport.Contains("Calculation fingerprint: R7G_CHART_TEST_CALC",StringComparison.Ordinal) &&
    actualReport.Contains("Source-model fingerprint: R7G_CHART_TEST_MODEL",StringComparison.Ordinal),
    "R7G wrapped chart includes real calculation and model fingerprints",actualReport);
var actualHourlyTotals=(actualChart.Data[3] as System.Collections.IEnumerable)?.Cast<object>().Select(x=>Convert.ToDouble(x)).ToArray();
Check(actualHourlyTotals is {Length:4}&&Math.Abs(actualHourlyTotals[0]-r7gMeanOp)<1e-10,
    "R7G hourly temperature Totals is reporting-hour mean degC");
var actualNeed=new GH_TestDataAccess().WithInput(0,actualWrapped).WithInput(1,"Thermal Need")
    .WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(6,false);
new EnergyChartsComponent().TestSolve(actualNeed);
Check(actualNeed.Data.TryGetValue(4,out var actualNeedText) &&
    actualNeedText?.ToString()?.Contains("Delivered zone heating and cooling",StringComparison.Ordinal)==true,
    "R7G actual capacity chart labels delivered energy rather than ideal need");
var idealThermal=result with { Diagnostics=new[] {
    "HOURLY_IDEAL_LOAD_NEEDS_MODE:Z1: high non-binding H/C capacity is used.",
    "HOURLY_IDEAL_LOAD_NEEDS_MODE:Z2: high non-binding H/C capacity is used."
} };
var idealChart=new GH_TestDataAccess().WithInput(0,idealThermal).WithInput(1,"Thermal Need")
    .WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(6,false);
new EnergyChartsComponent().TestSolve(idealChart);
Check(idealChart.Data.TryGetValue(4,out var idealReport)&&
    idealReport?.ToString()?.Contains("HVAC calculation policy: IDEAL_LOAD",StringComparison.Ordinal)==true&&
    idealReport?.ToString()?.Contains("Ideal useful heating and cooling need",StringComparison.Ordinal)==true,
    "R7G ideal mode labeled as ideal reference",idealReport?.ToString()??"");
var unknownChart=new GH_TestDataAccess().WithInput(0,result).WithInput(1,"Thermal Temperatures")
    .WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(6,false);
new EnergyChartsComponent().TestSolve(unknownChart);
Check(unknownChart.Data.TryGetValue(4,out var unknownReport) &&
    unknownReport?.ToString()?.Contains("HVAC calculation policy: UNVERIFIED",StringComparison.Ordinal)==true&&
    unknownReport?.ToString()?.Contains("Calculation fingerprint: unavailable",StringComparison.Ordinal)==true,
    "R7G direct thermal result with no receipts cannot claim actual operation");
var missingReceipt=result with { Diagnostics=new[] { "HOURLY_INSTALLED_CAPACITY_LIMIT:Z1:PH=0.1 W;PC=0 W." } };
var incompleteChart=new GH_TestDataAccess().WithInput(0,missingReceipt).WithInput(1,"Thermal Need")
    .WithInput(2,"Monthly").WithInput(4,"All").WithInput(6,false);
new EnergyChartsComponent().TestSolve(incompleteChart);
Check(incompleteChart.Data.TryGetValue(4,out var incompleteError) &&
    incompleteError?.ToString()?.Contains("EAW-R7G-CHART-POLICY-INCOMPLETE",StringComparison.Ordinal)==true&&
    incompleteChart.Data.TryGetValue(2,out var clearedRows)&&Count(clearedRows)==0,
    "R7G partial zone receipt fails closed and clears downstream series");
var mixed=result with { Diagnostics=new[] {
    "HOURLY_INSTALLED_CAPACITY_LIMIT:Z1:PH=0.1 W;PC=0 W.",
    "HOURLY_IDEAL_LOAD_NEEDS_MODE:Z2: ideal."
} };
var mixedChart=new GH_TestDataAccess().WithInput(0,mixed).WithInput(1,"Thermal Need")
    .WithInput(2,"Monthly").WithInput(4,"All").WithInput(6,false);
new EnergyChartsComponent().TestSolve(mixedChart);
Check(mixedChart.Data.TryGetValue(4,out var mixedError)&&
    mixedError?.ToString()?.Contains("EAW-R7G-CHART-POLICY-CONFLICT",StringComparison.Ordinal)==true,
    "R7G mixed-policy aggregate fails closed");
var duplicated=result with { Diagnostics=new[] {
    "HOURLY_INSTALLED_CAPACITY_LIMIT:Z1:PH=0.1 W;PC=0 W.",
    "HOURLY_IDEAL_LOAD_NEEDS_MODE:Z1: ideal."
} };
var duplicateChart=new GH_TestDataAccess().WithInput(0,duplicated).WithInput(1,"Thermal Need")
    .WithInput(2,"Monthly").WithInput(4,"Z1").WithInput(6,false);
new EnergyChartsComponent().TestSolve(duplicateChart);
Check(duplicateChart.Data.TryGetValue(4,out var duplicateError)&&
    duplicateError?.ToString()?.Contains("EAW-R7G-CHART-POLICY-CONFLICT",StringComparison.Ordinal)==true,
    "R7G contradictory per-zone receipt fails closed");

var monthlyZone = new EpbThermalBalanceZoneResult("ZM", months, months.Sum(x => x.HeatingNeedKilowattHours), months.Sum(x => x.CoolingNeedKilowattHours));
var monthlyResult = new EpbThermalBalanceResult("AT2025", EpbThermalBalanceMethod.Monthly, "monthly", "ÖNORM B 8110-6-1", new[] { monthlyZone }, monthlyZone.AnnualHeatingNeedKilowattHours, monthlyZone.AnnualCoolingNeedKilowattHours, Array.Empty<string>(), Array.Empty<IVANCALC.Epb.Core.Provenance.EpbSourceReference>());
monthlyResult.Validate();
var monthlyDiagrams = EnergyChartsComponent.AvailableDiagramTypes(monthlyResult);
Check(monthlyDiagrams.SequenceEqual(new[] { "Thermal Need" }), "monthly result hides every hourly-only thermal chart", string.Join("|", monthlyDiagrams));
var monthlyFallbackDa = new GH_TestDataAccess().WithInput(0, monthlyResult).WithInput(1, "Thermal Loads").WithInput(2, "Monthly").WithInput(4, "All").WithInput(5, false).WithInput(6, false);
new EnergyChartsComponent().TestSolve(monthlyFallbackDa);
Check(monthlyFallbackDa.Data.TryGetValue(1, out var monthlyNames) && Count(monthlyNames) == 2, "stale hourly chart selection falls back to monthly-safe Thermal Need");
Check(monthlyFallbackDa.Data.TryGetValue(4, out var monthlyReport) && monthlyReport?.ToString()?.Contains("Diagram: Thermal Need", StringComparison.Ordinal) == true, "monthly-safe fallback report identifies Thermal Need", monthlyReport?.ToString() ?? "");

var monthlyReaderDa = new GH_TestDataAccess().WithInput(0, monthlyResult).WithInput(1, "Building").WithInput(3, "HeatingLoad").WithInput(4, "MONTHLY").WithInput(5, "SUM");
new ThermalBalanceResultsComponent().TestSolve(monthlyReaderDa);
Check(monthlyReaderDa.Data.TryGetValue(1,out var monthlyReaderValues)&&Count(monthlyReaderValues)==12,"monthly-only thermal result maps Heating + MONTHLY/SUM to source need rows");
var monthlyHourlyRejected = new GH_TestDataAccess().WithInput(0, monthlyResult).WithInput(1, "Building").WithInput(3, "HeatingLoad").WithInput(4, "HOURLY").WithInput(5, "MEAN");
new ThermalBalanceResultsComponent().TestSolve(monthlyHourlyRejected);
Check(!monthlyHourlyRejected.Data.ContainsKey(1),"monthly-only result refuses synthetic hourly reader profile");

var settings = new EawEnergyViewSettings(DisplayMode: "Zone", Metric: "Heating demand", Period: "Monthly", Month: 99, Normalization: "Per floor area").Normalize();
Check(settings.Month == 12, "month clamped integer 1..12", settings.Month.ToString());
var viewer = new Energy3DViewerComponent();
Check(viewer.Params.Input.Count == 17 && !viewer.Params.Input.Any(x=>x.Name=="View Settings"), "viewer fully integrates former View Settings inputs directly", viewer.Params.Input.Count.ToString());
Check(new EnergyViewSettingsComponent().Exposure == GH_Exposure.hidden, "legacy standalone View Settings component is hidden from new authoring");
var viewerDa = ViewerData(model,result,settings);
viewer.TestSolve(viewerDa);
Check(viewerDa.Data.TryGetValue(1, out var ids) && Count(ids) == 2, "thermal viewer stable zone IDs", $"count={Count(ids)}");
Check(viewerDa.Data.TryGetValue(2, out var values) && Count(values) == 2, "thermal viewer values");
var directViewerDa = new GH_TestDataAccess().WithInput(0, model).WithInput(1, result).WithInput(2,"Zone").WithInput(3,"Cooling demand").WithInput(4,"Annual").WithInput(6,"Absolute");
new Energy3DViewerComponent().TestSolve(directViewerDa);
Check(directViewerDa.Data.TryGetValue(2,out var directValues)&&Count(directValues)==2,"viewer direct integrated settings execute without standalone View Settings");
var wrappedThermalViewerDa = ViewerData(model,emptyScenarioResult,new EawEnergyViewSettings(DisplayMode: "Zone", Metric: "Heating demand", Period: "Annual"));
new Energy3DViewerComponent().TestSolve(wrappedThermalViewerDa);
Check(wrappedThermalViewerDa.Data.TryGetValue(2,out var wrappedThermalValues)&&Count(wrappedThermalValues)==2,"3D Viewer uses ThermalBalance fallback for wrapped EawResult without PhysicalAnalysis",$"count={Count(wrappedThermalValues)}");

var buildingTemperatureDa = ViewerData(model,result,new EawEnergyViewSettings(DisplayMode: "Building", Metric: "Operative temperature"));
new Energy3DViewerComponent().TestSolve(buildingTemperatureDa);
Check(!buildingTemperatureDa.Data.ContainsKey(2), "viewer refuses silent multi-zone building temperature");

if (failures.Count > 0)
{
    Console.Error.WriteLine("PHASE 7.22 RESULTS / READER / CHARTS / VIEWER TESTS FAILED\n" + string.Join("\n", failures));
    return 1;
}
Console.WriteLine("PHASE 7.22 RESULTS / READER / CHARTS / VIEWER PASS");
return 0;

static GH_TestDataAccess ViewerData(object model, object result, EawEnergyViewSettings settings)
{
    settings=settings.Normalize();
    var da=new GH_TestDataAccess().WithInput(0,model).WithInput(1,result)
        .WithInput(2,settings.DisplayMode).WithInput(3,settings.Metric).WithInput(4,settings.Period).WithInput(5,settings.Month)
        .WithInput(6,settings.Normalization).WithInput(7,settings.RangeMode).WithInput(10,settings.Palette).WithInput(11,settings.LegendSteps)
        .WithInput(12,settings.ReversePalette).WithInput(13,settings.Transparency).WithInput(14,settings.ShowLabels).WithInput(15,settings.ShowLegend).WithInput(16,settings.Preview);
    if(settings.LegendMinimum is { } min) da.WithInput(8,min);
    if(settings.LegendMaximum is { } max) da.WithInput(9,max);
    return da;
}

static int Count(object? o) => o is System.Collections.IEnumerable e ? e.Cast<object>().Count() : 0;
