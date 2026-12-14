using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Modules;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso6946;

var checks = 0;
void Require(bool condition, string message)
{
    checks++;
    if (!condition) throw new InvalidOperationException($"Check {checks} failed: {message}");
}
void Near(double actual, double expected, double tolerance, string message)
{
    checks++;
    if (!double.IsFinite(actual) || Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"Check {checks} failed: {message}; expected {expected:R}, actual {actual:R}, tolerance {tolerance:R}");
}
void Throws<T>(Action action, string message) where T : Exception
{
    checks++;
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Check {checks} failed: {message}; expected {typeof(T).Name}.");
}

// Identity / EPB topology.
Require(Iso6946Standard.Descriptor.Modules.Single() == new EpbModuleReference(EpbModule.M2Building, 5), "ISO 6946 must own EPB M2-5.");
Require(Iso6946Standard.Descriptor.Status.ToString() == "Integrated", "Standard descriptor must be integrated, not a catalogue placeholder.");

// Main Eq. (1)-(4), secondary validation case ISO6946-MIN-HOM-001.
Near(Iso6946Equations.Eq3LayerResistance(0.1, 0.04), 2.5, 1e-14, "Eq.3 insulation resistance");
Near(Iso6946Equations.Eq3LayerResistance(0.02, 0.1), 0.2, 1e-14, "Eq.3 board resistance");
var rHom = Iso6946Equations.Eq4TotalResistance(0.13, new[] { 2.5, 0.2 }, 0.04);
Near(rHom, 2.87, 1e-14, "Eq.4 homogeneous total resistance");
var uHom = Iso6946Equations.Eq1UValue(rHom);
Near(uHom, 0.3484320557491289, 1e-14, "Eq.1 homogeneous U");
Near(Iso6946Equations.Eq2ComponentResistance(uHom, 0.13, 0.04), 2.7, 1e-13, "Eq.2 component resistance");
Near(Iso6946Reporting.RoundUToTwoSignificantFigures(uHom), 0.35, 1e-14, "U reporting to two significant figures");
Near(Iso6946Reporting.RoundComponentResistanceToTwoDecimals(2.7049), 2.70, 1e-14, "Rc reporting to two decimals");

// Table 7 and direction-independent reporting rule support.
Near(Iso6946Tables.SurfaceResistancesTable7(EpbHeatFlowDirection.Upward).Internal, 0.10, 1e-14, "Table 7 upward Rsi");
Near(Iso6946Tables.SurfaceResistancesTable7(EpbHeatFlowDirection.Horizontal).Internal, 0.13, 1e-14, "Table 7 horizontal Rsi");
Near(Iso6946Tables.SurfaceResistancesTable7(EpbHeatFlowDirection.Downward).Internal, 0.17, 1e-14, "Table 7 downward Rsi");
Near(Iso6946Tables.SurfaceResistancesTable7(EpbHeatFlowDirection.Downward).External, 0.04, 1e-14, "Table 7 Rse");

// Table 8 still air layers, including interpolation.
Near(Iso6946Tables.StillAirLayerResistanceTable8(25, EpbHeatFlowDirection.Horizontal), 0.18, 1e-14, "Table 8 25 mm horizontal");
Near(Iso6946Tables.StillAirLayerResistanceTable8(20, EpbHeatFlowDirection.Downward), 0.18, 1e-14, "Table 8 linear interpolation 20 mm downward");
Throws<ArgumentOutOfRangeException>(() => Iso6946Tables.StillAirLayerResistanceTable8(301, EpbHeatFlowDirection.Horizontal), "Table 8 must reject >300 mm");

// Full generic construction from physical layers; horizontal result reproduces secondary case.
var source = new EpbSourceReference("TEST", null, EvidenceStatus: EpbSourceEvidenceStatus.ValidationFixture);
var construction = new EpbOpaqueConstruction(
    "C1", "homogeneous wall",
    new IEpbConstructionLayer[]
    {
        new EpbMaterialLayer("L1", "insulation", 0.1, new EpbMaterialThermalProperty(0.04, null, source), source),
        new EpbMaterialLayer("L2", "board", 0.02, new EpbMaterialThermalProperty(0.1, null, source), source),
    }, source);
