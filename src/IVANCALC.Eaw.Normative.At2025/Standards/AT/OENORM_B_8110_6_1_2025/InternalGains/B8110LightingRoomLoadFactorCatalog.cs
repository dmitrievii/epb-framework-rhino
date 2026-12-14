using System.Reflection;
using System.Text.Json;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;

public enum ExhaustLuminaireAirPath
{
    CeilingVoid,
    UninsulatedDuct,
    InsulatedDuct,
}

/// <summary>
/// Exact-node lookup for ÖNORM B 8110-6-1:2025 Table 11. Interpolation is intentionally not
/// implemented because the table does not define an interpolation rule.
/// </summary>
public sealed class B8110LightingRoomLoadFactorCatalog
{
    private readonly IReadOnlyDictionary<(ExhaustLuminaireAirPath Path, double Airflow), double> _values;

    public B8110LightingRoomLoadFactorCatalog()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .SingleOrDefault(x => x.EndsWith("b8110-6-1-lighting-room-load-factors.json", StringComparison.Ordinal))
            ?? throw new InvalidDataException("Embedded Table 11 room-load-factor resource is missing.");
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException("Embedded Table 11 room-load-factor resource cannot be opened.");
        var resource = JsonSerializer.Deserialize<RoomLoadFactorResource>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        }) ?? throw new InvalidDataException("Table 11 room-load-factor resource is invalid.");

        _values = resource.Rows.ToDictionary(
            x => (Enum.Parse<ExhaustLuminaireAirPath>(x.Path, false), x.AirflowCubicMetresPerHourPerWatt),
            x => x.RoomLoadFactor);
    }

    public double ResolveExact(ExhaustLuminaireAirPath path, double airflowCubicMetresPerHourPerWatt)
    {
        if (!double.IsFinite(airflowCubicMetresPerHourPerWatt) || airflowCubicMetresPerHourPerWatt <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(airflowCubicMetresPerHourPerWatt));
        if (_values.TryGetValue((path, airflowCubicMetresPerHourPerWatt), out var value))
            return value;
        throw new ArgumentException(
            "The airflow is not an exact Table 11 node. Supply a prepared room-load factor or use one of 0.20, 0.30, 0.50 or 1.00 m3/(h·W).",
            nameof(airflowCubicMetresPerHourPerWatt));
    }

    public double ResolveStandardRoomLoadFactor() => 1.0;

    private sealed record RoomLoadFactorResource(string SchemaVersion, string DatasetId, IReadOnlyList<Row> Rows);
    private sealed record Row(string Path, double AirflowCubicMetresPerHourPerWatt, double RoomLoadFactor);
}
