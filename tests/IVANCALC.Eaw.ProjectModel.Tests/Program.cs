using System.Text.Json;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Strict valid project passes", () =>
{
    var result = EawProjectPreparationService.Prepare(ValidProject(), EawProjectValidationOptions.Strict);
    Assert(result.IsReadyForCalculation, Describe(result.Validation));
});

Run("Normalization trims, sorts and normalizes azimuth", () =>
{
    var p = ValidProject();
    var unsorted = p with
    {
        ProjectId = new ProjectId("  example-efh  "),
        OpaqueElements = p.OpaqueElements.Reverse().Select((x, i) => i == 0 ? x with { AzimuthDegrees = 540.0 } : x).ToArray(),
    };
    var normalized = EawProjectNormalizer.Normalize(unsorted);
    Assert(normalized.ProjectId.Value == "example-efh", "Project ID was not trimmed.");
    Assert(normalized.OpaqueElements.Select(x => x.Id.Value).SequenceEqual(normalized.OpaqueElements.Select(x => x.Id.Value).OrderBy(x => x, StringComparer.Ordinal)), "Envelope was not sorted.");
    Assert(normalized.OpaqueElements.Single(x => x.Id == unsorted.OpaqueElements.First().Id).AzimuthDegrees == 180.0, "Azimuth was not normalized.");
});

Run("Canonical project hash ignores collection order and equivalent azimuth", () =>
{
    var p = ValidProject();
    var equivalent = p with
    {
        ProjectId = new ProjectId(" example-efh "),
        OpaqueElements = p.OpaqueElements.Reverse().Select(x => x.Id.Value == "WALL" ? x with { AzimuthDegrees = -180.0 } : x).ToArray(),
    };
    Assert(EawJson.ComputeCanonicalProjectSha256(p) == EawJson.ComputeCanonicalProjectSha256(equivalent), "Equivalent prepared projects produced different canonical hashes.");
});

Run("Duplicate element IDs are rejected across collections", () =>
{
    var p = ValidProject();
    var invalid = p with { TransparentElements = new[] { p.TransparentElements[0] with { Id = p.OpaqueElements[0].Id } } };
    AssertHasError(invalid, "EAW-ENV-011");
});

Run("Unknown zone references are rejected", () =>
{
    var p = ValidProject();
    var invalid = p with { OpaqueElements = new[] { p.OpaqueElements[0] with { ZoneId = new ZoneId("MISSING") } }.Concat(p.OpaqueElements.Skip(1)).ToArray() };
    AssertHasError(invalid, "EAW-ZONE-010");
});

Run("Zone aggregate mismatch is rejected", () =>
{
    var p = ValidProject();
    var invalid = p with { Building = p.Building with { ConditionedGrossVolumeCubicMetres = 300.0 } };
    AssertHasError(invalid, "EAW-GEO-021");
});

Run("Signed psi and chi values are accepted", () =>
{
    var validation = EawProjectValidator.Validate(ValidProject());
    Assert(!validation.Errors.Any(x => x.Code is "EAW-TB-003" or "EAW-TB-012"), Describe(validation));
});

Run("Overlapping airtightness coverage is rejected", () =>
{
    var p = ValidProject();
    var duplicate = p.AirTightnessDefinitions[0] with { Id = new AirTightnessId("AIR-2") };
    AssertHasError(p with { AirTightnessDefinitions = new[] { p.AirTightnessDefinitions[0], duplicate } }, "EAW-AIR-011");
});

Run("Missing ventilation coverage is rejected", () =>
{
    var p = ValidProject();
    AssertHasError(p with { VentilationDefinitions = Array.Empty<VentilationDefinition>() }, "EAW-VENT-010");
});

Run("Natural ventilation rejects mechanical-only properties", () =>
{
    var p = ValidProject();
    var invalidVent = p.VentilationDefinitions[0] with { MechanicalAirFlowCubicMetresPerHour = 100.0 };
    AssertHasError(p with { VentilationDefinitions = new[] { invalidVent } }, "EAW-VENT-004");
});

