using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage 4C.1: measured/sourced hourly terminal delivery and exclusive auxiliary owner ledger.
/// This is a physically bounded independent reconciliation, NOT an estimator of terminal
/// capacity from an ISO 52016 ideal-load or temperature-setpoint correction.
/// Positive heating/cooling quantities are separate service magnitudes (kWh per hour).
/// No output is implicitly summed into H505x or generation/final-energy accounts.
/// </summary>
public static class En15316Part2HourlyDeliveryRuntime
{
    public const string Boundary = "INDEPENDENT_SOURCED_TERMINAL_DELIVERY_NO_H505X_POSTING";
    public sealed record Hour(int Index, double RequiredHeatingKwh, double RequiredCoolingKwh,
        double AvailableHeatingKwh, double AvailableCoolingKwh, double DeliveredHeatingKwh,
        double DeliveredCoolingKwh, double UnmetHeatingKwh, double UnmetCoolingKwh);
    public sealed record Auxiliary(string DeviceId, string Owner, string Source, IReadOnlyList<double> PowerW,
        IReadOnlyList<double> OperatingFraction);
    public sealed record AuxiliaryResult(string DeviceId, string Owner, double AnnualKwh);
    public sealed record Result(string ZoneId, IReadOnlyList<Hour> Hours,
        double DeliveredHeatingKwh, double DeliveredCoolingKwh,
        double UnmetHeatingKwh, double UnmetCoolingKwh,
        IReadOnlyList<AuxiliaryResult> AuxiliaryByDevice, double EmissionOwnedAuxiliaryKwh,
        string Status, string Boundary);

    private static void Check(double value, string field)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new InvalidOperationException("EN2-4C1-001: finite nonnegative value required: " + field);
    }

    /// <summary>
    /// Requires explicitly measured/sourced terminal AVAILABLE energy at each time-step;
    /// this is not nameplate capacity or calculated generator energy. The system's physical
    /// dispatch must allocate simultaneous services before calling this method. No heating
    /// and cooling are dispatched within one hour in this terminal-only contract.
    /// </summary>
    public static Result Reconcile(string zoneId, IReadOnlyList<double> heatingNeedKwh,
        IReadOnlyList<double> coolingNeedKwh, IReadOnlyList<double> availableHeatingKwh,
        IReadOnlyList<double> availableCoolingKwh, string capacitySource,
        IReadOnlyList<Auxiliary> auxiliary)
    {
        if (string.IsNullOrWhiteSpace(zoneId) || string.IsNullOrWhiteSpace(capacitySource)
            || !(capacitySource.StartsWith("PRODUCT:", StringComparison.Ordinal)
              || capacitySource.StartsWith("MEASURED:", StringComparison.Ordinal)
              || capacitySource.StartsWith("MODEL:", StringComparison.Ordinal)))
            throw new InvalidOperationException("EN2-4C1-002: zone and traceable capacity source required.");
        ArgumentNullException.ThrowIfNull(heatingNeedKwh);
        ArgumentNullException.ThrowIfNull(coolingNeedKwh);
        ArgumentNullException.ThrowIfNull(availableHeatingKwh);
        ArgumentNullException.ThrowIfNull(availableCoolingKwh);
        ArgumentNullException.ThrowIfNull(auxiliary);
        int n = heatingNeedKwh.Count;
        if (n == 0 || coolingNeedKwh.Count != n || availableHeatingKwh.Count != n || availableCoolingKwh.Count != n)
            throw new InvalidOperationException("EN2-4C1-003: equal nonempty hourly vectors mandatory.");
        var hours = new Hour[n];
        for (int i = 0; i < n; i++)
        {
            double h = heatingNeedKwh[i], c = coolingNeedKwh[i], ah = availableHeatingKwh[i], ac = availableCoolingKwh[i];
            Check(h, "heating need"); Check(c, "cooling need");
            Check(ah, "heating capacity"); Check(ac, "cooling capacity");
            if (h > 0 && c > 0)
                throw new InvalidOperationException("EN2-4C1-004: simultaneous heating/cooling requires upstream dispatch.");
            double dh = Math.Min(h, ah), dc = Math.Min(c, ac);
            hours[i] = new Hour(i, h, c, ah, ac, dh, dc, h - dh, c - dc);
        }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var devices = new List<AuxiliaryResult>();
        foreach (var device in auxiliary)
        {
            if (device is null || string.IsNullOrWhiteSpace(device.DeviceId) || !seen.Add(device.DeviceId))
                throw new InvalidOperationException("EN2-4C1-005: each device ID has exactly one owner.");
            if (device.Owner is not ("EMISSION" or "DISTRIBUTION" or "VENTILATION" or "GENERATION" or "EXTERNAL"))
                throw new InvalidOperationException("EN2-4C1-006: explicit system owner mandatory.");
            if (string.IsNullOrWhiteSpace(device.Source) ||
                !(device.Source.StartsWith("PRODUCT:", StringComparison.Ordinal)
                  || device.Source.StartsWith("MEASURED:", StringComparison.Ordinal)
                  || device.Source.StartsWith("OPERATION:", StringComparison.Ordinal)))
                throw new InvalidOperationException("EN2-4C1-007: traceable electrical power/operation source mandatory.");
            if (device.PowerW is null || device.OperatingFraction is null ||
                device.PowerW.Count != n || device.OperatingFraction.Count != n)
                throw new InvalidOperationException("EN2-4C1-008: hourly device power and operation vectors required.");
            double kwh = 0;
            for (int i = 0; i < n; i++)
            {
                Check(device.PowerW[i], "auxiliary power W");
                Check(device.OperatingFraction[i], "operation fraction");
                if (device.OperatingFraction[i] > 1)
                    throw new InvalidOperationException("EN2-4C1-009: operating fraction exceeds unity.");
                kwh += device.PowerW[i] * device.OperatingFraction[i] / 1000d; // 1 h timestep
            }
            if (!double.IsFinite(kwh)) throw new InvalidOperationException("EN2-4C1-010: auxiliary total overflow.");
            devices.Add(new AuxiliaryResult(device.DeviceId, device.Owner, kwh));
        }
        return new Result(zoneId, Array.AsReadOnly(hours), hours.Sum(x => x.DeliveredHeatingKwh),
            hours.Sum(x => x.DeliveredCoolingKwh), hours.Sum(x => x.UnmetHeatingKwh),
            hours.Sum(x => x.UnmetCoolingKwh), Array.AsReadOnly(devices.ToArray()),
            devices.Where(x => x.Owner == "EMISSION").Sum(x => x.AnnualKwh),
            "SOURCED_PHYSICAL_RECONCILIATION_NOT_NORMATIVE_CLAUSE_6_5", Boundary);
    }
}

