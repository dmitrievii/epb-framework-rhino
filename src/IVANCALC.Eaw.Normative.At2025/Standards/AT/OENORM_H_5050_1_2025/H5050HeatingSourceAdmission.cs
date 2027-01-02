using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Upstream source admission, not Part-2 numerical acceptance or an OIB allowance.</summary>
public sealed record H5050HeatingSourceAdmission(bool IsClosed, IReadOnlyList<string> Findings)
{
    public static H5050HeatingSourceAdmission Evaluate(H5056HeatingDhwResult? result)
        => Evaluate(result,false);

    public static IReadOnlyList<string> ComponentHolds(H5056RuntimeSourceEvidence? evidence)
    {
        if(evidence is null||evidence.Components.Count==0)return new[]{"MISSING"};
        var holds=new List<string>();
        if(evidence.ValidationOnly)holds.Add("VALIDATION_ONLY");
        if(!evidence.Components.Any(c=>c.ContributesToGate))holds.Add("NO_REQUIRED_COMPONENTS");
        if(evidence.Components.GroupBy(c=>c.Component,StringComparer.Ordinal).Any(g=>g.Count()!=1))
            holds.Add("DUPLICATE_COMPONENT");
        foreach(var c in evidence.Components.Where(c=>!c.GateSatisfied))
            holds.Add(c.Component+(c.ObservedPredicate.HasValue?"=OPEN":"=MISSING"));
        return holds.AsReadOnly();
    }

    public static H5050HeatingSourceAdmission Evaluate(H5056HeatingDhwResult? result,bool nationalGraph)
    {
        var findings = new List<string>();
        if (result is null || result.Zones.Count == 0)
            return new(false, new[] { "H5056_RESULT_MISSING" });
        foreach (var zone in result.Zones)
        {
            var prefix = $"H5056_ZONE:{zone.ZoneId.Value}:";
            if(nationalGraph)
            {
                if(zone.RuntimeSourceEvidence?.ConnectedInlets is null)
                    findings.Add(prefix+"COMPONENT:ConnectedInlets=MISSING");
                foreach(var hold in ComponentHolds(zone.RuntimeSourceEvidence))
                    findings.Add(prefix+"COMPONENT:"+hold);
            }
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
