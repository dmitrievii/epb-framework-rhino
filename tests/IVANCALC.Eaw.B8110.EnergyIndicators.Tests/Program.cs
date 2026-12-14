using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();
var root = FindRepositoryRoot();

Run("Equation 104 mean U-value", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var result = Calculate(input).Result!;
    Nearly(result.MeanThermalTransmittanceWattsPerSquareMetreKelvin,
        input.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin / input.Geometry.ResolvedThermalEnvelopeAreaSquareMetres);
});

Run("Equation 105 HWB per BGF", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var result = Calculate(input).Result!;
    Nearly(result.SpecificAnnualHeatingDemandKilowattHoursPerSquareMetre,
        12000.0 / input.Geometry.ConditionedGrossFloorAreaSquareMetres);
});

Run("Equation 106 NWG equivalent 3 m floor area", () =>
{
    var input = BuildIndicatorInput("nonresidential-ngf-project.contract-example.json", 18000.0, 3000.0, 1500.0);
    var result = Calculate(input).Result!;
    Nearly(result.SpecificAnnualHeatingDemandNonResidentialKilowattHoursPerSquareMetre!.Value,
        18000.0 / (input.Geometry.ConditionedGrossVolumeCubicMetres / 3.0));
});

Run("Equation 106 is not applicable to residential", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    Assert(Calculate(input).Result!.SpecificAnnualHeatingDemandNonResidentialKilowattHoursPerSquareMetre is null,
        "Residential equation (106) result must be null.");
});

Run("Equation 107 KB per BGF", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var result = Calculate(input).Result!;
    Nearly(result.SpecificAnnualCoolingDemandKilowattHoursPerSquareMetre,
        2400.0 / input.Geometry.ConditionedGrossFloorAreaSquareMetres);
});

Run("Equation 108 KB star per volume", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var result = Calculate(input).Result!;
    Nearly(result.SpecificExternalCoolingDemandKilowattHoursPerCubicMetre,
        1200.0 / input.Geometry.ConditionedGrossVolumeCubicMetres);
});

Run("Annual values are not rounded before division", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12345.678901, 2345.678901, 345.678901);
    var result = Calculate(input).Result!;
    Nearly(result.SpecificAnnualHeatingDemandKilowattHoursPerSquareMetre,
        12345.678901 / input.Geometry.ConditionedGrossFloorAreaSquareMetres, 1e-13);
});

Run("Negative ordinary cooling demand is blocked", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, -1.0, 1200.0);
    var calculation = Calculate(input);
    Assert(calculation.Result is null, "Negative KB unexpectedly calculated.");
    Assert(calculation.Diagnostics.Any(x => x.Code == "EAW-IND-012"), "Expected EAW-IND-012.");
});

Run("Climate mismatch is blocked", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var altered = input with { External = input.External with { ClimateBasis = ClimateBasis.Site } };
    var calculation = Calculate(altered);
    Assert(calculation.Result is null, "Climate mismatch unexpectedly calculated.");
    Assert(calculation.Diagnostics.Any(x => x.Code == "EAW-IND-004"), "Expected EAW-IND-004.");
});

Run("Indicator trace contains equations 104 to 108", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var equations = Calculate(input).Result!.Trace.Entries.Select(x => x.NormReference.Equation).ToHashSet();
    foreach (var equation in new[] { "(104)", "(105)", "(106)", "(107)", "(108)" })
        Assert(equations.Contains(equation), $"Trace is missing {equation}.");
});

Run("Equation 108 scenario factory fixes nInf to 0.15", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var scenario = B8110ExternalCoolingScenarioFactory.Create(input.Prepared, input.Geometry);
    Assert(scenario.Ventilation.Zones.All(x => Math.Abs(x.InfiltrationAirChangeRatePerHour - 0.15) < 1e-12),
        "External scenario infiltration is not 0.15 1/h.");
});

