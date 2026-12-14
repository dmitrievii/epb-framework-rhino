using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

// A projection, not an energy ledger: quantities at different physical boundaries must never be added together.
internal static class ServiceTrace
{
 public const string Header="plan,case_id,edition,scenario,month,service,quantity,carrier,unit,value,source_field,source_sha256,owner,posting";
 private static readonly string[] MonthNames={"january","february","march","april","may","june","july","august","september","october","november","december"};
 private static double Value(JsonElement obj,string key,int index){var series=obj.GetProperty(key);if(series.ValueKind==JsonValueKind.Array){if(series.GetArrayLength()!=12)throw new InvalidOperationException("Expected 12 months: "+key);return series[index].GetDouble();}if(series.EnumerateObject().Count()!=12)throw new InvalidOperationException("Expected 12 named months: "+key);return series.GetProperty(MonthNames[index]).GetDouble();}
 private static void Near(double a,double b,string name){if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-7)throw new InvalidOperationException(name+": "+a+" != "+b);}
 public static IEnumerable<string> Project(ScenarioPlan plan,JsonElement record,string file){
  var id=record.GetProperty("id").GetString()!;var scenario=record.GetProperty("semanticCase").GetString()!;var d=record.GetProperty("data");var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
  for(int m=0;m<12;m++){
   string Row(string service,string quantity,string carrier,double value,string field,string unit="kWh"){
    if(!double.IsFinite(value))throw new InvalidOperationException("Nonfinite trace observation");
    return string.Join(",",plan.Id,id,"2025",scenario,(m+1).ToString(CultureInfo.InvariantCulture),service,quantity,carrier,unit,value.ToString("R",CultureInfo.InvariantCulture),field,hash,"aggregate_not_declared","false");
   }
   double h,w,ha,wa,heb; JsonElement b;
   if(plan.Family==Family.Groundwater){
    var x=d.GetProperty("months")[m];b=x.GetProperty("balance");h=x.GetProperty("heatingComponent").GetDouble();w=x.GetProperty("dhwComponent").GetDouble();ha=x.GetProperty("auxHeating").GetDouble();wa=x.GetProperty("auxDhw").GetDouble();heb=x.GetProperty("heb").GetDouble();
    yield return Row("RH","carrier_input","Electricity",h,"months.heatingComponent");yield return Row("DHW","carrier_input","Electricity",w,"months.dhwComponent");
    foreach(var item in new[]{("RH","emitter_loss","heatingEmission"),("RH","distribution_loss","heatingDistribution"),("RH","storage_loss","heatingStorage"),("RH","generation_loss","heatingGeneration"),("DHW","emitter_loss","dhwEmission"),("DHW","distribution_loss","dhwDistribution"),("DHW","storage_loss","dhwStorage"),("DHW","generation_loss","dhwGeneration"),("RH","environmental_heat","environmentHeating"),("DHW","environmental_heat","environmentDhw")})yield return Row(item.Item1,item.Item2,"Thermal",x.GetProperty(item.Item3).GetDouble(),"months."+item.Item3);
    var a=x.GetProperty("auxiliary");yield return Row("RH","source_pump_electricity","Electricity",a.GetProperty("heatPumpAuxiliaryKilowattHours").GetDouble(),"months.auxiliary.heatPumpAuxiliaryKilowattHours");yield return Row("RH","hydronic_pump_electricity","Electricity",a.GetProperty("heatingHydronicDistributionAuxiliaryKilowattHours").GetDouble(),"months.auxiliary.heatingHydronicDistributionAuxiliaryKilowattHours");
    yield return Row("RH","compressor_runtime","None",a.GetProperty("heatPumpActualRuntimeHours").GetDouble(),"months.auxiliary.heatPumpActualRuntimeHours","h");yield return Row("RH","hydronic_equivalent_runtime","None",a.GetProperty("heatingRuntimeHours").GetDouble(),"months.auxiliary.heatingRuntimeHours","h");
   }else{
    var z=d.GetProperty("zone");var l=z.GetProperty("ledger");var f=z.GetProperty("finalBalance");b=f.GetProperty("serviceBalanceMonths")[m];ha=Value(l,"auxiliaryEnergyHeating",m);wa=Value(l,"auxiliaryEnergyDhw",m);heb=Value(z,"heatingEnergyDemandKilowattHours",m);h=0;w=0;double aux=0;var seen=new HashSet<string>();
    foreach(var flow in d.GetProperty("flows").EnumerateArray()){
     var use=flow.GetProperty("use").GetString()!;var carrier=flow.GetProperty("carrier").GetString()!;var value=Value(flow,"energy",m);if(!seen.Add(use+":"+carrier))throw new InvalidOperationException("Duplicate service carrier");
     if(use=="HeatingAuxiliary"){if(carrier!="Electricity")throw new InvalidOperationException("Aux carrier");aux+=value;continue;}
     if(use=="SpaceHeating")h+=value;else if(use=="DomesticHotWater")w+=value;else throw new InvalidOperationException("Unexpected flow "+use);
     yield return Row(use=="SpaceHeating"?"RH":"DHW","carrier_input",carrier,value,"flows."+use+"."+carrier);
    }
    Near(aux,ha+wa,"Native auxiliary service reconciliation");Near(h,Value(f,"heatingComponentKilowattHours",m),"Native RH reconciliation");Near(w,Value(f,"dhwComponentKilowattHours",m),"Native DHW reconciliation");
    foreach(var item in new[]{("RH","emitter_loss","heatingEmissionLosses"),("RH","distribution_loss","heatingDistributionLosses"),("RH","storage_loss","heatingStorageLosses"),("RH","generation_loss","heatingGenerationLosses"),("DHW","emitter_loss","dhwEmissionLosses"),("DHW","distribution_loss","dhwDistributionLosses"),("DHW","storage_loss","dhwStorageLosses"),("DHW","generation_loss","dhwGenerationLosses"),("RH","environmental_heat","heatPumpEnvironmentalYieldHeating"),("DHW","environmental_heat","heatPumpEnvironmentalYieldDhw"),("RH","solar_heat","solarThermalYieldHeating"),("DHW","solar_heat","solarThermalYieldDhw")})yield return Row(item.Item1,item.Item2,"Thermal",Value(l,item.Item3,m),"zone.ledger."+item.Item3);
   }
   Near(h+w+ha+wa,heb,"Final energy conservation");
   yield return Row("RH","auxiliary_electricity","Electricity",ha,"service_aux.RH");yield return Row("DHW","auxiliary_electricity","Electricity",wa,"service_aux.DHW");yield return Row("Combined","final_energy","Aggregate",heb,"HEB");
   yield return Row("RH","required_heat","Thermal",b.GetProperty("requiredHeating").GetDouble(),"balance.requiredHeating");yield return Row("DHW","required_heat","Thermal",b.GetProperty("requiredDhw").GetDouble(),"balance.requiredDhw");yield return Row("DHW","recoverable_heat","Thermal",b.GetProperty("finalDhwRecovery").GetDouble(),"balance.finalDhwRecovery");yield return Row("RH","calendar_heating_days","None",b.GetProperty("heatingDays").GetDouble(),"balance.heatingDays","d");yield return Row("RH","heating_fraction","None",b.GetProperty("heatingFraction").GetDouble(),"balance.heatingFraction","1");
  }
 }
}
