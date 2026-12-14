using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// An EXTERNAL regulatory / authority decision for purchased district cooling, not an
/// OIB RL6 default and not a supplier EN15316-4-5 performance figure. The supplied
/// document and its legal applicability require external review; code validates the
/// evidence envelope, physical identity, coefficient closure and source provenance.
/// </summary>
public sealed record H5050DistrictCoolingConversionApproval(
    string RegulatoryDecisionId,
    string CompetentAuthority,
    string LegalApplicabilityReference,
    string ApplicableOibEdition,
    string DistrictCoolingNetworkId,
    string SupplierId,
    string BuildingMeterId,
    string ValidFromMonth,
    string ValidThroughMonth,
    string ReviewedSourceDocumentSha256,
    bool AuthorityDecisionExternallyConfirmed,
    H5050ConversionFactorProfile AuthorizedFactors)
{
    /// <summary>For multi-zone shared networks each independent delivery meter must
    /// be explicitly listed. Empty means only BuildingMeterId is authorized.</summary>
    public IReadOnlyList<string> AdditionalApprovedBuildingMeterIds { get; init; } = Array.Empty<string>();
}

public static class H5050DistrictCoolingConversionGate
{
    private static void Need(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("EN45-6E5R1-COOLING_AUTHORITY: " + reason);
    }

