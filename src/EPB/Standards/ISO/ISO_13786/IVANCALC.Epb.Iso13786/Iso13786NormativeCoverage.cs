namespace IVANCALC.Epb.Iso13786;

public enum Iso13786CoverageStatus { Implemented, ImplementedData, ExternalReference, SourceAmbiguityPreserved, InformativeContext }
public sealed record Iso13786CoverageItem(string Id, string Clause, Iso13786CoverageStatus Status, string Implementation);

public static class Iso13786NormativeCoverage
{
    public static IReadOnlyList<Iso13786CoverageItem> Items { get; } = Build();

    private static IReadOnlyList<Iso13786CoverageItem> Build()
    {
        var rows = new List<Iso13786CoverageItem>();
        for (int i=1;i<=26;i++) rows.Add(new($"EQ-{i:00}", Clause(i), i==26 ? Iso13786CoverageStatus.SourceAmbiguityPreserved : Iso13786CoverageStatus.Implemented, $"Iso13786Equations Formula ({i})"));
        for (int i=1;i<=5;i++) rows.Add(new($"EQ-C{i:00}", $"Annex C / Formula (C.{i})", Iso13786CoverageStatus.Implemented, $"Iso13786Equations Formula (C.{i})"));
        rows.Add(new("TABLE-1","Introduction / Table 1",Iso13786CoverageStatus.InformativeContext,"EPB module descriptor M2-9"));
        rows.Add(new("TABLE-2","6.1 / Table 2",Iso13786CoverageStatus.ImplementedData,"EpbDynamicThermalPerformance output contract"));
        rows.Add(new("TABLE-3","6.3 / Table 3",Iso13786CoverageStatus.ImplementedData,"Construction area/thickness contracts"));
        rows.Add(new("TABLE-4","6.3 / Table 4",Iso13786CoverageStatus.ImplementedData,"EpbMaterialThermalProperty + EpbMaterialDynamicProperty"));
        rows.Add(new("TABLE-5","6.3 / Table 5",Iso13786CoverageStatus.ExternalReference,"ISO 6946 Rsi/Rse/Ra adapter"));
        rows.Add(new("TABLE-6","6.3 / Table 6",Iso13786CoverageStatus.ImplementedData,"PeriodSeconds typed runtime input"));
        rows.Add(new("TABLE-A1","Annex A / Table A.1",Iso13786CoverageStatus.InformativeContext,"No reference choices in standard"));
        rows.Add(new("TABLE-A2","Annex A / Table A.2",Iso13786CoverageStatus.ImplementedData,"Iso13786ChoiceSet"));
        rows.Add(new("TABLE-B1","Annex B / Table B.1",Iso13786CoverageStatus.InformativeContext,"No reference choices in standard"));
        rows.Add(new("TABLE-B2","Annex B / Table B.2",Iso13786CoverageStatus.ImplementedData,"Iso13786ChoiceSet.InformativeAnnexB"));
        rows.Add(new("TABLE-C1","Annex C / Table C.1",Iso13786CoverageStatus.ImplementedData,"Iso13786Tables.TableC1MaximumEffectiveThicknessMetres"));
        rows.Add(new("SYMBOLS","4.1 / unnumbered symbol list",Iso13786CoverageStatus.InformativeContext,"Typed names/units in public contracts"));
        return rows;
    }

    private static string Clause(int i) => i switch
    {
        <=3 => "3.1.4",
        4 => "3.1.5", 5 => "3.1.6", 6 => "3.2.3", 7 => "3.2.4", 8 or 9 => "3.2.5", 10 => "3.2.6", 11 => "3.2.7", 12 => "3.2.8",
        13 or 14 => "7.3", 15 => "7.4", 16 or 17 or 18 => "7.5", 19 or 20 => "8.2.1", 21 => "8.2.2", 22 or 23 => "8.2.3", 24 or 25 or 26 => "8.2.4",
        _ => ""
    };
}
