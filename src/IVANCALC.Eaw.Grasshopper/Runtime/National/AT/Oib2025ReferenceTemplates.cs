using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// OIB RL 6 September 2025, section 8: immutable reference-equipment defaults,
/// deliberately SEPARATE from a project's selected generator technology.  The
/// 16 entries are IVANCALC user-selectable GEN technologies, not 16 claimed
/// independent OIB normative reference categories.
/// </summary>
public static class Oib2025ReferenceTemplates
{
    public const string Source = "OIB RL 6 September 2025, section 8.1 / OIB-330.6-138/25";
    public sealed record Scenario(
        string ProjectGeneratorPreset,
        string OibGeneratorFamily,
        string OibReferenceGeneration,
        string OibSection,
        string Emitter,
        string Controller,
        double FlowCelsius,
        double ReturnCelsius,
        string Distribution,
        string DhwDistribution,
        string DhwStorage,
        string SpaceHeatingStorage,
        bool GeneratorSection82Verified,
        string Provenance)
    {
        public H5056HeatingEmissionAuthoringDefinition EmissionAuthoring =>
            new(Emitter == "SURFACE_HEATING" ? H5056RoomControlType.ElectronicRoomControlWithOptimization
                  : H5056RoomControlType.ZoneRoomThermostatWithTimeControl,
                Emitter == "SURFACE_HEATING" ? H5056EmitterType.SurfaceHeating
                  : H5056EmitterType.RadiatorOrIndividualHeater,
                SourceId: Source + " / emission and control");

        /// <summary>OIB §8.1 explicitly qualifies the diameter-related pipe
        /// insulation ratios as "vor 2025". Do not silently impose them when
        /// no installation year has been identified. Null retains actual/provider
        /// insulation data under the introductory section-8 inheritance rule.</summary>
        public H5056HeatingDistributionAuthoringDefinition DistributionAuthoring => DistributionForYear(null);

        public H5056HeatingDistributionAuthoringDefinition DistributionForYear(int? installationYear)
        {
            var usePre2025Ratio = installationYear.HasValue && installationYear.Value < 2025;
            return new H5056HeatingDistributionAuthoringDefinition(
                DistributionLocation: H5056PipeLocation.Unconditioned,
                RiserLocation: H5056PipeLocation.Conditioned,
                DistributionInsulation: usePre2025Ratio ? H5056PipeInsulationRatio.ThreeThirds : null,
                RiserInsulation: usePre2025Ratio ? H5056PipeInsulationRatio.ThreeThirds : null,
                BranchInsulation: usePre2025Ratio ? H5056PipeInsulationRatio.OneThird : null,
                DistributionFittingsInsulated: true,
                RiserFittingsInsulated: true,
                BranchFittingsInsulated: true,
                SharedTwoPipeDistribution: false,
                SourceId: Source + (usePre2025Ratio ? " / pre-2025 pipe insulation ratios" : " / pipe topology; insulation ratio inherited without pre-2025 proof"),
                DesignFlowTemperatureCelsius: FlowCelsius,
                DesignReturnTemperatureCelsius: ReturnCelsius);
        }
    }

