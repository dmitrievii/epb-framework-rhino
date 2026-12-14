using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

public enum EpbThermalBalanceMethod
{
    Monthly,
    Hourly,
    /// <summary>Superseded ISO 13790:2008 Annex C simple-hourly 5R1C compatibility/research route; never an AT2025 certification method.</summary>
    Legacy5R1C,
}

public sealed record EpbThermalBalanceMonthResult(
    int Month,
    double HeatingNeedKilowattHours,
    double CoolingNeedKilowattHours,
    double? HeatTransferHeatingKilowattHours,
    double? HeatTransferCoolingKilowattHours,
    double? HeatGainsHeatingKilowattHours,
    double? HeatGainsCoolingKilowattHours,
    double? HeatingGainUtilizationFactor,
    double? CoolingHeatTransferUtilizationFactor,
    double? HeatingTimeConstantHours,
    double? CoolingTimeConstantHours,
    double? CoolingIntermittencyReductionFactor,
    double? NationalCoolingCorrectionFactor,
    string? HeatingBranch = null,
    string? CoolingBranch = null)
{
    /// <summary>Optional monthly heating balance ratio gamma_H as calculated by the owning monthly method.</summary>
    public double? HeatingBalanceRatio { get; init; }
    /// <summary>Optional monthly cooling balance ratio gamma_C as calculated by the owning monthly method.</summary>
    public double? CoolingBalanceRatio { get; init; }
    /// <summary>Optional monthly heating numerical parameter a_H as calculated by the owning monthly method.</summary>
    public double? HeatingNumericalParameter { get; init; }
    /// <summary>Optional monthly cooling numerical parameter a_C as calculated by the owning monthly method.</summary>
    public double? CoolingNumericalParameter { get; init; }

    public void Validate()
    {
        if (Month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(Month));
        FiniteNonNegative(HeatingNeedKilowattHours, nameof(HeatingNeedKilowattHours));
        FiniteNonNegative(CoolingNeedKilowattHours, nameof(CoolingNeedKilowattHours));
        OptionalFinite(HeatTransferHeatingKilowattHours, nameof(HeatTransferHeatingKilowattHours));
        OptionalFinite(HeatTransferCoolingKilowattHours, nameof(HeatTransferCoolingKilowattHours));
        OptionalFinite(HeatGainsHeatingKilowattHours, nameof(HeatGainsHeatingKilowattHours));
        OptionalFinite(HeatGainsCoolingKilowattHours, nameof(HeatGainsCoolingKilowattHours));
        OptionalFinite(HeatingGainUtilizationFactor, nameof(HeatingGainUtilizationFactor));
        OptionalFinite(CoolingHeatTransferUtilizationFactor, nameof(CoolingHeatTransferUtilizationFactor));
        OptionalFinite(HeatingTimeConstantHours, nameof(HeatingTimeConstantHours));
        OptionalFinite(CoolingTimeConstantHours, nameof(CoolingTimeConstantHours));
        OptionalFinite(HeatingBalanceRatio, nameof(HeatingBalanceRatio));
        OptionalFinite(CoolingBalanceRatio, nameof(CoolingBalanceRatio));
        OptionalFinite(HeatingNumericalParameter, nameof(HeatingNumericalParameter));
        OptionalFinite(CoolingNumericalParameter, nameof(CoolingNumericalParameter));
        if (CoolingIntermittencyReductionFactor is { } red && (!double.IsFinite(red) || red < 0d || red > 1d))
            throw new ArgumentOutOfRangeException(nameof(CoolingIntermittencyReductionFactor), "ISO 52016 a_C,red must be within 0..1.");
        if (NationalCoolingCorrectionFactor is { } national && (!double.IsFinite(national) || national < 0d))
            throw new ArgumentOutOfRangeException(nameof(NationalCoolingCorrectionFactor));
    }

    private static void FiniteNonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0d) throw new ArgumentOutOfRangeException(name);
    }

    private static void OptionalFinite(double? value, string name)
    {
        if (value is { } x && !double.IsFinite(x)) throw new ArgumentOutOfRangeException(name);
    }
}

