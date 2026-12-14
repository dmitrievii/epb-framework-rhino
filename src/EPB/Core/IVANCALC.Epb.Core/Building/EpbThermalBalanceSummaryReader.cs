namespace IVANCALC.Epb.Core.Building;

/// <summary>
/// Unified zone/building summary over the common M2 thermal-balance result. No recalculation of building
/// physics is performed: monthly useful needs are read from the twelve authoritative zone rows and building
/// values are exact additive aggregates. When hourly data exist, building peaks are taken from the simultaneous
/// sum of zone loads, never from the sum of independent zone peaks.
/// </summary>
public sealed record EpbThermalBalanceScopeSummary(
    EpbResultScopeKind ScopeKind,
    string ScopeId,
    string? UsageProfileId,
    string? UsageGroup,
    string? RegulatoryPartitionId,
    double? FloorAreaSquareMetres,
    IReadOnlyList<double> MonthlyHeatingNeedKilowattHours,
    IReadOnlyList<double> MonthlyCoolingNeedKilowattHours,
    double AnnualHeatingNeedKilowattHours,
    double AnnualCoolingNeedKilowattHours,
    double? PeakHeatingLoadWatts,
    double? PeakCoolingLoadWatts)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ScopeId)) throw new ArgumentException("ScopeId is required.", nameof(ScopeId));
        if (MonthlyHeatingNeedKilowattHours.Count != 12 || MonthlyCoolingNeedKilowattHours.Count != 12)
            throw new InvalidOperationException("Thermal summary must contain twelve heating and cooling months.");
        if (MonthlyHeatingNeedKilowattHours.Concat(MonthlyCoolingNeedKilowattHours).Any(x => !double.IsFinite(x) || x < 0d))
            throw new InvalidOperationException("Monthly thermal needs must be finite and non-negative.");
        if (Math.Abs(MonthlyHeatingNeedKilowattHours.Sum() - AnnualHeatingNeedKilowattHours) > 1e-7)
            throw new InvalidOperationException("Annual heating summary must equal the twelve-month sum.");
        if (Math.Abs(MonthlyCoolingNeedKilowattHours.Sum() - AnnualCoolingNeedKilowattHours) > 1e-7)
            throw new InvalidOperationException("Annual cooling summary must equal the twelve-month sum.");
        if (FloorAreaSquareMetres is { } area && (!(area > 0d) || !double.IsFinite(area)))
            throw new InvalidOperationException("Summary floor area must be finite and > 0 when present.");
        if (PeakHeatingLoadWatts is { } ph && (!double.IsFinite(ph) || ph < 0d)) throw new InvalidOperationException("Peak heating load must be finite and non-negative.");
        if (PeakCoolingLoadWatts is { } pc && (!double.IsFinite(pc) || pc < 0d)) throw new InvalidOperationException("Peak cooling load must be finite and non-negative.");
    }
}

