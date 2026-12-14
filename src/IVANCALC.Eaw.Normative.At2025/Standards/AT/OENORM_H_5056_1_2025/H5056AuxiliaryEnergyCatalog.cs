namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056AuxiliaryComponentAge
{
    Before2004,
    From2004,
}

public enum H5056AuxiliaryBurnerFanType
{
    None,
    GasOrOil,
    SolidFuel,
}

public enum H5056AuxiliaryBiomassFeedType
{
    None,
    Screw,
    Blower,
}

public enum H5056HumidifierType
{
    ContactOrTrickle,
    RecirculatingSpray,
    HighPressure,
}

public enum H5056HumidifierControl
{
    UncontrolledOrValveControlled,
    Uncontrolled,
    ValveControlled,
    Cycled,
    SpeedControlled,
}

/// <summary>
/// Source-transcribed H 5056-2 equipment switches required by H 5056-1 section 13.
/// Numeric powers are resolved from Tables 55-60 and the applicable BF/system temperatures;
/// validation outputs are never stored here.
/// </summary>
public sealed record H5056AuxiliaryEnergyInput(
    int SystemUnitCount,
    bool HasHydronicHeatingDistributionPump,
    bool HasFanCoilEmission,
    bool HasHeatingStorageChargingPump,
    bool HasDhwCirculationPump,
    bool HasDhwStorageChargingPump,
    bool HasDhwHeatExchangerChargingPump,
    bool HasOilPump,
    H5056AuxiliaryBurnerFanType BurnerFanType,
    H5056AuxiliaryBiomassFeedType BiomassFeedType,
    H5056AuxiliaryComponentAge ComponentAge,
    bool SourceTranscribed,
    string Source)
{
    // Independently authored burner age; other auxiliary age classes remain unchanged.
    internal H5056AuxiliaryComponentAge? BurnerFanAge { get; init; }
    // Only the guarded REF6E factory sets these. Default keeps ordinary Eq236 fail-closed.
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eSharedBlower"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eSharedBlower")] internal bool SharedBlower { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eHistoricalEq236"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eHistoricalEq236")] internal bool HistoricalEq236 { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6eDistrictDesignRuntime"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6eDistrictDesignRuntime")] internal bool DistrictDesignRuntime { get; init; }
    [global::System.Text.Json.Serialization.JsonPropertyName("Ref6fDistrictHeatingExchangerRatingKw"), global::IVANCALC.Eaw.Core.Serialization.LegacyWireName("Ref6fDistrictHeatingExchangerRatingKw")] internal double? DistrictHeatingExchangerRatingKw { get; init; }
}

