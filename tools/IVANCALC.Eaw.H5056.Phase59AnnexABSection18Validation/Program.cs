using IVANCALC.Eaw.Normative.At2025.H5056_1;

var checks = 0;
void Check(bool condition, string name)
{
    checks++;
    if (!condition) throw new InvalidOperationException($"FAIL {checks}: {name}");
    Console.WriteLine($"PASS {checks}: {name}");
}
void Near(double actual, double expected, double tol, string name) => Check(Math.Abs(actual - expected) <= tol, $"{name} actual={actual:R} expected={expected:R}");

Check(H5056Section18BoilerDefaultCatalog.Rows.Count == 42, "§18 Tables 65-67 complete 42-row census");

var gas = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Gaseous, H5056Section18BoilerFamily.Condensing, 2025, 220));
Check(gas.Row.SourceRowId == "T65-GAS-COND-2015+", "Table 65 gas condensing 2015+ row");
Near(gas.EfficiencyAtFullLoad, 1.023424226808222, 1e-13, "Eq.325 gas eta100");
Near(gas.EfficiencyAtThirtyPercent!.Value, 1.090424226808222, 1e-13, "Eq.326 gas eta30");
Near(gas.StandbyLossFraction, 0.0002878865958889687, 1e-15, "Eq.327 gas qbb");

var comb = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Gaseous, H5056Section18BoilerFamily.CombinationInstantaneous, 2025, 24, false));
Check(comb.Row.SourceRowId == "T65-GAS-COMB-1994+-NO-SMALL", "Table 65 combination no-small-storage row");
Near(comb.EfficiencyAtFullLoad, 0.903802112417116, 1e-13, "Eq.325 combination eta100");
Near(comb.StandbyLossFraction, 0.018, 1e-14, "Eq.327 combination qbb");

var oil = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Liquid, H5056Section18BoilerFamily.Condensing, 2025, 220));
Check(oil.Row.SourceRowId == "T66-LIQ-COND-2015+", "Table 66 oil condensing 2015+ row");
Near(oil.EfficiencyAtFullLoad, 0.9774242268082222, 1e-13, "Eq.325 oil eta100");
Near(oil.EfficiencyAtThirtyPercent!.Value, 1.035424226808222, 1e-13, "Eq.326 oil eta30");
Near(H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.HeatingOil), 1.06, 1e-14, "Table 18 oil Ho/Hu");

var pellet = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Solid, H5056Section18BoilerFamily.PelletAutomatic, 2000, 12));
Near(pellet.EfficiencyAtFullLoad, 0.8236423373181908, 1e-13, "Eq.325 pellet eta100");
Near(pellet.EfficiencyAtThirtyPercent!.Value, 0.8042757872865717, 1e-13, "Eq.326 pellet eta30");
Near(pellet.StandbyLossFraction, 0.023366550031619006, 1e-14, "Eq.327 pellet qbb");

var hand = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Solid, H5056Section18BoilerFamily.SolidHandFed, 2000, 20));
Check(hand.EfficiencyAtThirtyPercent is null && !hand.SourceInputsClosed, "Table 67 historical hand-fed missing C/D remains fail-closed");

var lowPower = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Gaseous, H5056Section18BoilerFamily.Standard, 2000, 2));
Near(lowPower.EffectiveTablePowerKilowatts, 10, 0, "§18 minimum table power clamp");
var highPower = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Gaseous, H5056Section18BoilerFamily.Standard, 2000, 900));
Near(highPower.EffectiveTablePowerKilowatts, 400, 0, "§18 maximum table power clamp");

var missingSmallStorageBlocked = false;
try { _ = H5056Section18BoilerDefaultCatalog.Resolve(new(H5056Section18FuelClass.Gaseous, H5056Section18BoilerFamily.CombinationInstantaneous, 2025, 24)); }
catch (InvalidOperationException ex) { missingSmallStorageBlocked = ex.Message.Contains("EAW-H5056-S18-004", StringComparison.Ordinal); }
Check(missingSmallStorageBlocked, "Table 65 combination >=1994 requires explicit small-storage selector");

var thetaFh = H5056AnnexASurfaceHeatingCoupling.EqA2EquivalentSurfaceTemperature(20, 0, 40, 30, -12);
Near(thetaFh, 29.375, 1e-12, "Annex A Eq.A.2 equivalent surface temperature");
var fFh = H5056AnnexASurfaceHeatingCoupling.EqA1CorrectionFactor(20, 0, 40, 30, -12);
Near(fFh, 1.46875, 1e-12, "Annex A Eq.A.1 correction factor");
Near(H5056AnnexASurfaceHeatingCoupling.ReducedCorrectionFactor(20, 40, 30, -12), 1.46875, 1e-12, "Annex A reduced A.1/A.2 identity");
Near(100 * (fFh - 1) * 20 * 744 / 1000.0, 697.5, 1e-12, "Annex A monthly additional transmission discriminator");

var annexB = H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100, 10, 13);
Near(annexB.HeatProvisionKilowattHours, 105, 1e-12, "Annex B 1.05 heat provision");
Near(annexB.IncrementalGenerationLossKilowattHours, 3, 1e-12, "Annex B two-pass incremental generation loss");
Near(annexB.AdjustedAbsorptionHeatKilowattHours, 108, 1e-12, "Annex B cooling-attributed adjusted heat");
var negativeDeltaBlocked = false;
try { _ = H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100, 13, 12); }
catch (InvalidOperationException ex) { negativeDeltaBlocked = ex.Message.Contains("EAW-H5056-ANNEXB-002", StringComparison.Ordinal); }
Check(negativeDeltaBlocked, "Annex B negative generation-loss delta fail-closed");

var annexE = H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-E");
Check(annexE.State == H5056CoverageState.RegisteredFailClosed, "Annex E normative/informative conflict remains registered fail-closed");
var s18 = H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-S18");
Check(s18.State == H5056CoverageState.ImplementedParametric, "§18 coverage upgraded only to implemented-parametric");
var a = H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-A");
var b = H5056NormativeCoverage.Items.Single(x => x.Id == "H5056-B");
Check(a.State == H5056CoverageState.ImplementedParametric && b.State == H5056CoverageState.ImplementedParametric, "Annex A/B registered as implemented-parametric, not full numerical acceptance");

Console.WriteLine($"PHASE5.9 PASS {checks}/{checks}");
