using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;

internal static class B8110EnergyIndicatorReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10-15";

    public static NormReference Section11 { get; } = new(Document, Edition, "11");
    public static NormReference Equation104 { get; } = new(Document, Edition, "11.2", "(104)");
    public static NormReference Equation105 { get; } = new(Document, Edition, "11.3.1", "(105)");
    public static NormReference Equation106 { get; } = new(Document, Edition, "11.3.2", "(106)");
    public static NormReference Equation107 { get; } = new(Document, Edition, "11.3.3", "(107)");
    public static NormReference Equation108 { get; } = new(Document, Edition, "11.3.4", "(108)");
    public static NormReference Equation16 { get; } = new(Document, Edition, "7.1", "(16)");
    public static NormReference Equation46 { get; } = new(Document, Edition, "7.3.4", "(46)");
}
