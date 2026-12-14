using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using IVANCALC.Epb.Core;

namespace IVANCALC.Epb.Iso52016;

/// <summary>Run-local coefficient storage. Sparse assembly uses the same ordered
/// additions as dense assembly. Structural zeros are absent, never thresholded.</summary>
internal sealed class E4CThermalMatrix
{
    private const int EntryLimit=2_000_000;
    private int nonzeros;
    private readonly int n;
    private readonly double[,]? dense;
    private readonly Dictionary<int,double>[]? rows;
    // Run-local symbolic plan; exact support match (not a hash or numeric equality).
    private int[][]? symbolicSupport, symbolicBlocks;
    private bool[]? symbolicInterior;
    internal int LargestFactoredBlockNodes {get;private set;}
    internal int SymbolicBuilds {get;private set;}
    internal int SymbolicReuses {get;private set;}
    private int[][] SymbolicBlocks(bool[]? interior,CancellationToken token,Func<string,IDisposable?>? phaseScope)
    {
        token.ThrowIfCancellationRequested();
        bool same=symbolicSupport is not null && ((symbolicInterior is null && interior is null)||
            (symbolicInterior is not null && interior is not null && symbolicInterior.AsSpan().SequenceEqual(interior)));
        if(same)for(int i=0;i<n;i++)
        {
            var keys=symbolicSupport![i];
            if(keys.Length!=rows![i].Count||keys.Any(j=>!rows[i].ContainsKey(j))){same=false;break;}
        }
        if(same){using var scope=phaseScope?.Invoke("matrix_symbolic_reuse");SymbolicReuses++;return symbolicBlocks!;}
        using var build=phaseScope?.Invoke("matrix_symbolic_build");
        var blocks=ConnectedBlocks();
        if(interior is not null)for(int b=0;b<blocks.Length;b++)blocks[b]=OrderBlock(blocks[b],interior,token);
        // Publish only a complete, successful plan; never retain a partial ordering.
        symbolicSupport=rows!.Select(row=>row.Keys.ToArray()).ToArray();
        symbolicInterior=interior?.ToArray();symbolicBlocks=blocks;SymbolicBuilds++;
        return blocks;
    }
    internal E4CThermalMatrix(int size,bool sparse)
    {
        n=size;
        if(sparse)rows=Enumerable.Range(0,n).Select(_=>new Dictionary<int,double>()).ToArray();
        else dense=new double[n,n];
    }
    internal double this[int i,int j]
    {
        get=>dense is not null?dense[i,j]:rows![i].GetValueOrDefault(j);
        set
        {
            if(dense is not null){dense[i,j]=value;return;}
            var row=rows![i];
            if(value==0){if(row.Remove(j))nonzeros--;return;}
            if(!row.ContainsKey(j))
            {
                if(nonzeros>=EntryLimit)throw new NotSupportedException("E4C-HOLD: sparse assembly entry limit");
                nonzeros++;
            }
            row[j]=value;
        }
    }
    internal void Clear(){if(dense is not null)Array.Clear(dense);else {foreach(var row in rows!)row.Clear();nonzeros=0;}}
    internal void CopyFrom(E4CThermalMatrix source)
    {
        if(dense is not null)Array.Copy(source.dense!,dense,dense.Length);
        else
        {
            Clear();
            for(int i=0;i<n;i++)foreach(var (j,v) in source.rows![i])rows![i].Add(j,v);
            nonzeros=source.nonzeros;
        }
    }
    internal bool ExactEquals(E4CThermalMatrix other)
    {
        if(n!=other.n||(dense is null)!=(other.dense is null))return false;
        if(dense is not null)
        {
            for(int i=0;i<n;i++)for(int j=0;j<n;j++)if(Bits(dense[i,j])!=Bits(other.dense![i,j]))return false;
        }
        else for(int i=0;i<n;i++)
        {
            var a=rows![i];var b=other.rows![i];if(a.Count!=b.Count)return false;
            foreach(var (j,v) in a)if(!b.TryGetValue(j,out var w)||Bits(v)!=Bits(w))return false;
        }
        return true;
    }
    private static long Bits(double x)=>BitConverter.DoubleToInt64Bits(x);
    internal int[][] ConnectedBlocks()
    {
        // Weak connected components of the actual nonzero graph: independent
        // physical blocks only, not arbitrary zone partitions. The natural
        // index order inside each block preserves the dense pivot tie rule.
        var parent=Enumerable.Range(0,n).ToArray();
        int Root(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
        for(int i=0;i<n;i++)foreach(int j in rows![i].Keys)
        {int a=Root(i),b=Root(j);if(a!=b)parent[b]=a;}
        return Enumerable.Range(0,n).GroupBy(Root).Select(g=>g.ToArray()).ToArray();
    }
    internal Func<double[],double[]> Factor(CancellationToken cancellationToken)=>Factor(cancellationToken,null);
    internal Func<double[],double[]> Factor(CancellationToken cancellationToken,bool[]? interior)=>Factor(cancellationToken,interior,false,null);
    internal Func<double[],double[]> Factor(CancellationToken cancellationToken,bool[]? interior,bool reuseSymbolic,Func<string,IDisposable?>? phaseScope)
    {
        if(dense is not null){LargestFactoredBlockNodes=n;return new Iso52016HourlySolver.StaticMatrixFactorization(dense).Solve;}
        var blocks=reuseSymbolic?SymbolicBlocks(interior,cancellationToken,phaseScope):ConnectedBlocks();
        LargestFactoredBlockNodes=blocks.Max(b=>b.Length);
        if(blocks.Length==1&&interior is null)return new SparseFactors(rows!,cancellationToken,EntryLimit).Solve;
        var factors=new SparseFactors[blocks.Length];int budget=EntryLimit;
        long worst=blocks.Sum(block=>(long)block.Length*block.Length);
        long work=blocks.Sum(block=>(long)block.Length*block.Length*block.Length);
        // Many tiny independent blocks are cheaper to factor sequentially.
        // The squared bound protects the inherited aggregate fill admission.
        int workers=E4D2CpuScheduler.ExperimentalBlockParallelism&&reuseSymbolic&&worst<=EntryLimit&&interior is null&&blocks.Count(block=>block.Length>=64)>=2
            ?E4D2CpuScheduler.Recommend(blocks.Length,work,1_000_000,operatorPhase:"matrix_block_parallel_batch"):1;
        var localIndex=new int[n];
        SparseFactors Build(int b,int limit,bool preparedIndex)
        {
            cancellationToken.ThrowIfCancellationRequested();var block=blocks[b];int prefix=0;
            if(interior is not null){if(!reuseSymbolic)block=blocks[b]=OrderBlock(block,interior,cancellationToken);prefix=block.Count(i=>interior[i]);}
            if(!preparedIndex)for(int i=0;i<block.Length;i++)localIndex[block[i]]=i;
            var local=block.Select(i=>rows![i].ToDictionary(kv=>localIndex[kv.Key],kv=>kv.Value)).ToArray();
            return new SparseFactors(local,cancellationToken,limit,prefix);
        }
        bool parallel=false;
        if(workers>1)
        {
            // Disjoint block indices are prepared before any worker starts.
            foreach(var block in blocks)for(int i=0;i<block.Length;i++)localIndex[block[i]]=i;
            parallel=E4D2CpuScheduler.TryFor(blocks.Length,workers,cancellationToken,
                b=>factors[b]=Build(b,checked(blocks[b].Length*blocks[b].Length),true),phaseScope,"matrix_block_parallel_batch");
        }
        if(!parallel)for(int b=0;b<blocks.Length;b++){factors[b]=Build(b,budget,false);budget-=factors[b].FactorEntries;}
        return rhs=>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(rhs.Length!=n)throw new ArgumentException("RHS length does not match the factorization.",nameof(rhs));
            var x=new double[n];
            for(int b=0;b<blocks.Length;b++)
            {
                var block=blocks[b];bool active=false;
                foreach(int i in block)if(rhs[i]!=0){active=true;break;}
                // An exactly zero RHS in a nonsingular independent block has
                // exactly zero solution. This saves unrelated sensitivity solves.
                if(!active)continue;
                var local=new double[block.Length];for(int i=0;i<block.Length;i++)local[i]=rhs[block[i]];
                var solution=factors[b].Solve(local);for(int i=0;i<block.Length;i++)x[block[i]]=solution[i];
            }
            return x;
        };
    }

