using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Residential BF, characteristic length and compactness", () =>
{
    var calculation = Calculate(ResidentialProject());
    var result = RequireResult(calculation);
    Nearly(result.ReferenceFloorAreaSquareMetres, 64.0);
    Nearly(result.CharacteristicLengthMetres, 1.2);
    Nearly(result.CompactnessPerMetre, 200.0 / 240.0);
    Nearly(result.ResolvedThermalEnvelopeAreaSquareMetres, 200.0);
    Nearly(result.EnvelopeAreaResidualSquareMetres, 0.0);
});

Run("Boundary area breakdown excludes conditioned adjacency", () =>
{
    var p = ResidentialProject();
    var adjacent = new OpaqueEnvelopeElement(
        new ElementId("PARTY"), new ZoneId("Z1"), "Party wall",
        BoundaryType.ConditionedAdjacentBuilding, 25.0, 0.8, 0.0, 0.0, 90.0, 90.0,
        p.Building.Provenance);
    var modified = p with { OpaqueElements = p.OpaqueElements.Concat(new[] { adjacent }).ToArray() };
    var result = RequireResult(Calculate(modified));
    Nearly(result.ResolvedThermalEnvelopeAreaSquareMetres, 200.0);
    var boundary = result.BoundaryAreas.Single(x => x.BoundaryType == BoundaryType.ConditionedAdjacentBuilding);
    Assert(!boundary.ContributesToThermalEnvelope, "Conditioned adjacency was marked as envelope.");
    Nearly(boundary.TotalAreaSquareMetres, 25.0);
});

Run("Non-residential gross-area method uses 0.8 BGF", () =>
{
    var p = ResidentialProject(BuildingCategory.NonResidentialBuilding);
    var result = RequireResult(Calculate(p));
    Nearly(result.ReferenceFloorAreaSquareMetres, 64.0);
});

Run("Non-residential net-area method uses building and zone NGF", () =>
{
    var p = ResidentialProject(BuildingCategory.NonResidentialBuilding);
    var zone = p.UseZones[0] with { ConditionedNetFloorAreaSquareMetres = 71.0 };
    var building = p.Building with
    {
        ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
        ConditionedNetFloorAreaSquareMetres = 71.0,
    };
    var result = RequireResult(Calculate(p with { Building = building, UseZones = new[] { zone } }));
    Nearly(result.ReferenceFloorAreaSquareMetres, 71.0);
    Nearly(result.Zones.Single().ReferenceFloorAreaSquareMetres, 71.0);
});

Run("Residential net-area method is rejected", () =>
{
    var p = ResidentialProject();
    var zone = p.UseZones[0] with { ConditionedNetFloorAreaSquareMetres = 71.0 };
    var building = p.Building with
    {
        ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
        ConditionedNetFloorAreaSquareMetres = 71.0,
    };
    var prepared = EawProjectPreparationService.Prepare(
        p with { Building = building, UseZones = new[] { zone } },
        EawProjectValidationOptions.Strict);
    var calculation = new B8110GeometryCalculator().Calculate(prepared);
    Assert(calculation.Result is null, "Invalid residential BF basis produced a geometry result.");
    Assert(calculation.Diagnostics.Any(x => x.Code == "EAW-GEO-030" && x.Severity == DiagnosticSeverity.Error), "Expected EAW-GEO-030.");
});

Run("Missing zonal NGF is rejected", () =>
{
    var p = ResidentialProject(BuildingCategory.NonResidentialBuilding);
    var building = p.Building with
    {
        ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
        ConditionedNetFloorAreaSquareMetres = 71.0,
    };
    var prepared = EawProjectPreparationService.Prepare(p with { Building = building }, EawProjectValidationOptions.Strict);
    Assert(prepared.Validation.Errors.Any(x => x.Code == "EAW-GEO-035"), "Expected EAW-GEO-035.");
});