var performance = Iso6946Calculator.CalculateOpaqueConstruction(construction, Iso6946ChoiceSet.InformativeAnnexB);
Near(performance.Horizontal.TotalResistanceSquareMetreKelvinPerWatt, 2.87, 1e-14, "high-level horizontal Rtot");
Near(performance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin, 0.3484320557491289, 1e-14, "high-level horizontal U");
Near(performance.Upward.TotalResistanceSquareMetreKelvinPerWatt, 2.84, 1e-14, "high-level upward Rtot");
Near(performance.Downward.TotalResistanceSquareMetreKelvinPerWatt, 2.91, 1e-14, "high-level downward Rtot");
Require(performance.SourceKind == EpbThermalTransmittanceSourceKind.CalculatedByStandard, "calculated construction source kind");

// Air layer case ISO6946-MIN-AIR-001.
var airConstruction = new EpbOpaqueConstruction(
    "C2", "wall with air layer",
    new IEpbConstructionLayer[]
    {
        new EpbMaterialLayer("L1", "insulation", 0.1, new EpbMaterialThermalProperty(0.04, null, source), source),
        new EpbAirLayer("L2", "still air", 0.025, EpbAirLayerVentilationKind.Unventilated, null, 0.9, 0.9, null, source)
        { SimplifiedTableApplicabilityConfirmed = true, SimplifiedTableApplicabilityBasis = "test geometry satisfies 6.9.1" },
        new EpbMaterialLayer("L3", "board", 0.02, new EpbMaterialThermalProperty(0.1, null, source), source),
    }, source);
var airPerformance = Iso6946Calculator.CalculateOpaqueConstruction(airConstruction, Iso6946ChoiceSet.InformativeAnnexB);
Near(airPerformance.Horizontal.TotalResistanceSquareMetreKelvinPerWatt, 3.05, 1e-14, "air-layer Rtot");
Near(airPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin, 0.3278688524590164, 1e-14, "air-layer U");

// Inhomogeneous Eq. (5)-(10), secondary ISO6946-MIN-INHOM-001.
var inhom = Iso6946Calculator.CalculateInhomogeneousComponent(
    new[] { 0.5, 0.5 },
    new IReadOnlyList<double>[] { new[] { 2.0, 0.5 }, new[] { 1.0, 0.5 } },
    0.13, 0.04, Iso6946ChoiceSet.InformativeAnnexB);
Near(inhom.UpperLimitResistance, 2.0547926267281102, 1e-14, "Eq.6 upper limit");
Near(inhom.LowerLimitResistance, 2.0033333333333334, 1e-14, "Eq.7 lower limit");
Near(inhom.TotalResistance, 2.029062980030722, 1e-14, "Eq.5 mean");
Near(inhom.ThermalTransmittance, 0.49283832480392453, 1e-14, "inhom U");
Near(inhom.MaximumRelativeErrorPercent, 1.2680555976137737, 1e-12, "Eq.10 max error");
Throws<Iso6946DetailedMethodRequiredException>(() => Iso6946Calculator.CalculateInhomogeneousComponent(
    new[] { 0.5, 0.5 },
    new IReadOnlyList<double>[] { new[] { 100.0 }, new[] { 0.01 } },
    0.13, 0.04, Iso6946ChoiceSet.InformativeAnnexB), "Rupper/Rlower >1.5 must fail closed to ISO 10211");

// Corrected Eq. (11): Ave is mm² and boundaries are strict.
Near(Iso6946Equations.Eq11SlightlyVentilated(1000, 3.0, 1.0), 2.0, 1e-14, "Eq.11 midpoint interpolation");
Throws<ArgumentOutOfRangeException>(() => Iso6946Equations.Eq11SlightlyVentilated(500, 3, 1), "Eq.11 excludes Ave=500");
Throws<ArgumentOutOfRangeException>(() => Iso6946Equations.Eq11SlightlyVentilated(1500, 3, 1), "Eq.11 excludes Ave=1500");

// Eq. (12) / Table 9.
Near(Iso6946Equations.Eq12UnheatedSpaceResistance(20, new[] { 12.0, 8.0 }, new[] { 2.0, 2.0 }, 3.0, 50.0), 0.22346368715083798, 1e-14, "Eq.12 unheated-space validation");
Near(Iso6946Tables.RoofSpaceResistanceTable9(2), 0.20, 1e-14, "Table 9 type 2 roof space");

