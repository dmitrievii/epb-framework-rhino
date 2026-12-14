using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Residential equation 63", () =>
{
    var project = ResidentialProject();
    var result = Calculate(project).Result!;
    var profile = Profiles().Resolve(project.UseZones.Single().UsageProfileId);
    var expected = profile.InternalGainsHeatingWattsPerSquareMetre * 0.8 * 80.0 * 744.0 / 1000.0;
    Nearly(result.NormativeInternalGainsHeating.January, expected);
});

Run("Equation 63 uses 0.8 BGF", () =>
{
    var project = ResidentialProject() with
    {
        UseZones = new[] { ResidentialProject().UseZones.Single() with { ConditionedNetFloorAreaSquareMetres = 20.0 } },
    };
    var result = Calculate(project).Result!;
    Nearly(result.Zones.Single().EquationReferenceAreaSquareMetres, 64.0);
});

Run("Residential cooling branch is zero", () =>
{
    var result = Calculate(ResidentialProject()).Result!;
    Nearly(result.NormativeInternalGainsCooling.AnnualSum, 0.0);
});

Run("Non-residential equation 64 base term", () =>
{
    var project = NonResidentialProject();
    var input = Lighting(project, 0.0, 1.0);
    var result = Calculate(project, input).Result!;
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    Nearly(result.Zones.Single().OccupancyEquipmentAndBaseGainsHeating.January,
        profile.InternalGainsHeatingWattsPerSquareMetre * 64.0 * result.MonthDurationHours.January / 1000.0);
});

Run("Non-residential equation 65 base term", () =>
{
    var project = NonResidentialProject();
    var result = Calculate(project, Lighting(project, 0.0, 1.0)).Result!;
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    var coolingGainWattsPerSquareMetre = profile.InternalGainsCoolingWattsPerSquareMetre
        ?? throw new InvalidOperationException("Office q_i,c must be applicable.");
    Nearly(result.Zones.Single().OccupancyEquipmentAndBaseGainsCooling.January,
        coolingGainWattsPerSquareMetre * 64.0 * result.MonthDurationHours.January / 1000.0);
});

Run("BelEB monthly distribution follows usage days", () =>
{
    var project = NonResidentialProject();
    var result = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    var expected = 10.0 * 80.0 * profile.MonthlyUsageDays.January / profile.AnnualUsageDays;
    Nearly(result.LightingGainsCooling.January, expected);
});

Run("Heating lighting factor is one half", () =>
{
    var project = NonResidentialProject();
    var result = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    Nearly(result.LightingGainsHeating.January, 0.5 * result.LightingGainsCooling.January);
});

Run("Prepared monthly lighting transfer path", () =>
{
    var project = NonResidentialProject(preparedLightingJanuary: 120.0);
    var result = Calculate(project).Result!;
    Nearly(result.LightingGainsCooling.January, 120.0);
    Nearly(result.LightingGainsHeating.January, 60.0);
    Assert(result.Zones.Single().LightingInputMethod == "PreparedMonthlyCoolingCaseLightingTransfer", "Prepared transfer method not retained.");
});

Run("Printed denominator room-load factor policy", () =>
{
    var project = NonResidentialProject();
    var result = Calculate(project, Lighting(project, 10.0, 0.5)).Result!;
    var reference = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    Nearly(result.LightingGainsCooling.January, 2.0 * reference.LightingGainsCooling.January);
    HasDiagnostic(Calculate(project, Lighting(project, 10.0, 0.5)), "EAW-IGAIN-014", DiagnosticSeverity.Warning);
});

Run("Audit multiplier room-load factor policy", () =>
{
    var project = NonResidentialProject();
    var options = new InternalHeatGainCalculationOptions(LightingRoomLoadFactorPolicy.MultiplierAuditOnly, true, true);
    var result = Calculate(project, Lighting(project, 10.0, 0.5), options).Result!;
    var reference = Calculate(project, Lighting(project, 10.0, 1.0), options).Result!;
    Nearly(result.LightingGainsCooling.January, 0.5 * reference.LightingGainsCooling.January);
    HasDiagnostic(Calculate(project, Lighting(project, 10.0, 0.5), options), "EAW-IGAIN-015", DiagnosticSeverity.Information);
});

