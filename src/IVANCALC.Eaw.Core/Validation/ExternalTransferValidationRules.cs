namespace IVANCALC.Eaw.Core.Validation;

internal static class ExternalTransferValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        var transfers = c.Project.ExternalBalanceTransfers?.ZoneTransfers;
        if (transfers is null)
        {
            c.Error("EAW-XFER-001", "External balance-transfer collection is required.", null, "externalBalanceTransfers");
            return;
        }
        var zones = new HashSet<string>(StringComparer.Ordinal);
        foreach (var transfer in transfers)
        {
            var zoneId = transfer.ZoneId.Value;
            c.RequireKnownZone(zoneId, zoneId, $"externalBalanceTransfers.zoneTransfers[{zoneId}].zoneId");
            if (!zones.Add(zoneId))
                c.Error("EAW-XFER-002", $"External balance transfers contain duplicate entries for zone '{zoneId}'.", zoneId, "externalBalanceTransfers.zoneTransfers");
            c.RequireText(transfer.SourceId, "EAW-XFER-003", $"External balance transfer for zone '{zoneId}' requires a source identifier.", zoneId, $"externalBalanceTransfers.zoneTransfers[{zoneId}].sourceId");
            ValidateNonNegative(c, transfer.RecoverableDomesticHotWaterLosses, zoneId, "recoverableDomesticHotWaterLosses");
            ValidateNonNegative(c, transfer.LightingHeatGains, zoneId, "lightingHeatGains");
        }
    }

    private static void ValidateNonNegative<TUnit>(
        ProjectValidationContext c,
        IVANCALC.Eaw.Core.Primitives.MonthlyValues<TUnit> values,
        string zoneId,
        string property)
        where TUnit : struct, IVANCALC.Eaw.Core.Primitives.IMonthlyUnit
    {
        for (var i = 0; i < values.Count; i++)
            if (values[i] < 0.0)
                c.Error("EAW-XFER-004", $"External balance transfer '{property}' for zone '{zoneId}' must be non-negative in month {i + 1}.", zoneId, $"externalBalanceTransfers.zoneTransfers[{zoneId}].{property}[{i}]");
    }
}
