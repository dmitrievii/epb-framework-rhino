using System.Reflection;
using System.Text.Json;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;

public enum SolarShadingComponent { Horizon, Overhang, SideFin }
public enum OpaqueSurfaceSolarCategory { HorizontalOrLowSlope, Inclined, VerticalOrNearVertical, EffectivelyVentilated, Other }
public enum OpaqueSurfaceColour { White, Grey, Black }

/// <summary>Machine-readable Tables 12 to 18 and fixed solar constants from B 8110-6-1.</summary>
public sealed class B8110SolarFactorCatalog
{
    private static readonly double[] TiltGrid = { 0.0, 30.0, 60.0, 90.0 };
    private static readonly double[] ObstructionGrid = { 0.0, 20.0, 40.0, 60.0, 80.0 };
    private static readonly double[] AzimuthGrid = { 0.0, 45.0, 90.0, 135.0, 180.0, 225.0, 270.0, 315.0 };
    private readonly SolarFactorDataset _dataset;
    private readonly Dictionary<(SolarShadingComponent, double, double), SolarFactorRow> _rows;

    public B8110SolarFactorCatalog()
    {
        _dataset = Load();
        ValidateDataset(_dataset);
        _rows = _dataset.Tables.ToDictionary(x => (Enum.Parse<SolarShadingComponent>(x.Component), x.TiltDegrees, x.ObstructionAngleDegrees));
    }

    public double GlazingSolarYieldReductionFactor => _dataset.GlazingSolarYieldReductionFactor;
    public double DefaultGlazingFraction => _dataset.DefaultGlazingFraction;

    public double ResolveActivationFraction(ShadingControlMode mode) => mode switch
    {
        ShadingControlMode.None => _dataset.ActivationDefaults.None,
        ShadingControlMode.Fixed => _dataset.ActivationDefaults.Fixed,
        ShadingControlMode.NormativeAutomatic => _dataset.ActivationDefaults.NormativeAutomatic,
        ShadingControlMode.NormativePrecautionaryManual => _dataset.ActivationDefaults.NormativePrecautionaryManual,
        ShadingControlMode.NormativeReactiveManual => _dataset.ActivationDefaults.NormativeReactiveManual,
        ShadingControlMode.UserDefinedSchedule => throw new ArgumentException("User-defined activation requires a monthly vector.", nameof(mode)),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown shading-control mode."),
    };

    /// <summary>Trilinear interpolation in table angle, surface tilt and N/O-W/S orientation.</summary>
    public double ResolveDetailed(
        SolarShadingComponent component,
        SolarShadingSeason season,
        double surfaceTiltDegrees,
        double obstructionAngleDegrees,
        double azimuthFromNorthDegrees)
    {
        RequireRange(surfaceTiltDegrees, 0.0, 90.0, nameof(surfaceTiltDegrees));
        RequireRange(obstructionAngleDegrees, 0.0, 80.0, nameof(obstructionAngleDegrees));
        var tilt = Bracket(TiltGrid, surfaceTiltDegrees);
        var angle = Bracket(ObstructionGrid, obstructionAngleDegrees);
        var lowerTilt = InterpolateAngle(component, season, tilt.Lower, angle, azimuthFromNorthDegrees);
        var upperTilt = InterpolateAngle(component, season, tilt.Upper, angle, azimuthFromNorthDegrees);
        return Lerp(lowerTilt, upperTilt, tilt.UpperWeight);
    }

    /// <summary>Exact Table 16 node. No interpolation is invented because the table gives no rule.</summary>
    public double ResolveOpaqueOrientationTiltFactorExact(double surfaceTiltDegrees, double azimuthFromNorthDegrees)
    {
        var normalInclination = 90.0 - surfaceTiltDegrees;
        var node = _dataset.OpaqueZonExactNodes.SingleOrDefault(x => Nearly(x.NormalInclinationDegrees, normalInclination))
            ?? throw new ArgumentException("Table 16 requires an exact normal-inclination node: 0, 30, 45, 60 or 90 degrees.", nameof(surfaceTiltDegrees));
        if (Nearly(normalInclination, 90.0))
            return node.ValuesByAzimuthFromNorth[0];
        var normalized = SurfaceOrientation.NormalizeAzimuth(azimuthFromNorthDegrees);
        var index = Array.FindIndex(AzimuthGrid, x => Nearly(x, normalized));
        if (index < 0)
            throw new ArgumentException("Table 16 requires an exact azimuth node: 0, 45, ..., 315 degrees.", nameof(azimuthFromNorthDegrees));
        return node.ValuesByAzimuthFromNorth[index];
    }

