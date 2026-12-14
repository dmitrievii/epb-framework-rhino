using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Serialization;
using ModelClimateBasis = IVANCALC.Eaw.Core.Model.ClimateBasis;

var failures = new List<string>();

Run("Equation 98 heating numerical parameter", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.NumericalParameterHeating.January, 3.0);
});

Run("Equation 103 cooling numerical parameter", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0)).Result!.Zones.Single();
    Nearly(r.NumericalParameterCooling.January, 5.0);
});

Run("Equation 93 heating utilization factor", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    var expected = (1.0 - Math.Pow(0.5, 3.0)) / (1.0 - Math.Pow(0.5, 4.0));
    Nearly(r.UtilizationFactorHeating.January, expected);
    Assert(r.HeatingBranchByMonth[0].Contains("Equation93", StringComparison.Ordinal), "Equation (93) branch missing.");
});

Run("Equation 94 gamma equals one", () =>
{
    var r = Calculate(BuildInputs(100.0, 100.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.UtilizationFactorHeating.January, 3.0 / 4.0);
    Assert(r.HeatingBranchByMonth[0].Contains("Equation94", StringComparison.Ordinal), "Equation (94) branch missing.");
});

Run("Equation 95 negative gamma", () =>
{
    var r = Calculate(BuildInputs(-100.0, 50.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.GainLossRatioHeating.January, -0.5);
    Nearly(r.UtilizationFactorHeating.January, -2.0);
    Nearly(r.HeatingDemand.January, 0.0);
    Assert(r.HeatingBranchByMonth[0].Contains("Equation95", StringComparison.Ordinal), "Equation (95) branch missing.");
});

Run("Equation 96 non-positive gains", () =>
{
    var r = Calculate(BuildInputs(100.0, -10.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.UtilizationFactorHeating.January, 1.0);
    Assert(r.HeatingBranchByMonth[0].Contains("Equation96", StringComparison.Ordinal), "Equation (96) branch missing.");
});

Run("Heating gamma above two gives zero demand", () =>
{
    var r = Calculate(BuildInputs(100.0, 250.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.HeatingDemand.January, 0.0);
    Assert(r.HeatingBranchByMonth[0].Contains("GammaAbove2", StringComparison.Ordinal), "Equation (81)/(84) branch missing.");
});

Run("Heating monthly balance equation 82", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 30.0)).Result!.Zones.Single();
    Nearly(r.HeatingDemand.January, 100.0 - r.UtilizationFactorHeating.January * 50.0);
});

Run("Annual heating is unrounded monthly sum", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 30.0)).Result!;
    Nearly(r.AnnualHeatingDemandKilowattHours, 12.0 * r.HeatingDemand.January);
});

Run("Equation 99 cooling utilization factor", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0)).Result!.Zones.Single();
    var expected = (1.0 - Math.Pow(2.0, -5.0)) / (1.0 - Math.Pow(2.0, -6.0));
    Nearly(r.UtilizationFactorCooling.January, expected);
    Assert(r.CoolingBranchByMonth[0].Contains("Equation99", StringComparison.Ordinal), "Equation (99) branch missing.");
});

Run("Equation 99 small positive gamma remains finite", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, -1e300, -1.0, 60.0)).Result!.Zones.Single();
    Assert(double.IsFinite(r.UtilizationFactorCooling.January), "Equation (99) small-gamma branch is non-finite.");
    Assert(r.UtilizationFactorCooling.January > 0.0 && r.UtilizationFactorCooling.January < 1e-299,
        "Equation (99) small-gamma branch lost its finite positive scale.");
});

Run("Equation 100 cooling gamma equals one", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 100.0, 60.0)).Result!.Zones.Single();
    Nearly(r.UtilizationFactorCooling.January, 5.0 / 6.0);
});

Run("Equation 101 cooling gamma non-positive", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, -100.0, 200.0, 60.0)).Result!.Zones.Single();
    Nearly(r.UtilizationFactorCooling.January, 1.0);
});

Run("Equation 89 correction tau at or below 90", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 90.0)).Result!.Zones.Single();
    Nearly(r.CoolingCorrectionFactor.January, 1.4);
});

Run("Equation 89 correction transition branch", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 110.0)).Result!.Zones.Single();
    Nearly(r.CoolingCorrectionFactor.January, 1.2);
});

Run("Equation 89 correction above 130", () =>
{
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 140.0)).Result!.Zones.Single();
    Nearly(r.CoolingCorrectionFactor.January, 1.0);
});

Run("Cooling shoulder month executes at inverse gamma equal two", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.Iso52016Reconciled,
    };
    var r = Calculate(BuildInputs(100.0, 50.0, 200.0, 100.0, 60.0), options).Result!.Zones.Single();
    Nearly(r.GainLossRatioCooling.January, 0.5);
    Nearly(r.CoolingDemand.January, 1.4 * (100.0 - r.UtilizationFactorCooling.January * 200.0));
    Assert(!r.CoolingBranchByMonth[0].Contains("CoolingZero", StringComparison.Ordinal), "Gamma=0.5 was incorrectly suppressed.");
});