Run("Non-residential missing mechanical airflow is strict by default and relaxable only by explicit H5057-resolution option", () =>
{
    var p = ValidProject();
    var ventilation = p.VentilationDefinitions.Single() with
    {
        Mode = VentilationMode.Mechanical,
        MechanicalAirFlowCubicMetresPerHour = null,
        MechanicalVentilatedVolumeFraction = 1.0,
    };
    p = p with
    {
        RegulatoryContext = p.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        VentilationDefinitions = new[] { ventilation },
    };

    var strict = EawProjectValidator.Validate(p);
    Assert(strict.Errors.Any(x => x.Code == "EAW-VENT-007"), "Default validation unexpectedly accepted missing non-residential mechanical airflow.");

    var h5057Resolved = EawProjectValidator.Validate(p, new EawProjectValidationOptions(
        AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: true));
    Assert(!h5057Resolved.Errors.Any(x => x.Code == "EAW-VENT-007"), Describe(h5057Resolved));
});

Run("Air-tightness reference volume closure is enforced", () =>
{
    var p = ValidProject();
    var invalidAir = p.AirTightnessDefinitions[0] with { ReferenceVolumeCubicMetres = 200.0 };
    AssertHasError(p with { AirTightnessDefinitions = new[] { invalidAir } }, "EAW-AIR-006");
});

Run("Measured evidence requires provenance", () =>
{
    var p = ValidProject();
    var invalidAir = p.AirTightnessDefinitions[0] with { EvidenceType = EvidenceType.Measured, Provenance = null };
    AssertHasError(p with { AirTightnessDefinitions = new[] { invalidAir } }, "EAW-PROV-001");
});

Run("Unknown provenance document is rejected", () =>
{
    var p = ValidProject();
    var baseProvenance = p.Building.Provenance ?? throw new Exception("Fixture provenance is missing.");
    var provenance = baseProvenance with { DocumentReferenceId = new DocumentReferenceId("UNKNOWN") };
    AssertHasError(p with { Building = p.Building with { Provenance = provenance } }, "EAW-PROV-004");
});

Run("User-defined shading requires a monthly activation vector", () =>
{
    var p = ValidProject();
    var window = p.TransparentElements[0] with { Shading = new SolarShadingDefinition(ShadingControlMode.UserDefinedSchedule, 0.9, 0.5) };
    AssertHasError(p with { TransparentElements = new[] { window } }, "EAW-SHADE-006");
});

Run("Duplicate zone transfer is rejected", () =>
{
    var p = ValidProject();
    var transfer = p.ExternalBalanceTransfers.ZoneTransfers[0];
    AssertHasError(p with { ExternalBalanceTransfers = new ExternalBalanceTransfers(new[] { transfer, transfer }) }, "EAW-XFER-002");
});

Run("Envelope closure may be warning or strict error", () =>
{
    var p = ValidProject() with { Building = ValidProject().Building with { ThermalEnvelopeAreaSquareMetres = 250.0 } };
    var normal = EawProjectValidator.Validate(p);
    Assert(normal.Warnings.Any(x => x.Code == "EAW-GEO-022"), "Default validation did not report envelope mismatch as warning.");
    var strict = EawProjectValidator.Validate(p, EawProjectValidationOptions.Strict);
    Assert(strict.Errors.Any(x => x.Code == "EAW-GEO-022"), "Strict validation did not promote envelope mismatch to error.");
});

Run("JSON round-trip preserves zone-specific transfers", () =>
{
    var p = ValidProject();
    var p2 = EawJson.DeserializeProject(EawJson.SerializeProject(p));
    Assert(p2.ExternalBalanceTransfers.ZoneTransfers.Count == 1, "Zone transfer count changed.");
    Assert(p2.ExternalBalanceTransfers.ZoneTransfers[0].ZoneId == new ZoneId("Z1"), "Zone transfer identity changed.");
});

