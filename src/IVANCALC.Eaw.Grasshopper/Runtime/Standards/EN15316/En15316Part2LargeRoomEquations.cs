using IVANCALC.Eaw.Grasshopper.Runtime.Physics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Binary-compatible historical entry point. New implementation and call sites use
/// En15316LargeRoomTemperatureEquations. Do not delete until downstream public API migration.</summary>
public static class En15316Part2LargeRoomEquations
{
    public static double StratificationEq6(double roomHeightM,double gradientKPerM)
        => En15316LargeRoomTemperatureEquations.StratificationEq6(roomHeightM, gradientKPerM);

    public static double RadiantEq7(double radiantFactor,double roomHeightM,double specificPowerWPerM2)
        => En15316LargeRoomTemperatureEquations.RadiantEq7(radiantFactor, roomHeightM, specificPowerWPerM2);
}
