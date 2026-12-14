using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Compute;

namespace IVANCALC.BuildingCreator.Core
{
    public enum ZoneCreationMode
    {
        Auto,
        AutomaticFromBuildings,
        ExplicitZones,
        Hybrid
    }

    public enum WindowCreationMode
    {
        None,
        FacadeWWR,
        GlazingToFloorRatio,
        Manual,
        ManualAndFacadeWWR,
        ManualAndGlazingToFloorRatio
    }

    public enum BoundaryRole
    {
        Wall,
        Roof,
        Ceiling,
        Floor,
        Mixed,
        Unknown
    }

    public enum ValidationSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class BuildingCreatorSettings
    {
        public ZoneCreationMode ZoneMode { get; set; } = ZoneCreationMode.Auto;
        public WindowCreationMode WindowMode { get; set; } = WindowCreationMode.None;
        public double GlazingRatio { get; set; } = 0.30;
        // Orientation band count is derived directly from OrientationValues.  The former
        // 4/8 selector was redundant and prevented arbitrary equal-width directional bands.
        public IReadOnlyList<double> OrientationValues { get; set; } = new[] { 0.25, 0.25, 0.25, 0.25 };
        public int OrientationBandCount => Math.Max(1, Math.Min(72, OrientationValues?.Count ?? 0));
        // Authoring values and geometry discretisation are independent contracts. A single
        // WWR input applies to the entire facade, but its surface normals must NEVER be
        // collapsed to a 360-degree computational band on a cylindrical host.
        // Use at least 24 local azimuth bands (15 degrees), preserving equal-width authoring
        // sectors by making the computational count an integer multiple of the input count.
        public int ComputationalBandCount => Math.Min(72,
            OrientationBandCount * Math.Max(1, (24 + OrientationBandCount - 1) / OrientationBandCount));

        public int AuthoringBandForComputationalBand(int computationalBand)
        {
            int count = ComputationalBandCount;
            int userCount = OrientationBandCount;
            int index = ((computationalBand % count) + count) % count;
            // Original user bands are centred on 0, 360/N, ..., with wrap at North.
            return (int)Math.Floor((double)index * userCount / count + 0.5) % userCount;
        }

        public IReadOnlyList<double> ComputationalOrientationValues(bool distributionShares)
        {
            IReadOnlyList<double> authored = NormalizedOrientationValues(distributionShares: false);
            double[] values = Enumerable.Range(0, ComputationalBandCount)
                .Select(i => authored[AuthoringBandForComputationalBand(i)]).ToArray();
            if (!distributionShares) return values;
            double total = values.Sum();
            if (total <= 1.0e-12)
            {
                double equal = 1.0 / values.Length;
                for (int i = 0; i < values.Length; i++) values[i] = equal;
            }
            else
            {
                for (int i = 0; i < values.Length; i++) values[i] /= total;
            }
            return values;
        }
        public double NorthAngleDegrees { get; set; }
        // Minimum unsigned surface tilt from the horizontal plane that is still
        // classified as a wall.  60° means local outward normals from 60° through
        // 120° relative to +Z are wall-like; shallower upward/downward surfaces are
        // roof/floor respectively.
        public double MinimumWallTiltDegrees { get; set; } = 60.0;
        public double MaximumFacadeGlazing { get; set; } = 1.00;
        public double MinimumZoneHeightM { get; set; } = 1.80;
        public double MaximumTopStoreyExtensionM { get; set; } = 0.50;
        public double MaximumAdjacencyGapM { get; set; } = 0.40;
        public double MinimumZoneVolumeM3 { get; set; } = 0.05;
        public double MinimumSurfaceAreaM2 { get; set; } = 0.005;
        public bool SplitAutomaticWindows { get; set; } = false;
        public int MaximumAutomaticWindowModulesPerFacade { get; set; } = 24;
        public int MaximumAutomaticStoreys { get; set; } = 200;
        public ParallelExecutionOptions Parallelism { get; set; } = new ParallelExecutionOptions();

