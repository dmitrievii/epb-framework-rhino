namespace IVANCALC.Epb.Iso52016Part3;

public enum Iso52016Part3QualityCheckClass { NormativeRecommendation, EngineeringDiagnostic }
public sealed record Iso52016Part3QualityObservation(string CheckId,Iso52016Part3QualityCheckClass CheckClass,bool Plausible,string Message,string SourceReference);

/// <summary>Clause 7 quality-control support. ISO 52016-3 recommends plausibility checks; it does not prescribe universal numerical acceptance bounds, so callers provide project-specific plausibility predicates.</summary>
public static class Iso52016Part3QualityControl
{
    public static IReadOnlyList<Iso52016Part3QualityObservation> EvaluateFixedExtremeStates<T>(IReadOnlyDictionary<string,T> fixedStateResults,Func<string,T,bool> plausibility)
    {
        if(fixedStateResults is null||fixedStateResults.Count==0)throw new ArgumentException("At least one fixed extreme-state calculation is required.");if(plausibility is null)throw new ArgumentNullException(nameof(plausibility));
        return fixedStateResults.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new Iso52016Part3QualityObservation($"ISO52016-3-QC-EXTREME-{x.Key}",Iso52016Part3QualityCheckClass.NormativeRecommendation,plausibility(x.Key,x.Value),$"Fixed extreme state '{x.Key}' plausibility check.","ISO 52016-3 Clause 7, first quality-control check")).ToArray();
    }
    public static IReadOnlyList<Iso52016Part3QualityObservation> AnalyzeRepresentativeShortSeries(IReadOnlyList<Iso52016Part3HourlyControlTrace> trace,Func<Iso52016Part3HourlyControlTrace,Iso52016Part3HourlyControlTrace,bool> transitionPlausibility)
    {
        if(trace is null||trace.Count<2)throw new ArgumentException("Representative short series requires at least two control steps.");if(transitionPlausibility is null)throw new ArgumentNullException(nameof(transitionPlausibility));
        var result=new List<Iso52016Part3QualityObservation>();for(var i=1;i<trace.Count;i++){var ok=transitionPlausibility(trace[i-1],trace[i]);result.Add(new($"ISO52016-3-QC-TRANSITION-{trace[i-1].StepIndex}-{trace[i].StepIndex}",Iso52016Part3QualityCheckClass.NormativeRecommendation,ok,$"State change from step {trace[i-1].StepIndex} to {trace[i].StepIndex} versus control parameters.","ISO 52016-3 Clause 7, second quality-control check"));}return result;
    }
    public static Iso52016Part3QualityObservation EngineeringTraceIntegrity(IReadOnlyList<Iso52016Part3HourlyControlTrace> trace,int expectedHours)
    {
        var ok=trace.Count==expectedHours&&trace.Select((x,i)=>x.StepIndex==i).All(x=>x)&&trace.All(x=>x.PhysicalStateIdByElement.Count>0&&double.IsFinite(x.ProvisionalOperativeTemperatureCelsius));
        return new("ISO52016-3-ENG-TRACE-INTEGRITY",Iso52016Part3QualityCheckClass.EngineeringDiagnostic,ok,"Deterministic one-decision-per-hour trace integrity diagnostic.","IVANCALC engineering diagnostic; not an ISO 52016-3 Clause 7 acceptance criterion");
    }
}