    /// <summary>
    /// Phase 7.23.11 geometry-preparation path for arbitrary façade orientation.
    /// Table 16 values remain the only numerical source: preparation is piecewise-linear between
    /// adjacent normal-inclination nodes and cyclically between adjacent 45° azimuth nodes.
    /// Callers must retain provenance as PREPARED/INTERPOLATED, never as an exact table node.
    /// </summary>
    public double ResolveOpaqueOrientationTiltFactorPrepared(double surfaceTiltDegrees, double azimuthFromNorthDegrees)
    {
        RequireRange(surfaceTiltDegrees, 0.0, 90.0, nameof(surfaceTiltDegrees));
        if (!double.IsFinite(azimuthFromNorthDegrees))
            throw new ArgumentOutOfRangeException(nameof(azimuthFromNorthDegrees));

        var tiltNodes = new[] { 0.0, 30.0, 45.0, 60.0, 90.0 };
        var tilt = Bracket(tiltNodes, surfaceTiltDegrees);
        var lower = OpaqueAtTiltAndAzimuth(tilt.Lower, azimuthFromNorthDegrees);
        var upper = OpaqueAtTiltAndAzimuth(tilt.Upper, azimuthFromNorthDegrees);
        return Lerp(lower, upper, tilt.UpperWeight);
    }

    private double OpaqueAtTiltAndAzimuth(double surfaceTiltDegrees, double azimuthFromNorthDegrees)
    {
        var normalInclination = 90.0 - surfaceTiltDegrees;
        var node = _dataset.OpaqueZonExactNodes.Single(x => Nearly(x.NormalInclinationDegrees, normalInclination));
        var normalized = SurfaceOrientation.NormalizeAzimuth(azimuthFromNorthDegrees);
        if (Nearly(normalInclination, 90.0))
            return node.ValuesByAzimuthFromNorth[0];

        var sector = normalized / 45.0;
        var lowerIndex = ((int)Math.Floor(sector)) % AzimuthGrid.Length;
        var upperIndex = (lowerIndex + 1) % AzimuthGrid.Length;
        var weight = sector - Math.Floor(sector);
        return Lerp(node.ValuesByAzimuthFromNorth[lowerIndex], node.ValuesByAzimuthFromNorth[upperIndex], weight);
    }

    public double ResolveOpaqueIrradiationCorrectionExact(OpaqueSurfaceSolarCategory category, OpaqueSurfaceColour colour)
    {
        if (!_dataset.OpaqueFop.TryGetValue(category.ToString(), out var colours) || !colours.TryGetValue(colour.ToString(), out var value))
            throw new KeyNotFoundException($"No Table 17 node exists for {category}/{colour}.");
        return value;
    }

    public double ResolveSimplifiedHeatingShadingFactor(BuildingDefinition building, BuildingCategory category)
    {
        ArgumentNullException.ThrowIfNull(building);
        return category switch
        {
            BuildingCategory.SingleFamilyHouse => 0.65,
            BuildingCategory.MultiFamilyHouse when building.NumberOfDwellingUnits is >= 1 and <= 2 => 0.65,
            BuildingCategory.MultiFamilyHouse when building.NumberOfDwellingUnits is >= 3 and <= 10 => 0.50,
            BuildingCategory.MultiFamilyHouse when building.NumberOfDwellingUnits is > 10 => 0.40,
            BuildingCategory.MultiFamilyHouse => throw new ArgumentException("Multi-family simplified shading requires a positive numberOfDwellingUnits.", nameof(building)),
            BuildingCategory.NonResidentialBuilding when building.ConditionedGrossFloorAreaSquareMetres <= 1000.0 => 0.50,
            BuildingCategory.NonResidentialBuilding => 0.40,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown building category."),
        };
    }

    private double InterpolateAngle(SolarShadingComponent component, SolarShadingSeason season, double tilt, BracketResult angle, double azimuth)
    {
        var lower = ResolveOrientation(_rows[(component, tilt, angle.Lower)], season, azimuth);
        var upper = ResolveOrientation(_rows[(component, tilt, angle.Upper)], season, azimuth);
        return Lerp(lower, upper, angle.UpperWeight);
    }

    private static double ResolveOrientation(SolarFactorRow row, SolarShadingSeason season, double azimuth)
    {
        var orientation = new SurfaceOrientation(new ElementId("TABLE"), azimuth, 90.0);
        var fromSouth = orientation.AbsoluteAzimuthFromSouthDegrees;
        var north = season == SolarShadingSeason.Winter ? row.WinterNorth : row.SummerNorth;
        var eastWest = season == SolarShadingSeason.Winter ? row.WinterEastWest : row.SummerEastWest;
        var south = season == SolarShadingSeason.Winter ? row.WinterSouth : row.SummerSouth;
        return fromSouth <= 90.0
            ? Lerp(south, eastWest, fromSouth / 90.0)
            : Lerp(eastWest, north, (fromSouth - 90.0) / 90.0);
    }

    private static BracketResult Bracket(double[] grid, double value)
    {
        if (value <= grid[0]) return new(grid[0], grid[0], 0.0);
        if (value >= grid[^1]) return new(grid[^1], grid[^1], 0.0);
        for (var i = 0; i < grid.Length - 1; i++)
        {
            if (value < grid[i] || value > grid[i + 1]) continue;
            var weight = (value - grid[i]) / (grid[i + 1] - grid[i]);
            return new(grid[i], grid[i + 1], weight);
        }
        throw new InvalidOperationException("Interpolation bracket was not found.");
    }