Run("Recoverable DHW is separated from normative gains", () =>
{
    var project = ResidentialProject(dhwJanuary: 25.0);
    var result = Calculate(project).Result!;
    Nearly(result.AdjustedInternalGainsHeating.January, result.NormativeInternalGainsHeating.January + 25.0);
    Nearly(result.RecoverableDomesticHotWaterGains.January, 25.0);
});

Run("Recoverable DHW can be excluded by scenario", () =>
{
    var project = ResidentialProject(dhwJanuary: 25.0);
    var options = new InternalHeatGainCalculationOptions(LightingRoomLoadFactorPolicy.PrintedDenominator, false, true);
    var result = Calculate(project, null, options).Result!;
    Nearly(result.AdjustedInternalGainsHeating.January, result.NormativeInternalGainsHeating.January);
});

Run("Residential separate lighting is rejected", () =>
{
    var project = ResidentialProject(preparedLightingJanuary: 10.0);
    var calculation = Calculate(project);
    Assert(calculation.Result is null, "Residential double-counted lighting unexpectedly calculated.");
    HasDiagnostic(calculation, "EAW-IGAIN-010", DiagnosticSeverity.Error);
});

Run("Annual and prepared lighting conflict is rejected", () =>
{
    var project = NonResidentialProject(preparedLightingJanuary: 10.0);
    var calculation = Calculate(project, Lighting(project, 10.0, 1.0));
    Assert(calculation.Result is null, "Conflicting lighting inputs unexpectedly calculated.");
    HasDiagnostic(calculation, "EAW-IGAIN-011", DiagnosticSeverity.Error);
});


Run("Residential cooling internal gains project override", () =>
{
    var project = ResidentialProject();
    var zone = project.UseZones.Single() with
    {
        IsCooled = true,
        ResidentialCoolingInternalGainsWattsPerSquareMetre = 5.0,
    };
    project = project with { UseZones = new[] { zone } };
    var calculation = Calculate(project);
    var result = calculation.Result!;
    var zoneResult = result.Zones.Single();
    var expected = 5.0 * (0.8 * zone.ConditionedGrossFloorAreaSquareMetres) * result.MonthDurationHours.January / 1000.0;
    Nearly(result.NormativeInternalGainsCooling.January, 0.0);
    Nearly(result.ResidentialCoolingInternalGainsOverrides.January, expected);
    Nearly(result.AdjustedInternalGainsCooling.January, expected);
    Nearly(zoneResult.ResidentialCoolingInternalGainsOverride.January, expected);
    Nearly(zoneResult.ResidentialCoolingInternalGainsOverrideWattsPerSquareMetre!.Value, 5.0);
    HasDiagnostic(calculation, "EAW-IGAIN-117", DiagnosticSeverity.Information);
});

Run("Residential cooling internal gains override rejected for non-residential", () =>
{
    var project = NonResidentialProject();
    var zone = project.UseZones.Single() with { ResidentialCoolingInternalGainsWattsPerSquareMetre = 5.0 };
    project = project with { UseZones = new[] { zone } };
    var calculation = Calculate(project, Lighting(project, 10.0, 1.0));
    Assert(calculation.Result is null, "Non-residential project unexpectedly accepted residential cooling internal-gain override.");
    HasDiagnostic(calculation, "EAW-IGAIN-018", DiagnosticSeverity.Error);
});