public sealed record EpbThermalBalanceSummarySet(
    EpbThermalBalanceScopeSummary Building,
    IReadOnlyList<EpbThermalBalanceScopeSummary> Zones)
{
    public void Validate()
    {
        Building.Validate();
        if (Zones.Count == 0) throw new InvalidOperationException("At least one zone summary is required.");
        foreach (var zone in Zones) zone.Validate();
        if (Zones.Any(x => x.ScopeKind != EpbResultScopeKind.Zone) || Building.ScopeKind != EpbResultScopeKind.Building)
            throw new InvalidOperationException("Thermal summary scopes are inconsistent.");
        if (Zones.GroupBy(x => x.ScopeId, StringComparer.Ordinal).Any(g => g.Count() > 1))
            throw new InvalidOperationException("Duplicate stable ZoneId in thermal summaries.");
        for (var m = 0; m < 12; m++)
        {
            if (!Close(Building.MonthlyHeatingNeedKilowattHours[m], Zones.Sum(x => x.MonthlyHeatingNeedKilowattHours[m])))
                throw new InvalidOperationException($"Building heating month {m + 1} does not equal exact zone sum.");
            if (!Close(Building.MonthlyCoolingNeedKilowattHours[m], Zones.Sum(x => x.MonthlyCoolingNeedKilowattHours[m])))
                throw new InvalidOperationException($"Building cooling month {m + 1} does not equal exact zone sum.");
        }
        if (!Close(Building.AnnualHeatingNeedKilowattHours, Zones.Sum(x => x.AnnualHeatingNeedKilowattHours)))
            throw new InvalidOperationException("Building annual heating summary does not equal exact zone sum.");
        if (!Close(Building.AnnualCoolingNeedKilowattHours, Zones.Sum(x => x.AnnualCoolingNeedKilowattHours)))
            throw new InvalidOperationException("Building annual cooling summary does not equal exact zone sum.");
        if (Building.FloorAreaSquareMetres is { } area && Zones.All(x => x.FloorAreaSquareMetres.HasValue) &&
            !Close(area, Zones.Sum(x => x.FloorAreaSquareMetres!.Value)))
            throw new InvalidOperationException("Building summary floor area does not equal exact zone sum.");
    }

    private static bool Close(double a, double b) => Math.Abs(a - b) <= 1e-7 * Math.Max(1d, Math.Max(Math.Abs(a), Math.Abs(b)));
}

public static class EpbThermalBalanceSummaryReader
{
    public static EpbThermalBalanceSummarySet Read(EpbThermalBalanceResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        result.Validate();
        var zones = result.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal).Select(z => Zone(result, z)).ToArray();
        var h = Enumerable.Range(0, 12).Select(m => zones.Sum(z => z.MonthlyHeatingNeedKilowattHours[m])).ToArray();
        var c = Enumerable.Range(0, 12).Select(m => zones.Sum(z => z.MonthlyCoolingNeedKilowattHours[m])).ToArray();
        double? area = zones.All(z => z.FloorAreaSquareMetres.HasValue) ? zones.Sum(z => z.FloorAreaSquareMetres!.Value) : null;
        double? peakH = null, peakC = null;
        if (result.Zones.All(z => z.Hourly is not null))
        {
            var bh = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.HeatingLoad).ReportingValues();
            var bc = EpbThermalBalanceSeriesReader.ReadBuilding(result, EpbResultQuantity.CoolingLoad).ReportingValues();
            peakH = bh.Count == 0 ? 0d : bh.Max();
            peakC = bc.Count == 0 ? 0d : bc.Max();
        }
        var building = new EpbThermalBalanceScopeSummary(
            EpbResultScopeKind.Building, "Building", null, null, null, area, h, c,
            h.Sum(), c.Sum(), peakH, peakC);
        var set = new EpbThermalBalanceSummarySet(building, zones);
        set.Validate();
        return set;
    }

    private static EpbThermalBalanceScopeSummary Zone(EpbThermalBalanceResult result, EpbThermalBalanceZoneResult zone)
    {
        result.ZoneMetadataByZoneId.TryGetValue(zone.ZoneId, out var metadata);
        var h = zone.Months.OrderBy(x => x.Month).Select(x => x.HeatingNeedKilowattHours).ToArray();
        var c = zone.Months.OrderBy(x => x.Month).Select(x => x.CoolingNeedKilowattHours).ToArray();
        return new EpbThermalBalanceScopeSummary(
            EpbResultScopeKind.Zone, zone.ZoneId,
            metadata?.UsageProfileId, metadata?.UsageGroup, metadata?.RegulatoryPartitionId, metadata?.FloorAreaSquareMetres,
            h, c, zone.AnnualHeatingNeedKilowattHours, zone.AnnualCoolingNeedKilowattHours,
            zone.PeakHeatingLoadWatts, zone.PeakCoolingLoadWatts);
    }
}
