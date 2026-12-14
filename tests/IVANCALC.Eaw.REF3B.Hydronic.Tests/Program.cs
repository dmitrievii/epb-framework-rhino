using System.Globalization;
using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

// This runner never changes the reference solver or posts candidate energy to its ledger.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks=0;
void Check(bool ok,string name) { checks++; if (!ok) throw new InvalidOperationException(name); }
void Near(double x,double y,string name) => Check(double.IsFinite(x)&&double.IsFinite(y)&&Math.Abs(x-y)<1e-8,name);
void Reject(Action f) { try { f(); } catch(ArgumentOutOfRangeException) { checks++; return; } throw new Exception("invalid declaration accepted"); }
var declared=H5056HydronicOperatingTime.Declared(.1,120,744);
Near(declared.ElectricityKilowattHours,12,"declared electricity");
Check(declared.Basis==H5056HydronicRuntimeBasis.DeclaredDistributionOperation&&!declared.ExceedsCalendar,"declared basis");
Near(H5056HydronicOperatingTime.Declared(.1,0,744).ElectricityKilowattHours,0,"zero runtime");
Near(H5056HydronicOperatingTime.Declared(0,744,744).ElectricityKilowattHours,0,"zero power");
Reject(()=>H5056HydronicOperatingTime.Declared(.1,745,744));
Reject(()=>H5056HydronicOperatingTime.Declared(.1,-1,744));
Reject(()=>H5056HydronicOperatingTime.Declared(.1,double.NaN,744));
Reject(()=>H5056HydronicOperatingTime.Declared(.1,0,double.PositiveInfinity));
Reject(()=>H5056HydronicOperatingTime.Declared(-.1,120,744));
Reject(()=>H5056HydronicOperatingTime.Declared(double.NaN,120,744));
Near(H5056HydronicOperatingTime.LiquidPumpRecoveryKilowattHours(12,4),8,"Eq22 no duplicate owner");
foreach(var (days,continuous,lo,hi) in new (double,bool,double,double)[]{(0,true,0,0),(30,true,15,15),(15,true,5,10),(15,false,0,15),(30,false,15,15)}) {
 var b=H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(20,10,days,30,continuous);
 Near(b.MinimumKilowattHours,lo,"Eq23 lower");Near(b.MaximumKilowattHours,hi,"Eq23 upper");Check(b.Exact==(lo==hi),"Eq23 status");
}
Reject(()=>H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(20,10,31,30,true));
Reject(()=>H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(-1,10,15,30,true));
Reject(()=>H5056HydronicOperatingTime.DhwHeatingPeriodRecovery(20,10,15,0,true));
if(args.Length!=1)throw new ArgumentException("Supply fresh REF2 runs directory");
Console.WriteLine("plan,case_id,month,basis,runtime_h,calendar_h,heating_days,pump_kW,old_pump_kWh,storage_kWh,full_heating_period_pump_kWh,full_month_pump_kWh,old_eq22_kWh,full_heating_period_eq22_kWh,legacy_eq23_kWh,eq23_min_kWh,eq23_max_kWh,posting");
foreach(var file in Directory.GetFiles(args[0],"service-balance-trace.json",SearchOption.AllDirectories).Order()){
 var plan=Path.GetFileName(Path.GetDirectoryName(file))!;
 using var doc=JsonDocument.Parse(File.ReadAllText(file));
 foreach(var row in doc.RootElement.EnumerateArray()){
  var id=row.GetProperty("id").GetString()!;var d=row.GetProperty("data");bool gw=d.TryGetProperty("months",out var ms);
  var aux=gw? ms.EnumerateArray().Select(m=>m.GetProperty("auxiliary")).ToArray():d.GetProperty("zone").GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();
  var bal=gw? ms.EnumerateArray().Select(m=>m.GetProperty("balance")).ToArray():d.GetProperty("zone").GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();
  Check(aux.Length==12&&bal.Length==12,"calendar length");
  for(int m=0;m<12;m++){
   var a=aux[m];var b=bal[m];double N(string k)=>a.GetProperty(k).GetDouble();
   var basis=(H5056HydronicRuntimeBasis)a.GetProperty("hydronicDistributionRuntimeBasis").GetInt32();
   var h=N("hydronicDistributionRuntimeHours");var cal=N("hydronicDistributionCalendarHours");var p=N("heatingPumpPowerKilowatts");var old=N("heatingHydronicDistributionAuxiliaryKilowattHours");var store=N("heatingStorageAuxiliaryKilowattHours");var recovery=N("heatingPumpRecoveredHeatKilowattHours");var days=b.GetProperty("heatingDays").GetDouble();
   Near(cal,24*DateTime.DaysInMonth(2025,m+1),"calendar");Check(Enum.IsDefined(basis)&&basis!=H5056HydronicRuntimeBasis.DeclaredDistributionOperation&&basis!=H5056HydronicRuntimeBasis.NotInstalled,"inherited basis");
   Near(old,p*h,"actual circulation energy");Check(a.GetProperty("hydronicDistributionRuntimeExceedsCalendar").GetBoolean()==(h>cal+1e-8),"calendar exceedance identity");
   Near(recovery,.5*(old+store),"Eq22 receipt");
   var full=H5056HydronicOperatingTime.Declared(p,days*24,cal);var month=H5056HydronicOperatingTime.Declared(p,cal,cal);
   Near(full.ElectricityKilowattHours,p*days*24,"heating calendar candidate");Near(month.ElectricityKilowattHours,p*cal,"month calendar candidate");
   var fullRec=H5056HydronicOperatingTime.LiquidPumpRecoveryKilowattHours(full.ElectricityKilowattHours,store);
   Near(fullRec-recovery,.5*(full.ElectricityKilowattHours-old),"recovery delta no posting");
   var low=N("dhwHeatingPeriodPumpRecoveryMinimumKilowattHours");var high=N("dhwHeatingPeriodPumpRecoveryMaximumKilowattHours");
   var all=.5*(N("dhwDistributionAuxiliaryKilowattHours")+N("dhwStorageAuxiliaryKilowattHours"));var legacyEq23=N("dhwPumpRecoveredHeatKilowattHours");
   Check(low>=0&&high>=low&&high<=all+1e-8,"Eq23 bound");if(days==0)Near(high,0,"outside heating period");if(days*24==cal)Near(low,all,"full heating period");
   Console.WriteLine(FormattableString.Invariant($"{plan},{id},{m+1},{basis},{h:R},{cal:R},{days:R},{p:R},{old:R},{store:R},{full.ElectricityKilowattHours:R},{month.ElectricityKilowattHours:R},{recovery:R},{fullRec:R},{legacyEq23:R},{low:R},{high:R},false"));
  }
 }
}
Console.Error.WriteLine($"REF3B {checks} assertions PASS; declared schedules non-posting");
