using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;

public sealed record B8110HeatRecoveryDefault(
    string TypeId,
    double TemperatureEfficiency,
    double? MoistureEfficiency,
    string SourceReference);

public sealed record B8110GroundHeatExchangerDefault(
    string TypeId,
    double HeatingTemperatureChangeRatio,
    double CoolingTemperatureChangeRatio,
    string SourceReference);

/// <summary>Public source-backed B 8110-6-1 ventilation defaults (Tables 7-10).</summary>
public static class B8110PublicVentilationCatalog
{
    public static B8110HeatRecoveryDefault ResolveHeatRecovery(UsageProfileGroup group, string typeId, string installationPeriod)
    {
        var type = Normalize(typeId);
        if (type == "NONE") return new(type, 0.0, null, "No heat recovery");

        if (group == UsageProfileGroup.Residential)
        {
            return type switch
            {
                "COUNTERFLOW_NO_MOISTURE" => Hr(type, 0.75, null, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                "COUNTERFLOW_WITH_MOISTURE" => Hr(type, 0.65, 0.50, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                "ROTARY_NO_SORPTION" => Hr(type, 0.65, null, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                "ROTARY_WITH_SORPTION" => Hr(type, 0.55, 0.65, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                "CROSSFLOW" => Hr(type, 0.55, null, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                "OTHER" => Hr(type, 0.45, null, "ÖNORM B 8110-6-1:2025-10 Table 7"),
                _ => throw new ArgumentOutOfRangeException(nameof(typeId), typeId, "Selected heat-recovery type is not a source-backed residential Table-7 route. Use CUSTOM for declared product data."),
            };
        }

        var period = Normalize(installationPeriod);
        var yearClass = period switch
        {
            "BEFORE_2016" => 0,
            "2016_2017" => 1,
            "2018_PLUS" => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(installationPeriod), installationPeriod, "Installation period must be BEFORE_2016, 2016_2017 or 2018_PLUS for B 8110-6-1 Table 9."),
        };
        return type switch
        {
            "RUN_AROUND" => Hr(type, new[] { 0.40, 0.63, 0.68 }[yearClass], null, "ÖNORM B 8110-6-1:2025-10 Table 9"),
            "PLATE_NO_MOISTURE" => Hr(type, new[] { 0.50, 0.67, 0.73 }[yearClass], null, "ÖNORM B 8110-6-1:2025-10 Table 9"),
            "PLATE_WITH_MOISTURE" => Hr(type, new[] { 0.50, 0.67, 0.73 }[yearClass], 0.50, "ÖNORM B 8110-6-1:2025-10 Table 9"),
            "ROTARY_NO_SORPTION" => Hr(type, new[] { 0.50, 0.67, 0.73 }[yearClass], null, "ÖNORM B 8110-6-1:2025-10 Table 9"),
            "ROTARY_WITH_SORPTION" => Hr(type, new[] { 0.50, 0.67, 0.73 }[yearClass], 0.65, "ÖNORM B 8110-6-1:2025-10 Table 9"),
            _ => throw new ArgumentOutOfRangeException(nameof(typeId), typeId, "Selected heat-recovery type is not a source-backed non-residential Table-9 route. Use CUSTOM for declared product data."),
        };
    }

    public static B8110GroundHeatExchangerDefault ResolveGroundHeatExchanger(UsageProfileGroup group, string typeId)
    {
        var type = Normalize(typeId);
        return (group, type) switch
        {
            (_, "NONE") => new(type, 0.0, 0.0, group == UsageProfileGroup.Residential ? "ÖNORM B 8110-6-1:2025-10 Table 8" : "ÖNORM B 8110-6-1:2025-10 Table 10"),
            (UsageProfileGroup.Residential, "QUALIFYING_AIR_OR_BRINE") => new(type, 0.15, 0.0, "ÖNORM B 8110-6-1:2025-10 Table 8"),
            (UsageProfileGroup.Residential, "UNKNOWN_AIR_OR_BRINE") => new(type, 0.10, 0.0, "ÖNORM B 8110-6-1:2025-10 Table 8"),
            (UsageProfileGroup.NonResidential, "QUALIFYING_AIR_OR_BRINE") => new(type, 0.15, -0.15, "ÖNORM B 8110-6-1:2025-10 Table 10"),
            (UsageProfileGroup.NonResidential, "UNKNOWN_AIR_OR_BRINE") => new(type, 0.10, -0.10, "ÖNORM B 8110-6-1:2025-10 Table 10"),
            _ => throw new ArgumentOutOfRangeException(nameof(typeId), typeId, "Ground-heat-exchanger type must be NONE, QUALIFYING_AIR_OR_BRINE or UNKNOWN_AIR_OR_BRINE. Use CUSTOM for declared calculated values."),
        };
    }

    private static B8110HeatRecoveryDefault Hr(string id, double etaT, double? etaX, string source) => new(id, etaT, etaX, source);
    private static string Normalize(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
}
