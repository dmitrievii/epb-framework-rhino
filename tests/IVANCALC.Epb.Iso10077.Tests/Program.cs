using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Iso10077;

var checks = 0;
void Require(bool condition, string message) { checks++; if (!condition) throw new InvalidOperationException($"Check {checks} failed: {message}"); }
void Near(double actual, double expected, double tolerance, string message) { checks++; if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance) throw new InvalidOperationException($"Check {checks} failed: {message}; expected={expected:R}, actual={actual:R}"); }
void Throws<T>(Action action, string message) where T : Exception { checks++; try { action(); } catch (T) { return; } throw new InvalidOperationException($"Check {checks} failed: {message}; expected {typeof(T).Name}"); }

Require(Iso10077Standard.Descriptor.Modules.Single() == new EpbModuleReference(EpbModule.M2Building, 5), "ISO10077-1 owns M2-5");
Require(Iso10077NormativeCoverage.Part1EquationCount == 12, "12 Part-1 scalar/geometry equation surfaces registered");
Require(Iso10077NormativeCoverage.Part1Equations.All(x => x.Status == Iso10077CoverageStatus.ImplementedEquation), "Part-1 equation surface implemented");
Require(Iso10077NormativeCoverage.DataSurfaces.Single(x => x.Id == "PART2-2D").Status == Iso10077CoverageStatus.NotInPhaseScope, "2D solver is explicitly outside Phase 7.2");

// External demo spreadsheet / secondary evidence cases.
Near(Iso10077Equations.Eq2WindowU(new[] { 1.2726 }, new[] { 1.2 }, new[] { 0.5478000000000001 }, new[] { 1.8 }, new[] { 4.54 }, new[] { 0.04 }, new[] { 2.27 }, new[] { 0.03 }), 1.5177213799165017, 1e-12, "Eq2 demo replay");
Near(Iso10077Equations.Eq4DoubleWindowSystemU(1.5, 1.5, 0.13, 0.04, 0.17), 0.75, 1e-12, "Eq4 demo replay");
Near(Iso10077Equations.Eq5CombinedGlazingU(1.2, 1.2, 0.13, 0.04, 0.17), 0.6, 1e-12, "Eq5 demo replay");
Near(Iso10077Equations.Eq6ClosedShutterU(1.5, 0.22), 1.1278195488721805, 1e-12, "Eq6 TR Annex-B example");
Near(Iso10077Equations.Eq6ClosedShutterU(1.5177213799165017, 0.17), 1.2064436701116314, 1e-12, "Eq6 external demo replay");
Near(Iso10077Equations.Eq8DoorWithPanelsU(Array.Empty<double>(), Array.Empty<double>(), new[] { 0.7457999999999996 }, new[] { 1.8 }, new[] { 2.4066 }, new[] { 0.8 }, Array.Empty<double>(), Array.Empty<double>(), new[] { 6.34 }, new[] { 0.1 }), 1.2376982616419234, 1e-12, "Eq8 linked door case");

// Normative Annex F/G exact tables.
Near(Iso10077Tables.ResolveFrameDefault("pvc_hollow_profile_two_chambers").Uf, 2.2, 1e-12, "Annex F Table F1 PVC2");
Near(Iso10077Tables.ResolveFrameDefault("pvc_hollow_profile_three_chambers").Uf, 2.0, 1e-12, "Annex F Table F1 PVC3");
Near(Iso10077Tables.ResolveFrameDefault("pur_metal_core_thickness_ge_5mm").Uf, 2.8, 1e-12, "Annex F Table F1 PUR");
Near(Iso10077Tables.ResolvePsiG("usual_aluminium_or_steel", "wood_or_pvc", "low_e_double_or_triple"), 0.08, 1e-12, "Annex G.1 PsiG");
Near(Iso10077Tables.ResolvePsiG("thermally_improved", "wood_or_pvc", "low_e_double_or_triple"), 0.06, 1e-12, "Annex G.2 PsiG");
Near(Iso10077Tables.ResolvePsiG("usual_aluminium_or_steel", "metal_without_thermal_break", "uncoated_double_or_triple"), 0.02, 1e-12, "Annex G.1 metal no-break");
Near(Iso10077Tables.ResolvePsiGb("plastic", "double_glazing", 4, "low_e_double_or_triple"), 0.02, 1e-12, "Annex G.4 PsiGb");
var improved = Iso10077Equations.G1ImprovedSpacerCriterion(new[] { 0.001, 0.001 }, new[] { 1.0, 1.0 });
Require(improved.IsThermallyImproved && Math.Abs(improved.SumDlambdaWattsPerKelvin - 0.002) < 1e-12, "G1 spacer criterion");