Run("Net-area zone sum must close", () =>
{
    var p = ResidentialProject(BuildingCategory.NonResidentialBuilding);
    var zone = p.UseZones[0] with { ConditionedNetFloorAreaSquareMetres = 70.0 };
    var building = p.Building with
    {
        ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
        ConditionedNetFloorAreaSquareMetres = 71.0,
    };
    var prepared = EawProjectPreparationService.Prepare(
        p with { Building = building, UseZones = new[] { zone } },
        EawProjectValidationOptions.Strict);
    Assert(prepared.Validation.Errors.Any(x => x.Code == "EAW-GEO-037"), "Expected EAW-GEO-037.");
});

Run("Default validation may calculate with an envelope warning", () =>
{
    var p = ResidentialProject() with
    {
        Building = ResidentialProject().Building with { ThermalEnvelopeAreaSquareMetres = 202.0 },
    };
    var prepared = EawProjectPreparationService.Prepare(p, new EawProjectValidationOptions());
    var calculation = new B8110GeometryCalculator().Calculate(prepared);
    var result = RequireResult(calculation);
    Assert(calculation.Diagnostics.Any(x => x.Code == "EAW-GEO-022" && x.Severity == DiagnosticSeverity.Warning), "Envelope warning was not propagated.");
    Nearly(result.CharacteristicLengthMetres, 240.0 / 202.0);
    Nearly(result.ResolvedThermalEnvelopeAreaSquareMetres, 200.0);
    Nearly(result.EnvelopeAreaResidualSquareMetres, -2.0);
});

Run("Invalid prepared project blocks calculation", () =>
{
    var p = ResidentialProject() with { UseZones = Array.Empty<EawUseZone>() };
    var prepared = EawProjectPreparationService.Prepare(p, EawProjectValidationOptions.Strict);
    var calculation = new B8110GeometryCalculator().Calculate(prepared);
    Assert(!calculation.IsCalculated, "Invalid project was calculated.");
    Assert(calculation.Result is null, "Invalid project returned a result.");
    Assert(calculation.Diagnostics.Any(x => x.Code == "EAW-GEO-CALC-001"), "Calculation-block diagnostic is missing.");
});

Run("Geometry trace contains section 5 and equation (1)", () =>
{
    var result = RequireResult(Calculate(ResidentialProject()));
    Assert(result.Trace.Entries.Any(x => x.StepId == "B8110-GEO-EQ-001" && x.NormReference.Equation == "(1)"), "Equation trace is missing.");
    Assert(result.Trace.Entries.Any(x => x.StepId == "B8110-GEO-REFERENCE-AREA" && x.NormReference.Section == "5"), "Reference-area trace is missing.");
});

Run("Geometry result JSON is deterministic", () =>
{
    var first = RequireResult(Calculate(ResidentialProject()));
    var second = RequireResult(Calculate(ResidentialProject() with
    {
        OpaqueElements = ResidentialProject().OpaqueElements.Reverse().ToArray(),
    }));
    Assert(EawJson.ComputeCanonicalSha256(first) == EawJson.ComputeCanonicalSha256(second), "Equivalent geometry results produced different hashes.");
});

foreach (var failure in failures)
    Console.Error.WriteLine("FAIL: " + failure);
Console.WriteLine(failures.Count == 0 ? "B 8110 geometry tests PASS." : $"B 8110 geometry tests FAIL ({failures.Count}).");
return failures.Count == 0 ? 0 : 1;

