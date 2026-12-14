namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>H 5056-1 Table 27 insulation-thickness rows used by room-heating pipework.</summary>
public enum H5056PipeInsulationRatio
{
    DoubleDiameter,
    ThreeThirds,
    OneHalf,
    UnderPlaster,
    OneAndHalfDiameterPre2025,
    EqualDiameterPre2025,
    TwoThirds,
    OneThird,
    None,
}

public enum H5056PipeLocation
{
    Conditioned,
    Unconditioned,
    NotApplicable,
}

public enum H5056HeatingCircuitControlMode
{
    Sliding,
    Constant,
}

/// <summary>
/// Source-transcribed H 5056-2 heating-distribution topology. Lengths themselves are calculated
/// from H 5056-1 Table 26 and the typed BF/system-unit contract; validation outputs are absent.
/// </summary>
public sealed record H5056HeatingDistributionInput(
    double DesignFlowTemperatureCelsius,
    double DesignReturnTemperatureCelsius,
    H5056HeatingCircuitControlMode CircuitControlMode,
    H5056EmitterType EmitterType,
    H5056PipeLocation DistributionLocation,
    H5056PipeInsulationRatio DistributionInsulation,
    bool DistributionFittingsInsulated,
    H5056PipeLocation RiserLocation,
    H5056PipeInsulationRatio RiserInsulation,
    bool RiserFittingsInsulated,
    H5056PipeInsulationRatio BranchInsulation,
    bool BranchFittingsInsulated,
    int SystemUnitCount,
    bool SharedTwoPipeDistribution,
    bool SourceTranscribed,
    string Source);

/// <summary>Physical Grasshopper/project authoring overrides for H 5056-1 Tables 25-28. Null fields retain the source-registered preset row/default length.</summary>
public sealed record H5056HeatingDistributionAuthoringDefinition(
    H5056PipeLocation? DistributionLocation = null,
    H5056PipeLocation? RiserLocation = null,
    H5056PipeInsulationRatio? DistributionInsulation = null,
    H5056PipeInsulationRatio? RiserInsulation = null,
    H5056PipeInsulationRatio? BranchInsulation = null,
    bool? DistributionFittingsInsulated = null,
    bool? RiserFittingsInsulated = null,
    bool? BranchFittingsInsulated = null,
    double? DistributionLengthMetres = null,
    double? RiserLengthMetres = null,
    double? BranchLengthMetres = null,
    bool? SharedTwoPipeDistribution = null,
    string SourceId = "",
    double? DesignFlowTemperatureCelsius = null,
    double? DesignReturnTemperatureCelsius = null,
    H5056HeatingCircuitControlMode? CircuitControlMode = null)
{
    public H5056HeatingDistributionAuthoringDefinition Validate()
    {
        if (DesignFlowTemperatureCelsius is { } flow && (!double.IsFinite(flow) || flow <= 0 || flow > 120))
            throw new ArgumentOutOfRangeException(nameof(DesignFlowTemperatureCelsius));
        if (DesignReturnTemperatureCelsius is { } ret && (!double.IsFinite(ret) || ret <= 0 || ret > 120))
            throw new ArgumentOutOfRangeException(nameof(DesignReturnTemperatureCelsius));
        if (DesignFlowTemperatureCelsius is { } f && DesignReturnTemperatureCelsius is { } r && r > f)
            throw new InvalidOperationException("EAW-H5056-OIB: return temperature cannot exceed flow temperature.");
        if (CircuitControlMode is { } mode && !Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(CircuitControlMode));
        ValidateLength(DistributionLengthMetres, nameof(DistributionLengthMetres));
        ValidateLength(RiserLengthMetres, nameof(RiserLengthMetres));
        ValidateLength(BranchLengthMetres, nameof(BranchLengthMetres));
        if (DistributionLocation == H5056PipeLocation.NotApplicable || RiserLocation == H5056PipeLocation.NotApplicable)
            throw new InvalidOperationException("EAW-H5056-WV-020: an authored hydronic distribution location must be conditioned or unconditioned.");
        return this;
    }

    public H5056HeatingDistributionInput Apply(H5056HeatingDistributionInput source)
    {
        Validate();
        // §8.3: shared H/DHW supply pipes belong to DHW; an authored positive H main/riser
        // cannot override the zero-length ownership rule. Reject rather than discard data.
        if ((SharedTwoPipeDistribution ?? source.SharedTwoPipeDistribution) &&
            (DistributionLengthMetres is > 0 || RiserLengthMetres is > 0))
            throw new InvalidOperationException("EAW-H5056-WV-021: shared two-pipe supply excludes separate heating main/riser lengths.");
        return source with
        {
            CircuitControlMode = CircuitControlMode ?? source.CircuitControlMode,
            DesignFlowTemperatureCelsius = DesignFlowTemperatureCelsius ?? source.DesignFlowTemperatureCelsius,
            DesignReturnTemperatureCelsius = DesignReturnTemperatureCelsius ?? source.DesignReturnTemperatureCelsius,
            DistributionLocation = DistributionLocation ?? source.DistributionLocation,
            RiserLocation = RiserLocation ?? source.RiserLocation,
            DistributionInsulation = DistributionInsulation ?? source.DistributionInsulation,
            RiserInsulation = RiserInsulation ?? source.RiserInsulation,
            BranchInsulation = BranchInsulation ?? source.BranchInsulation,
            DistributionFittingsInsulated = DistributionFittingsInsulated ?? source.DistributionFittingsInsulated,
            RiserFittingsInsulated = RiserFittingsInsulated ?? source.RiserFittingsInsulated,
            BranchFittingsInsulated = BranchFittingsInsulated ?? source.BranchFittingsInsulated,
            SharedTwoPipeDistribution = SharedTwoPipeDistribution ?? source.SharedTwoPipeDistribution,
            Source = source.Source + (string.IsNullOrWhiteSpace(SourceId) ? "; physical authored distribution override" : $"; {SourceId}")
        };
    }

    private static void ValidateLength(double? value, string name)
    {
        if (value is { } v && (!double.IsFinite(v) || v < 0.0)) throw new ArgumentOutOfRangeException(name);
    }
}

