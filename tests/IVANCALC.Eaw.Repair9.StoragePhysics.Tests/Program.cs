using IVANCALC.Eaw.Grasshopper.Runtime;
using static IVANCALC.Eaw.Grasshopper.Runtime.PhysicalStorageRuntime;
int tests=0;
void Check(bool okay,string caseName){tests++;if(!okay)throw new Exception($"FAIL [{tests}]: {caseName}");}
void Near(double actual,double expected,double atol,string caseName) => Check(Math.Abs(actual-expected)<=atol,caseName+": "+actual+" != "+expected);
var d=new Definition(100,0.997,0.001163,20,20,10,80,10,10,"EN15316-5 physical closure parameters explicitly supplied by test");
var c=d.CapacityKwhPerKelvin;
var expected=20+(60-20)*Math.Exp(-.020*24/c);
Near(PassiveTemperatureCelsius(d,60,24),expected,1e-12,"exact ODE");
var passive=Step(d,new State(60),new Request(24,0,0,85,40));
Near(passive.EndState.MeanWaterTemperatureCelsius,expected,1e-10,"two passive half steps");
Near(passive.EnergyResidualKilowattHours,0,1e-12,"passive first law");
Check(passive.EndState.MeanWaterTemperatureCelsius>=20,"cannot cool past ambient");
var hot=Step(d,new State(25),new Request(1,1,0,90,40));
Near(hot.AcceptedChargeKilowattHours,1,1e-9,"charge used");
Near(hot.EnergyResidualKilowattHours,0,1e-12,"charged first law");
var cold=Step(d,new State(60),new Request(1,0,9,90,45));
Check(cold.DeliveredUsefulKilowattHours <= c*15+1e-6,"discharge respects service threshold plus passive drift");
Near(cold.DeliveredUsefulKilowattHours+cold.UnmetUsefulKilowattHours,9,1e-10,"useful demand ledger");
var noSource=Step(d,new State(40),new Request(1,20,0,20,35));
Near(noSource.AcceptedChargeKilowattHours,0,1e-12,"cannot charge from colder source");
var lowSource=Step(d,new State(40),new Request(1,20,0,45,35));
Check(lowSource.AcceptedChargeKilowattHours>0,"partial charging below tank maximum permitted");
Check(lowSource.EndState.MeanWaterTemperatureCelsius<=45+1e-9,"cannot charge above source temperature");
var rng=new Random(90210);
for(int i=0;i<1000;i++)
{
    var a=rng.NextDouble()*100-10;
    var ambient=rng.NextDouble()*80-10;
    var config=d with {AmbientTemperatureCelsius=ambient,StandbyUaWattsPerKelvin=rng.NextDouble()*50};
    var h=0.01+rng.NextDouble()*40;
    var q1=rng.NextDouble()*10;
    var q2=rng.NextDouble()*10;
    var x=Step(config,new State(a),new Request(h,q1,q2,100,30));
    Near(x.EnergyResidualKilowattHours,0,1e-9,"random energy residual");
    Check(x.DeliveredUsefulKilowattHours<=q2+1e-9 && x.AcceptedChargeKilowattHours<=q1+1e-9,"no creation of transfer");
    var p=PassiveTemperatureCelsius(config,a,h);
    Check(p>=Math.Min(a,ambient)-1e-9 && p<=Math.Max(a,ambient)+1e-9,"passive no temperature overshoot");
}
Console.WriteLine($"REPAIR9_STORAGE_PHYSICS_PASS {tests} checks");
