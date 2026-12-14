using IVANCALC.Epb.Iso52016;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
// Compile the SAME fixture against the explicitly selected baseline or candidate DLL directory.
// No plant, AHU, or exporter; isolated dense thermal matrix, repeated physically coupled pairs.
int zones=int.Parse(args[0]);int hours=int.Parse(args[1]);int repetitions=int.Parse(args[2]);
bool changing=args.Length>3&&args[3]=="changing";
if(zones<2||zones%2!=0||hours<1||repetitions<1)throw new ArgumentException("Even zone count, positive hours/repetitions required");
(Iso52016HourlySolverInput[],Iso52016SharedInterzoneNetwork.Wall[]) Fixture(int count){
    double[] S(double x)=>Enumerable.Repeat(x,count).ToArray();
    var zz=Enumerable.Range(1,zones).Select(i=>{
        string id="S"+i;
        var iz=new Iso52016ElementInput("IZ-"+id,Iso52016ElementKind.OpaqueInterzone,15,1,null,300000,Iso52016MassDistributionClass.D,0,0,4,4,16,4,.5,"IZ");
        var ext=iz with {ElementId="EXT-"+id,Kind=Iso52016ElementKind.OpaqueExterior,AreaSquareMetres=20,SolarOrientationId="S"};
        var b=new Iso52016HourlyBoundaryInput(S(3600),S(5),S(5),changing?Enumerable.Range(0,count).Select(h=>20d+((h/3)%3)*7).ToArray():S(20),S(0),S(20),S(26),new Dictionary<string,IReadOnlyList<double>>{{"S",S(0)}},Enumerable.Repeat(1,count).ToArray(),new Dictionary<string,IReadOnlyList<double>>{{iz.ElementId,S(20)}});
        return new Iso52016HourlySolverInput(new Iso52016ZoneInput(id,100,100000,6,.4,.1,.7,.5,2000,0,0),[ext,iz],b,0,count,20,Iso52016Standard.Source("6.5/Annex D"));
    }).ToArray();
    var ww=Enumerable.Range(0,zones/2).Select(i=>new Iso52016SharedInterzoneNetwork.Wall("W"+i,zz[2*i].Zone.ZoneId,zz[2*i+1].Zone.ZoneId,15,1,300000)).ToArray();return(zz,ww);
}
try{
    var warm=Fixture(2);var wt=Stopwatch.StartNew();_=Iso52016UnifiedMultizoneMatrix.Calculate(warm.Item1,warm.Item2);wt.Stop();
    var inputs=Fixture(hours);var timings=new List<double>();var bytes=new List<long>();var hashes=new List<string>();double residual=0;
    for(int i=0;i<repetitions;i++){
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        long start=GC.GetAllocatedBytesForCurrentThread();var sw=Stopwatch.StartNew();var result=Iso52016UnifiedMultizoneMatrix.Calculate(inputs.Item1,inputs.Item2);sw.Stop();bytes.Add(GC.GetAllocatedBytesForCurrentThread()-start);timings.Add(sw.Elapsed.TotalSeconds);
        if(result.Hours.Count!=hours||result.MaxAbsoluteHourlyResidualJoules>1e-3)throw new Exception("Matrix conservation/coverage failure");
        residual=Math.Max(residual,result.MaxAbsoluteHourlyResidualJoules);
        hashes.Add(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result))));
    }
    if(hashes.Distinct().Count()!=1)throw new Exception("Nondeterministic repeated matrix result");
    Console.WriteLine(JsonSerializer.Serialize(new{Zones=zones,Hours=hours,Status="PASS",WarmupSeconds=wt.Elapsed.TotalSeconds,Seconds=timings,MedianSeconds=timings.Order().ElementAt(repetitions/2),AllocatedBytes=bytes,MedianAllocatedBytes=bytes.Order().ElementAt(repetitions/2),PeakWorkingSetBytes=Process.GetCurrentProcess().PeakWorkingSet64,ResultSha256=hashes[0],Residual=residual}));
}catch(NotSupportedException ex){Console.WriteLine(JsonSerializer.Serialize(new{Zones=zones,Hours=hours,Status="HOLD",Reason=ex.Message}));}
