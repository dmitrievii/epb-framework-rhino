using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// Stage 6E.5: PHYSICAL accounting only. Reconciles the H5058-1 Eq.(61) delivered
/// purchased chilled-energy series with independently evidenced EN15316-4-5 meters.
/// NO national H5050 carrier, primary energy or CO2 factor is inferred or posted.
/// </summary>
public sealed record H5058DistrictCoolingMeterEvidence(
    H5050ScenarioKind Scenario, string ZoneId, string DistrictEnergySystemId,
    string NetworkBoundaryId, string SupplierId, string MeterId,
    IReadOnlyList<string> Periods, MonthlyValues<EnergyKWh> H5058PurchasedChilledKilowattHours,
    MonthlyValues<EnergyKWh> BuildingMeterKilowattHours,
    MonthlyValues<EnergyKWh> BuildingSideElectricAuxiliaryKilowattHours,
    string Status = "PHYSICALLY_RECONCILED_NATIONAL_H5050_HOLD")
{
    /// <summary>Meter minus normative H5058 Eq.(25) energy. Not an extra energy posting.</summary>
    public MonthlyValues<EnergyKWh> MonthlyMeterMinusModeledKilowattHours { get; init; } = MonthlyValues<EnergyKWh>.Zero;
}

public static class H5058NativeDistrictCoolingBoundary
{
    private static void Need(bool ok, string code, string reason)
    {
        if (!ok) throw new InvalidOperationException("EN45-6E5-" + code + ": " + reason);
    }
    private static bool Close(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8 * Math.Max(1.0, Math.Max(Math.Abs(a),Math.Abs(b)));

    /// <summary>Reconciliation is deliberately a side-channel, never H5050 posting.</summary>
    public static IReadOnlyList<H5058DistrictCoolingMeterEvidence> Reconcile(
        H5058CoolingResult cooling,
        IReadOnlyList<H5050NativeDistrictEnergyCandidate> candidates,
        H5050ScenarioKind scenario,
        bool requireModeledAndMeterAgreement = true)
    {
        ArgumentNullException.ThrowIfNull(cooling);
        ArgumentNullException.ThrowIfNull(candidates);
        Need(cooling.IsCalculated && cooling.SourceSurfaceClosed && cooling.FinalEnergyIntegrated,
            "H5058_RESULT", "overall H5058 cooling calculation must be physically source-closed with no error diagnostics");
        Need(scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.RealReferenceClimate,
            "SCENARIO", "physical receipts require a real site/reference scenario");
        var selected = candidates.Where(x => x.Scenario == scenario).ToArray();
        Need(selected.Length > 0, "SOURCE_MISSING", "district-cooling source and physical meter not present");
        Need(selected.All(x => x.Frozen?.Authoring.DeliveredCarrier == En15316Part45DistrictCarrier.DistrictCooling),
            "WRONG_CARRIER", "all receipts must identify physical district cooling, not district heat");
        var meters = new HashSet<string>(StringComparer.Ordinal);
        var zones = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<H5058DistrictCoolingMeterEvidence>();
        foreach (var c in selected)
        {
            En15316Part45FrozenDistrictEnergyValidator.Validate(c.Frozen);
            var a = c.Frozen.Authoring;
            Need(meters.Add(a.BuildingDeliveryMeterId) && zones.Add(c.ZoneId), "DUPLICATE",
                "physical chilled-water meter and zone must be unique within the scenario");
            Need(a.TimeStep == En15316Part45TimeStep.Monthly, "TIMESTEP", "monthly H5058 meter series required");
            Need(c.MonthlyDeliveries is {Count: 12} && c.MonthlyIndicators is {Count:12} &&
                 c.MonthPeriodKeys is {Count:12}, "PERIODS", "twelve explicit monthly receipts and matching source indicators required");
            var zone = cooling.Zones.SingleOrDefault(x => x.ZoneId.Value == c.ZoneId);
            Need(zone != null && cooling.Zones.Count(x => x.ZoneId.Value == c.ZoneId)==1,
                "ZONE", "exactly one H5058 physical cooling zone must own the meter");
            Need(zone!.Eq61To64 is {SourceInputsClosed: true} && zone.SourceInputsClosed,
                "H5058_SOURCE", "H5058 Eq.61 to Eq.64 must have a closed physical source");
            var series = zone.Eq61To64!.MonthlyDistrictCoolingEnergy;
            var meter = new double[12];
            var year = c.MonthPeriodKeys![0]?.Length >= 4 ? c.MonthPeriodKeys[0][..4] : string.Empty;
            Need(year.Length==4 && year.All(char.IsDigit), "PERIODS", "valid year is required");
            for (var i=0;i<12;i++)
            {
                var period = year + "-" + (i+1).ToString("D2",System.Globalization.CultureInfo.InvariantCulture);
                Need(c.MonthPeriodKeys[i] == period, "PERIODS", "12 ordered months of the same calendar year required");
                var receipt = c.MonthlyDeliveries[i];
                var indicator = c.MonthlyIndicators[i];
                Need(receipt != null && indicator != null, "MISSING_RECEIPT", "null monthly receipt/indicator");
                En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(c.Frozen,receipt!);
                Need(receipt!.BuildingServiceOwnerId == c.ZoneId &&
                     receipt.ClimateScenarioId == scenario.ToString() &&
                     receipt.MeterOrDesignDataReceipt.Contains(period,StringComparison.Ordinal),
                     "SOURCE_ID", "meter, service owner, scenario and accounting month must be identified");
                Need(indicator!.ClimateScenarioId == scenario.ToString() &&
                     indicator.DistrictEnergySystemId == a.DistrictEnergySystemId &&
                     indicator.BuildingDeliveryMeterId == a.BuildingDeliveryMeterId &&
                     indicator.TimeStep == a.TimeStep &&
                     Close(indicator.DeliveredKilowattHours,receipt.DeliveredKilowattHours),
                     "INDICATOR", "supplier indicator and physical receipt must refer to identical delivered kWh");
                if (requireModeledAndMeterAgreement)
                    Need(Close(receipt.DeliveredKilowattHours,series[i]),"PHYSICAL_BALANCE",
                        "H5058 normative modeled chilled energy differs from the metered building delivery, " + period);
                meter[i] = receipt.DeliveredKilowattHours;
            }
            var auxiliaries = new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i =>
                zone.Eq61To64.MonthlyHeatRejectionElectricity[i] + zone.Eq61To64.MonthlyRltPumpElectricity[i] +
                zone.Eq61To64.MonthlyStaticPumpElectricity[i] + zone.Eq61To64.MonthlyRoomFanElectricity[i] +
                zone.Eq61To64.MonthlyAirTransportCoolingElectricity[i]));
            result.Add(new(scenario,c.ZoneId,a.DistrictEnergySystemId,a.DistrictNetworkBoundaryId,a.SupplierId,
                a.BuildingDeliveryMeterId,c.MonthPeriodKeys.ToArray(),series,new MonthlyValues<EnergyKWh>(meter),auxiliaries,
                requireModeledAndMeterAgreement
                    ? "MODEL_METER_SAME_BASIS_RECONCILED_NATIONAL_FACTOR_UNDECIDED"
                    : "MODEL_AND_METER_RETAINED_SEPARATELY_NO_INFERRED_NATIONAL_FACTOR")
            {
                MonthlyMeterMinusModeledKilowattHours = new MonthlyValues<EnergyKWh>(
                    Enumerable.Range(0,12).Select(i=>meter[i]-series[i]))
            });
        }
        var physicalZones = cooling.Zones.Where(z => z.Eq61To64?.MonthlyDistrictCoolingEnergy.AnnualSum > 1e-12)
            .Select(z=>z.ZoneId.Value).ToHashSet(StringComparer.Ordinal);
        Need(physicalZones.SetEquals(zones), "ZONE_COVERAGE", "all and only physical district-cooled zones must have their own meter");
        return result;
    }
}