// Annex C validation case.
var hR0C = Iso6946Equations.C3BlackBodyRadiativeCoefficient(293.15);
Near(hR0C, 5.713638322842448, 1e-12, "C.3 blackbody h_r0");
var hRC = Iso6946Equations.C2RadiativeCoefficient(0.9, hR0C);
Near(hRC, 5.142274490558203, 1e-12, "C.2 radiative coefficient");
Near(Iso6946Equations.C1SurfaceResistance(Iso6946Equations.C4InteriorConvectiveCoefficient(EpbHeatFlowDirection.Horizontal), hRC), 0.1308510969130289, 1e-14, "C.1 detailed internal Rs");
Near(Iso6946Equations.C6ExteriorConvectiveCoefficientFromWind(4), 20, 1e-14, "C.6 wind coefficient");

// Annex D large and small air-space validation cases.
var large = Iso6946Calculator.CalculateDetailedLargeAirspace(0.02, 4, EpbHeatFlowDirection.Horizontal, 0.9, 0.9, 283.15);
Near(large.ConvectiveCoefficient, 1.25, 1e-14, "D.1 table convective coefficient");
Near(large.BlackBodyRadiativeCoefficient, 5.148642628152448, 1e-12, "D.3 blackbody coefficient");
Near(large.RadiationExchangeFactor!.Value, 0.8181818181818181, 1e-14, "D.4 radiation exchange factor");
Near(large.Resistance, 0.18306549736391714, 1e-14, "D.1 large air-space resistance");
var small = Iso6946Calculator.CalculateDetailedSmallAirVoid(0.02, 0.1, 4, EpbHeatFlowDirection.Horizontal, 0.9, 0.9, 283.15);
Near(small.Resistance, 0.19429468935491456, 1e-14, "D.5/D.6 small void resistance");
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateDetailedLargeAirspace(0.301, 4, EpbHeatFlowDirection.Horizontal, .9, .9, 283.15), ">0.3 m air space requires ISO 13789 route");

// Annex E validation case.
var r2 = Iso6946Equations.E6MaximumTaperedLayerResistance(0.06, 0.04);
var r1 = Iso6946Equations.E5MeanTaperedLayerResistance(0.02, 0.04);
Near(r2, 1.5, 1e-14, "E.6 R2");
Near(r1, 0.5, 1e-14, "E.5 R1");
var e1 = Iso6946Equations.E1TaperedRectangularU(2, r2);
var e2 = Iso6946Equations.E2TriangleThickestAtApexU(2, r2);
var e3 = Iso6946Equations.E3TriangleThinnestAtApexU(2, r2);
var e4 = Iso6946Equations.E4TriangleThreeThicknessesU(2, r1, r2);
Near(e1, 0.37307719195694844, 1e-14, "E.1 rectangular");
Near(e2, 0.40769356246575905, 1e-14, "E.2 triangle thickest");
Near(e3, 0.3384608214481375, 1e-14, "E.3 triangle thinnest");
Near(e4, 0.38010483055654126, 1e-14, "E.4 triangle 3 thicknesses");
var e7 = Iso6946Equations.E7AreaWeightedU(new[] { e1, e2, e3, e4 }, new[] { 20.0, 10.0, 10.0, 8.0 });
Near(e7, 0.3742484650568805, 1e-14, "E.7 area-weighted U");
Near(Iso6946Equations.E8TotalResistanceFromU(e7), 2.6720216470307077, 1e-13, "E.8 Rtot");