    private static double Lerp(double lower, double upper, double upperWeight) => lower + (upper - lower) * upperWeight;
    private static bool Nearly(double a, double b) => Math.Abs(a - b) <= 1e-9;
    private static void RequireRange(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max) throw new ArgumentOutOfRangeException(name, value, $"Value must be within {min}..{max}.");
    }

    private static void ValidateDataset(SolarFactorDataset dataset)
    {
        if (!Nearly(dataset.GlazingSolarYieldReductionFactor, 0.882))
            throw new InvalidDataException("Solar-factor resource has an invalid glazing reduction factor F_g.");
        if (!double.IsFinite(dataset.DefaultGlazingFraction) || dataset.DefaultGlazingFraction is < 0.0 or > 1.0)
            throw new InvalidDataException("Solar-factor resource has an invalid default glazing fraction.");
        var expectedRows = Enum.GetValues<SolarShadingComponent>().Length * TiltGrid.Length * ObstructionGrid.Length;
        if (dataset.Tables.Length != expectedRows)
            throw new InvalidDataException($"Solar-factor resource requires {expectedRows} Table 12-14 rows.");
        var keys = new HashSet<(string Component, double Tilt, double Obstruction)>();
        foreach (var row in dataset.Tables)
        {
            if (!Enum.TryParse<SolarShadingComponent>(row.Component, out _) ||
                !TiltGrid.Any(x => Nearly(x, row.TiltDegrees)) ||
                !ObstructionGrid.Any(x => Nearly(x, row.ObstructionAngleDegrees)) ||
                !keys.Add((row.Component, row.TiltDegrees, row.ObstructionAngleDegrees)))
                throw new InvalidDataException("Solar-factor resource contains an invalid or duplicate Table 12-14 row.");
            foreach (var value in new[] { row.WinterNorth, row.WinterEastWest, row.WinterSouth, row.SummerNorth, row.SummerEastWest, row.SummerSouth })
                if (!double.IsFinite(value) || value is < 0.0 or > 1.0)
                    throw new InvalidDataException("Solar-factor resource contains a shading factor outside 0..1.");
        }
        var expectedInclinations = new[] { 0.0, 30.0, 45.0, 60.0, 90.0 };
        if (dataset.OpaqueZonExactNodes.Length != expectedInclinations.Length ||
            expectedInclinations.Any(x => dataset.OpaqueZonExactNodes.Count(n => Nearly(n.NormalInclinationDegrees, x)) != 1) ||
            dataset.OpaqueZonExactNodes.Any(x => x.ValuesByAzimuthFromNorth.Length != AzimuthGrid.Length ||
                x.ValuesByAzimuthFromNorth.Any(v => !double.IsFinite(v) || v < 0.0)))
            throw new InvalidDataException("Solar-factor resource contains an invalid Table 16 grid.");
        foreach (var category in Enum.GetValues<OpaqueSurfaceSolarCategory>())
        {
            if (!dataset.OpaqueFop.TryGetValue(category.ToString(), out var values))
                throw new InvalidDataException($"Solar-factor resource is missing Table 17 category {category}.");
            foreach (var colour in Enum.GetValues<OpaqueSurfaceColour>())
                if (!values.TryGetValue(colour.ToString(), out var value) || !double.IsFinite(value) || value < 0.0)
                    throw new InvalidDataException($"Solar-factor resource has an invalid Table 17 node {category}/{colour}.");
        }
    }

    private static SolarFactorDataset Load()
    {
        const string suffix = "Resources.b8110-6-1-solar-factors.json";
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames().Single(x => x.EndsWith(suffix, StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"Missing embedded resource {suffix}.");
        return JsonSerializer.Deserialize<SolarFactorDataset>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Solar-factor resource is empty.");
    }

    private sealed record BracketResult(double Lower, double Upper, double UpperWeight);
    private sealed record SolarFactorDataset(
        string DatasetId,
        string SchemaVersion,
        string DocumentId,
        double GlazingSolarYieldReductionFactor,
        double DefaultGlazingFraction,
        ActivationDefaultSet ActivationDefaults,
        SolarFactorRow[] Tables,
        OpaqueZonNode[] OpaqueZonExactNodes,
        Dictionary<string, Dictionary<string, double>> OpaqueFop);
    private sealed record ActivationDefaultSet(double None, double Fixed, double NormativeAutomatic, double NormativePrecautionaryManual, double NormativeReactiveManual);
    private sealed record SolarFactorRow(string Component, double TiltDegrees, double ObstructionAngleDegrees, double WinterNorth, double WinterEastWest, double WinterSouth, double SummerNorth, double SummerEastWest, double SummerSouth);
    private sealed record OpaqueZonNode(double NormalInclinationDegrees, double[] ValuesByAzimuthFromNorth);
}