public sealed record EpbThermalBalanceHourlyResult(
    IReadOnlyList<double> SignedLoadWatts,
    IReadOnlyList<double> OperativeTemperatureCelsius,
    IReadOnlyList<double> AirTemperatureCelsius,
    IReadOnlyList<double> MeanRadiantTemperatureCelsius,
    IReadOnlyList<double> SolarGainWatts,
    int InitializationHours,
    int AnnualHours)
{
    /// <summary>Optional free-floating operative temperature before heating/cooling load is imposed.</summary>
    public IReadOnlyList<double>? FreeFloatingOperativeTemperatureCelsius { get; init; }
    /// <summary>Actual unmet temperature after capacity-limited dispatch (K), not kWh of normative need.</summary>
    public IReadOnlyList<double>? UnmetHeatingSetpointKelvin { get; init; }
    public IReadOnlyList<double>? UnmetCoolingSetpointKelvin { get; init; }
    public IReadOnlyList<double>? RelativeHumidityPercent { get; init; }
    public IReadOnlyList<double>? HumidificationLoadWatts { get; init; }
    public IReadOnlyList<double>? DehumidificationLoadWatts { get; init; }
    public IReadOnlyList<int>? MonthIndexOneBased { get; init; }

    public void Validate()
    {
        if (InitializationHours < 0 || AnnualHours <= 0) throw new ArgumentOutOfRangeException(nameof(AnnualHours));
        var n = SignedLoadWatts.Count;
        if (n != InitializationHours + AnnualHours) throw new InvalidOperationException("Hourly result length must equal initialization + annual hours.");
        if (OperativeTemperatureCelsius.Count != n || AirTemperatureCelsius.Count != n || MeanRadiantTemperatureCelsius.Count != n || SolarGainWatts.Count != n)
            throw new InvalidOperationException("All hourly result vectors must have identical length.");
        foreach (var series in new[] { SignedLoadWatts, OperativeTemperatureCelsius, AirTemperatureCelsius, MeanRadiantTemperatureCelsius, SolarGainWatts })
            if (series.Any(x => !double.IsFinite(x))) throw new InvalidOperationException("Hourly result contains a non-finite value.");
        OptionalSeries(FreeFloatingOperativeTemperatureCelsius, n, nameof(FreeFloatingOperativeTemperatureCelsius));
        OptionalSeries(UnmetHeatingSetpointKelvin,n,nameof(UnmetHeatingSetpointKelvin));
        OptionalSeries(UnmetCoolingSetpointKelvin,n,nameof(UnmetCoolingSetpointKelvin));
        if(UnmetHeatingSetpointKelvin?.Any(x=>x<0)==true || UnmetCoolingSetpointKelvin?.Any(x=>x<0)==true)
            throw new InvalidOperationException("Unmet temperature setpoint deviation cannot be negative");
        OptionalSeries(RelativeHumidityPercent, n, nameof(RelativeHumidityPercent));
        OptionalSeries(HumidificationLoadWatts, n, nameof(HumidificationLoadWatts));
        OptionalSeries(DehumidificationLoadWatts, n, nameof(DehumidificationLoadWatts));
        if (RelativeHumidityPercent is { } rh && rh.Any(x => x < 0d || x > 100d)) throw new InvalidOperationException("Relative humidity must be within 0..100 %. ");
        if (MonthIndexOneBased is { } months && (months.Count != n || months.Any(x => x is < 1 or > 12)))
            throw new InvalidOperationException("MonthIndexOneBased must contain one value 1..12 per hourly sample.");
    }

    private static void OptionalSeries(IReadOnlyList<double>? values, int n, string name)
    {
        if (values is null) return;
        if (values.Count != n) throw new InvalidOperationException($"{name} must contain {n} values.");
        if (values.Any(x => !double.IsFinite(x))) throw new InvalidOperationException($"{name} contains a non-finite value.");
    }
}

public sealed record EpbThermalBalanceZoneMetadata(
    string ZoneId,
    string ZoneName,
    string UsageProfileId,
    string UsageGroup,
    string RegulatoryPartitionId,
    double FloorAreaSquareMetres)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ZoneId)) throw new ArgumentException("ZoneId is required.", nameof(ZoneId));
        if (string.IsNullOrWhiteSpace(UsageProfileId)) throw new ArgumentException("UsageProfileId is required.", nameof(UsageProfileId));
        if (!(FloorAreaSquareMetres > 0d) || !double.IsFinite(FloorAreaSquareMetres))
            throw new ArgumentOutOfRangeException(nameof(FloorAreaSquareMetres), "Zone floor area must be finite and > 0.");
    }
}

