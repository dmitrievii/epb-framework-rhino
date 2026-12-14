using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();
Run("MonthlyValues require exactly 12 values", () =>
{
    try { _ = new MonthlyValues<EnergyKWh>(new double[11]); throw new Exception("Expected exception was not raised."); }
    catch (ArgumentException) { }
});
Run("MonthlyValues annual sum is unrounded", () =>
{
    var v = new MonthlyValues<EnergyKWh>(Enumerable.Repeat(0.1, 12));
    AssertClose(v.AnnualSum, 1.2, 1e-12);
});
Run("AT2025 module-specific monthly time bases are explicit", () =>
{
    Assert(At2025MonthlyTimeBasis.Production == MonthlyTimeBasisPolicy.CalendarMonthHours, "Continuous thermal-transfer production must use calendar-month hours.");
    Assert(At2025MonthlyTimeBasis.InternalGainsProduction == MonthlyTimeBasisPolicy.UsageDaysTimesDailyUsageHours, "Non-residential internal gains must use usage days × daily usage hours.");
    Assert(MonthlyHeatLossCalculationOptions.Default.MonthlyTimeBasisPolicy == At2025MonthlyTimeBasis.Production, "Heat-loss default time basis drifted.");
    Assert(InternalHeatGainCalculationOptions.Default.MonthlyTimeBasisPolicy == At2025MonthlyTimeBasis.InternalGainsProduction, "Internal-gain default time basis drifted.");
    Assert(VentilationCalculationOptions.Default.MonthlyTimeBasisPolicy == At2025MonthlyTimeBasis.Production, "Ventilation default time basis drifted.");
    Assert(ExternalCoolingDemandCalculationOptions.Default.MonthlyTimeBasisPolicy == At2025MonthlyTimeBasis.Production, "External-cooling default time basis drifted.");
});
Run("AT2025 energy-level transfer keeps useful energy distinct", () =>
{
    var transfer = new MonthlyEnergyTransfer<UsefulEnergyLevel>(new ZoneId("Z1"), MonthlyValues<EnergyKWh>.Zero, "H 5057-1", "H 5056-1", "QH,RLT", "AT25-X-004", "contract-test").Validate();
    Assert(transfer.EnergyLevel == "USEFUL", "Energy-level marker mismatch.");
});
Run("H 5050 six-state identities are explicit", () =>
{
    var refState = H5050ScenarioIdentity.Describe(H5050ScenarioKind.ReferenceVentilationReferenceClimate);
    Assert(refState.Climate == At2025ClimateState.ReferenceClimate, "Reference-climate identity mismatch.");
    Assert(refState.Transmission == At2025TransmissionState.Real, "Reference-ventilation state must retain real transmission.");
    Assert(refState.Ventilation == At2025VentilationState.Reference, "Reference ventilation identity mismatch.");
    Assert(!refState.GainStateSourceResolved && refState.GainStateInterpretationId == "AT25-H50-001", "Reference gain-state source conflict must remain explicit.");
    var zulState = H5050ScenarioIdentity.Describe(H5050ScenarioKind.AllowableSiteClimate);
    Assert(zulState.Climate == At2025ClimateState.SiteClimate && zulState.Transmission == At2025TransmissionState.Allowable, "Allowable site state identity mismatch.");
    Assert(!zulState.GainStateSourceResolved && zulState.GainStateInterpretationId == "AT25-H50-002", "Allowable gain-state source conflict must remain explicit.");
});
Run("H 5050 Eq.9 reference ventilation uses corresponding residential profile and NWG BGF mapping", () =>
{
    AssertClose(H5050ReferenceVentilationConventions.ReferenceEffectiveAirVolumeCubicMetres(1000.0), 2080.0, 1e-12);
    Assert(H5050ReferenceVentilationConventions.ResolveNwgReferenceUsageProfile(1000.0).Value == "WG_3_9", "H 5050 §7.1 NWG boundary at exactly 1000 m² must remain in the <=1000 profile branch.");
    Assert(H5050ReferenceVentilationConventions.ResolveNwgReferenceUsageProfile(1000.001).Value == "WG_10_PLUS", "H 5050 §7.1 NWG >1000 profile branch mismatch.");
    var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
    var efh = ValidProject();
    Assert(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(efh).Value == "WG_1_2", "Residential Eq.9 must retain the corresponding WG_1_2 profile.");
    AssertClose(profileService.Resolve(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(efh)).HygienicAirChangePerHour, 0.28, 1e-12);
    var nwg = efh with
    {
        RegulatoryContext = efh.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        Building = efh.Building with { ConditionedGrossFloorAreaSquareMetres = 1000.0, NumberOfDwellingUnits = null },
        UseZones = efh.UseZones.Select(z => z with { UsageProfileId = new UsageProfileId("OFFICE"), ConditionedGrossFloorAreaSquareMetres = 1000.0 }).ToArray()
    };
    Assert(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(nwg).Value == "WG_3_9", "NWG Eq.9 must use the <=1000 residential reference family.");
    AssertClose(profileService.Resolve(H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(nwg)).HygienicAirChangePerHour, 0.38, 1e-12);
    AssertClose(H5050EquationKernel.ReferenceVentilationConductance(0.38, 1000.0), 0.34 * 0.38 * 1000.0 * 2.6 * 0.8, 1e-12);
});
Run("H 5050 §7.2.7 NWG reference-profile boundary is separate from Eq.9 boundary", () =>
{
    Assert(H5050ReferenceDemandConventions.ResolveNwgReferenceUsageProfile(999.999).Value == "WG_3_9", "NWG §7.2.7 BGF<1000 branch mismatch.");
    Assert(H5050ReferenceDemandConventions.ResolveNwgReferenceUsageProfile(1000.0).Value == "WG_10_PLUS", "NWG §7.2.7 BGF>=1000 branch mismatch.");
    AssertClose(H5050ReferenceDemandConventions.ResolveReferenceHeatingShadingFactor(999.999), 0.50, 1e-12);
    AssertClose(H5050ReferenceDemandConventions.ResolveReferenceHeatingShadingFactor(1000.0), 0.40, 1e-12);
    Assert(H5050ReferenceVentilationConventions.ResolveNwgReferenceUsageProfile(1000.0).Value == "WG_3_9", "Eq.9 NWG mapping must retain its distinct <=1000 boundary.");
});
Run("H 5050 NWG reference-demand view clears project profile overrides before residential analogue", () =>
{
    var profileService = new At2025UsageProfileService(new At2025ClimateDataRepository());
    var nonResidential = profileService.List().Where(x => x.Group == UsageProfileGroup.NonResidential).Select(x => profileService.Resolve(x.Id)).ToArray();
    Assert(nonResidential.Length > 0, "Expected non-residential AT2025 profiles for regression coverage.");

    foreach (var effective in nonResidential)
    {
        var p = ValidProject();
        var overrides = new UsageProfileOverrides(HygienicAirChangePerHour: 0.42);
        var zone = p.UseZones.Single() with
        {
            UsageProfileId = effective.Id,
            ProfileOverrides = overrides,
            ConditionedGrossFloorAreaSquareMetres = 1200.0,
            ConditionedGrossVolumeCubicMetres = 4560.0,
            IsCooled = effective.CoolingSetpointCelsius.HasValue
        };
        var nwg = p with
        {
            RegulatoryContext = p.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
            Building = p.Building with
            {
                ConditionedGrossFloorAreaSquareMetres = 1200.0,
                ConditionedGrossVolumeCubicMetres = 4560.0,
                NumberOfDwellingUnits = null
            },
            UseZones = new[] { zone }
        };

        var view = H5050ReferenceDemandConventions.CreateReferenceDemandView(nwg);
        var referenceZone = view.CalculationProject.UseZones.Single();
        Assert(referenceZone.UsageProfileId.Value == "WG_10_PLUS", $"{effective.Id.Value}: NWG reference profile must be WG_10_PLUS at 1200 m².");
        Assert(referenceZone.ProfileOverrides is null, $"{effective.Id.Value}: project overrides must not leak into the H 5050 residential-analogue reference state.");
        Assert(referenceZone.ResolveUsageProfile(profileService).Id.Value == "WG_10_PLUS", $"{effective.Id.Value}: reference zone must resolve the substituted WG_10_PLUS source profile.");
        Assert(nwg.UseZones.Single().UsageProfileId == effective.Id, $"{effective.Id.Value}: physical-project source profile was mutated.");
        Assert(nwg.UseZones.Single().ProfileOverrides == overrides, $"{effective.Id.Value}: physical-project profile overrides were mutated.");
    }
});