/// <summary>
/// Typed H 5056-1 Tables 25-28 and H 5056-2 topology rows for the ten Phase-3 reference cases.
/// </summary>
public static class H5056HeatingDistributionCatalog
{
    private static readonly IReadOnlyDictionary<H5056HeatingDhwPreset, H5056HeatingDistributionInput> Rows =
        new Dictionary<H5056HeatingDhwPreset, H5056HeatingDistributionInput>
        {

            [H5056HeatingDhwPreset.EfhPelletLowTemperature70_55] = Row(
                70, 55, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeInsulationRatio.None, false, 1, false,
                "H 5056-2 Table 1, p.8"),

            [H5056HeatingDhwPreset.EfhGasCombination70_55] = Row(
                70, 55, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.OneThird, false,
                H5056PipeInsulationRatio.None, false, 1, false,
                "H 5056-2 Table 2, p.10"),

            [H5056HeatingDhwPreset.EfhDistrictHeating70_55] = Row(
                70, 55, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeInsulationRatio.OneThird, false, 1, false,
                "H 5056-2 Table 3, p.12"),

            [H5056HeatingDhwPreset.MfhPelletCondensing70_55] = Row(
                60, 35, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeInsulationRatio.None, false, 1, false,
                "H 5056-2 Table 12, p.19"),

            [H5056HeatingDhwPreset.MfhDistrictHeating] = Row(
                70, 55, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeInsulationRatio.None, false, 1, false,
                "H 5056-2 Table 13, p.21"),

            [H5056HeatingDhwPreset.MfhGasCombinationPost1994] = Row(
                60, 35, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeInsulationRatio.TwoThirds, false, 36, false,
                "H 5056-2 Table 15, p.25"),

            [H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler] = Row(
                90, 70, H5056HeatingCircuitControlMode.Constant,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.None, false,
                H5056PipeInsulationRatio.None, false, 36, false,
                "H 5056-2 Table 16, p.27"),


            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiary] = Row(
                60, 35, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeInsulationRatio.TwoThirds, true, 36, false,
                "H 5056-2 Table 17, p.29"),

