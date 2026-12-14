namespace IVANCALC.Epb.Iso52022;

public enum Iso52022CoverageStatus { Implemented, ImplementedData, ExternalDependency, InformativeContext, SourceIssuePreserved }
public sealed record Iso52022CoverageItem(string StandardPart,string Id,string Clause,Iso52022CoverageStatus Status,string Implementation);
public static class Iso52022NormativeCoverage
{
    public static IReadOnlyList<Iso52022CoverageItem> Items { get; }=Build();
    private static IReadOnlyList<Iso52022CoverageItem> Build()
    {
        var r=new List<Iso52022CoverageItem>();
        for(int i=1;i<=9;i++)r.Add(new("Part1",$"EQ-P1-{i:00}",i<=2?"6.3.2":i<=5?"6.4.2":"6.4.3-6.4.4",Iso52022CoverageStatus.Implemented,$"Iso52022Part1Equations Formula ({i})"));
        for(int i=1;i<=22;i++)r.Add(new("Part3",$"EQ-P3-{i:00}",i<=4?"6.4.3":i<=8?"6.4.4.1":i<=13?"6.4.4.2":i<=21?"6.4.4.3":"6.4.5",i is 13 or 21?Iso52022CoverageStatus.SourceIssuePreserved:Iso52022CoverageStatus.Implemented,$"Part3 Formula ({i})"));
        for(int i=1;i<=7;i++)r.Add(new("Part3",$"EQ-E-{i:00}","Annex E",Iso52022CoverageStatus.Implemented,$"Annex E Formula (E.{i}) / opening-area procedure"));
        for(int i=1;i<=5;i++)r.Add(new("Part3",$"EQ-D-{i:00}","Annex D",Iso52022CoverageStatus.Implemented,$"Annex D Formula (D.{i})"));
        r.Add(new("Part3","D6-GLOBAL","Annex D.6",Iso52022CoverageStatus.Implemented,"0.85 direct + 0.15 diffuse global mixture"));
        r.Add(new("Part3","TABLE-D1","Annex D / Table D.1",Iso52022CoverageStatus.ImplementedData,"Normative view-factor transcription"));
        r.Add(new("Part3","TABLE-D2","Annex D / Table D.2",Iso52022CoverageStatus.ImplementedData,"Native discriminator tests"));
        r.Add(new("Part3","TABLE-F1","Annex F / Table F.1",Iso52022CoverageStatus.ImplementedData,"Air/SF6/argon/krypton/xenon linear properties"));
        r.Add(new("Part3","BC-6.4.6","6.4.6",Iso52022CoverageStatus.ImplementedData,"Reference and summer boundary-condition sets"));
        r.Add(new("Part3","EXT-OPTICS","6.3.1 / C.1",Iso52022CoverageStatus.ExternalDependency,"EN 410 / ISO 9050 optical product data supplied through typed input"));
        r.Add(new("Part3","EXT-SHADE","6.3.1 / C.1",Iso52022CoverageStatus.ExternalDependency,"EN 14500 solar-protection product data supplied through typed input"));
        r.Add(new("Part3","EXT-GAP","6.3.2 / C.1",Iso52022CoverageStatus.ExternalDependency,"EN 673 / ISO 10292 vertical gas-gap Nusselt dependency reproduced for Eq. (9) support"));
        r.Add(new("Part1+3","TR","ISO/TR 52022-2",Iso52022CoverageStatus.InformativeContext,"Informative authoring defaults and Annex-H validation only; no normative ownership"));
        return r;
    }
}