/// <summary>H 5056-2 rows used by the ten Phase-3 reference cases.</summary>
public static class H5056AuxiliaryEnergyCatalog
{
    private static readonly IReadOnlyDictionary<H5056HeatingDhwPreset, H5056AuxiliaryEnergyInput> Rows =
        new Dictionary<H5056HeatingDhwPreset, H5056AuxiliaryEnergyInput>
        {

            [H5056HeatingDhwPreset.EfhPelletLowTemperature70_55] = R(1, true, false, false, true, true, false,
                false, H5056AuxiliaryBurnerFanType.SolidFuel, H5056AuxiliaryBiomassFeedType.Screw, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 1, pp.7-9: combined pellet boiler, indirect DHW storage, circulation, burner fan before 2004 and screw feed."),

            [H5056HeatingDhwPreset.EfhWorstCase] = R(1, false, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 4, pp.13-15: non-hydronic old stove plus directly electric DHW storage; no charging or circulation pump."),

            [H5056HeatingDhwPreset.EfhGasCombination70_55] = R(1, true, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.GasOrOil, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 2, pp.9-11: combined gas appliance, burner fan before 2004, no DHW circulation/storage."),

            [H5056HeatingDhwPreset.EfhDistrictHeating70_55] = R(1, true, false, false, true, false, true,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 3, pp.11-13: secondary district heat, DHW circulation, no storage."),

            [H5056HeatingDhwPreset.MfhPelletCondensing70_55] = R(1, true, false, false, true, true, false,
                false, H5056AuxiliaryBurnerFanType.SolidFuel, H5056AuxiliaryBiomassFeedType.Screw, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 12, pp.18-20: modulating pellet-condensing boiler, fan after 2004, screw feed, indirect DHW storage and circulation."),

            [H5056HeatingDhwPreset.MfhDistrictHeating] = R(1, true, false, false, false, false, true,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 13, pp.20-22: secondary district heat, no DHW circulation/storage."),


            [H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler] = R(36, false, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 14, pp.22-24: 36 gas room heaters plus directly electric DHW storage; no hydronic distribution or DHW charging pump."),

            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiary] = R(36, true, false, false, false, true, true,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 17, pp.28-30: tertiary district heat, indirect DHW storage without circulation, conditional storage and exchanger charging pump assumptions (not separately specified in source table).") with { SourceTranscribed = false },

            [H5056HeatingDhwPreset.MfhGasCombinationPost1994] = R(36, true, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 15, pp.24-26: 36 gas combination appliances, explicitly without burner fan, no DHW storage/circulation."),

            [H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler] = R(36, false, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 16, pp.26-28: individual stove plus directly electric DHW storage; no hydronic pumps or boiler auxiliaries."),

            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe] = R(36, true, false, false, true, true, true,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 18, pp.30-32: tertiary two-pipe district heat, indirect DHW storage, circulation, conditional storage and exchanger charging pump assumptions (not separately specified in source table).") with { SourceTranscribed = false },

            [H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999] = R(1, true, false, false, true, true, false,
                false, H5056AuxiliaryBurnerFanType.GasOrOil, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 19, pp.32-34: modulating gas condensing boiler, fan after 2004, indirect DHW storage and circulation."),

            [H5056HeatingDhwPreset.NwgDistrictHeating60_35] = R(1, true, false, false, true, false, true,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 42, pp.43-45: secondary district heat, central DHW circulation, no storage."),

            [H5056HeatingDhwPreset.MfhGasHeatPump] = R(1, true, false, false, false, true, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 20, pp.34-36: central hydronic gas-absorption heat pump, indirect DHW storage without circulation; the printed heat-pump auxiliary-drive row is dash, so no Table-58 heat-pump auxiliary is added."),

            [H5056HeatingDhwPreset.EfhGroundwaterHeatPump] = R(1, true, false, false, false, false, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 45, pp.46-48: water/water groundwater heat pump with standard auxiliary pumps, hydronic distribution, no heating storage; direct-electric DHW storage has no charging pump."),

            [H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler] = R(1, true, false, true, false, true, false,
                false, H5056AuxiliaryBurnerFanType.None, H5056AuxiliaryBiomassFeedType.None, H5056AuxiliaryComponentAge.From2004,
                "H 5056-2 Table 47, pp.49-51: standard heat-pump pumps, hydronic distribution, load-balancing heating storage, indirect DHW storage, no boiler fan and no biomass feed."),

            [H5056HeatingDhwPreset.EfhSolarThermalWoodChip] = R(1, true, false, true, false, false, false,
                false, H5056AuxiliaryBurnerFanType.SolidFuel, H5056AuxiliaryBiomassFeedType.Screw, H5056AuxiliaryComponentAge.Before2004,
                "H 5056-2 Table 49, pp.52-54: hydronic heating distribution, load-balancing heating storage, automatic wood-chip boiler with burner fan before 2004 and screw feed; no DHW circulation/storage. Solar regulation/pump/valves are calculated by Eq.(257), Tables 59-60."),
        };

    public static IReadOnlyCollection<H5056HeatingDhwPreset> RegisteredPresets => Rows.Keys.ToArray();

    public static bool TryResolve(H5056HeatingDhwPreset preset, out H5056AuxiliaryEnergyInput row) => Rows.TryGetValue(preset, out row!);

    public static H5056AuxiliaryEnergyInput Resolve(H5056HeatingDhwPreset preset) =>
        TryResolve(preset, out var row) ? row : throw new InvalidOperationException($"No source-transcribed section-13 row is registered for '{preset}'.");

    private static H5056AuxiliaryEnergyInput R(
        int units,
        bool hydronicPump,
        bool fanCoil,
        bool heatingStoragePump,
        bool dhwCirculation,
        bool dhwStoragePump,
        bool dhwHeatExchangerPump,
        bool oilPump,
        H5056AuxiliaryBurnerFanType fan,
        H5056AuxiliaryBiomassFeedType feed,
        H5056AuxiliaryComponentAge age,
        string source) =>
        new(units, hydronicPump, fanCoil, heatingStoragePump, dhwCirculation, dhwStoragePump, dhwHeatExchangerPump,
            oilPump, fan, feed, age, true, source + " H 5056-1 Eq.(223)-(258), Tables 55-61.");
}
