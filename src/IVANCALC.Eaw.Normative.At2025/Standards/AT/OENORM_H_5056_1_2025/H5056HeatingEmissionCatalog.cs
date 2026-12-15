namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Typed H 5056-2 equipment-to-H 5056-1 Tables 22-24 mapping. The mapped row contains only
/// equipment inputs; no H 5056-2 validation result is stored or read by production calculations.
/// </summary>
public sealed record H5056HeatingEmissionInput(
    H5056RoomControlType RoomControlType,
    H5056EmitterType EmitterType,
    H5056HeatingCostAccountingType HeatingCostAccountingType,
    bool SourceTranscribed,
    string Source);

/// <summary>Project-authored H5056 Tables 22-24 room-emission/control override. Null fields retain the preset row.</summary>
public sealed record H5056HeatingEmissionAuthoringDefinition(
    H5056RoomControlType? RoomControlType = null,
    H5056EmitterType? EmitterType = null,
    H5056HeatingCostAccountingType? HeatingCostAccountingType = null,
    string SourceId = "")
{
    public bool HasOverrides => RoomControlType.HasValue || EmitterType.HasValue || HeatingCostAccountingType.HasValue;

    public H5056HeatingEmissionInput Apply(H5056HeatingEmissionInput source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source with
        {
            RoomControlType = RoomControlType ?? source.RoomControlType,
            EmitterType = EmitterType ?? source.EmitterType,
            HeatingCostAccountingType = HeatingCostAccountingType ?? source.HeatingCostAccountingType,
            Source = source.Source + (string.IsNullOrWhiteSpace(SourceId) ? "; physical authored emission/control override" : $"; {SourceId}")
        };
    }
}

public static class H5056HeatingEmissionCatalog
{
    /// <summary>H 5056-1 Tables 22–24 and Eq. 65. The caller owns the control and accounting
    /// choices for its scenario. This operator has no knowledge of presets or buildings.</summary>
    public static double SpecificLossWattsPerSquareMetre(
        H5056RoomControlType control, H5056EmitterType emitter, H5056HeatingCostAccountingType accounting)
        => H5056NormativeEquationKernel.Eq65SpecificHeatingEmissionLoss(
            H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(control),
            H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(emitter),
            H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre(accounting));

    private static readonly IReadOnlyDictionary<H5056HeatingDhwPreset, H5056HeatingEmissionInput> Rows =
        new Dictionary<H5056HeatingDhwPreset, H5056HeatingEmissionInput>
        {
            [H5056HeatingDhwPreset.EfhPelletLowTemperature70_55] = Row(
                H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 1, pp. 8-9"),
            [H5056HeatingDhwPreset.EfhGasCombination70_55] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 2, p. 10"),
            [H5056HeatingDhwPreset.EfhDistrictHeating70_55] = Row(
                H5056RoomControlType.ManualValves, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 3, p. 12"),
            [H5056HeatingDhwPreset.EfhWorstCase] = Row(
                H5056RoomControlType.NoControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 4, pp. 14-15; room-heater/stove route"),

            [H5056HeatingDhwPreset.MfhPelletCondensing70_55] = Row(
                H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 12, p. 19"),
            [H5056HeatingDhwPreset.MfhDistrictHeating] = Row(
                H5056RoomControlType.ThermostaticValves, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 13, p. 21"),
            [H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler] = Row(
                H5056RoomControlType.NoControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 14, p. 23"),
            [H5056HeatingDhwPreset.MfhGasCombinationPost1994] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 15, p. 25"),
            [H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler] = Row(
                H5056RoomControlType.NoControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 16, p. 27"),
            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiary] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 17, p. 29"),
            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 18, p. 31"),
            [H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 19, p. 33"),
            [H5056HeatingDhwPreset.MfhGasHeatPump] = Row(
                H5056RoomControlType.ElectronicRoomControlWithOptimization, H5056EmitterType.SurfaceHeating,
                "H 5056-2 Table 20, p. 35"),

            [H5056HeatingDhwPreset.NwgDistrictHeating60_35] = Row(
                H5056RoomControlType.ManualValves, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 42, p. 44"),
            [H5056HeatingDhwPreset.EfhGroundwaterHeatPump] = Row(
                H5056RoomControlType.ElectronicRoomControlWithOptimization, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 45, p. 47"),
            [H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler] = Row(
                H5056RoomControlType.ElectronicRoomControlWithOptimization, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 47, p. 50"),
            [H5056HeatingDhwPreset.EfhSolarThermalWoodChip] = Row(
                H5056RoomControlType.ElectronicRoomControlWithOptimization, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 49, p. 53"),

            [H5056HeatingDhwPreset.EfhPvDirectElectric] = NotApplicable("H 5056-2 Table 51, p. 56: RH emission inputs not applicable"),
            [H5056HeatingDhwPreset.EfhPvDirectElectricBattery] = NotApplicable("H 5056-2 Table 52, p. 58: RH emission inputs not applicable"),
            [H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate] = NotApplicable("H 5056-2 Table 53, p. 60: RH emission inputs not applicable"),
            [H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion] = NotApplicable("H 5056-2 10.1.5, p. 61: same direct-electric RH route; emission inputs not applicable"),

            [H5056HeatingDhwPreset.EfhHydrogenFuelCell] = Row(
                H5056RoomControlType.ZoneRoomThermostatWithTimeControl, H5056EmitterType.RadiatorOrIndividualHeater,
                "H 5056-2 Table 58, p. 64"),
        };

    public static IReadOnlyCollection<H5056HeatingDhwPreset> RegisteredPresets => Rows.Keys.ToArray();

    public static H5056HeatingEmissionInput Resolve(H5056HeatingDhwPreset preset) =>
        Rows.TryGetValue(preset, out var row)
            ? row
            : throw new InvalidOperationException($"No source-transcribed H 5056 Tables 22-24 emission row is registered for preset '{preset}'.");

    private static H5056HeatingEmissionInput Row(
        H5056RoomControlType control,
        H5056EmitterType emitter,
        string source) =>
        new(control, emitter, H5056HeatingCostAccountingType.Individual, true,
            $"{source}: individual RH consumption determination/accounting; H 5056-1 Tables 22-24");

    private static H5056HeatingEmissionInput NotApplicable(string source) =>
        new(H5056RoomControlType.NotApplicable, H5056EmitterType.NotApplicable,
            H5056HeatingCostAccountingType.NotApplicable, true, source);
}
