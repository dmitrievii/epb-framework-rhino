using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;

var failures = new List<string>();
void Check(bool condition, string name, string? detail = null)
{
    if (!condition) failures.Add(detail is null ? name : $"{name}: {detail}");
}
void Nearly(double actual, double expected, double tol, string name)
{
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tol)
        failures.Add($"{name}: actual={actual:R}, expected={expected:R}, tol={tol:R}");
}
void ThrowsCode(Action action, string code, string name)
{
    try { action(); failures.Add($"{name}: expected {code} but no exception was thrown"); }
    catch (Exception ex) when (ex.Message.Contains(code, StringComparison.Ordinal)) { }
    catch (Exception ex) { failures.Add($"{name}: expected {code}, got {ex.GetType().Name}: {ex.Message}"); }
}

// AUD-H5056-026 / H5057 Eq.(104): independent process-airflow correction discriminator.
var qcorr = H5057EquationKernel.Eq104AirHeatingDemandCorrection(
    5000.0, 1500.0, 0.0, 0.0, 30.0,
    12.0, 20.0, 20.0, -2.0, 0.70);
Nearly(qcorr, 1884.96, 1e-9, "H5057 Eq104 discriminator");

// AUD-H5056-025/028: §11 is additive/topology-dependent, not an efficiency product.
var qlh = 1000.0;
var qwa = H5056NormativeEquationKernel.Eq180AirHeatingEmissionLoss(qlh, 1.0);
var qwv = H5056NormativeEquationKernel.Eq183AirDistributionLossDefault(qlh, 0.10);
var qwu = H5056NormativeEquationKernel.Eq184AirHeatingTransferLoss(qlh, 0.95);
var qlhLoss = H5056NormativeEquationKernel.Eq179AirHeatingLoss(qwa, qwv, qwu, 200.0);
Nearly(qwa, 0.0, 1e-12, "Eq180 emission default");
Nearly(qwv, 100.0, 1e-12, "Eq183 distribution default");
Nearly(qwu, 50.0, 1e-12, "Eq184 transfer loss");
Nearly(qlhLoss, 350.0, 1e-12, "Eq179 total loss");
Nearly(qwa + qwv, 100.0, 1e-12, "Eq26 recoverable air-heating loss");
var direct = H5056NormativeEquationKernel.Eq187DirectSecondStageSupply(1.0, qlh, qlhLoss, 200.0, 0.0);
var indirect = H5056NormativeEquationKernel.Eq188IndirectAirHeatingSupply(qlh, qlhLoss, 200.0, 0.0);
var negativeIndirect = H5056NormativeEquationKernel.Eq188IndirectAirHeatingSupply(qlh, qlhLoss, 200.0, direct);
Nearly(direct, 1550.0, 1e-12, "Printed Eq187 direct discriminator");
Nearly(indirect, 1150.0, 1e-12, "Printed Eq188 indirect discriminator");
Nearly(negativeIndirect, -400.0, 1e-12, "Printed Eq188 conflict remains visible without clamp");

// AUD-H5056-027/030: Eq.(190)-(196) scalar surface is implemented, but runtime remains explicit evidence.
var frost = new H5057FrostProtectionDefinition(
    H5057FrostPreheaterControlKind.Uncontrolled,
    Residential: true,
    HeatRecoveryEfficiencyOrFraction: 0.80,
    AirLeakageEfficiency: 1.0,
    VolumeFlowCubicMetresPerHour: 1000.0,
    DesignOutdoorTemperatureCelsius: -13.4,
    ExplicitUncontrolledRuntimeHours: 100.0,
    SourceInputsClosed: true);
var thetaMin = H5056NormativeEquationKernel.Eq190To191FrostMinimumSupplyTemperature(14.0, 0.8);
var thetaNeVw = H5056NormativeEquationKernel.Eq195FrostDesignOutdoorTemperatureBeforeRecovery(-13.4, 5.0);
var pelSpec = H5056NormativeEquationKernel.Eq194SpecificFrostPreheaterPower(thetaMin, thetaNeVw);
var pel = H5056NormativeEquationKernel.Eq193FrostPreheaterPowerKilowatts(pelSpec, 1.0, 1000.0);
Nearly(thetaMin, -4.3, 1e-12, "Eq190 theta FRL min");
Nearly(thetaNeVw, -18.4, 1e-12, "Eq195 design temperature");
Nearly(pelSpec, 4.794, 1e-12, "Eq194 specific power");
Nearly(pel, 4.794, 1e-12, "Eq193 frost preheater power");
Nearly(H5056AirHeatingCalculator.CalculateFrostEvidence(frost)[0], 479.4, 1e-9, "Eq192 explicit-runtime frost evidence");
ThrowsCode(() => new H5057FrostProtectionDefinition(
        H5057FrostPreheaterControlKind.Uncontrolled, true, 0.8, 1.0, 1000.0, -13.4,
        ExplicitUncontrolledRuntimeHours: null, SourceInputsClosed: true).Validate(),
    "EAW-H5056-AIR-030", "Missing frost runtime fails closed");

