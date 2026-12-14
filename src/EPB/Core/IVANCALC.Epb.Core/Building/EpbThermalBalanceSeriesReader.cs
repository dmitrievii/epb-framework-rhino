using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

/// <summary>
/// Creates scope-safe typed time series from the unified thermal-balance result. Initialization
/// samples remain in the typed payload but downstream reporting excludes them unless explicitly requested.
/// Additive building quantities are summed; zone temperatures are never silently averaged across zones.
/// </summary>
public static class EpbThermalBalanceSeriesReader
{
    public static EpbTimeSeries ReadZone(EpbThermalBalanceResult result, string zoneId, EpbResultQuantity quantity)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        var zone = result.Zones.SingleOrDefault(x => string.Equals(x.ZoneId, zoneId, StringComparison.Ordinal))
            ?? throw new ArgumentOutOfRangeException(nameof(zoneId), zoneId, "Zone id not found in thermal-balance result.");
        return ReadZone(zone, quantity, result.Sources.FirstOrDefault());
    }

    public static EpbTimeSeries ReadBuilding(EpbThermalBalanceResult result, EpbResultQuantity quantity)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        if (result.Zones.Count == 1)
        {
            var single = ReadZone(result.Zones[0], quantity, result.Sources.FirstOrDefault());
            return single with { ScopeKind = EpbResultScopeKind.Building, ScopeId = "Building" };
        }

        if (!IsAdditive(quantity))
            throw new InvalidOperationException($"Building-scope quantity '{quantity}' is not additive. Select a ZoneId; no silent multi-zone temperature/humidity averaging is performed.");

        var series = result.Zones.Select(z => ReadZone(z, quantity, result.Sources.FirstOrDefault())).ToArray();
        EnsureAligned(series);
        var first = series[0];
        var values = new double[first.Values.Count];
        foreach (var row in series)
            for (var i = 0; i < values.Length; i++) values[i] += row.Values[i];

        var diagnostics = new[]
        {
            $"BUILDING_SCOPE_SUM:{quantity}:zones={series.Length}",
            "Initialization samples are retained in Values and excluded by ReportingValues()/MonthlyAggregate().",
        };
        var resultSeries = new EpbTimeSeries(
            EpbResultScopeKind.Building,
            "Building",
            quantity,
            first.Unit,
            values,
            first.InitializationCount,
            first.ReportingCount,
            first.MonthIndexOneBased,
            first.Source,
            diagnostics);
        resultSeries.Validate();
        return resultSeries;
    }


    public static EpbTimeSeries ReadMonthlyNeed(EpbThermalBalanceResult result, string? zoneId, EpbResultQuantity quantity)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        if (quantity is not (EpbResultQuantity.HeatingNeed or EpbResultQuantity.CoolingNeed))
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Monthly need reader accepts HeatingNeed or CoolingNeed.");
        IReadOnlyList<EpbThermalBalanceZoneResult> zones = string.IsNullOrWhiteSpace(zoneId)
            ? result.Zones
            : new[] { result.Zones.SingleOrDefault(z => string.Equals(z.ZoneId, zoneId, StringComparison.Ordinal))
                ?? throw new ArgumentOutOfRangeException(nameof(zoneId), zoneId, "Zone id not found in thermal-balance result.") };
        var values = Enumerable.Range(1, 12).Select(m => zones.Sum(z => quantity == EpbResultQuantity.HeatingNeed
            ? z.Months.Single(x => x.Month == m).HeatingNeedKilowattHours
            : z.Months.Single(x => x.Month == m).CoolingNeedKilowattHours)).ToArray();
        var scopeKind = string.IsNullOrWhiteSpace(zoneId) ? EpbResultScopeKind.Building : EpbResultScopeKind.Zone;
        var scopeId = string.IsNullOrWhiteSpace(zoneId) ? "Building" : zoneId!;
        var series = new EpbTimeSeries(scopeKind, scopeId, quantity, "kWh", values, 0, 12, Enumerable.Range(1, 12).ToArray(), result.Sources.FirstOrDefault(),
            new[] { "MONTHLY_THERMAL_NEED:direct unified EpbThermalBalanceMonthResult rows; no hourly reconstruction." })
        { TimeStepKind = EpbTimeStepKind.Monthly };
        series.Validate();
        return series;
    }

    public static IReadOnlyList<EpbResultQuantity> AvailableQuantities(EpbThermalBalanceResult result, string? zoneId = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        if (!string.IsNullOrWhiteSpace(zoneId))
        {
            var zone = result.Zones.SingleOrDefault(x => string.Equals(x.ZoneId, zoneId, StringComparison.Ordinal))
                ?? throw new ArgumentOutOfRangeException(nameof(zoneId), zoneId, "Zone id not found in thermal-balance result.");
            return new[] { EpbResultQuantity.HeatingNeed, EpbResultQuantity.CoolingNeed }.Concat(AvailableQuantities(zone)).Distinct().ToArray();
        }
        var common = new HashSet<EpbResultQuantity>(new[] { EpbResultQuantity.HeatingNeed, EpbResultQuantity.CoolingNeed });
        if (result.Zones.All(x => x.Hourly is not null))
        {
            var hourlyCommon = new HashSet<EpbResultQuantity>(AvailableQuantities(result.Zones[0]));
            foreach (var zone in result.Zones.Skip(1)) hourlyCommon.IntersectWith(AvailableQuantities(zone));
            hourlyCommon.RemoveWhere(q => !IsAdditive(q));
            common.UnionWith(hourlyCommon);
        }
        return common.OrderBy(x => x).ToArray();
    }

    public static IReadOnlyList<EpbResultQuantity> AvailableQuantities(EpbThermalBalanceZoneResult zone)
    {
        var h = zone.Hourly;
        if (h is null) return Array.Empty<EpbResultQuantity>();
        var result = new List<EpbResultQuantity>
        {
            EpbResultQuantity.SignedThermalLoad,
            EpbResultQuantity.HeatingLoad,
            EpbResultQuantity.CoolingLoad,
            EpbResultQuantity.OperativeTemperature,
            EpbResultQuantity.AirTemperature,
            EpbResultQuantity.MeanRadiantTemperature,
            EpbResultQuantity.SolarGain,
        };
        if (h.FreeFloatingOperativeTemperatureCelsius is not null) result.Add(EpbResultQuantity.FreeFloatingOperativeTemperature);
        if (h.RelativeHumidityPercent is not null) result.Add(EpbResultQuantity.RelativeHumidity);
        if (h.HumidificationLoadWatts is not null) result.Add(EpbResultQuantity.HumidificationLoad);
        if (h.DehumidificationLoadWatts is not null) result.Add(EpbResultQuantity.DehumidificationLoad);
        return result;
    }

    public static bool IsPowerQuantity(EpbResultQuantity quantity) => quantity is
        EpbResultQuantity.SignedThermalLoad or
        EpbResultQuantity.HeatingLoad or
        EpbResultQuantity.CoolingLoad or
        EpbResultQuantity.HumidificationLoad or
        EpbResultQuantity.DehumidificationLoad or
        EpbResultQuantity.SolarGain;

    public static bool IsAdditive(EpbResultQuantity quantity) => IsPowerQuantity(quantity);

    private static EpbTimeSeries ReadZone(EpbThermalBalanceZoneResult zone, EpbResultQuantity quantity, EpbSourceReference? source)
    {
        var h = zone.Hourly ?? throw new InvalidOperationException($"Zone '{zone.ZoneId}' has no hourly thermal-balance result.");
        h.Validate();
        IReadOnlyList<double> values;
        string unit;
        switch (quantity)
        {
            case EpbResultQuantity.SignedThermalLoad:
                values = h.SignedLoadWatts;
                unit = "W";
                break;
            case EpbResultQuantity.HeatingLoad:
                values = h.SignedLoadWatts.Select(x => Math.Max(0d, x)).ToArray();
                unit = "W";
                break;
            case EpbResultQuantity.CoolingLoad:
                values = h.SignedLoadWatts.Select(x => Math.Max(0d, -x)).ToArray();
                unit = "W";
                break;
            case EpbResultQuantity.OperativeTemperature:
                values = h.OperativeTemperatureCelsius;
                unit = "°C";
                break;
            case EpbResultQuantity.AirTemperature:
                values = h.AirTemperatureCelsius;
                unit = "°C";
                break;
            case EpbResultQuantity.MeanRadiantTemperature:
                values = h.MeanRadiantTemperatureCelsius;
                unit = "°C";
                break;
            case EpbResultQuantity.FreeFloatingOperativeTemperature:
                values = h.FreeFloatingOperativeTemperatureCelsius ?? throw Missing(zone.ZoneId, quantity);
                unit = "°C";
                break;
            case EpbResultQuantity.RelativeHumidity:
                values = h.RelativeHumidityPercent ?? throw Missing(zone.ZoneId, quantity);
                unit = "%";
                break;
            case EpbResultQuantity.HumidificationLoad:
                values = h.HumidificationLoadWatts ?? throw Missing(zone.ZoneId, quantity);
                unit = "W";
                break;
            case EpbResultQuantity.DehumidificationLoad:
                values = h.DehumidificationLoadWatts ?? throw Missing(zone.ZoneId, quantity);
                unit = "W";
                break;
            case EpbResultQuantity.SolarGain:
                values = h.SolarGainWatts;
                unit = "W";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, null);
        }

        var diagnostics = new[]
        {
            $"ZONE_SCOPE:{zone.ZoneId}:{quantity}",
            $"REPORTING_RANGE:{h.InitializationHours}..{h.InitializationHours + h.AnnualHours - 1}",
        };
        var series = new EpbTimeSeries(
            EpbResultScopeKind.Zone,
            zone.ZoneId,
            quantity,
            unit,
            values,
            h.InitializationHours,
            h.AnnualHours,
            h.MonthIndexOneBased,
            source,
            diagnostics);
        series.Validate();
        return series;
    }

    private static Exception Missing(string zoneId, EpbResultQuantity quantity) =>
        new InvalidOperationException($"Quantity '{quantity}' is not available for zone '{zoneId}'. The active thermal method did not calculate this vector; no synthetic values are generated.");

    private static void EnsureAligned(IReadOnlyList<EpbTimeSeries> series)
    {
        if (series.Count == 0) throw new InvalidOperationException("No zone series are available.");
        var first = series[0];
        foreach (var row in series.Skip(1))
        {
            if (row.Values.Count != first.Values.Count || row.InitializationCount != first.InitializationCount || row.ReportingCount != first.ReportingCount)
                throw new InvalidOperationException("Zone time series are not aligned; building aggregation is not permitted.");
            if ((row.MonthIndexOneBased is null) != (first.MonthIndexOneBased is null))
                throw new InvalidOperationException("Zone month-index vectors are not aligned.");
            if (row.MonthIndexOneBased is not null && !row.MonthIndexOneBased.SequenceEqual(first.MonthIndexOneBased!))
                throw new InvalidOperationException("Zone month-index vectors differ; building aggregation is not permitted.");
        }
    }
}