    public static H5050ConversionFactorProfile Validate(
        H5050ScenarioInput input, H5050DistrictCoolingConversionApproval? a)
    {
        Need(a is not null,
            "purchased chilled energy requires an independently confirmed, network-specific, applicable authority decision; supplier EN15316-4-5 indicators alone do not authorize national PEB/CO2eq conversion");
        Need(a!.AuthorityDecisionExternallyConfirmed,
            "regulatory decision has not been independently confirmed");
        Need(!string.IsNullOrWhiteSpace(a.RegulatoryDecisionId) && a.RegulatoryDecisionId.Length>=8 &&
             !string.IsNullOrWhiteSpace(a.CompetentAuthority) &&
             !string.IsNullOrWhiteSpace(a.LegalApplicabilityReference) &&
             a.ApplicableOibEdition == "OIB-RL6:2025" &&
             !string.IsNullOrWhiteSpace(a.DistrictCoolingNetworkId) &&
             !string.IsNullOrWhiteSpace(a.SupplierId) &&
             !string.IsNullOrWhiteSpace(a.BuildingMeterId),
            "decision ID, issuing authority, national applicability, 2025 edition, network/supplier/meter identity are required");
        Need(a.ReviewedSourceDocumentSha256?.Length == 64 &&
             a.ReviewedSourceDocumentSha256.All(char.IsAsciiHexDigit),
            "SHA-256 of independently reviewed authority source document is required");
        Need(DateOnly.TryParseExact(a.ValidFromMonth+"-01","yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out var from) &&
             DateOnly.TryParseExact(a.ValidThroughMonth+"-01","yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out var to) && from <= to,
            "applicable period start/end must be valid ordered yyyy-MM dates");
        Need(a.AuthorizedFactors is {Carrier:H5050EnergyCarrier.DistrictCoolingUnrated, MonthlyFactors.Count:12},
            "twelve separate, district-cooling-specific H5050 factor rows are required");
        Need(a.AuthorizedFactors.Source.Contains(a.RegulatoryDecisionId,StringComparison.Ordinal) &&
             a.AuthorizedFactors.Source.Contains(a.CompetentAuthority,StringComparison.Ordinal),
            "factor source must identify the approved decision and competent authority");
        foreach (var factor in a.AuthorizedFactors.MonthlyFactors)
        {
            Need(factor is not null &&
                double.IsFinite(factor.PrimaryTotal) && factor.PrimaryTotal >= 0 &&
                double.IsFinite(factor.PrimaryNonRenewable) && factor.PrimaryNonRenewable >= 0 &&
                double.IsFinite(factor.PrimaryRenewable) && factor.PrimaryRenewable >= 0 &&
                double.IsFinite(factor.CarbonDioxideEquivalentGramsPerKilowattHour) &&
                factor.CarbonDioxideEquivalentGramsPerKilowattHour >= 0 &&
                Math.Abs(factor.PrimaryTotal-factor.PrimaryNonRenewable-factor.PrimaryRenewable) <=
                    1e-8*Math.Max(1,factor.PrimaryTotal) &&
                factor.Source.Contains(a.RegulatoryDecisionId,StringComparison.Ordinal),
                "finite nonnegative, conserved (PEtot=PEren+PEnren), decision-sourced factors required");
        }
        // One network can feed several zones, each through an independent meter.
        // No single-meter default may silently authorize other meters.
        var permittedMeters = new HashSet<string>(StringComparer.Ordinal) {a.BuildingMeterId};
        Need(a.AdditionalApprovedBuildingMeterIds is not null &&
             a.AdditionalApprovedBuildingMeterIds.All(m=>!string.IsNullOrWhiteSpace(m)) &&
             a.AdditionalApprovedBuildingMeterIds.All(permittedMeters.Add),
            "repeated or empty independently approved building meter identity");
        // If source boundary evidence is present, it must refer to this supplier, network,
        // physical meter, scenario and approved calendar period. It never counts as extra kWh.
        var receipts = input.Ledger.DistrictEnergyBoundaryEvidence
            .Where(x => x.DeliveredCarrier == "DistrictCooling").ToArray();
        Need(receipts.Select(r=>r.BuildingDeliveryMeterId).Distinct(StringComparer.Ordinal).Count() == receipts.Length,
            "same physical delivery meter must not be counted twice");
        foreach (var receipt in receipts)
        {
            Need(receipt.DistrictNetworkBoundaryId == a.DistrictCoolingNetworkId &&
                 receipt.SupplierId == a.SupplierId &&
                 permittedMeters.Contains(receipt.BuildingDeliveryMeterId) &&
                 receipt.Scenario == input.Scenario,
                "supplier, network, meter and scenario must match approved factor boundary");
            Need(receipt.MonthPeriodKeys.Count == 12 &&
                 receipt.MonthPeriodKeys.All(p=> p.Length==7 && string.CompareOrdinal(p,a.ValidFromMonth)>=0 &&
                     string.CompareOrdinal(p,a.ValidThroughMonth)<=0),
                "supplier receipt periods fall outside regulatory decision validity");
        }
        var cold = input.Ledger.Flows.Where(x=>!x.IsExport && x.Carrier==H5050EnergyCarrier.DistrictCoolingUnrated).ToArray();
        Need(cold.Length>0 && cold.All(x=>x.Use==H5050EnergyUse.Cooling &&
                Enumerable.Range(0,12).All(i=>double.IsFinite(x.EnergyKilowattHours[i]) && x.EnergyKilowattHours[i]>=0)),
            "only physically imported cooling final-energy flows may use the approval");
        if (receipts.Length > 0)
        {
            for(int i=0;i<12;i++)
            {
                Need(receipts.All(r=>r.MonthPeriodKeys[i].EndsWith("-"+(i+1).ToString("D2"),StringComparison.Ordinal)),
                    "district metered month sequence must be January through December");
                var metered = receipts.Sum(r=>r.BuildingMeterKilowattHours[i]);
                var posted = cold.Sum(x=>x.EnergyKilowattHours[i]);
                Need(double.IsFinite(metered) && metered>=0 &&
                     Math.Abs(metered-posted)<=1e-7*Math.Max(1,posted),
                    "sum of independent building delivery meters must match monthly H5050 purchased chilled energy");
            }
        }
        // A H5058 ledger source must exist. When materialized independent metrics are
        // available, verify exact monthly kWh identity and no phantom carrier substitution.
        if (input.SystemFlowMetrics.TryGetValue("SYS.COOLING.DISTRICT",out var modeled))
            for(int i=0;i<12;i++)
                Need(Math.Abs(cold.Sum(x=>x.EnergyKilowattHours[i])-modeled[i]) <=
                     1e-7*Math.Max(1,modeled[i]),
                    "H5058 physical purchased-cooling and H5050 imported-carrier monthly totals differ");
        else
            Need(cold.All(x=>x.SourceId.Contains("H 5058-1:2025",StringComparison.Ordinal)),
                "source provenance must identify the H5058 normative cooling transfer");
        return a.AuthorizedFactors;
    }
}