            [H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe] = Row(
                55, 45, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeInsulationRatio.TwoThirds, true, 36, true,
                "H 5056-2 Table 18, p.31; H 5056-1 section 8.3 two-pipe rule"),

            [H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999] = Row(
                40, 30, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.TwoThirds, false,
                H5056PipeInsulationRatio.None, false, 1, false,
                "H 5056-2 Table 19, p.33"),

            [H5056HeatingDhwPreset.MfhGasHeatPump] = new(
                40, 30, H5056HeatingCircuitControlMode.Sliding, H5056EmitterType.SurfaceHeating,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeInsulationRatio.OneThird, false, 1, false, true,
                "H 5056-2 Table 20, pp.34-35; H 5056-1 Eq.(66)-(70), Tables 2-3 and 25-28"),

            [H5056HeatingDhwPreset.EfhGroundwaterHeatPump] = Row(
                40, 30, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.DoubleDiameter, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.DoubleDiameter, true,
                H5056PipeInsulationRatio.DoubleDiameter, true, 1, false,
                "H 5056-2 Table 45, pp.46-48: 2-fach gedämmt (double-diameter insulation, not 2/3)"),

            [H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler] = Row(
                40, 30, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeInsulationRatio.ThreeThirds, true, 1, false,
                "H 5056-2 Table 47, pp.49-51"),

            [H5056HeatingDhwPreset.EfhSolarThermalWoodChip] = Row(
                40, 30, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, true,
                H5056PipeInsulationRatio.ThreeThirds, true, 1, false,
                "H 5056-2 Table 49, p.53: radiator circuit, all conditioned insulated pipes and fittings"),

