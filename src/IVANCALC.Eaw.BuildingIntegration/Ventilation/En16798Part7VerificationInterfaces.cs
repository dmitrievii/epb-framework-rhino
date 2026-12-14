namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// EN 16798-7:2017-12 Clauses 7.3-7.4 and 8. Method 2 requires an externally
/// evidenced national/statistical model. This API never substitutes Method 1
/// results or silently invents a national statistical regression.
/// </summary>
public static class En16798Part7VerificationInterfaces
{
    public sealed record Method2Evidence(string ModelId,string PublicReportReference,
        string ModelScope,string CalculationMethodDescription,string ReferenceBasis,
        string ReferenceResultsDescription,string ComparisonDescription,string AccuracyGradeDescription,
        string CasesDefinition,string BasisReproductionReference,
        IReadOnlyDictionary<string,(double Min,double Max)> ApplicableInputRanges,
        IReadOnlyDictionary<string,string> DefaultsForOmittedMethod1Inputs,
        IReadOnlyList<string> InputNames,IReadOnlyList<string> OutputNames,
        string ProviderIdentity,string ProviderVersion);

    /// <summary>Provider implements external statistical equations; caller owns compliance and provenance.</summary>
    public interface IMethod2Provider
    {
        IReadOnlyDictionary<string,double> Evaluate(IReadOnlyDictionary<string,double> input);
    }

    public sealed record Method2Result(double TotalIncomingM3H,double TotalOutgoingM3H,
        string Provider,string Provenance);

    public static Method2Result RunMethod2(Method2Evidence evidence,
        IMethod2Provider provider,IReadOnlyDictionary<string,double> input)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(input);
        foreach(var value in new[]{evidence.ModelId,evidence.PublicReportReference,evidence.ModelScope,
            evidence.CalculationMethodDescription,evidence.ReferenceBasis,evidence.ReferenceResultsDescription,
            evidence.ComparisonDescription,evidence.AccuracyGradeDescription,evidence.CasesDefinition,
            evidence.ProviderIdentity,evidence.ProviderVersion})
            if(string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException("HOLD: incomplete EN16798-7 Method2 source evidence.");
        if(evidence.ReferenceBasis is not ("method1" or "measurements"))
            throw new InvalidOperationException("HOLD: Method2 basis must be method1 or measurements.");
        if(string.IsNullOrWhiteSpace(evidence.BasisReproductionReference))
            throw new InvalidOperationException("HOLD: Method2 reference/measurement dataset not identified.");
        ArgumentNullException.ThrowIfNull(evidence.ApplicableInputRanges);
        ArgumentNullException.ThrowIfNull(evidence.DefaultsForOmittedMethod1Inputs);
        ArgumentNullException.ThrowIfNull(evidence.InputNames);
        ArgumentNullException.ThrowIfNull(evidence.OutputNames);
        if(evidence.InputNames.Count==0 || evidence.InputNames.Any(string.IsNullOrWhiteSpace) ||
           evidence.InputNames.Distinct(StringComparer.Ordinal).Count()!=evidence.InputNames.Count ||
           evidence.OutputNames.Distinct(StringComparer.Ordinal).Count()!=evidence.OutputNames.Count ||
           evidence.ApplicableInputRanges.Count==0)
            throw new InvalidOperationException("HOLD: incomplete or duplicate Method2 input/output declarations.");
        if(evidence.ApplicableInputRanges.Keys.Any(k=>!evidence.InputNames.Contains(k,StringComparer.Ordinal)))
            throw new InvalidOperationException("HOLD: undeclared Method2 applicability input.");
        foreach(var required in new[]{"total_incoming_airflow_m3_h","total_outgoing_airflow_m3_h"})
            if(!evidence.OutputNames.Contains(required,StringComparer.Ordinal))
                throw new InvalidOperationException("HOLD: missing required Table 12 output " + required);
        foreach(var entry in evidence.ApplicableInputRanges)
        {
            var (min,max)=entry.Value;
            if(!double.IsFinite(min)||!double.IsFinite(max)||min>max)
                throw new InvalidOperationException("HOLD: invalid Method2 applicability ranges.");
            if(input.TryGetValue(entry.Key,out var v) && (!double.IsFinite(v)||v<min||v>max))
                throw new InvalidOperationException("HOLD: Method2 input outside validated range: "+entry.Key);
        }
        foreach(var name in evidence.InputNames)
            if(!input.TryGetValue(name,out var value)||!double.IsFinite(value))
                throw new InvalidOperationException("HOLD: missing required Method2 input: "+name);
        var outputs=provider.Evaluate(input) ?? throw new InvalidOperationException("HOLD: missing Method2 provider outputs.");
        if(!outputs.TryGetValue("total_incoming_airflow_m3_h",out var incoming) ||
           !outputs.TryGetValue("total_outgoing_airflow_m3_h",out var outgoing) ||
           !double.IsFinite(incoming)||!double.IsFinite(outgoing)||incoming<0||outgoing>0)
            throw new InvalidOperationException("HOLD: invalid signed EN16798-7 Table12 airflow outputs.");
        return new Method2Result(incoming,outgoing,evidence.ProviderIdentity,
            $"EN16798-7:METHOD2:EXTERNAL:{evidence.ModelId}:{evidence.ProviderVersion}:{evidence.PublicReportReference}");
    }

    public sealed record Method1QualityReport(string ZoneId,string Scenario,int Hour,double MassResidualKgH,
        double MassBalanceToleranceKgH,bool BalancePass,bool AllPhysicalPathsIdentified,
        bool En16798Part1RequiredFlowKeptDistinct,string Status);

    public static Method1QualityReport CheckMethod1(
        En16798Part7Method1Expanded.Result result,double toleranceKgH)
    {
        ArgumentNullException.ThrowIfNull(result);
        if(!double.IsFinite(toleranceKgH)||toleranceKgH<=0)
            throw new ArgumentOutOfRangeException(nameof(toleranceKgH));
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var identified=result.Receipts.All(r=>!string.IsNullOrWhiteSpace(r.Id)&&
            !string.IsNullOrWhiteSpace(r.Source)&&ids.Add(r.Id));
        var mass=Math.Abs(result.TotalIncomingMassKgH-result.TotalOutgoingMassKgH);
        var pass=mass<=toleranceKgH && Math.Abs(result.ResidualKgH)<=toleranceKgH;
        return new Method1QualityReport(result.ZoneId,result.Scenario,result.Hour,result.ResidualKgH,
            toleranceKgH,pass,identified,true,
            pass&&identified?"SOURCE_PHYSICAL_METHOD1_BALANCED":"HOLD: MASS_BALANCE_OR_PATH_IDENTITY");
    }
}
