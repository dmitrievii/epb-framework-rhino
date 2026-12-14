namespace IVANCALC.Epb.Iso13790;

/// <summary>
/// Executable subset of ISO 13790:2008 data tables needed by the retained monthly and 5R1C routes.
/// The complete 35-row frozen table inventory remains in python_reference and has been reconciled against the primary PDF in Phase 7.15 alpha.2.
/// </summary>
public static class Iso13790LegacyData
{
    public sealed record UtilizationReference(double A0, double Tau0Hours);
    public sealed record DynamicDefaults(string ConstructionClass, double MonthlyCapacityJPerKM2, double FiveR1CMassAreaM2PerM2, double FiveR1CCapacityJPerKM2);

    public static IReadOnlyDictionary<string, UtilizationReference> Table9Heating { get; } =
        new Dictionary<string, UtilizationReference>(StringComparer.OrdinalIgnoreCase)
        {
            ["monthly"] = new(1.0, 15.0),
            ["seasonal"] = new(0.8, 30.0),
        };

    public static IReadOnlyDictionary<string, UtilizationReference> Table10Cooling { get; } =
        new Dictionary<string, UtilizationReference>(StringComparer.OrdinalIgnoreCase)
        {
            ["monthly"] = new(1.0, 15.0),
            ["seasonal"] = new(0.8, 30.0),
        };

    public const double Table11MaximumThicknessForOneDayVariationsMetres = 0.10;

    public static IReadOnlyDictionary<string, DynamicDefaults> Table12DynamicDefaults { get; } =
        new Dictionary<string, DynamicDefaults>(StringComparer.OrdinalIgnoreCase)
        {
            ["very_light"] = new("very_light", 80_000, 2.5, 80_000),
            ["light"] = new("light", 110_000, 2.5, 110_000),
            ["medium"] = new("medium", 165_000, 2.5, 165_000),
            ["heavy"] = new("heavy", 260_000, 3.0, 260_000),
            ["very_heavy"] = new("very_heavy", 370_000, 3.5, 370_000),
        };

    public static double Eq1AreaWeightedHeatingSetpoint(IReadOnlyList<double> setpointsCelsius, IReadOnlyList<double> conditionedFloorAreasM2) => AreaWeighted(setpointsCelsius, conditionedFloorAreasM2);
    public static double Eq2AreaWeightedCoolingSetpoint(IReadOnlyList<double> setpointsCelsius, IReadOnlyList<double> conditionedFloorAreasM2) => AreaWeighted(setpointsCelsius, conditionedFloorAreasM2);
    public static double Eq9InternalSurfaceAirConductance(double internalSurfaceCoefficientWPerM2K, double totalInternalAreaM2)
    {
        if (!(internalSurfaceCoefficientWPerM2K > 0d) || !double.IsFinite(internalSurfaceCoefficientWPerM2K)) throw new ArgumentOutOfRangeException(nameof(internalSurfaceCoefficientWPerM2K));
        if (!(totalInternalAreaM2 > 0d) || !double.IsFinite(totalInternalAreaM2)) throw new ArgumentOutOfRangeException(nameof(totalInternalAreaM2));
        return internalSurfaceCoefficientWPerM2K * totalInternalAreaM2;
    }

    private static double AreaWeighted(IReadOnlyList<double> values, IReadOnlyList<double> areas)
    {
        if (values.Count == 0 || values.Count != areas.Count) throw new ArgumentException("Values and areas must have equal non-zero length.");
        double sum = 0, area = 0;
        for (var i = 0; i < values.Count; i++)
        {
            if (!double.IsFinite(values[i])) throw new ArgumentOutOfRangeException(nameof(values));
            if (areas[i] < 0 || !double.IsFinite(areas[i])) throw new ArgumentOutOfRangeException(nameof(areas));
            sum += values[i] * areas[i]; area += areas[i];
        }
        if (!(area > 0)) throw new ArgumentException("Total conditioned floor area must be > 0.");
        return sum / area;
    }
}