Run("JSON round-trip preserves ventilation mechanical volume fraction", () =>
{
    var p = ValidProject();
    var v = p.VentilationDefinitions[0] with
    {
        Mode = VentilationMode.Mixed,
        MechanicalVentilatedVolumeFraction = 0.63,
        HeatRecoveryDuctCorrectionFactor = 0.97,
    };
    var p2 = EawJson.DeserializeProject(EawJson.SerializeProject(p with { VentilationDefinitions = new[] { v } }));
    var v2 = p2.VentilationDefinitions.Single();
    Assert(Math.Abs(v2.MechanicalVentilatedVolumeFraction - 0.63) < 1e-12, "Mechanical ventilation fraction changed during JSON round-trip.");
    Assert(Math.Abs(v2.HeatRecoveryDuctCorrectionFactor - 0.97) < 1e-12, "Duct correction factor changed during JSON round-trip.");
});

Run("Legacy JSON without mechanical volume fraction restores mode-derived default", () =>
{
    const string json = """
    {
      "id": "VENT-LEGACY",
      "zoneIds": ["Z1"],
      "mode": "mechanical",
      "hygienicAirChangeRatePerHour": 0.4,
      "mechanicalAirFlowCubicMetresPerHour": 120.0,
      "heatRecoveryTemperatureEfficiency": 0.75,
      "heatRecoveryMoistureEfficiency": null,
      "heatRecoveryDuctCorrectionFactor": 1.0,
      "groundHeatExchangerEfficiencyHeating": 0.0,
      "groundHeatExchangerEfficiencyCooling": 0.0,
      "nightVentilationAvailable": false,
      "summerBypassAvailable": true,
      "evidenceType": "designValue",
      "provenance": null
    }
    """;
    var v = JsonSerializer.Deserialize<VentilationDefinition>(json, EawJson.CreateOptions())
        ?? throw new Exception("Legacy ventilation JSON deserialized to null.");
    Assert(Math.Abs(v.MechanicalVentilatedVolumeFraction - 1.0) < 1e-12, "Mechanical mode did not restore the legacy default fraction 1.0.");
});

foreach (var f in failures) Console.Error.WriteLine("FAIL: " + f);
Console.WriteLine(failures.Count == 0 ? "Project-model tests PASS." : $"Project-model tests FAIL ({failures.Count}).");
return failures.Count == 0 ? 0 : 1;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS: " + name); }
    catch (Exception ex) { failures.Add(name + " - " + ex.Message); }
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
void AssertHasError(EawProject project, string code)
{
    var validation = EawProjectValidator.Validate(project);
    Assert(validation.Errors.Any(x => x.Code == code), $"Expected error {code}. Actual: {Describe(validation)}");
}
string Describe(ValidationResult result) => string.Join(" | ", result.Diagnostics.Select(x => $"{x.Severity}:{x.Code}:{x.Message}"));


static EawProject ValidProject()
{
    var documentId = new DocumentReferenceId("DOC-001");
    var provenance = new ValueProvenance(EvidenceType.DesignValue, "prepared-input", documentId, Note: "University validation fixture input.");
    var zone = new EawUseZone(
        new ZoneId("Z1"), "Main residential zone", new UsageProfileId("WG_1_2"),
        80.0, 240.0, ConstructionMassClass.Light, null, true, false, provenance);

    return new EawProject(
        EawProjectSchema.Current,
        new ProjectId("example-efh"),
        new ProjectMetadata(
            "Example EFH", "EAW-001", "TU Graz",
            new DateTimeOffset(2026, 7, 27, 10, 0, 0, TimeSpan.Zero),
            new[]
            {
                new InputDocumentReference(documentId, "Prepared input schedule", InputDocumentKind.Calculation, "A", new DateOnly(2026, 7, 27), Sha256: new string('a', 64)),
            }),
        new RegulatoryContext(
            "AT", "ST", At2025NormativeProfile.Id, "2025-10",
            new DateOnly(2026, 7, 27), AssessmentType.NewBuilding, BuildingCategory.SingleFamilyHouse),
        new ClimateLocation("Aalfang", null, 520.0, ClimateRegion.North, 7201),
        new BuildingDefinition("Example EFH", 80.0, 240.0, 200.0, 1, provenance),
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
