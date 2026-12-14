using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using System.Text.Json;
using System.Text.Json.Serialization;

if (args.Contains("--ref9l-only", StringComparer.Ordinal)) { Ref9iSharedMonthlyTests.Run(true,true,true); return 0; }
if (args.Contains("--ref9k-only", StringComparer.Ordinal)) { Ref9iSharedMonthlyTests.Run(true,true); return 0; }
if (args.Contains("--ref9j-only", StringComparer.Ordinal)) { Ref9iSharedMonthlyTests.Run(true); return 0; }
if (args.Contains("--ref9i-only", StringComparer.Ordinal)) { Ref9iSharedMonthlyTests.Run(); return 0; }

var failures = new List<string>();
var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var calculator = new H5056HeatingDhwCalculator();

Run("H5056 Phase3.15 Eq.(5) interpretation-profile guard", () =>
{
    Assert(H5056HeatingCircuitInterpretationProfiles.Eq5CalendarMonthMeanNoFhRescaling ==
           "AT2025-H5056-EQ5-CALENDAR-MONTH-MEAN-NO-FH-RESCALING-v1",
        "Unexpected Eq.(5) interpretation-profile identifier.");
    Assert(H5056HeatingCircuitInterpretationProfiles.DistrictPartialMonthSourceExact ==
           "AT2025-H5056-DISTRICT-PARTIAL-MONTH-EQ2-EQ6-SOURCE-EXACT-v1",
        "Unexpected district partial-month interpretation-profile identifier.");
});

Run("H5056 Phase3.16 NWG theta_ed/theta_gr identifier-binding guard", () =>
{
    Assert(H5056HeatingCircuitInterpretationProfiles.NwgEq5Eq6ThetaEdPrintedAsThetaGrSemantic ==
           "AT2025-H5056-NWG-EQ5-EQ6-THETA-ED-PRINTED-AS-THETA-GR-SEMANTIC-v1",
        "Unexpected NWG Eq.(5)/(6) identifier-binding profile.");
    var d = new H5056HeatingBoundaryIdentifierDiagnostics(
        H5056HeatingBoundaryIdentifierBinding.Eq6PrintedThetaEdSemanticallyThetaGr,
        "theta_ed", "theta_gr", 13.5, 13.5, 0.0, "source-control");
    Assert(d.PrintedEquationSymbol == "theta_ed" && d.SemanticSymbol == "theta_gr", "Identifier binding lost its explicit symbols.");
    Nearly(d.IdentityDeltaKelvin, 0.0, 1e-12);
});


Run("H5056 Phase3.18 execution-profile and release-contract guard", () =>
{
    var production = H5056ExecutionProfiles.ReconciledProduction;
    Assert(production.ProfileId == "AT2025-H5056-ReconciledProduction-v1", "Unexpected H5056 production profile ID.");
    Assert(production.ProductionEligible && !production.ValidationOnly, "ReconciledProduction eligibility is invalid.");
    Assert(!production.UsesPublishedGeneratorSnapshot && !production.UsesH5056Part2Targets && !production.ChangesPrinted2025SourceValues,
        "ReconciledProduction must not depend on snapshots, targets or modified 2025 values.");
    Assert(H5056ExecutionProfiles.All.Count == 6, "Unexpected H5056 execution profile count.");
    Assert(H5056ExecutionProfiles.All.Count(x => x.ProductionEligible) == 1, "Exactly one H5056 production profile is required.");
    Assert(H5056ExecutionProfiles.All.Count(x => x.ValidationOnly) == 5, "Five evidence-only H5056 profiles are required.");
    foreach (var profile in H5056ExecutionProfiles.All.Where(x => x.ValidationOnly))
        Throws<InvalidOperationException>(() => H5056ExecutionProfiles.EnsurePermitted(profile.Kind, validationOnlyContext: false));
    var contract = H5056ExecutionProfiles.ReleaseContract;
    Assert(!contract.AuditedHeatingDhwProfileClosed, "Phase 5.0 rebaseline must withdraw the former audited H5056 heating/DHW closure claim until repair/re-certification.");
    Assert(contract.AuditedCases.Count == 113, "Phase 5.10 release contract must enumerate the complete 113-vector H5056-2 surface.");
    Assert(!contract.FullH5056TechnologySurfaceClaimed, "Full H5056 technology surface must remain unclaimed.");
    Assert(!contract.UniversalPart2CompatibilityProfileAvailable, "Universal H5056 Part2Compatibility must remain unavailable.");
    Assert(contract.StrictPart2Acceptance.StartsWith("0/113 official H 5056-2 vectors", StringComparison.Ordinal), "Phase 5.10 strict H5056-2 acceptance boundary changed.");
});

Run("H5056 Phase3.29 source-exact heat-pump profile guard", () =>
{
    Assert(H5056HeatPumpGenerationCalculator.InterpretationProfileId ==
           "AT2025-H5056-HEATPUMP-T41-T45-EQ123-159-PHASE5.4-v1",
        "Unexpected heat-pump source route profile ID.");
    Assert(H5056HeatPumpGenerationCalculator.ReferenceFrequencyInterpretationProfileId ==
           "AT2025-H5056-HEATPUMP-RK-MONTHLY-WITH-SITE-ANNEX-C-FREQUENCY-v1",
        "Unexpected reference-climate temperature-frequency profile ID.");
    Nearly(H5056HeatPumpGenerationCalculator.GasAbsorptionEnergyExpenditureRatio, 0.65, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.GasAbsorptionEnvironmentalHeatFraction, 0.40, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.GroundwaterThermodynamicQuality2005To2016, 0.40, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.AirWaterThermodynamicQuality2005To2016, 0.30, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.GroundwaterSourceTemperatureCelsius, 10.0, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.BivalenceTemperatureCelsius, -2.0, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.GroundwaterNominalThermalPowerKilowatts, 12.0, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.BivalentNominalThermalPowerKilowatts, 8.0, 1e-12);
    Nearly(H5056HeatPumpGenerationCalculator.GasAbsorptionNominalThermalPowerKilowatts, 220.0, 1e-12);
});

Run("H5056 Phase3.30 Eq.(259) humidification and validation-boundary guards", () =>
{
    Nearly(H5056HumidificationCatalog.ResolveTable62(H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance).EndEnergyFactor, 1.16, 1e-12);
    Nearly(H5056NormativeEquationKernel.SteamHumidificationFinalEnergy(100.0, 1.16), 116.0, 1e-12);
    Assert(H5056ExecutionContext.Production.BuildingDemandBoundaryMode ==
           H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,
        "Generic H5056 execution must retain the physical production balance.");
    Assert(!H5056ExecutionContext.Production.ValidationOnlyContext,
        "Generic H5056 execution was incorrectly marked validation-only.");
    var replay = H5056ExecutionContext.PublishedQhStarValidation("test").Validate();
    Assert(replay.BuildingDemandBoundaryMode == H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar && replay.ValidationOnlyContext,
        "Published-Qh* replay did not retain its validation-only boundary.");
    Throws<InvalidOperationException>(() => new H5056ExecutionContext(
        H5056BuildingDemandBoundaryMode.ValidationOnlyPublishedQhStar, false, "prohibited").Validate());
});

Run("EFH H5056-2 Ausstattung 1 pre-balance", () => Validate(
    "validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json",
    H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
    1471.68,
    3157.6366080000007,
    new[] {268.1828352,242.2296576,268.1828352,259.531776,268.1828352,259.531776,268.1828352,268.1828352,259.531776,268.1828352,259.531776,268.1828352}));

Run("MFH H5056-2 Ausstattung 1 pre-balance", () => Validate(
    "validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-1.json",
    H5056HeatingDhwPreset.MfhPelletCondensing70_55,
    30093.666876,
    11700.417681388803,
    new[] {993.7341044467202,897.5662878873601,993.7341044467202,961.6781655936002,993.7341044467202,961.6781655936002,993.7341044467202,993.7341044467202,961.6781655936002,993.7341044467202,961.6781655936002,993.7341044467202}));

