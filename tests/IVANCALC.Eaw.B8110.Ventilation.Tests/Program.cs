using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();

Run("Residential natural baseline", () =>
{
    var result = Calculate(ResidentialNatural()).Result!;
    Nearly(result.EffectiveAirVolumeCubicMetres, 64.0 * 2.6);
    Nearly(result.TotalConductanceHeating.January, 0.34 * 0.4 * 64.0 * 2.6);
    Nearly(result.TotalConductanceCooling.January, result.TotalConductanceHeating.January);
});

Run("Infiltration upper branch", () =>
{
    var p = SetN50(ResidentialMechanical(), 2.0);
    Nearly(Calculate(p).Result!.Zones.Single().InfiltrationAirChangeRatePerHour, 0.11);
});

Run("Infiltration linear branch includes 1.50", () =>
{
    var p = SetN50(ResidentialMechanical(), 1.5);
    Nearly(Calculate(p).Result!.Zones.Single().InfiltrationAirChangeRatePerHour, 0.105);
});

Run("Infiltration lower branch", () =>
{
    var p = SetN50(ResidentialMechanical(), 0.5);
    Nearly(Calculate(p).Result!.Zones.Single().InfiltrationAirChangeRatePerHour, 0.04);
});

Run("Residential mechanical heat recovery", () =>
{
    var result = Calculate(ResidentialMechanical()).Result!.Zones.Single();
    var etaEffective = 0.75 * 0.8;
    var etaTotal = 1.0 - (1.0 - etaEffective) * (1.0 - 0.15);
    Nearly(result.EffectiveHeatRecoveryTemperatureEfficiency, etaEffective);
    Nearly(result.TotalSystemTemperatureEfficiencyHeating, etaTotal);
    var flow = ((0.4 - 0.07) * (1.0 - etaTotal) + 0.07) * (64.0 * 2.6);
    Nearly(result.TotalConductanceHeating.January, 0.34 * flow);
});

Run("Residential moisture recovery equation 27 is capped", () =>
{
    var p = ResidentialMechanical();
    p = p with { VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { HeatRecoveryTemperatureEfficiency = 0.95, HeatRecoveryMoistureEfficiency = 0.8, HeatRecoveryDuctCorrectionFactor = 1.0 } } };
    Nearly(Calculate(p).Result!.Zones.Single().HeatRecoveryTemperatureEfficiencyBeforeDuctCorrection, 1.0);
});

Run("Residential mixed volume closure", () =>
{
    var p = ResidentialMechanical();
    p = p with { VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { Mode = VentilationMode.Mixed, MechanicalVentilatedVolumeFraction = 0.6 } } };
    var z = Calculate(p).Result!.Zones.Single();
    Nearly(z.MechanicallyVentilatedVolumeCubicMetres, z.EffectiveAirVolumeCubicMetres * 0.6);
    Nearly(z.NaturallyVentilatedVolumeCubicMetres, z.EffectiveAirVolumeCubicMetres * 0.4);
});

Run("Summer bypass removes heat recovery but preserves EWT cooling", () =>
{
    var p = ResidentialMechanical();
    p = p with { VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { SummerBypassAvailable = true } } };
    var z = Calculate(p).Result!.Zones.Single();
    Nearly(z.TotalSystemTemperatureEfficiencyCooling, -0.15);
    var flow = ((0.4 - 0.07) * (1.0 - (-0.15)) + 0.07) * z.EffectiveAirVolumeCubicMetres;
    Nearly(z.TotalConductanceCooling.January, 0.34 * flow);
});

Run("Residential mechanical ventilation without WRG uses natural-volume branch", () =>
{
    var p = ResidentialMechanical();
    p = p with
    {
        VentilationDefinitions = new[]
        {
            p.VentilationDefinitions[0] with
            {
                HeatRecoveryTemperatureEfficiency = null,
                GroundHeatExchangerEfficiencyHeating = 0.0,
                GroundHeatExchangerEfficiencyCooling = 0.0,
                SummerBypassAvailable = false,
            }
        }
    };
    var z = Calculate(p).Result!.Zones.Single();
    Nearly(z.MechanicallyVentilatedVolumeCubicMetres, 0.0);
    Nearly(z.NaturallyVentilatedVolumeCubicMetres, z.EffectiveAirVolumeCubicMetres);
    Nearly(z.TotalConductanceHeating.January, 0.34 * 0.4 * z.EffectiveAirVolumeCubicMetres);
});

