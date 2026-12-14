using System;

namespace IVANCALC.BuildingCreator.Core
{
    /// <summary>
    /// Deterministic geometric role rules shared by the Rhino layer and portable tests.
    /// A wall normal is expected to be almost horizontal. Any material upward or
    /// downward normal component represents an upper or lower boundary respectively.
    /// </summary>
    public static class BoundaryRoleRules
    {
        // cos(60°).  By default a surface is wall-like once its unsigned tilt
        // from the horizontal plane reaches 60°.  This corresponds to outward
        // normal polar angles 60..120° from +Z and intentionally supports sloped
        // facade architecture while preserving a simple sign rule for roofs/floors.
        public const double DefaultWallNormalZTolerance = 0.5;
        public const double DefaultDominanceFraction = 0.60;

        public static double WallNormalZToleranceFromMinimumTiltDegrees(double minimumWallTiltDegrees)
        {
            if (double.IsNaN(minimumWallTiltDegrees) || double.IsInfinity(minimumWallTiltDegrees))
                minimumWallTiltDegrees = 60.0;
            double tilt = Math.Max(0.0, Math.Min(90.0, minimumWallTiltDegrees));
            return Math.Cos(tilt * Math.PI / 180.0);
        }

        public static BoundaryRole ClassifyNormal(
            double normalZ,
            double wallNormalZTolerance = DefaultWallNormalZTolerance)
        {
            double tolerance = ClampWallTolerance(wallNormalZTolerance);
            if (normalZ > tolerance) return BoundaryRole.Roof;
            if (normalZ < -tolerance) return BoundaryRole.Floor;
            return BoundaryRole.Wall;
        }

        public static BoundaryRole ClassifyAreaShares(
            double wallArea,
            double upperArea,
            double lowerArea,
            double dominanceFraction = DefaultDominanceFraction)
        {
            wallArea = Math.Max(0.0, wallArea);
            upperArea = Math.Max(0.0, upperArea);
            lowerArea = Math.Max(0.0, lowerArea);
            double total = wallArea + upperArea + lowerArea;
            if (total <= 1.0e-12) return BoundaryRole.Unknown;

            double dominant = Math.Max(wallArea, Math.Max(upperArea, lowerArea));
            double required = Math.Max(0.50, Math.Min(1.0, dominanceFraction));
            if (dominant / total < required) return BoundaryRole.Mixed;
            if (dominant == wallArea) return BoundaryRole.Wall;
            if (dominant == upperArea) return BoundaryRole.Roof;
            return BoundaryRole.Floor;
        }


        public static bool AreOpposingNormals(
            double ax, double ay, double az,
            double bx, double by, double bz,
            double maximumDot = -0.75)
        {
            double aLength = Math.Sqrt(ax * ax + ay * ay + az * az);
            double bLength = Math.Sqrt(bx * bx + by * by + bz * bz);
            if (aLength <= 1.0e-12 || bLength <= 1.0e-12) return false;
            double dot = (ax * bx + ay * by + az * bz) / (aLength * bLength);
            return dot <= Math.Max(-1.0, Math.Min(1.0, maximumDot));
        }

        private static double ClampWallTolerance(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                return DefaultWallNormalZTolerance;
            return Math.Max(0.0, Math.Min(0.95, Math.Abs(value)));
        }
    }
}
