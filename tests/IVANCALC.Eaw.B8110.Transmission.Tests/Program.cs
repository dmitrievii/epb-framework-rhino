using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Simplified explicit baseline", () =>
{
    var result = Calculate(Project()).Result!;
    Nearly(result.DirectExteriorConductanceHeatingWattsPerKelvin, 47.0);
    Nearly(result.GroundConductanceHeatingWattsPerKelvin, 5.25);
    Nearly(result.UnconditionedSpaceConductanceHeatingWattsPerKelvin, 0.0);
    Nearly(result.ExplicitLinearBridgeConductanceWattsPerKelvin, -0.4);
    Nearly(result.ExplicitPointBridgeConductanceWattsPerKelvin, -0.08);
    Nearly(result.TotalTransmissionConductanceHeatingWattsPerKelvin, 51.77);
    Nearly(result.MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin, 51.77 / 200.0);
});

Run("Heating and cooling correction factors remain independent", () =>
{
    var p = Project();
    var floor = p.OpaqueElements.Single(x => x.Id.Value == "FLOOR") with
    {
        TemperatureCorrectionFactorHeating = 0.7,
        TemperatureCorrectionFactorCooling = 0.2,
    };
    p = p with { OpaqueElements = p.OpaqueElements.Select(x => x.Id == floor.Id ? floor : x).ToArray() };
    var result = Calculate(p).Result!;
    Nearly(result.GroundConductanceHeatingWattsPerKelvin, 5.25);
    Nearly(result.GroundConductanceCoolingWattsPerKelvin, 1.5);
    Nearly(result.TotalTransmissionConductanceCoolingWattsPerKelvin, 48.02);
});

Run("Table 6 deep ground wall below cap", () =>
{
    var p = Project();
    var floor = p.OpaqueElements.Single(x => x.Id.Value == "FLOOR") with
    {
        ThermalTransmittanceWattsPerSquareMetreKelvin = 1.0,
        TemperatureCorrectionFactorHeating = 0.60,
        TemperatureCorrectionFactorCooling = 0.60,
        MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = 0.70,
        MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = 0.70,
    };
    p = p with { OpaqueElements = p.OpaqueElements.Select(x => x.Id == floor.Id ? floor : x).ToArray() };
    var e = RequireResult(Calculate(p)).Elements.Single(x => x.ElementId == floor.Id);
    Nearly(e.CorrectedConductanceHeatingWattsPerKelvin, 18.0);
    Nearly(e.CorrectedConductanceCoolingWattsPerKelvin, 18.0);
    Assert(!e.HeatingCapApplied && !e.CoolingCapApplied, "Deep-wall cap was applied below the Table 6 limit.");
});

Run("Table 6 deep ground wall above cap", () =>
{
    var p = Project();
    var floor = p.OpaqueElements.Single(x => x.Id.Value == "FLOOR") with
    {
        ThermalTransmittanceWattsPerSquareMetreKelvin = 2.0,
        TemperatureCorrectionFactorHeating = 0.60,
        TemperatureCorrectionFactorCooling = 0.60,
        MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = 0.70,
        MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = 0.70,
    };
    p = p with { OpaqueElements = p.OpaqueElements.Select(x => x.Id == floor.Id ? floor : x).ToArray() };
    var e = RequireResult(Calculate(p)).Elements.Single(x => x.ElementId == floor.Id);
    Nearly(e.CorrectedConductanceHeatingWattsPerKelvin, 21.0);
    Nearly(e.CorrectedConductanceCoolingWattsPerKelvin, 21.0);
    Assert(e.HeatingCapApplied && e.CoolingCapApplied, "Deep-wall Table 6 cap was not applied.");
});

Run("Table 6 deep ground floor below cap", () =>
{
    var p = Project();
    var floor = p.OpaqueElements.Single(x => x.Id.Value == "FLOOR") with
    {
        ThermalTransmittanceWattsPerSquareMetreKelvin = 0.8,
        TemperatureCorrectionFactorHeating = 0.50,
        TemperatureCorrectionFactorCooling = 0.50,
        MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = 0.50,
        MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = 0.50,
    };
    p = p with { OpaqueElements = p.OpaqueElements.Select(x => x.Id == floor.Id ? floor : x).ToArray() };
    var e = RequireResult(Calculate(p)).Elements.Single(x => x.ElementId == floor.Id);
    Nearly(e.CorrectedConductanceHeatingWattsPerKelvin, 12.0);
    Nearly(e.CorrectedConductanceCoolingWattsPerKelvin, 12.0);
    Assert(!e.HeatingCapApplied && !e.CoolingCapApplied, "Deep-floor cap was applied below the Table 6 limit.");
});