        public IReadOnlyList<double> NormalizedOrientationValues(bool distributionShares)
        {
            int count = OrientationBandCount;
            var source = OrientationValues ?? Array.Empty<double>();
            var values = Enumerable.Range(0, count)
                .Select(i => i < source.Count ? Clamp01(source[i]) : 0.0)
                .ToArray();
            if (!distributionShares) return values;
            double sum = values.Sum();
            if (sum <= 1.0e-12)
            {
                double equal = 1.0 / count;
                for (int i = 0; i < count; i++) values[i] = equal;
                return values;
            }
            for (int i = 0; i < count; i++) values[i] /= sum;
            return values;
        }

        public static double Clamp01(double value) => Math.Max(0.0, Math.Min(1.0, value));
    }

    public sealed class StoreyBandDefinition
    {
        public int LevelIndex { get; set; }
        public double BottomM { get; set; }
        public double TopM { get; set; }
        public double HeightM => TopM - BottomM;
        public bool ExtendedByRemainder { get; set; }
    }

    public sealed class StoreyScheduleResult
    {
        public IReadOnlyList<StoreyBandDefinition> Bands { get; set; } = Array.Empty<StoreyBandDefinition>();
        public double UnzonedRemainderBottomM { get; set; }
        public double UnzonedRemainderTopM { get; set; }
        public bool HasUnzonedRemainder => UnzonedRemainderTopM > UnzonedRemainderBottomM + 1.0e-9;
    }

    public static class StoreyHeightSchedule
    {
        public static StoreyScheduleResult Build(
            double totalHeightM,
            IReadOnlyList<double> requestedHeightsM,
            double minimumZoneHeightM,
            double maximumTopExtensionM)
        {
            if (!(totalHeightM > 0.0))
                throw new ArgumentOutOfRangeException(nameof(totalHeightM));
            var heights = (requestedHeightsM ?? Array.Empty<double>())
                .Where(x => x > 0.0 && !double.IsNaN(x) && !double.IsInfinity(x))
                .ToArray();
            if (heights.Length == 0) heights = new[] { 3.0 };

            var bands = new List<StoreyBandDefinition>();
            double z = 0.0;
            int level = 0;
            while (z < totalHeightM - 1.0e-9)
            {
                double height = heights[Math.Min(level, heights.Length - 1)];
                double remaining = totalHeightM - z;
                if (remaining + 1.0e-9 < height) break;
                bands.Add(new StoreyBandDefinition
                {
                    LevelIndex = level,
                    BottomM = z,
                    TopM = z + height
                });
                z += height;
                level++;
                if (level > 10000) throw new InvalidOperationException("Storey schedule guard exceeded.");
            }

            double remainder = totalHeightM - z;
            if (bands.Count == 0)
            {
                if (totalHeightM >= minimumZoneHeightM)
                {
                    bands.Add(new StoreyBandDefinition
                    {
                        LevelIndex = 0,
                        BottomM = 0.0,
                        TopM = totalHeightM
                    });
                    z = totalHeightM;
                    remainder = 0.0;
                }
            }
            else if (remainder > 1.0e-9 && remainder + 1.0e-9 >= minimumZoneHeightM)
            {
                // A residual top band that is high enough to be a usable zone is a real
                // storey, not an UnzonedVolume.  Earlier Phase 7.22 code consulted
                // MinimumZoneHeight only when no complete storey existed, so a 1.9 m
                // remainder above several normal storeys was incorrectly discarded.
                bands.Add(new StoreyBandDefinition
                {
                    LevelIndex = level,
                    BottomM = z,
                    TopM = totalHeightM
                });
                z = totalHeightM;
                remainder = 0.0;
            }
            else if (remainder > 1.0e-9 && remainder <= maximumTopExtensionM + 1.0e-9)
            {
                StoreyBandDefinition last = bands[bands.Count - 1];
                last.TopM = totalHeightM;
                last.ExtendedByRemainder = true;
                z = totalHeightM;
                remainder = 0.0;
            }

            return new StoreyScheduleResult
            {
                Bands = bands,
                UnzonedRemainderBottomM = z,
                UnzonedRemainderTopM = remainder > 1.0e-9 ? totalHeightM : z
            };
        }
    }
}
