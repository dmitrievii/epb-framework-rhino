using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Residential equation 48 signed transmission", () =>
{
    var context = BuildContext(ResidentialProject(), ConstantClimate(0.0));
    var zone = context.Calculation.Result!.Zones.Single();
    var expected = context.Transmission.Zones.Single().TotalTransmissionConductanceHeatingWattsPerKelvin * 20.0 * 744.0 / 1000.0;
    Nearly(zone.TransmissionHeatTransferHeating.January, expected);
});

Run("Residential equation 50 ventilation", () =>
{
    var context = BuildContext(ResidentialProject(), ConstantClimate(0.0));
    var zone = context.Calculation.Result!.Zones.Single();
    var expected = context.Ventilation.Zones.Single().TotalConductanceHeating.January * 20.0 * 744.0 / 1000.0;
    Nearly(zone.VentilationHeatTransferHeating.January, expected);
});

Run("Equation 47 total closure", () =>
{
    var result = BuildContext(ResidentialProject(), ConstantClimate(0.0)).Calculation.Result!;
    Nearly(result.TotalHeatTransferHeating.January,
        result.TransmissionHeatTransferHeating.January + result.VentilationHeatTransferHeating.January);
    Nearly(result.AnnualTotalHeatTransferHeatingKilowattHours, result.TotalHeatTransferHeating.AnnualSum);
});

Run("Signed equation preserves negative warm-month transfer", () =>
{
    var result = BuildContext(ResidentialProject(), ConstantClimate(25.0)).Calculation.Result!;
    Assert(result.TransmissionHeatTransferHeating.January < 0.0, "Signed policy clipped a negative transmission term.");
    HasDiagnostic(BuildContext(ResidentialProject(), ConstantClimate(25.0)).Calculation, "EAW-HLOSS-013", DiagnosticSeverity.Information);
});

Run("Positive-loss policy clips warm-month transmission", () =>
{
    var options = new MonthlyHeatLossCalculationOptions(HeatingTransmissionBranchPolicy.PositiveLossOnly, true);
    var result = BuildContext(ResidentialProject(), ConstantClimate(25.0), options).Calculation.Result!;
    Nearly(result.TransmissionHeatTransferHeating.January, 0.0);
    Assert(result.VentilationHeatTransferHeating.January < 0.0, "The policy incorrectly clipped ventilation, which is outside equation (48)." );
});

Run("Literal printed condition is explicit and warned", () =>
{
    var options = new MonthlyHeatLossCalculationOptions(HeatingTransmissionBranchPolicy.LiteralPrintedCondition, true);
    var cold = BuildContext(ResidentialProject(), ConstantClimate(0.0), options).Calculation;
    Nearly(cold.Result!.TransmissionHeatTransferHeating.January, 0.0);
    var warm = BuildContext(ResidentialProject(), ConstantClimate(25.0), options).Calculation;
    Assert(warm.Result!.TransmissionHeatTransferHeating.January < 0.0, "Literal condition did not preserve the printed branch.");
    HasDiagnostic(warm, "EAW-HLOSS-012", DiagnosticSeverity.Warning);
});

Run("Non-residential natural equations 51 52 57 58", () =>
{
    var context = BuildContext(NonResidentialNaturalProject(cooled: true), ConstantClimate(10.0));
    var zone = context.Calculation.Result!.Zones.Single();
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    var deltaH = profile.HeatingSetpointCelsius - 10.0;
    var deltaC = profile.CoolingSetpointCelsius!.Value - 10.0;
    Nearly(zone.NaturalVentilationHeatTransferHeating.January,
        context.Ventilation.Zones.Single().NaturalConductanceHeating.January * deltaH * context.Calculation.Result!.MonthDurationHours.January / 1000.0);
    Nearly(zone.VentilationHeatTransferHeating.January, zone.NaturalVentilationHeatTransferHeating.January);
    Nearly(zone.VentilationHeatTransferCooling.January,
        context.Ventilation.Zones.Single().NaturalConductanceCooling.January * deltaC * context.Calculation.Result!.MonthDurationHours.January / 1000.0);
});

Run("Non-residential cooling equation 49", () =>
{
    var context = BuildContext(NonResidentialNaturalProject(cooled: true), ConstantClimate(30.0));
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    var expected = context.Transmission.Zones.Single().TotalTransmissionConductanceCoolingWattsPerKelvin
        * (profile.CoolingSetpointCelsius!.Value - 30.0) * context.Calculation.Result!.MonthDurationHours.January / 1000.0;
    Nearly(context.Calculation.Result!.TransmissionHeatTransferCooling.January, expected);
});

Run("Uncooled zone has zero cooling branch", () =>
{
    var result = BuildContext(NonResidentialNaturalProject(cooled: false), ConstantClimate(30.0)).Calculation.Result!;
    Nearly(result.TotalHeatTransferCooling.AnnualSum, 0.0);
});

Run("Standard month durations sum to 8760 hours", () =>
{
    var result = BuildContext(ResidentialProject(), ConstantClimate(0.0)).Calculation.Result!;
    Nearly(result.MonthDurationHours.AnnualSum, 8760.0);
    Nearly(result.MonthDurationHours.February, 672.0);
});