// Source-exact pure-indirect central outdoor-air route integrates Eq.(178)-(184)/(188).
var zoneId = new ZoneId("Z-PH56");
var ventilationId = new VentilationId("RLT-PH56");
var e0 = MonthlyValues<EnergyKWh>.Zero;
var a0 = MonthlyValues<AirChangeRatePerHour>.Zero;
var qlhMonthly = Energy(1000.0);
var qcorrMonthly = Energy(200.0);
var airZone = new H5057ZoneResult(zoneId, ventilationId, H5057SystemKind.VariableVolumeProcess,
    H5057ConditioningKind.Heating, a0, a0, e0, e0, qlhMonthly, e0, e0, qcorrMonthly, true, "phase56 source-closed")
{
    EffectiveAirVolumeCubicMetres = 1000.0,
    HeatingOperatingVolumeFlowCubicMetresPerHour = Month(500.0),
    DailyRltRuntimeHours = Month(10.0),
    MonthlyUsageDays = Month(20.0),
};
var airDef = new H5057RltDefinition(ventilationId, H5057SystemKind.VariableVolumeProcess, H5057ConditioningKind.Heating,
    "phase56", SourceInputsClosed: true)
{
    AirHeating = new H5057AirHeatingDefinition(
        H5057AirHeatingTopology.CentralOutdoorAirIndirect,
        H5057AirDistributionLossKind.OutsideConditionedInsulatedDefault,
        EmissionEfficiency: 1.0, TransferEfficiency: 0.95,
        SourceInputsClosed: true)
};
var airCalc = H5056AirHeatingCalculator.Resolve(airZone, airDef);
Nearly(airCalc.TotalLoss[0], 350.0, 1e-12, "Integrated indirect Eq179");
Nearly(airCalc.RecoverableLoss[0], 100.0, 1e-12, "Integrated Eq26 recoverable");
Nearly(airCalc.IndirectSupply[0], 1150.0, 1e-12, "Integrated Eq188 indirect");
Check(airCalc.SourceClosed, "Pure-indirect route source closed");

var directDef = airDef with { AirHeating = airDef.AirHeating! with { Topology = H5057AirHeatingTopology.CentralOutdoorAirDirect } };
ThrowsCode(() => H5056AirHeatingCalculator.Resolve(airZone, directDef), "EAW-H5056-AIR-028", "Direct Qcorr conflict blocks production");
var mixedDef = airDef with { AirHeating = airDef.AirHeating! with { Topology = H5057AirHeatingTopology.CentralMixedAir } };
ThrowsCode(() => H5056AirHeatingCalculator.Resolve(airZone, mixedDef), "EAW-H5056-AIR-029", "Mixed-air topology blocks production");
ThrowsCode(() => H5056AirHeatingCalculator.Resolve(airZone with { SourceInputsClosed = false }, airDef), "EAW-H5057-XSTD-015", "Source-open H5057 blocks downstream air heating");
var frostDef = airDef with { FrostProtection = frost };
ThrowsCode(() => H5056AirHeatingCalculator.Resolve(airZone, frostDef), "EAW-H5056-AIR-030", "Frost production allocation remains fail-closed");

// AUD-H5056-039 / Table 61: zero QSt,RLT does not suppress evaporative pump electricity.
var evapHum = new H5057HumidifierDefinition(
    H5057HumidifierKind.Evaporative, H5057HumidityRequirement.WithTolerance,
    H5057EvaporativeHumidifierType.RecirculatingSpray,
    H5057EvaporativeControlKind.SpeedControlled,
    6.0, null, true, "phase56 Table61");
var evapRow = H5056HumidificationCatalog.ResolveTable61(
    H5057EvaporativeHumidifierType.RecirculatingSpray,
    H5057EvaporativeControlKind.SpeedControlled, 6.0);
