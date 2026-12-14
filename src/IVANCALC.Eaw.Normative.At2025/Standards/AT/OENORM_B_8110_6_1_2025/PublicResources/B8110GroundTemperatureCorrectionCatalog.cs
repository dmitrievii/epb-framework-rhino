namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;

/// <summary>
/// Public source-backed temperature correction entries for ground-contact components from
/// ÖNORM B 8110-6-1:2025-10, Table 6.  The depth class is defined geometrically relative to
/// terrain.  Values are dimensionless factors applied to U*A for heating and cooling.
/// </summary>
public sealed record B8110GroundTemperatureCorrectionEntry(
    string Id,
    string DisplayName,
    bool IsWall,
    bool DeeperThan1Point5Metres,
    double HeatingFactor,
    double CoolingFactor,
    double? MaximumCorrectedTransmittanceWattsPerSquareMetreKelvin,
    string SourceReference);

public static class B8110GroundTemperatureCorrectionCatalog
{
    public const string Source = "ÖNORM B 8110-6-1:2025-10, Table 6";

    private static readonly IReadOnlyList<B8110GroundTemperatureCorrectionEntry> Entries = new[]
    {
        new B8110GroundTemperatureCorrectionEntry("GROUND_WALL_SHALLOW", "Ground-contact wall ≤ 1.5 m below terrain", true, false, 0.80, 0.80, null, Source),
        new B8110GroundTemperatureCorrectionEntry("GROUND_FLOOR_SHALLOW", "Ground-contact floor ≤ 1.5 m below terrain", false, false, 0.70, 0.70, null, Source),
        new B8110GroundTemperatureCorrectionEntry("GROUND_WALL_DEEP", "Ground-contact wall > 1.5 m below terrain", true, true, 0.60, 0.60, 0.70, Source),
        new B8110GroundTemperatureCorrectionEntry("GROUND_FLOOR_DEEP", "Ground-contact floor > 1.5 m below terrain", false, true, 0.50, 0.50, 0.50, Source),
    };

    public static IReadOnlyList<B8110GroundTemperatureCorrectionEntry> All => Entries;

    public static B8110GroundTemperatureCorrectionEntry Resolve(bool isWall, double minimumElevationMetres, double maximumElevationMetres, double groundElevationMetres)
    {
        if (!double.IsFinite(minimumElevationMetres) || !double.IsFinite(maximumElevationMetres) || !double.IsFinite(groundElevationMetres))
            throw new ArgumentException("Ground temperature-correction resolution requires finite elevations.");
        if (maximumElevationMetres > groundElevationMetres + 1e-6)
            throw new ArgumentException("Ground-contact boundary extends above terrain; BuildingCreator must split it at terrain before EAW materialization.");

        var threshold = groundElevationMetres - 1.5;
        var straddles = minimumElevationMetres < threshold - 1e-6 && maximumElevationMetres > threshold + 1e-6;
        if (straddles)
            throw new ArgumentException("Ground-contact boundary straddles the 1.5 m Table-6 depth threshold; BuildingCreator must split it before EAW materialization.");
        var deep = maximumElevationMetres <= threshold + 1e-6;
        return Entries.Single(x => x.IsWall == isWall && x.DeeperThan1Point5Metres == deep);
    }
}