public sealed record EpbThermalBalanceZoneResult(
    string ZoneId,
    IReadOnlyList<EpbThermalBalanceMonthResult> Months,
    double AnnualHeatingNeedKilowattHours,
    double AnnualCoolingNeedKilowattHours,
    double? PeakHeatingLoadWatts = null,
    double? PeakCoolingLoadWatts = null,
    EpbThermalBalanceHourlyResult? Hourly = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ZoneId)) throw new ArgumentException("ZoneId is required.", nameof(ZoneId));
        if (Months.Count != 12 || !Months.Select(x => x.Month).OrderBy(x => x).SequenceEqual(Enumerable.Range(1, 12)))
            throw new InvalidOperationException("A thermal-balance zone must contain each month 1..12 exactly once.");
        foreach (var month in Months) month.Validate();
        if (!double.IsFinite(AnnualHeatingNeedKilowattHours) || AnnualHeatingNeedKilowattHours < 0d) throw new ArgumentOutOfRangeException(nameof(AnnualHeatingNeedKilowattHours));
        if (!double.IsFinite(AnnualCoolingNeedKilowattHours) || AnnualCoolingNeedKilowattHours < 0d) throw new ArgumentOutOfRangeException(nameof(AnnualCoolingNeedKilowattHours));
        if (Math.Abs(Months.Sum(x => x.HeatingNeedKilowattHours) - AnnualHeatingNeedKilowattHours) > 1e-7)
            throw new InvalidOperationException("Annual heating need must equal the sum of the twelve monthly rows.");
        if (Math.Abs(Months.Sum(x => x.CoolingNeedKilowattHours) - AnnualCoolingNeedKilowattHours) > 1e-7)
            throw new InvalidOperationException("Annual cooling need must equal the sum of the twelve monthly rows.");
        if (PeakHeatingLoadWatts is { } ph && (!double.IsFinite(ph) || ph < 0d)) throw new ArgumentOutOfRangeException(nameof(PeakHeatingLoadWatts));
        if (PeakCoolingLoadWatts is { } pc && (!double.IsFinite(pc) || pc < 0d)) throw new ArgumentOutOfRangeException(nameof(PeakCoolingLoadWatts));
        Hourly?.Validate();
    }
}

/// <summary>Country-neutral downstream contract for monthly or hourly building thermal-balance results.</summary>
public sealed record EpbThermalBalanceResult(
    string ProfileId,
    EpbThermalBalanceMethod Method,
    string TimeBasis,
    string MethodOwner,
    IReadOnlyList<EpbThermalBalanceZoneResult> Zones,
    double AnnualHeatingNeedKilowattHours,
    double AnnualCoolingNeedKilowattHours,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<EpbSourceReference> Sources)
{
    /// <summary>Optional but required by the EAW M2 closure path: exact stable ZoneId metadata used by result readers and mixed-use reporting.</summary>
    public IReadOnlyDictionary<string,EpbThermalBalanceZoneMetadata> ZoneMetadataByZoneId { get; init; }
        = new Dictionary<string,EpbThermalBalanceZoneMetadata>(StringComparer.Ordinal);

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ProfileId)) throw new ArgumentException("ProfileId is required.", nameof(ProfileId));
        if (string.IsNullOrWhiteSpace(TimeBasis)) throw new ArgumentException("TimeBasis is required.", nameof(TimeBasis));
        if (string.IsNullOrWhiteSpace(MethodOwner)) throw new ArgumentException("MethodOwner is required.", nameof(MethodOwner));
        if (Zones.Count == 0) throw new InvalidOperationException("At least one thermal zone is required.");
        foreach (var zone in Zones) zone.Validate();
        var heating = Zones.Sum(x => x.AnnualHeatingNeedKilowattHours);
        var cooling = Zones.Sum(x => x.AnnualCoolingNeedKilowattHours);
        if (Math.Abs(heating - AnnualHeatingNeedKilowattHours) > 1e-7) throw new InvalidOperationException("Building annual heating total does not equal zone sum.");
        if (Math.Abs(cooling - AnnualCoolingNeedKilowattHours) > 1e-7) throw new InvalidOperationException("Building annual cooling total does not equal zone sum.");
        if (ZoneMetadataByZoneId.Count > 0)
        {
            var expected = Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var actual = ZoneMetadataByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
                throw new InvalidOperationException("Zone metadata must cover exactly the thermal-balance ZoneId set.");
            foreach (var (zoneId, metadata) in ZoneMetadataByZoneId)
            {
                metadata.Validate();
                if (!string.Equals(zoneId, metadata.ZoneId, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Zone metadata key '{zoneId}' does not match metadata ZoneId '{metadata.ZoneId}'.");
            }
        }
    }
}
