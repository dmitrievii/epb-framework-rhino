using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

/// <summary>
/// Zone-specific gains produced by future H 5056 and H 5059 modules. Validation fixtures may supply
/// these values directly. LightingHeatGains represents the prepared monthly cooling-case lighting term
/// of equation (65); equation (64) applies the factor 0.5. Residential projects must leave it zero because
/// equation (63) already includes artificial lighting. Missing zones are interpreted as zero transfer.
/// </summary>
public sealed record ZoneExternalBalanceTransfer(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> RecoverableDomesticHotWaterLosses,
    MonthlyValues<EnergyKWh> LightingHeatGains,
    string SourceId);

public sealed record ExternalBalanceTransfers
{
    public IReadOnlyList<ZoneExternalBalanceTransfer> ZoneTransfers { get; init; }

    public ExternalBalanceTransfers(IReadOnlyList<ZoneExternalBalanceTransfer>? zoneTransfers = null)
    {
        ZoneTransfers = (zoneTransfers ?? Array.Empty<ZoneExternalBalanceTransfer>()).ToArray();
    }

    public static ExternalBalanceTransfers Empty { get; } = new();
}