// Annex F validation case and corrected F.5 d0 denominator.
Near(Iso6946Tables.AirGapCorrectionLevelTableF1(1), 0.01, 1e-14, "Table F.1 level 1");
var dg = Iso6946Equations.F3AirGapCorrection(0.01, 2.5, 3.0);
var df = Iso6946Equations.F5MechanicalFastenerApproximate(0.8, 50, 1e-5, 4, 0.1, 2.5, 3.0);
var dr = Iso6946Equations.F6InvertedRoofRainwaterCorrection(3, 0.1, 0.04, 2.5, 3.0);
Near(dg, 0.006944444444444446, 1e-15, "F.3 air-gap correction");
Near(df, 0.011111111111111113, 1e-15, "corrected F.5 fastener correction using d0");
Near(dr, 0.008333333333333335, 1e-15, "F.6 inverted roof correction");
var dTotal = Iso6946Equations.F2TotalCorrection(dg, df, dr);
Near(dTotal, 0.026388888888888896, 1e-15, "F.2 correction sum");
Near(Iso6946Equations.F1CorrectedU(0.25, dTotal), 0.2763888888888889, 1e-15, "F.1 corrected U");
Near(Iso6946Tables.InformativeAverageRainfallTableB7(), 3.0, 1e-14, "Annex B Table B.7 informative rainfall");
Require(Iso6946Equations.CorrectionIsBelowThreePercent(1.0, 0.029999999), "correction strictly below 3% may be omitted");
Require(!Iso6946Equations.CorrectionIsBelowThreePercent(1.0, 0.03), "correction exactly 3% must not be omitted");
Require(!Iso6946Equations.CorrectionIsBelowThreePercent(1.0, 0.030000001), "correction above 3% must not be omitted");
Near(Iso6946Equations.F5MechanicalFastenerApproximate(0.8, 50, 1e-5, 4, 0.2, 2.5, 3.0), df / 2.0, 1e-15, "F.5 discriminator proves d0 is the denominator");

// Annex A/B choice surface is explicit rather than hidden in equation functions.
var choices = Iso6946ChoiceSet.InformativeAnnexB;
Require(choices.AllowSimplifiedInhomogeneousMethod, "B.3 simplified method choice");
Require(!choices.RequireMaximumErrorEstimate, "B.4 error estimate default = no");
Require(!choices.UseAnnexCForSpecificBoundaryConditions, "B.5 Annex C default = no");
Require(choices.AllowSlightlyVentilatedApproximation, "B.6 slight ventilation approximation = yes");
Require(choices.AllowSimplifiedUnheatedSpaceTreatment, "B.6 unheated-space simplification = yes");
Near(choices.AverageRainfallMillimetresPerDay!.Value, 3.0, 1e-14, "B.7 rainfall choice");

// Clause-1 scope routing and 6.9 simplified-air-layer applicability are fail-closed.
var unconfirmedAir = new EpbOpaqueConstruction("C3", "unconfirmed cavity", new IEpbConstructionLayer[]
{
    new EpbAirLayer("A", "air", .02, EpbAirLayerVentilationKind.Unventilated, null, .9, .9, null, source)
}, source);
Throws<InvalidOperationException>(() => Iso6946Calculator.CalculateOpaqueConstruction(unconfirmedAir, choices), "Table-8 air-layer applicability must be explicitly confirmed");
foreach (var excluded in new[]
{
    (EpbConstructionScopeKind.Door, "EN_ISO_10077"),
    (EpbConstructionScopeKind.WindowOrOtherGlazedUnit, "EN_ISO_10077"),
    (EpbConstructionScopeKind.CurtainWall, "EN_ISO_12631"),
    (EpbConstructionScopeKind.GroundContact, "EN_ISO_13370"),
    (EpbConstructionScopeKind.IntentionallyAirPermeable, "OUTSIDE_ISO_6946_SCOPE"),
})
{
    var scoped = construction with { ScopeKind = excluded.Item1 };
    try
    {
        _ = Iso6946Calculator.CalculateOpaqueConstruction(scoped, choices);
        throw new Exception($"Expected scope {excluded.Item1} to fail closed.");
    }
    catch (Iso6946DependencyRequiredException ex)
    {
        Require(ex.RequiredStandardId == excluded.Item2, $"scope {excluded.Item1} routes to {excluded.Item2}");
    }
}

