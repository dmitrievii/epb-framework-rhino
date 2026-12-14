using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IVANCALC.Compute
{
    public sealed class ParallelExecutionOptions
    {
        public int MaxDegreeOfParallelism { get; set; }
        public int GeometryBooleanConcurrency { get; set; }
        public bool Deterministic { get; set; } = true;

        public int ResolveWorkerCount(int taskCount)
        {
            if (taskCount <= 1) return 1;
            int available = Math.Max(1, Environment.ProcessorCount);
            int requested = MaxDegreeOfParallelism <= 0 ? available : MaxDegreeOfParallelism;
            return Math.Max(1, Math.Min(taskCount, Math.Min(available, requested)));
        }

        public int ResolveGeometryWorkerCount(int taskCount)
        {
            if (taskCount <= 1) return 1;
            int general = ResolveWorkerCount(taskCount);
            // RhinoCommon Brep meshing, Boolean, split and closest-point calls are
            // not assumed to be safely composable in parallel inside one Grasshopper
            // solution. Auto mode therefore keeps geometry work sequential. A caller
            // may explicitly opt in to a higher value after validating its workload.
            int requested = GeometryBooleanConcurrency <= 0
                ? 1
                : GeometryBooleanConcurrency;
            return Math.Max(1, Math.Min(taskCount, Math.Min(general, requested)));
        }
    }

    public static class DeterministicParallel
    {
        public static IReadOnlyList<TResult> Select<TSource, TResult>(
            IReadOnlyList<TSource> source,
            Func<TSource, int, TResult> selector,
            int maxDegreeOfParallelism)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (selector == null) throw new ArgumentNullException(nameof(selector));
            if (source.Count == 0) return Array.Empty<TResult>();

            var result = new TResult[source.Count];
            if (maxDegreeOfParallelism <= 1 || source.Count == 1)
            {
                for (int i = 0; i < source.Count; i++)
                    result[i] = selector(source[i], i);
                return result;
            }

            Parallel.For(
                0,
                source.Count,
                new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism },
                i => result[i] = selector(source[i], i));
            return result;
        }

        public static IReadOnlyList<TResult> SelectMany<TSource, TResult>(
            IReadOnlyList<TSource> source,
            Func<TSource, int, IEnumerable<TResult>> selector,
            int maxDegreeOfParallelism)
        {
            IReadOnlyList<TResult[]> partitions = Select(
                source,
                (item, index) => (selector(item, index) ?? Enumerable.Empty<TResult>()).ToArray(),
                maxDegreeOfParallelism);
            return partitions.SelectMany(x => x).ToArray();
        }
    }
}
