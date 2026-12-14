using System.Security.Cryptography;
using System.Text;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Genuine hourly AC-bus generation at the physical ownership boundary.
/// These are external metered/modelled hours, NOT interpolations of monthly EN410 yields.
/// A self-declared H5056 row key is not independently verified device lineage.</summary>
public enum ElectricalBusTechnology { Wind, Photovoltaic, Chp }
public sealed record DeviceHourlyReceipt(
    string DeviceId, ElectricalBusTechnology Technology, string SourceRecordKey,
    string SourceEvidence, string SeriesSha256,
    IReadOnlyList<double> GeneratedKilowattHours);

/// <summary>Optional demand-first, surplus-charge battery dispatch. No grid charging;
/// no simultaneous charge/discharge; physical AC-to-cell and cell-to-AC efficiencies.</summary>
public sealed record BatteryContract(
    string DeviceId, string OwnerId, double CapacityKilowattHours,
    double InitialStoredKilowattHours, double MaximumChargeKilowattHoursPerHour,
    double MaximumDischargeKilowattHoursPerHour, double ChargingEfficiency,
    double DischargingEfficiency, string FrozenEvidence);

public sealed record HourlyBusInput(
    H5050ScenarioKind Scenario, string BusId, int CalendarYear,
    IReadOnlyList<double> DemandKilowattHours,
    string DemandEvidence, string DemandSeriesSha256,
    IReadOnlyList<DeviceHourlyReceipt> Devices,
    BatteryContract? Battery,
    string DispatchPolicy, string PhysicalEvidence);

public sealed record ElectricalBusHour(
    DateTime UtcHourStart, double DemandKilowattHours,
    double WindKilowattHours, double PvKilowattHours, double ChpKilowattHours,
    double DirectUseKilowattHours, double BatteryChargeAcKilowattHours,
    double BatteryDischargeAcKilowattHours, double BatteryLossKilowattHours,
    double StoredKilowattHours, double GridImportKilowattHours, double GridExportKilowattHours);
public sealed record ElectricalBusMonth(
    string YearMonth, double Demand, double Wind, double Pv, double Chp,
    double Direct, double Charge, double Discharge, double StorageLoss,
    double GridImport, double GridExport);
public sealed record HourlyDispatchResult(
    string BusId, H5050ScenarioKind Scenario, IReadOnlyList<ElectricalBusHour> Hours,
    IReadOnlyList<ElectricalBusMonth> Months, double InitialBatteryKilowattHours,
    double FinalBatteryKilowattHours, bool DeviceMonthlyLedgerReconciled,
    bool H5050WindCreditAuthorized, string Status);

public sealed record StorageMonth(string YearMonth, double OpeningSoc, double ClosingSoc,
    double Charge, double Discharge, double Loss, double GridImport, double GridExport,
    double PvExportLower, double PvExportUpper, double Residual);

public sealed record PhysicalRoster(H5050ScenarioKind Scenario, string BusId,
    IReadOnlyList<string> WindIds, IReadOnlyList<string> PvIds, IReadOnlyList<string> ChpIds, string Evidence);

public static class HourlyElectricalDispatch
{
    public const string Policy = "DEMAND_FIRST_SURPLUS_BATTERY_THEN_EXPORT-v1";
    private const double Tolerance = 1e-6;
    private static void Check(bool good, string code) { if (!good) throw new InvalidOperationException("EN410-6G3R1-" + code); }
    private static void Positive(double n, string code) => Check(double.IsFinite(n) && n >= 0, code);
    private static bool Named(string? name) => !string.IsNullOrWhiteSpace(name);
    private static bool Near(double a, double b) => Math.Abs(a-b) <= Tolerance * Math.Max(1, Math.Max(Math.Abs(a),Math.Abs(b)));

    /// <summary>SHA-256 over invariant G17 decimal numbers joined by LF; binds every hour
    /// to the referenced source, without claiming the source itself is independently authentic.</summary>
    public static string Digest(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var str = string.Join("\n", values.Select(v => v.ToString("G17", System.Globalization.CultureInfo.InvariantCulture)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(str))).ToLowerInvariant();
    }

    public static HourlyDispatchResult Calculate(
        H5050UnifiedPhysicalBusResult monthlyBus, HourlyBusInput input,
        IReadOnlyList<MeterMonth>? meters = null)
    {
        ArgumentNullException.ThrowIfNull(monthlyBus);
        return CalculateCore(monthlyBus.Scenario, monthlyBus.ElectricalBusId, monthlyBus.TurbineIds,
            monthlyBus.PvDeviceIds, monthlyBus.ChpDeviceIds, input, monthlyBus, meters);
    }

