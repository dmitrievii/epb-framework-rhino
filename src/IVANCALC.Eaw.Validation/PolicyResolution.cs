using System.Text.Json;

namespace IVANCALC.Eaw.Validation;

/// <summary>One explicit ambiguity choice. Keys are stable normative anomaly dimensions.</summary>
public sealed record ValidationPolicySet(IReadOnlyDictionary<string, string> Choices)
{
    public string? Get(string key) => Choices.TryGetValue(key, out var value) ? value : null;
}

public sealed record CandidateValidationScore(
    string CandidateId,
    string SourcePath,
    ValidationPolicySet PolicySet,
    int Checks,
    int Failures,
    double SumAbsoluteDisplayDelta,
    string Status);

public sealed record PolicyDimensionResolution(
    string PolicyKey,
    string AnomalyId,
    string Status,
    string? ResolvedValue,
    IReadOnlyList<string> SurvivingValues,
    string Evidence);

public sealed record PolicyResolutionReport(
    string SchemaVersion,
    string Standard,
    int CandidateCount,
    int PassingCandidateCount,
    IReadOnlyList<CandidateValidationScore> Candidates,
    IReadOnlyList<PolicyDimensionResolution> Resolutions,
    string OverallStatus);

/// <summary>
/// Resolves policy dimensions only from candidates that pass every supplied normative oracle check.
/// The engine deliberately distinguishes RESOLVED, UNDERDETERMINED, UNRESOLVED and NOT_EXERCISED.
/// </summary>
public static class PolicyResolutionEngine
{
    public static PolicyResolutionReport Resolve(
        IReadOnlyList<CandidateValidationScore> candidates,
        IReadOnlyDictionary<string, string> policyKeyToAnomaly,
        IReadOnlySet<string>? exercisedPolicyKeys = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(policyKeyToAnomaly);
        var pass = candidates.Where(x => x.Failures == 0).ToArray();
        var resolutions = new List<PolicyDimensionResolution>();
        foreach (var (key, anomaly) in policyKeyToAnomaly.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            if (exercisedPolicyKeys is not null && !exercisedPolicyKeys.Contains(key))
            {
                resolutions.Add(new(key, anomaly, "NOT_EXERCISED", null, Array.Empty<string>(),
                    "The B 8110-6-2 execution set did not exercise this policy dimension."));
                continue;
            }
            var values = pass.Select(x => x.PolicySet.Get(key))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            if (pass.Length == 0 || values.Length == 0)
            {
                resolutions.Add(new(key, anomaly, "UNRESOLVED", null, values,
                    "No all-oracle-pass candidate exists for this policy dimension."));
            }
            else if (values.Length == 1)
            {
                resolutions.Add(new(key, anomaly, "RESOLVED", values[0], values,
                    $"All {pass.Length} all-oracle-pass candidate(s) use the same value."));
            }
            else
            {
                resolutions.Add(new(key, anomaly, "UNDERDETERMINED", null, values,
                    "More than one policy value survives all normative oracle checks."));
            }
        }
        var overall = pass.Length == 0 ? "NO_PASSING_CANDIDATE" :
            resolutions.Where(x => x.Status != "NOT_EXERCISED").All(x => x.Status == "RESOLVED")
                ? "RESOLVED" : "PARTIALLY_RESOLVED";
        return new("1.0.0", "ÖNORM B 8110-6-2:2025-10", candidates.Count, pass.Length, candidates, resolutions, overall);
    }
}

/// <summary>Central comparator for published two-decimal validation values.</summary>
public static class DisplayedRoundingComparator
{
    public const double Guard = 0.0000001;
    public static bool Matches(double displayed, double candidate, int decimals = 2)
    {
        if (!double.IsFinite(candidate)) return false;
        var half = 0.5 * Math.Pow(10.0, -decimals);
        return candidate >= displayed - half - Guard && candidate < displayed + half + Guard;
    }
}

