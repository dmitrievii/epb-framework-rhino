using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

public enum EpbResultScopeKind
{
    Building,
    Zone,
    Surface,
}

public enum EpbResultQuantity
{
    SignedThermalLoad,
    HeatingLoad,
    CoolingLoad,
    HeatingNeed,
    CoolingNeed,
    OperativeTemperature,
    AirTemperature,
    MeanRadiantTemperature,
    FreeFloatingOperativeTemperature,
    RelativeHumidity,
    HumidificationLoad,
    DehumidificationLoad,
    SolarGain,
}

/// <summary>
/// Country-neutral typed time-series contract. Initialization samples are carried explicitly and are
/// excluded from reporting by default by downstream readers. Values are never silently mixed across
/// building/zone/surface scopes.
/// </summary>
public enum EpbTimeStepKind
{
    Hourly,
    Monthly,
}

public sealed record EpbTimeSeries(
    EpbResultScopeKind ScopeKind,
    string ScopeId,
    EpbResultQuantity Quantity,
    string Unit,
    IReadOnlyList<double> Values,
    int InitializationCount,
    int ReportingCount,
    IReadOnlyList<int>? MonthIndexOneBased,
    EpbSourceReference? Source = null,
    IReadOnlyList<string>? Diagnostics = null)
{
    public EpbTimeStepKind TimeStepKind { get; init; } = EpbTimeStepKind.Hourly;
    public int Count => Values.Count;
    public int ReportingStart => InitializationCount;
    public int ReportingEndExclusive => InitializationCount + ReportingCount;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ScopeId)) throw new ArgumentException("ScopeId is required.", nameof(ScopeId));
        if (string.IsNullOrWhiteSpace(Unit)) throw new ArgumentException("Unit is required.", nameof(Unit));
        if (InitializationCount < 0 || ReportingCount <= 0) throw new ArgumentOutOfRangeException(nameof(ReportingCount));
        if (Values.Count != InitializationCount + ReportingCount)
            throw new InvalidOperationException("Time-series length must equal initialization + reporting samples.");
        if (Values.Any(x => !double.IsFinite(x))) throw new InvalidOperationException("Time series contains non-finite values.");
        if (MonthIndexOneBased is { } months)
        {
            if (months.Count != Values.Count) throw new InvalidOperationException("Month index must match the time-series length.");
            if (months.Any(x => x is < 1 or > 12)) throw new InvalidOperationException("Month index must be in 1..12.");
        }
    }

    public IReadOnlyList<double> ReportingValues() => Values.Skip(InitializationCount).Take(ReportingCount).ToArray();

    public IReadOnlyList<double> MonthlyAggregate(bool energyFromPower = false, double secondsPerSample = 3600d)
    {
        if (MonthIndexOneBased is null) throw new InvalidOperationException("Monthly aggregation requires MonthIndexOneBased.");
        if (!(secondsPerSample > 0d) || !double.IsFinite(secondsPerSample)) throw new ArgumentOutOfRangeException(nameof(secondsPerSample));
        var totals = new double[12];
        var counts = new int[12];
        for (var i = ReportingStart; i < ReportingEndExclusive; i++)
        {
            var m = MonthIndexOneBased[i] - 1;
            if (energyFromPower) totals[m] += Values[i] * secondsPerSample / 3_600_000d; // W -> kWh
            else { totals[m] += Values[i]; counts[m]++; }
        }
        if (!energyFromPower)
            for (var m = 0; m < 12; m++) totals[m] = counts[m] == 0 ? 0d : totals[m] / counts[m];
        return totals;
    }
}
