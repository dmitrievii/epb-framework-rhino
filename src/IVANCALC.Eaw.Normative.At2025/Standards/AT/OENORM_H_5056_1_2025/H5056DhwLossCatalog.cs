namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056DhwFittingType
{
    TwoHandle,
    SingleLever,
    Thermostatic,
}

public enum H5056DhwAccountingType
{
    Individual,
    FlatRate,
}

public enum H5056DhwBranchMaterial
{
    SteelOrUnknown,
    Copper,
    Plastic,
}

public enum H5056DhwStorageType
{
    None,
    IndirectPost1994,
    DirectElectricPost1994,
    DirectElectric1989To1993,
    DirectElectricPre1989,
    MultipleSmallElectric,
    DirectGasPost1994,
    DirectGas1985To1993,
    DirectGasPre1985,
    IndirectHeatPumpPost1994,
}

public enum H5056DhwUsageCategory
{
    ResidentialHospitalityHospitalCare,
    OfficeRestaurantEducationRetail,
    SportsEventInsideReferenceArea,
    SportsEventOutsideReferenceArea,
}

/// <summary>
/// Source-transcribed H 5056-2 domestic-hot-water topology used with H 5056-1 Eq. (28)-(36)
/// and Tables 4-17. Per-system BGF is explicit for decentralised multi-unit examples.
/// </summary>
public sealed record H5056DhwLossInput(
    H5056DhwFittingType FittingType,
    H5056DhwAccountingType AccountingType,
    H5056PipeLocation DistributionLocation,
    H5056PipeInsulationRatio DistributionInsulation,
    bool DistributionFittingsInsulated,
    H5056PipeLocation RiserLocation,
    H5056PipeInsulationRatio RiserInsulation,
    bool RiserFittingsInsulated,
    bool HasCirculation,
    H5056DhwBranchMaterial BranchMaterial,
    H5056DhwUsageCategory UsageCategory,
    H5056DhwStorageType StorageType,
    bool StorageHasElectricImmersionHeater,
    bool StorageHasSolarRegister,
    bool StorageConnectionsInsulated,
    H5056PipeLocation StorageLocation,
    int SystemUnitCount,
    double? GrossFloorAreaPerSystemSquareMetres,
    bool SingleFamilyHouse,
    bool SourceTranscribed,
    string Source,
    bool DistributionAndRiserApplicable = true)
{
    /// <summary>Explicit project inputs that have passed physical topology validation are
    /// source-closed without falsely claiming an unchanged H5056-2 validation fixture.</summary>
    public bool ProjectDeclaredAndValidated { get; init; }
    // Nullable actual-project dimensions. Null invokes the normative length/volume calculation.
    public double? DistributionLengthMetres { get; init; }
    public double? RiserLengthMetres { get; init; }
    public double? BranchLengthMetres { get; init; }
    public double? CirculationDistributionLengthMetres { get; init; }
    public double? CirculationRiserLengthMetres { get; init; }
    public double? StorageVolumeLitres { get; init; }
    // REF5S explicit non-admitted local storage and charging-pump ownership.
    public int? LocalStorageUnitCount { get; init; }
}

public enum H5056DhwGeneratorConnection
{
    SharedHeatingGenerator,
    IndependentDirectElectric,
}

/// <summary>A single physical DHW service with explicit equipment owner and H5056-1
/// Tables 4-17 inputs. A supported joint heat pump is NOT a second generator.</summary>
public sealed record H5056DhwPhysicalTopology(
    H5056DhwLossInput LossInput,
    H5056DhwGeneratorConnection GeneratorConnection,
    string GeneratorPhysicalId,
    string SourceId)
{
    public H5056DhwPhysicalTopology Validate()
    {
        ArgumentNullException.ThrowIfNull(LossInput);
        if (string.IsNullOrWhiteSpace(GeneratorPhysicalId) || string.IsNullOrWhiteSpace(SourceId))
            throw new InvalidOperationException("EAW-H5056-DHW-OWNER-001: DHW generator physical ID and provenance are required.");
        if (LossInput.SystemUnitCount < 1)
            throw new InvalidOperationException("EAW-H5056-DHW-UNITS-001: DHW system count must be positive.");
        foreach (var value in new[] { LossInput.DistributionLengthMetres, LossInput.RiserLengthMetres,
                     LossInput.BranchLengthMetres, LossInput.CirculationDistributionLengthMetres,
                     LossInput.CirculationRiserLengthMetres, LossInput.StorageVolumeLitres })
            if (value.HasValue && (!double.IsFinite(value.Value) || value.Value < 0))
                throw new InvalidOperationException("EAW-H5056-DHW-DIM-001: actual pipe lengths and storage volume must be finite and nonnegative.");
        if (!LossInput.HasCirculation &&
            (LossInput.CirculationDistributionLengthMetres is > 0 || LossInput.CirculationRiserLengthMetres is > 0))
            throw new InvalidOperationException("EAW-H5056-DHW-CIRC-001: circulation pipe lengths require an installed circulation circuit.");
        if (LossInput.StorageType == H5056DhwStorageType.None && LossInput.StorageVolumeLitres is > 0)
            throw new InvalidOperationException("EAW-H5056-DHW-STORAGE-001: no DHW storage may have a nonzero storage volume.");
        return this;
    }
}