// Annex H exact lookup only, no interpolation.
var h = Iso10077Tables.ResolveAnnexHReferenceWindow(30, "thermally_improved", 1.4, 2.0);
Near(h.Uw, 1.7, 1e-12, "Annex H.3 exact default");
Require(h.Table == "H.3", "Annex H.3 table provenance");
Throws<InvalidOperationException>(() => Iso10077Tables.ResolveAnnexHReferenceWindow(30, "thermally_improved", 1.45, 2.0), "Annex H no interpolation");

// Informative TR authoring catalogue stays explicit.
var tr = Iso10077Tables.ResolveInformativeGlazing("double_glazing", "<=0.10", 16, "argon");
Near(tr.Ug, 1.4, 1e-12, "TR Annex A glazing default");
var trTriple = Iso10077Tables.ResolveInformativeGlazing("triple_glazing", "<=0.05", 12, "argon");
Near(trTriple.Ug, 0.8, 1e-12, "TR Annex A triple default");
Near(Iso10077Tables.ResolveInformativeShutterDeltaR("roller_shutters_wood_plastic_without_foam", "average"), 0.16, 1e-12, "TR Annex B shutter default");

// End-to-end simplified window authoring route.
var defaultWindow = Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest());
Near(defaultWindow.GlazingThermalTransmittanceWattsPerSquareMetreKelvin!.Value, 1.4, 1e-12, "default Ug");
Near(defaultWindow.FrameThermalTransmittanceWattsPerSquareMetreKelvin!.Value, 2.0, 1e-12, "default Uf");
Near(defaultWindow.GlassFrameLinearThermalTransmittanceWattsPerMetreKelvin!.Value, 0.06, 1e-12, "default PsiG");
Near(defaultWindow.ThermalTransmittanceWattsPerSquareMetreKelvin, 1.7, 1e-12, "default Annex-H Uw");
Require(defaultWindow.SourceKind == EpbThermalTransmittanceSourceKind.CalculatedByStandard, "default source kind");

var shuttered = Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(ShutterType: "roller_shutters_wood_plastic_without_foam", ShutterPermeabilityClass: "average"));
Near(shuttered.AdditionalClosedShutterResistanceSquareMetreKelvinPerWatt!.Value, 0.16, 1e-12, "shutter delta R");
Near(shuttered.ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin!.Value, 1.0 / (1.0 / 1.7 + 0.16), 1e-12, "shutter Uws");

var customGeometry = Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(ProductWidthMetres: 1.2, ProductHeightMetres: 1.5, FrameWidthMetres: 0.08));
var geo = Iso10077Calculator.RectangularSingleLightGeometry(1.2, 1.5, 0.08);
Near(customGeometry.ThermalTransmittanceWattsPerSquareMetreKelvin, Iso10077Equations.Eq2WindowU(new[] { geo.GlazingArea }, new[] { 1.4 }, new[] { geo.FrameArea }, new[] { 2.0 }, new[] { geo.GlassEdgeLength }, new[] { 0.06 }), 1e-12, "explicit scalar geometry Eq2 route");

var overridden = Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(WholeWindowUOverride: 0.92));
Near(overridden.ThermalTransmittanceWattsPerSquareMetreKelvin, 0.92, 1e-12, "whole Uw override priority");
Require(overridden.SourceKind == EpbThermalTransmittanceSourceKind.ProjectOverride, "override source kind");

Throws<InvalidOperationException>(() => Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(FramePreset: "custom")), "custom frame requires Uf");
Throws<InvalidOperationException>(() => Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(FrameFamily: "metal_with_thermal_break")), "built-in PVC/PUR frame preset cannot be paired with metal Annex-G family");
Throws<InvalidOperationException>(() => Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(FramePreset: "pur_metal_core_thickness_ge_5mm")), "PUR 2.8 has no exact Annex-H cell without geometry");
Throws<InvalidOperationException>(() => Iso10077Calculator.CalculateSimplifiedWindow(new Iso10077SimplifiedWindowRequest(GlazingBarMaterial: "metal", GlazingBarLengthMetres: 1.0)), "bars require scalar geometry or Uw override");

Near(Iso10077Reporting.RoundToTwoSignificantFigures(1.5177213799165017), 1.5, 1e-12, "reporting two significant figures");
Console.WriteLine($"PASS: EN ISO 10077-1 Phase 7.2 scalar/default kernel — {checks} checks.");
