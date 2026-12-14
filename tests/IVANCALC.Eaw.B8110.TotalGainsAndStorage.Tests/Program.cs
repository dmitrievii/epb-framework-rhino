using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Equation 61 cold-month assembly", () =>
{
    var c = BuildContext(Project(), 0.0);
    var r = CalculateTotal(c).Result!.Zones.Single();
    Nearly(r.TotalGainsHeating.January, r.InternalGainsHeating.January + r.SolarGainsHeating.January);
    Assert(r.HeatingBranchByMonth[0] == "Equation61", "January did not use equation (61)." );
});

Run("Equation 62 printed signed term", () =>
{
    var c = BuildContext(Project(), 25.0);
    var calc = CalculateTotal(c);
    var r = calc.Result!.Zones.Single();
    var expected = c.Transmission.Zones.Single().TotalTransmissionConductanceHeatingWattsPerKelvin
        * (r.HeatingSetpointCelsius - 25.0) * 744.0 / 1000.0;
    Nearly(r.Equation62SignedTransmissionTerm.January, expected);
    Nearly(r.AppliedTransmissionGainHeating.January, expected);
    Nearly(r.TotalGainsHeating.January, r.InternalGainsHeating.January + r.SolarGainsHeating.January + expected);
    HasTotalGainDiagnostic(calc, "EAW-TGAIN-012", DiagnosticSeverity.Warning);
});

Run("Equation 62 positive-magnitude audit branch", () =>
{
    var c = BuildContext(Project(), 25.0);
    var options = new TotalHeatGainCalculationOptions(
        HeatingTransmissionGainPolicy.PositiveMagnitudeAuditOnly,
        InternalGainScenarioBasis.ScenarioAdjusted,
        true);
    var calc = CalculateTotal(c, options);
    var r = calc.Result!.Zones.Single();
    Nearly(r.AppliedTransmissionGainHeating.January, -r.Equation62SignedTransmissionTerm.January);
    HasTotalGainDiagnostic(calc, "EAW-TGAIN-013", DiagnosticSeverity.Information);
});

Run("Equation 62 exclusion audit branch", () =>
{
    var c = BuildContext(Project(), 25.0);
    var options = new TotalHeatGainCalculationOptions(
        HeatingTransmissionGainPolicy.ExcludeTransmissionGainAuditOnly,
        InternalGainScenarioBasis.ScenarioAdjusted,
        true);
    var r = CalculateTotal(c, options).Result!.Zones.Single();
    Nearly(r.AppliedTransmissionGainHeating.January, 0.0);
});

Run("Cooling total uses cooling internal and solar vectors", () =>
{
    var c = BuildContext(Project(), 25.0);
    var internalCooling = Month(12.0);
    var solarCooling = Month(30.0);
    var zi = c.Internal.Zones.Single() with
    {
        NormativeInternalGainsCooling = internalCooling,
        AdjustedInternalGainsCooling = internalCooling,
    };
    var internalResult = c.Internal with
    {
        NormativeInternalGainsCooling = internalCooling,
        AdjustedInternalGainsCooling = internalCooling,
        Zones = new[] { zi },
    };
    var zs = c.Solar.Zones.Single() with
    {
        TotalSolarGainsCooling = solarCooling,
        TransparentSolarGainsCooling = solarCooling,
    };
    var solarResult = c.Solar with
    {
        TotalSolarGainsCooling = solarCooling,
        TransparentSolarGainsCooling = solarCooling,
        Zones = new[] { zs },
    };
    var calc = new B8110TotalHeatGainCalculator(Profiles()).Calculate(
        c.Prepared, c.Climate, c.Transmission, internalResult, solarResult);
    Nearly(calc.Result!.TotalGainsCooling.January, 42.0);
});

Run("Normative and adjusted internal-gain bases remain separate", () =>
{
    var c = BuildContext(Project(), 0.0);
    var adjusted = Add(c.Internal.NormativeInternalGainsHeating, 10.0);
    var zi = c.Internal.Zones.Single() with { AdjustedInternalGainsHeating = adjusted };
    var input = c.Internal with
    {
        AdjustedInternalGainsHeating = adjusted,
        AnnualAdjustedInternalGainsHeatingKilowattHours = adjusted.AnnualSum,
        Zones = new[] { zi },
    };
    var adjustedResult = new B8110TotalHeatGainCalculator(Profiles()).Calculate(
        c.Prepared, c.Climate, c.Transmission, input, c.Solar,
        new TotalHeatGainCalculationOptions(HeatingTransmissionGainPolicy.PrintedSignedEquationTerm, InternalGainScenarioBasis.ScenarioAdjusted, true)).Result!;
    var normativeResult = new B8110TotalHeatGainCalculator(Profiles()).Calculate(
        c.Prepared, c.Climate, c.Transmission, input, c.Solar,
        new TotalHeatGainCalculationOptions(HeatingTransmissionGainPolicy.PrintedSignedEquationTerm, InternalGainScenarioBasis.NormativeOnly, true)).Result!;
    Nearly(adjustedResult.TotalGainsHeating.January - normativeResult.TotalGainsHeating.January, 10.0);
});

