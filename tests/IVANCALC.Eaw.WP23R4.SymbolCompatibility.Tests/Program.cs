using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Runtime.Physics;
using System.Reflection;

int pass=0;
void Check(bool ok,string reason){if(!ok)throw new Exception("WP23-R4-HOLD:"+reason);pass++;Console.WriteLine("PASS "+reason);}
// Retain existing public callable legacy signatures without exposing stage names to canonical internal consumers.
var legacy=typeof(En15316Part2LargeRoomEquations);
var canonical=typeof(En15316LargeRoomTemperatureEquations);
Check(legacy.GetMethod("StratificationEq6",BindingFlags.Public|BindingFlags.Static,
    null,new[]{typeof(double),typeof(double)},null)?.ReturnType==typeof(double),"legacy-equation-6-public-ABI");
Check(legacy.GetMethod("RadiantEq7",BindingFlags.Public|BindingFlags.Static,
    null,new[]{typeof(double),typeof(double),typeof(double)},null)?.ReturnType==typeof(double),"legacy-equation-7-public-ABI");
Check(canonical.Namespace=="IVANCALC.Eaw.Grasshopper.Runtime.Physics", "canonical-physics-namespace");
foreach(double height in new[]{4,5,8,10,18,35,50})
 foreach(double gradient in new[]{0,.01,.2,.5,1.4})
 {
    var old=En15316Part2LargeRoomEquations.StratificationEq6(height,gradient);
    var now=En15316LargeRoomTemperatureEquations.StratificationEq6(height,gradient);
    Check(BitConverter.DoubleToInt64Bits(old)==BitConverter.DoubleToInt64Bits(now),$"equation6-bitwise-{height}-{gradient}");
 }
foreach(double height in new[]{4,8,16,30,50})
 foreach(double rf in new[]{0,.15,.5,.9,1})
  foreach(double watts in new[]{10,100,250})
  {
    var old=En15316Part2LargeRoomEquations.RadiantEq7(rf,height,watts);
    var now=En15316LargeRoomTemperatureEquations.RadiantEq7(rf,height,watts);
    Check(BitConverter.DoubleToInt64Bits(old)==BitConverter.DoubleToInt64Bits(now),$"equation7-bitwise-{height}-{rf}-{watts}");
  }
foreach(Action a in new Action[]{
 ()=>En15316Part2LargeRoomEquations.StratificationEq6(3,1),
 ()=>En15316LargeRoomTemperatureEquations.StratificationEq6(3,1),
 ()=>En15316Part2LargeRoomEquations.RadiantEq7(.8,30,-1),
 ()=>En15316LargeRoomTemperatureEquations.RadiantEq7(.8,30,-1)})
{
 var rejected=false; try {a();}catch(InvalidOperationException){rejected=true;}
 Check(rejected,"unchanged-fail-closed-domain");
}
Console.WriteLine($"WP23 R4 compatibility PASS {pass}/{pass}");
