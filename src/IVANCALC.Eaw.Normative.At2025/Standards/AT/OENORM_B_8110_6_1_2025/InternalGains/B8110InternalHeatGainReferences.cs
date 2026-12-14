using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;

internal static class B8110InternalHeatGainReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section92 { get; } = new(Document, Edition, "9.2");
    public static NormReference Equation63 { get; } = new(Document, Edition, "9.2.1", Equation: "(63)");
    public static NormReference Equation64 { get; } = new(Document, Edition, "9.2.2", Equation: "(64)");
    public static NormReference Equation65 { get; } = new(Document, Edition, "9.2.2", Equation: "(65)");
    public static NormReference Table11 { get; } = new(Document, Edition, "9.2.2", Table: "11");
}