Run("Table 6 deep ground floor above cap", () =>
{
    var p = Project();
    var floor = p.OpaqueElements.Single(x => x.Id.Value == "FLOOR") with
    {
        ThermalTransmittanceWattsPerSquareMetreKelvin = 2.0,
        TemperatureCorrectionFactorHeating = 0.50,
        TemperatureCorrectionFactorCooling = 0.50,
        MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = 0.50,
        MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = 0.50,
    };
    p = p with { OpaqueElements = p.OpaqueElements.Select(x => x.Id == floor.Id ? floor : x).ToArray() };
    var e = RequireResult(Calculate(p)).Elements.Single(x => x.ElementId == floor.Id);
    Nearly(e.CorrectedConductanceHeatingWattsPerKelvin, 15.0);
    Nearly(e.CorrectedConductanceCoolingWattsPerKelvin, 15.0);
    Assert(e.HeatingCapApplied && e.CoolingCapApplied, "Deep-floor Table 6 cap was not applied.");
});

Run("Negative psi exclusion policy", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.ExcludeNegativeValues);
    var calculation = Calculate(Project(), options);
    Nearly(calculation.Result!.ExplicitLinearBridgeConductanceWattsPerKelvin, 0.0);
    Nearly(calculation.Result.TotalTransmissionConductanceHeatingWattsPerKelvin, 52.17);
    HasDiagnostic(calculation, "EAW-TRN-CALC-010", DiagnosticSeverity.Information);
});

Run("Temporary percentage default uses minimum branch", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues);
    var calculation = Calculate(Project(), options);
    var result = calculation.Result!;
    Nearly(result.ThermalBridgeConductanceHeatingWattsPerKelvin, 5.225);
    Nearly(result.TotalTransmissionConductanceHeatingWattsPerKelvin, 57.475);
    HasDiagnostic(calculation, "EAW-TRN-CALC-009", DiagnosticSeverity.Warning);
});

Run("Catalogue percentage default uses candidate branch", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        ThermalBridgeCalculationMethod.CataloguePercentageDefault,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues);
    var result = Calculate(Project(), options).Result!;
    Nearly(result.ThermalBridgeConductanceHeatingWattsPerKelvin, 10.3324375);
    Nearly(result.TotalTransmissionConductanceHeatingWattsPerKelvin, 62.5824375);
});

Run("Percentage-default zone allocation closes", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        ThermalBridgeCalculationMethod.CataloguePercentageDefault,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues);
    var result = Calculate(Project(), options).Result!;
    Nearly(result.Zones.Sum(x => x.AllocatedThermalBridgeConductanceHeatingWattsPerKelvin), result.ThermalBridgeConductanceHeatingWattsPerKelvin);
    Assert(result.Zones.All(x => x.ThermalBridgeAllocationMethod == "ProportionalToBaseConductanceForReportingOnly"), "Wrong allocation label.");
});

Run("Conditioned adjacency is excluded", () =>
{
    var p = Project();
    var party = new OpaqueEnvelopeElement(
        new ElementId("PARTY"), new ZoneId("Z1"), "Party wall",
        BoundaryType.ConditionedAdjacentBuilding, 25.0, 1.0, 1.0, 1.0, 0.0, 90.0,
        p.Building.Provenance);
    p = p with { OpaqueElements = p.OpaqueElements.Concat(new[] { party }).ToArray() };
    var result = Calculate(p).Result!;
    Nearly(result.TotalTransmissionConductanceHeatingWattsPerKelvin, 51.77);
    var element = result.Elements.Single(x => x.ElementId.Value == "PARTY");
    Assert(!element.IncludedInExternalTransmission, "Conditioned adjacency was included.");
});

