using System.Reflection;
using IVANCALC.Epb.Iso52016;
using System.Text.Json;

// Targeted direct kernel probes: exercise row pivoting, independent components,
// exact zero RHS, singularity, nonfinite inputs, and cancellation without inventing
// nonphysical material inputs in the production thermal network.
internal static class FactorProbe
{
    internal static void Run()
    {
        var type=typeof(Iso52016UnifiedMultizoneMatrix).Assembly.GetType("IVANCALC.Epb.Iso52016.E4CThermalMatrix",true)!;
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        Func<double[],double[]> Factor(double[,] a,bool sparse,CancellationToken token=default,bool[]? interior=null)
        {
            var m=Activator.CreateInstance(type,flags,null,new object[]{a.GetLength(0),sparse},null)!;
            var item=type.GetProperty("Item",flags)!;
            for(int i=0;i<a.GetLength(0);i++)for(int j=0;j<a.GetLength(1);j++)item.SetValue(m,a[i,j],new object[]{i,j});
            if(interior is not null)return (Func<double[],double[]>)type.GetMethod("Factor",flags,null,new[]{typeof(CancellationToken),typeof(bool[])},null)!.Invoke(m,new object[]{token,interior})!;
            return (Func<double[],double[]>)type.GetMethod("Factor",flags,null,new[]{typeof(CancellationToken)},null)!.Invoke(m,new object[]{token})!;
        }
        int compared=0;var cases=new List<string>();
        void Parity(string name,double[,] a,double[][] rhs)
        {
            var dense=Factor(a,false);var sparse=Factor(a,true);
            foreach(var b in rhs){var x=dense(b);var y=sparse(b);for(int i=0;i<x.Length;i++)if(BitConverter.DoubleToInt64Bits(x[i])!=BitConverter.DoubleToInt64Bits(y[i])&&!(x[i]==0&&y[i]==0))throw new Exception(name+" mismatch at "+i);compared++;}
            cases.Add(name);
        }
        void Fails<T>(string name,Action call) where T:Exception
        {
            try{call();}catch(TargetInvocationException ex) when(ex.InnerException is T){cases.Add(name);return;}catch(T){cases.Add(name);return;}throw new Exception(name+" did not reject");
        }
        Parity("pivot swap and fill",new double[,]{{1,4,0},{4,2,1},{0,1,3}},[[1,2,3],[0,0,0],[2,-3,4]]);
        Parity("interleaved independent blocks",new double[,]{{4,0,-1,0},{0,3,0,-1},{-1,0,3,0},{0,-1,0,2}},[[1,0,3,0],[0,2,0,-4],[2,3,4,5],[0,0,0,0]]);
        Parity("pivot tie",new double[,]{{2,1,0},{-2,4,2},{2,0,4}},[[1,2,3],[3,-2,1]]);
        Fails<InvalidOperationException>("singular",()=>Factor(new double[,]{{1,1},{1,1}},true));
        Fails<InvalidOperationException>("nonfinite coefficient",()=>Factor(new double[,]{{double.NaN,0},{0,1}},true));
        Fails<InvalidOperationException>("nonfinite RHS",()=>Factor(new double[,]{{2,1},{1,2}},true)([double.NaN,1]));
        using var cts=new CancellationTokenSource();cts.Cancel();
        Fails<OperationCanceledException>("cancelled factor",()=>Factor(new double[,]{{2,1},{1,2}},true,cts.Token));
        var a=new double[,]{{4,-1,0,0},{-1,3,-1,0},{0,-1,3,-1},{0,0,-1,2}};
        var x0=new double[]{1,-2,3,4};var rhs=new double[4];
        for(int i=0;i<4;i++)for(int j=0;j<4;j++)rhs[i]+=a[i,j]*x0[j];
        var x=Factor(a,true,interior:new[]{false,true,true,false})(rhs);
        for(int i=0;i<4;i++)if(Math.Abs(x[i]-x0[i])>1e-12)throw new Exception("Schur reconstruction");
        cases.Add("condensed known full-state solution");
        Fails<NotSupportedException>("unsafe interior pivot",()=>Factor(new double[,]{{1,2},{2,5}},true,interior:new[]{true,false}));
        Fails<OperationCanceledException>("cancelled ordering",()=>Factor(a,true,cts.Token,new[]{false,true,true,false}));
        // Reuse exact structure, not numeric factors. A support deletion and addition
        // each invalidate the plan; changed mask must invalidate as well.
        var matrix=Activator.CreateInstance(type,flags,null,new object[]{4,true},null)!;
        var indexer=type.GetProperty("Item",flags)!;
        var fmethod=type.GetMethods(flags).Single(m=>m.Name=="Factor"&&m.GetParameters().Length==4);
        var mask=new[]{false,true,true,false};
        void Set(int i,int j,double v)=>indexer.SetValue(matrix,v,new object[]{i,j});
        for(int i=0;i<4;i++)for(int j=0;j<4;j++)Set(i,j,a[i,j]);
        void Check(){var ff=(Func<double[],double[]>)fmethod.Invoke(matrix,new object?[]{CancellationToken.None,mask,true,null})!;
          var b=new double[4];for(int i=0;i<4;i++)for(int j=0;j<4;j++)b[i]+=(double)indexer.GetValue(matrix,new object[]{i,j})!*x0[j];
          var xx=ff(b);for(int i=0;i<4;i++)if(Math.Abs(xx[i]-x0[i])>1e-12)throw new Exception("symbolic reuse solution");}
        Check();Set(0,0,5);Check();Set(1,2,0);Set(2,1,0);Check();Set(1,2,-1);Set(2,1,-1);Check();mask[1]=false;Check();
        int builds=(int)type.GetProperty("SymbolicBuilds",flags)!.GetValue(matrix)!;int reuses=(int)type.GetProperty("SymbolicReuses",flags)!.GetValue(matrix)!;
        if(builds!=4||reuses!=1)throw new Exception($"wrong symbolic counts {builds}/{reuses}");
        cases.Add("symbolic numeric change reuse, edge deletion/addition and mask invalidation");
        Console.WriteLine(JsonSerializer.Serialize(new{Status="PASS",ComparedRhs=compared,Cases=cases,SymbolicBuilds=builds,SymbolicReuses=reuses}));
    }
}
