using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;

internal static class B8110ThermalStorageReferences
{
    private const string Document = "ONORM_B_8110_6_1_2025_10";
    private const string Edition = "2025-10";

    public static NormReference Section1011 { get; } = new(Document, Edition, "10.1.1");
    public static NormReference Section1012 { get; } = new(Document, Edition, "10.1.2");
    public static NormReference Equation77 { get; } = new(Document, Edition, "10.1.1", Equation: "(77)");
    public static NormReference Equation78 { get; } = new(Document, Edition, "10.1.2", Equation: "(78)");
}
