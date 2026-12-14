namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>H 5056-1:2025 Table 22 room-emission/control rows.</summary>
public enum H5056RoomControlType
{
    ElectronicRoomControlWithOptimization,
    PiControllerWithThermostat,
    ZoneRoomThermostatWithTimeControl,
    ThermostaticValves,
    ManualValves,
    NoControl,
    NotApplicable,
}

/// <summary>H 5056-1:2025 Table 23 emitter categories.</summary>
public enum H5056EmitterType
{
    FanCoil,
    RadiatorOrIndividualHeater,
    SurfaceHeating,
    NotApplicable,
}

/// <summary>H 5056-1:2025 Table 24 heating-consumption determination rows.</summary>
public enum H5056HeatingCostAccountingType
{
    Individual,
    FlatRate,
    NotApplicable,
}

public enum H5056PipeInsulationClass
{
    DoubleInsulated,
    StandardInsulated,
    WeaklyInsulated,
    Uninsulated,
}

public sealed record H5056ReferenceBoilerCoefficients(double A, double B, double C, double D, double E, double F, string Source);

/// <summary>Physical table/default inputs used instead of percentage system-loss shortcuts.</summary>
public sealed record H5056ExactSystemInputs(
    H5056RoomControlType RoomControlType,
    H5056EmitterType EmitterType,
    H5056HeatingCostAccountingType HeatingCostAccountingType,
    H5056PipeInsulationClass HeatingPipeInsulation,
    H5056PipeInsulationClass DhwPipeInsulation,
    double HeatingDistributionLengthPerGrossFloorArea,
    double HeatingRiserLengthPerGrossFloorArea,
    double DhwDistributionLengthPerGrossFloorArea,
    double DhwRiserLengthPerGrossFloorArea,
    double DhwOperatingHoursPerUsageDay,
    double UnconditionedRoomTemperatureCelsius,
    bool HeatingDistributionConditioned,
    bool DhwDistributionConditioned,
    H5056ReferenceBoilerCoefficients? ReferenceBoilerCoefficients,
    bool ExactTableRowsClosed,
    string SourceNote);

/// <summary>Central transcription of the H 5056-1:2025/OIB-RL6:2025 default rows used by the solver.</summary>
public static class H5056ExactDefaultCatalog
{
    public static double RoomControlLossWattsPerSquareMetre(H5056RoomControlType type) => type switch
    {
        H5056RoomControlType.ElectronicRoomControlWithOptimization => 0.38,
        H5056RoomControlType.PiControllerWithThermostat => 0.58,
        H5056RoomControlType.ZoneRoomThermostatWithTimeControl => 0.88,
        H5056RoomControlType.ThermostaticValves => 1.25,
        H5056RoomControlType.ManualValves => 1.83,
        H5056RoomControlType.NoControl => 2.91,
        H5056RoomControlType.NotApplicable => 0.0,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double EmitterLossWattsPerSquareMetre(H5056EmitterType type) => type switch
    {
        H5056EmitterType.FanCoil => 0.125,
        H5056EmitterType.RadiatorOrIndividualHeater => 0.250,
        H5056EmitterType.SurfaceHeating => 0.500,
        H5056EmitterType.NotApplicable => 0.0,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };


    public static double HeatingCostAccountingLossWattsPerSquareMetre(H5056HeatingCostAccountingType type) => type switch
    {
        H5056HeatingCostAccountingType.Individual => 0.00,
        H5056HeatingCostAccountingType.FlatRate => 2.30,
        H5056HeatingCostAccountingType.NotApplicable => 0.00,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    /// <summary>
    /// Updated 2025 pipe-emission rows used by the registered validation topologies. Values are
    /// expressed as W/(m K); uninsulated branch lines use the separate W/m Table-10/11 route.
    /// </summary>
    public static double PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationClass type) => type switch
    {
        H5056PipeInsulationClass.DoubleInsulated => 0.20,
        H5056PipeInsulationClass.StandardInsulated => 0.30,
        H5056PipeInsulationClass.WeaklyInsulated => 0.45,
        H5056PipeInsulationClass.Uninsulated => 0.80,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double DhwBranchPipeHeatEmissionWattsPerMetre(string material) =>
        string.Equals(material, "Plastic", StringComparison.OrdinalIgnoreCase) ? 1.80 : 2.42;

    public static H5056ReferenceBoilerCoefficients ReferenceBoiler(H5056EnergyCarrier carrier) => carrier switch
    {
        H5056EnergyCarrier.LogWood =>
            new(71.30, 7.70, 69.30, 7.70, 3.80, 0.80, "OIB-Richtlinie 6:2025 section 8 — manually fed solid-fuel reference boiler"),
        H5056EnergyCarrier.Biomass or H5056EnergyCarrier.WoodChips =>
            new(87.20, 1.00, 85.70, 1.00, 1.80, 0.50, "OIB-Richtlinie 6:2025 section 8 — automatically fed solid biogenic reference boiler"),
        H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Hydrogen =>
            new(100.00, 1.00, 106.70, 1.00, 1.20, 0.50, "OIB-Richtlinie 6:2025 section 8 — gaseous-fuel reference boiler"),
        H5056EnergyCarrier.HeatingOil => new(95.40, 1.00, 101.20, 1.00, 1.20, 0.50, "OIB-Richtlinie 6:2025 section 8 — liquid-fuel reference boiler"),
        _ => throw new InvalidOperationException($"EAW-H5056-REFERENCE-FUEL: no single OIB reference boiler row for {carrier}."),
    };

    public static H5056ExactSystemInputs Resolve(H5056PresetMetadata metadata, H5056SystemDefaultSet defaults, H5056HeatingEmissionInput? declaredEmission = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(defaults);
        var emission = declaredEmission ?? H5056HeatingEmissionCatalog.Resolve(metadata.Preset);
        var decentralized = metadata.GeneratorKind is H5056GeneratorKind.RoomHeater or H5056GeneratorKind.IndividualStove;
        var twoPipe = metadata.Features.HasFlag(H5056SystemFeature.TwoPipe);
        var nonResidential = metadata.IntendedUsageGroup == IVANCALC.Eaw.Core.Model.UsageProfileGroup.NonResidential;
        var insulation = defaults.HeatingReturnTemperatureCelsius <= 35.0 ? H5056PipeInsulationClass.DoubleInsulated : H5056PipeInsulationClass.StandardInsulated;
        var dist = decentralized ? 0.0 : 0.05;
        var riser = decentralized ? 0.0 : (twoPipe ? 0.08 : 0.05);
        return new H5056ExactSystemInputs(
            emission.RoomControlType, emission.EmitterType, emission.HeatingCostAccountingType, insulation, insulation,
            dist, riser, dist, riser,
            nonResidential ? 14.0 : 24.0, 13.0,
            defaults.UsesConditionedHeatingDistribution,
            defaults.UsesConditionedDhwStorage,
            (metadata.GeneratorKind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler) && metadata.EnergyCarrier != H5056EnergyCarrier.Mixed
                ? ReferenceBoiler(metadata.EnergyCarrier) : null,
            metadata.PreBalanceInputTranscribed && metadata.FullSystemInputTranscribed && defaults.SourceInputsClosed && emission.SourceTranscribed,
            $"H 5056-1:2025 Tables 10/11/22/23/24/27/28/41/42 and OIB-RL6:2025 reference-equipment rows are represented by typed physical inputs. Heating emission row: {emission.Source}. The row is source-closed only when the complete validation topology/default set is independently transcribed; inferred line lengths never promote closure." );
    }

}