// Scope/fail-closed discriminators.
var lowEmissivity = airConstruction with
{
    Layers = new IEpbConstructionLayer[]
    {
        new EpbAirLayer("LOWE", "low-e air layer", .02, EpbAirLayerVentilationKind.Unventilated, null, .1, .9, null, source)
        { SimplifiedTableApplicabilityConfirmed = true }
    }
};
Throws<InvalidOperationException>(() => Iso6946Calculator.CalculateOpaqueConstruction(lowEmissivity, choices), "low-e air layer requires Annex D detailed route");
var slightly = airConstruction with
{
    Layers = new IEpbConstructionLayer[]
    {
        new EpbAirLayer("SV", "slightly ventilated", .02, EpbAirLayerVentilationKind.SlightlyVentilated, 1000, .9, .9, null, source)
    }
};
Throws<InvalidOperationException>(() => Iso6946Calculator.CalculateOpaqueConstruction(slightly, choices), "slightly ventilated layer requires whole-component Eq.11 route, not fake serial R");
var tooThick = new EpbAirLayer("X", "too thick", .301, EpbAirLayerVentilationKind.Unventilated, null, .9, .9, null, source);
Throws<InvalidOperationException>(() => tooThick.Validate(), ">0.3m typed air layer must fail closed");

// Mechanical fastener fail-closed rules.
var correctionLayers = new[] { 2.5 };
var noMetalCorrection = Iso6946Calculator.CalculateCorrections(0.25, 3.0, correctionLayers,
    new Iso6946CorrectionInput(MechanicalFastener: new Iso6946MechanicalFastenerInput(0, .9, 1e-5, 4, .1, true)));
Near(noMetalCorrection.MechanicalFastenerCorrection, 0.0, 1e-15, "lambda_f < 1 W/mK -> no fastener correction");
Throws<Iso6946DetailedMethodRequiredException>(() => Iso6946Calculator.CalculateCorrections(0.25, 3.0, correctionLayers,
    new Iso6946CorrectionInput(MechanicalFastener: new Iso6946MechanicalFastenerInput(0, 50, 1e-5, 4, .1, true, BothEndsDirectlyContactMetalSheets: true))), "metal-sheet fastener topology requires ISO 10211");


// Machine-readable normative census: 39 numbered equations and 28 tables/context/choice surfaces.
Require(Iso6946NormativeCoverage.EquationCount == 39, $"ISO 6946 equation census expected 39, got {Iso6946NormativeCoverage.EquationCount}");
Require(Iso6946NormativeCoverage.Equations.All(x => x.Status == Iso6946CoverageStatus.ImplementedEquation), "ISO 6946 39/39 equations implemented");
Require(Iso6946NormativeCoverage.TableCount == 28, $"ISO 6946 table census expected 28, got {Iso6946NormativeCoverage.TableCount}");
Require(Iso6946NormativeCoverage.Tables.All(x => !string.IsNullOrWhiteSpace(x.ImplementationSurface)), "ISO 6946 28/28 table/context surfaces registered");

// High-level 6.9.3 / 6.9.4 / 6.10 policy-aware routes.
Near(Iso6946Calculator.CalculateSlightlyVentilatedTotalResistance(1000, 3.0, 1.0, choices), 2.0, 1e-14, "6.9.3 policy-aware Eq.11 route");
var noSlightVent = choices with { AllowSlightlyVentilatedApproximation = false, ChoiceSource = "test Annex-A choice" };
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateSlightlyVentilatedTotalResistance(1000, 3, 1, noSlightVent), "6.9.3 choice=no must fail closed");
Near(Iso6946Calculator.CalculateWellVentilatedTotalResistanceUsingTable7Alternative(new[] { 0.5, 1.0 }, EpbHeatFlowDirection.Horizontal), 1.76, 1e-14, "6.9.4 Table-7 Rsi exterior alternative");
Near(Iso6946Calculator.CalculateWellVentilatedTotalResistanceWithExplicitStillAirExteriorResistance(new[] { 0.5, 1.0 }, EpbHeatFlowDirection.Horizontal, 0.12), 1.75, 1e-14, "6.9.4 explicit still-air exterior Rs");
Near(Iso6946Calculator.CalculateNaturallyVentilatedRoofSpaceResistance(3, true, choices), 0.30, 1e-14, "6.10.2 naturally ventilated roof-space Table 9 route");
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateNaturallyVentilatedRoofSpaceResistance(3, false, choices), "6.10.2 forced ventilation requires ISO 13789");
Near(Iso6946Calculator.CalculateOtherUnheatedSpaceResistance(20, new[] { 12.0, 8.0 }, new[] { 2.0, 2.0 }, 3.0, 50.0, true, true, choices), 0.22346368715083798, 1e-14, "6.10.3 policy-aware Eq.12 route");
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateOtherUnheatedSpaceResistance(20, new[] { 12.0, 8.0 }, new[] { 2.0, 2.0 }, 3.0, 50.0, false, true, choices), "6.10.3 insulated exterior enclosure requires ISO 13789");
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateOtherUnheatedSpaceResistance(20, new[] { 12.0, 8.0 }, new[] { 2.0, 2.0 }, 3.0, 50.0, true, false, choices), "6.10.3 unequal separating U requires ISO 13789");
var noUnheated = choices with { AllowSimplifiedUnheatedSpaceTreatment = false, ChoiceSource = "test Annex-A choice" };
Throws<Iso6946DependencyRequiredException>(() => Iso6946Calculator.CalculateNaturallyVentilatedRoofSpaceResistance(2, true, noUnheated), "6.10 choice=no routes to ISO 13789");