Run("Boundary breakdown closes base conductance", () =>
{
    var result = Calculate(Project()).Result!;
    Nearly(result.Boundaries.Sum(x => x.HeatingConductanceWattsPerKelvin), result.BaseEnvelopeConductanceHeatingWattsPerKelvin);
});

Run("Point bridge count is applied", () =>
{
    var result = Calculate(Project()).Result!;
    var point = result.PointThermalBridges.Single();
    Assert(point.Count == 4, "Point count changed.");
    Nearly(point.AppliedConductanceWattsPerKelvin, -0.08);
});

Run("Detailed unconditioned-space equations 4 to 7", () =>
{
    var detailed = new DetailedPreparedTransmissionComponents(
        3.75,
        new[]
        {
            new DetailedUnconditionedSpaceInput(
                "GARAGE", 10.0, 1.0, 0.5, 8.0, 0.4, 0.1, 100.0, 0.5),
        });
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.DetailedPreparedComponents,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues,
        detailed);
    var result = Calculate(Project(), options).Result!;
    var space = result.DetailedUnconditionedSpaces.Single();
    Nearly(space.ConditionedSideConductanceWattsPerKelvin, 11.5);
    Nearly(space.ExteriorSideConductanceWattsPerKelvin, 8.5);
    Nearly(space.ExteriorVentilationConductanceWattsPerKelvin, 17.0);
    Nearly(space.EffectiveUnconditionedSpaceConductanceWattsPerKelvin, 11.5 * 25.5 / 37.0);
    Nearly(result.TotalTransmissionConductanceHeatingWattsPerKelvin, 47.0 + 3.75 + 11.5 * 25.5 / 37.0 - 0.48);
    Nearly(result.Boundaries.Sum(x => x.HeatingConductanceWattsPerKelvin), result.BaseEnvelopeConductanceHeatingWattsPerKelvin);
    Assert(result.Zones.Count == 0, "Detailed building-level components must not be assigned to zones without an explicit mapping contract.");
    var equations = result.Trace.Entries.Select(x => x.NormReference.Equation).Where(x => x is not null).ToHashSet();
    foreach (var equation in new[] { "(2)", "(4)", "(5)", "(6)", "(7)" })
        Assert(equations.Contains(equation), $"Detailed trace missing {equation}.");
});

Run("Detailed path requires components", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.DetailedPreparedComponents,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues);
    var calculation = Calculate(Project(), options);
    Assert(calculation.Result is null, "Detailed calculation unexpectedly succeeded.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-004", DiagnosticSeverity.Error);
});

Run("Detailed path rejects percentage default", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.DetailedPreparedComponents,
        ThermalBridgeCalculationMethod.TemporaryPercentageDefault,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues,
        new DetailedPreparedTransmissionComponents(3.0));
    var calculation = Calculate(Project(), options);
    Assert(calculation.Result is null, "Invalid detailed/default combination succeeded.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-003", DiagnosticSeverity.Error);
});

Run("Detailed path rejects duplicate space IDs", () =>
{
    var x = new DetailedUnconditionedSpaceInput("U", 1, 0, 0, 1, 0, 0, 10, 0.5);
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.DetailedPreparedComponents,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues,
        new DetailedPreparedTransmissionComponents(3.0, new[] { x, x }));
    var calculation = Calculate(Project(), options);
    Assert(calculation.Result is null, "Duplicate detailed spaces succeeded.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-005", DiagnosticSeverity.Error);
});

Run("Detailed path rejects negative ground conductance", () =>
{
    var options = new TransmissionCalculationOptions(
        TransmissionCalculationPath.DetailedPreparedComponents,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues,
        new DetailedPreparedTransmissionComponents(-1.0));
    var calculation = Calculate(Project(), options);
    Assert(calculation.Result is null, "Negative ground conductance succeeded.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-007", DiagnosticSeverity.Error);
});

Run("Negative total conductance is rejected", () =>
{
    var p = Project();
    var bridge = p.LinearThermalBridges[0] with { LinearThermalTransmittanceWattsPerMetreKelvin = -10.0 };
    p = p with { LinearThermalBridges = new[] { bridge } };
    var calculation = Calculate(p, strict: false);
    Assert(calculation.Result is null, "Negative total conductance succeeded.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-008", DiagnosticSeverity.Error);
});

