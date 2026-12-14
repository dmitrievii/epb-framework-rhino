using IVANCALC.Eaw.Normative.At2025.H5056_1;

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

const H5056HeatingDhwPreset Solar = H5056HeatingDhwPreset.EfhSolarThermalWoodChip;

// AUD-H5056-021 — Table-49 topology: no DHW storage, but one biomass heating buffer exists.
var meta = H5056HeatingDhwCatalog.Metadata(Solar);
Check(meta.Features.HasFlag(H5056SystemFeature.DomesticHotWater), "Solar preset has DHW service");
Check(meta.Features.HasFlag(H5056SystemFeature.SpaceHeating), "Solar preset has space-heating service");
Check(meta.Features.HasFlag(H5056SystemFeature.SolarThermal), "Solar preset has solar thermal");
Check(meta.Features.HasFlag(H5056SystemFeature.HeatingStorage), "Solar preset has heating storage");
Check(!meta.Features.HasFlag(H5056SystemFeature.DhwStorage), "Solar preset has no phantom DHW storage");
Check(meta.Features.HasFlag(H5056SystemFeature.CombinedGeneration), "Solar preset uses combined biomass generation");

var dhw = H5056DhwLossCatalog.Resolve(Solar);
Check(dhw.StorageType == H5056DhwStorageType.None, "Table49 DHW storage = none");
Check(!dhw.HasCirculation, "Table49 DHW has no circulation");
Check(dhw.DistributionLocation == H5056PipeLocation.Conditioned && dhw.RiserLocation == H5056PipeLocation.Conditioned,
    "Table49 DHW distribution and riser conditioned");
Check(dhw.DistributionInsulation == H5056PipeInsulationRatio.ThreeThirds && dhw.RiserInsulation == H5056PipeInsulationRatio.ThreeThirds,
    "Table49 DHW distribution and riser 3/3 insulated");
Check(dhw.BranchMaterial == H5056DhwBranchMaterial.Plastic, "Table49 DHW branch is plastic");

Check(H5056HeatingStorageCatalog.TryResolve(Solar, null, out var storage), "Table49 heating storage row resolves");
Check(storage.AgeClass == H5056HeatingStorageAgeClass.From1994, "Heating storage age 1994+");
Check(storage.SizingRoute == H5056HeatingStorageSizingRoute.OtherHeatingSystem, "Heating storage Table30 25 L/kW route");
Check(storage.TemperatureRoute == H5056HeatingStorageTemperatureRoute.SolarWithoutDhw, "Heating storage Table33 solar/no-DHW route");
Check(storage.Location == H5056PipeLocation.Unconditioned, "Heating storage unconditioned");
Check(storage.ConnectionsInsulated, "Heating storage base connections insulated");
Check(!storage.HasSolarRegister, "Unprinted Table32 solar-register pair is not guessed");
Check(!storage.SourceTranscribed, "Unresolved register applicability prevents source closure");
Nearly(H5056HeatingStorageCatalog.DefaultVolumeLitres(storage.SizingRoute, 25.0), 625.0, 1e-12, "Table30 volume 25 kW -> 625 L");
Nearly(H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(storage.AgeClass, 625.0),
    0.5 + 0.25 * Math.Pow(625.0, 0.4), 1e-12, "Table29 storage test loss");
Nearly(H5056HeatingStorageCatalog.ConnectionLossWattsPerKelvin(storage), 0.66, 1e-12, "Table31 insulated base connections only");
Nearly(H5056HeatingStorageCatalog.OperatingTemperatureCelsius(storage, 35.0), 55.0, 1e-12, "Table33 solar/no-DHW temperature");

var generation = H5056HeatingGenerationCatalog.Resolve(Solar);
Check(generation.Route == H5056HeatingGenerationRoute.CombinedBoiler, "Table49 combined biomass generation route");
Nearly(generation.NominalPowerPerSystemKilowatts, 25.0, 1e-12, "Table49 combined nominal power");
Check(generation.Fuel == H5056BoilerFuel.Solid && generation.Modulating, "Table49 automatic modulating solid-fuel boiler");
Nearly(generation.EfficiencyA, 71.3, 1e-12, "Table67 Hackgut A");
Nearly(generation.EfficiencyB, 6.7, 1e-12, "Table67 Hackgut B");
Nearly(generation.EfficiencyC, 68.3, 1e-12, "Table67 Hackgut C");
Nearly(generation.EfficiencyD, 7.7, 1e-12, "Table67 Hackgut D");
Nearly(generation.StandbyE, 3.2, 1e-12, "Table67 Hackgut E");
Nearly(generation.StandbyF, 0.8, 1e-12, "Table67 Hackgut F");

// AUD-H5056-019 — typed Section-13 row and Eq.(257), independent annual identity.
var aux = H5056AuxiliaryEnergyCatalog.Resolve(Solar);
Check(aux.HasHydronicHeatingDistributionPump && aux.HasHeatingStorageChargingPump, "Solar auxiliary row includes heating and storage pumps");
Check(!aux.HasDhwCirculationPump && !aux.HasDhwStorageChargingPump && !aux.HasDhwHeatExchangerChargingPump,
    "Solar auxiliary row has no phantom DHW pumps");