public static class CandidateBundleScorer
{
    public static CandidateValidationScore Score(string candidatePath, string fixtureDirectory)
    {
        candidatePath = Path.GetFullPath(candidatePath);
        fixtureDirectory = Path.GetFullPath(fixtureDirectory);
        using var candidateDoc = JsonDocument.Parse(File.ReadAllText(candidatePath));
        var root = candidateDoc.RootElement;
        var id = root.TryGetProperty("candidateId", out var idEl) ? idEl.GetString() ?? Path.GetFileNameWithoutExtension(candidatePath) : Path.GetFileNameWithoutExtension(candidatePath);
        var policy = ReadPolicy(root);
        var candidateCases = root.GetProperty("cases").EnumerateArray()
            .ToDictionary(x => x.GetProperty("caseId").GetString()!, x => x.Clone(), StringComparer.Ordinal);
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixtureDirectory, "manifest.json")));
        var caseIds = manifest.RootElement.GetProperty("caseIds").EnumerateArray().Select(x => x.GetString()!).ToArray();
        var checks = 0; var failures = 0; var absDelta = 0.0;
        foreach (var caseId in caseIds)
        {
            using var f = JsonDocument.Parse(File.ReadAllText(Path.Combine(fixtureDirectory, caseId + ".json")));
            if (!candidateCases.TryGetValue(caseId, out var actualCase)) { failures++; continue; }
            var exp = f.RootElement.GetProperty("expected");
            var actualHeating = actualCase.GetProperty("heatingCases").EnumerateArray().ToDictionary(x => x.GetProperty("caseNumber").GetInt32());
            foreach (var eh in exp.GetProperty("heatingCases").EnumerateArray())
            {
                var n = eh.GetProperty("caseNumber").GetInt32();
                if (!actualHeating.TryGetValue(n, out var ah)) { failures++; continue; }
                CompareVector(eh.GetProperty("monthlyHeatingDemandKWh"), ah.GetProperty("monthlyHeatingDemandKWh"), ref checks, ref failures, ref absDelta);
                CompareScalar(eh.GetProperty("annualSpecificHeatingDemandKWhPerM2A").GetDouble(), ah.GetProperty("annualSpecificHeatingDemandKWhPerM2A").GetDouble(), ref checks, ref failures, ref absDelta);
            }
            if (exp.TryGetProperty("coolingDemand", out var ec))
            {
                if (!actualCase.TryGetProperty("coolingDemand", out var ac)) failures++;
                else
                {
                    CompareVector(ec.GetProperty("monthlyCoolingDemandKWh"), ac.GetProperty("monthlyCoolingDemandKWh"), ref checks, ref failures, ref absDelta);
                    CompareScalar(ec.GetProperty("annualSpecificCoolingDemandKWhPerM2A").GetDouble(), ac.GetProperty("annualSpecificCoolingDemandKWhPerM2A").GetDouble(), ref checks, ref failures, ref absDelta);
                }
            }
            if (exp.TryGetProperty("externalCoolingDemand", out var ee))
            {
                if (!actualCase.TryGetProperty("externalCoolingDemand", out var ae)) { failures++; continue; }
                var ad = ae.EnumerateArray().ToDictionary(x => x.GetProperty("climateBasis").GetString()!, StringComparer.Ordinal);
                foreach (var e in ee.EnumerateArray())
                {
                    var basis=e.GetProperty("climateBasis").GetString()!;
                    if (!ad.TryGetValue(basis, out var a)) { failures++; continue; }
                    CompareVector(e.GetProperty("monthlyExternalCoolingDemandKWh"), a.GetProperty("monthlyExternalCoolingDemandKWh"), ref checks, ref failures, ref absDelta);
                    CompareScalar(e.GetProperty("annualSpecificExternalCoolingDemandKWhPerM3A").GetDouble(), a.GetProperty("annualSpecificExternalCoolingDemandKWhPerM3A").GetDouble(), ref checks, ref failures, ref absDelta);
                }
            }
        }
        return new(id, candidatePath, policy, checks, failures, absDelta, failures == 0 ? "PASS" : "FAIL");
    }

    private static ValidationPolicySet ReadPolicy(JsonElement root)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("policySet", out var p) && p.ValueKind == JsonValueKind.Object)
            foreach (var property in p.EnumerateObject()) values[property.Name] = property.Value.GetString() ?? property.Value.ToString();
        return new(values);
    }
    private static void CompareVector(JsonElement expected, JsonElement actual, ref int checks, ref int failures, ref double absDelta)
    {
        var e=expected.EnumerateArray().Select(x=>x.GetDouble()).ToArray();
        var a=actual.EnumerateArray().Select(x=>x.GetDouble()).ToArray();
        if (a.Length != e.Length) { failures++; return; }
        for (var i=0;i<e.Length;i++) CompareScalar(e[i],a[i],ref checks,ref failures,ref absDelta);
    }
    private static void CompareScalar(double expected, double actual, ref int checks, ref int failures, ref double absDelta)
    {
        checks++; absDelta += Math.Abs(actual-expected);
        if (!DisplayedRoundingComparator.Matches(expected,actual)) failures++;
    }
}