Run("Insufficient residential airflow blocks calculation", () =>
{
    var p = ResidentialMechanical();
    p = p with { VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { MechanicalAirFlowCubicMetresPerHour = 10.0 } } };
    var calculation = Calculate(p);
    Assert(calculation.Result is null, "Insufficient airflow unexpectedly succeeded.");
    HasDiagnostic(calculation, "EAW-VNT-CALC-011", DiagnosticSeverity.Error);
});

Run("Insufficient residential airflow can be warning", () =>
{
    var p = ResidentialMechanical();
    p = p with { VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { MechanicalAirFlowCubicMetresPerHour = 10.0 } } };
    var calculation = Calculate(p, new VentilationCalculationOptions(treatInsufficientResidentialMechanicalAirflowAsError: false));
    Assert(calculation.Result is not null, "Warning policy blocked calculation.");
    HasDiagnostic(calculation, "EAW-VNT-CALC-011", DiagnosticSeverity.Warning);
});

Run("Non-residential natural heating equation 36", () =>
{
    var result = Calculate(NonResidentialNatural()).Result!.Zones.Single();
    var profile = Profiles().Resolve(new UsageProfileId("OFFICE"));
    var expectedRate = 1.05 * 12.0 * profile.MonthlyUsageDays.January / (31.0 * 24.0); // AT25-X-001 Part2-reconciled monthly t
    Nearly(result.NaturalAirChangeRatesHeating.January, expectedRate);
    Nearly(result.TotalConductanceHeating.January, 0.34 * result.EffectiveAirVolumeCubicMetres * expectedRate);
});

Run("Non-residential night ventilation equation 38", () =>
{
    var p = NonResidentialNatural();
    p = p with { UseZones = new[] { p.UseZones[0] with { IsCooled = true } }, VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { NightVentilationAvailable = true } } };
    var z = Calculate(p).Result!.Zones.Single();
    Assert(z.NaturalAirChangeRatesCooling.January > z.NaturalAirChangeRatesHeating.January, "Night ventilation did not increase cooling air change.");
});

Run("Non-residential 24-hour profile does not double-count night overlap", () =>
{
    var p = NonResidentialNatural();
    p = p with
    {
        UseZones = new[] { p.UseZones[0] with { UsageProfileId = new UsageProfileId("HOSPITAL"), IsCooled = true } },
        VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { NightVentilationAvailable = true } },
    };
    var z = Calculate(p).Result!.Zones.Single();
    var profile = Profiles().Resolve(new UsageProfileId("HOSPITAL"));
    var days = profile.MonthlyUsageDays.January;
    var expected = (1.05 * 24.0 + (1.5 - 1.05) * 8.0) * days / (24.0 * days);
    Nearly(z.NaturalAirChangeRatesCooling.January, expected);
});

Run("Non-residential RLT requires H5057 transfer", () =>
{
    var calculation = Calculate(NonResidentialMechanical());
    Assert(calculation.Result is null, "Missing H5057 transfer unexpectedly succeeded.");
    HasDiagnostic(calculation, "EAW-VNT-CALC-012", DiagnosticSeverity.Error);
});

Run("Non-residential RLT equations 42 and 43", () =>
{
    var p = NonResidentialMechanical();
    var transfer = Transfer(p.VentilationDefinitions[0].Id, 0.5, 0.8);
    var z = Calculate(p, new VentilationCalculationOptions(nonResidentialRltTransfers: new[] { transfer })).Result!.Zones.Single();
    var etaH = 1.0 - (1.0 - 0.7 * 0.9) * (1.0 - 0.1);
    Nearly(z.MechanicalConductanceHeating.January, 0.34 * z.EffectiveAirVolumeCubicMetres * 0.5 * (1.0 - etaH));
    Nearly(z.InfiltrationConductance.January, 0.34 * z.EffectiveAirVolumeCubicMetres * 0.07);
});