/// <summary>H 5056-1:2025 Tables 4-17 and H 5056-2 topology rows for the ten Phase-3 reference cases.</summary>
public static class H5056DhwLossCatalog
{
    /// <summary>Table 2 thermal network row independent of the heat generator.
    /// No storage or circulation. Used only where this recovery convention applies.</summary>
    public static H5056DhwLossInput InstantaneousResidentialNetwork() => Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.OneThird, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.None,
                false, false, false, H5056PipeLocation.NotApplicable, 1, null, true,
                "H 5056-2 Table 2, pp.9-11");

    private static readonly IReadOnlyDictionary<H5056HeatingDhwPreset, H5056DhwLossInput> Rows =
        new Dictionary<H5056HeatingDhwPreset, H5056DhwLossInput>
        {

            [H5056HeatingDhwPreset.EfhPelletLowTemperature70_55] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.OneThird, false,
                true, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.IndirectPost1994,
                false, false, false, H5056PipeLocation.Unconditioned, 1, null, true,
                "H 5056-2 Table 1, pp.7-9"),

            [H5056HeatingDhwPreset.EfhWorstCase] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPre1989,
                true, false, false, H5056PipeLocation.Unconditioned, 1, null, true,
                "H 5056-2 Table 4, pp.13-15"),

            [H5056HeatingDhwPreset.EfhGasCombination70_55] = InstantaneousResidentialNetwork(),

            [H5056HeatingDhwPreset.EfhDistrictHeating70_55] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                true, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.None,
                false, false, false, H5056PipeLocation.NotApplicable, 1, null, true,
                "H 5056-2 Table 3, pp.11-13"),

            [H5056HeatingDhwPreset.MfhPelletCondensing70_55] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                true, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.IndirectPost1994,
                false, false, false, H5056PipeLocation.Unconditioned, 1, null, false,
                "H 5056-2 Table 12, pp.18-20"),

            [H5056HeatingDhwPreset.MfhDistrictHeating] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.None,
                false, false, false, H5056PipeLocation.NotApplicable, 1, null, false,
                "H 5056-2 Table 13, pp.20-22"),


            [H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPre1989,
                true, false, false, H5056PipeLocation.Conditioned, 36, 81.79, false,
                "H 5056-2 Table 14, pp.22-24"),

            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiary] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.IndirectPost1994,
                false, false, true, H5056PipeLocation.Conditioned, 36, 81.79, false,
                "H 5056-2 Table 17, pp.28-30"),

            [H5056HeatingDhwPreset.MfhGasCombinationPost1994] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.None,
                false, false, false, H5056PipeLocation.NotApplicable, 36, 81.79, false,
                "H 5056-2 Table 15, pp.24-26"),

            [H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPre1989,
                true, false, false, H5056PipeLocation.Conditioned, 36, 81.79, false,
                "H 5056-2 Table 16, pp.26-28", distributionAndRiserApplicable: false),

            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                true, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.IndirectPost1994,
                false, false, true, H5056PipeLocation.Conditioned, 36, 81.79, false,
                "H 5056-2 Table 18, pp.30-32"),

            [H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999] = Row(
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                true, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.IndirectPost1994,
                false, false, false, H5056PipeLocation.Unconditioned, 1, null, false,
                "H 5056-2 Table 19, pp.32-34"),

            [H5056HeatingDhwPreset.MfhGasHeatPump] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.IndirectPost1994,
                false, false, true, H5056PipeLocation.Conditioned, 1, 2944.59, false,
                "H 5056-2 Table 20, pp.34-35"),

            [H5056HeatingDhwPreset.EfhGroundwaterHeatPump] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.DoubleDiameter, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.DoubleDiameter, true,
                false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.DirectElectricPost1994,
                true, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 Table 45, pp.46-48: 2-fach gedämmt (double-diameter insulation, not 2/3)"),

            [H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.IndirectHeatPumpPost1994,
                false, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 Table 47, pp.49-51: separate indirect HP DHW tank, Table 13/16"),

            [H5056HeatingDhwPreset.EfhSolarThermalWoodChip] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.None,
                false, false, false, H5056PipeLocation.NotApplicable, 1, 192.0, true,
                "H 5056-2 Table 49, pp.52-54: DHW distribution/riser conditioned, 3/3 insulated pipes and fittings, no circulation, plastic branch, explicitly no DHW storage"),

            [H5056HeatingDhwPreset.EfhPvDirectElectric] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPost1994,
                true, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 Table 51, pp.55-57; direct-electric DHW storage, immersion heater, insulated connections, conditioned location"),

            [H5056HeatingDhwPreset.EfhPvDirectElectricBattery] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPost1994,
                true, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 Table 52, pp.57-59; same direct-electric DHW storage topology as Table 51"),

            [H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPost1994,
                true, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 Table 53, pp.59-61; same direct-electric DHW storage topology as Table 51"),

            [H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion] = Row(
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                false, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwStorageType.DirectElectricPost1994,
                true, false, true, H5056PipeLocation.Conditioned, 1, 192.0, true,
                "H 5056-2 10.1.5; same Table-53 direct-electric DHW storage topology"),

            [H5056HeatingDhwPreset.NwgDistrictHeating60_35] = new(
                H5056DhwFittingType.TwoHandle, H5056DhwAccountingType.Individual,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                true, H5056DhwBranchMaterial.SteelOrUnknown, H5056DhwUsageCategory.OfficeRestaurantEducationRetail,
                H5056DhwStorageType.None, false, false, false, H5056PipeLocation.NotApplicable,
                1, null, false, true,
                "H 5056-2 Table 42, pp.43-45; H 5056-1 Eq.(28)-(36), Tables 4-17"),
        };

    public static IReadOnlyCollection<H5056HeatingDhwPreset> RegisteredPresets => Rows.Keys.ToArray();

    public static bool TryResolve(H5056HeatingDhwPreset preset, out H5056DhwLossInput row) =>
        Rows.TryGetValue(preset, out row!);

    public static H5056DhwLossInput Resolve(H5056HeatingDhwPreset preset) =>
        Rows.TryGetValue(preset, out var row)
            ? row
            : throw new InvalidOperationException($"No source-transcribed QTW,WA/QTW,WV/QTW,WS row is registered for '{preset}'.");

    public static double FittingLossWattsPerSquareMetre(H5056DhwFittingType type) => type switch
    {
        H5056DhwFittingType.TwoHandle => 0.083,
        H5056DhwFittingType.SingleLever => 0.063,
        H5056DhwFittingType.Thermostatic => 0.043,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double AccountingLossWattsPerSquareMetre(H5056DhwAccountingType type) => type switch
    {
        H5056DhwAccountingType.Individual => 0.00,
        H5056DhwAccountingType.FlatRate => 0.33,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double PipeOutsideDiameterMillimetres(double grossFloorAreaPerSystemSquareMetres, H5056DhwPipeSection section)
    {
        if (!double.IsFinite(grossFloorAreaPerSystemSquareMetres) || grossFloorAreaPerSystemSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(grossFloorAreaPerSystemSquareMetres));
        var band = grossFloorAreaPerSystemSquareMetres < 250.0 ? 0 : grossFloorAreaPerSystemSquareMetres < 1000.0 ? 1 : grossFloorAreaPerSystemSquareMetres < 10000.0 ? 2 : 3;
        return section switch
        {
            H5056DhwPipeSection.Branch => 20.0,
            H5056DhwPipeSection.Riser => new[] { 20.0, 30.0, 40.0, 55.0 }[band],
            H5056DhwPipeSection.Distribution => new[] { 20.0, 50.0, 70.0, 70.0 }[band],
            H5056DhwPipeSection.Circulation => new[] { 20.0, 20.0, 25.0, 25.0 }[band],
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    public static double DefaultLengthMetres(double referenceFloorAreaPerSystemSquareMetres, H5056DhwPipeSection section, H5056DhwUsageCategory usageCategory)
    {
        if (!double.IsFinite(referenceFloorAreaPerSystemSquareMetres) || referenceFloorAreaPerSystemSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaPerSystemSquareMetres));
        return section switch
        {
            H5056DhwPipeSection.Distribution => 7.0 + 0.013 * referenceFloorAreaPerSystemSquareMetres,
            H5056DhwPipeSection.Riser => 0.05 * referenceFloorAreaPerSystemSquareMetres,
            H5056DhwPipeSection.CirculationDistribution => 6.0 + 0.013 * referenceFloorAreaPerSystemSquareMetres,
            H5056DhwPipeSection.CirculationRiser => 0.05 * referenceFloorAreaPerSystemSquareMetres,
            H5056DhwPipeSection.Branch => BranchLengthFactor(usageCategory) * referenceFloorAreaPerSystemSquareMetres,
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    public static double BranchTemperatureChangeLossWattsPerMetre(H5056DhwBranchMaterial material) => material switch
    {
        H5056DhwBranchMaterial.SteelOrUnknown => 2.42,
        H5056DhwBranchMaterial.Copper => 1.08,
        H5056DhwBranchMaterial.Plastic => 1.00,
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, null),
    };

    public static double PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio insulation, double outsideDiameterMillimetres) =>
        H5056PipeInsulationCatalog.PipeHeatEmissionWattsPerMetreKelvin(insulation, outsideDiameterMillimetres);

    public static double EquivalentLengthFactor(H5056DhwPipeSection section, H5056PipeInsulationRatio insulation, bool fittingsInsulated)
    {
        insulation = H5056PipeInsulationCatalog.EquivalentLengthBand(insulation);
        var pair = section switch
        {
            H5056DhwPipeSection.Distribution or H5056DhwPipeSection.CirculationDistribution => insulation switch
            {
                H5056PipeInsulationRatio.ThreeThirds => (1.70, 1.50),
                H5056PipeInsulationRatio.TwoThirds => (1.40, 1.30),
                H5056PipeInsulationRatio.OneHalf => (1.33, 1.25),
                H5056PipeInsulationRatio.OneThird => (1.25, 1.20),
                H5056PipeInsulationRatio.None => (1.20, 1.15),
                _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
            },
            H5056DhwPipeSection.Riser or H5056DhwPipeSection.CirculationRiser => insulation switch
            {
                H5056PipeInsulationRatio.ThreeThirds => (1.35, 1.25),
                H5056PipeInsulationRatio.TwoThirds => (1.20, 1.15),
                H5056PipeInsulationRatio.OneHalf => (1.17, 1.13),
                H5056PipeInsulationRatio.OneThird => (1.13, 1.10),
                H5056PipeInsulationRatio.None => (1.10, 1.08),
                _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
        return fittingsInsulated ? pair.Item2 : pair.Item1;
    }

    public static double MeanPipeTemperatureCelsius(bool hasCirculation, bool singleFamilyHouse, double referenceFloorAreaPerSystemSquareMetres, double storageMeanTemperatureCelsius)
    {
        if (hasCirculation) return singleFamilyHouse ? storageMeanTemperatureCelsius : 60.0;
        return 23.0 + 37.0 * (1.0 - Math.Exp(-referenceFloorAreaPerSystemSquareMetres / 1550.0));
    }

    public static double StorageVolumeLitres(H5056DhwStorageType type, double referenceFloorAreaPerSystemSquareMetres) => type switch
    {
        H5056DhwStorageType.None => 0.0,
        H5056DhwStorageType.IndirectPost1994 => Math.Max(175.0, 1.75 * referenceFloorAreaPerSystemSquareMetres),
        H5056DhwStorageType.IndirectHeatPumpPost1994 => Math.Max(250.0, 2.50 * referenceFloorAreaPerSystemSquareMetres),
        H5056DhwStorageType.DirectElectricPost1994 or H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.MultipleSmallElectric => Math.Max(150.0, 1.50 * referenceFloorAreaPerSystemSquareMetres),
        H5056DhwStorageType.DirectGasPost1994 or H5056DhwStorageType.DirectGas1985To1993 or H5056DhwStorageType.DirectGasPre1985 => Math.Max(175.0, 1.75 * referenceFloorAreaPerSystemSquareMetres),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double StorageDailyStandbyLossKilowattHours(H5056DhwStorageType type, double volumeLitres, double referenceFloorAreaPerSystemSquareMetres) => type switch
    {
        H5056DhwStorageType.None => 0.0,
        H5056DhwStorageType.IndirectPost1994 or H5056DhwStorageType.IndirectHeatPumpPost1994 => 0.4 + 0.2 * Math.Pow(volumeLitres, 0.4),
        H5056DhwStorageType.DirectElectricPost1994 => 0.29 + 0.019 * Math.Pow(volumeLitres, 0.8),
        H5056DhwStorageType.DirectElectric1989To1993 => 1.25 * (0.29 + 0.019 * Math.Pow(volumeLitres, 0.8)),
        H5056DhwStorageType.DirectElectricPre1989 => 1.4 * (0.29 + 0.019 * Math.Pow(volumeLitres, 0.8)),
        H5056DhwStorageType.MultipleSmallElectric => 0.0035 * referenceFloorAreaPerSystemSquareMetres,
        H5056DhwStorageType.DirectGasPost1994 => 0.6 * (2.0 + 0.033 * Math.Pow(volumeLitres, 1.1)),
        H5056DhwStorageType.DirectGas1985To1993 => 2.0 + 0.033 * Math.Pow(volumeLitres, 1.1),
        H5056DhwStorageType.DirectGasPre1985 => 1.4 * (2.0 + 0.033 * Math.Pow(volumeLitres, 1.1)),
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public static double StorageConnectionLossWattsPerKelvin(H5056DhwLossInput row)
    {
        if (row.StorageType == H5056DhwStorageType.None) return 0.0;
        var indirect = row.StorageType is H5056DhwStorageType.IndirectPost1994 or H5056DhwStorageType.IndirectHeatPumpPost1994;
        var sum = indirect
            ? (row.StorageConnectionsInsulated ? 0.66 : 1.32)
            : (row.StorageConnectionsInsulated ? 0.48 : 0.96);
        if (row.StorageHasElectricImmersionHeater)
            sum += row.StorageConnectionsInsulated ? 0.06 : 0.38;
        if (row.StorageHasSolarRegister)
            sum += row.StorageConnectionsInsulated ? 0.28 : 1.60;
        return sum;
    }

    public static double StorageMeanTemperatureCelsius(H5056DhwLossInput row) => row.StorageType switch
    {
        H5056DhwStorageType.None => row.SingleFamilyHouse ? 55.0 : 60.0,
        H5056DhwStorageType.IndirectPost1994 => row.SingleFamilyHouse ? 55.0 : 60.0,
        H5056DhwStorageType.IndirectHeatPumpPost1994 => row.SingleFamilyHouse ? 45.0 : 60.0,
        H5056DhwStorageType.DirectElectricPost1994 or H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.MultipleSmallElectric or
        H5056DhwStorageType.DirectGasPost1994 or H5056DhwStorageType.DirectGas1985To1993 or H5056DhwStorageType.DirectGasPre1985 => 65.0,
        _ => throw new ArgumentOutOfRangeException(nameof(row)),
    };

    private static double BranchLengthFactor(H5056DhwUsageCategory category) => category switch
    {
        H5056DhwUsageCategory.ResidentialHospitalityHospitalCare => 0.20,
        H5056DhwUsageCategory.OfficeRestaurantEducationRetail => 0.06,
        H5056DhwUsageCategory.SportsEventInsideReferenceArea => 0.03,
        H5056DhwUsageCategory.SportsEventOutsideReferenceArea => 0.015,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };

    private static H5056DhwLossInput Row(
        H5056PipeLocation distributionLocation, H5056PipeInsulationRatio distributionInsulation, bool distributionFittingsInsulated,
        H5056PipeLocation riserLocation, H5056PipeInsulationRatio riserInsulation, bool riserFittingsInsulated,
        bool circulation, H5056DhwBranchMaterial branchMaterial, H5056DhwStorageType storage,
        bool immersion, bool solarRegister, bool storageConnectionsInsulated, H5056PipeLocation storageLocation,
        int units, double? bgfPerUnit, bool efh, string source, bool distributionAndRiserApplicable = true) =>
        new(H5056DhwFittingType.TwoHandle, H5056DhwAccountingType.Individual,
            distributionLocation, distributionInsulation, distributionFittingsInsulated,
            riserLocation, riserInsulation, riserFittingsInsulated,
            circulation, branchMaterial, H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,
            storage, immersion, solarRegister, storageConnectionsInsulated, storageLocation,
            units, bgfPerUnit, efh, true,
            $"{source}; H 5056-1 Eq.(28)-(36), Tables 4-17",
            distributionAndRiserApplicable);
}

public enum H5056DhwPipeSection
{
    Distribution,
    Riser,
    CirculationDistribution,
    CirculationRiser,
    Branch,
    Circulation,
}