    /// <summary>Physical-only entry point. No national monthly equality or legal credit is asserted.</summary>
    public static HourlyDispatchResult CalculatePhysical(
        PhysicalRoster roster, HourlyBusInput input,
        IReadOnlyList<MeterMonth>? meters = null)
    {
        ArgumentNullException.ThrowIfNull(roster);
        Check(Named(roster.Evidence), "ROSTER_PROVENANCE");
        return CalculateCore(roster.Scenario, roster.BusId, roster.WindIds, roster.PvIds,
            roster.ChpIds, input, null, meters);
    }

    private static HourlyDispatchResult CalculateCore(
        H5050ScenarioKind scenario, string busId, IReadOnlyList<string> windIds,
        IReadOnlyList<string> pvIds, IReadOnlyList<string> chpIds,
        HourlyBusInput input, H5050UnifiedPhysicalBusResult? monthlyBus,
        IReadOnlyList<MeterMonth>? meters)
    {
        ArgumentNullException.ThrowIfNull(input);
        Check(scenario == input.Scenario && busId == input.BusId && Named(busId) && Named(input.PhysicalEvidence), "BUS_OWNERSHIP");
        Check(input.DispatchPolicy == Policy, "POLICY_NOT_FROZEN");
        Check(input.CalendarYear is >= 2000 and <= 2100, "CALENDAR");
        int yearHours = DateTime.IsLeapYear(input.CalendarYear) ? 8784 : 8760;
        if (input.DemandKilowattHours is null) throw new InvalidOperationException("EN410-6G3R1-DEMAND_PROVENANCE");
        Check(input.DemandKilowattHours.Count == yearHours && Named(input.DemandEvidence) &&
            input.DemandSeriesSha256 == Digest(input.DemandKilowattHours), "DEMAND_PROVENANCE");
        if(input.Devices is null) throw new InvalidOperationException("EN410-6G3R1-MISSING_GENERATORS");
        var roster = windIds.Concat(pvIds).Concat(chpIds).ToHashSet(StringComparer.Ordinal);
        Check(roster.Count == windIds.Count + pvIds.Count + chpIds.Count &&
            input.Devices.Count == roster.Count, "DEVICE_COUNT");
        var found = new HashSet<string>(StringComparer.Ordinal);
        var sourceRows = new HashSet<string>(StringComparer.Ordinal);
        var classified = new Dictionary<ElectricalBusTechnology, List<DeviceHourlyReceipt>>();
        foreach (var device in input.Devices)
        {
            if (device is null) throw new InvalidOperationException("EN410-6G3R1-DEVICE_IDENTITY");
            Check(Named(device.DeviceId) && found.Add(device.DeviceId) && roster.Contains(device.DeviceId), "DEVICE_IDENTITY");
            var expected = device.Technology switch
            {
                ElectricalBusTechnology.Wind => windIds,
                ElectricalBusTechnology.Photovoltaic => pvIds,
                ElectricalBusTechnology.Chp => chpIds,
                _ => throw new InvalidOperationException("EN410-6G3R1-TECHNOLOGY")
            };
            Check(expected.Contains(device.DeviceId), "TECHNOLOGY_MISMATCH");
            if (device.GeneratedKilowattHours is null) throw new InvalidOperationException("EN410-6G3R1-GENERATION_PROVENANCE");
            Check(Named(device.SourceRecordKey) && Named(device.SourceEvidence) &&
                sourceRows.Add(device.SourceRecordKey) &&
                device.GeneratedKilowattHours.Count == yearHours &&
                device.SeriesSha256 == Digest(device.GeneratedKilowattHours), "GENERATION_PROVENANCE");
            Check(device.GeneratedKilowattHours.All(x => double.IsFinite(x) && x >= 0), "GENERATION_INVALID");
            if (!classified.TryGetValue(device.Technology, out var series))
            {series = new(); classified[device.Technology] = series;}
            series.Add(device);
        }
        Check(found.SetEquals(roster), "MISSING_DEVICE");
        Check(input.DemandKilowattHours.All(x => double.IsFinite(x) && x >= 0), "DEMAND_INVALID");
        var battery = input.Battery;
        if (battery is not null)
        {
            Check(Named(battery.DeviceId) && Named(battery.OwnerId) && Named(battery.FrozenEvidence) && !roster.Contains(battery.DeviceId), "BATTERY_IDENTITY");
            Positive(battery.CapacityKilowattHours,"BATTERY_CAPACITY");
            Check(battery.CapacityKilowattHours > 0, "BATTERY_CAPACITY");
            Positive(battery.InitialStoredKilowattHours,"BATTERY_SOC");
            Check(battery.InitialStoredKilowattHours <= battery.CapacityKilowattHours, "BATTERY_SOC");
            Positive(battery.MaximumChargeKilowattHoursPerHour,"BATTERY_CHARGE_LIMIT");
            Positive(battery.MaximumDischargeKilowattHoursPerHour,"BATTERY_DISCHARGE_LIMIT");
            Check(battery.ChargingEfficiency > 0 && battery.ChargingEfficiency <= 1 &&
                  battery.DischargingEfficiency > 0 && battery.DischargingEfficiency <= 1, "BATTERY_EFFICIENCY");
        }
        var groups = new Dictionary<string, List<ElectricalBusHour>>(StringComparer.Ordinal);
        var hours = new List<ElectricalBusHour>(yearHours);
        var soc = battery?.InitialStoredKilowattHours ?? 0;
        double sumGeneration = 0, sumDemand = 0, sumImport = 0, sumExport = 0, sumLoss = 0;
        DateTime utc = new(input.CalendarYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for(int i=0;i<yearHours;i++)
        {
            double Get(ElectricalBusTechnology t) => classified.TryGetValue(t, out var items) ? items.Sum(s=>s.GeneratedKilowattHours[i]) : 0;
            var wind = Get(ElectricalBusTechnology.Wind); var pv = Get(ElectricalBusTechnology.Photovoltaic); var chp = Get(ElectricalBusTechnology.Chp);
            var generation = wind + pv + chp;
            Check(double.IsFinite(generation), "GENERATION_OVERFLOW");
            var demand = input.DemandKilowattHours[i];
            var direct = Math.Min(generation, demand);
            var excess = generation-direct; var deficit = demand-direct;
            var charge = battery is null ? 0 : Math.Min(Math.Min(excess,battery.MaximumChargeKilowattHoursPerHour),Math.Max(0,(battery.CapacityKilowattHours-soc)/battery.ChargingEfficiency));
            var loss = battery is null ? 0 : charge*(1-battery.ChargingEfficiency);
            soc += battery is null ? 0 : charge*battery.ChargingEfficiency;
            var discharge = battery is null ? 0 : Math.Min(Math.Min(deficit,battery.MaximumDischargeKilowattHoursPerHour),soc*battery.DischargingEfficiency);
            if(battery is not null) { soc -= discharge/battery.DischargingEfficiency; loss += discharge*(1/battery.DischargingEfficiency-1); }
            if(Math.Abs(soc) < 1e-10) soc = 0;
            Check(soc >= -Tolerance && (battery is null || soc <= battery.CapacityKilowattHours+Tolerance), "SOC_CONSERVATION");
            var gridImport = Math.Max(0,deficit-discharge);
            var gridExport = Math.Max(0,excess-charge);
            Check(!(charge>1e-9 && discharge>1e-9) && Near(generation+gridImport+ (battery is null ? 0 : discharge), demand+gridExport+charge), "HOURLY_AC_CLOSURE");
            var h=new ElectricalBusHour(utc, demand,wind,pv,chp,direct,charge,discharge,loss,soc,gridImport,gridExport);
            hours.Add(h);
            var month = utc.ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
            if(!groups.TryGetValue(month,out var list)){list = new(); groups.Add(month,list);}
            list.Add(h);
            sumGeneration+=generation; sumDemand+=demand; sumImport+=gridImport; sumExport+=gridExport; sumLoss+=loss;
            utc=utc.AddHours(1);
        }
        Check(Near(sumGeneration + sumImport+(battery?.InitialStoredKilowattHours??0),
            sumDemand+sumExport+soc+sumLoss), "YEAR_CONSERVATION");
        var months=groups.Select(g=>new ElectricalBusMonth(g.Key,
            g.Value.Sum(x=>x.DemandKilowattHours),g.Value.Sum(x=>x.WindKilowattHours),
            g.Value.Sum(x=>x.PvKilowattHours),g.Value.Sum(x=>x.ChpKilowattHours),
            g.Value.Sum(x=>x.DirectUseKilowattHours),g.Value.Sum(x=>x.BatteryChargeAcKilowattHours),
            g.Value.Sum(x=>x.BatteryDischargeAcKilowattHours),g.Value.Sum(x=>x.BatteryLossKilowattHours),
            g.Value.Sum(x=>x.GridImportKilowattHours),g.Value.Sum(x=>x.GridExportKilowattHours))).ToArray();
        Check(months.Length == 12 && (monthlyBus is null || monthlyBus.Months.Count == 12), "MONTHLY_COMPLETENESS");
        if (monthlyBus is not null) for(int m=0;m<12;m++)
        {
            var actual=months[m]; var standard=monthlyBus.Months[m];
            Check(actual.YearMonth == standard.YearMonth && Near(actual.Demand,standard.DemandKilowattHours) &&
                Near(actual.Wind,standard.WindGrossKilowattHours) && Near(actual.Pv,standard.PvGrossKilowattHours) &&
                Near(actual.Chp,standard.ChpGrossKilowattHours), "MONTHLY_H5056_DEVICE_RECONCILIATION");
        }
        if(meters is not null)
        {
            Check(meters.Count == 12, "METER_COUNT");
            var byMonth=new Dictionary<string,MeterMonth>(StringComparer.Ordinal);
            foreach(var meter in meters)
            {
                Check(meter is not null && meter.BusId == input.BusId && meter.MeterEvidence.StartsWith("METER:", StringComparison.Ordinal) &&
                    double.IsFinite(meter.GridImportKilowattHours) && meter.GridImportKilowattHours>=0 &&
                    double.IsFinite(meter.GridExportKilowattHours) && meter.GridExportKilowattHours>=0 &&
                    byMonth.TryAdd(meter.YearMonth,meter),"METER_PROVENANCE");
            }
            foreach(var month in months)
            {
                Check(byMonth.TryGetValue(month.YearMonth,out var meter) &&
                    Near(month.GridImport,meter.GridImportKilowattHours) && Near(month.GridExport,meter.GridExportKilowattHours), "METER_HOURLY_DISAGREEMENT");
            }
        }
        var result = new HourlyDispatchResult(input.BusId,input.Scenario,hours,months,battery?.InitialStoredKilowattHours??0,soc,monthlyBus is not null,false,
            monthlyBus is null ? "PHYSICAL_HOURLY_DISPATCH_CLOSED; NATIONAL_MONTHLY_MATCH_NOT_REQUIRED; DEVICE_SOURCE_LINEAGE_NOT_NATIVE_VERIFIED; LEGAL_CREDIT_HOLD" :
            "PHYSICAL_HOURLY_DISPATCH_CLOSED; DEVICE_MONTHLY_H5056_RECONCILED; DEVICE_SOURCE_LINEAGE_NOT_NATIVE_VERIFIED; AUSTRIAN_WIND_CREDIT_HOLD");
        _ = ReconcileStorageMonths(result);
        return result;
    }

    /// <summary>Non-additive monthly SOC reconciliation of the chronological receipt. PV export
    /// bounds do not choose a mixed-generator priority. Battery discharge origin is not inferred.</summary>
    public static IReadOnlyList<StorageMonth> ReconcileStorageMonths(HourlyDispatchResult result)
    {
        var rows = new List<StorageMonth>();
        double opening = result.InitialBatteryKilowattHours;
        foreach (var group in result.Hours.GroupBy(x=>x.UtcHourStart.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)))
        {
            double closing=group.Last().StoredKilowattHours, charge=group.Sum(x=>x.BatteryChargeAcKilowattHours),
                discharge=group.Sum(x=>x.BatteryDischargeAcKilowattHours), loss=group.Sum(x=>x.BatteryLossKilowattHours),
                imports=group.Sum(x=>x.GridImportKilowattHours), exports=group.Sum(x=>x.GridExportKilowattHours),
                generated=group.Sum(x=>x.PvKilowattHours+x.ChpKilowattHours+x.WindKilowattHours), demand=group.Sum(x=>x.DemandKilowattHours);
            double residual=generated+imports+opening-demand-exports-closing-loss;
            Check(Near(opening+charge,closing+discharge+loss) && Near(generated+imports+opening,demand+exports+closing+loss),"MONTHLY_SOC_CONSERVATION");
            rows.Add(new(group.Key,opening,closing,charge,discharge,loss,imports,exports,
                group.Sum(x=>Math.Max(0,x.GridExportKilowattHours-x.ChpKilowattHours-x.WindKilowattHours)),
                group.Sum(x=>Math.Min(x.GridExportKilowattHours,x.PvKilowattHours)),residual));
            opening=closing;
        }
        Check(rows.Count==12 && Near(opening,result.FinalBatteryKilowattHours),"MONTHLY_SOC_COMPLETENESS");
        return rows;
    }
}