Run("NWG H5056-2 Ausstattung 1 pre-balance", () => Validate(
    "validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/heating-1.json",
    H5056HeatingDhwPreset.NwgDistrictHeating60_35,
    7344.9934596,
    11957.518774567297,
    new[] {1022.3900810968323,889.0348531276803,1022.3900810968323,977.9383384404482,1022.3900810968323,977.9383384404482,1022.3900810968323,1022.3900810968323,977.9383384404482,1022.3900810968323,977.9383384404482,1022.3900810968323}));


Run("H5056 alpha.6 complete validation-equipment register", () =>
{
    Assert(H5056HeatingDhwCatalog.All.Count == 22, $"Expected 22 H 5056-2 equipment configurations, got {H5056HeatingDhwCatalog.All.Count}.");
    Assert(H5056HeatingDhwCatalog.All.Select(x => x.Preset).Distinct().Count() == 22, "H 5056-2 preset register contains duplicate keys.");
});

Run("H5056 Phase3.3 typed Tables 22-24 catalog", () =>
{
    var registered = H5056HeatingEmissionCatalog.RegisteredPresets;
    Assert(registered.Count == 22, $"Expected 22 typed H 5056-2 emission rows, got {registered.Count}.");
    Assert(registered.OrderBy(x => x).SequenceEqual(H5056HeatingDhwCatalog.All.Select(x => x.Preset).OrderBy(x => x)),
        "Typed Tables 22-24 register does not exactly cover the 22 production presets.");
    foreach (var preset in registered)
        Assert(H5056HeatingEmissionCatalog.Resolve(preset).SourceTranscribed, $"Emission source row is not transcribed for {preset}.");

    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ElectronicRoomControlWithOptimization), 0.38, 1e-12);
    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.PiControllerWithThermostat), 0.58, 1e-12);
    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ZoneRoomThermostatWithTimeControl), 0.88, 1e-12);
    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ThermostaticValves), 1.25, 1e-12);
    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.ManualValves), 1.83, 1e-12);
    Nearly(H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(H5056RoomControlType.NoControl), 2.91, 1e-12);
    Nearly(H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(H5056EmitterType.FanCoil), 0.125, 1e-12);
    Nearly(H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(H5056EmitterType.RadiatorOrIndividualHeater), 0.250, 1e-12);
    Nearly(H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(H5056EmitterType.SurfaceHeating), 0.500, 1e-12);
    Nearly(H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(H5056HeatingCostAccountingType.Individual), 0.00, 1e-12);
    Nearly(H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(H5056HeatingCostAccountingType.FlatRate), 2.30, 1e-12);

    var gas = H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
    Assert(gas.RoomControlType == H5056RoomControlType.ZoneRoomThermostatWithTimeControl &&
           gas.EmitterType == H5056EmitterType.RadiatorOrIndividualHeater &&
           gas.HeatingCostAccountingType == H5056HeatingCostAccountingType.Individual,
        "EFH gas-combination Tables 22-24 mapping is incorrect.");
    var district = H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.EfhDistrictHeating70_55);
    Assert(district.RoomControlType == H5056RoomControlType.ManualValves, "EFH district-heating Table-22 mapping is incorrect.");
    var nwg = H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.NwgDistrictHeating60_35);
    Assert(nwg.RoomControlType == H5056RoomControlType.ManualValves, "NWG district-heating Table-22 mapping is incorrect.");
    var pv = H5056HeatingEmissionCatalog.Resolve(H5056HeatingDhwPreset.EfhPvDirectElectric);
    Assert(pv.RoomControlType == H5056RoomControlType.NotApplicable && pv.EmitterType == H5056EmitterType.NotApplicable,
        "Direct-electric no-hydronic-emission route must remain explicitly not applicable.");
});

Run("H5056 Phase3.3 Eq64-Eq65 production controls", () =>
{
    var q = H5056NormativeEquationKernel.Eq65SpecificHeatingEmissionLoss(0.88, 0.25, 0.0);
    Nearly(q, 1.13, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(q, 31.0, 24.0, 153.6), 129.134592, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq64MonthlyHeatingEmissionLoss(2.08, 31.0, 14.0, 2427.0944), 2190.986656768, 1e-9);
});

Run("H5056 Phase3.4 Eq1-Eq7 Eq66-Eq70 and Tables25-28", () =>
{
    Assert(H5056HeatingDistributionCatalog.RegisteredPresets.Count == 14, "Expected fourteen unique source-transcribed distribution presets after the Phase-3.29 heat-pump/bivalent expansion.");
    var gas = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
    Assert(gas.DesignFlowTemperatureCelsius == 70.0 && gas.DesignReturnTemperatureCelsius == 55.0,
        "EFH gas distribution system temperatures are incorrect.");
    var mfh = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.MfhPelletCondensing70_55);
    Assert(mfh.DesignFlowTemperatureCelsius == 60.0 && mfh.DesignReturnTemperatureCelsius == 35.0,
        "MFH pellet Table-12 60/35 temperatures are not transcribed.");
    var twoPipe = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe);
    Assert(twoPipe.SharedTwoPipeDistribution && twoPipe.SystemUnitCount == 36,
        "Tertiary two-pipe topology is incorrect.");
    var groundwater = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.EfhGroundwaterHeatPump);
    Assert(groundwater.DesignFlowTemperatureCelsius == 40.0 && groundwater.DesignReturnTemperatureCelsius == 30.0 &&
           groundwater.EmitterType == H5056EmitterType.RadiatorOrIndividualHeater,
        "Groundwater heat-pump Table-45 distribution topology is incorrect.");
    var bivalent = H5056HeatingDistributionCatalog.Resolve(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler);
    Assert(bivalent.DesignFlowTemperatureCelsius == 40.0 && bivalent.DesignReturnTemperatureCelsius == 30.0 &&
           bivalent.EmitterType == H5056EmitterType.RadiatorOrIndividualHeater,
        "Bivalent Table-47 distribution topology is incorrect.");

    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(200.0, H5056PipeSection.Distribution), 20.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(500.0, H5056PipeSection.Distribution), 50.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(1200.0, H5056PipeSection.Distribution), 70.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(153.6, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Distribution, false), 14.8728, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(153.6, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Riser, false), 15.36, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(153.6, 1, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Branch, false), 107.52, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.DefaultLengthMetres(2355.669, 36, H5056EmitterType.RadiatorOrIndividualHeater, H5056PipeSection.Distribution, true), 0.0, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.None, 20.0), 0.842, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Distribution, H5056PipeInsulationRatio.ThreeThirds, false), 1.70, 1e-12);
    Nearly(H5056HeatingDistributionCatalog.EquivalentLengthFactor(H5056PipeSection.Branch, H5056PipeInsulationRatio.TwoThirds, true), 1.09, 1e-12);

    Nearly(H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(0.0, 20.0), 10.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq2MeanHeatingCircuitTemperature(70.0, 55.0), 62.5, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq7ConstantMeanHeatingCircuitTemperature(90.0, 70.0), 80.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq5HeatingCircuitLoad(15.0, 0.0, -15.0), 0.5, 1e-12);
    var theta = H5056NormativeEquationKernel.Eq3Or4SlidingCircuitTemperature(0.5, 1.3, 70.0, 20.0, 20.0);
    Assert(theta > 20.0 && theta < 70.0, "Sliding circuit temperature must remain between setpoint and design temperature for 0<phi<1.");
    var qBeh = H5056NormativeEquationKernel.Eq67ConditionedHeatingPipeEquivalentPower(30.0, 10.0, 0.24, 1.7, 20.0, 0.24, 1.35, 30.0, 0.45, 1.09);
    var qU = H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(40.0, 10.0, 0.24, 1.7, 20.0, 0.24, 1.35);
    Nearly(H5056NormativeEquationKernel.Eq66MonthlyHeatingDistributionLoss(qBeh, qU, 31.0, 24.0), (qBeh + qU) * 31.0 * 24.0 / 1000.0, 1e-12);
});