Run("Equation 108 scenario factory sets ventilation rate to zero", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var scenario = B8110ExternalCoolingScenarioFactory.Create(input.Prepared, input.Geometry);
    Assert(scenario.Ventilation.Zones.All(x =>
        x.NaturalAirChangeRatesCooling.ToArray().All(v => v == 0.0) &&
        x.MechanicalAirChangeRatesCooling.ToArray().All(v => v == 0.0)),
        "External scenario contains a non-zero ventilation air-change rate.");
});

Run("Equation 108 scenario factory sets internal gains to zero", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var scenario = B8110ExternalCoolingScenarioFactory.Create(input.Prepared, input.Geometry);
    Assert(scenario.InternalGains.AdjustedInternalGainsCooling.ToArray().All(v => v == 0.0),
        "External scenario internal gains are not zero.");
});

Run("External scenario infiltration conductance uses effective volume", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var scenario = B8110ExternalCoolingScenarioFactory.Create(input.Prepared, input.Geometry);
    var zone = scenario.Ventilation.Zones.Single();
    Nearly(zone.InfiltrationConductance.January, 0.34 * zone.EffectiveAirVolumeCubicMetres * 0.15);
});

Run("Equation 108 natural-mode heat loss retains prescribed infiltration", () =>
{
    var project = LoadProject("nonresidential-ngf-project.contract-example.json");
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    Assert(prepared.IsReadyForCalculation, "Non-residential example is not calculation-ready.");
    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var geometry = new B8110GeometryCalculator().Calculate(prepared).Result!;
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry).Result!;
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(ClimateBasis.Reference, null, null, surfaces));
    var solar = new B8110SolarHeatGainCalculator().Calculate(prepared, climate).Result!;
    var calculation = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(prepared, climate, geometry, transmission, solar);
    Assert(calculation.Result is not null, string.Join(" | ", calculation.Diagnostics.Select(x => $"{x.Code}:{x.Message}")));
    var heatLossTrace = calculation.Result!.Trace.Entries.Single(x => x.StepId == "B8110-HLOSS-Z1-EQ-047-060");
    Assert(heatLossTrace.NumericOutputs["Q_V_c_January_kWh"] != 0.0,
        "Equation (108) prescribed nInf=0.15 was omitted from natural-mode ventilation heat transfer.");
});

Run("Indicator result is deterministic", () =>
{
    var input = BuildIndicatorInput("minimal-project.contract-example.json", 12000.0, 2400.0, 1200.0);
    var a = Calculate(input).Result!;
    var b = Calculate(input).Result!;
    Assert(EawJson.ComputeCanonicalSha256(a) == EawJson.ComputeCanonicalSha256(b), "Indicator result is not deterministic.");
});

Run("Equation 108 preserves explicit H5057-resolved airflow validation context", () =>
{
    var baseProject = LoadProject("nonresidential-ngf-project.contract-example.json");
    var ventilation = baseProject.VentilationDefinitions.Single();
    var project = baseProject with
    {
        VentilationDefinitions = new[]
        {
            ventilation with
            {
                Mode = VentilationMode.Mechanical,
                MechanicalAirFlowCubicMetresPerHour = null,
                MechanicalVentilatedVolumeFraction = 1.0
            }
        }
    };
    var validationOptions = new EawProjectValidationOptions(
        AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: true);
    var prepared = EawProjectPreparationService.Prepare(project, validationOptions);
    Assert(prepared.IsReadyForCalculation, string.Join(" | ", prepared.Validation.Diagnostics.Select(x => $"{x.Code}:{x.Message}")));

    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var geometry = new B8110GeometryCalculator().Calculate(prepared).Result!;
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry).Result!;
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(ClimateBasis.Reference, null, null, surfaces));
    var solar = new B8110SolarHeatGainCalculator().Calculate(prepared, climate).Result!;
    var options = ExternalCoolingDemandCalculationOptions.Default with
    {
        AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = true
    };
    var calculation = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(prepared, climate, geometry, transmission, solar, options);
    Assert(calculation.Result is not null, string.Join(" | ", calculation.Diagnostics.Select(x => $"{x.Code}:{x.Message}")));
    Assert(!calculation.Diagnostics.Any(x => x.Code == "EAW-VENT-007"), "Equation 108 derived scenario lost the upstream H 5057 airflow-resolution validation context.");
});