            [H5056HeatingDhwPreset.NwgDistrictHeating60_35] = Row(
                60, 35, H5056HeatingCircuitControlMode.Sliding,
                H5056PipeLocation.Unconditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeLocation.Conditioned, H5056PipeInsulationRatio.ThreeThirds, false,
                H5056PipeInsulationRatio.OneThird, false, 1, false,
                "H 5056-2 Table 42, pp.44-45"),
        };

    public static IReadOnlyCollection<H5056HeatingDhwPreset> RegisteredPresets => Rows.Keys.ToArray();

    public static bool TryResolve(H5056HeatingDhwPreset preset, out H5056HeatingDistributionInput input) =>
        Rows.TryGetValue(preset, out input!);

    public static H5056HeatingDistributionInput Resolve(H5056HeatingDhwPreset preset) =>
        Rows.TryGetValue(preset, out var row)
            ? row
            : throw new InvalidOperationException($"No source-transcribed H 5056 Tables 25-28 distribution row is registered for preset '{preset}'.");

    /// <summary>H 5056-1 Table 25 outside pipe diameter [mm].</summary>
    public static double PipeOutsideDiameterMillimetres(double grossFloorAreaPerSystemUnitSquareMetres, H5056PipeSection section)
    {
        if (!double.IsFinite(grossFloorAreaPerSystemUnitSquareMetres) || grossFloorAreaPerSystemUnitSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(grossFloorAreaPerSystemUnitSquareMetres));
        return section switch
        {
            H5056PipeSection.Branch => 20.0,
            H5056PipeSection.Riser => grossFloorAreaPerSystemUnitSquareMetres < 250.0 ? 20.0 : grossFloorAreaPerSystemUnitSquareMetres < 1000.0 ? 30.0 : 40.0,
            H5056PipeSection.Distribution => grossFloorAreaPerSystemUnitSquareMetres < 250.0 ? 20.0 : grossFloorAreaPerSystemUnitSquareMetres < 1000.0 ? 50.0 : 70.0,
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    /// <summary>H 5056-1 Table 26 total default length [m] for all system units.</summary>
    public static double DefaultLengthMetres(double referenceFloorAreaSquareMetres, int systemUnitCount, H5056EmitterType emitter, H5056PipeSection section, bool sharedTwoPipeDistribution)
    {
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres));
        if (systemUnitCount <= 0) throw new ArgumentOutOfRangeException(nameof(systemUnitCount));
        var bfUnit = referenceFloorAreaSquareMetres / systemUnitCount;
        return section switch
        {
            H5056PipeSection.Distribution => sharedTwoPipeDistribution ? 0.0 : systemUnitCount * (7.5 + 0.048 * bfUnit),
            H5056PipeSection.Riser => sharedTwoPipeDistribution ? 0.0 : systemUnitCount * 0.10 * bfUnit,
            H5056PipeSection.Branch => systemUnitCount * (emitter == H5056EmitterType.SurfaceHeating ? 0.35 : 0.70) * bfUnit,
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
    }

    /// <summary>H 5056-1 Table 27 pipe heat emission [W/(m K)].</summary>
    public static double PipeHeatEmissionWattsPerMetreKelvin(H5056PipeInsulationRatio insulation, double outsideDiameterMillimetres) =>
        H5056PipeInsulationCatalog.PipeHeatEmissionWattsPerMetreKelvin(insulation, outsideDiameterMillimetres);

    /// <summary>H 5056-1 Table 28 equivalent-length factor.</summary>
    public static double EquivalentLengthFactor(H5056PipeSection section, H5056PipeInsulationRatio insulation, bool fittingsInsulated)
    {
        insulation = H5056PipeInsulationCatalog.EquivalentLengthBand(insulation);
        var row = section switch
        {
            H5056PipeSection.Distribution => insulation switch
            {
                H5056PipeInsulationRatio.ThreeThirds => (1.70, 1.50),
                H5056PipeInsulationRatio.TwoThirds => (1.40, 1.30),
                H5056PipeInsulationRatio.OneHalf => (1.33, 1.25),
                H5056PipeInsulationRatio.OneThird => (1.25, 1.20),
                H5056PipeInsulationRatio.None => (1.20, 1.15),
                _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
            },
            H5056PipeSection.Riser => insulation switch
            {
                H5056PipeInsulationRatio.ThreeThirds => (1.35, 1.25),
                H5056PipeInsulationRatio.TwoThirds => (1.20, 1.15),
                H5056PipeInsulationRatio.OneHalf => (1.17, 1.13),
                H5056PipeInsulationRatio.OneThird => (1.13, 1.10),
                H5056PipeInsulationRatio.None => (1.10, 1.08),
                _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
            },
            H5056PipeSection.Branch => insulation switch
            {
                H5056PipeInsulationRatio.ThreeThirds => (1.21, 1.18),
                H5056PipeInsulationRatio.TwoThirds => (1.13, 1.09),
                H5056PipeInsulationRatio.OneHalf => (1.11, 1.07),
                H5056PipeInsulationRatio.OneThird => (1.09, 1.04),
                H5056PipeInsulationRatio.None => (1.04, 1.01),
                _ => throw new ArgumentOutOfRangeException(nameof(insulation), insulation, null),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(section), section, null),
        };
        return fittingsInsulated ? row.Item2 : row.Item1;
    }

    public static double EmitterExponent(H5056EmitterType emitter) => emitter switch
    {
        H5056EmitterType.FanCoil => 1.4,
        H5056EmitterType.RadiatorOrIndividualHeater => 1.3,
        H5056EmitterType.SurfaceHeating => 1.1,
        _ => throw new InvalidOperationException($"No heating-circuit exponent applies to emitter '{emitter}'."),
    };

    private static H5056HeatingDistributionInput Row(
        double flow, double ret, H5056HeatingCircuitControlMode mode,
        H5056PipeLocation distributionLocation, H5056PipeInsulationRatio distributionInsulation, bool distributionFittingsInsulated,
        H5056PipeLocation riserLocation, H5056PipeInsulationRatio riserInsulation, bool riserFittingsInsulated,
        H5056PipeInsulationRatio branchInsulation, bool branchFittingsInsulated,
        int units, bool twoPipe, string source) =>
        new(flow, ret, mode, H5056EmitterType.RadiatorOrIndividualHeater,
            distributionLocation, distributionInsulation, distributionFittingsInsulated,
            riserLocation, riserInsulation, riserFittingsInsulated,
            branchInsulation, branchFittingsInsulated, units, twoPipe, true,
            $"{source}; H 5056-1 Eq.(66)-(70), Tables 2-3 and 25-28");
}

public enum H5056PipeSection
{
    Distribution,
    Riser,
    Branch,
}
