using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Analysis.Contracts;

namespace IVANCALC.BuildingCreator.Core
{
    public sealed class FacadeCapacity
    {
        public string BoundaryId { get; set; } = string.Empty;
        public OrientationSector Orientation { get; set; }
        public double GrossAreaM2 { get; set; }
        public double ManualOpeningAreaM2 { get; set; }
        public double MaximumGlazingFraction { get; set; } = 1.00;
        public double AvailableCapacityM2 => Math.Max(0.0,
            GrossAreaM2 * Math.Max(0.0, Math.Min(1.0, MaximumGlazingFraction)) - ManualOpeningAreaM2);
    }

    public sealed class WindowAllocationResult
    {
        public IReadOnlyDictionary<string, double> AutomaticAreaByBoundaryM2 { get; set; }
            = new Dictionary<string, double>();
        public double RequestedAutomaticAreaM2 { get; set; }
        public double AllocatedAutomaticAreaM2 { get; set; }
        public double UnallocatedAreaM2 { get; set; }
        public bool Redistributed { get; set; }
    }

    public static class WindowAuthoringMath
    {
        /// <summary>
        /// Automatic area still required to meet a direct facade WWR target. Manual glazing is
        /// part of the target, never additional to it.
        /// </summary>
        public static double MissingFacadeWwrArea(double grossFacadeAreaM2, double targetWwr, double manualGlazingAreaM2)
        {
            var gross = Math.Max(0.0, grossFacadeAreaM2);
            var ratio = Math.Max(0.0, Math.Min(1.0, targetWwr));
            var manual = Math.Max(0.0, manualGlazingAreaM2);
            return Math.Max(0.0, gross * ratio - manual);
        }
    }

    public static class WindowAllocationSolver
    {
        public static WindowAllocationResult AllocateGlazingToFloorRatio(
            IReadOnlyList<FacadeCapacity> facades,
            double targetTotalGlazingM2,
            IReadOnlyDictionary<OrientationSector, double> directionShares)
        {
            facades = facades ?? Array.Empty<FacadeCapacity>();
            var result = facades.ToDictionary(x => x.BoundaryId, _ => 0.0, StringComparer.Ordinal);
            double manualTotal = facades.Sum(x => Math.Max(0.0, x.ManualOpeningAreaM2));
            double requestedAutomatic = Math.Max(0.0, targetTotalGlazingM2 - manualTotal);
            if (requestedAutomatic <= 1.0e-12 || facades.Count == 0)
            {
                return new WindowAllocationResult
                {
                    AutomaticAreaByBoundaryM2 = result,
                    RequestedAutomaticAreaM2 = requestedAutomatic,
                    AllocatedAutomaticAreaM2 = 0.0,
                    UnallocatedAreaM2 = requestedAutomatic
                };
            }

            var shares = NormalizeShares(directionShares);
            bool redistributed = false;

            foreach (IGrouping<OrientationSector, FacadeCapacity> group in facades.GroupBy(x => x.Orientation))
            {
                double orientationTarget = requestedAutomatic * GetShare(shares, group.Key);
                AllocateWithinGroup(group.ToArray(), orientationTarget, result);
            }

            double allocated = result.Values.Sum();
            double overflow = requestedAutomatic - allocated;
            int guard = 0;
            while (overflow > 1.0e-8 && guard++ < 32)
            {
                var candidates = facades
                    .Select(x => new
                    {
                        Facade = x,
                        Spare = Math.Max(0.0, x.AvailableCapacityM2 - result[x.BoundaryId])
                    })
                    .Where(x => x.Spare > 1.0e-8)
                    .ToArray();
                if (candidates.Length == 0) break;
                double spareTotal = candidates.Sum(x => x.Spare);
                if (spareTotal <= 1.0e-12) break;
                double moved = 0.0;
                foreach (var candidate in candidates)
                {
                    double addition = Math.Min(candidate.Spare, overflow * candidate.Spare / spareTotal);
                    result[candidate.Facade.BoundaryId] += addition;
                    moved += addition;
                }
                if (moved <= 1.0e-10) break;
                overflow -= moved;
                redistributed = true;
            }

            allocated = result.Values.Sum();
            return new WindowAllocationResult
            {
                AutomaticAreaByBoundaryM2 = result,
                RequestedAutomaticAreaM2 = requestedAutomatic,
                AllocatedAutomaticAreaM2 = allocated,
                UnallocatedAreaM2 = Math.Max(0.0, requestedAutomatic - allocated),
                Redistributed = redistributed
            };
        }

        private static void AllocateWithinGroup(
            IReadOnlyList<FacadeCapacity> group,
            double target,
            IDictionary<string, double> result)
        {
            double remaining = Math.Max(0.0, target);
            var active = group
                .Select(x => new WeightedFacade(x, Math.Max(0.0, x.GrossAreaM2)))
                .ToList();
            int guard = 0;
            while (remaining > 1.0e-8 && active.Count > 0 && guard++ < 32)
            {
                double weightSum = active.Sum(x => x.Weight);
                if (weightSum <= 1.0e-12) break;
                double moved = 0.0;
                var next = new List<WeightedFacade>();
                foreach (WeightedFacade item in active)
                {
                    double current = result[item.Facade.BoundaryId];
                    double spare = Math.Max(0.0, item.Facade.AvailableCapacityM2 - current);
                    double proposed = remaining * item.Weight / weightSum;
                    double addition = Math.Min(spare, proposed);
                    result[item.Facade.BoundaryId] = current + addition;
                    moved += addition;
                    if (spare - addition > 1.0e-8) next.Add(item);
                }
                if (moved <= 1.0e-10) break;
                remaining -= moved;
                active = next;
            }
        }

        private sealed class WeightedFacade
        {
            public WeightedFacade(FacadeCapacity facade, double weight)
            {
                Facade = facade;
                Weight = weight;
            }

            public FacadeCapacity Facade { get; }
            public double Weight { get; }
        }

        private static Dictionary<OrientationSector, double> NormalizeShares(
            IReadOnlyDictionary<OrientationSector, double> shares)
        {
            var result = new Dictionary<OrientationSector, double>();
            if (shares != null)
            {
                foreach (var pair in shares)
                    result[pair.Key] = Math.Max(0.0, pair.Value);
            }
            double sum = result.Values.Sum();
            if (sum <= 1.0e-12)
            {
                result[OrientationSector.N] = 0.25;
                result[OrientationSector.E] = 0.25;
                result[OrientationSector.S] = 0.25;
                result[OrientationSector.W] = 0.25;
                return result;
            }
            foreach (OrientationSector key in result.Keys.ToArray()) result[key] /= sum;
            return result;
        }

        private static double GetShare(IReadOnlyDictionary<OrientationSector, double> shares, OrientationSector sector)
        {
            double value;
            return shares.TryGetValue(sector, out value) ? value : 0.0;
        }
    }
}