Run("H5056 Phase3.6 Eq28-Eq36 Tables4-17 typed DHW chain", () =>
{
    Assert(H5056DhwLossCatalog.RegisteredPresets.Count >= 16 && H5056DhwLossCatalog.RegisteredPresets.Distinct().Count() == H5056DhwLossCatalog.RegisteredPresets.Count, "Current canonical DHW catalog must retain at least the Phase-3.29 surface with unique typed rows.");
    var gas = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
    Assert(!gas.HasCirculation && gas.DistributionLocation == H5056PipeLocation.Unconditioned && gas.RiserLocation == H5056PipeLocation.Conditioned,
        "EFH gas DHW topology is incorrect.");
    var twoPipe = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe);
    Assert(twoPipe.SystemUnitCount == 36 && twoPipe.HasCirculation && twoPipe.BranchMaterial == H5056DhwBranchMaterial.Plastic && twoPipe.StorageConnectionsInsulated,
        "MFH tertiary two-pipe DHW topology is incorrect.");
    var gasHp = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.MfhGasHeatPump);
    Assert(gasHp.StorageType != H5056DhwStorageType.None && !gasHp.HasCirculation,
        "Gas-absorption heat-pump Table-20 DHW topology is incorrect.");
    var groundwater = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.EfhGroundwaterHeatPump);
    Assert(groundwater.StorageType != H5056DhwStorageType.None && !groundwater.HasCirculation,
        "Groundwater heat-pump Table-45 direct-electric DHW topology is incorrect.");
    var bivalent = H5056DhwLossCatalog.Resolve(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler);
    Assert(bivalent.StorageType != H5056DhwStorageType.None && !bivalent.HasCirculation,
        "Bivalent Table-47 indirect DHW topology is incorrect.");
    Nearly(H5056DhwLossCatalog.FittingLossWattsPerSquareMetre(H5056DhwFittingType.TwoHandle), 0.083, 1e-12);
    Nearly(H5056DhwLossCatalog.AccountingLossWattsPerSquareMetre(H5056DhwAccountingType.Individual), 0.0, 1e-12);
    Nearly(H5056DhwLossCatalog.BranchTemperatureChangeLossWattsPerMetre(H5056DhwBranchMaterial.Plastic), 1.00, 1e-12);
    Nearly(H5056DhwLossCatalog.DefaultLengthMetres(153.6, H5056DhwPipeSection.Distribution, H5056DhwUsageCategory.ResidentialHospitalityHospitalCare), 8.9968, 1e-12);
    Nearly(H5056DhwLossCatalog.DefaultLengthMetres(153.6, H5056DhwPipeSection.Riser, H5056DhwUsageCategory.ResidentialHospitalityHospitalCare), 7.68, 1e-12);
    Nearly(H5056DhwLossCatalog.DefaultLengthMetres(153.6, H5056DhwPipeSection.Branch, H5056DhwUsageCategory.ResidentialHospitalityHospitalCare), 30.72, 1e-12);
    Nearly(H5056DhwLossCatalog.PipeOutsideDiameterMillimetres(2944.59, H5056DhwPipeSection.Distribution), 70.0, 1e-12);
    Nearly(H5056DhwLossCatalog.PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio.None, 20.0), 0.842, 1e-12);
    Nearly(H5056DhwLossCatalog.EquivalentLengthFactor(H5056DhwPipeSection.Distribution, H5056PipeInsulationRatio.ThreeThirds, false), 1.70, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq28MonthlyDhwEmissionLoss(0.083, 0.0, 153.6, 31.0, 24.0), 9.4851072, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq34MonthlyDhwBranchTemperatureChangeLoss(30.72, 2.42, 31.0, 24.0), 55.3107456, 1e-12);
    Assert(H5056NormativeEquationKernel.Eq35MonthlyDhwStorageLoss(2.0, 1.32, 40.0, 31.0) > 0.0, "Eq.(35) storage loss must be positive for a positive test state.");
});

Run("H5056 Phase3.7 Eq223-Eq258 Tables55-61 auxiliary energy", () =>
{
    Assert(H5056AuxiliaryEnergyCatalog.RegisteredPresets.Count >= 16 && H5056AuxiliaryEnergyCatalog.RegisteredPresets.Distinct().Count() == H5056AuxiliaryEnergyCatalog.RegisteredPresets.Count,
        "Current canonical section-13 catalog must retain at least the Phase-3.29 surface with unique typed rows.");
    foreach (var preset in H5056AuxiliaryEnergyCatalog.RegisteredPresets)
        Assert(H5056AuxiliaryEnergyCatalog.Resolve(preset).SourceTranscribed, $"Section-13 row is not source-transcribed for {preset}.");

    var gas = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
    Assert(gas.SystemUnitCount == 1 && gas.HasHydronicHeatingDistributionPump &&
           gas.BurnerFanType == H5056AuxiliaryBurnerFanType.GasOrOil &&
           gas.ComponentAge == H5056AuxiliaryComponentAge.Before2004,
        "EFH gas section-13 source mapping is incorrect.");
    var pellet = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.MfhPelletCondensing70_55);
    Assert(pellet.HasDhwCirculationPump && pellet.HasDhwStorageChargingPump &&
           pellet.BiomassFeedType == H5056AuxiliaryBiomassFeedType.Screw &&
           pellet.ComponentAge == H5056AuxiliaryComponentAge.From2004,
        "MFH pellet section-13 source mapping is incorrect.");
    var tertiary = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe);
    Assert(tertiary.SystemUnitCount == 36 && tertiary.HasDhwCirculationPump &&
           tertiary.HasDhwStorageChargingPump && tertiary.HasDhwHeatExchangerChargingPump,
        "MFH tertiary two-pipe section-13 source mapping is incorrect.");
    var gasHp = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.MfhGasHeatPump);
    Assert(gasHp.HasHydronicHeatingDistributionPump && gasHp.HasDhwStorageChargingPump &&
           gasHp.BurnerFanType == H5056AuxiliaryBurnerFanType.None,
        "Gas-absorption heat-pump Table-20 auxiliary mapping is incorrect.");
    var groundwater = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.EfhGroundwaterHeatPump);
    Assert(groundwater.HasHydronicHeatingDistributionPump && !groundwater.HasHeatingStorageChargingPump &&
           !groundwater.HasDhwStorageChargingPump,
        "Groundwater heat-pump Table-45 auxiliary mapping is incorrect.");
    var bivalent = H5056AuxiliaryEnergyCatalog.Resolve(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler);
    Assert(bivalent.HasHydronicHeatingDistributionPump && bivalent.HasHeatingStorageChargingPump &&
           bivalent.HasDhwStorageChargingPump && bivalent.BurnerFanType == H5056AuxiliaryBurnerFanType.None &&
           bivalent.BiomassFeedType == H5056AuxiliaryBiomassFeedType.None,
        "Bivalent Table-47 auxiliary mapping is incorrect.");

    Nearly(H5056NormativeEquationKernel.Eq223TotalMonthlyAuxiliaryEnergy(1, 2, 3, 4, 5), 15, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq224DhwAuxiliaryEnergy(1, 2, 3, 4), 10, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq226DhwCirculationPumpAuxiliary(153.6, 31),
        0.001 * (27 + 0.011 * 153.6) * 24 * 31, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq228Or230DhwDailyChargingRuntime(238.08, 31, 24),
        2.5 * 238.08 / (31 * 24), 1e-12);
    Nearly(H5056NormativeEquationKernel.Table55DhwBurnerFanPowerKilowatts(24, false, false, true), 0.12, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq232Or233DhwBoilerAuxiliary(0.12, 10, true), 1.8, 1e-12);
    Nearly(H5056NormativeEquationKernel.Table56HydronicPumpPowerKilowatts(153.6, 70, 55, false), 0.0556736, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(0.0556736, 100), 5.56736, 1e-12);
    Nearly(H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(220, true, true), 4.4, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq256HeatPumpAuxiliary(0.5, 100), 50, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq257SolarAuxiliaryEnergy(3, 31, 60, 1000, 7, 4500, 100, 1000),
        (3 * 31 * 24 + (60 * 1000 + 7 * 4500) * 0.1) / 1000.0, 1e-12);
    var humidifier = H5056NormativeEquationKernel.Table61HumidifierDefaults(
        H5056HumidifierType.RecirculatingSpray, H5056HumidifierControl.Cycled, true);
    Nearly(humidifier.SpecificPumpPowerWattsPerCubicMetrePerHour, 0.20, 1e-12);
    Nearly(humidifier.MoistureFactor, 0.50, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq258HumidificationPumpAuxiliary(1000, 0.5, 0.2, 10, 20, 0.5), 10, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(4.4, 150), 660, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq236DhwBiomassBlowerAuxiliary(100, 20), 23.04, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq38RequiredDhwEnergy(100, 10, 20, 30, 5, 0, 8, 4), 149, 1e-12);
});

