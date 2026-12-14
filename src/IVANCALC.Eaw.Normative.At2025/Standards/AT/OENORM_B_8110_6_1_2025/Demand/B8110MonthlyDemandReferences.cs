using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;

internal static class B8110MonthlyDemandReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section102 { get; } = new(Document, Edition, "10.2");
    public static NormReference Section103 { get; } = new(Document, Edition, "10.3");
    public static NormReference Section104 { get; } = new(Document, Edition, "10.4");
    public static NormReference Section105 { get; } = new(Document, Edition, "10.5");

    public static NormReference Equation79 { get; } = Ref("10.2", 79);
    public static NormReference Equation80 { get; } = Ref("10.2.1", 80);
    public static NormReference Equation81 { get; } = Ref("10.2.1", 81);
    public static NormReference Equation82 { get; } = Ref("10.2.1", 82);
    public static NormReference Equation83 { get; } = Ref("10.2.2", 83);
    public static NormReference Equation84 { get; } = Ref("10.2.2", 84);
    public static NormReference Equation85 { get; } = Ref("10.2.2", 85);
    public static NormReference Equation86 { get; } = Ref("10.3", 86);
    public static NormReference Equation87 { get; } = Ref("10.3.1", 87);
    public static NormReference Equation88 { get; } = Ref("10.3.1", 88);
    public static NormReference Equation89 { get; } = Ref("10.3.1", 89);
    public static NormReference Equation90 { get; } = Ref("10.3.2", 90);
    public static NormReference Equation91 { get; } = Ref("10.3.2", 91);
    public static NormReference Equation92 { get; } = Ref("10.3.2", 92);
    public static NormReference Equation93 { get; } = Ref("10.4", 93);
    public static NormReference Equation94 { get; } = Ref("10.4", 94);
    public static NormReference Equation95 { get; } = Ref("10.4", 95);
    public static NormReference Equation96 { get; } = Ref("10.4", 96);
    public static NormReference Equation97 { get; } = Ref("10.4.1", 97);
    public static NormReference Equation98 { get; } = Ref("10.4.2", 98);
    public static NormReference Equation99 { get; } = Ref("10.5", 99);
    public static NormReference Equation100 { get; } = Ref("10.5", 100);
    public static NormReference Equation101 { get; } = Ref("10.5", 101);
    public static NormReference Equation102 { get; } = Ref("10.5.1", 102);
    public static NormReference Equation103 { get; } = Ref("10.5.2", 103);

    private static NormReference Ref(string section, int equation) =>
        new(Document, Edition, section, Equation: $"({equation})");
}