Nearly(evapRow.ElectricalSpecificPowerWattsPerCubicMetrePerHour, 0.20, 1e-12, "Table61 Pel");
Nearly(evapRow.HumidificationFactor, 0.20, 1e-12, "Table61 fBe at 6g/kg");
Nearly(H5056NormativeEquationKernel.Eq258EvaporativeHumidifierPumpEnergy(1000, 0.5, 0.20, 10, 20, 0.20),
    4.0, 1e-12, "Eq258 zero-QSt independent discriminator");
ThrowsCode(() => H5056HumidificationCatalog.ResolveTable61(
    H5057EvaporativeHumidifierType.HighPressure, H5057EvaporativeControlKind.Cycled, 6.0),
    "EAW-H5056-HUM-061", "Unsupported Table61 combination fails closed");
ThrowsCode(() => H5056HumidificationCatalog.ResolveTable61(
    H5057EvaporativeHumidifierType.RecirculatingSpray, H5057EvaporativeControlKind.SpeedControlled, 7.0),
    "EAW-H5056-HUM-061", "Table61 humidity interpolation prohibited");

var baseHeating = HeatingFixture(zoneId);
var evapRlt = RltFixture(zoneId, ventilationId, e0, true, sourceSurfaceClosed: true);
var evapDef = new H5057RltDefinition(ventilationId, H5057SystemKind.VariableVolumeProcess,
    H5057ConditioningKind.HeatingHumidificationCooling, "phase56", SourceInputsClosed: true, Humidifier: evapHum);
ThrowsCode(() => H5056RltCoupling.Apply(baseHeating, evapRlt with { OperatingPeriods = Array.Empty<H5057ZoneOperatingPeriodResult>() }, new[] { evapDef }),
    "EAW-H5057-XSTD-015", "Evaporative calculation rejects absent typed H5056 period");
var evapApplied = H5056RltCoupling.Apply(baseHeating, evapRlt, new[] { evapDef });
Nearly(evapApplied.Zones[0].Ledger.HumidificationFinalEnergy[0], 4.0, 1e-12, "Integrated zero-QSt evaporative energy");
Nearly(evapApplied.Zones[0].Ledger.HumidificationFinalEnergyElectricity[0], 4.0, 1e-12, "Evaporative carrier electricity");

// AUD-H5056-040 / Table 62: all five factors and physical carrier identities.
var expected62 = new[]
{
    (H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance, 1.16, H5056HumidificationFinalEnergyCarrier.Electricity),
    (H5057SteamHumidifierTechnology.GasRawWaterCondensingBased, 1.51, H5056HumidificationFinalEnergyCarrier.GaseousFossil),
    (H5057SteamHumidifierTechnology.OilRawWaterCondensingBased, 1.45, H5056HumidificationFinalEnergyCarrier.LiquidFossil),
    (H5057SteamHumidifierTechnology.DistrictSteamWithoutJacket, 1.44, H5056HumidificationFinalEnergyCarrier.DistrictSteam),
    (H5057SteamHumidifierTechnology.DistrictSteamWithJacket, 1.55, H5056HumidificationFinalEnergyCarrier.DistrictSteam),
};
foreach (var (technology, factor, carrier) in expected62)
{
    var row = H5056HumidificationCatalog.ResolveTable62(technology);
    Nearly(row.EndEnergyFactor, factor, 1e-12, $"Table62 factor {technology}");
    Check(row.Carrier == carrier, $"Table62 carrier {technology}");
    Nearly(H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(100.0, row.EndEnergyFactor), 100.0 * factor, 1e-12,
        $"Eq259 {technology}");
}

var steamHum = new H5057HumidifierDefinition(
    H5057HumidifierKind.Steam, H5057HumidityRequirement.WithTolerance,
    SteamTechnology: H5057SteamHumidifierTechnology.GasRawWaterCondensingBased,
    SourceInputsClosed: true, SourceNote: "phase56 Table62");
var steamRlt = RltFixture(zoneId, ventilationId, Energy(100.0), true, sourceSurfaceClosed: true);
var steamDef = new H5057RltDefinition(ventilationId, H5057SystemKind.VariableVolumeProcess,
    H5057ConditioningKind.HeatingHumidificationCooling, "phase56", SourceInputsClosed: true, Humidifier: steamHum);