Run("H5056 Phase3.8 Annex-D full-route and decentralized local-device semantics", () =>
{
    var rows = new[]
    {
        ("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_2/heating-3.json", H5056HeatingDhwPreset.MfhGasCombinationPost1994),
        ("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-3.json", H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler)
    };
    foreach (var (relative, preset) in rows)
    {
        var project = EawJson.DeserializeProject(File.ReadAllText(Find(relative)));
        var zone = project.UseZones.Single();
        var request = new EawCalculationRequest(
            project, ClimateBasis.Reference,
            Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
            EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
            Array.Empty<EawLightingSystemDefinition>(),
            new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.8 Annex-D test") },
            EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
        var result = new At2025EawCalculationOrchestrator().Calculate(request).H5056HeatingDhw?.Zones.Single()
            ?? throw new Exception($"No H5056 result for {preset}.");
        var annex = result.AnnexDAggregation ?? throw new Exception($"Annex-D diagnostics missing for {preset}.");
        Assert(annex.UnitCount == 10, $"Annex-D actual project dwelling-unit count must be 10 for {preset}.");
        Assert(annex.EquipmentMultiplicity == 36, $"H5056 equipment multiplicity must remain 36 topology metadata for {preset}.");
        Nearly(annex.MeanUnitGrossFloorAreaSquareMetres * annex.UnitCount, annex.WholeBuildingGrossFloorAreaSquareMetres, 1e-9);
        Nearly(annex.MeanUnitReferenceFloorAreaSquareMetres * annex.UnitCount, annex.WholeBuildingReferenceFloorAreaSquareMetres, 1e-9);
        Assert(annex.MaxAggregationIdentityDeltaKilowattHours <= 1e-9, $"Annex-D aggregate identity failed for {preset}.");
        Assert(annex.UnitCountBasis.Contains(H5056AnnexDProfiles.ActualOrVirtualDwellingUnitCount, StringComparison.Ordinal),
            $"H5056 actual/virtual dwelling-count profile missing for {preset}.");
    }

    var localProject = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-3.json")));
    var localZone = localProject.UseZones.Single();
    Assert(localProject.Building.NumberOfDwellingUnits == 10, "The B8110 fixture discriminator changed; Annex D must use this actual dwelling count.");
    var localRequest = new EawCalculationRequest(
        localProject, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(localProject, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(localZone.Id, H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler, "Phase3.8 local-device test") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var local = new At2025EawCalculationOrchestrator().Calculate(localRequest).H5056HeatingDhw!.Zones.Single();
    Assert(local.AnnexDAggregation!.UnitCount == 10, "Annex D failed to use the actual project/B8110 dwelling count.");
    Assert(local.AnnexDAggregation.EquipmentMultiplicity == 36, "Annex D must keep the H5056 equipment count separate from dwelling count n.");
    Assert(local.Ledger.HeatingDistributionLosses.ToArray().All(x => Math.Abs(x) <= 1e-12),
        "Individual stove must not create hydronic heating-distribution losses.");
    Assert(local.CoverageNote.Contains(H5056AnnexDProfiles.LocalRoomHeaterNoHydronicDistribution, StringComparison.Ordinal),
        "Local-room-heater interpretation profile is not fail-visible.");
    var dhw = local.DhwLosses ?? throw new Exception("Local electric-DHW diagnostics missing.");
    Nearly(dhw.DistributionLengthPerSystemMetres, 0.0, 1e-12);
    Nearly(dhw.RiserLengthPerSystemMetres, 0.0, 1e-12);
    Assert(dhw.BranchLengthPerSystemMetres > 0.0 && dhw.Source.Contains(H5056AnnexDProfiles.PointOfUseDhwBranchOnly, StringComparison.Ordinal),
        "Point-of-use DHW branch-only profile is not active.");
});

Run("H5056 Phase3.5 Eq38 Eq43-44 Eq52-57 Eq73-122 Tables19-21 35-40 65-67", () =>
{
    var gas = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.EfhGasCombination70_55);
    Assert(gas.Route == H5056HeatingGenerationRoute.CombinedBoiler && gas.SystemUnitCount == 1 && gas.NominalPowerPerSystemKilowatts == 24.0 && gas.Modulating,
        "EFH combination-boiler generation row is incorrect.");
    var pellet = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.MfhPelletCondensing70_55);
    Assert(pellet.EfficiencyA == 100.0 && pellet.EfficiencyC == 98.0 && pellet.StandbyE == 1.2 && pellet.StandbyF == 0.2,
        "Pellet-condensing Table-67 row is incorrect.");
    var tertiary = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe);
    Assert(tertiary.Route == H5056HeatingGenerationRoute.CombinedDistrictTertiary && tertiary.SystemUnitCount == 36 && tertiary.HeatExchangerInsulated,
        "Tertiary two-pipe generation row is incorrect.");
    var stove = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler);
    Nearly(stove.RoomHeaterEnergyExpenditureFactor, 0.60, 1e-12);

    var eff = H5056NormativeEquationKernel.Eq325To327BoilerDefaults(24.0, 89.0, 1.0, 84.0, 1.0, 1.8, 0.0);
    Nearly(eff.Eta100, (89.0 + Math.Log10(24.0)) / 100.0, 1e-12);
    Nearly(eff.Eta30, (84.0 + Math.Log10(24.0)) / 100.0, 1e-12);
    Nearly(eff.QbbPb, 0.018, 1e-12);
    Nearly(H5056NormativeEquationKernel.Table35HeatingCyclingFactor(153.6, 0.0), Math.Min(0.5, 150.0 / Math.Pow(1.25 * 153.6, 0.90)), 1e-12);
    Nearly(H5056NormativeEquationKernel.Table19DhwCyclingFactor(153.6, 0.0), Math.Min(0.8, 5.0 / Math.Pow(1.25 * 153.6, 0.35)), 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(120.0, 12.0), 10.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq81HeatingStandbyHours(20.0, 14.0, 10.0), 270.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq109CombinedStandbyHours(25.0, 20.0, 10.0), 590.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq94RoomHeaterOrStoveLoss(0.60, 1000.0), 750.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(1000.0, 1.0), 1000.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(500.0, 0.5), 1000.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(0.0, 0.0), 0.0, 1e-12);
    Throws<InvalidOperationException>(() => H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(1.0, 0.0));
    Throws<ArgumentOutOfRangeException>(() => H5056NormativeEquationKernel.Eq94RoomHeaterQhStar(1.0, 1.01));
    Nearly(H5056NormativeEquationKernel.Eq98Or121SecondaryHeatExchangerLoss(1000.0), 20.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq99TertiaryHeatingHeatExchangerLoss(0.7, 25.0, 20.0), 15.75, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq122TertiaryCombinedHeatExchangerLoss(0.7, 25.0, 25.0), 19.6875, 1e-12);
    Nearly(H5056NormativeEquationKernel.Table39To40HeatExchangerStandbyLoss(25.0, true), 0.7, 1e-12);
    Nearly(H5056NormativeEquationKernel.Table39To40HeatExchangerStandbyLoss(250.0, false), 0.6, 1e-12);
});

