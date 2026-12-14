using System.Reflection;
using System.Text.Json;
using Model=IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel;

// Candidate-specific proof-boundary probe. Invoke the unchanged complete inner
// solver and its new Boolean shortcut on the SAME binary64 operands. Targets at
// and immediately adjacent to the complete solver's rounded power exercise the
// strict comparison, including equality. The public API comparison is separate.
var original=typeof(Model).GetMethod("OnState",BindingFlags.Static|BindingFlags.NonPublic)!
    .CreateDelegate<Func<double,double,double,double,double,double,double,(double,double)>>();
var shortcut=typeof(Model).GetMethod("OnPowerBelow",BindingFlags.Static|BindingFlags.NonPublic)!
    .CreateDelegate<Func<double,double,double,double,double,double,double,double,bool>>();
var rng=new Random(231106);
var cases=new List<(double Flow,double Room,double Volume,double Capacity,double Rated,double Lmtd,double N)>();
for(int i=0;i<10000;i++)
{
    double room=-80+160*rng.NextDouble();
    double flow=room+Math.Pow(10,-11+13*rng.NextDouble());
    cases.Add((flow,room,Math.Pow(10,-6+8*rng.NextDouble()),Math.Pow(10,-2+4*rng.NextDouble()),
        Math.Pow(10,-5+8*rng.NextDouble()),Math.Pow(10,-3+5*rng.NextDouble()),.3+3*rng.NextDouble()));
}
foreach(var room in new[]{-2000d,2000d,-0d,0d,double.Epsilon,-double.Epsilon,1e-300,-1e-300,20d})
foreach(var delta in new[]{0d,double.Epsilon,1e-300,Math.BitIncrement(room)-room,1e-10,30d,100d})
foreach(var volume in new[]{0d,double.Epsilon,1e-200,.3d,1e200})
    cases.Add((room+delta,room,volume,1.163,1,20,1.3));
int comparisons=0,ties=0,exceptional=0;
foreach(var c in cases)
{
    double p;
    try{p=original(c.Flow,c.Room,c.Volume,c.Capacity,c.Rated,c.Lmtd,c.N).Item1;}
    catch(Exception e)
    {
        try{_=shortcut(c.Flow,c.Room,c.Volume,c.Capacity,c.Rated,c.Lmtd,c.N,1);}
        catch(Exception f){if(e.GetType()!=f.GetType()||e.Message!=f.Message)throw;exceptional++;continue;}
        throw new Exception("Original rejected but shortcut accepted");
    }
    foreach(var target in new[]{p,Math.BitDecrement(p),Math.BitIncrement(p),p*.5,p*2,0d,double.Epsilon,double.PositiveInfinity,double.NaN})
    {
        bool expected=p<target;
        bool actual=shortcut(c.Flow,c.Room,c.Volume,c.Capacity,c.Rated,c.Lmtd,c.N,target);
        if(actual!=expected)throw new InvalidOperationException($"Predicate differs for {c}; power={p:R}; target={target:R}");
        comparisons++;if(target==p)ties++;
    }
}
Console.WriteLine(JsonSerializer.Serialize(new{Status="PASS",Cases=cases.Count,Comparisons=comparisons,EqualityTargets=ties,MatchingExceptionalCases=exceptional}));