Run("Duplicate RLT transfer is rejected", () =>
{
    var p = NonResidentialMechanical();
    var transfer = Transfer(p.VentilationDefinitions[0].Id, 0.5, 0.8);
    var calculation = Calculate(p, new VentilationCalculationOptions(nonResidentialRltTransfers: new[] { transfer, transfer }));
    Assert(calculation.Result is null, "Duplicate transfer succeeded.");
    HasDiagnostic(calculation, "EAW-VNT-CALC-015", DiagnosticSeverity.Error);
});

Run("Negative RLT transfer is rejected", () =>
{
    var p = NonResidentialMechanical();
    var transfer = Transfer(p.VentilationDefinitions[0].Id, -0.1, 0.8);
    var calculation = Calculate(p, new VentilationCalculationOptions(nonResidentialRltTransfers: new[] { transfer }));
    Assert(calculation.Result is null, "Negative transfer succeeded.");
    HasDiagnostic(calculation, "EAW-VNT-CALC-013", DiagnosticSeverity.Error);
});

Run("Round duct equations 28 to 31", () =>
{
    var duct = new VentilationDuctSection("D", VentilationDuctShape.Round, 2.5, 0.04, 0.2, 0.44);
    var result = new B8110HeatRecoveryDuctCorrectionCalculator().CalculateInternal(
        new InternalHeatRecoveryDuctCorrectionInput(166.4, 0.4, duct, duct)).Result!;
    var resistance = Math.Log(0.44 / 0.2) / (2.0 * Math.PI * 0.04);
    Nearly(result.Ducts[0].LinearThermalResistanceMetreKelvinPerWatt, resistance);
    var total = (1.0 / resistance) * 2.5;
    Nearly(result.CorrectionFactor, Math.Exp(-total / (0.34 * 166.4 * 0.4)) * Math.Exp(-total / (0.34 * 166.4 * 0.4)));
});

Run("Rectangular duct equation 29", () =>
{
    var duct = new VentilationDuctSection("R", VentilationDuctShape.Rectangular, 3.0, 0.04, InnerWidthMetres: 0.4, InnerHeightMetres: 0.2, InsulationThicknessMetres: 0.05);
    var result = new B8110HeatRecoveryDuctCorrectionCalculator().CalculateInternal(
        new InternalHeatRecoveryDuctCorrectionInput(200.0, 0.5, duct, duct)).Result!;
    var resistance = 0.05 / (0.04 * (2.0 * 0.2 + 2.0 * 0.4 + 8.0 * 0.05));
    Nearly(result.Ducts[0].LinearThermalResistanceMetreKelvinPerWatt, resistance);
});

Run("External duct equations 32 to 35", () =>
{
    var extract = new VentilationDuctSection("AB", VentilationDuctShape.Round, 2.0, 0.04, 0.2, 0.4);
    var supply = new VentilationDuctSection("ZU", VentilationDuctShape.Round, 2.0, 0.04, 0.2, 0.4);
    var result = new B8110HeatRecoveryDuctCorrectionCalculator().CalculateExternal(
        new ExternalHeatRecoveryDuctCorrectionInput(166.4, 0.4, 0.4, 20.0, 0.0, 5.0, 0.75, extract, supply));
    Assert(result.Result is not null, "External detailed correction failed.");
    Assert(result.Result!.CorrectionFactor is > 0.0 and <= 1.0, "External correction factor outside 0..1.");
    var equations = result.Result.Trace.Entries.Select(x => x.NormReference.Equation).Where(x => x is not null).ToHashSet();
    foreach (var eq in new[] { "(28)", "(32)", "(33)", "(34)" }) Assert(equations.Contains(eq), $"Trace missing {eq}.");
});

Run("Invalid duct geometry is rejected", () =>
{
    var duct = new VentilationDuctSection("D", VentilationDuctShape.Round, 2.0, 0.04, 0.2, 0.1);
    var calculation = new B8110HeatRecoveryDuctCorrectionCalculator().CalculateInternal(
        new InternalHeatRecoveryDuctCorrectionInput(166.4, 0.4, duct, duct));
    Assert(calculation.Result is null, "Invalid duct succeeded.");
    HasDuctDiagnostic(calculation, "EAW-VNT-DUCT-004", DiagnosticSeverity.Error);
});

Run("Ventilation result is deterministic", () =>
{
    var a = Calculate(ResidentialMechanical()).Result!;
    var b = Calculate(ResidentialMechanical()).Result!;
    Nearly(a.TotalConductanceHeating.January, b.TotalConductanceHeating.January);
    Assert(a.Trace.Entries.Select(x => x.StepId).SequenceEqual(b.Trace.Entries.Select(x => x.StepId)), "Trace order changed.");
});