// Annex-C choice is explicit: selecting it without specified boundary values must not silently fall back to Table 7.
var annexCChoices = choices with { UseAnnexCForSpecificBoundaryConditions = true, ChoiceSource = "test Annex-A Annex-C choice" };
Throws<InvalidOperationException>(() => Iso6946Calculator.CalculateOpaqueConstruction(construction, annexCChoices), "Annex-C choice requires explicit boundary conditions");
var annexCBoundaries = new Iso6946BoundaryConditionSet(
    new Iso6946SurfaceResistancePair(0.11, 0.05),
    new Iso6946SurfaceResistancePair(0.14, 0.05),
    new Iso6946SurfaceResistancePair(0.18, 0.05));
var annexCPerformance = Iso6946Calculator.CalculateOpaqueConstruction(construction, annexCChoices, boundaryConditions: annexCBoundaries);
Near(annexCPerformance.Horizontal.TotalResistanceSquareMetreKelvinPerWatt, 2.89, 1e-14, "Annex-C explicit boundary total R");
Near(annexCPerformance.Horizontal.InternalSurfaceResistanceSquareMetreKelvinPerWatt, 0.14, 1e-14, "Annex-C explicit Rsi retained");

// ISO/TR 52019-2 Annex M.1 worked ISO 6946 example (informative validation evidence).
var trM1 = Iso6946Calculator.CalculateInhomogeneousComponent(
    new[] { 0.8, 0.2 },
    new IReadOnlyList<double>[]
    {
        new[] { 0.060, 0.170, 0.088, 2.500, 0.136 },
        new[] { 0.060, 0.035, 0.088, 2.500, 0.136 },
    },
    0.130, 0.040, choices);
Near(trM1.UpperLimitResistance, 3.096, 5e-4, "TR 52019-2 Annex M.1 Rtot,upper 3.096");
Near(trM1.LowerLimitResistance, 3.050, 5e-4, "TR 52019-2 Annex M.1 Rtot,lower 3.050");
Near(trM1.TotalResistance, 3.073, 5e-4, "TR 52019-2 Annex M.1 Rtot 3.073");
Near(trM1.ThermalTransmittance, 0.3254, 5e-5, "TR 52019-2 Annex M.1 U 0.3254");

// 6.6 output Rc follows the final U after Annex-F correction, while base Rtot/uncorrected U remain traceable.
var forcedCorrection = new Iso6946CorrectionInput(
    AirGap: new Iso6946AirGapCorrectionInput(0, 1),
    ApplicationPolicy: Iso6946CorrectionApplicationPolicy.ApplyAllCalculatedCorrections);
var correctedPerformance = Iso6946Calculator.CalculateOpaqueConstruction(construction, choices, forcedCorrection);
Require(correctedPerformance.Horizontal.AppliedCorrectionWattsPerSquareMetreKelvin > 0, "high-level Annex-F correction applied");
Near(
    correctedPerformance.Horizontal.ComponentResistanceSquareMetreKelvinPerWatt,
    1.0 / correctedPerformance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin
        - correctedPerformance.Horizontal.InternalSurfaceResistanceSquareMetreKelvinPerWatt
        - correctedPerformance.Horizontal.ExternalSurfaceResistanceSquareMetreKelvinPerWatt,
    1e-14,
    "6.6 Rc uses final corrected U");

Console.WriteLine($"PASS: EN ISO 6946 M2-5 integration — {checks} compiled scalar/branch/contract checks.");
