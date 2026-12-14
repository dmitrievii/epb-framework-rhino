using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// WP-05 R7: independent source/ledger admission guard. The method does NOT
/// generate HP, fuel, fan, lighting or H5050 values. It consumes immutable
/// accepted producer receipts, checks complete physical-device attribution and
/// checks one existing destination monthly posting for every device/carrier/use.
/// A pass proves reconciliation of the supplied closed roster, NOT normative
/// equivalence of the producer or nationwide H5050 certification.
/// </summary>
public static class EawSourceExactEnergyClosure
{
    public sealed record Device(string Id, string Carrier, string Service, string ProducerOwner);

    /// <summary>One accepted *annual*, not initialization, physical device input.
    /// Zero values must be explicitly present, preventing a missing hour from
    /// being disguised as no energy. Energy is input carrier energy in kWh,
    /// NOT delivered thermal energy or generation source extraction.</summary>
    public sealed record AcceptedHour(string FlowId, string DeviceId, string Carrier,
        string Service, string ProducerOwner, int AnnualHour, double InputKwh);

    /// <summary>One exclusive H5050 *existing* monthly device posting. The
    /// fingerprint is of the complete accepted hourly source set. No additional
    /// ledger shall be generated when applying this guard.</summary>
    public sealed record PostedMonth(string DeviceId, string Carrier, string Service,
        int MonthOneBased, double InputKwh, string AcceptedSourceSha256);

    public sealed record Result(string SourceSha256, int DeviceCount,
        int AnnualHourCount, double PhysicalElectricityKwh, double PostedElectricityKwh,
        IReadOnlyDictionary<string,double> CarrierTotalsKwh);

    private static void Require(bool condition, string code)
    {
        if (!condition) throw new InvalidOperationException("WP05-R7-ENERGY-HOLD:"+code);
    }

    private static bool Near(double x, double y) => double.IsFinite(x) && double.IsFinite(y) &&
        Math.Abs(x-y)<=1e-8*Math.Max(1d,Math.Max(Math.Abs(x),Math.Abs(y)));