    private static readonly IReadOnlyDictionary<string, (string Family, string Reference, string Clause, bool Verified)> Families =
        new Dictionary<string, (string, string, string, bool)>(StringComparer.Ordinal)
        {
            ["DISTRICT_HEATING"] = ("DISTRICT", "Insulated, automatically controlled district heat exchanger", "8.2.5", true),
            ["DIRECT_ELECTRIC"] = ("ELECTRIC", "Reference air/water heat pump for electric-direct EEB benchmark, not the installed direct electric generator", "8.3", true),
            ["AIR_WATER_HEAT_PUMP"] = ("HEAT_PUMP", "Air/water heat pump; reference thermodynamic quality factor f0=0.36", "8.2.6", true),
            ["GROUNDWATER_HEAT_PUMP"] = ("HEAT_PUMP", "Reference air/water heat pump; actual groundwater heat pump unchanged", "8.2.9", true),
            ["GAS_HEAT_PUMP"] = ("HEAT_PUMP", "Gas heat pump (technology-specific reference)", "8.2.11", true),
            ["GAS_CONDENSING_BOILER"] = ("GAS", "Modulating gas condensing boiler", "8.2.3", true),
            ["GAS_STANDARD_BOILER"] = ("GAS", "Modulating gas condensing boiler (reference); actual standard boiler retained", "8.2.3", true),
            ["GAS_LOW_TEMPERATURE_BOILER"] = ("GAS", "Modulating gas condensing boiler (reference); actual low-temperature boiler retained", "8.2.3", true),
            ["GAS_COMBINATION_BOILER"] = ("GAS", "Modulating gas condensing boiler (reference); actual combination boiler retained", "8.2.3", true),
            ["OIL_CONDENSING_BOILER"] = ("OIL", "Modulating oil condensing boiler", "8.2.2", true),
            ["OIL_STANDARD_BOILER"] = ("OIL", "Modulating oil condensing boiler (reference); actual standard boiler retained", "8.2.2", true),
            ["OIL_LOW_TEMPERATURE_BOILER"] = ("OIL", "Modulating oil condensing boiler (reference); actual low-temperature boiler retained", "8.2.2", true),
            ["LOG_WOOD_BOILER"] = ("BIOMASS", "Reference modulating pellet boiler; actual hand-fed log boiler retained", "8.2.4", true),
            ["PELLET_BOILER"] = ("BIOMASS", "Reference modulating pellet boiler", "8.2.4", true),
            ["PELLET_CONDENSING_BOILER"] = ("BIOMASS", "Reference modulating pellet boiler; actual pellet-condensing generator retained", "8.2.4", true),
            ["WOOD_CHIP_BOILER"] = ("BIOMASS", "Reference modulating pellet boiler; actual wood-chip generator retained", "8.2.4", true),
        };

    /// <summary>
    /// OIB 2025 sections 8.1–8.3 verified against OIB-330.6-138/25 pp.15-19.
    /// This is PRIMARY-SOURCE VERIFICATION, never H5056 numerical acceptance.
    /// Installed generator identity must remain distinct from OIB reference generation.
    /// </summary>
    public static Scenario Resolve(string presetId, int buildingCategory)
    {
        var id = SystemPresetCatalog.Normalize(presetId);
        if (!Families.TryGetValue(id, out var family))
            throw new ArgumentOutOfRangeException(nameof(presetId), $"Unknown OIB reference preset '{presetId}'.");
        if (buildingCategory is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(buildingCategory), "OIB §8.1 reference scope requires building category 1..12.");
        // OIB §8.1 differentiates heat pumps from all other central generators.
        // Electric-direct §8.3 uses the heat-pump-based REFERENCE benchmark;
        // the installed project generator stays direct electric and is NOT changed here.
        var heatPump = family.Family is "HEAT_PUMP" or "ELECTRIC";
        var flow = heatPump ? 40d : buildingCategory == 1 ? 55d : 60d;
        var ret = heatPump ? 30d : buildingCategory == 1 ? 45d : 35d;
        var emitter = heatPump ? "SURFACE_HEATING" : "RADIATOR";
        return new Scenario(id, family.Family, family.Reference, family.Clause,
            emitter,
            heatPump ? "ELECTRONIC_ROOM_CONTROL_WITH_OPTIMIZATION" : "ZONE_ROOM_THERMOSTAT_WITH_TIME_CONTROL",
            flow, ret,
            "Distribution: unconditioned; risers: conditioned; insulated fittings; branches: conditioned plastic; diameter-based insulation ratios ONLY where the OIB 'vor 2025' qualifier applies; otherwise inherit project specification; OIB §8.1",
            "DHW: two-handle taps; branch/circulation according to building category and H5056 calculation",
            "DHW store: indirect, insulated connections, unconditioned position; family-specific OIB §8.2 verified, H5056-2 numerical gate pending",
            "Space-heating storage: technology dependent (OIB 2025 §8.2 verified; H5056 numerical gate pending)",
            family.Verified,
            Source + "; OIB §8.2 primary source verified; H5056-2 numerical calculation NOT certified");
    }

    public static IReadOnlyList<Scenario> All(int buildingCategory) =>
        SystemPresetCatalog.HeatingIds.OrderBy(x => x, StringComparer.Ordinal).Select(x => Resolve(x, buildingCategory)).ToArray();
}