Run("Total-gain category mismatch is blocked", () =>
{
    var c = BuildContext(Project(), 0.0);
    var internalResult = c.Internal with { BuildingCategory = BuildingCategory.NonResidentialBuilding };
    var calc = new B8110TotalHeatGainCalculator(Profiles()).Calculate(c.Prepared, c.Climate, c.Transmission, internalResult, c.Solar);
    Assert(calc.Result is null, "Category mismatch unexpectedly calculated." );
    HasTotalGainDiagnostic(calc, "EAW-TGAIN-002", DiagnosticSeverity.Error);
});

Run("Missing total-gain upstream zone is blocked", () =>
{
    var c = BuildContext(Project(), 0.0);
    var transmission = c.Transmission with { Zones = Array.Empty<ZoneTransmissionResult>() };
    var calc = new B8110TotalHeatGainCalculator(Profiles()).Calculate(
        c.Prepared, c.Climate, transmission, c.Internal, c.Solar,
        new TotalHeatGainCalculationOptions(HeatingTransmissionGainPolicy.PrintedSignedEquationTerm, InternalGainScenarioBasis.ScenarioAdjusted, false));
    Assert(calc.Result is null, "Missing upstream zone unexpectedly calculated." );
    HasTotalGainDiagnostic(calc, "EAW-TGAIN-008", DiagnosticSeverity.Error);
});

Run("Total-gain trace identifies equations 61 and 62", () =>
{
    var cold = CalculateTotal(BuildContext(Project(), 0.0)).Result!;
    var warm = CalculateTotal(BuildContext(Project(), 25.0)).Result!;
    Assert(cold.Trace.Entries.Any(x => x.NormReference.Equation == "(61)"), "Equation (61) missing from trace." );
    Assert(warm.Trace.Entries.Any(x => x.NormReference.Equation == "(62)"), "Equation (62) missing from trace." );
});

Run("Light construction equation 78", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Light), 0.0);
    var r = CalculateStorage(c).Result!.Zones.Single();
    Nearly(r.VolumetricHeatCapacityFactorWattHoursPerCubicMetreKelvin!.Value, 10.0);
    Nearly(r.EffectiveHeatCapacityWattHoursPerKelvin, 10.0 * c.Project.UseZones.Single().ConditionedGrossVolumeCubicMetres);
});

Run("Medium construction equation 78", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Medium), 0.0);
    Nearly(CalculateStorage(c).Result!.Zones.Single().EffectiveHeatCapacityWattHoursPerKelvin, 20.0 * 240.0);
});

Run("Heavy construction equation 78", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Heavy), 0.0);
    Nearly(CalculateStorage(c).Result!.Zones.Single().EffectiveHeatCapacityWattHoursPerKelvin, 30.0 * 240.0);
});

Run("Explicit heat capacity converts kJ/K to Wh/K", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.ExplicitHeatCapacity, 7200.0), 0.0);
    var r = CalculateStorage(c).Result!.Zones.Single();
    Assert(r.EffectiveHeatCapacityMethod == EffectiveHeatCapacityMethod.ExplicitPreparedValue, "Explicit method not retained." );
    Nearly(r.EffectiveHeatCapacityWattHoursPerKelvin, 2000.0);
});

Run("Equation 77 heating time constant", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Light), 0.0);
    var r = CalculateStorage(c).Result!.Zones.Single();
    var denominator = c.Transmission.Zones.Single().TotalTransmissionConductanceHeatingWattsPerKelvin
        + c.Ventilation.Zones.Single().TotalConductanceHeating.January;
    Nearly(r.TimeConstantHeatingHours.January, r.EffectiveHeatCapacityWattHoursPerKelvin / denominator);
});

Run("Equation 77 cooling time constant", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Heavy), 0.0);
    var r = CalculateStorage(c).Result!.Zones.Single();
    var denominator = c.Transmission.Zones.Single().TotalTransmissionConductanceCoolingWattsPerKelvin
        + c.Ventilation.Zones.Single().TotalConductanceCooling.January;
    Nearly(r.TimeConstantCoolingHours.January, r.EffectiveHeatCapacityWattHoursPerKelvin / denominator);
});