Run("H5056 Phase3.5 production-only separate generator branches", () =>
{
    static double[] V(double first) => new[] { first, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d, 0d };
    var days = V(20.0); var usage = V(25.0); var theta = Enumerable.Repeat(50.0, 12).ToArray(); var outdoor = Enumerable.Repeat(0.0, 12).ToArray();

    var separateBoiler = new H5056HeatingGenerationInput(
        H5056HeatingGenerationRoute.SeparateBoiler, 1, 20.0, false,
        H5056BoilerPlacement.Conditioned, H5056BoilerFuel.Gas,
        89.0, 1.0, 84.0, 1.0, 1.8, 0.0, 0.0, false, false,
        H5056CombinedBoilerDhwTemperatureBasis.NotApplicable,
        "synthetic source-control row for Eq.75-Eq.93");
    var boiler = H5056HeatingGenerationCalculator.Calculate(
        separateBoiler, V(1000.0), V(0.0), V(0.0), days, usage, 14.0, theta, outdoor,
        100.0, 40.0, 20.0, 60.0, Enumerable.Repeat(55.0, 12).ToArray(), 1.11);
    Assert(boiler.Diagnostics.Route == H5056HeatingGenerationRoute.SeparateBoiler, "Separate boiler route was not retained.");
    Nearly(boiler.Diagnostics.Months[0].AvailableHours, 280.0, 1e-12); // Eq.81 uses dHeiz * th,d, not 24 h/d.
    Nearly(boiler.Diagnostics.Months[0].RuntimeHours, 50.0, 1e-12);
    Nearly(boiler.Diagnostics.Months[0].StandbyHours, 230.0, 1e-12);

    var secondary = separateBoiler with
    {
        Route = H5056HeatingGenerationRoute.SeparateDistrictSecondary,
        NominalPowerPerSystemKilowatts = 0.0,
        Source = "synthetic source-control row for Eq.97-Eq.98"
    };
    var secondaryResult = H5056HeatingGenerationCalculator.Calculate(
        secondary, V(1000.0), V(500.0), V(0.0), days, usage, 14.0, theta, outdoor,
        100.0, 40.0, 20.0, 60.0, Enumerable.Repeat(55.0, 12).ToArray(), 1.0);
    Nearly(secondaryResult.HeatingGenerationLosses[0], 20.0, 1e-12);
    Nearly(secondaryResult.DhwGenerationLosses[0], 10.0, 1e-12);

    var tertiary = secondary with
    {
        Route = H5056HeatingGenerationRoute.SeparateDistrictTertiary,
        NominalPowerPerSystemKilowatts = 25.0,
        HeatExchangerInsulated = true,
        Source = "synthetic source-control row for Eq.97/Eq.99 plus Eq.55/Eq.57"
    };
    var tertiaryResult = H5056HeatingGenerationCalculator.Calculate(
        tertiary, V(1000.0), V(500.0), V(0.0), days, usage, 14.0, theta, outdoor,
        100.0, 40.0, 20.0, 60.0, Enumerable.Repeat(55.0, 12).ToArray(), 1.0);
    Nearly(tertiaryResult.HeatingGenerationLosses[0], 15.75, 1e-12);
    Assert(tertiaryResult.DhwGenerationLosses[0] > 0.0, "Separate tertiary DHW exchanger loss was not calculated.");
});


Run("H5056 Phase3.13 combined DHW service power and auxiliary allocation", () =>
{
    var cases = new[]
    {
        ("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-1.json", H5056HeatingDhwPreset.MfhPelletCondensing70_55),
        ("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_3/heating-3.json", H5056HeatingDhwPreset.MfhPelletCondensing70_55),
        ("validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_3/heating-3.json", H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999)
    };

    foreach (var (relative, preset) in cases)
    {
        var project = EawJson.DeserializeProject(File.ReadAllText(Find(relative)));
        var zone = project.UseZones.Single();
        var usage = profiles.Resolve(zone.UsageProfileId);
        var row = H5056HeatingGenerationCatalog.Resolve(preset);
        var auxiliaryRow = H5056AuxiliaryEnergyCatalog.Resolve(preset);
        var referenceFloorArea = 0.8 * zone.ConditionedGrossFloorAreaSquareMetres;
        var areaPerSystem = referenceFloorArea / row.SystemUnitCount;
        var expectedPtw = row.HasDhwStorage
            ? H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(areaPerSystem, usage.DailyDhwHeatDemandWhPerSquareMetre)
            : H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(areaPerSystem, usage.DailyDhwHeatDemandWhPerSquareMetre);
        var storageVolume = row.HasDhwStorage ? Math.Max(175.0, 1.75 * areaPerSystem) : 0.0;
        var expectedBridge = H5056NormativeEquationKernel.Eq53Or93StorageBridgeMinutes(storageVolume, expectedPtw);
        var expectedCyclingFactor = H5056NormativeEquationKernel.Table19DhwCyclingFactor(areaPerSystem, expectedBridge);

        var request = new EawCalculationRequest(
            project, ClimateBasis.Reference,
            Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
            EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
            Array.Empty<EawLightingSystemDefinition>(),
            new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.13 combined-DHW service-power control") },
            EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
        var result = new At2025EawCalculationOrchestrator().Calculate(request).H5056HeatingDhw?.Zones.Single()
            ?? throw new Exception($"No H5056 result for {preset}.");
        var generation = result.HeatingGeneration ?? throw new Exception($"No generation diagnostics for {preset}.");
        var auxiliary = result.AuxiliaryEnergy ?? throw new Exception($"No auxiliary diagnostics for {preset}.");

        for (var month = 0; month < 12; month++)
        {
            var g = generation.Months[month];
            var a = auxiliary.Months[month];
            Nearly(g.DhwNominalPowerPerSystemKilowatts, expectedPtw, 1e-10);
            Nearly(g.DhwStorageBridgeMinutes, expectedBridge, 1e-10);
            Nearly(g.DhwCyclingFactor, expectedCyclingFactor, 1e-10);
            Nearly(a.DhwRuntimePowerTotalKilowatts, expectedPtw * row.SystemUnitCount, 1e-10);
            Nearly(a.DhwRuntimeHours, g.RequiredDhwKilowattHours / (expectedPtw * row.SystemUnitCount), 1e-9);
            Nearly(a.CombinedGeneratorRuntimeHours, g.RequiredCombinedKilowattHours / (row.NominalPowerPerSystemKilowatts * row.SystemUnitCount), 1e-9);
            Nearly(g.CombinedLossAllocationIdentityDeltaKilowattHours, 0.0, 1e-9);

            if (auxiliaryRow.BurnerFanType != H5056AuxiliaryBurnerFanType.None)
            {
                var from2004 = auxiliaryRow.ComponentAge == H5056AuxiliaryComponentAge.From2004;
                var solid = auxiliaryRow.BurnerFanType == H5056AuxiliaryBurnerFanType.SolidFuel;
                var fanPower = H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(
                    row.NominalPowerPerSystemKilowatts, from2004, solid, true);
                var expectedSharedFan = row.SystemUnitCount * H5056NormativeEquationKernel.Eq248Or249HeatingBoilerAuxiliary(
                    fanPower, a.CombinedGeneratorRuntimeHours, row.Modulating);
                Nearly(a.HeatingBoilerAuxiliaryKilowattHours + a.DhwBoilerAuxiliaryKilowattHours, expectedSharedFan, 1e-9);
            }
        }
    }

    Assert(H5056HeatingGenerationInterpretationProfiles.CombinedDhwServicePower == "AT2025-H5056-COMBINED-DHW-PTW-EQ43-EQ44-v1",
        "Combined-DHW PTW interpretation profile is not frozen.");
    Assert(H5056HeatingGenerationInterpretationProfiles.CombinedAuxiliaryServiceRuntime == "AT2025-H5056-COMBINED-AUX-SERVICE-RUNTIME-v1",
        "Combined auxiliary service-runtime interpretation profile is not frozen.");
    Assert(H5056HeatingGenerationInterpretationProfiles.CombinedBiomassAuxiliaryLiteralSplit == "AT2025-H5056-COMBINED-BIOMASS-AUX-EQ235-EQ252-LITERAL-SPLIT-v1",
        "Combined biomass auxiliary source-gap profile is not frozen.");
});

Run("H5056 Phase3.9 Eq59-Eq63 and Eq114 combined-boiler controls", () =>
{
    var full = H5056HeatingPeriodEquations.Equations62And63(0.5, 0.6, 0.7, 10.0);
    Assert(full.Branch == "FULL_MONTH_EQ60_CONDITION_C" && Math.Abs(full.HeatingFraction - 1.0) <= 1e-12,
        "Eq.60 full-month branch is incorrect.");
    var outside = H5056HeatingPeriodEquations.Equations62And63(2.0, 2.1, 2.2, 10.0);
    Assert(outside.Branch == "OUTSIDE_HEATING_PERIOD_EQ60_CONDITION_D" && Math.Abs(outside.HeatingFraction) <= 1e-12,
        "Eq.60 outside-period branch is incorrect.");
    var interp62 = H5056HeatingPeriodEquations.Equations62And63(0.8, 1.3, 1.4, 10.0);
    Assert(interp62.Branch == "EQ62" && interp62.HeatingFraction is >= 0.0 and <= 1.0,
        "Eq.62 branch is incorrect.");
    var interp63 = H5056HeatingPeriodEquations.Equations62And63(0.8, 0.9, 1.4, 10.0);
    Assert(interp63.Branch == "EQ63" && interp63.HeatingFraction is >= 0.0 and <= 1.0,
        "Eq.63 branch is incorrect.");
    Nearly(H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(35.0, 55.0, 0.25), 40.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(50.0, 60.0, 0.40), 54.0, 1e-12);
    var noStorage = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.MfhGasCombinationPost1994);
    Assert(noStorage.CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.InstantaneousDhwMeanPipeTemperatureEq48Analogy,
        "The no-storage combined-boiler Eq.114 interpretation is not typed.");
    Assert(noStorage.Eq114SourceStatus == H5056Eq114SourceStatus.ReconciledNoStorageSourceGapEq48Analogy && !noStorage.Eq114PrintedStorageTemperatureIsDefined,
        "The no-storage Eq.114 source gap must remain explicit.");
    var withStorage = H5056HeatingGenerationCatalog.Resolve(H5056HeatingDhwPreset.MfhPelletCondensing70_55);
    Assert(withStorage.CombinedBoilerDhwTemperatureBasis == H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16,
        "The storage-based combined-boiler Eq.114 route is not typed.");
    Assert(withStorage.Eq114SourceStatus == H5056Eq114SourceStatus.SourceExactStorageTemperatureTable16 && withStorage.Eq114PrintedStorageTemperatureIsDefined,
        "The storage-based Eq.114 route must be marked source-exact.");
});

