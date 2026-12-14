using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
internal static class ProjectionProbe
{
    public static void Run()
    {
        var frames=Enumerable.Range(0,120).Select(i=>{
            double outdoor=-15+i%48, room=15+i%12, cp=980+i%40;
            var input=new V.Input("Z", "SITE",i,1.2,293.15,outdoor+273.15,room+273.15,1.2,1.2,i%10*.6,
                [new("L1",V.PathCategory.Leakage,.5,.6,60+i%7,.65,"TEST"),new("L2",V.PathCategory.Leakage,2.5,-.4,85,.65,"TEST")],
                i%3==0?[new("W",1.5,1,3,.3,90,.5,"TEST")]:[],
                [new("S",V.PathCategory.MechanicalSupply,80+i%31,"TEST"),new("E",V.PathCategory.MechanicalExtract,-(70+i%37),"TEST")],-2000,2000,1e-5,1e-12,120);
            return (input,outdoor,room,cp);
        }).ToArray();
        double[] temperatures=[-18,-5,0,12,17,20,22,25,33,45,55];
        var bases=frames.Select(f=>C.SolveHour(f.input,f.room,f.outdoor,20,f.cp)).ToArray();
        int checkedCount=0;
        for(int i=0;i<frames.Length;i++)foreach(double t in temperatures)
        {
            var f=frames[i];var expected=C.SolveHour(f.input,f.room,f.outdoor,t,f.cp);var actual=C.ReprojectFixedAirflow(bases[i],f.room,t);
            if(!JsonSerializer.SerializeToUtf8Bytes(expected).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(actual)))throw new Exception("projection result differs");
            checkedCount++;
        }
        try{C.ReprojectFixedAirflow(bases[0],frames[0].room,double.NaN);throw new Exception("invalid temperature admitted");}catch(ArgumentOutOfRangeException){}
        // Include the one necessary pressure solve per frame in the optimized timing.
        (double seconds,long allocation,long bits) Bench(bool reuse)
        {
            long before=GC.GetTotalAllocatedBytes(true);var sw=Stopwatch.StartNew();double sum=0;
            foreach(var f in frames)
            {
                var b=reuse?C.SolveHour(f.input,f.room,f.outdoor,20,f.cp):null;
                foreach(double t in temperatures){var result=reuse?C.ReprojectFixedAirflow(b!,f.room,t):C.SolveHour(f.input,f.room,f.outdoor,t,f.cp);sum+=result.EquivalentSupplyTemperatureC;}
            }
            sw.Stop();return(sw.Elapsed.TotalSeconds,GC.GetTotalAllocatedBytes(true)-before,BitConverter.DoubleToInt64Bits(sum));
        }
        Bench(false);Bench(true);var legacy=new List<double>();var optimized=new List<double>();var la=new List<long>();var oa=new List<long>();
        for(int k=0;k<5;k++){var a=Bench(false);var b=Bench(true);if(a.bits!=b.bits)throw new Exception("benchmark parity");legacy.Add(a.seconds);optimized.Add(b.seconds);la.Add(a.allocation);oa.Add(b.allocation);}
        Console.WriteLine(JsonSerializer.Serialize(new{Status="PASS",Frames=frames.Length,Outcomes=checkedCount,InvalidTemperatureRejected=true,LegacySeconds=legacy,OptimizedSeconds=optimized,LegacyMedian=legacy.Order().ElementAt(2),OptimizedMedian=optimized.Order().ElementAt(2),LegacyAllocated=la.Order().ElementAt(2),OptimizedAllocated=oa.Order().ElementAt(2)}));
    }
}