Run("Aggregate time constant uses aggregate C and conductance", () =>
{
    var c = BuildContext(Project(ConstructionMassClass.Medium), 0.0);
    var r = CalculateStorage(c).Result!;
    var denominator = c.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin
        + c.Ventilation.TotalConductanceHeating.January;
    Nearly(r.AggregateTimeConstantHeatingHours.January, r.EffectiveHeatCapacityWattHoursPerKelvin / denominator);
});

Run("Monthly ventilation changes monthly time constant", () =>
{
    var c = BuildContext(Project(), 0.0);
    var zoneV = c.Ventilation.Zones.Single();
    var varied = new MonthlyValues<ThermalConductanceWattsPerKelvin>(new[]
    {
        zoneV.TotalConductanceHeating.January, zoneV.TotalConductanceHeating.February * 2.0,
        zoneV.TotalConductanceHeating.March, zoneV.TotalConductanceHeating.April,
        zoneV.TotalConductanceHeating.May, zoneV.TotalConductanceHeating.June,
        zoneV.TotalConductanceHeating.July, zoneV.TotalConductanceHeating.August,
        zoneV.TotalConductanceHeating.September, zoneV.TotalConductanceHeating.October,
        zoneV.TotalConductanceHeating.November, zoneV.TotalConductanceHeating.December,
    });
    var ventilation = c.Ventilation with
    {
        TotalConductanceHeating = varied,
        Zones = new[] { zoneV with { TotalConductanceHeating = varied } },
    };
    var result = new B8110ThermalStorageCalculator().Calculate(c.Prepared, c.Transmission, ventilation).Result!;
    Assert(result.Zones.Single().TimeConstantHeatingHours.February < result.Zones.Single().TimeConstantHeatingHours.January,
        "Higher February ventilation did not reduce time constant." );
});

Run("Missing thermal-storage upstream zone is blocked", () =>
{
    var c = BuildContext(Project(), 0.0);
    var t = c.Transmission with { Zones = Array.Empty<ZoneTransmissionResult>() };
    var calc = new B8110ThermalStorageCalculator().Calculate(
        c.Prepared, t, c.Ventilation, new ThermalStorageCalculationOptions(false));
    Assert(calc.Result is null, "Missing thermal-storage zone unexpectedly calculated." );
    HasThermalStorageDiagnostic(calc, "EAW-TSTORE-005", DiagnosticSeverity.Error);
});

Run("Zero equation 77 denominator is blocked", () =>
{
    var c = BuildContext(Project(), 0.0);
    var tz = c.Transmission.Zones.Single() with
    {
        TotalTransmissionConductanceHeatingWattsPerKelvin = 0.0,
        TotalTransmissionConductanceCoolingWattsPerKelvin = 0.0,
    };
    var t = c.Transmission with
    {
        TotalTransmissionConductanceHeatingWattsPerKelvin = 0.0,
        TotalTransmissionConductanceCoolingWattsPerKelvin = 0.0,
        Zones = new[] { tz },
    };
    var vz = c.Ventilation.Zones.Single() with
    {
        TotalConductanceHeating = Conductance(0.0),
        TotalConductanceCooling = Conductance(0.0),
    };
    var v = c.Ventilation with
    {
        TotalConductanceHeating = Conductance(0.0),
        TotalConductanceCooling = Conductance(0.0),
        Zones = new[] { vz },
    };
    var calc = new B8110ThermalStorageCalculator().Calculate(c.Prepared, t, v, new ThermalStorageCalculationOptions(false));
    Assert(calc.Result is null, "Zero denominator unexpectedly calculated." );
    HasThermalStorageDiagnostic(calc, "EAW-TSTORE-007", DiagnosticSeverity.Error);
});

Run("Thermal-storage trace identifies equations 77 and 78", () =>
{
    var r = CalculateStorage(BuildContext(Project(), 0.0)).Result!;
    var trace = string.Join(";", r.Trace.Entries.Select(x => x.NormReference.Equation));
    Assert(trace.Contains("(77)", StringComparison.Ordinal), "Equation (77) missing from trace." );
    Assert(r.Trace.Entries.SelectMany(x => x.TextInputs.Values).Any(x => x.Contains("(78)", StringComparison.Ordinal)), "Equation (78) missing from trace metadata." );
});

Run("Deterministic total-gain and storage results", () =>
{
    var c = BuildContext(Project(), 0.0);
    var gainA = CalculateTotal(c).Result!;
    var gainB = CalculateTotal(c).Result!;
    var storeA = CalculateStorage(c).Result!;
    var storeB = CalculateStorage(c).Result!;
    Assert(EawJson.ComputeCanonicalSha256(gainA) == EawJson.ComputeCanonicalSha256(gainB), "Total-gain result is not deterministic." );
    Assert(EawJson.ComputeCanonicalSha256(storeA) == EawJson.ComputeCanonicalSha256(storeB), "Thermal-storage result is not deterministic." );
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"B 8110 TOTAL-GAIN AND THERMAL-STORAGE TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}

Console.WriteLine("B 8110 TOTAL-GAIN AND THERMAL-STORAGE TESTS PASS: 21 cases");
return 0;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures.Add($"FAIL {name}: {ex.Message}"); }
}