Run("Trace contains equations 47 to 60 contract", () =>
{
    var result = BuildContext(NonResidentialNaturalProject(cooled: true), ConstantClimate(10.0)).Calculation.Result!;
    Assert(result.Trace.Entries.Any(x => x.NormReference.Equation == "(47)"), "Trace is missing equation (47)." );
    var text = string.Join(";", result.Trace.Entries.SelectMany(x => x.TextInputs.Values));
    foreach (var equation in new[] { "(48)", "(49)", "(51)", "(52)", "(57)", "(58)" })
        Assert(text.Contains(equation, StringComparison.Ordinal), $"Trace is missing {equation}." );
});

Run("Deterministic result", () =>
{
    var first = BuildContext(ResidentialProject(), ConstantClimate(0.0)).Calculation.Result!;
    var second = BuildContext(ResidentialProject(), ConstantClimate(0.0)).Calculation.Result!;
    Assert(EawJson.ComputeCanonicalSha256(first) == EawJson.ComputeCanonicalSha256(second), "Monthly heat-loss result is not deterministic." );
});

Run("Invalid prepared project blocks calculation", () =>
{
    var valid = BuildContext(ResidentialProject(), ConstantClimate(0.0));
    var project = ResidentialProject() with { UseZones = Array.Empty<EawUseZone>() };
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var calculation = new B8110MonthlyHeatLossCalculator(Profiles()).Calculate(
        prepared,
        valid.Climate,
        valid.Transmission,
        valid.Ventilation);
    Assert(calculation.Result is null, "Invalid project unexpectedly calculated." );
    HasDiagnostic(calculation, "EAW-HLOSS-001", DiagnosticSeverity.Error);
});

Run("Missing upstream zone blocks calculation", () =>
{
    var context = BuildContext(ResidentialProject(), ConstantClimate(0.0));
    var emptyTransmission = context.Transmission with { Zones = Array.Empty<IVANCALC.Eaw.Core.Calculation.Transmission.ZoneTransmissionResult>() };
    var calculation = new B8110MonthlyHeatLossCalculator(Profiles()).Calculate(
        context.Prepared, context.Climate, emptyTransmission, context.Ventilation,
        new MonthlyHeatLossCalculationOptions(HeatingTransmissionBranchPolicy.SignedEquationAllMonths, false));
    Assert(calculation.Result is null, "Missing transmission zone unexpectedly calculated." );
    HasDiagnostic(calculation, "EAW-HLOSS-007", DiagnosticSeverity.Error);
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"B 8110 MONTHLY HEAT-LOSS TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine("B 8110 MONTHLY HEAT-LOSS TESTS PASS: 14 cases");
return 0;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures.Add($"FAIL {name}: {ex.Message}"); }
}

TestContext BuildContext(
    EawProject project,
    ClimateResult climate,
    MonthlyHeatLossCalculationOptions? options = null)
{
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var geometryCalculation = new B8110GeometryCalculator().Calculate(prepared);
    Assert(geometryCalculation.Result is not null, "Geometry calculation failed." );
    var transmissionCalculation = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometryCalculation.Result!);
    Assert(transmissionCalculation.Result is not null, "Transmission calculation failed." );
    var ventilationCalculation = new B8110VentilationConductanceCalculator(Profiles()).Calculate(prepared, geometryCalculation.Result!);
    Assert(ventilationCalculation.Result is not null, "Ventilation calculation failed." );
    var calculation = new B8110MonthlyHeatLossCalculator(Profiles()).Calculate(
        prepared,
        climate,
        transmissionCalculation.Result!,
        ventilationCalculation.Result!,
        options);
    Assert(calculation.Result is not null, "Monthly heat-loss calculation failed." );
    return new TestContext(prepared, climate, transmissionCalculation.Result!, ventilationCalculation.Result!, calculation);
}

EawProject ResidentialProject()
{
    var path = FindRepositoryFile("examples/minimal-project.contract-example.json");
    return EawJson.DeserializeProject(File.ReadAllText(path));
}

EawProject NonResidentialNaturalProject(bool cooled)
{
    var project = ResidentialProject();
    return project with
    {
        RegulatoryContext = project.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        UseZones = new[]
        {
            project.UseZones.Single() with
            {
                UsageProfileId = new UsageProfileId("OFFICE"),
                IsCooled = cooled,
                ConditionedNetFloorAreaSquareMetres = 64.0,
            }
        },
        Building = project.Building with
        {
            ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
            ConditionedNetFloorAreaSquareMetres = 64.0,
        },
    };
}

ClimateResult ConstantClimate(double temperatureCelsius)
{
    var source = new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(
        new ClimateServiceRequest(ClimateBasis.Reference, null, null));
    return new ClimateResult(
        source.Basis,
        new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(temperatureCelsius, 12)),
        source.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,
        source.MonthlyDailyTemperatureAmplitudeKelvin,
        source.MonthlyTemperatureAmplitudeKelvin,
        source.NormalOutdoorTemperatureCelsius,
        source.NormalSummerOutdoorTemperatureCelsius,
        source.ClimateRegionCode,
        source.Location,
        source.SurfaceIrradiation,
        source.Provenance);
}

At2025UsageProfileService Profiles() => new(new At2025ClimateDataRepository());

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

void HasDiagnostic(MonthlyHeatLossCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}." );

void Nearly(double actual, double expected, double tolerance = 1e-9)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance * Math.Max(1.0, Math.Abs(expected)))
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}." );
}

void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record TestContext(
    PreparedEawProject Prepared,
    ClimateResult Climate,
    IVANCALC.Eaw.Core.Calculation.Transmission.TransmissionConductanceResult Transmission,
    IVANCALC.Eaw.Core.Calculation.Ventilation.VentilationConductanceResult Ventilation,
    MonthlyHeatLossCalculation Calculation);
