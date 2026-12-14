using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;

internal static class B8110TotalHeatGainReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section91 { get; } = new(Document, Edition, "9.1");
    public static NormReference Equation61 { get; } = new(Document, Edition, "9.1", Equation: "(61)");
    public static NormReference Equation62 { get; } = new(Document, Edition, "9.1", Equation: "(62)");
}
