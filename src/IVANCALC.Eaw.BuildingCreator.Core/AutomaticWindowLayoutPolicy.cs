using System;

namespace IVANCALC.BuildingCreator.Core
{
    /// <summary>
    /// Geometry-independent architectural defaults for automatic window subdivision.
    /// The policy preserves the requested total glazing area and resolves one uniform row:
    /// equal module size and equal horizontal spacing, including equal edge spacing.
    /// </summary>
    public sealed class AutomaticWindowLayoutDecision
    {
        public int ModuleCount { get; init; } = 1;
        public double GapM { get; init; } = 0.30;
        public double PreferredWidthM { get; init; }
        public double PreferredHeightM { get; init; }
        public double PreferredAspectRatio { get; init; } = 1.50;
    }

    public static class AutomaticWindowLayoutPolicy
    {
        public const double PreferredAspectRatio = 1.50; // width / height
        public const double PreferredWindowHeightM = 1.50;
        public const double MinimumWindowHeightM = 0.75;
        public const double MaximumPreferredWindowHeightM = 1.80;
        public const double MinimumWindowWidthM = 0.60;
        public const double MaximumPreferredWindowWidthM = 2.40;
        public const double DefaultGapM = 0.30;
        public const double MinimumGapM = 0.10;
        public const int AbsoluteMaximumModules = 24;

        public static AutomaticWindowLayoutDecision Resolve(
            double targetAreaM2,
            double usableWidthM,
            double usableHeightM,
            int maximumModules,
            bool splitEnabled)
        {
            int cap = Math.Max(1, Math.Min(AbsoluteMaximumModules, maximumModules));
            if (!splitEnabled || !(targetAreaM2 > 0.0) || !(usableWidthM > 0.0) || !(usableHeightM > 0.0))
                return Single(targetAreaM2, usableWidthM, usableHeightM);

            AutomaticWindowLayoutDecision? best = null;
            double bestScore = double.PositiveInfinity;

            for (int n = 1; n <= cap; n++)
            {
                double areaPerModule = targetAreaM2 / n;
                if (!(areaPerModule > 0.0)) continue;

                // Start from the preferred 3:2 architectural proportion while preserving area.
                double width = Math.Sqrt(areaPerModule * PreferredAspectRatio);
                double height = areaPerModule / Math.Max(width, 1.0e-12);

                // A uniform row uses n+1 equal gaps: left edge, n-1 inter-window gaps, right edge.
                double maximumWidthPerModule = (usableWidthM - (n + 1) * MinimumGapM) / n;
                if (!(maximumWidthPerModule > 0.0)) continue;

                if (width > maximumWidthPerModule)
                {
                    width = maximumWidthPerModule;
                    height = areaPerModule / Math.Max(width, 1.0e-12);
                }
                if (height > usableHeightM)
                {
                    height = usableHeightM;
                    width = areaPerModule / Math.Max(height, 1.0e-12);
                }

                if (!(width > 0.0) || !(height > 0.0) ||
                    width > maximumWidthPerModule * 1.000001 ||
                    height > usableHeightM * 1.000001)
                    continue;

                double gap = (usableWidthM - n * width) / (n + 1);
                if (gap + 1.0e-9 < MinimumGapM) continue;

                double aspect = width / height;
                double sizePenalty = Math.Abs(Math.Log(Math.Max(1.0e-9, height / PreferredWindowHeightM))) +
                                     0.45 * Math.Abs(Math.Log(Math.Max(1.0e-9, aspect / PreferredAspectRatio)));
                if (width < MinimumWindowWidthM)
                    sizePenalty += 2.0 * (MinimumWindowWidthM - width) / MinimumWindowWidthM;
                if (height < MinimumWindowHeightM)
                    sizePenalty += 2.0 * (MinimumWindowHeightM - height) / MinimumWindowHeightM;
                if (width > MaximumPreferredWindowWidthM)
                    sizePenalty += 0.75 * (width - MaximumPreferredWindowWidthM) / MaximumPreferredWindowWidthM;
                if (height > MaximumPreferredWindowHeightM)
                    sizePenalty += 0.75 * (height - MaximumPreferredWindowHeightM) / MaximumPreferredWindowHeightM;

                // Prefer approximately 30 cm regular spacing strongly enough that a slightly smaller/larger module
                // is chosen before a visibly oversized gap. Modules nevertheless remain exactly equal.
                double gapPenalty = 1.50 * Math.Abs(Math.Log(Math.Max(1.0e-9, gap / DefaultGapM)));
                double score = sizePenalty + gapPenalty;
                if (score >= bestScore) continue;

                bestScore = score;
                best = new AutomaticWindowLayoutDecision
                {
                    ModuleCount = n,
                    GapM = gap,
                    PreferredWidthM = width,
                    PreferredHeightM = height,
                    PreferredAspectRatio = aspect
                };
            }

            return best ?? Single(targetAreaM2, usableWidthM, usableHeightM);
        }

        /// <summary>
        /// Deterministic physical centre positions measured from the canonical start of a facade
        /// row.  This deliberately contains no geometry/tessellation input: identical facade
        /// widths and layout decisions always resolve the same phase on every storey.
        /// </summary>
        public static double[] ResolveModuleCentreDistancesM(
            AutomaticWindowLayoutDecision decision,
            double usableWidthM)
        {
            if (decision == null || decision.ModuleCount <= 0 || !(usableWidthM > 0.0))
                return Array.Empty<double>();

            int count = Math.Max(1, decision.ModuleCount);
            if (count == 1)
                return new[] { 0.5 * usableWidthM };

            double width = Math.Max(0.0, decision.PreferredWidthM);
            double gap = Math.Max(0.0, decision.GapM);
            var centres = new double[count];
            for (int i = 0; i < count; i++)
                centres[i] = gap + 0.5 * width + i * (width + gap);
            return centres;
        }

        private static AutomaticWindowLayoutDecision Single(double area, double widthCapacity, double heightCapacity)
        {
            double width = Math.Sqrt(Math.Max(0.0, area) * PreferredAspectRatio);
            double height = width > 0.0 ? area / width : 0.0;
            if (heightCapacity > 0.0 && height > heightCapacity)
            {
                height = heightCapacity;
                width = area / Math.Max(height, 1.0e-12);
            }
            if (widthCapacity > 0.0 && width > widthCapacity)
            {
                width = widthCapacity;
                height = area / Math.Max(width, 1.0e-12);
            }
            return new AutomaticWindowLayoutDecision
            {
                ModuleCount = 1,
                GapM = DefaultGapM,
                PreferredWidthM = Math.Max(0.0, width),
                PreferredHeightM = Math.Max(0.0, height),
                PreferredAspectRatio = height > 1.0e-12 ? width / height : PreferredAspectRatio
            };
        }
    }
}
