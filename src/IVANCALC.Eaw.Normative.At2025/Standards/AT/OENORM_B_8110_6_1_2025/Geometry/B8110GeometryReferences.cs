using IVANCALC.Eaw.Core.Normative;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;

internal static class B8110GeometryReferences
{
    public static NormReference GeometrySection { get; } = new(
        "ONORM_B_8110_6_1_2025_10",
        "2025-10",
        "5",
        Note: "Gebäudegeometrie and reference floor area BF.");

    public static NormReference CharacteristicLength { get; } = new(
        "ONORM_B_8110_6_1_2025_10",
        "2025-10",
        "5",
        Equation: "(1)",
        Note: "Characteristic length l_c = V / A.");
}