Run("Cooling remains zero when inverse gamma is above two", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.Iso52016Reconciled,
    };
    var r = Calculate(BuildInputs(100.0, 50.0, 201.0, 100.0, 60.0), options).Result!.Zones.Single();
    Assert(1.0 / r.GainLossRatioCooling.January > 2.0, "Test setup did not enter the inverse-gamma-above-two branch.");
    Nearly(r.CoolingDemand.January, 0.0);
    Assert(r.CoolingBranchByMonth[0].Contains("CoolingZeroInverseGammaAbove2", StringComparison.Ordinal), "Inverse-gamma cooling eligibility branch missing.");
});

Run("Printed cooling balance preserves signed result", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.PrintedLossMinusUtilizedGains,
    };
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0), options).Result!.Zones.Single();
    Assert(r.CoolingDemand.January < 0.0, "Printed cooling expression was not preserved.");
});

Run("ISO52016-reconciled cooling balance is positive", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.Iso52016Reconciled,
    };
    var calc = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0), options);
    var r = calc.Result!.Zones.Single();
    Nearly(r.CoolingDemand.January, 1.4 * (200.0 - r.UtilizationFactorCooling.January * 100.0));
    HasDiagnostic(calc, "EAW-DEMAND-014", DiagnosticSeverity.Information);
});

Run("Absolute printed cooling audit branch", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.AbsolutePrintedMagnitudeAuditOnly,
    };
    var r = Calculate(BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0), options).Result!.Zones.Single();
    Assert(r.CoolingDemand.January > 0.0, "Absolute printed branch did not produce a positive magnitude.");
});

Run("Site climate trace uses equations 85 and 91", () =>
{
    var inputs = BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0, ModelClimateBasis.Site);
    var r = Calculate(inputs).Result!;
    Assert(r.Trace.Entries.Any(x => x.NormReference.Equation == "(85)"), "Equation (85) missing from site trace.");
    Assert(r.Trace.Entries.Any(x => x.NormReference.Equation == "(91)"), "Equation (91) missing from site trace.");
});

Run("Equation 95 zero branch rejects undefined division", () =>
{
    var inputs = BuildInputs(1e300, 1e-320, 100.0, 200.0, 60.0);
    var calc = Calculate(inputs);
    Assert(calc.Result is null, "Undefined equation (95) branch unexpectedly calculated.");
    HasDiagnostic(calc, "EAW-DEMAND-012", DiagnosticSeverity.Error);
});

Run("Equation 95 zero-demand audit limit", () =>
{
    var inputs = BuildInputs(1e300, 1e-320, 100.0, 200.0, 60.0);
    var options = MonthlyDemandCalculationOptions.Default with
    {
        Equation95ZeroPolicy = Equation95ZeroPolicy.ZeroDemandLimitAuditOnly,
    };
    var calc = Calculate(inputs, options);
    Nearly(calc.Result!.HeatingDemand.January, 0.0);
    HasDiagnostic(calc, "EAW-DEMAND-017", DiagnosticSeverity.Information);
});

Run("Missing upstream zone is blocked", () =>
{
    var inputs = BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0);
    var altered = inputs with { Gains = inputs.Gains with { Zones = Array.Empty<ZoneTotalHeatGainResult>() } };
    var options = MonthlyDemandCalculationOptions.Default with { RequireUpstreamClosure = false };
    var calc = Calculate(altered, options);
    Assert(calc.Result is null, "Missing zone unexpectedly calculated.");
    HasDiagnostic(calc, "EAW-DEMAND-008", DiagnosticSeverity.Error);
});

Run("Upstream closure mismatch is blocked", () =>
{
    var inputs = BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0);
    var altered = inputs with { Gains = inputs.Gains with { TotalGainsHeating = Energy(999.0) } };
    var calc = Calculate(altered);
    Assert(calc.Result is null, "Closure mismatch unexpectedly calculated.");
    HasDiagnostic(calc, "EAW-DEMAND-020", DiagnosticSeverity.Error);
});


Run("Non-cooled zone never converts gains into cooling demand", () =>
{
    var options = MonthlyDemandCalculationOptions.Default with
    {
        CoolingBalancePolicy = CoolingDemandBalancePolicy.Iso52016Reconciled,
    };
    var calc = Calculate(BuildInputs(100.0, 50.0, 0.0, 587.582, 146.45, isCooled: false), options);
    var r = calc.Result!.Zones.Single();
    Nearly(r.CoolingDemand.January, 0.0);
    Nearly(calc.Result.AnnualCoolingDemandKilowattHours, 0.0);
    Assert(r.CoolingBranchByMonth.All(x => x == "CoolingDisabledByZoneContract"), "Cooling-disabled branch was not retained for all months.");
    HasDiagnostic(calc, "EAW-DEMAND-022", DiagnosticSeverity.Information);
});

