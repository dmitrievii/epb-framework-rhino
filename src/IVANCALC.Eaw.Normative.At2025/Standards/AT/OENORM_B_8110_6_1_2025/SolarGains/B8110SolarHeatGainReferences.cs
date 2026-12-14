using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;

internal static class B8110SolarHeatGainReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section93 { get; } = new(Document, Edition, "9.3");
    public static NormReference Equation66 { get; } = new(Document, Edition, "9.3.1.1", Equation: "(66)");
    public static NormReference Equation67 { get; } = new(Document, Edition, "9.3.1.2.1", Equation: "(67)");
    public static NormReference Equation68 { get; } = new(Document, Edition, "9.3.1.2.1", Equation: "(68)");
    public static NormReference Equation69 { get; } = new(Document, Edition, "9.3.2", Equation: "(69)");
    public static NormReference Equation70 { get; } = new(Document, Edition, "9.3.2", Equation: "(70)");
    public static NormReference Equation71 { get; } = new(Document, Edition, "9.3.2.1", Equation: "(71)");
    public static NormReference Equation72 { get; } = new(Document, Edition, "9.3.3", Equation: "(72)");
    public static NormReference Equation73 { get; } = new(Document, Edition, "9.3.3", Equation: "(73)");
    public static NormReference Equation74 { get; } = new(Document, Edition, "9.3.3.1", Equation: "(74)");
    public static NormReference Equation75 { get; } = new(Document, Edition, "9.3.3.1", Equation: "(75)");
    public static NormReference Equation76 { get; } = new(Document, Edition, "9.3.3.2", Equation: "(76)");
    public static NormReference Table12 { get; } = new(Document, Edition, "9.3.1.2.1", Table: "12");
    public static NormReference Table13 { get; } = new(Document, Edition, "9.3.1.2.1", Table: "13");
    public static NormReference Table14 { get; } = new(Document, Edition, "9.3.1.2.1", Table: "14");
    public static NormReference Table16 { get; } = new(Document, Edition, "9.3.3.2", Table: "16");
    public static NormReference Table17 { get; } = new(Document, Edition, "9.3.3.2", Table: "17");
    public static NormReference Table18 { get; } = new(Document, Edition, "9.4.1", Table: "18");
}
