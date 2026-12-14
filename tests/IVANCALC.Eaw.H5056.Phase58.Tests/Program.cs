using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

var failures = new List<string>();
var passes = 0;
void Check(bool ok, string name, string? detail = null)
{
    if (ok) { passes++; Console.WriteLine($"PASS | {name}{(detail is null ? "" : " | " + detail)}"); }
    else { failures.Add(name + (detail is null ? "" : " | " + detail)); Console.WriteLine($"FAIL | {name}{(detail is null ? "" : " | " + detail)}"); }
}
void Near(double actual, double expected, double tol, string name) => Check(Math.Abs(actual-expected)<=tol, name, $"actual={actual:R}; expected={expected:R}");

var e = H5056ChpSourceSemantics.Table68FuelCellFullLoad(1.20);
Near(e.OverallEfficiency, 0.8011877186907215, 1e-12, "Table68 eta_g,100");
Near(e.ElectricalEfficiency, 0.29163232960342264, 1e-12, "Table68 eta_e,100");
Near(e.ThermalEfficiency, 0.5095553890872989, 1e-12, "Table68 eta_t,100");
Near(e.OverallEfficiency-e.ElectricalEfficiency-e.ThermalEfficiency, 0.0, 1e-12, "Table68 eta identity");

// Use the fuel-basis ratio implied by the independently audited 100 kWh identity solely as a
// scalar equation discriminator; no Table-59 target is used by production.
var q = 100.0;
var expectedElectricity = 57.232704402516;
var expectedLoss = 39.016814573465;
var impliedRatio = e.OverallEfficiency * ((q + expectedElectricity + expectedLoss) / q - expectedElectricity / q);
var chp = H5056ChpSourceSemantics.CalculateNonModulatingCombinedMonth(q, 1.20, 31.0, e, impliedRatio, 0.0);
Near(chp.ElectricalGenerationKilowattHours, expectedElectricity, 1e-9, "Eq306 electricity co-product");
Near(chp.GenerationLossKilowattHours, expectedLoss, 1e-9, "Eq285 loss excludes generated electricity");
Near(chp.FinalFuelEnergyKilowattHours, 196.249518975981, 1e-9, "CHP final fuel identity");
Near(chp.CarrierConservationResidualKilowattHours, 0.0, 1e-12, "fuel=heat+electricity+loss");

var blocked = false;
try { H5056ChpSourceSemantics.CalculateModulatingCombinedMonthBlocked(); }
catch (InvalidOperationException ex) { blocked = ex.Message.Contains(H5056ChpSourceSemantics.Table58BlockerCode, StringComparison.Ordinal); }
Check(blocked, "modulating fuel-cell missing 50% efficiencies blocks");
var meta = H5056HeatingDhwCatalog.Metadata(H5056HeatingDhwPreset.EfhHydrogenFuelCell);
Check(!meta.Readiness.ExecutionAllowed, "Table58 preset execution is fail-closed");
Check(meta.Readiness.OpenFindings.Contains("AUD-H5056-044"), "Table58 readiness exposes AUD-H5056-044");
Check(!meta.Readiness.OpenFindings.Contains("AUD-H5056-042") && !meta.Readiness.OpenFindings.Contains("AUD-H5056-043"), "repaired heuristic/loss findings removed from open list");

var chpOnly = H5050OnSiteElectricitySemantics.AllocateMonth(100,150,0);
Near(chpOnly.GrossProducedKilowattHours,150,1e-12,"Eq316 CHP-only gross");
Near(chpOnly.DirectUseKilowattHours,100,1e-12,"Eq311 CHP-only direct use");
Near(chpOnly.ExportKilowattHours,50,1e-12,"Eq313 CHP-only export");
Near(chpOnly.ChpExportKilowattHours ?? -1,50,1e-12,"CHP-only export attribution");
Check(chpOnly.ComponentExportAttributionSourceClosed,"CHP-only component attribution source closed");

var mixed = H5050OnSiteElectricitySemantics.AllocateMonth(100,80,70);
Near(mixed.GrossProducedKilowattHours,150,1e-12,"Eq316 mixed gross");
Near(mixed.DirectUseKilowattHours,100,1e-12,"Eq311 mixed direct use");
Near(mixed.ExportKilowattHours,50,1e-12,"Eq313 mixed total export");
Check(!mixed.ComponentExportAttributionSourceClosed && mixed.ChpExportKilowattHours is null && mixed.PhotovoltaicExportKilowattHours is null,
    "mixed CHP/PV component export remains source-open");

MonthlyValues<EnergyKWh> V(double x) => new(Enumerable.Repeat(x,12));
var ledger = new H5050EnergyCarrierLedger(new H5050MonthlyEnergyFlow[] {
    new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,V(100),"load"),
    new(H5050EnergyUse.OnSiteGeneration,H5050EnergyCarrier.Electricity,V(150),"chp",true)
});
var scenario = new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(
    H5050ScenarioKind.RealReferenceClimate, ledger, MonthlyValues<EnergyKWh>.Zero, MonthlyValues<EnergyKWh>.Zero,
    MonthlyValues<EnergyKWh>.Zero, V(100), 100, true, "phase58 discriminator"));
Near(scenario.TechnicalOnSiteElectricityExport[0],50,1e-12,"H5050 materializes CHP technical export");
Near(scenario.ChpTechnicalExport?[0] ?? -1,50,1e-12,"H5050 materializes CHP-only component export");
Near(scenario.OnSiteElectricityAllocation?.DirectUse[0] ?? -1,100,1e-12,"H5050 materializes Eq311 direct use");

Near(H5056NormativeEquationKernel.Eq322SpecificAnnualHeatingTechnologyEnergyDemand(new[]{1200.0},100.0),12.0,1e-12,"Eq322");
Near(H5056NormativeEquationKernel.Eq323SpecificAnnualSpaceHeatingTechnologyEnergyDemand(1800,1200,100),6.0,1e-12,"Eq323");
Near(H5056NormativeEquationKernel.Eq324SpecificAnnualDhwTechnologyEnergyDemand(900,600,100),3.0,1e-12,"Eq324");

Console.WriteLine($"phase58Checks={passes+failures.Count} passed={passes} failed={failures.Count}");
if (failures.Count > 0) { foreach(var f in failures) Console.Error.WriteLine(f); return 1; }
return 0;
