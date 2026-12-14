using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
if(args.Length!=3)throw new ArgumentException("Usage: B11I <B11H evidence directory> <source root> <output dir>");
var prior=args[0];var root=args[1];var output=args[2];Directory.CreateDirectory(output);
var json=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
using var source=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/source-tables.json")));
var table=source.RootElement.GetProperty("tables").EnumerateArray().Single(t=>t.GetProperty("tableNumber").GetInt32()==47);
var text=System.Text.RegularExpressions.Regex.Replace(table.GetProperty("rawText").GetString()!,@"\s+"," ");
foreach(var marker in new[]{"Nennleistung des Heizkessels für – (WW) Warmwasser P TW,KN","kessels für Raumheizung und 8,00 kW Warmwasser PRH,KN,kom","Nennleistung WP 8,00 kW","RH/WW-Wärmepumpe, bivalent alternativ","Bivalenzpunkt –2 °C","Baujahr der Wärmepumpe ab 2005"})
    if(!text.Contains(marker))throw new InvalidOperationException("B11I missing registered source marker: "+marker);
// The two ratings have different equipment owners even though numerically equal.
var cases=0;var admitted=0;var checks=0;var rejected=0;var dispatchCount=0;var monthlyCount=0;
var syntheticChecks=0;
// Unequal generator ratings are intentional: the T48 equality of 8/8 must not hide an ownership defect.
var syntheticEq=new H5056BivalentDispatchEquipment(10,6,null,-2,250,384,153.6,20,45,2.326);
var syntheticCalendar=new Dictionary<(int Daily,int Hourly),int>{{(-2,-3),12},{(-2,-2),12},{(2,2),24}};
var sm=H5056BivalentServiceDispatchDiagnostic.Dispatch(1,syntheticCalendar,2,24,12,40,35,syntheticEq,.30,H5056DispatchTemperatureBasis.Daily,H5056DhwDispatchPolicy.AlternativeHourly,H5056BivalenceClassOwner.HeatPump);
foreach(var c in sm.Cells){if(c.HpHeating>0)Test(c.HpHeatingCapacity,H5056HeatPumpTable43.ThermalCapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,10,40,c.Daily));Test(c.BoilerRuntime,(c.BoilerHeating+c.BoilerDhw)/6);}
Test(sm.Cells.Sum(x=>x.BoilerDhw),3);Test(sm.Cells.Sum(x=>x.BoilerHeating),0);Test(sm.Cells.Sum(x=>x.HpDhw),9);Test(sm.Cells.Sum(x=>x.HpHeating),24);
var sm2=H5056BivalentServiceDispatchDiagnostic.Dispatch(1,syntheticCalendar,2,24,12,40,35,syntheticEq,.30,H5056DispatchTemperatureBasis.Daily,H5056DhwDispatchPolicy.AlternativeHourly,H5056BivalenceClassOwner.AdditionalGenerator);
Test(sm2.Cells.Sum(x=>x.BoilerDhw),6);Test(sm2.Cells.Sum(x=>x.BoilerHeating),24*(22d/(22+18)));Test(sm2.Cells.Sum(x=>x.HpDhw),6);
try {H5056BivalentServiceDispatchDiagnostic.Dispatch(1,syntheticCalendar,2,24,12,40,35,syntheticEq with {BoilerCombinedKilowatts=0},.30,H5056DispatchTemperatureBasis.Daily,H5056DhwDispatchPolicy.AlternativeHourly,H5056BivalenceClassOwner.HeatPump);throw new Exception("invalid rating accepted");}catch(ArgumentException){syntheticChecks++;}
try {H5056BivalentServiceDispatchDiagnostic.Dispatch(1,syntheticCalendar,2,1e9,12,40,35,syntheticEq,.30,H5056DispatchTemperatureBasis.Daily,H5056DhwDispatchPolicy.AlternativeHourly,H5056BivalenceClassOwner.HeatPump);throw new Exception("overload accepted");}catch(InvalidOperationException){syntheticChecks++;}
void Test(double a,double b){Check(a,b);syntheticChecks++;}
using var receipts=new StreamWriter(Path.Combine(output,"B11I_MONTHLY.jsonl"));using var dispatch=new StreamWriter(Path.Combine(output,"B11I_DISPATCH.jsonl"));using var failures=new StreamWriter(Path.Combine(output,"B11I_REJECTED.jsonl"));
foreach(var mode in new[]{"hp-buffer","boiler-buffer"})
{
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(prior,"baseline-"+mode,"service-balance-trace.json")));
 using var rated=JsonDocument.Parse(File.ReadAllText(Path.Combine(prior,mode+"-rated-dhw","service-balance-trace.json")));
 foreach(var trace in doc.RootElement.EnumerateArray())
 {
    var id=trace.GetProperty("id").GetString()!;var p=trace.GetProperty("data");var z=p.GetProperty("zone");
    if(p.GetProperty("statutoryAdmission").GetBoolean()||z.GetProperty("completeHeatingEnergyDemandCalculated").GetBoolean()||z.GetProperty("validationCaseNumericallyAccepted").GetBoolean())throw new InvalidOperationException("B11I only isolated T48 receipts");
    var states=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();var dist=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();var aux=z.GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();
    var ra=rated.RootElement.EnumerateArray().Single(x=>x.GetProperty("id").GetString()==id).GetProperty("data").GetProperty("zone").GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();
    var cells=z.GetProperty("bivalentJointCells").EnumerateArray().GroupBy(c=>c.GetProperty("month").GetInt32()).ToDictionary(g=>g.Key,g=>g.ToArray());
    var bf=D(z.GetProperty("dhwLosses"),"totalReferenceFloorAreaSquareMetres");var area=D(p,"area");
    var eq=new H5056BivalentDispatchEquipment(8,8,null,-2,D(z.GetProperty("heatingStorage"),"volumeLitres"),D(z.GetProperty("dhwLosses"),"storageVolumePerSystemLitres"),bf,20,D(z.GetProperty("dhwLosses"),"storageMeanTemperatureCelsius"),D(aux[0],"dhwChargingPowerKilowatts"));
    Check(eq.HeatingBufferLitres,200);Check(eq.DhwStorageLitres,384);Check(eq.DhwSinkCelsius,45);Check(bf,153.6);Check(area,192);
    foreach(var hb in Enum.GetValues<H5056DispatchTemperatureBasis>())foreach(var wp in Enum.GetValues<H5056DhwDispatchPolicy>())foreach(var owner in Enum.GetValues<H5056BivalenceClassOwner>())
    foreach(var period in new[]{H5056HeatPumpConstructionPeriod.From2005To2016,H5056HeatPumpConstructionPeriod.From2017To2022,H5056HeatPumpConstructionPeriod.From2023To2024,H5056HeatPumpConstructionPeriod.From2025})
    {
      var f0=H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,period);
      var months=new List<H5056DispatchMonth>();
      for(int i=0;i<12;i++){
        var calendar=cells[i+1].ToDictionary(c=>(c.GetProperty("dailyClass").GetInt32(),c.GetProperty("hourlyClass").GetInt32()),c=>c.GetProperty("calendarHours").GetInt32());
        var h=D(states[i],"requiredHeating");var w=D(states[i],"requiredDhw");var days=D(states[i],"heatingDays");var flow=dist[i].GetProperty("flowTemperatureCelsius").ValueKind==JsonValueKind.Null?40:D(dist[i],"flowTemperatureCelsius");
        var m=H5056BivalentServiceDispatchDiagnostic.Dispatch(i+1,calendar,days,h,w,flow,D(dist[i],"meanHeatingCircuitTemperatureCelsius"),eq,f0,hb,wp,owner);months.Add(m);
        Check(m.Cells.Sum(c=>c.HpHeating+c.BoilerHeating),h);Check(m.Cells.Sum(c=>c.HpDhw+c.BoilerDhw),w);
        foreach(var c in m.Cells){Check(c.HpHeating+c.BoilerHeating,c.HeatingRequired);Check(c.HpDhw+c.BoilerDhw,c.DhwRequired);if(c.HpHeatingRuntime+c.HpDhwRuntime>c.Hours+1e-8||c.BoilerRuntime>c.Hours+1e-8)throw new Exception("runtime exceeded");checks++;}
        if(hb==H5056DispatchTemperatureBasis.Daily&&wp==H5056DhwDispatchPolicy.HeatPumpOnly&&owner==H5056BivalenceClassOwner.HeatPump&&period==H5056HeatPumpConstructionPeriod.From2005To2016){
          foreach(var c in m.Cells){var b=cells[i+1].Single(x=>x.GetProperty("dailyClass").GetInt32()==c.Daily&&x.GetProperty("hourlyClass").GetInt32()==c.Hourly);Check(c.HpHeating,D(b,"heatingHeat"));Check(c.HpDhw,D(b,"dhwHeat"));Check(c.ElectricityHeating,D(b,"heatingElectricity"));Check(c.ElectricityDhw,D(b,"dhwElectricity"));Check(c.HpHeatingRuntime,D(b,"heatingRuntime"));Check(c.HpDhwRuntime,D(b,"dhwRuntime"));}}
        // Output aggregated dispatch receipt; raw source calendar is retained in B11H evidence.
        dispatch.WriteLine(JsonSerializer.Serialize(new{mode,id,heatingBasis=hb.ToString(),dhwPolicy=wp.ToString(),owner=owner.ToString(),period=period.ToString(),f0,month=i+1,requiredH=h,requiredW=w,heatingDays=days,flow,meanHeating=m.MeanHeatingTemperature,calendarHours=m.Cells.Sum(c=>c.Hours),coldHours=m.Cells.Where(c=>c.BoilerEligible).Sum(c=>c.Hours),hpHeating=m.Cells.Sum(c=>c.HpHeating),hpDhw=m.Cells.Sum(c=>c.HpDhw),boilerHeating=m.Cells.Sum(c=>c.BoilerHeating),boilerDhw=m.Cells.Sum(c=>c.BoilerDhw),electricityH=m.Cells.Sum(c=>c.ElectricityHeating),electricityW=m.Cells.Sum(c=>c.ElectricityDhw),hpHeatingRuntime=m.Cells.Sum(c=>c.HpHeatingRuntime),hpDhwRuntime=m.Cells.Sum(c=>c.HpDhwRuntime),boilerRuntime=m.Cells.Sum(c=>c.BoilerRuntime),peakHpDuty=m.Cells.Max(c=>(c.HpHeatingRuntime+c.HpDhwRuntime)/c.Hours),peakBoilerDuty=m.Cells.Max(c=>c.BoilerRuntime/c.Hours),peakCombinedDuty=m.Cells.Max(c=>(c.HpHeatingRuntime+c.HpDhwRuntime+c.BoilerRuntime)/c.Hours),sourceClosed=false},json));dispatchCount++;
      }
      foreach(var ready in Enum.GetValues<H5056BoilerReadinessPolicy>())foreach(var connected in new[]{false,true})
      {
        cases++;IReadOnlyList<H5056DispatchBoilerReceipt> b;
        try{b=H5056BivalentServiceDispatchDiagnostic.Boiler(months,eq,ready,connected,connected&&wp!=H5056DhwDispatchPolicy.HeatPumpOnly);}
        catch(InvalidOperationException ex){failures.WriteLine(JsonSerializer.Serialize(new{mode,id,heatingBasis=hb.ToString(),dhwPolicy=wp.ToString(),owner=owner.ToString(),period=period.ToString(),ready=ready.ToString(),connected,reason=ex.Message},json));rejected++;continue;}
        for(int i=0;i<12;i++){
          var m=months[i];var r=b[i];var h=m.Cells.Sum(c=>c.BoilerHeating);var w=m.Cells.Sum(c=>c.BoilerDhw);var eh=m.Cells.Sum(c=>c.ElectricityHeating);var ew=m.Cells.Sum(c=>c.ElectricityDhw);
          var ah=D(aux[i],"heatingTotalAuxiliaryKilowattHours");var aw=D(ra[i],"dhwTotalAuxiliaryKilowattHours");
          Check(h+w+r.StandbyLoss+r.OperatingLoss+r.CombinedCycling,r.WoodHeating+r.WoodDhw);Check(r.RuntimeHours+r.StandbyHours,r.AvailableHours);
          receipts.WriteLine(JsonSerializer.Serialize(new{mode,id,heatingBasis=hb.ToString(),dhwPolicy=wp.ToString(),owner=owner.ToString(),period=period.ToString(),f0,ready=ready.ToString(),connected,month=i+1,boiler=r,heatingAux=ah,dhwAux=aw,heb=eh+ew+r.WoodHeating+r.WoodDhw+ah+aw,sourceClosed=false},json));monthlyCount++;
        }
      }
    }
 }
}
Console.WriteLine(JsonSerializer.Serialize(new{cases,rejected,admitted,dispatchCount,monthlyCount,checks,syntheticChecks,statutoryAdmission="HOLD"},json));
void Check(double a,double b){if(!double.IsFinite(a)||Math.Abs(a-b)>1e-7)throw new Exception($"B11I mismatch: {a:R} != {b:R}");checks++;}
static double D(JsonElement x,string key)=>x.GetProperty(key).GetDouble();
