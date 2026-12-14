using System;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Physics;

/// <summary>EN 15316-2:2017 Clause 6.4.3 (Equations 6 and 7),
/// independently testable mathematical core. Monthly/yearly heating research performance only.
/// Empirical coefficients are not a heat-balance replacement or certification assertion.</summary>
public static class En15316LargeRoomTemperatureEquations
{
    public static double StratificationEq6(double roomHeightM,double gradientKPerM)
    {
        if(!double.IsFinite(roomHeightM)||roomHeightM<4||roomHeightM>50||
           !double.IsFinite(gradientKPerM)||gradientKPerM<0)
            throw new InvalidOperationException("EN2-4B4-060: Eq6 requires 4..50 m room and finite nonnegative K/m gradient.");
        return 10d*(gradientKPerM/16d)*(roomHeightM/2d-1.1d);
    }
    public static double RadiantEq7(double radiantFactor,double roomHeightM,double specificPowerWPerM2)
    {
        if(!double.IsFinite(radiantFactor)||radiantFactor<0||radiantFactor>1||
           !double.IsFinite(roomHeightM)||roomHeightM<4||roomHeightM>50||
           !double.IsFinite(specificPowerWPerM2)||specificPowerWPerM2<=0)
            throw new InvalidOperationException("EN2-4B4-061: Eq7 requires physical RF, room height and positive product W/m2.");
        var val=10d*(0.36d/(radiantFactor+0.2d)+0.354d*
            Math.Pow(70d/specificPowerWPerM2,0.12d)*Math.Pow(10d/roomHeightM,0.15d)-0.9d);
        if(!double.IsFinite(val))throw new InvalidOperationException("EN2-4B4-062: Eq7 emitted non-finite temperature variation.");
        return val;
    }
}