    // Constrained minimum degree: eliminate construction interiors first,
    // forming the Schur complement on room-facing surfaces and zone air.
    // Every elimination factor is retained for full-state reconstruction.
    private int[] OrderBlock(int[] block,bool[] interior,CancellationToken token)
    {
        var graph=block.ToDictionary(i=>i,_=>new HashSet<int>());long entries=0;
        foreach(int i in block)foreach(int j in rows![i].Keys)if(i!=j&&graph[i].Add(j)){entries++;if(graph[j].Add(i))entries++;}
        var q=new PriorityQueue<int,(int phase,int degree,int id)>();
        void Enqueue(int i)=>q.Enqueue(i,(interior[i]?0:1,graph[i].Count,i));
        foreach(int i in block)Enqueue(i);
        var order=new int[block.Length];
        for(int k=0;k<order.Length;k++)
        {
            token.ThrowIfCancellationRequested();int i; (int phase,int degree,int id) priority;
            do {if(!q.TryDequeue(out i,out priority))throw new InvalidOperationException("E4C2 ordering queue exhausted");}
            while(!graph.ContainsKey(i)||graph[i].Count!=priority.degree);
            order[k]=i;var neighbors=graph[i].Order().ToArray();
            foreach(int j in neighbors)graph[j].Remove(i);
            entries-=2L*neighbors.Length;graph.Remove(i);
            for(int a=0;a<neighbors.Length;a++)for(int b=a+1;b<neighbors.Length;b++)
                if(graph[neighbors[a]].Add(neighbors[b]))
                {graph[neighbors[b]].Add(neighbors[a]);entries+=2;if(entries>EntryLimit)throw new NotSupportedException("E4C2-HOLD: symbolic fill limit");}
            foreach(int j in neighbors)Enqueue(j);
        }
        return order;
    }

