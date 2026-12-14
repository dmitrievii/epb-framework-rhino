using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
if(args.Length!=4)throw new ArgumentException("Usage: B11N <B11L parent_input> <ref8 maximum-reference-trace.json> <ref12 maximum-reference-trace.json> <output>");
var output=args[3];Directory.CreateDirectory(output);var json=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
using var inputs=new StreamWriter(Path.Combine(output,"B11N_INPUTS.jsonl"));using var groups=new StreamWriter(Path.Combine(output,"B11N_GROUPS.jsonl"));using var months=new StreamWriter(Path.Combine(output,"B11N_MONTHLY.jsonl"));
int monthCount=0,groupCount=0,failed=0,baseChecks=0,syntheticChecks=0;double maxBase=0;
void Check(double a,double b){var e=Math.Abs(a-b);if(!double.IsFinite(e)||e>1e-7)throw new InvalidOperationException($"Baseline {a:R} != {b:R}");baseChecks++;maxBase=Math.Max(maxBase,e);}
// Analytic low/high modulation, combined runtime and Table44 branch boundary controls.
void Assert(bool pass,string name){if(!pass)throw new InvalidOperationException("Synthetic: "+name);syntheticChecks++;}
GroupResult Test(double h,double w,bool mod=true,double buffer=200,bool large=false)=>IntervalCoupling.Evaluate(new[]{new InputCell(0,0,10,h,w,8,8,35,45)},1,8,buffer,large,mod,.30,IntervalPolicy.JointCalendar).Single();
foreach(var (h,w,mg,fc,pl) in new[]{(8d,8d,.5,.4,.838),(10d,10d,.5,.5,.838),(20d,20d,.5,1d,.999),(32d,32d,.8,1d,.999),(40d,40d,1d,1d,.999)}){
 var x=Test(h,w);Assert(x.Valid,"admissible");Assert(Math.Abs(x.MgH-mg)<1e-12,"MG");Assert(Math.Abs(x.FcH!.Value-fc)<1e-12,"FC");Assert(Math.Abs(x.PlH!.Value-pl)<1e-12,"Table44");Assert(Math.Abs(x.RuntimeH*mg*8-h)<1e-12&&Math.Abs(x.RuntimeW*mg*8-w)<1e-12,"heat conserved");
}
Assert(!Test(41,40).Valid,"overcapacity reject");Assert(!Test(41,40,false).Valid,"nonmod overcapacity reject");
Assert(Math.Abs(Test(10,10,false,0,true).PlH!.Value-.974)<1e-12,"large area low branch");
Assert(Math.Abs(Test(40,40,false,0,true).PlH!.Value-.999)<1e-12,"large area full load");
Assert(Math.Abs(Test(10,10,false,0).PlH!.Value-.588)<1e-12,"no buffer");
Assert(Math.Abs(Test(10,10,false,240).PlH!.Value-.888)<1e-12,"30 l/kW");
Assert(Math.Abs(Test(10,10,false,200).MgH-1)<1e-12,"nonmod fixed");
void Run(string id,int month,double days,double rating,double buffer,bool large,bool mod,double f0,InputCell[] cells,double baselineH,double baselineW,double aux,double? priorHeb)
{
 inputs.WriteLine(JsonSerializer.Serialize(new{id,month,days,rating,buffer,large,mod,f0,cells,baselineH,baselineW,aux,priorHeb},json));
 foreach(var p in Enum.GetValues<IntervalPolicy>()){
  var rr=IntervalCoupling.Evaluate(cells,days,rating,buffer,large,mod,f0,p).ToArray();bool ok=rr.All(r=>r.Valid);double? h=ok?rr.Sum(r=>r.ElectricityH):null,w=ok?rr.Sum(r=>r.ElectricityW):null;
  foreach(var r in rr){groups.WriteLine(JsonSerializer.Serialize(new{id,month,policy=p.ToString(),receipt=r},json));groupCount++;if(!r.Valid)failed++;}
  if(p==IntervalPolicy.JointCalendar){if(!ok)throw new InvalidOperationException("Joint baseline invalid");Check(h!.Value,baselineH);Check(w!.Value,baselineW);if(priorHeb.HasValue)Check(h.Value+w.Value+aux,priorHeb.Value);}
  months.WriteLine(JsonSerializer.Serialize(new{id,month,policy=p.ToString(),valid=ok,invalidGroups=rr.Count(r=>!r.Valid),electricityH=h,electricityW=w,runtimeH=ok?rr.Sum(r=>r.RuntimeH):(double?)null,runtimeW=ok?rr.Sum(r=>r.RuntimeW):(double?)null,maxRawMg=rr.Max(r=>Math.Max(r.RawMgH,r.RawMgW)),maxFc=rr.Max(r=>Math.Max(r.FcH??0,r.FcW??0)),maxMg=rr.Max(r=>Math.Max(r.MgH,r.MgW)),highPartLoad=rr.Count(r=>r.Valid&&(r.FcH>=.5||r.FcW>=.5)),heb=ok&&priorHeb.HasValue?h+w+aux:null,statutoryAdmission=false},json));monthCount++;
 }
}
foreach(var domain in new[]{"mixed","site"}){
 using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],domain=="mixed"?"freq-0":"freq-1","service-balance-trace.json")));
 foreach(var t in doc.RootElement.EnumerateArray()){
  var cl=t.GetProperty("id").GetString()!.EndsWith("REAL_REFERENCE")?"RK":"SK";if(cl=="SK"&&domain=="mixed")continue;
  var p=t.GetProperty("data");var z=p.GetProperty("zone");var states=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();var dist=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();var aux=z.GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();var freq=F(p);
  var eq=new H5056BivalentDispatchEquipment(8,8,null,-2,D(z.GetProperty("heatingStorage"),"volumeLitres"),D(z.GetProperty("dhwLosses"),"storageVolumePerSystemLitres"),D(z.GetProperty("dhwLosses"),"totalReferenceFloorAreaSquareMetres"),20,D(z.GetProperty("dhwLosses"),"storageMeanTemperatureCelsius"),D(aux[0],"dhwChargingPowerKilowatts"));
  foreach(var owner in Enum.GetValues<H5056BivalenceClassOwner>())foreach(var wp in Enum.GetValues<H5056DhwDispatchPolicy>())for(int i=0;i<12;i++){
   var flow=dist[i].GetProperty("flowTemperatureCelsius").ValueKind==JsonValueKind.Null?40:D(dist[i],"flowTemperatureCelsius");var days=D(states[i],"heatingDays");var r=ServiceDomainDispatch.Calculate(i+1,freq[i],freq[i],days,D(states[i],"requiredHeating"),D(states[i],"requiredDhw"),flow,D(dist[i],"meanHeatingCircuitTemperatureCelsius"),eq,.30,HeatWeight.RoundedClassNormalized,owner,wp);var c=r.Month.Cells;
   var cs=c.Select(x=>new InputCell(x.Daily,x.Hourly,x.Hours,x.HpHeating,x.HpDhw,x.HpHeatingCapacity,x.HpDhwCapacity,flow,eq.DhwSinkCelsius)).ToArray();
   Run($"T48-{cl}-{domain}-{owner}-{wp}",i+1,days,8,eq.HeatingBufferLitres,false,true,.30,cs,c.Sum(x=>x.ElectricityHeating),c.Sum(x=>x.ElectricityDhw),D(aux[i],"totalSection13AuxiliaryKilowattHours"),null);
  }
 }
}
foreach(var (rating,path) in new[]{(8,args[1]),(12,args[2])}){
 using var doc=JsonDocument.Parse(File.ReadAllText(path));var b=doc.RootElement[0].GetProperty("data").GetProperty("parent").GetProperty("b11D");var z=b.GetProperty("heating").GetProperty("zones")[0];var states=z.GetProperty("finalBalance").GetProperty("serviceBalanceMonths").EnumerateArray().ToArray();var dist=z.GetProperty("heatingDistribution").GetProperty("months").EnumerateArray().ToArray();var aux=z.GetProperty("auxiliaryEnergy").GetProperty("months").EnumerateArray().ToArray();var prior=z.GetProperty("heatingEnergyDemandKilowattHours").EnumerateObject().Select(x=>x.Value.GetDouble()).ToArray();
 var all=z.GetProperty("referenceHeatPumpCrossClassCells").EnumerateArray().ToArray();
 for(int i=0;i<12;i++){
  var c=all.Where(x=>x.GetProperty("month").GetInt32()==i+1).ToArray();var flow=dist[i].GetProperty("flowTemperatureCelsius").ValueKind==JsonValueKind.Null?40:D(dist[i],"flowTemperatureCelsius");
  var cs=c.Select(x=>new InputCell(x.GetProperty("dailyClass").GetInt32(),x.GetProperty("hourlyClass").GetInt32(),D(x,"calendarHours"),D(x,"heat"),D(x,"dhw"),D(x,"heat")>0?D(x,"heat")/D(x,"heatingHours"):0,D(x,"dhw")>0?D(x,"dhw")/D(x,"dhwHours"):0,flow,45)).ToArray();
  Run($"MAX-REFERENCE-{rating}kW",i+1,D(states[i],"heatingDays"),rating,0,true,false,.36,cs,c.Sum(x=>D(x,"heatingDrive")),c.Sum(x=>D(x,"dhwDrive")),D(aux[i],"totalSection13AuxiliaryKilowattHours"),prior[i]);
 }
}
Console.WriteLine(JsonSerializer.Serialize(new{monthCount,groupCount,failed,baseChecks,syntheticChecks,maxBase,statutoryAdmission="HOLD"},json));
static double D(JsonElement x,string k)=>x.GetProperty(k).GetDouble();
static ClimateMonth[] F(JsonElement p)=>p.GetProperty("b11lFrequency").GetProperty("months").EnumerateArray().Select(x=>new ClimateMonth(x.GetProperty("daily").EnumerateArray().Select(t=>t.GetDouble()).ToArray(),x.GetProperty("hourly").EnumerateArray().Select(t=>t.GetDouble()).ToArray())).ToArray();