    public static string Fingerprint(IReadOnlyList<AcceptedHour> hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        // Exact immutable source lineage, in a canonical order independent of collection iteration.
        var payload=new StringBuilder();
        foreach(var h in hours.OrderBy(x=>x.DeviceId,StringComparer.Ordinal)
                            .ThenBy(x=>x.Carrier,StringComparer.Ordinal)
                            .ThenBy(x=>x.Service,StringComparer.Ordinal)
                            .ThenBy(x=>x.AnnualHour))
        {
            payload.Append(h.FlowId).Append('|').Append(h.DeviceId).Append('|')
                .Append(h.Carrier).Append('|').Append(h.Service).Append('|')
                .Append(h.ProducerOwner).Append('|')
                .Append(h.AnnualHour.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(h.InputKwh.ToString("R",CultureInfo.InvariantCulture)).Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload.ToString())));
    }

    public static Result Reconcile(
        IReadOnlyList<Device> entireDeviceRoster,
        IReadOnlyList<AcceptedHour> acceptedAnnualHours,
        IReadOnlyList<PostedMonth> postedInExistingH5050,
        IReadOnlyList<int> sourceMonthOneBasedByAnnualHour,
        IReadOnlyList<double>? existingAcBusElectricityKwhByMonth=null)
    {
        ArgumentNullException.ThrowIfNull(entireDeviceRoster);
        ArgumentNullException.ThrowIfNull(acceptedAnnualHours);
        ArgumentNullException.ThrowIfNull(postedInExistingH5050);
        ArgumentNullException.ThrowIfNull(sourceMonthOneBasedByAnnualHour);
        var n=sourceMonthOneBasedByAnnualHour.Count;
        Require(n==8760 || n==8784,"ANNUAL_CHRONOLOGY");
        Require(sourceMonthOneBasedByAnnualHour.All(m=>m is >=1 and <=12) &&
                sourceMonthOneBasedByAnnualHour[0]==1 && sourceMonthOneBasedByAnnualHour[^1]==12 &&
                sourceMonthOneBasedByAnnualHour.Zip(sourceMonthOneBasedByAnnualHour.Skip(1),
                    (a,b)=>b>=a && b<=a+1).All(x=>x),"SOURCE_MONTH_AXIS");
        Require(entireDeviceRoster.Count>0 &&
                entireDeviceRoster.All(d=>!string.IsNullOrWhiteSpace(d.Id) &&
                    !string.IsNullOrWhiteSpace(d.Carrier) && !string.IsNullOrWhiteSpace(d.Service) &&
                    !string.IsNullOrWhiteSpace(d.ProducerOwner)),"DEVICE_ROSTER");
        Require(entireDeviceRoster.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==entireDeviceRoster.Count,
            "DUPLICATE_PHYSICAL_DEVICE");
        var devices=entireDeviceRoster.ToDictionary(d=>d.Id,StringComparer.Ordinal);
        Require(acceptedAnnualHours.Count==checked(n*devices.Count),"INCOMPLETE_HOURLY_SOURCE");
        Require(acceptedAnnualHours.All(h=>
                !string.IsNullOrWhiteSpace(h.FlowId) && devices.TryGetValue(h.DeviceId,out var owner) &&
                h.Carrier==owner.Carrier && h.Service==owner.Service && h.ProducerOwner==owner.ProducerOwner &&
                h.AnnualHour>=0 && h.AnnualHour<n && double.IsFinite(h.InputKwh) && h.InputKwh>=0),
            "INVALID_OR_FOREIGN_SOURCE");
        Require(acceptedAnnualHours.Select(h=>h.FlowId).Distinct(StringComparer.Ordinal).Count()==acceptedAnnualHours.Count,
            "DUPLICATE_FLOW_ID");
        Require(acceptedAnnualHours.GroupBy(x=>(x.DeviceId,x.AnnualHour)).All(g=>g.Count()==1),
            "DUPLICATE_DEVICE_HOUR");
        var hash=Fingerprint(acceptedAnnualHours);
        Require(postedInExistingH5050.Count==checked(12*devices.Count),"INCOMPLETE_H5050_POSTINGS");
        Require(postedInExistingH5050.All(p=>devices.TryGetValue(p.DeviceId,out var d) &&
                p.Carrier==d.Carrier && p.Service==d.Service && p.MonthOneBased is >=1 and <=12 &&
                double.IsFinite(p.InputKwh) && p.InputKwh>=0 && p.AcceptedSourceSha256==hash),
            "POSTED_OWNER_OR_FINGERPRINT");
        Require(postedInExistingH5050.GroupBy(p=>(p.DeviceId,p.MonthOneBased)).All(g=>g.Count()==1),
            "DUPLICATE_H5050_MONTH");
        var expected=acceptedAnnualHours.GroupBy(h=>(h.DeviceId,Month:sourceMonthOneBasedByAnnualHour[h.AnnualHour]))
            .ToDictionary(g=>g.Key,g=>g.Sum(h=>h.InputKwh));
        foreach(var p in postedInExistingH5050)
            Require(expected.TryGetValue((p.DeviceId,p.MonthOneBased),out var e) && Near(e,p.InputKwh),
                "MONTHLY_CARRIER_LOSS_OR_DUPLICATION");
        var physical=acceptedAnnualHours.Where(h=>h.Carrier=="ELECTRICITY").Sum(h=>h.InputKwh);
        var posted=postedInExistingH5050.Where(p=>p.Carrier=="ELECTRICITY").Sum(p=>p.InputKwh);
        Require(Near(physical,posted),"ANNUAL_AC_CLOSURE");
        if(existingAcBusElectricityKwhByMonth is not null)
        {
            Require(existingAcBusElectricityKwhByMonth.Count==12,"AC_BUS_MONTH_AXIS");
            foreach(var m in Enumerable.Range(1,12))
            {
                var bus=existingAcBusElectricityKwhByMonth[m-1];
                var sum=postedInExistingH5050.Where(p=>p.Carrier=="ELECTRICITY" &&
                    p.MonthOneBased==m).Sum(p=>p.InputKwh);
                Require(Near(bus,sum),"AC_BUS_MISSING_OR_EXTRA_DEVICE");
            }
        }
        return new(hash,devices.Count,n,physical,posted,
            acceptedAnnualHours.GroupBy(x=>x.Carrier,StringComparer.Ordinal)
                .ToDictionary(g=>g.Key,g=>g.Sum(x=>x.InputKwh),StringComparer.Ordinal));
    }
}