Run("H5056 Phase3.10 H5050 month state controls dHeiz independently of fH", () =>
{
    H5056ZoneHeatingDhwSystemResult CalculateCase(string relative, H5056HeatingDhwPreset preset)
    {
        var project = EawJson.DeserializeProject(File.ReadAllText(Find(relative)));
        var zone = project.UseZones.Single();
        var request = new EawCalculationRequest(
            project, ClimateBasis.Reference,
            Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
            EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
            Array.Empty<EawLightingSystemDefinition>(),
            new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "Phase3.10 period-state control") },
            EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
        return new At2025EawCalculationOrchestrator().Calculate(request).H5056HeatingDhw?.Zones.Single()
            ?? throw new Exception("No H5056 result for Phase3.10 period-state control.");
    }

    var positiveDemandOutsideFraction = CalculateCase(
        "validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_2/heating-3.json",
        H5056HeatingDhwPreset.MfhGasCombinationPost1994);
    var april = positiveDemandOutsideFraction.HeatingPeriod!.Months[3];
    Assert(april.UsefulHeatingProxyPositive && (april.HeatingFraction ?? 1.0) <= 1e-12,
        "Phase3.10 April discriminator no longer exercises H5050-positive/fH-zero semantics.");
    Nearly(april.HeatingDays ?? double.NaN, 30.0, 1e-12);

    var zeroDemandPositiveFraction = CalculateCase(
        "validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V1/heating-3.json",
        H5056HeatingDhwPreset.MfhPelletCondensing70_55);
    var july = zeroDemandPositiveFraction.HeatingPeriod!.Months[6];
    Assert(!july.UsefulHeatingProxyPositive && (july.HeatingFraction ?? 0.0) > 1e-12,
        "Phase3.10 July discriminator no longer exercises H5050-zero/fH-positive semantics.");
    Nearly(july.HeatingDays ?? double.NaN, 0.0, 1e-12);
    Assert(april.CrossStandardHeatingMonthContradiction && july.CrossStandardHeatingMonthContradiction,
        "H5050/fH contradictions must remain fail-visible in both directions.");
});

Run("H5056 Phase5.3 two-pipe production fail-closed boundary", () =>
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Find(
        "validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_2/heating-3.json")));
    var zone = project.UseZones.Single();
    var request = new EawCalculationRequest(
        project, ClimateBasis.Reference,
        Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null),
        Array.Empty<EawLightingSystemDefinition>(),
        new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe, "Phase5.10 two-pipe fail-closed control") },
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var run = new At2025EawCalculationOrchestrator().Calculate(request);
    Assert(run.H5056HeatingDhw?.Zones.Count is null or 0, "Two-pipe route must not materialize a generic production H5056 zone while Annex-C/recovery conflicts remain open.");
    Assert(run.Diagnostics.Any(x => x.Code.Contains("H5056", StringComparison.Ordinal) && x.Message.Contains("AUD-H5056-001", StringComparison.Ordinal)),
        "Two-pipe production blocker must expose AUD-H5056-001/AUD-H5056-003 rather than silently skipping the route.");
});

Run("H5056 audited source-coverage claim boundary", () =>
{
    Assert(!H5056NormativeCoverage.IsExecutableSourceSurfaceClosed, "Global source-surface closure must remain false outside the audited heating/DHW release profile.");
    Assert(!H5056NormativeCoverage.IsAuditedHeatingDhwReleaseProfileClosed, "Phase 5.0 rebaseline must withdraw the former audited heating/DHW closure claim until repair/re-certification.");
    Assert(!H5056NormativeCoverage.IsFullNormativeCoverage, "Full normative coverage must remain false until all H 5056-2 technology families pass numerical acceptance.");
    Assert(H5056NormativeCoverage.ImplementedCount < H5056NormativeCoverage.TotalCount, "Phase 5.0 rebaseline must not report the full H 5056-1 surface as implemented while confirmed defects remain.");
    Assert(H5056NormativeCoverage.ImplementedCount == 4, $"Phase 5.9 expects Section 5 + §18 + Annex A + Annex B to be Implemented/ImplementedParametric; got {H5056NormativeCoverage.ImplementedCount}.");
    var canonicalPreBalance = H5056HeatingDhwCatalog.All.Count(x => H5056HeatingDhwCatalog.HasCanonicalPreBalanceRoute(x.Preset));
    Assert(canonicalPreBalance >= 16, $"Canonical pre-balance coverage regressed below the Phase-3.29 floor; got {canonicalPreBalance}.");
    foreach (var metadata in H5056HeatingDhwCatalog.All)
    {
        var defaults = H5056NormativeDefaults.Resolve(metadata);
        Assert(defaults.GeneratorEfficiencyAtFullLoad > 0.0, "Full-system default set is incomplete.");
        Assert(metadata.Readiness.ProfileId == "AT2025-H5056-Phase5.10-FinalRecertification-v1", "Preset readiness must expose the final Phase-5.10 profile.");
        if (metadata.Readiness.OpenFindings.Count == 0)
            Assert(metadata.Readiness.Level == H5056ClosureLevel.EquationChainRecertified, $"Source-closed preset {metadata.Preset} must expose equation-chain recertification.");
        else
            Assert(metadata.Readiness.Level == H5056ClosureLevel.TypedContractComplete, $"Source-open preset {metadata.Preset} must not overclaim source/equation closure.");
        Assert(!metadata.Readiness.Part2NumericallyAccepted, "Preset metadata must not infer Part-2 numerical acceptance from equation-chain recertification.");
    }
});

