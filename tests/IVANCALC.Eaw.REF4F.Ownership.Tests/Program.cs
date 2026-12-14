using System.Text.Json;
using System.Globalization;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
int checks=0;
void Near(double a,double b,string name){checks++;if(!double.IsFinite(a)||Math.Abs(a-b)>1e-7+1e-12*Math.Abs(b))throw new Exception($"{name}: {a:R} != {b:R}");}
void Reject(Action a){checks++;try{a();}catch(ArgumentException){return;}catch(InvalidOperationException){return;}throw new Exception("Invalid input accepted");}
var plans=new[]{"bi-hp-rk","bi-hp-site","bi-boiler-rk"};
Console.WriteLine("plan,case_id,month,required_H,required_DHW,HP_H,HP_DHW,boiler_H,boiler_DHW,legacy_runtime,mixed_runtime,post_dispatch_runtime,calendar_hours,legacy_temperature,owned_temperature,legacy_operating,legacy_cycling,legacy_standby,owned_temperature_standby,legacy_H_wood,legacy_DHW_wood,owned_H_fuel,owned_DHW_fuel,unresolved_fuel,total_fuel,HP_H_electric,HP_DHW_electric,aux_H,aux_DHW");
foreach(var plan in plans){
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"runs",plan,"service-balance-trace.json")));
 foreach(var x in doc.RootElement.EnumerateArray()){
  var id=x.GetProperty("id").GetString(); var d=x.GetProperty("data");var z=d.GetProperty("zone");var l=z.GetProperty("ledger");
  var b=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();
  var dist=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();
  var cells=z.GetProperty("bivalentJointCells").EnumerateArray().ToArray();
  double D(JsonElement e,string k)=>e.GetProperty(k).GetDouble();
  double L(string k,int i)=>D(l.GetProperty(k),CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(i).ToLowerInvariant());
  double[] residual=b.Select((m,i)=>Math.Max(0,D(m,"requiredHeating")-cells.Where(c=>D(c,"month")==i+1).Sum(c=>D(c,"heatingHeat")))).ToArray();
  double annualDays=b.Sum(m=>D(m,"heatingDays"));double annualHeat=residual.Sum();
  const double rating=8,indoor=20; double bf=.8*D(d,"area");
  // The archived reference route uses the resolved default DHW temperature (45 C).
  double dhwTemp=D(z.GetProperty("dhwLosses"),"storageMeanTemperatureCelsius");
  var eff=H5056NormativeEquationKernel.Eq325To327BoilerDefaults(rating,65.3,7.7,0,0,5,1);
  var hv=H5056NormativeDefaults.HigherToLowerHeatingValueFactor(H5056EnergyCarrier.LogWood);
  var cf=H5056NormativeEquationKernel.Table35HeatingCyclingFactor(bf,0);
  for(int j=0;j<12;j++){
   int i=j+1;var m=b[j];var cc=cells.Where(c=>D(c,"month")==i).ToArray();var h=D(m,"requiredHeating");var w=D(m,"requiredDhw");var hh=cc.Sum(c=>D(c,"heatingHeat"));var hw=cc.Sum(c=>D(c,"dhwHeat"));var bh=residual[j];var bw=Math.Max(0,w-hw);if(bw<1e-8)bw=0;
   Near(h,hh+bh,"heating delivery");Near(w,hw+bw,"DHW delivery");
   var cal=D(dist[j],"calendarDays")*24;var day=D(m,"heatingDays");var mean=D(dist[j],"meanHeatingCircuitTemperatureCelsius");
   var share=H5056NormativeEquationKernel.Eq9To12DemandShares(bh,w);
   var temp=H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(mean,dhwTemp,share.DhwShare);
   var r=H5056NormativeEquationKernel.Eq79Or107GeneratorRuntimeHours(bh,rating);var rtMixed=(bh+w)/rating;
   var standbyHours=H5056NormativeEquationKernel.Eq109CombinedStandbyHours(cal/24,day,r);
   var op=H5056NormativeEquationKernel.Eq105CombinedBoilerOperatingLoss(rating,hv,eff.Eta100,r);
   var standby=H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(rating,H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(eff.QbbPb,temp,indoor),standbyHours);
   var cyc=.6*H5056NormativeEquationKernel.Eq92HeatingCyclingLoss(.5,.7,cf,day,annualDays,annualHeat);
   var alloc=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(op+standby+cyc,bh,w);
   Near(bh+alloc.HeatingAllocatedLossKilowattHours,L("generationFinalEnergySolidBiogenicHeating",i),"legacy wood H");Near(alloc.DhwAllocatedLossKilowattHours,L("generationFinalEnergySolidBiogenicDhw",i),"legacy wood DHW");
   var ownedShares=H5056NormativeEquationKernel.Eq9To12DemandShares(bh,bw);var ownedTemp=H5056NormativeEquationKernel.Eq114CombinedBoilerMeanTemperature(mean,dhwTemp,ownedShares.DhwShare);
   var ownedStandby=H5056NormativeEquationKernel.Eq78HeatingBoilerStandbyLoss(rating,H5056NormativeEquationKernel.Eq82Or83StandbyLossFraction(eff.QbbPb,ownedTemp,indoor),standbyHours);
   var own=H5056GeneratorServiceOwnership.Reconcile(bh,bw,rating,cal,op+cyc,standby);
   Near(own.TotalFuelKwh,bh+bw+op+cyc+standby,"fuel identity");Near(own.EquivalentRuntimeHours,(bh+bw)/rating,"runtime");Near(own.HeatingOwnedFuelKwh+own.DhwOwnedFuelKwh+own.UnresolvedFuelKwh,own.TotalFuelKwh,"owned+unresolved");Near(own.DhwOwnedFuelKwh,0,"no useful boiler DHW or conversion");Near(own.UnresolvedReadinessLossKwh,standby,"standby retained");Near(own.UnresolvedConversionLossKwh,bh+bw==0?op+cyc:0,"unresolved cycling retained");Near(rtMixed-r,w/rating,"mixed timebase discrepancy");
   Console.WriteLine(string.Join(",",new object?[]{plan,id,i,h,w,hh,hw,bh,bw,r,rtMixed,own.EquivalentRuntimeHours,cal,temp,ownedTemp,op,cyc,standby,ownedStandby,bh+alloc.HeatingAllocatedLossKilowattHours,alloc.DhwAllocatedLossKilowattHours,own.HeatingOwnedFuelKwh,own.DhwOwnedFuelKwh,own.UnresolvedFuelKwh,own.TotalFuelKwh,L("generationFinalEnergyElectricityHeating",i),L("generationFinalEnergyElectricityDhw",i),L("auxiliaryEnergyHeating",i),L("auxiliaryEnergyDhw",i)}));
  }
 }
}
foreach(var h in new[]{0d,100d})foreach(var w in new[]{0d,50d})foreach(double? s in new double?[]{null,0,.4,1}){
 var x=H5056GeneratorServiceOwnership.Reconcile(h,w,10,744,20,30,s);Near(x.EquivalentRuntimeHours,(h+w)/10,"synthetic runtime");Near(x.TotalFuelKwh,h+w+50,"synthetic fuel");Near(x.HeatingOwnedFuelKwh+x.DhwOwnedFuelKwh+x.UnresolvedFuelKwh,x.TotalFuelKwh,"synthetic conservation");Near(x.UnresolvedReadinessLossKwh,s.HasValue?0:30,"synthetic readiness");Near(x.UnresolvedConversionLossKwh,h+w==0?20:0,"synthetic orphan");Near(x.StatutoryAdmission?1:0,0,"no admission");
}
Reject(()=>H5056GeneratorServiceOwnership.Reconcile(1,0,0,1,1,1));Reject(()=>H5056GeneratorServiceOwnership.Reconcile(11,0,1,10,1,1));Reject(()=>H5056GeneratorServiceOwnership.Reconcile(1,0,1,1,1,1,-.1));Reject(()=>H5056GeneratorServiceOwnership.Reconcile(1,0,1,1,double.NaN,1));Reject(()=>H5056GeneratorServiceOwnership.Reconcile(1,-1,1,1,1,1));Reject(()=>H5056GeneratorServiceOwnership.Reconcile(1,0,1,1,1,1,double.PositiveInfinity));
Console.Error.WriteLine($"{checks}/{checks} checks passed; archived compiled receipts, non-posting audit.");
