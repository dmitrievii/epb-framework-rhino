using IVANCALC.Eaw.BuildingIntegration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Read-only binding of externally sourced return-state/plant data to
/// ACTUALLY executed EN16798-7 + ISO52016 hour boundaries. Prevents a caller
/// from providing a fabricated 'executed' boundary to justify AHU electricity.</summary>
public static class En16798Part51CalculateBinding
{
    public static IReadOnlyDictionary<string,IReadOnlyList<En16798Part51SharedAhu.ZoneHour>> BindToExecuted(
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part51SharedAhu.ZoneHour>> claimed,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>> executed)
    {
        ArgumentNullException.ThrowIfNull(claimed);ArgumentNullException.ThrowIfNull(executed);
        if(claimed.Count==0 || claimed.Count!=executed.Count || claimed.Keys.Any(x=>!executed.ContainsKey(x)))
            throw new InvalidOperationException("HOLD: shared AHU zone sources do not match executed ISO zone set.");
        var mapped=new Dictionary<string,IReadOnlyList<En16798Part51SharedAhu.ZoneHour>>(StringComparer.Ordinal);
        foreach(var (zone,source) in claimed)
        {
            var real=executed[zone];
            if(source is null||real is null||source.Count!=real.Count)
                throw new InvalidOperationException("HOLD: shared AHU source calendar mismatch: "+zone);
            var verified=new En16798Part51SharedAhu.ZoneHour[source.Count];
            for(int h=0;h<source.Count;h++)
            {
                var claim=source[h];var actual=real[h];
                if(claim is null||actual is null||claim.Boundary is null ||
                   claim.ZoneId!=zone || actual.Airflow.ZoneId!=zone ||
                   claim.Boundary.Airflow.ZoneId!=zone || actual.Airflow.Hour!=h ||
                   claim.Boundary.Airflow.Hour!=h ||
                   claim.Boundary.Airflow.Scenario!=actual.Airflow.Scenario ||
                   Math.Abs(claim.Boundary.Airflow.MechanicalSupplyM3H-actual.Airflow.MechanicalSupplyM3H)>1e-7 ||
                   Math.Abs(claim.Boundary.Airflow.MechanicalExtractM3H-actual.Airflow.MechanicalExtractM3H)>1e-7 ||
                   Math.Abs(claim.Boundary.MechanicalSupplyTemperatureC-actual.MechanicalSupplyTemperatureC)>1e-6)
                    throw new InvalidOperationException("HOLD: Stage G zone-flow source does not match actual ISO52016 boundary: "+zone+":"+h);
                verified[h]=claim with { Boundary=actual };
            }
            mapped.Add(zone,verified);
        }
        return mapped;
    }
}