void Run(string name, Action action)
{
    try
    {
        action();
        Console.WriteLine("PASS: " + name);
    }
    catch (Exception ex)
    {
        failures.Add(name + " - " + ex.Message);
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

void Nearly(double actual, double expected, double tolerance = 1e-10)
{
    if (Math.Abs(actual - expected) > tolerance)
        throw new Exception($"Expected {expected:G17}; actual {actual:G17}.");
}

IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryCalculation Calculate(EawProject project)
{
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    return new B8110GeometryCalculator().Calculate(prepared);
}

IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryResult RequireResult(
    IVANCALC.Eaw.Core.Calculation.Geometry.BuildingGeometryCalculation calculation)
{
    if (calculation.Result is null)
        throw new Exception(string.Join(" | ", calculation.Diagnostics.Select(x => $"{x.Severity}:{x.Code}:{x.Message}")));
    return calculation.Result;
}

static EawProject ResidentialProject(BuildingCategory category = BuildingCategory.SingleFamilyHouse)
{
    var documentId = new DocumentReferenceId("DOC-001");
    var provenance = new ValueProvenance(
        EvidenceType.DesignValue,
        "prepared-input",
        documentId,
        Note: "University geometry fixture input.");
    var zone = new EawUseZone(
        new ZoneId("Z1"),
        "Main zone",
        new UsageProfileId(category == BuildingCategory.NonResidentialBuilding ? "Bürogebäude" : "WG"),
        80.0,
        240.0,
        ConstructionMassClass.Light,
        null,
        true,
        false,
        provenance);

    return new EawProject(
        EawProjectSchema.Current,
        new ProjectId("geometry-example"),
        new ProjectMetadata(
            "Geometry example",
            "EAW-GEO-001",
            "TU Graz",
            new DateTimeOffset(2026, 7, 27, 10, 0, 0, TimeSpan.Zero),
            new[]
            {
                new InputDocumentReference(
                    documentId,
                    "Prepared geometry schedule",
                    InputDocumentKind.Calculation,
                    "A",
                    new DateOnly(2026, 7, 27),
                    Sha256: new string('a', 64)),
            }),
        new RegulatoryContext(
            "AT",
            "ST",
            At2025NormativeProfile.Id,
            "2025-10",
            new DateOnly(2026, 7, 27),
            AssessmentType.NewBuilding,
            category),
        new ClimateLocation("Aalfang", null, 520.0, ClimateRegion.North, 7201),
        new BuildingDefinition("Geometry example", 80.0, 240.0, 200.0, 1, provenance),
        new[] { zone },
        new[]
        {
            new OpaqueEnvelopeElement(new ElementId("FLOOR"), zone.Id, "Ground floor", BoundaryType.Ground, 30.0, 0.25, 0.7, 0.7, 0.0, 0.0, provenance),
            new OpaqueEnvelopeElement(new ElementId("ROOF"), zone.Id, "Roof", BoundaryType.OutdoorAir, 50.0, 0.18, 1.0, 1.0, 180.0, 30.0, provenance),
            new OpaqueEnvelopeElement(new ElementId("WALL"), zone.Id, "External walls net", BoundaryType.OutdoorAir, 100.0, 0.20, 1.0, 1.0, 180.0, 90.0, provenance),
        },
        new[]
        {
            new TransparentEnvelopeElement(
                new ElementId("WIN"), zone.Id, "Windows", BoundaryType.OutdoorAir,
                20.0, 0.75, 0.90, 0.50, 180.0, 90.0,
                new SolarShadingDefinition(ShadingControlMode.None, 1.0, 1.0), provenance),
        },
        new[]
        {
            new LinearThermalBridge(new ElementId("TB-L"), zone.Id, "Signed psi example", 40.0, -0.01, provenance),
        },
        new[]
        {
            new PointThermalBridge(new ElementId("TB-P"), zone.Id, "Signed chi example", 4, -0.02, provenance),
        },
        new[]
        {
            new AirTightnessDefinition(new AirTightnessId("AIR-1"), new[] { zone.Id }, 1.0, 240.0, EvidenceType.DesignValue, provenance),
        },
        new[]
        {
            new VentilationDefinition(new VentilationId("VENT-1"), new[] { zone.Id }, VentilationMode.Natural, 0.4, null, null, false, false, EvidenceType.DesignValue, provenance),
        },
        new ExternalBalanceTransfers(new[]
        {
            new ZoneExternalBalanceTransfer(zone.Id, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, "fixture"),
        }));
}