Run("H 5050 NWG height transforms are inverse and quantity-specific", () =>
{
    var bgf = 3033.8676;
    var volume = 11528.69688; // V/BGF = 3.8 m
    var computed = H5050ReferenceDemandConventions.ComputedReferenceHeatingDemandHeightFactor(bgf, volume);
    var allowable = H5050ReferenceDemandConventions.AllowableBenchmarkHeightFactor(bgf, volume);
    AssertClose(computed, 3.0 / 3.8, 1e-12);
    AssertClose(allowable, 3.8 / 3.0, 1e-12);
    AssertClose(computed * allowable, 1.0, 1e-12);
    AssertClose(H5050ReferenceDemandConventions.NormalizeComputedNwgReferenceHeatingDemand(135.51, bgf, volume), 135.51 * 3.0 / 3.8, 1e-10);
});
Run("H 5050 NWG reference-demand view does not mutate the physical project", () =>
{
    var p = ValidProject();
    var zone = p.UseZones.Single() with
    {
        UsageProfileId = new UsageProfileId("OFFICE"),
        ConditionedGrossFloorAreaSquareMetres = 1200.0,
        ConditionedGrossVolumeCubicMetres = 4560.0
    };
    var nwg = p with
    {
        RegulatoryContext = p.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
        Building = p.Building with
        {
            ConditionedGrossFloorAreaSquareMetres = 1200.0,
            ConditionedGrossVolumeCubicMetres = 4560.0,
            NumberOfDwellingUnits = null
        },
        UseZones = new[] { zone },
        ExternalBalanceTransfers = new ExternalBalanceTransfers(new[]
        {
            new ZoneExternalBalanceTransfer(zone.Id,
                new MonthlyValues<EnergyKWh>(Enumerable.Repeat(10.0, 12)),
                new MonthlyValues<EnergyKWh>(Enumerable.Repeat(20.0, 12)), "nwg-probe")
        })
    };
    var view = H5050ReferenceDemandConventions.CreateReferenceDemandView(nwg);
    Assert(nwg.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding, "Physical project mutated.");
    Assert(nwg.UseZones.Single().UsageProfileId.Value == "OFFICE", "Physical usage profile mutated.");
    Assert(view.IsNwgResidentialAnalogue, "Expected NWG residential analogue.");
    Assert(!view.CalculationProject.UseZones.Single().IsCooled, "NWG §7.2.7 Qh,Ref,RK calculation view must be heating-only after residential-profile substitution.");
    Assert(view.CalculationProject.RegulatoryContext.BuildingCategory == BuildingCategory.MultiFamilyHouse, "Reference calculation category must be residential analogue.");
    Assert(view.CalculationProject.UseZones.Single().UsageProfileId.Value == "WG_10_PLUS", "Large NWG must use WG10+ reference profile.");
    Assert(view.CalculationProject.Building.NumberOfDwellingUnits == 11, "Representative dwelling count must select B8110 >10 simplified-shading family.");
    AssertClose(view.CalculationProject.ExternalBalanceTransfers.ZoneTransfers.Single().RecoverableDomesticHotWaterLosses.AnnualSum, 0.0, 1e-12);
    AssertClose(view.CalculationProject.ExternalBalanceTransfers.ZoneTransfers.Single().LightingHeatGains.AnnualSum, 0.0, 1e-12);
});
Run("H 5050 Eq.10 solver is fail-visible and carries convergence evidence", () =>
{
    var exact = H5050EquationKernel.SolveMaximumTransmissionConductance(
        50.0, 20.0, 70.0, lt => lt + 20.0, maxIterations: 5);
    Assert(exact.Converged, exact.FailureReason ?? "Eq.10 should converge at the initial exact state.");
    AssertClose(exact.TransmissionConductanceWattsPerKelvin, 50.0, 1e-12);
    AssertClose(exact.AbsoluteDemandResidual, 0.0, 1e-12);

    var failed = H5050EquationKernel.SolveMaximumTransmissionConductance(
        50.0, 20.0, 70.0, _ => 0.0, maxIterations: 5);
    Assert(!failed.Converged, "Invalid demand evaluator must not be promoted as converged.");
    Assert(!string.IsNullOrWhiteSpace(failed.FailureReason), "Fail-visible Eq.10 result requires a reason.");
});
Run("H 5050 scenario indicators normalize by conditioned BGF", () =>
{
    var monthly = new MonthlyValues<EnergyKWh>(Enumerable.Repeat(100.0, 12));
    var ledger = new H5050EnergyCarrierLedger(new[]
    {
        new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating, H5050EnergyCarrier.Electricity, monthly, "bgf-probe")
    });
    var input = new H5050ScenarioInput(
        H5050ScenarioKind.RealReferenceClimate,
        ledger,
        monthly,
        MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero,
        MonthlyValues<EnergyKWh>.Zero,
        100.0,
        true,
        "BGF normalization probe");
    var result = new H5050ScenarioCalculator().Calculate(input);
    AssertClose(result.HeatingDemandKilowattHoursPerSquareMetreYear, 12.0, 1e-12);
    AssertClose(result.FinalEnergyKilowattHoursPerSquareMetreYear, 12.0, 1e-12);
    AssertClose(result.GrossFloorAreaSquareMetres, 100.0, 1e-12);
});
Run("H 5056 Eq.60 heating-limit ratio is explicit", () =>
{
    AssertClose(H5056HeatingPeriodEquations.Equation60GammaLimit(2.0), 1.5, 1e-12);
});
Run("H 5056 Eq.62-63 heating fraction separates dHeiz from fH", () =>
{
    var full = H5056HeatingPeriodEquations.Equations62And63(0.5, 0.5, 0.5, 2.0);
    AssertClose(full.HeatingFraction, 1.0, 1e-12);
    Assert(full.Branch == "FULL_MONTH_EQ60_CONDITION_C", "Expected full-month branch.");

    var off = H5056HeatingPeriodEquations.Equations62And63(2.0, 2.0, 2.0, 2.0);
    AssertClose(off.HeatingFraction, 0.0, 1e-12);
    Assert(off.Branch == "OUTSIDE_HEATING_PERIOD_EQ60_CONDITION_D", "Expected outside-heating-period branch.");

    var partial = H5056HeatingPeriodEquations.Equations62And63(1.0, 1.4, 1.8, 2.0);
    AssertClose(partial.HeatingFraction, 0.75, 1e-12);
    Assert(partial.Branch == "EQ63", "Expected Eq.63 interpolation branch.");
});
Run("Normative manifest loads", () =>
{
    var manifest = At2025NormativeProfile.LoadManifest();
    Assert(manifest.Documents.Count >= 4, "Expected registered documents.");
});
Run("Equation catalog contains all 116 equations", () =>
{
    Assert(At2025EquationCatalog.All.Count == 116, $"Expected 116 equations, found {At2025EquationCatalog.All.Count}.");
    Assert(At2025EquationCatalog.Get("B8110_6_1_EQ_108").ResultSymbol == "KB_star_V", "Equation identity mismatch.");
});
Run("B 8110-5 equation oracles", () =>
{
    AssertClose(B8110EquationOracles.MonthlyMeanOutdoorTemperature(5.0, -0.65, 700.0), 0.45, 1e-12);
    AssertClose(B8110EquationOracles.HorizontalGlobalIrradiation(0.0001, -0.02, 100.0, 500.0), 115.0, 1e-12);
    AssertClose(B8110EquationOracles.TransposedIrradiation(100.0, 1.25), 125.0, 1e-12);
    AssertClose(B8110EquationOracles.NormalOutdoorTemperature(-10.0, 1800.0, 800.0), -12.9, 1e-12);
    AssertClose(B8110EquationOracles.NormalSummerOutdoorTemperature(20.0, 1800.0, 800.0), 18.5, 1e-12);
});
Run("B 8110-6-1 scalar equation oracles", () =>
{
    AssertClose(B8110EquationOracles.CharacteristicLength(1000.0, 500.0), 2.0, 1e-12);
    AssertClose(B8110EquationOracles.TotalTransmissionCoefficient(10,20,30,4,1), 65, 1e-12);
    AssertClose(B8110EquationOracles.UnconditionedSpaceConductance(100,50,10), 37.5, 1e-12);
    AssertClose(B8110EquationOracles.InfiltrationRate(2.0), 0.11, 1e-12);
    AssertClose(B8110EquationOracles.InfiltrationRate(1.0), 0.07, 1e-12);
    AssertClose(B8110EquationOracles.InfiltrationRate(0.5), 0.04, 1e-12);
    AssertClose(B8110EquationOracles.CombinedHeatRecoveryEfficiency(0.8,0.15), 0.83, 1e-12);
    AssertClose(B8110EquationOracles.MoistureCorrectedHeatRecovery(0.95,0.65), 1.0, 1e-12);
    AssertClose(B8110EquationOracles.CoolingCorrectionFactor(110), 1.2, 1e-12);
    AssertClose(B8110EquationOracles.HeatingUtilizationFactor(0.5,2.0,1.0), 6.0/7.0, 1e-12);
    AssertClose(B8110EquationOracles.CoolingUtilizationFactor(0.5,2.0), 3.0/7.0, 1e-12);
    AssertClose(B8110EquationOracles.SpecificPerArea(12000,100), 120, 1e-12);
    AssertClose(B8110EquationOracles.SpecificNonResidentialHeating(12000,600), 60, 1e-12);
});
Run("Project round-trip, scalar identifiers and deterministic hash", () =>
{
    var p = ValidProject();
    var prepared = EawProjectPreparationService.Prepare(p, EawProjectValidationOptions.Strict);
    Assert(prepared.Validation.IsValid, string.Join("; ", prepared.Validation.Diagnostics.Select(x => x.Message)));
    var json = EawJson.SerializeProject(prepared.Project);
    Assert(json.Contains("\"projectId\": \"example-efh\"", StringComparison.Ordinal), "ProjectId must serialize as a scalar string.");
    var p2 = EawJson.DeserializeProject(json);
    Assert(p2.ProjectId == p.ProjectId, "Project ID changed on round-trip.");
    Assert(EawJson.ComputeCanonicalProjectSha256(p) == EawJson.ComputeCanonicalProjectSha256(p2), "Canonical hash changed on round-trip.");
});
Run("Legacy object-shaped identifiers remain readable", () =>
{
    var json = EawJson.SerializeProject(ValidProject()).Replace(
        "\"projectId\": \"example-efh\"",
        "\"projectId\": { \"value\": \"example-efh\" }");
    Assert(EawJson.DeserializeProject(json).ProjectId.Value == "example-efh", "Object-shaped identifier was not read.");
});
Run("Standard scenario identities are stable", () => Assert(StandardBuildingDemandScenarios.RealReferenceClimate.Id == "REAL_RK", "Scenario ID changed."));

foreach (var f in failures) Console.Error.WriteLine("FAIL: " + f);
Console.WriteLine(failures.Count == 0 ? "Contract tests PASS." : $"Contract tests FAIL ({failures.Count}).");
return failures.Count == 0 ? 0 : 1;

void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS: " + name); }
    catch (Exception ex) { failures.Add(name + " - " + ex.Message); }
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
void AssertClose(double actual, double expected, double tolerance)
{
    if (Math.Abs(actual-expected)>tolerance) throw new Exception($"Expected {expected:R}, got {actual:R}.");
}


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