Run("Full external cooling scenario pipeline executes", () =>
{
    var project = LoadProject("nonresidential-ngf-project.contract-example.json");
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    Assert(prepared.IsReadyForCalculation, "Minimal project is not calculation-ready.");
    var repository = new At2025ClimateDataRepository();
    var profiles = new At2025UsageProfileService(repository);
    var geometry = new B8110GeometryCalculator().Calculate(prepared).Result!;
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry).Result!;
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees))
        .ToArray();
    var climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(ClimateBasis.Reference, null, null, surfaces));
    var solar = new B8110SolarHeatGainCalculator().Calculate(prepared, climate).Result!;
    var calculation = new B8110ExternalCoolingDemandCalculator(profiles).Calculate(prepared, climate, geometry, transmission, solar);
    Assert(calculation.Result is not null, string.Join(" | ", calculation.Diagnostics.Select(x => $"{x.Code}:{x.Message}")));
    Assert(calculation.Result!.AnnualCoolingDemandKilowattHours >= 0.0, "External cooling demand is negative.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"B 8110 ENERGY INDICATOR TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine("B 8110 ENERGY INDICATOR TESTS PASS: 18 cases");
return 0;

B8110EnergyIndicatorCalculation Calculate(IndicatorInput input) =>
    new B8110EnergyIndicatorCalculator().Calculate(
        input.Prepared, input.Geometry, input.Transmission, input.Monthly, input.External);

IndicatorInput BuildIndicatorInput(string example, double annualHeating, double annualCooling, double annualExternal)
{
    var project = LoadProject(example);
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    Assert(prepared.IsReadyForCalculation, $"Example '{example}' is not calculation-ready.");
    var geometry = new B8110GeometryCalculator().Calculate(prepared).Result!;
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry).Result!;
    var zeroTrace = new CalculationTrace(Array.Empty<CalculationTraceEntry>());
    var monthly = new MonthlyDemandResult(
        project.RegulatoryContext.BuildingCategory,
        ClimateBasis.Reference,
        CoolingDemandBalancePolicy.Iso52016Reconciled,
        Equation95ZeroPolicy.RejectUndefined,
        Energy(annualHeating / 12.0),
        Energy(annualCooling / 12.0),
        annualHeating,
        annualCooling,
        Array.Empty<ZoneMonthlyDemandResult>(),
        zeroTrace);
    var external = new ExternalCoolingDemandResult(
        project.RegulatoryContext.BuildingCategory,
        ClimateBasis.Reference,
        ExternalCoolingScenarioDefinition.Normative,
        CoolingDemandBalancePolicy.Iso52016Reconciled,
        Energy(annualExternal / 12.0),
        annualExternal,
        Array.Empty<ZoneExternalCoolingDemandResult>(),
        zeroTrace);
    return new IndicatorInput(prepared, geometry, transmission, monthly, external);
}

EawProject LoadProject(string name) =>
    EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root, "examples", name)));

static MonthlyValues<EnergyKWh> Energy(double value) => new(Enumerable.Repeat(value, 12));

void Run(string name, Action action)
{
    try { action(); }
    catch (Exception exception) { failures.Add($"{name}: {exception.Message}"); }
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Nearly(double actual, double expected, double tolerance = 1e-10)
{
    if (Math.Abs(actual - expected) > tolerance * Math.Max(1.0, Math.Max(Math.Abs(actual), Math.Abs(expected))))
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}.");
}

static string FindRepositoryRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "IVANCALC.Eaw.sln"))) return directory.FullName;
        directory = directory.Parent;
    }
    throw new DirectoryNotFoundException("Repository root not found.");
}

sealed record IndicatorInput(
    PreparedEawProject Prepared,
    IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryResult Geometry,
    IVANCALC.Eaw.Core.Calculation.Transmission.TransmissionConductanceResult Transmission,
    MonthlyDemandResult Monthly,
    ExternalCoolingDemandResult External);
