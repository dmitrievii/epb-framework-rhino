using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.BuildingCreator.Core
{
    /// <summary>
    /// Portable invariants used by the M2 geometry closure. The Rhino layer owns geometric
    /// sampling; this class owns only unit-safe analytical projection and source-area closure.
    /// </summary>
    public static class AnalyticalGeometryClosureMath
    {
        public static double HorizontalProjectedArea(double surfaceArea, double normalZ)
        {
            if (!(surfaceArea > 0.0) || !double.IsFinite(surfaceArea) || !double.IsFinite(normalZ))
                return 0.0;
            return surfaceArea * Math.Clamp(Math.Abs(normalZ), 0.0, 1.0);
        }

        public static double HorizontalProjectedArea(IEnumerable<(double Area, double NormalZ)> cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            return cells.Sum(x => HorizontalProjectedArea(x.Area, x.NormalZ));
        }

        public static double SourceAreaTolerance(double authoritativeSourceArea)
        {
            if (!(authoritativeSourceArea > 0.0) || !double.IsFinite(authoritativeSourceArea))
                throw new ArgumentOutOfRangeException(nameof(authoritativeSourceArea));
            return Math.Max(0.01, authoritativeSourceArea * 0.005);
        }

        public static bool ExceedsAuthoritativeSourceArea(double authoritativeSourceArea, double assignedArea)
        {
            if (!(assignedArea >= 0.0) || !double.IsFinite(assignedArea)) return true;
            return assignedArea > authoritativeSourceArea + SourceAreaTolerance(authoritativeSourceArea);
        }
    }
}