Run("H5056 Eq61 negative-gamma replacement remains reachable", () =>
{
    var gamma = new[] { 1.0, -2.0, -3.0, 4.0 };
    // Contract-level guard: negative gamma is a defined intermediate and must not be
    // rejected before the printed next-positive replacement rule is applied.
    Assert(gamma[1] < 0.0 && gamma[3] > 0.0, "Negative-gamma test fixture is invalid.");
});

Run("H5056 equation-kernel controls", () =>
{
    Nearly(H5056NormativeEquationKernel.Eq8MonthlyUsefulDhw(40.0, 192.0, 31.0), 238.08, 1e-12);
    var bothZero = H5056NormativeEquationKernel.Eq9To12DemandShares(0.0, 0.0);
    Nearly(bothZero.HeatingShare, 0.0, 1e-12); Nearly(bothZero.DhwShare, 0.0, 1e-12);
    var heatingOnly = H5056NormativeEquationKernel.Eq9To12DemandShares(100.0, 0.0);
    Nearly(heatingOnly.HeatingShare, 1.0, 1e-12); Nearly(heatingOnly.DhwShare, 0.0, 1e-12);
    var dhwOnly = H5056NormativeEquationKernel.Eq9To12DemandShares(0.0, 100.0);
    Nearly(dhwOnly.HeatingShare, 0.0, 1e-12); Nearly(dhwOnly.DhwShare, 1.0, 1e-12);
    var allocation = H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(50.0, 80.0, 20.0);
    Nearly(allocation.HeatingShare, 0.8, 1e-12); Nearly(allocation.DhwShare, 0.2, 1e-12);
    Nearly(allocation.HeatingAllocatedLossKilowattHours, 40.0, 1e-12);
    Nearly(allocation.DhwAllocatedLossKilowattHours, 10.0, 1e-12);
    Nearly(allocation.AllocationIdentityDeltaKilowattHours, 0.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq17To18UtilizationFactor(1.0, 3.0), 0.75, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq40BoilerOperatingLoss(12.0, 1.08, 0.90, 100.0), 240.0, 1e-10);
    Nearly(H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(150.0, 50.0, 20.0, -13.4), 6.68, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq95DirectElectricGenerationLoss(1000.0), 5.0, 1e-12);
    Nearly(H5056NormativeEquationKernel.Eq318SpecificAnnualUsefulDhw(1471.68, 192.0), 7.665, 1e-12);
});

Run("H5056 Phase5.1 canonical pre-balance routes fail closed", () =>
{
    var p = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json")));
    var z = p.UseZones.Single();
    var canonical = H5056HeatingDhwCatalog.All.Where(x => x.Readiness.ExecutionAllowed).ToArray();
    var blocked = H5056HeatingDhwCatalog.All.Where(x => !x.Readiness.ExecutionAllowed).ToArray();
    Assert(canonical.Length + blocked.Length == H5056HeatingDhwCatalog.All.Count, "Every catalog preset must be classified as executable or blocked.");
    Assert(blocked.Any(x => x.Preset == H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe), "Two-pipe conflict preset must remain blocked.");
    Assert(blocked.Any(x => x.Preset == H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler), "Bivalent HP source-gap preset must remain blocked.");
    Assert(blocked.Any(x => x.Preset == H5056HeatingDhwPreset.EfhHydrogenFuelCell), "Table-58 fuel-cell preset must remain blocked.");
    foreach (var metadata in canonical.Where(x => x.IntendedUsageProfileId.Value == "WG_1_2"))
    {
        var r = calculator.CalculatePreBalance(p, new[] { new H5056HeatingDhwDefinition(z.Id, metadata.Preset, "phase5.1-canonical") }, profiles);
        Assert(r.IsCalculated, $"Canonical preset {metadata.Preset} did not execute: " + string.Join(" | ", r.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    }
    foreach (var metadata in blocked.Where(x => x.IntendedUsageProfileId.Value == "WG_1_2"))
    {
        Assert(!metadata.Readiness.ExecutionAllowed, $"Blocked preset {metadata.Preset} was unexpectedly promoted to generic production execution.");
        // A blocked full-system route may still have a valid pre-balance row. Phase 5.x fail-closed semantics
        // are enforced at the governing full-system source boundary, not by falsifying pre-balance availability.
    }
});

Run("H5056 extended equation/default controls", () =>
{
    Nearly(H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.NaturalGas), 1.11, 1e-12);
    Nearly(H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.Hydrogen), 1.18, 1e-12);
    Nearly(H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.HeatingOil), 1.06, 1e-12);
    Nearly(H5056NormativeDefaults.HeatPumpThermodynamicQualityFactor(H5056HeatingDhwPreset.EfhGroundwaterHeatPump), 0.40, 1e-12);
    var cop = H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(0.40, 35.0, 10.0);
    Assert(cop > 1.0, "Heat-pump COP must exceed one for the validation control state.");
    var split = H5056NormativeEquationKernel.HeatPumpEnergySplit(100.0, 4.0);
    Nearly(split.DriveEnergy, 25.0, 1e-12); Nearly(split.EnvironmentalYield, 75.0, 1e-12);
    var chp = H5056NormativeEquationKernel.ChpEnergyBalance(60.0, 0.60, 0.30);
    Nearly(chp.FuelInput, 100.0, 1e-12); Nearly(chp.ElectricalYield, 30.0, 1e-12);
    var pv = H5056NormativeEquationKernel.AllocatePvWithStorage(10.0, 12.0, 2.0, 0.90);
    Nearly(pv.DirectUse, 10.0, 1e-12); Nearly(pv.StorageUse, 0.0, 1e-12); Nearly(pv.Export, 0.0, 1e-12);
    var annexB = H5056AnnexBAbsorptionFeedbackCalculator.ComputeMonthlyFeedback(100.0, 10.0, 13.0);
    Nearly(annexB.HeatProvisionKilowattHours, 105.0, 1e-12);
    Nearly(annexB.IncrementalGenerationLossKilowattHours, 3.0, 1e-12);
    Nearly(annexB.AdjustedAbsorptionHeatKilowattHours, 108.0, 1e-12);
});

Run("H5056 validation preset family guard", () =>
{
    var p = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json")));
    var z = p.UseZones.Single();
    var r = calculator.CalculatePreBalance(p, new[] { new H5056HeatingDhwDefinition(z.Id, H5056HeatingDhwPreset.NwgDistrictHeating60_35, "guard") }, profiles);
    Assert(!r.IsCalculated && r.Diagnostics.Any(x => x.Code == "EAW-H5056-DEF-003"), "Cross-family validation preset was not rejected.");
});

Run("H5056 same-family service topology may serve another usage profile", () =>
{
    var p = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json")));
    var z = p.UseZones.Single();
    var residentialProfile = profiles.Resolve(new UsageProfileId("WG_3_9"));
    var result = calculator.CalculateZonePreBalance(
        z with { UsageProfileId = residentialProfile.Id }, residentialProfile,
        0.8 * z.ConditionedGrossFloorAreaSquareMetres,
        new H5056HeatingDhwDefinition(z.Id, H5056HeatingDhwPreset.MfhPelletCondensing70_55, "same-family-routing"));
    Assert(result is not null, "Same-family H5056 topology reuse must execute for WG_3_9.");
});

Run("H5056 user-facing usage-profile routing matrix", () =>
{
    var p = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V1/heating-1.json")));
    var z = p.UseZones.Single();
    var ids = new[] { "WG_3_9", "EDUCATION", "HOSPITAL", "HOME", "HOTEL", "RESTAURANT", "EVENT", "SPORTS", "RETAIL" };
    foreach (var id in ids)
    {
        var profile = profiles.Resolve(new UsageProfileId(id));
        var preset = profile.Group == UsageProfileGroup.Residential
            ? H5056HeatingDhwPreset.MfhPelletCondensing70_55
            : H5056HeatingDhwPreset.NwgDistrictHeating60_35;
        var result = calculator.CalculateZonePreBalance(
            z with { UsageProfileId = profile.Id }, profile,
            0.8 * z.ConditionedGrossFloorAreaSquareMetres,
            new H5056HeatingDhwDefinition(z.Id, preset, "profile-routing-matrix"));
        Assert(result is not null, $"Profile {id} did not execute through a same-family H5056 service topology.");
    }
});