/// <summary>
/// Building-wide reconciliation of already sourced terminal results. A physical auxiliary device
/// is recorded once for the entire building, irrespective of the number of zones it serves.
/// No independently calculated system electricity is added to the final-energy accounts here.
/// </summary>
public static class En15316Part2BuildingLedger
{
    public sealed record OwnerTotal(string Owner, IReadOnlyList<double> HourlyKwh, double TotalKwh);
    public sealed record DeviceTotal(string DeviceId, string Owner, IReadOnlyList<double> HourlyKwh, double TotalKwh);
    public sealed record Result(int StepCount, double StepHours, IReadOnlyList<DeviceTotal> Devices,
        IReadOnlyList<OwnerTotal> Owners, IReadOnlyList<double> HeatingDeliveredKwh,
        IReadOnlyList<double> CoolingDeliveredKwh, IReadOnlyList<double> HeatingUnmetKwh,
        IReadOnlyList<double> CoolingUnmetKwh, string Boundary);

    public const string Boundary = "BUILDING_WIDE_EXCLUSIVE_AUX_LEDGER_NO_FINAL_ENERGY_POSTING";
    public static Result Reconcile(
        IReadOnlyList<En15316Part2HourlyDeliveryRuntime.Result> zones,
        IReadOnlyList<En15316Part2HourlyDeliveryRuntime.Auxiliary> devices,
        double stepHours = 1d)
    {
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(devices);
        if (zones.Count == 0 || !double.IsFinite(stepHours) || stepHours <= 0)
            throw new InvalidOperationException("EN2-4C1-BLD-001: zones and positive finite step duration required.");
        int n = zones[0].Hours.Count;
        if (n == 0 || zones.Any(z => z is null || z.Hours.Count != n) ||
            zones.Select(z => z.ZoneId).Distinct(StringComparer.Ordinal).Count() != zones.Count)
            throw new InvalidOperationException("EN2-4C1-BLD-002: unique zones and common hour count required.");
        double[] heating = new double[n], cooling = new double[n], unmetH = new double[n], unmetC = new double[n];
        foreach (var zone in zones)
            for (int i = 0; i < n; i++)
            {
                var hour = zone.Hours[i];
                if (hour.Index != i || !Valid(hour.RequiredHeatingKwh) || !Valid(hour.RequiredCoolingKwh) ||
                    !Valid(hour.DeliveredHeatingKwh) || !Valid(hour.DeliveredCoolingKwh) ||
                    !Valid(hour.UnmetHeatingKwh) || !Valid(hour.UnmetCoolingKwh) ||
                    !Near(hour.RequiredHeatingKwh, hour.DeliveredHeatingKwh + hour.UnmetHeatingKwh) ||
                    !Near(hour.RequiredCoolingKwh, hour.DeliveredCoolingKwh + hour.UnmetCoolingKwh))
                    throw new InvalidOperationException("EN2-4C1-BLD-003: inconsistent zone-hour energy balance.");
                heating[i] += hour.DeliveredHeatingKwh;
                cooling[i] += hour.DeliveredCoolingKwh;
                unmetH[i] += hour.UnmetHeatingKwh;
                unmetC[i] += hour.UnmetCoolingKwh;
            }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var totals = new List<DeviceTotal>();
        foreach (var device in devices)
        {
            if (device is null || string.IsNullOrWhiteSpace(device.DeviceId) || !seen.Add(device.DeviceId))
                throw new InvalidOperationException("EN2-4C1-BLD-004: duplicate physical auxiliary device across building.");
            if (device.Owner is not ("EMISSION" or "DISTRIBUTION" or "VENTILATION" or "GENERATION" or "EXTERNAL"))
                throw new InvalidOperationException("EN2-4C1-BLD-005: invalid device energy owner.");
            if (string.IsNullOrWhiteSpace(device.Source) ||
                !(device.Source.StartsWith("PRODUCT:", StringComparison.Ordinal) ||
                  device.Source.StartsWith("MEASURED:", StringComparison.Ordinal) ||
                  device.Source.StartsWith("OPERATION:", StringComparison.Ordinal)))
                throw new InvalidOperationException("EN2-4C1-BLD-006: provenance required.");
            if (device.PowerW is null || device.OperatingFraction is null ||
                device.PowerW.Count != n || device.OperatingFraction.Count != n)
                throw new InvalidOperationException("EN2-4C1-BLD-007: device time series incompatible.");
            double[] values = new double[n];
            for (int i = 0; i < n; i++)
            {
                double p = device.PowerW[i], fraction = device.OperatingFraction[i];
                if (!Valid(p) || !Valid(fraction) || fraction > 1)
                    throw new InvalidOperationException("EN2-4C1-BLD-008: invalid device power or duty factor.");
                values[i] = p * fraction * stepHours / 1000d;
                if (!Valid(values[i])) throw new InvalidOperationException("EN2-4C1-BLD-009: auxiliary arithmetic overflow.");
            }
            totals.Add(new DeviceTotal(device.DeviceId, device.Owner, Array.AsReadOnly(values), values.Sum()));
        }
        var owners = new List<OwnerTotal>();
        foreach (string owner in new[] { "EMISSION", "DISTRIBUTION", "VENTILATION", "GENERATION", "EXTERNAL" })
        {
            var hourly = new double[n];
            foreach (var dev in totals.Where(x => x.Owner == owner))
                for (int i = 0; i < n; i++) hourly[i] += dev.HourlyKwh[i];
            owners.Add(new OwnerTotal(owner, Array.AsReadOnly(hourly), hourly.Sum()));
        }
        return new Result(n, stepHours, totals.AsReadOnly(), owners.AsReadOnly(),
            Array.AsReadOnly(heating), Array.AsReadOnly(cooling), Array.AsReadOnly(unmetH),
            Array.AsReadOnly(unmetC), Boundary);
    }
    private static bool Valid(double x) => double.IsFinite(x) && x >= 0d;
    private static bool Near(double a, double b) => Math.Abs(a-b) <= 1e-9 * Math.Max(1, Math.Max(a,b));
}