Check(aux.BurnerFanType == H5056AuxiliaryBurnerFanType.SolidFuel, "Solar auxiliary row biomass burner fan");
Check(aux.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw, "Solar auxiliary row biomass screw feed");
Check(aux.ComponentAge == H5056AuxiliaryComponentAge.Before2004, "Solar auxiliary fan age before 2004");

var pPump = H5056NormativeEquationKernel.Table59SolarCollectorPumpPowerWatts(6.25);
var runtimes = H5056NormativeEquationKernel.Table60SolarAnnualRuntimes(true);
Nearly(pPump, 67.5, 1e-12, "Table59 collector-pump power");
Nearly(runtimes.PumpRuntimeHours, 1500.0, 1e-12, "Table60 pump runtime");
Nearly(runtimes.ValveRuntimeHours, 7500.0, 1e-12, "Table60 valve runtime");
var days = new[] { 31d, 28d, 31d, 30d, 31d, 30d, 31d, 31d, 30d, 31d, 30d, 31d };
var eq257Annual = 0.0;
for (var i = 0; i < 12; i++)
    eq257Annual += H5056NormativeEquationKernel.Eq257SolarAuxiliaryEnergy(
        3.0, days[i], pPump, runtimes.PumpRuntimeHours, 7.0, runtimes.ValveRuntimeHours, 1.0, 12.0);
Nearly(eq257Annual, 180.03, 1e-9, "Eq257 annual identity");

// PH50-H5056-001 — Eq.(25) recoverable solar-pipe losses must enter Eq.(74), not remain zero.
var withoutSolarRecovery = H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(
    100.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.0, 0.0, 0.0);
var withSolarRecovery = H5056NormativeEquationKernel.Eq74RequiredHeatingEnergy(
    100.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.5, 0.0, 0.0, 0.0, 20.0);
Nearly(withoutSolarRecovery, 100.0, 1e-12, "Eq74 baseline without solar recovery");
Nearly(withSolarRecovery, 90.0, 1e-12, "Eq74 includes recoverable Eq25 solar-pipe loss");

// AUD-H5056-022 — aggregate 20% cap is source-visible, monthly proportional curtailment is reconciliation only.
Nearly(H5056SolarThermalSourceSemantics.ProportionalHeatingPeriodCapScale(1000.0, 150.0), 1.0, 1e-12, "Solar cap below limit");
Nearly(H5056SolarThermalSourceSemantics.ProportionalHeatingPeriodCapScale(1000.0, 300.0), 2.0 / 3.0, 1e-12, "Solar cap proportional reconciliation");
Check(H5056SolarThermalSourceSemantics.HeatingPeriodCapProportionalReconciliationProfileId.Contains("RECONCILIATION", StringComparison.Ordinal),
    "Solar cap has explicit reconciliation profile");
Check(!H5056SolarThermalSourceSemantics.SourceSemanticsClosedForPreset(Solar), "Solar source semantics remain non-closed");
Check(H5056SolarThermalSourceSemantics.ProductionExecutionAllowedForPreset(Solar), "Solar reconciliation remains executable with explicit provenance");

// AUD-H5056-023 and Phase-5.0 rejected AUD-H5056-020 are explicit semantic boundaries, not target-fitted behavior.
Check(H5056SolarThermalSourceSemantics.Part2ClimateRowSemanticMappingProfileId.Contains("TABLE50-RK-SK-SEMANTIC", StringComparison.Ordinal),
    "Table50 climate rows mapped semantically rather than by conflicting prose number");
Check(meta.Readiness.OpenFindings.Contains("AUD-H5056-022"), "Readiness exposes solar-cap source gap");
Check(meta.Readiness.OpenFindings.Contains("AUD-H5056-023"), "Readiness exposes Table50 editorial conflict");
Check(meta.Readiness.OpenFindings.Contains("AT25-REQ-13"), "Readiness exposes collector-pipe source gap");
Check(meta.Readiness.OpenFindings.Contains("NAQ-H5056-015"), "Readiness exposes heating-storage register ambiguity");
Check(meta.Readiness.OpenFindings.Contains("AUD-H5056-008"), "Readiness preserves combined biomass shared-feed ambiguity");
Check(meta.Readiness.ExecutionAllowed, "Solar generic calculation executable under named reconciliations");

if (failures.Count > 0)
{
    Console.Error.WriteLine($"PHASE 5.5 SOLAR-THERMAL TESTS FAILED: {failures.Count}");
    foreach (var failure in failures) Console.Error.WriteLine("FAIL | " + failure);
    return 1;
}

Console.WriteLine("PHASE 5.5 SOLAR-THERMAL TESTS PASS");
Console.WriteLine("AUD-H5056-019 Eq.(257) typed Section-13 route; annual identity 180.03 kWh");
Console.WriteLine("AUD-H5056-021 Table-49 storage topology: no DHW storage + heating buffer");
Console.WriteLine("PH50-H5056-001 Eq.(25) recoverable solar-pipe loss propagated into Eq.(74)");
Console.WriteLine("AUD-H5056-022 monthly 20% cap remains named non-source-closed reconciliation");
Console.WriteLine("AUD-H5056-020 remains rejected on normative basis: no target-driven S45 substitution in Eq.(257)");
return 0;