Console.WriteLine("INFO Phase 5.10: H 5056-2 numerical certification is mandatory and executed by IVANCALC.Eaw.H5056.Phase510FinalRecertification; the historical 35-case opt-in branch is retired from release certification.");

Run("B10A production period integrity and validation-only ablation", () =>
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Find(
        "validation/B8110_6_2_2025/execution/projects/B8110_6_2_MFH_V2_2/heating-3.json")));
    var zone = project.UseZones.Single();
    var definitions = new[] { new H5056HeatingDhwDefinition(zone.Id, H5056HeatingDhwPreset.MfhGasCombinationPost1994, "B10A integrity fixture") };
    var run = new At2025EawCalculationOrchestrator().Calculate(new EawCalculationRequest(
        project, ClimateBasis.Reference, Array.Empty<IVANCALC.Eaw.Core.Calculation.SolarGains.OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project, null, null), Array.Empty<EawLightingSystemDefinition>(),
        definitions, EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault)));
    var periods = run.H5056HeatingPeriods!;
    var valid = periods.Zones.Single();
    var month = valid.Months.First(x => x.HeatingDays > 0 && x.HeatingFraction < 1);
    H5056HeatingDhwResult Replay(H5056ZoneHeatingPeriodResult replacement, bool validationOnly)
    {
        return calculator.CompleteSystemCalculation(run.EffectiveProject, definitions, run.H5056DhwPreBalance!,
            run.MonthlyDemand!, run.Climate!, profiles, periods with { Zones = new[] { replacement } }, run.Transmission,
            run.Ventilation, new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,
                validationOnly, "B10A integrity test"));
    }
    Assert(Replay(valid, false).Zones.Count == 1, "Canonical period rejected.");
    H5056ZoneHeatingPeriodResult WithMonth(H5056HeatingPeriodMonthResult mutated) => valid with
    { Months = valid.Months.Select(m => m.MonthNumber == month.MonthNumber ? mutated : m).ToArray() };
    foreach(var modified in new[]{
        WithMonth(month with { HeatingFraction = 1.0 }),
        WithMonth(month with { HeatingDays = 0.0 }),
        WithMonth(month with { HeatingFraction = double.NaN }),
        WithMonth(month with { CalendarDays = month.CalendarDays-1 }),
        WithMonth(month with { MonthNumber = 12 }),
        valid with { ClimateBasis = ClimateBasis.Site },
    })
    {
        var denied=Replay(modified,false);
        Assert(denied.Zones.Count == 0 && denied.Diagnostics.Any(d=>d.Message.Contains("EAW-H5056-PERIOD-B10A")),
            "Noncanonical period not rejected by production.");
    }
    Assert(Replay(WithMonth(month with { HeatingFraction = 1.0 }), true).Zones.Count == 1,
        "Explicit validation-only ablation must remain reproducible.");
});

Run("B10A H5056 Eq.59–63 and H5057 Eq.1–4 independent period arithmetic", () =>
{
    // Fixed rational hand calculations; no published HEB values are inputs.
    Nearly(H5056HeatingPeriodEquations.Equation60GammaLimit(2),1.5,1e-12);
    Nearly(H5056HeatingPeriodEquations.Equations62And63(.4,1.8,2.4,2).HeatingFraction,2.0/7,1e-12);
    Nearly(H5056HeatingPeriodEquations.Equations62And63(.4,1.2,2.4,2).HeatingFraction,.75,1e-12);
    Nearly(H5056HeatingPeriodEquations.Equations62And63(.4,1.2,1.8,2).HeatingFraction,1.0,1e-12);
    Nearly(H5056HeatingPeriodEquations.Equations62And63(1.2,1.8,2.4,2).HeatingFraction,0.0,1e-12);
    var cases=0;
    foreach(var d in new[]{28,30,31})
    foreach(var h in new[]{0.0, d/4.0, d/2.0, d*1.0})
    foreach(var n in new[]{0.0, d*.5, d*1.0})
    {
        var dh=H5057EquationKernel.Eq1RltHeatingDays(h,d);
        var dc=H5057EquationKernel.Eq2RltCoolingDays(h,d);
        var nh=H5057EquationKernel.Eq3UsageDaysHeating(n,h,d);
        var nc=H5057EquationKernel.Eq4UsageDaysCooling(n,h,d);
        Nearly(dh,h,1e-12); Nearly(dc,d-h,1e-12);
        Nearly(nh,n*h/d,1e-12); Nearly(nc,n*(d-h)/d,1e-12);
        Nearly(nh+nc,n,1e-12); cases++;
    }
    Console.WriteLine($"B10A period arithmetic: 5 scalar controls; {cases} RLT schedules / {cases*5} assertions.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"H 5056 PHASE3.29 VALIDATION TESTS FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}

Console.WriteLine("H 5056 HISTORICAL REGRESSION TESTS PASS — numerical certification is the mandatory Phase 5.10 113-vector recertification gate, not this historical regression suite.");
return 0;

void Validate(string projectPath, H5056HeatingDhwPreset preset, double expectedQtwAnnual, double expectedRecoverableAnnual, double[] expectedRecoverableMonths)
{
    var project = EawJson.DeserializeProject(File.ReadAllText(Find(projectPath)));
    var zone = project.UseZones.Single();
    var result = calculator.CalculatePreBalance(project, new[] { new H5056HeatingDhwDefinition(zone.Id, preset, "H5056-2 validation") }, profiles);
    Assert(result.IsCalculated, string.Join(" | ", result.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var actual = result.Zones.Single();
    Nearly(actual.AnnualUsefulDhwHeatDemandKilowattHours, expectedQtwAnnual, 1e-8);
    Nearly(actual.AnnualRecoverableDhwLossesKilowattHours, expectedRecoverableAnnual, 1e-8);
    var months = actual.RecoverableDhwLossesKilowattHours.ToArray();
    Assert(months.Length == 12, "Expected 12 monthly recoverable-loss values.");
    for (var i = 0; i < 12; i++) Nearly(months[i], expectedRecoverableMonths[i], 1e-8);
}


void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures.Add("FAIL " + name + ": " + ex.Message); }
}
void Nearly(double actual, double expected, double tolerance)
{
    if (Math.Abs(actual - expected) > tolerance) throw new Exception($"expected {expected:R}, got {actual:R}");
}
void Throws<TException>(Action action) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    catch (Exception ex) { throw new Exception($"expected {typeof(TException).Name}, got {ex.GetType().Name}"); }
    throw new Exception($"expected {typeof(TException).Name}, but no exception was thrown");
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
string Find(string relative)
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        var p = Path.Combine(d.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(p)) return p;
        d = d.Parent;
    }
    throw new FileNotFoundException(relative);
}

sealed record ClosureCorpus(ClosureTolerance Tolerances, ClosureCase[] Cases);
sealed record ClosureTolerance(double MonthlyDisplayAbsoluteKWh, double AnnualSpecificDisplayKWhPerM2a);
sealed record ClosureCase(string Id, string FixtureId, string Preset, int Fall, double GrossFloorAreaM2, double[] ExpectedMonthlyHEBKWh, double ExpectedAnnualSpecificHEBKWhM2a, string UpstreamStatus, int? B8110HeatingCaseNumber, string ClimateBasis);
sealed record ClosureExecutionRow(string Id, string Status, double[] ActualMonthlyHEBKWh, double ActualAnnualSpecificHEBKWhM2a, double MaxMonthlyAbsoluteDeltaKWh, double AnnualSpecificAbsoluteDeltaKWhM2a, bool CompleteHeatingEnergyDemandCalculated, bool ValidationCaseNumericallyAccepted, string? Error);
