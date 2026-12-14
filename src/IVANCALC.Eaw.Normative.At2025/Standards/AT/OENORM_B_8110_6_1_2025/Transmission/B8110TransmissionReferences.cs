using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;

internal static class B8110TransmissionReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section6 { get; } = new(Document, Edition, "6");
    public static NormReference Equation2 { get; } = new(Document, Edition, "6.1", Equation: "(2)");
    public static NormReference Equation3 { get; } = new(Document, Edition, "6.2.1", Equation: "(3)");
    public static NormReference Equation4 { get; } = new(Document, Edition, "6.2.2", Equation: "(4)");
    public static NormReference Equation5 { get; } = new(Document, Edition, "6.2.2", Equation: "(5)");
    public static NormReference Equation6 { get; } = new(Document, Edition, "6.2.2", Equation: "(6)");
    public static NormReference Equation7 { get; } = new(Document, Edition, "6.2.2", Equation: "(7)");
    public static NormReference Equation8 { get; } = new(Document, Edition, "6.2.3", Equation: "(8)");
    public static NormReference Equation9 { get; } = new(Document, Edition, "6.2.4", Equation: "(9)");
    public static NormReference Equation10 { get; } = new(Document, Edition, "6.3", Equation: "(10)");
    public static NormReference Equation11 { get; } = new(Document, Edition, "6.3", Equation: "(11)");
    public static NormReference Equation12 { get; } = new(Document, Edition, "6.3.2", Equation: "(12)");
    public static NormReference Equation13 { get; } = new(Document, Edition, "6.3.2", Equation: "(13)");
    public static NormReference Equation14 { get; } = new(Document, Edition, "6.3.2", Equation: "(14)");
    public static NormReference Equation15 { get; } = new(Document, Edition, "6.3.2", Equation: "(15)");
    public static NormReference Equation104 { get; } = new(Document, Edition, "11.2", Equation: "(104)");
}
