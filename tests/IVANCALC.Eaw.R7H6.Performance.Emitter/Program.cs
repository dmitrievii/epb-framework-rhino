using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Emitter=IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime;

// Same deterministic physical boundaries in each independently built assembly.
// Hash every result property with raw IEEE-754 bits; also compare exception type/message.
var cases=new List<Emitter.Inputs>();
var rooms=new[]{-25d,-0d,0d,1e-12,19d,24d,32d};
foreach(var room in rooms)
foreach(var nominal in new[]{(1d,30d,10d,1.3d),(4d,12d,5d,1d),(0.5d,5d,2d,1.1d)})
foreach(var demand in new[]{0d,1e-14,.01,.1,.6,2d,15d})
foreach(var mixing in new[]{false,true})
foreach(var available in new[]{0d,.35d,1d})
{
    var (power,mean,delta,n)=nominal;
    double upper=room+mean+20;
    cases.Add(new(demand,1,available,room,room+mean,power,mean,delta,n,1.163,upper,.8,mixing));
}
// Source cold, source above maximum, subnormal room/demand, and very narrow brackets.
foreach(var room in new[]{-20d,0d,20d,double.Epsilon})
foreach(var supplyDelta in new[]{-1d,0d,Math.BitIncrement(room)-room,1e-10,10d,100d})
foreach(var mix in new[]{false,true})
    cases.Add(new(.1,1,1,room,room+supplyDelta,1,20,5,1.3,1.163,room+40,1,mix));
// E4B3: adversarial finite and fallback input ranges, with seeded independent
// variation of rating, duty, temperature, source limit and demand magnitude.
var rng=new Random(20261125);
for(int i=0;i<1200;i++)
{
    double room=-50+100*rng.NextDouble(), mean=2+60*rng.NextDouble();
    double delta=mean*(.01+1.95*rng.NextDouble()), nominal=Math.Pow(10,-3+5*rng.NextDouble());
    double upper=room+Math.Pow(10,-5+7*rng.NextDouble());
    double supply=room+(upper-room)*(.01+1.1*rng.NextDouble());
    double available=.01+.99*rng.NextDouble(), duty=.01+.99*rng.NextDouble();
    double demand=nominal*available*duty*Math.Pow(10,-8+10*rng.NextDouble());
    cases.Add(new(demand,1,available,room,supply,nominal,mean,delta,.5+2*rng.NextDouble(),1.163,upper,duty,i%2==0));
}
foreach(var room in new[]{-2000d,2000d,-1e-300,1e-300,0d})
foreach(var demand in new[]{double.Epsilon,1e-300,1e-10,.2,1d})
    cases.Add(new(demand,1,1,room,room+30,1,20,5,1.3,1.163,room+40,1,true));
var resultProperties=typeof(Emitter.Result).GetProperties().OrderBy(x=>x.Name,StringComparer.Ordinal).ToArray();
var capacityProperties=typeof(Emitter.OnStateCapacity).GetProperties().OrderBy(x=>x.Name,StringComparer.Ordinal).ToArray();
string Bits(object? x)=>x is double d?BitConverter.DoubleToInt64Bits(d).ToString("X16"):x?.ToString()??"null";
string Row(object value,PropertyInfo[] props)=>string.Join("|",props.Select(p=>Bits(p.GetValue(value))));
int successes=0, failures=0;
string Run(bool hash)
{
    using var dig=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach(var c in cases)
    {
        try{var result=Emitter.Execute(c);if(hash){successes++;dig.AppendData(Encoding.UTF8.GetBytes(Row(result,resultProperties)+"\n"));}}
        catch(Exception e){if(hash){failures++;dig.AppendData(Encoding.UTF8.GetBytes(e.GetType().FullName+"|"+e.Message+"\n"));}}
        try{var cap=Emitter.EvaluateOnCapacity(c.IndoorTemperatureC,c.SourceFlowTemperatureC,c.NominalEmitterPowerKw,c.NominalMeanWaterToAirDeltaK,c.NominalWaterDeltaK,c.EmitterExponent,c.WaterVolumetricHeatCapacityKwhPerM3K,c.MaximumEmitterFlowTemperatureC,c.MixingValvePresent,c.AvailableOnHours);if(hash){successes++;dig.AppendData(Encoding.UTF8.GetBytes(Row(cap,capacityProperties)+"\n"));}}
        catch(Exception e){if(hash){failures++;dig.AppendData(Encoding.UTF8.GetBytes(e.GetType().FullName+"|"+e.Message+"\n"));}}
    }
    return Convert.ToHexString(dig.GetHashAndReset());
}
var digest=Run(true);if(successes<cases.Count||successes+failures!=2*cases.Count)throw new InvalidOperationException("Emitter test not exercised");Run(false);var times=new List<double>();
for(int i=0;i<5;i++){var sw=Stopwatch.StartNew();for(int j=0;j<5;j++)Run(false);sw.Stop();times.Add(sw.Elapsed.TotalSeconds);}
Console.WriteLine(JsonSerializer.Serialize(new{Cases=cases.Count,SuccessfulCalls=successes,ExceptionalCalls=failures,CallsPerRepetition=cases.Count*2*5,ResultSha256=digest,Seconds=times,MedianSeconds=times.OrderBy(x=>x).ElementAt(2)}));
