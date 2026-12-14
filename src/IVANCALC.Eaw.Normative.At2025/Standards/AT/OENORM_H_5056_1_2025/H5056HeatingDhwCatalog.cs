using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// H 5056-2:2025 equipment register and the H 5056-1 physical inputs that have been independently
/// transcribed for executable defaults. The register is exhaustive with respect to the equipment
/// configurations in H 5056-2 sections 4 to 11; numeric readiness is tracked separately.
/// </summary>
public static class H5056HeatingDhwCatalog
{
    public const double DhwEmissionControlLossWattsPerSquareMetre = 0.083; // H 5056-1 Table 4: two-handle fittings.
    public const double IndividualDhwAccountingLossWattsPerSquareMetre = 0.0; // H 5056-1 Table 5: individual accounting.
    public const double SteelBranchPipeHeatEmissionWattsPerMetre = 2.42;

    public static IReadOnlyList<H5056PresetMetadata> All { get; } = BuildAll();

    public static H5056PresetMetadata Metadata(H5056HeatingDhwPreset preset) =>
        All.Single(x => x.Preset == preset);

    /// <summary>
    /// Returns the pre-balance parameters only where the H 5056-2 equipment inputs required for
    /// equation (21) have been independently transcribed. This fail-closed boundary prevents a
    /// physically similar validation configuration from silently borrowing another system's defaults.
    /// </summary>
    public static H5056PresetParameters Resolve(H5056HeatingDhwPreset preset)
    {
        var metadata = Metadata(preset);
        if (metadata.PreBalanceParameters is null)
            throw new InvalidOperationException(
                $"H 5056-2 input transcription for '{metadata.DisplayName}' is registered but not yet numerically closed for the equation-(21) pre-balance. Source: {metadata.NormativeSource}.");
        return metadata.PreBalanceParameters;
    }

    public static bool TryResolve(H5056HeatingDhwPreset preset, out H5056PresetParameters? parameters)
    {
        parameters = Metadata(preset).PreBalanceParameters;
        return parameters is not null;
    }

    /// <summary>
    /// Phase 5.1 deliberately has no generalized calculation resolver. A preset may execute the
    /// pre-balance only through an independently transcribed H5056DhwLossCatalog row or through
    /// explicit PreBalanceParameters returned by Resolve/TryResolve.
    /// </summary>
    public static bool HasCanonicalPreBalanceRoute(H5056HeatingDhwPreset preset) =>
        H5056DhwLossCatalog.TryResolve(preset, out _) || TryResolve(preset, out _);

