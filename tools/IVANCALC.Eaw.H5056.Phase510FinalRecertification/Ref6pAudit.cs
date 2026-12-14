using IVANCALC.Eaw.Normative.At2025.H5056_1;
internal static class Ref6pAudit
{
 public static void RunTests()
 {
  int count=0;
  void Check(bool b){if(!b)throw new Exception("REF6P contract");count++;}
  void Reject(Action a){try{a();}catch(ArgumentOutOfRangeException){count++;return;}throw new Exception("REF6P invalid input admitted");}
  foreach(var c in new[]{0d,2d,40d})foreach(var s in new[]{0d,3d,70d})foreach(var f in new[]{0d,.25,.5,1d}){
   Check(Math.Abs(H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(c,s,c*f,s*f)-.5*(c*f+s*f))<1e-10);
   foreach(var continuous in new[]{false,true}){
    var b=H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(c,s,30*f,30,continuous);
    Check(b.MinimumKilowattHours>=0&&b.MaximumKilowattHours>=b.MinimumKilowattHours&&b.MaximumKilowattHours<=.5*(c+s)+1e-10);
   }
  }
  Reject(()=>H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(1,2,2,0));
  Reject(()=>H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(1,2,0,3));
  Reject(()=>H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(1,2,double.NaN,0));
  Reject(()=>H5056HydronicOperatingTime.DhwRecoveryFromDeclaredOverlap(1,2,-1,0));
  foreach(var b in new[]{H5056HydronicRuntimeBasis.BuildingDesignEquivalentUnqualified,H5056HydronicRuntimeBasis.ExchangerEq80IndependentRatingConditional}){
   var r=H5056HydronicOperatingTime.RatedHeating(600,2,.1,744,b);Check(r.RuntimeHours==300&&r.ElectricityKilowattHours==30&&r.Basis==b);
   Reject(()=>H5056HydronicOperatingTime.RatedHeating(2000,2,.1,744,b));
   Reject(()=>H5056HydronicOperatingTime.RatedHeating(1,0,.1,744,b));
  }
  Console.WriteLine($"REF6P contracts {count}/{count}");
 }
}