var steamApplied = H5056RltCoupling.Apply(baseHeating, steamRlt, new[] { steamDef });
Nearly(steamApplied.Zones[0].Ledger.HumidificationFinalEnergy[0], 151.0, 1e-12, "Integrated gas steam Eq259 aggregate");
Nearly(steamApplied.Zones[0].Ledger.HumidificationFinalEnergyGaseousFossil[0], 151.0, 1e-12, "Integrated gas steam carrier");
Nearly(steamApplied.Zones[0].Ledger.HumidificationFinalEnergyElectricity[0], 0.0, 1e-12, "Gas steam not mislabeled electricity");
ThrowsCode(() => H5056RltCoupling.Apply(baseHeating, steamRlt with { SourceSurfaceClosed = false }, new[] { steamDef }),
    "EAW-H5057-XSTD-015", "Source-open H5057 blocks downstream humidification");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 5.6 AIR/RLT/FROST/HUMIDIFICATION TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine("FAIL | " + failure);
    return 1;
}

Console.WriteLine("PHASE 5.6 AIR/RLT/FROST/HUMIDIFICATION TESTS PASS");
Console.WriteLine("H5057 Eq.(104): 1884.96 kWh discriminator PASS");
Console.WriteLine("H5056 Eq.(178)-(184)/(188): pure-indirect source-exact route PASS");
Console.WriteLine("H5056 Eq.(187)/(188) Qcorr conflict remains visible and direct/combined production is blocked");
Console.WriteLine("H5056 Eq.(190)-(196): explicit-runtime frost scalar evidence PASS; automatic duration remains blocked");
Console.WriteLine("H5056 Eq.(258)/(260): zero-QSt evaporative discriminator 4.0 kWh PASS");
Console.WriteLine("H5056 Eq.(259)/Table62: 5/5 factors and carrier identities PASS");
return 0;

static MonthlyValues<EnergyKWh> Energy(double january) =>
    new(new[] { january,0d,0d,0d,0d,0d,0d,0d,0d,0d,0d,0d });
static double[] Month(double january) =>
    new[] { january,0d,0d,0d,0d,0d,0d,0d,0d,0d,0d,0d };

static H5056HeatingDhwResult HeatingFixture(ZoneId zoneId)
{
    var z = MonthlyValues<EnergyKWh>.Zero;
    var ledger = new H5056MonthlySystemLedger(z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z,z);
    var zone = new H5056ZoneHeatingDhwSystemResult(zoneId, H5056HeatingDhwPreset.NwgDistrictHeating60_35,
        z,z,z,z,z,ledger,true,false,"phase56 test")
    {
        Readiness = H5056SourceReadiness.BaseChainSourceCandidate(true, "phase56-test")
    };
    return new H5056HeatingDhwResult(
        new H5056DhwPreBalanceResult(Array.Empty<H5056ZonePreBalanceResult>(), Array.Empty<Diagnostic>()),
        new[] { zone }, Array.Empty<Diagnostic>());
}

static H5057RltResult RltFixture(
    ZoneId zoneId,
    VentilationId ventilationId,
    MonthlyValues<EnergyKWh> humidification,
    bool zoneSourceClosed,
    bool sourceSurfaceClosed)
{
    var a = MonthlyValues<AirChangeRatePerHour>.Zero;
    var e = MonthlyValues<EnergyKWh>.Zero;
    var zone = new H5057ZoneResult(zoneId, ventilationId, H5057SystemKind.VariableVolumeProcess,
        H5057ConditioningKind.HeatingHumidificationCooling,
        a,a,e,e,e,e,humidification,e,zoneSourceClosed,"phase56 test")
    {
        EffectiveAirVolumeCubicMetres = 1000.0,
        HeatingOperatingVolumeFlowCubicMetresPerHour = Month(500.0),
        DailyRltRuntimeHours = Month(10.0),
        MonthlyUsageDays = Month(20.0),
    };
    return new H5057RltResult(new[] { zone }, Array.Empty<NonResidentialRltAirChangeTransfer>(),
        Array.Empty<Diagnostic>(), sourceSurfaceClosed, false)
    {
        // Explicit synthetic heating-month boundary; the 20 usage days in Eq.258 are declared, not inferred.
        OperatingPeriods = new[]{new H5057ZoneOperatingPeriodResult(zoneId,
            new double[]{31,28,31,30,31,30,31,31,30,31,30,31}.Select(d=>new H5057OperatingPeriodMonthResult(d,20,d,d,0,20,0)).ToArray(),
            true,"SYNTHETIC_H5056_PERIOD","Phase56 test fixture only")}
    };
}