Run("Demand result is deterministic", () =>
{
    var inputs = BuildInputs(100.0, 50.0, 100.0, 200.0, 60.0);
    var a = Calculate(inputs).Result!;
    var b = Calculate(inputs).Result!;
    Assert(EawJson.ComputeCanonicalSha256(a) == EawJson.ComputeCanonicalSha256(b), "Monthly demand result is not deterministic.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"B 8110 MONTHLY DEMAND TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine("B 8110 MONTHLY DEMAND TESTS PASS: 28 cases");
return 0;

MonthlyDemandCalculation Calculate(TestInputs inputs, MonthlyDemandCalculationOptions? options = null) =>
    new B8110MonthlyDemandCalculator().Calculate(inputs.Prepared, inputs.HeatLosses, inputs.Gains, inputs.Storage, options);

TestInputs BuildInputs(
    double qLossHeating,
    double qGainHeating,
    double qLossCooling,
    double qGainCooling,
    double timeConstantHours,
    ModelClimateBasis climateBasis = ModelClimateBasis.Reference,
    bool isCooled = true)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(FindRepositoryFile("examples/minimal-project.contract-example.json")));
    var originalZone = project.UseZones.Single();
    var zone = originalZone with { IsCooled = isCooled };
    project = project with { UseZones = new[] { zone } };
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    if (!prepared.IsReadyForCalculation) throw new InvalidOperationException("Example project is not calculation-ready.");
    var emptyTrace = new CalculationTrace(Array.Empty<CalculationTraceEntry>());
    var duration = Duration(744.0);
    var temperature = Temperature(10.0);
    var zero = Energy(0.0);
    var qlh = Energy(qLossHeating);
    var qlc = Energy(qLossCooling);
    var zoneHeat = new ZoneMonthlyHeatLossResult(
        zone.Id,
        VentilationMode.Natural,
        20.0,
        26.0,
        true,
        duration,
        temperature,
        zero,
        zero,
        zero,
        zero,
        zero,
        zero,
        zero,
        zero,
        zero,
        zero,
        qlh,
        qlc,
        "test");
    var heat = new MonthlyHeatLossResult(
        project.RegulatoryContext.BuildingCategory,
        climateBasis,
        HeatingTransmissionBranchPolicy.SignedEquationAllMonths,
        duration,
        zero,
        zero,
        zero,
        zero,
        qlh,
        qlc,
        0.0,
        0.0,
        0.0,
        0.0,
        qlh.AnnualSum,
        qlc.AnnualSum,
        new[] { zoneHeat },
        emptyTrace);

    var qgh = Energy(qGainHeating);
    var qgc = Energy(qGainCooling);
    var zoneGain = new ZoneTotalHeatGainResult(
        zone.Id,
        zone.UsageProfileId,
        20.0,
        temperature,
        qgh,
        qgc,
        zero,
        zero,
        zero,
        zero,
        qgh,
        qgc,
        Enumerable.Repeat("test", 12).ToArray());
    var gains = new TotalHeatGainResult(
        project.RegulatoryContext.BuildingCategory,
        climateBasis,
        HeatingTransmissionGainPolicy.PrintedSignedEquationTerm,
        InternalGainScenarioBasis.ScenarioAdjusted,
        qgh,
        qgc,
        zero,
        zero,
        zero,
        zero,
        qgh,
        qgc,
        qgh.AnnualSum,
        qgc.AnnualSum,
        new[] { zoneGain },
        emptyTrace);

    var tau = Time(timeConstantHours);
    var conductance = Conductance(1.0);
    var zoneStorage = new ZoneThermalStorageResult(
        zone.Id,
        zone.ConstructionMassClass,
        EffectiveHeatCapacityMethod.SimplifiedConstructionMassClass,
        zone.ConditionedGrossVolumeCubicMetres,
        10.0,
        null,
        2400.0,
        1.0,
        1.0,
        conductance,
        conductance,
        tau,
        tau);
    var storage = new ThermalStorageResult(2400.0, tau, tau, new[] { zoneStorage }, emptyTrace);
    return new TestInputs(prepared, heat, gains, storage);
}

MonthlyValues<EnergyKWh> Energy(double value) => new(Enumerable.Repeat(value, 12));
MonthlyValues<DurationHours> Duration(double value) => new(Enumerable.Repeat(value, 12));
MonthlyValues<TemperatureCelsius> Temperature(double value) => new(Enumerable.Repeat(value, 12));
MonthlyValues<TimeConstantHours> Time(double value) => new(Enumerable.Repeat(value, 12));
MonthlyValues<ThermalConductanceWattsPerKelvin> Conductance(double value) => new(Enumerable.Repeat(value, 12));

string FindRepositoryFile(string relativePath)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidate)) return candidate;
        directory = directory.Parent;
    }
    throw new FileNotFoundException(relativePath);
}

void Run(string name, Action action)
{
    try { action(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures.Add($"FAIL {name}: {ex.Message}"); }
}

void HasDiagnostic(MonthlyDemandCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}.");

void Nearly(double actual, double expected, double tolerance = 1e-9)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance * Math.Max(1.0, Math.Abs(expected)))
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}.");
}

void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record TestInputs(
    PreparedEawProject Prepared,
    MonthlyHeatLossResult HeatLosses,
    TotalHeatGainResult Gains,
    ThermalStorageResult Storage);