if (failures.Count == 0)
{
    Console.WriteLine("B8110 VENTILATION TESTS PASS: 23 cases");
    return 0;
}
Console.Error.WriteLine("B8110 VENTILATION TESTS FAIL");
foreach (var failure in failures) Console.Error.WriteLine(failure);
return 1;

At2025UsageProfileService Profiles() => new(new At2025ClimateDataRepository());

VentilationConductanceCalculation Calculate(EawProject project, VentilationCalculationOptions? options = null)
{
    var prepared = EawProjectPreparationService.Prepare(project, EawProjectValidationOptions.Strict);
    var geometry = new B8110GeometryCalculator().Calculate(prepared);
    if (geometry.Result is null)
        return new VentilationConductanceCalculation(null, geometry.Diagnostics);
    return new B8110VentilationConductanceCalculator(Profiles()).Calculate(prepared, geometry.Result, options);
}

EawProject ResidentialNatural()
{
    var p = EawJson.DeserializeProject(File.ReadAllText(FindRepositoryFile("examples/minimal-project.contract-example.json")));
    return p with { UseZones = new[] { p.UseZones[0] with { UsageProfileId = new UsageProfileId("WG_1_2") } } };
}

EawProject ResidentialMechanical()
{
    var p = ResidentialNatural();
    return p with
    {
        VentilationDefinitions = new[]
        {
            p.VentilationDefinitions[0] with
            {
                Mode = VentilationMode.Mechanical,
                MechanicalAirFlowCubicMetresPerHour = 160.0,
                HeatRecoveryTemperatureEfficiency = 0.75,
                HeatRecoveryDuctCorrectionFactor = 0.8,
                MechanicalVentilatedVolumeFraction = 1.0,
                GroundHeatExchangerEfficiencyHeating = 0.15,
                GroundHeatExchangerEfficiencyCooling = -0.15,
            }
        }
    };
}

EawProject NonResidentialNatural()
{
    var p = ResidentialNatural();
    return p with
    {
        RegulatoryContext = p.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        UseZones = new[] { p.UseZones[0] with { UsageProfileId = new UsageProfileId("OFFICE"), IsCooled = true } },
        VentilationDefinitions = new[] { p.VentilationDefinitions[0] with { HygienicAirChangeRatePerHour = 1.05 } },
    };
}

EawProject NonResidentialMechanical()
{
    var p = NonResidentialNatural();
    return p with
    {
        VentilationDefinitions = new[]
        {
            p.VentilationDefinitions[0] with
            {
                Mode = VentilationMode.Mechanical,
                MechanicalAirFlowCubicMetresPerHour = 1000.0,
                HeatRecoveryTemperatureEfficiency = 0.7,
                HeatRecoveryDuctCorrectionFactor = 0.9,
                MechanicalVentilatedVolumeFraction = 1.0,
                GroundHeatExchangerEfficiencyHeating = 0.1,
                GroundHeatExchangerEfficiencyCooling = -0.1,
                SummerBypassAvailable = false,
            }
        }
    };
}

EawProject SetN50(EawProject p, double n50) => p with
{
    AirTightnessDefinitions = new[] { p.AirTightnessDefinitions[0] with { AirChangeRateAt50PascalPerHour = n50 } }
};

NonResidentialRltAirChangeTransfer Transfer(VentilationId id, double heating, double cooling) => new(
    id,
    new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(heating, 12)),
    new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(cooling, 12)),
    "H5057-FIXTURE");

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

void HasDiagnostic(VentilationConductanceCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}.");
void HasDuctDiagnostic(HeatRecoveryDuctCorrectionCalculation calculation, string code, DiagnosticSeverity severity) =>
    Assert(calculation.Diagnostics.Any(x => x.Code == code && x.Severity == severity), $"Missing diagnostic {code}/{severity}.");
void Nearly(double actual, double expected, double tolerance = 1e-9)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"Expected {expected:G17}, got {actual:G17}.");
}
void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
void Run(string name, Action body)
{
    try { body(); Console.WriteLine($"PASS: {name}"); }
    catch (Exception ex) { failures.Add($"{name}: {ex.Message}"); }
}
