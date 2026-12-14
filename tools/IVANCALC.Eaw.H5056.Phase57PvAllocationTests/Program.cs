using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

static void Near(string id, double actual, double expected, double tol = 1e-9)
{
    if (Math.Abs(actual - expected) > tol)
        throw new InvalidOperationException($"{id}: expected {expected:G17}, got {actual:G17}, delta={actual-expected:G17}");
    Console.WriteLine($"PASS {id}: {actual:G17}");
}
static void True(string id, bool value)
{
    if (!value) throw new InvalidOperationException(id + ": expected true");
    Console.WriteLine("PASS " + id);
}
static MonthlyValues<EnergyKWh> V(params double[] first)
{
    var x = new double[12];
    Array.Copy(first, x, Math.Min(first.Length, 12));
    return new MonthlyValues<EnergyKWh>(x);
}
static H5050ScenarioResult PvScenario(double demand, double sol, double komp, double opt, double xmax, bool battery)
{
    var flows = new List<H5050MonthlyEnergyFlow>
    {
        new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, V(demand), "test demand"),
    };
    if (sol > 0) flows.Add(new(H5050EnergyUse.PhotovoltaicSolargebotGeneration, H5050EnergyCarrier.Electricity, V(sol), "Eq201", true));
    if (komp > 0) flows.Add(new(H5050EnergyUse.PhotovoltaicCompensationGeneration, H5050EnergyCarrier.Electricity, V(komp), "Eq202", true));
    if (opt > 0) flows.Add(new(H5050EnergyUse.PhotovoltaicOptimizationGeneration, H5050EnergyCarrier.Electricity, V(opt), "Eq203 reconciliation", true));
    var ledger = new H5050EnergyCarrierLedger(flows)
    {
        PhotovoltaicMaximumCoverageFraction = xmax,
        PhotovoltaicElectricalStoragePresent = battery,
        PhotovoltaicAllocationSourceClosed = !battery && opt == 0.0,
        PhotovoltaicAllocationSourceNote = "Phase57 discriminator"
    };
    var input = new H5050ScenarioInput(
        H5050ScenarioKind.RealReferenceClimate, ledger, V(demand), MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, 100.0, true, "test");
    return new H5050ScenarioCalculator().Calculate(input);
}

// AUD-H5056-031: direct-electric DHW storage must be present and Eq.(35) must not be zero.
foreach (var preset in new[]
{
    H5056HeatingDhwPreset.EfhPvDirectElectric,
    H5056HeatingDhwPreset.EfhPvDirectElectricBattery,
    H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate,
    H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,
})
{
    var meta = H5056HeatingDhwCatalog.Metadata(preset);
    True($"{preset}.DhwStorageFeature", meta.Features.HasFlag(H5056SystemFeature.DhwStorage));
    var row = H5056DhwLossCatalog.Resolve(preset);
    True($"{preset}.DirectElectricPost1994", row.StorageType == H5056DhwStorageType.DirectElectricPost1994);
    var d = H5056DhwLossCalculator.Calculate(
        preset, row, 192.0, 153.6,
        Enumerable.Repeat(30.0,12).ToArray(), 1.0,
        Enumerable.Repeat(0.0,12).ToArray(), 20.0);
    Near($"{preset}.StorageVolumeL", d.StorageVolumePerSystemLitres, 230.4, 1e-9);
    Near($"{preset}.StandbyLossKWhPerDay", d.StorageDailyStandbyLossPerSystemKilowattHours, 1.7648219095907343, 1e-12);
    Near($"{preset}.ConnectionWPerK", d.StorageConnectionLossPerSystemWattsPerKelvin, 0.54, 1e-12);
    Near($"{preset}.StorageLossAnnualKWh", d.StorageLosses.AnnualSum, 857.0279970006179, 1e-8);
}

// AUD-H5056-032: legal xmax discriminator 0.60 / 0.70, not the old implicit 1.00.
var noBattery = PvScenario(1000, 0, 1000, 0, 0.60, false);
Near("xmax0.60.netPV", noBattery.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0], 600.0);
Near("xmax0.60.final", noBattery.FinalEnergyDemand[0], 400.0);
Near("xmax0.60.export", noBattery.PhotovoltaicExport[0], 320.0);
var withBattery = PvScenario(1000, 0, 1000, 0, 0.70, true);
Near("xmax0.70.netPV", withBattery.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0], 700.0);
Near("xmax0.70.final", withBattery.FinalEnergyDemand[0], 300.0);
Near("battery.storageCharge", withBattery.PhotovoltaicAllocation.StorageCharge[0], 0.0);
Near("battery.storageDischarge", withBattery.PhotovoltaicAllocation.StorageDischarge[0], 0.0);
True("battery.dispatchSourceOpen", !withBattery.PhotovoltaicAllocation.BatteryDispatchSourceClosed);

