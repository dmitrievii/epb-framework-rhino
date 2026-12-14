using IVANCALC.Eaw.Core.Model;
namespace IVANCALC.Eaw.Normative.At2025.H5056_1;
/// <summary>Source-declared historical lower-edge hourly classes, not independent climate or daily chronology. Comparison only.</summary>
public sealed record H5056ComparisonClimateClasses(string SourceId, double[][] Hours, ClimateBasis? Basis=null)
{
    public void RequireBasis(ClimateBasis basis)
    {
        if(Basis!=basis) throw new InvalidOperationException("REF7C: climate class basis does not match the requested climate.");
    }
    public double[][] CopyHours()
    {
        if(string.IsNullOrWhiteSpace(SourceId) || Hours is null || Hours.Length!=12 || Hours.Where((a,i)=>a is null || a.Length!=66 || a.Any(x=>!double.IsFinite(x)||x<0) || Math.Abs(a.Sum()-DateTime.DaysInMonth(2025,i+1)*24)>1e-8).Any())
            throw new InvalidOperationException("REF7C: invalid source or climate-class calendar (lower edge -30..35 C, common year).");
        return Hours.Select(a=>a.ToArray()).ToArray();
    }
}