TestContext BuildContext(EawProject project, double outdoorTemperatureCelsius)
{
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var geometry = new B8110GeometryCalculator().Calculate(prepared).Result
        ?? throw new InvalidOperationException("Geometry calculation failed.");
    var transmission = new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry).Result
        ?? throw new InvalidOperationException("Transmission calculation failed.");
    var ventilation = new B8110VentilationConductanceCalculator(Profiles()).Calculate(prepared, geometry).Result
        ?? throw new InvalidOperationException("Ventilation calculation failed.");
    var climate = Climate(project, outdoorTemperatureCelsius);
    var internalGains = new B8110InternalHeatGainCalculator(Profiles()).Calculate(prepared).Result
        ?? throw new InvalidOperationException("Internal-gain calculation failed.");
    var solarGains = new B8110SolarHeatGainCalculator().Calculate(prepared, climate).Result
        ?? throw new InvalidOperationException("Solar-gain calculation failed.");
    return new TestContext(project, prepared, climate, transmission, ventilation, internalGains, solarGains);
}

TotalHeatGainCalculation CalculateTotal(TestContext context, TotalHeatGainCalculationOptions? options = null) =>
    new B8110TotalHeatGainCalculator(Profiles()).Calculate(
        context.Prepared,
        context.Climate,
        context.Transmission,
        context.Internal,
        context.Solar,
        options);

ThermalStorageCalculation CalculateStorage(TestContext context) =>
    new B8110ThermalStorageCalculator().Calculate(context.Prepared, context.Transmission, context.Ventilation);

EawProject Project(ConstructionMassClass massClass = ConstructionMassClass.Light, double? explicitCapacityKiloJoulesPerKelvin = null)
{
    var path = FindRepositoryFile("examples/minimal-project.contract-example.json");
    var project = EawJson.DeserializeProject(File.ReadAllText(path));
    var zone = project.UseZones.Single() with
    {
        ConstructionMassClass = massClass,
        EffectiveHeatCapacityKiloJoulesPerKelvin = explicitCapacityKiloJoulesPerKelvin,
    };
    return project with { UseZones = new[] { zone } };
}

ClimateResult Climate(EawProject project, double outdoorTemperatureCelsius)
{
    var surfaces = project.TransparentElements
        .Where(x => x.BoundaryType == BoundaryType.OutdoorAir)
        .Select(x => new SurfaceIrradiationResult(
            new SurfaceOrientation(x.Id, x.AzimuthDegrees, x.TiltDegrees),
            new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Repeat(100.0, 12)),
            new SurfaceInterpolationTrace("test", 0.0, 0.0, 0.0, 0.0, 90.0, 90.0, 0.0, null)))
        .ToArray();
    return new ClimateResult(
        ClimateBasis.Reference,
        new MonthlyValues<TemperatureCelsius>(Enumerable.Repeat(outdoorTemperatureCelsius, 12)),
        new MonthlyValues<IrradiationKWhPerSquareMetre>(Enumerable.Repeat(50.0, 12)),
        null,
        null,
        -13.0,
        null,
        "REFERENCE",
        new ResolvedClimateLocation(null, null, null, null, null, null),
        surfaces,
        new ClimateDatasetProvenance(new NormativeProfileId("AT-OIB6-2025"), "test", new[] { new DatasetId("TEST") }));
}

At2025UsageProfileService Profiles() => new(new At2025ClimateDataRepository());

MonthlyValues<EnergyKWh> Month(double value) =>
    new(Enumerable.Repeat(value, 12));

MonthlyValues<EnergyKWh> Add(MonthlyValues<EnergyKWh> values, double increment) =>
    new(Enumerable.Range(0, 12).Select(month => values[month] + increment));

MonthlyValues<ThermalConductanceWattsPerKelvin> Conductance(double value) =>
    new(Enumerable.Repeat(value, 12));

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

void HasTotalGainDiagnostic(TotalHeatGainCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}." );

void HasThermalStorageDiagnostic(ThermalStorageCalculation calculation, string code, DiagnosticSeverity severity) =>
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
    EawProject Project,
    PreparedEawProject Prepared,
    ClimateResult Climate,
    TransmissionConductanceResult Transmission,
    VentilationConductanceResult Ventilation,
    InternalHeatGainResult Internal,
    SolarHeatGainResult Solar);