// AUD-H5056-033: Solargebot improves ordinary path but cannot improve compensation-only Path 2.
var separated = PvScenario(1000, 600, 400, 0, 0.60, false);
Near("separated.totalNet", separated.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0], 600.0);
Near("separated.compNet", separated.PhotovoltaicAllocation.NetPhotovoltaicCompensation[0], 400.0);
Near("separated.path1Final", separated.FinalEnergyDemand[0], 400.0);
Near("separated.path2Final", separated.CompensationOnlyFinalEnergyDemand[0], 600.0);
var moreSolargebot = PvScenario(1000, 1000, 400, 0, 0.60, false);
Near("moreSolargebot.path1Final", moreSolargebot.FinalEnergyDemand[0], 400.0);
Near("moreSolargebot.path2Invariant", moreSolargebot.CompensationOnlyFinalEnergyDemand[0], 600.0);

// Eq.(217)/(218): proportional reduction across EEB components, not electricity-only min().
var mixedLedger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
{
    new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.GaseousFossil, V(600), "gas"),
    new(H5050EnergyUse.HouseholdElectricity, H5050EnergyCarrier.Electricity, V(400), "electricity"),
    new(H5050EnergyUse.PhotovoltaicCompensationGeneration, H5050EnergyCarrier.Electricity, V(1000), "pv", true),
}) { PhotovoltaicMaximumCoverageFraction = 0.60 };
var mixed = new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(
    H5050ScenarioKind.RealReferenceClimate, mixedLedger, V(600), MonthlyValues<EnergyKWh>.Zero,
    MonthlyValues<EnergyKWh>.Zero, V(400), 100, true, "mixed"));
Near("proportional.EEB", mixed.FinalEnergyDemand[0], 400.0);
Near("proportional.netPV", mixed.PhotovoltaicAllocation!.NetPhotovoltaicTotal[0], 600.0);

// AUD-H5056-035: explicit optimization power is executable only as a named source-open reconciliation.
var defExplicit = new H5056HeatingDhwDefinition(new ZoneId("Z"), H5056HeatingDhwPreset.EfhPvDirectElectric, "test")
{ PhotovoltaicPeakPowerPartition = new H5056PhotovoltaicPeakPowerPartition(0, 4, 1) };
var defaults = H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhPvDirectElectric));
var optResolution = H5056PhotovoltaicSourceSemantics.ResolvePartition(defExplicit, defaults);
True("xOpt.reconciliationSourceOpen", !optResolution.SourceClosed);
True("xOpt.profile", optResolution.ProfileId == H5056PhotovoltaicSourceSemantics.OptimizationShareReconciliationProfileId);

// GH/public authoring is physical, not constrained to the H 5056-2 validation-preset kWp default.
var authoredArbitrary = new H5056HeatingDhwDefinition(new ZoneId("Z3"), H5056HeatingDhwPreset.EfhPvDirectElectric, "test")
{ PhotovoltaicPeakPowerPartition = new H5056PhotovoltaicPeakPowerPartition(0, 8.0, 0) };
var arbitraryResolution = H5056PhotovoltaicSourceSemantics.ResolvePartition(authoredArbitrary, defaults);
Near("authoredArbitrary.totalKwp", arbitraryResolution.Partition.TotalPeakPowerKilowatts, 8.0);
True("authoredArbitrary.sourceClosed", arbitraryResolution.SourceClosed);

// H 5056-2 validation preset partition is explicit reconciliation, not target-derived production truth.
var part2 = H5056PhotovoltaicSourceSemantics.ResolvePartition(
    new H5056HeatingDhwDefinition(new ZoneId("Z2"), H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate, "test"),
    H5056NormativeDefaults.Resolve(H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate)));
Near("part2.SolGkWp", part2.Partition.SolargebotPeakPowerKilowatts, 1.44);
Near("part2.KompkWp", part2.Partition.CompensationPeakPowerKilowatts, 5.0);
Near("part2.totalKwp", part2.Partition.TotalPeakPowerKilowatts, 6.44);
True("part2.partitionSourceOpen", !part2.SourceClosed);

// Old aggregate PV flow and unresolved xmax must fail closed.
try
{
    var legacy = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
    {
        new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, V(1000), "demand"),
        new(H5050EnergyUse.PhotovoltaicGeneration, H5050EnergyCarrier.Electricity, V(500), "legacy", true),
    }) { PhotovoltaicMaximumCoverageFraction = 0.60 };
    _ = new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate, legacy, V(1000), MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, 100, true, "legacy"));
    throw new InvalidOperationException("legacy aggregate PV did not fail closed");
}
catch (InvalidOperationException ex) when (ex.Message.Contains("EAW-H5050-PV-033")) { Console.WriteLine("PASS legacy aggregate blocked"); }

try
{
    var unresolved = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[]
    {
        new(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, V(1000), "demand"),
        new(H5050EnergyUse.PhotovoltaicCompensationGeneration, H5050EnergyCarrier.Electricity, V(500), "pv", true),
    });
    _ = new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate, unresolved, V(1000), MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero, 100, true, "unresolved"));
    throw new InvalidOperationException("unresolved xmax did not fail closed");
}
catch (InvalidOperationException ex) when (ex.Message.Contains("EAW-H5050-PV-032")) { Console.WriteLine("PASS unresolved xmax blocked"); }

Console.WriteLine("PHASE 5.7 PV ALLOCATION DISCRIMINATORS PASS");