    private static IReadOnlyList<H5056PresetMetadata> BuildAll()
    {
        var efh = new UsageProfileId("WG_1_2");
        var mfh = new UsageProfileId("WG_10_PLUS");
        var office = new UsageProfileId("OFFICE");

        H5056PresetParameters Pre(
            H5056HeatingDhwPreset preset, string name, string source, UsageProfileGroup group, UsageProfileId profile,
            double dhwTemp, double hours, double branchFactor, string insulation, double branchQ, double pipeQ,
            double distFactor, double riserFactor, double equivalentFactor, bool conditioned) =>
            new(preset, name, source, group, profile, dhwTemp, hours, branchFactor, insulation, branchQ, pipeQ,
                distFactor, riserFactor, equivalentFactor, conditioned);

        H5056PresetMetadata M(
            H5056HeatingDhwPreset preset, string name, string source, UsageProfileGroup group, UsageProfileId profile,
            H5056GeneratorKind generator, H5056EnergyCarrier carrier, H5056SystemFeature features,
            H5056PresetParameters? pre = null, string validationScope = "Registered; full numeric acceptance pending") =>
            new(preset, name, source, group, profile, generator, carrier, features, pre,
                pre is not null, false, false, validationScope);

        return new H5056PresetMetadata[]
        {
            M(H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,
                "Pellet low-temperature boiler, 70/55 °C — EFH", "ÖNORM H 5056-2:2025-10, 4.1.2, Ausstattung 1",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.Boiler, H5056EnergyCarrier.Biomass,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration | H5056SystemFeature.DhwStorage,
                Pre(H5056HeatingDhwPreset.EfhPelletLowTemperature70_55, "Pellet low-temperature boiler, 70/55 °C — EFH", "ÖNORM H 5056-2:2025-10, 4.1.2, Ausstattung 1",
                    UsageProfileGroup.Residential, efh, 55.0, 24.0, 0.20, "1/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.45, 0.05, 0.05, 1.13, true),
                "Equation (8)/(21) accepted in alpha.3; full HEB acceptance is a Stage-3 hardening target."),

            M(H5056HeatingDhwPreset.EfhGasCombination70_55,
                "Gas combination appliance, 70/55 °C — EFH", "ÖNORM H 5056-2:2025-10, 4.1.3, Ausstattung 2",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.CombinationBoiler, H5056EnergyCarrier.NaturalGas,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.EfhDistrictHeating70_55,
                "District heating, 70/55 °C — EFH", "ÖNORM H 5056-2:2025-10, 4.1.4, Ausstattung 3",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.EfhWorstCase,
                "Worst-case equipment — EFH", "ÖNORM H 5056-2:2025-10, 4.1.5, Ausstattung 4",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.Boiler, H5056EnergyCarrier.Mixed,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating),

            M(H5056HeatingDhwPreset.MfhPelletCondensing70_55,
                "Pellet condensing boiler, 70/55 °C — MFH", "ÖNORM H 5056-2:2025-10, 5.1.2, Ausstattung 1",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.CondensingBoiler, H5056EnergyCarrier.Biomass,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration,
                Pre(H5056HeatingDhwPreset.MfhPelletCondensing70_55, "Pellet condensing boiler, 70/55 °C — MFH", "ÖNORM H 5056-2:2025-10, 5.1.2, Ausstattung 1",
                    UsageProfileGroup.Residential, mfh, 60.0, 24.0, 0.20, "2/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.30, 0.0, 0.0, 1.20, false),
                "Equation (8)/(21) accepted in alpha.3; full HEB acceptance is a Stage-3 hardening target."),

            M(H5056HeatingDhwPreset.MfhDistrictHeating,
                "District heating — MFH", "ÖNORM H 5056-2:2025-10, 5.1.3, Ausstattung 2",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler,
                "Gas room heater + electric DHW boiler — MFH", "ÖNORM H 5056-2:2025-10, 5.1.4, Ausstattung 3",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.RoomHeater, H5056EnergyCarrier.Mixed,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating),

            M(H5056HeatingDhwPreset.MfhGasCombinationPost1994,
                "Gas combination appliance after 1994 — MFH", "ÖNORM H 5056-2:2025-10, 5.1.5, Ausstattung 4",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.CombinationBoiler, H5056EnergyCarrier.NaturalGas,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler,
                "Individual stove before 1985 + electric DHW boiler — MFH", "ÖNORM H 5056-2:2025-10, 5.1.6, Ausstattung 5",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.IndividualStove, H5056EnergyCarrier.Mixed,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating),

            M(H5056HeatingDhwPreset.MfhDistrictHeatingTertiary,
                "District heating, tertiary — MFH", "ÖNORM H 5056-2:2025-10, 5.1.7, Ausstattung 6",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating),

            M(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,
                "District heating, tertiary two-pipe — MFH", "ÖNORM H 5056-2:2025-10, 5.1.8, Ausstattung 7",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.TwoPipe),

            M(H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999,
                "Improved condensing boiler after 1999 — MFH", "ÖNORM H 5056-2:2025-10, 5.1.9, Ausstattung 8",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.CondensingBoiler, H5056EnergyCarrier.NaturalGas,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.MfhGasHeatPump,
                "Gas heat pump — MFH", "ÖNORM H 5056-2:2025-10, 5.1.10, Table 20",
                UsageProfileGroup.Residential, mfh, H5056GeneratorKind.GasHeatPump, H5056EnergyCarrier.NaturalGas,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.HeatPump | H5056SystemFeature.CombinedGeneration | H5056SystemFeature.DhwStorage,
                Pre(H5056HeatingDhwPreset.MfhGasHeatPump, "Gas heat pump — MFH", "ÖNORM H 5056-2:2025-10, Table 20",
                    UsageProfileGroup.Residential, mfh, 55.0, 24.0, 0.20, "3/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.20, 0.05, 0.05, 1.35, true),
                "Historical Phase 3.29 gas-absorption generation/carrier transcription retained as pre-repair evidence; Phase 5 numerical re-certification pending."),

            M(H5056HeatingDhwPreset.NwgDistrictHeating60_35,
                "District heating, 60/35 °C — NWG", "ÖNORM H 5056-2:2025-10, 6.1.2, Ausstattung 1",
                UsageProfileGroup.NonResidential, office, H5056GeneratorKind.DistrictHeating, H5056EnergyCarrier.DistrictHeat,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration,
                Pre(H5056HeatingDhwPreset.NwgDistrictHeating60_35, "District heating, 60/35 °C — NWG", "ÖNORM H 5056-2:2025-10, 6.1.2, Ausstattung 1",
                    UsageProfileGroup.NonResidential, office, 60.0, 14.0, 0.06, "3/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.20, 0.05, 0.05, 1.35, true),
                "Equation (8)/(21) accepted in alpha.3; full HEB acceptance is a Stage-3 hardening target."),

            M(H5056HeatingDhwPreset.EfhGroundwaterHeatPump,
                "Water/water heat pump (groundwater) — EFH", "ÖNORM H 5056-2:2025-10, 7.1.2, Table 45",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.HeatPump, H5056EnergyCarrier.Electricity,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.HeatPump | H5056SystemFeature.DhwStorage,
                Pre(H5056HeatingDhwPreset.EfhGroundwaterHeatPump, "Water/water heat pump (groundwater) — EFH", "ÖNORM H 5056-2:2025-10, Table 45",
                    UsageProfileGroup.Residential, efh, 55.0, 24.0, 0.20, "2/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.30, 0.05, 0.05, 1.20, true),
                "Historical Phase 3.29 Table 41-45 groundwater route retained as pre-repair evidence; Phase 5 heat-pump numerical re-certification pending."),

            M(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,
                "Bivalent-alternative heat pump + logwood boiler — EFH", "ÖNORM H 5056-2:2025-10, 8.1.2, Table 47",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.BivalentHeatPump, H5056EnergyCarrier.Mixed,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.HeatPump | H5056SystemFeature.Bivalent | H5056SystemFeature.CombinedGeneration | H5056SystemFeature.HeatingStorage | H5056SystemFeature.DhwStorage,
                Pre(H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler, "Bivalent-alternative heat pump + logwood boiler — EFH", "ÖNORM H 5056-2:2025-10, Table 47",
                    UsageProfileGroup.Residential, efh, 55.0, 24.0, 0.20, "3/3", SteelBranchPipeHeatEmissionWattsPerMetre, 0.20, 0.05, 0.05, 1.35, true),
                "Historical Phase 3.29 Table 41-45 / Eq.(146)-(151) bivalent route retained as pre-repair evidence; Phase 5 heat-pump/bivalence re-certification pending."),

            M(H5056HeatingDhwPreset.EfhSolarThermalWoodChip,
                "Solar thermal + wood-chip heating — EFH", "ÖNORM H 5056-2:2025-10, 9.1.2, Tabelle 49",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.Boiler, H5056EnergyCarrier.WoodChips,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.SolarThermal |
                H5056SystemFeature.HeatingStorage | H5056SystemFeature.CombinedGeneration),

            M(H5056HeatingDhwPreset.EfhPvDirectElectric,
                "PV + direct electric heating — EFH", "ÖNORM H 5056-2:2025-10, 10.1.2",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.Photovoltaics | H5056SystemFeature.DhwStorage),

            M(H5056HeatingDhwPreset.EfhPvDirectElectricBattery,
                "PV + direct electric heating + electrical storage — EFH", "ÖNORM H 5056-2:2025-10, 10.1.3",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.Photovoltaics | H5056SystemFeature.ElectricalStorage | H5056SystemFeature.DhwStorage),

            M(H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate,
                "PV + direct electric + storage + Solargebot — EFH", "ÖNORM H 5056-2:2025-10, 10.1.4",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.Photovoltaics | H5056SystemFeature.ElectricalStorage | H5056SystemFeature.DhwStorage),

            M(H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion,
                "PV + direct electric + storage + Solargebot + monthly factors — EFH", "ÖNORM H 5056-2:2025-10, 10.1.5",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.DirectElectric, H5056EnergyCarrier.Electricity,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.Photovoltaics | H5056SystemFeature.ElectricalStorage | H5056SystemFeature.DhwStorage),

            M(H5056HeatingDhwPreset.EfhHydrogenFuelCell,
                "Hydrogen fuel cell — EFH", "ÖNORM H 5056-2:2025-10, 11.1.2",
                UsageProfileGroup.Residential, efh, H5056GeneratorKind.FuelCell, H5056EnergyCarrier.Hydrogen,
                H5056SystemFeature.DomesticHotWater | H5056SystemFeature.SpaceHeating | H5056SystemFeature.CombinedGeneration | H5056SystemFeature.Chp),
        };
    }
}

public sealed record H5056PresetMetadata(
    H5056HeatingDhwPreset Preset,
    string DisplayName,
    string NormativeSource,
    UsageProfileGroup IntendedUsageGroup,
    UsageProfileId IntendedUsageProfileId,
    H5056GeneratorKind GeneratorKind,
    H5056EnergyCarrier EnergyCarrier,
    H5056SystemFeature Features,
    H5056PresetParameters? PreBalanceParameters,
    bool PreBalanceInputTranscribed,
    bool FullSystemInputTranscribed,
    bool H5056_2NumericallyAccepted,
    string ValidationScope)
{
    /// <summary>
    /// Full-route readiness is monotonic and independent from the historical per-field booleans above.
    /// Phase 5.1 never promotes a full H 5056 preset beyond TypedContractComplete because numerical
    /// repair/re-certification starts in Phase 5.2.
    /// </summary>
    [global::System.Text.Json.Serialization.JsonPropertyName("Phase53ConventionalGeneratorSemantics"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Phase53ConventionalGeneratorSemantics")] public IReadOnlyList<H5056ConventionalGeneratorFinding> ConventionalGeneratorSourceSemantics =>
        H5056ConventionalGeneratorSourceSemantics.ForPreset(Preset);

    [global::System.Text.Json.Serialization.JsonPropertyName("Phase510OpenFindings"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Phase510OpenFindings")] private string[] RecertificationOpenFindings
    {
        get
        {
            var findings = H5056ConventionalGeneratorSourceSemantics.OpenFindingIdsForPreset(Preset)
                .Concat(H5056HeatPumpSourceSemantics.OpenFindingIdsForPreset(Preset))
                .Concat(H5056SolarThermalSourceSemantics.OpenFindingIdsForPreset(Preset))
                .Concat(H5056ChpSourceSemantics.OpenFindingIdsForPreset(Preset))
                .ToList();
            if (Preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery or
                          H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion)
                findings.AddRange(new[] { "AUD-H5056-034", "AUD-H5056-035", "AUD-H5056-036" });
            return findings.Distinct(StringComparer.Ordinal).ToArray();
        }
    }

    public H5056SourceReadiness Readiness
    {
        get
        {
            var findings = RecertificationOpenFindings;
            var executionAllowed = (PreBalanceParameters is not null || H5056DhwLossCatalog.TryResolve(Preset, out _))
                && H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(Preset)
                && H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(Preset)
                && H5056SolarThermalSourceSemantics.ProductionExecutionAllowedForPreset(Preset)
                && H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(Preset);
            return H5056SourceReadiness.FinalSourceRecertification(executionAllowed, findings.Length == 0, findings);
        }
    }

}

public sealed record H5056PresetParameters(
    H5056HeatingDhwPreset Preset,
    string DisplayName,
    string NormativeSource,
    UsageProfileGroup IntendedUsageGroup,
    UsageProfileId IntendedUsageProfileId,
    double DhwMeanTemperatureCelsius,
    double DhwOperatingHoursPerUsageDay,
    double BranchLengthPerReferenceFloorArea,
    string PipeInsulationClass,
    double BranchPipeHeatEmissionWattsPerMetre,
    double PipeHeatEmissionWattsPerMetreKelvin,
    double ConditionedDistributionLengthPerReferenceFloorArea,
    double ConditionedRiserLengthPerReferenceFloorArea,
    double ConditionedPipeEquivalentLengthFactor,
    bool HasConditionedDistributionAndRiser);
