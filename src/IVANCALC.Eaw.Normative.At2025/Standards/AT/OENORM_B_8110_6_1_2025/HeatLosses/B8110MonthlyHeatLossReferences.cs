using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;

internal static class B8110MonthlyHeatLossReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section8 { get; } = new(Document, Edition, "8");
    public static NormReference Equation47 { get; } = new(Document, Edition, "8.1", Equation: "(47)");
    public static NormReference Equation48 { get; } = new(Document, Edition, "8.2", Equation: "(48)");
    public static NormReference Equation49 { get; } = new(Document, Edition, "8.2", Equation: "(49)");
    public static NormReference Equation50 { get; } = new(Document, Edition, "8.3", Equation: "(50)");
    public static NormReference Equation51 { get; } = new(Document, Edition, "8.4.1.1", Equation: "(51)");
    public static NormReference Equation52 { get; } = new(Document, Edition, "8.4.1.1", Equation: "(52)");
    public static NormReference Equation53 { get; } = new(Document, Edition, "8.4.1.2", Equation: "(53)");
    public static NormReference Equation54 { get; } = new(Document, Edition, "8.4.1.2", Equation: "(54)");
    public static NormReference Equation55 { get; } = new(Document, Edition, "8.4.1.3", Equation: "(55)");
    public static NormReference Equation56 { get; } = new(Document, Edition, "8.4.1.3", Equation: "(56)");
    public static NormReference Equation57 { get; } = new(Document, Edition, "8.4.2", Equation: "(57)");
    public static NormReference Equation58 { get; } = new(Document, Edition, "8.4.2", Equation: "(58)");
    public static NormReference Equation59 { get; } = new(Document, Edition, "8.4.3", Equation: "(59)");
    public static NormReference Equation60 { get; } = new(Document, Edition, "8.4.3", Equation: "(60)");
}