Run("Calculation trace includes equations 3, 8, 9, 10/11 and 104", () =>
{
    var result = Calculate(Project()).Result!;
    var equations = result.Trace.Entries.Select(x => x.NormReference.Equation).Where(x => x is not null).ToHashSet();
    foreach (var equation in new[] { "(3)", "(8)", "(9)", "(10)", "(11)", "(104)" })
        Assert(equations.Contains(equation), $"Trace missing {equation}.");
});

Run("Deterministic result", () =>
{
    var a = Calculate(Project()).Result!;
    var b = Calculate(Project()).Result!;
    Nearly(a.TotalTransmissionConductanceHeatingWattsPerKelvin, b.TotalTransmissionConductanceHeatingWattsPerKelvin);
    Assert(a.Trace.Entries.Select(x => x.StepId).SequenceEqual(b.Trace.Entries.Select(x => x.StepId)), "Trace order changed.");
});

Run("Invalid prepared project blocks transmission", () =>
{
    var p = Project() with { Building = Project().Building with { ThermalEnvelopeAreaSquareMetres = -1.0 } };
    var prepared = EawProjectPreparationService.Prepare(p, EawProjectValidationOptions.Strict);
    var fakeGeometry = new IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryResult(
        ReferenceFloorAreaBasis.GrossFloorAreaFactor, 80, 240, 64, 200, 200, 0, 1.2, 200.0 / 240.0, 200.0 / 64.0,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.Geometry.ZoneGeometryResult>(),
        Array.Empty<IVANCALC.Eaw.Core.Calculation.Geometry.BoundaryAreaBreakdown>(),
        new IVANCALC.Eaw.Core.Trace.CalculationTrace(Array.Empty<IVANCALC.Eaw.Core.Trace.CalculationTraceEntry>()));
    var calculation = new B8110TransmissionConductanceCalculator().Calculate(prepared, fakeGeometry);
    Assert(calculation.Result is null, "Invalid project was calculated.");
    HasDiagnostic(calculation, "EAW-TRN-CALC-001", DiagnosticSeverity.Error);
});

if (failures.Count == 0)
{
    Console.WriteLine("B8110 TRANSMISSION TESTS PASS: 22 cases");
    return 0;
}

Console.Error.WriteLine("B8110 TRANSMISSION TESTS FAIL");
foreach (var failure in failures) Console.Error.WriteLine(failure);
return 1;

void Run(string name, Action body)
{
    try { body(); Console.WriteLine($"PASS: {name}"); }
    catch (Exception ex) { failures.Add($"{name}: {ex.Message}"); }
}

TransmissionConductanceCalculation Calculate(
    EawProject project,
    TransmissionCalculationOptions? options = null,
    bool strict = true)
{
    var prepared = EawProjectPreparationService.Prepare(
        project,
        strict ? EawProjectValidationOptions.Strict : new EawProjectValidationOptions());
    var geometry = new B8110GeometryCalculator().Calculate(prepared);
    if (geometry.Result is null)
    {
        return new TransmissionConductanceCalculation(
            null,
            geometry.Diagnostics.Concat(new[]
            {
                new Diagnostic("TEST-GEO", DiagnosticSeverity.Error, "Geometry unavailable."),
            }).ToArray());
    }
    return new B8110TransmissionConductanceCalculator().Calculate(prepared, geometry.Result, options);
}

EawProject Project()
{
    var path = FindRepositoryFile("examples/minimal-project.contract-example.json");
    return EawJson.DeserializeProject(File.ReadAllText(path));
}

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

TransmissionConductanceResult RequireResult(TransmissionConductanceCalculation calculation)
{
    if (calculation.Result is not null) return calculation.Result;
    var details = string.Join(" | ", calculation.Diagnostics.Select(x => $"{x.Code}/{x.Severity}: {x.Message}"));
    throw new InvalidOperationException($"Transmission result unavailable. Diagnostics: {details}");
}

void HasDiagnostic(TransmissionConductanceCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}.");

void Nearly(double actual, double expected, double tolerance = 1e-10)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}.");
}

void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
