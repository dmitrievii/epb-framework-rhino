using System.Security.Cryptography;
using System.Text;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// WP-21 R2: independently verifies that source-backed physical device receipts
/// from different services refer to mutually exclusive rows of the SINGLE
/// original H5050 result. This is a post-commit transaction audit, not a
/// second national ledger. An audited but unowned lighting aggregate is never
/// treated as a physical device receipt.
/// </summary>
public static class UnifiedNationalTransaction
{
    public sealed record Gate(string Status,string SourceSha256,int VerifiedDeviceReceipts,
        double VerifiedElectricalKilowattHours,double VerifiedFuelKilowattHours,
        IReadOnlyList<string> Holds,bool FullAcCertified);

    private static void Require(bool ok,string detail)
    {
        if(!ok)throw new InvalidOperationException("WP21-R2-ATOMIC-RECEIPT-HOLD:"+detail);
    }
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Gate Verify(IReadOnlyList<NationalReadback.Receipt> receipts,
        IReadOnlyList<string> priorHolds,
        IReadOnlyList<EawScenarioResultData> nationalScenarios)
    {
        ArgumentNullException.ThrowIfNull(receipts);
        ArgumentNullException.ThrowIfNull(priorHolds);
        ArgumentNullException.ThrowIfNull(nationalScenarios);
        Require(nationalScenarios.Select(s=>s.ScenarioId).Distinct(StringComparer.Ordinal).Count()==
            nationalScenarios.Count,"DUPLICATE_NATIONAL_SCENARIO");
        var real=nationalScenarios.Where(s=>s.CoreScenario==H5050ScenarioKind.RealSiteClimate).ToArray();
        Require(real.Length==1,"REAL_SITE_SCENARIO_NOT_UNIQUE");
        var claimedPaths=new HashSet<string>(StringComparer.Ordinal);
        var claimedDevices=new HashSet<string>(StringComparer.Ordinal);
        var holds=priorHolds.Distinct(StringComparer.Ordinal).ToList();
        var sourceLines=new List<string>();
        double electric=0,fuel=0;
        var confirmed=0;
        foreach(var receipt in receipts)
        {
            Require(!string.IsNullOrWhiteSpace(receipt.PhysicalDeviceId) &&
                !string.IsNullOrWhiteSpace(receipt.NationalRowPath) &&
                double.IsFinite(receipt.PhysicalAnnualKwh) && receipt.PhysicalAnnualKwh>=0 &&
                Near(receipt.PhysicalAnnualKwh,receipt.NationalAnnualKwh),
                "INVALID_DEVICE_RECEIPT");
            // Aggregate desk-lux equality is a useful consistency diagnostic but
            // cannot certify individual luminaire ownership or electrical power.
            if(receipt.Family=="LIGHTING_ZONE_AGGREGATE_NOT_DEVICE_CERTIFIED")
            {
                holds.Add("LIGHTING:NO_SINGLE_LUMINAIRE_SOURCE_ID");
                continue;
            }
            Require(claimedDevices.Add(receipt.PhysicalDeviceId),
                "DEVICE_CLAIMED_BY_MULTIPLE_SERVICES:"+receipt.PhysicalDeviceId);
            var scenario=nationalScenarios.SingleOrDefault(s=>s.ScenarioId==receipt.ScenarioId);
            Require(scenario is not null && scenario.CoreScenario==H5050ScenarioKind.RealSiteClimate,
                "RECEIPT_NOT_IN_REAL_SITE_SCENARIO");
            var rows=scenario!.CarrierLedger.Where(r=>r.Path==receipt.NationalRowPath).ToArray();
            Require(rows.Length==1 && claimedPaths.Add(receipt.ScenarioId+"|"+receipt.NationalRowPath),
                "DUPLICATE_OR_REUSED_NATIONAL_ROW:"+receipt.NationalRowPath);
            var row=rows[0];
            Require(!row.IsExport && row.Carrier==receipt.Carrier && row.Use==receipt.Use &&
                row.Values.Count==12 && row.Values.All(v=>double.IsFinite(v)&&v>=0) &&
                Near(row.Annual,receipt.PhysicalAnnualKwh),
                "POST_COMMIT_ROW_MISMATCH:"+receipt.NationalRowPath);
            var auxiliary=row.NativeAuxiliaryComponents.Any(c=>
                c.PhysicalDeviceId==receipt.PhysicalDeviceId && c.IsSingleDeviceVerified);
            var generator=row.NativeGeneratorComponents.Any(c=>
                c.GeneratorId==receipt.PhysicalDeviceId && c.H5056NormativeSourceClosed);
            Require(auxiliary || generator,"NATIONAL_ROW_HAS_NO_PHYSICAL_DEVICE_OWNER:"+
                receipt.PhysicalDeviceId);
            // Verify that no second carrier or end-use row owns the same device.
            Require(scenario.CarrierLedger.Count(other=>
                other.NativeAuxiliaryComponents.Any(c=>c.PhysicalDeviceId==receipt.PhysicalDeviceId) ||
                other.NativeGeneratorComponents.Any(c=>c.GeneratorId==receipt.PhysicalDeviceId))==1,
                "CROSS_SERVICE_DOUBLE_POSTING:"+receipt.PhysicalDeviceId);
            sourceLines.Add(string.Join("|",receipt.ScenarioId,receipt.Family,
                receipt.PhysicalDeviceId,receipt.Carrier,receipt.Use,
                receipt.NationalRowPath,receipt.PhysicalAnnualKwh.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
            if(receipt.Carrier==H5050EnergyCarrier.Electricity)electric+=receipt.PhysicalAnnualKwh;
            else fuel+=receipt.PhysicalAnnualKwh;
            confirmed++;
        }
        // A device appearing in the actual national result but not among
        // independently accepted physical hours cannot be silently certified.
        foreach(var row in real[0].CarrierLedger.Where(r=>!r.IsExport))
        {
            foreach(var id in row.NativeAuxiliaryComponents.Select(c=>c.PhysicalDeviceId)
                .Concat(row.NativeGeneratorComponents.Select(c=>c.GeneratorId))
                .Where(s=>!string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal))
            {
                if(!claimedDevices.Contains(id!))
                    holds.Add("NATIONAL_DEVICE_WITHOUT_ACCEPTED_HOUR_RECEIPT:"+id);
            }
        }
        var canonical=string.Join("\n",sourceLines.OrderBy(x=>x,StringComparer.Ordinal));
        var digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        // The Stage-H AT monthly bridge, luminaire inventory, end-to-end AC
        // completeness and closed-loop generator/zone feedback still need an
        // independent qualification gate. Passing this audit never promotes AC.
        holds.Add("AC:HOURLY_SYSTEM_COUPLING_AND_DEVICE_COVERAGE_NOT_YET_CERTIFIED");
        return new("JOINT_POSTCOMMIT_RECEIPTS_VERIFIED; FULL_AC_HOLD",digest,confirmed,
            electric,fuel,holds.Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal)
                .ToArray(),false);
    }
}