Run("Table 11 exact-node catalog", () =>
{
    var catalog = new B8110LightingRoomLoadFactorCatalog();
    Nearly(catalog.ResolveStandardRoomLoadFactor(), 1.0);
    Nearly(catalog.ResolveExact(ExhaustLuminaireAirPath.CeilingVoid, 0.2), 0.8);
    Nearly(catalog.ResolveExact(ExhaustLuminaireAirPath.UninsulatedDuct, 1.0), 0.3);
    Nearly(catalog.ResolveExact(ExhaustLuminaireAirPath.InsulatedDuct, 0.5), 0.3);
});

Run("Table 11 interpolation is not invented", () =>
{
    var catalog = new B8110LightingRoomLoadFactorCatalog();
    AssertThrows<ArgumentException>(() => catalog.ResolveExact(ExhaustLuminaireAirPath.CeilingVoid, 0.4));
});

Run("Trace identifies equations 63 to 65", () =>
{
    var project = NonResidentialProject();
    var result = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    var text = string.Join(";", result.Trace.Entries.SelectMany(x => x.TextInputs.Values));
    Assert(text.Contains("(64),(65)", StringComparison.Ordinal), "Trace does not identify equations (64),(65).");
});

Run("Deterministic internal-gain result", () =>
{
    var project = NonResidentialProject();
    var first = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    var second = Calculate(project, Lighting(project, 10.0, 1.0)).Result!;
    Assert(EawJson.ComputeCanonicalSha256(first) == EawJson.ComputeCanonicalSha256(second), "Internal-gain result is not deterministic.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"B 8110 INTERNAL HEAT-GAIN TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine(failure);
    return 1;
}
Console.WriteLine("B 8110 INTERNAL HEAT-GAIN TESTS PASS: 20 cases");
return 0;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures.Add($"FAIL {name}: {ex.Message}"); }
}

InternalHeatGainCalculation Calculate(EawProject project, IReadOnlyList<ZoneAnnualLightingEnergyInput>? lighting = null, InternalHeatGainCalculationOptions? options = null)
{
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    return new B8110InternalHeatGainCalculator(Profiles()).Calculate(prepared, lighting, options);
}

EawProject ResidentialProject(double dhwJanuary = 0.0, double preparedLightingJanuary = 0.0)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(FindRepositoryFile("examples/minimal-project.contract-example.json")));
    return WithTransfer(project, dhwJanuary, preparedLightingJanuary);
}

EawProject NonResidentialProject(double preparedLightingJanuary = 0.0)
{
    var project = ResidentialProject();
    var zone = project.UseZones.Single() with
    {
        UsageProfileId = new UsageProfileId("OFFICE"),
        IsCooled = true,
        ConditionedNetFloorAreaSquareMetres = 64.0,
    };
    project = project with
    {
        RegulatoryContext = project.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        Building = project.Building with
        {
            ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
            ConditionedNetFloorAreaSquareMetres = 64.0,
        },
        UseZones = new[] { zone },
    };
    return WithTransfer(project, 0.0, preparedLightingJanuary);
}

EawProject WithTransfer(EawProject project, double dhwJanuary, double lightingJanuary)
{
    var transfer = new ZoneExternalBalanceTransfer(
        project.UseZones.Single().Id,
        MonthVector(dhwJanuary),
        MonthVector(lightingJanuary),
        "test-fixture");
    return project with { ExternalBalanceTransfers = new ExternalBalanceTransfers(new[] { transfer }) };
}

IReadOnlyList<ZoneAnnualLightingEnergyInput> Lighting(EawProject project, double beleb, double mu) =>
    new[] { new ZoneAnnualLightingEnergyInput(project.UseZones.Single().Id, beleb, mu, "test-lighting") };

MonthlyValues<EnergyKWh> MonthVector(double january) => new(new[] { january, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 });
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

void HasDiagnostic(InternalHeatGainCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}.");
void Nearly(double actual, double expected, double tolerance = 1e-9)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance * Math.Max(1.0, Math.Abs(expected)))
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}.");
}
void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
void AssertThrows<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected exception {typeof(T).Name}.");
}
