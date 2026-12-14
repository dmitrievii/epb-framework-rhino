using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Upstream source admission, not Part-2 numerical acceptance or an OIB allowance.</summary>
public sealed record H5050HeatingSourceAdmission(bool IsClosed, IReadOnlyList<string> Findings)
{
    public static H5050HeatingSourceAdmission Evaluate(H5056HeatingDhwResult? result)
    {
        var findings = new List<string>();
        if (result is null || result.Zones.Count == 0)
            return new(false, new[] { "H5056_RESULT_MISSING" });
        foreach (var zone in result.Zones)
        {
            var prefix = $"H5056_ZONE:{zone.ZoneId.Value}:";
            if (!zone.Readiness.NormativelyClosed)
                findings.Add(prefix + "SOURCE_CHAIN:" + zone.Readiness.Level + ":" +
                    string.Join("+", zone.Readiness.OpenFindings));
            if (!zone.CompleteHeatingEnergyDemandCalculated)
                findings.Add(prefix + "CALCULATION_INCOMPLETE");
            if (zone.ExecutionProfileId != H5056ExecutionProfiles.ReconciledProduction.ProfileId)
                findings.Add(prefix + "NON_PRODUCTION_PROFILE");
            if (!zone.HeatingEnergyDemandKilowattHours.ToArray().All(double.IsFinite))
                findings.Add(prefix + "NONFINITE_HEB");
        }
        if (result.Diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            findings.Add("H5056_ERROR_DIAGNOSTICS");
        return new(findings.Count == 0, findings.AsReadOnly());
    }
}