    /// <summary>Direct sparse LU, natural node order, same maximum absolute pivot and
    /// first-index tie break as dense reference. Column adjacency identifies only
    /// structurally coupled rows; independent components cannot create cross-block fill.
    /// All nonzero fill is retained. A resource guard fails closed before excessive fill.</summary>
    private sealed class SparseFactors
    {
        internal int FactorEntries {get;}
        private readonly int n;
        private readonly int[] pivot;
        private readonly KeyValuePair<int,double>[][] upper,lower,original;
        private readonly double[] diag;
        private readonly CancellationToken token;
        internal SparseFactors(Dictionary<int,double>[] matrix,CancellationToken cancellationToken,int entryLimit,int condensationPrefix=0)
        {
            token=cancellationToken;n=matrix.Length;pivot=new int[n];diag=new double[n];
            upper=new KeyValuePair<int,double>[n][];lower=new KeyValuePair<int,double>[n][];
            original=matrix.Select(row=>row.OrderBy(kv=>kv.Key).ToArray()).ToArray();
            if(original.Sum(row=>(long)row.Length)>entryLimit)throw new NotSupportedException("E4C-HOLD: sparse assembly entry limit");
            var rows=matrix.Select(row=>new Dictionary<int,double>(row)).ToArray();
            var columns=Enumerable.Range(0,n).Select(_=>new SortedSet<int>()).ToArray();
            int entries=0,stored=0;
            for(int i=0;i<n;i++)foreach(var (j,v) in rows[i])
            {
                if(!double.IsFinite(v))throw new InvalidOperationException("E4C-HOLD: nonfinite coefficient");
                columns[j].Add(i);entries++;
            }
            void Put(int i,int j,double v)
            {
                if(!double.IsFinite(v))throw new InvalidOperationException("E4C-HOLD: nonfinite factor");
                if(v==0){if(rows[i].Remove(j)){columns[j].Remove(i);entries--;}return;}
                if(rows[i].TryAdd(j,v)){columns[j].Add(i);entries++;if(entries+stored>entryLimit)throw new NotSupportedException("E4C-HOLD: sparse LU fill limit");}
                else rows[i][j]=v;
            }
            for(int k=0;k<n;k++)
            {
                token.ThrowIfCancellationRequested();
                int p=k;double max=Math.Abs(rows[k].GetValueOrDefault(k));
                foreach(int i in columns[k].GetViewBetween(k,n-1))
                {double q=Math.Abs(rows[i][k]);if(q>max){max=q;p=i;}}
                if(max<1e-14||!double.IsFinite(max))throw new InvalidOperationException("ISO 52016 hourly matrix is singular or ill-conditioned at pivot "+k+".");
                if(k<condensationPrefix)
                {
                    double d=rows[k].GetValueOrDefault(k);
                    if(!(d>0)||Math.Abs(d)<max)throw new NotSupportedException("E4C2-HOLD: unsafe construction pivot");
                    p=k;
                }
                pivot[k]=p;
                if(p!=k)
                {
                    foreach(int j in rows[k].Keys)columns[j].Remove(k);
                    foreach(int j in rows[p].Keys)columns[j].Remove(p);
                    (rows[k],rows[p])=(rows[p],rows[k]);
                    foreach(int j in rows[k].Keys)columns[j].Add(k);
                    foreach(int j in rows[p].Keys)columns[j].Add(p);
                }
                double akk=diag[k]=rows[k][k];
                var u=upper[k]=rows[k].Where(kv=>kv.Key>k).OrderBy(kv=>kv.Key).ToArray();
                var factors=new List<KeyValuePair<int,double>>();
                var targets=k+1<n?columns[k].GetViewBetween(k+1,n-1).ToArray():Array.Empty<int>();
                foreach(int i in targets)
                {
                    double f=rows[i][k]/akk;
                    // Same underflow behavior as reference: zero factor has no effect.
                    Put(i,k,0);
                    if(f==0)continue;
                    if(!double.IsFinite(f))throw new InvalidOperationException("E4C-HOLD: nonfinite multiplier");
                    factors.Add(new(i,f));stored++;
                    if(entries+stored>entryLimit)throw new NotSupportedException("E4C-HOLD: sparse LU fill limit");
                    foreach(var (j,v) in u)Put(i,j,rows[i].GetValueOrDefault(j)-f*v);
                }
                lower[k]=factors.ToArray();
                // The pivot row has moved into immutable upper storage; only
                // active suffix rows remain in the column adjacency index.
                foreach(int j in rows[k].Keys)columns[j].Remove(k);
                entries-=rows[k].Count;stored+=rows[k].Count;rows[k].Clear();
            }
            FactorEntries=stored;
        }
        internal double[] Solve(double[] rhs)
        {
            token.ThrowIfCancellationRequested();
            if(rhs.Length!=n)throw new ArgumentException("RHS length does not match the factorization.",nameof(rhs));
            var b=(double[])rhs.Clone();
            for(int k=0;k<n;k++)
            {
                if(pivot[k]!=k)(b[k],b[pivot[k]])=(b[pivot[k]],b[k]);
                foreach(var (i,f) in lower[k])b[i]-=f*b[k];
            }
            var x=new double[n];
            for(int i=n-1;i>=0;i--)
            {
                double sum=b[i];foreach(var (j,v) in upper[i])sum-=v*x[j];x[i]=sum/diag[i];
                if(!double.IsFinite(x[i]))throw new InvalidOperationException("E4C-HOLD: nonfinite sparse solution");
            }
            // Independent rowwise scaled backward-error guard for EVERY RHS,
            // including thermostat sensitivities; existing first-law gate unchanged.
            for(int i=0;i<n;i++)
            {
                double sum=0,scale=Math.Abs(rhs[i]);
                foreach(var (j,v) in original[i]){double term=v*x[j];sum+=term;scale+=Math.Abs(term);}
                if(!double.IsFinite(sum)||!double.IsFinite(scale)||Math.Abs(sum-rhs[i])>1e-11*Math.Max(1,scale))
                    throw new InvalidOperationException("E4C-HOLD: sparse RHS backward error at row "+i);
            }
            return x;
        }
    }
}
