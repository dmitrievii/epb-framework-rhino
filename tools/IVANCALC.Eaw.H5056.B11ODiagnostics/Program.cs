using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
if(args.Length!=2)throw new ArgumentException("Usage: B11O inputs.jsonl output_directory");
Directory.CreateDirectory(args[1]);var json=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
using var months=new StreamWriter(Path.Combine(args[1],"B11O_MONTHLY.jsonl"));using var cellsOut=new StreamWriter(Path.Combine(args[1],"B11O_CELLS.jsonl"));
var policies=new[]{("Legacy",false,0),("HourlySource",true,0),("MonthlyLinearDailySource",false,1),("DailyLinearDailySource",false,2),("MonthlyLinearHourlySource",true,1),("HourlyLinearHourlySource",true,3),("HourlySourceConservative",true,0),("HourlyLinearConservative",true,3)};
int count=0,invalid=0,baseline=0,checks=0;double worst=0;
foreach(var line in File.ReadLines(args[0])){
 var x=JsonSerializer.Deserialize<Receipt>(line,json)!;if(x.Cells.Length==0)throw new InvalidOperationException("Empty parent cells");
 foreach(var (name,hourly,curve) in policies){
  double eh=0,ew=0,th=0,tw=0,hh=0,hw=0,maxFc=0,minLift=double.PositiveInfinity,maxLift=double.NegativeInfinity;int bad=0,high=0;string reason="OK";
  // Conditional hourly scheduling: conserve each daily class, weight by positive indoor/outdoor deficit.
  // DHW and its calendar remain unchanged. No heat is moved between daily classes or generators.
  var scheduled=x.Cells;
  if(name.EndsWith("Conservative")){
   scheduled=x.Cells.GroupBy(c=>c.Daily).SelectMany(g=>{
    double q=g.Sum(c=>c.HeatH), weight=g.Sum(c=>c.Hours*Math.Max(0,x.Indoor-c.Hourly));
    if(q>0&&weight<=0)throw new InvalidOperationException("NO_ELIGIBLE_HOURS_IN_DAILY_CLASS");
    return g.Select(c=>c with{HeatH=q>0?q*c.Hours*Math.Max(0,x.Indoor-c.Hourly)/weight:0});
   }).ToArray();
  }
  foreach(var c in scheduled){
   if(c.HeatH+c.HeatW==0)continue;double sourceH=H5056HeatPumpIntervalEquations.Table45SourceTemperatureCelsius(H5056HeatPumpIntervalEquations.SourceTemperatureKind.OutdoorAir,hourly?c.Hourly:c.Daily);
   double sinkH=curve==0?c.SinkH:x.Indoor+(x.DesignFlow-x.Indoor)*(curve==1?x.Load:Math.Max(0,(x.Limit-(curve==2?c.Daily:c.Hourly))/(x.Limit-x.Design)));
   double capH=0,capW=0;GroupResult? r=null;string issue="OK";
   try{
    if(c.HeatH>0){if(sinkH<=sourceH)throw new InvalidOperationException("NONPOSITIVE_LIFT_H");capH=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,x.Rating,sinkH,sourceH);}
    if(c.HeatW>0){if(c.SinkW<=c.Hourly)throw new InvalidOperationException("NONPOSITIVE_LIFT_W");capW=H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,x.Rating,c.SinkW,c.Hourly);}
    r=IntervalCoupling.Evaluate(new[]{c with{Daily=(int)sourceH,SinkH=sinkH,CapacityH=capH,CapacityW=capW}},x.Days,x.Rating,x.Buffer,x.Large,x.Mod,x.F0,IntervalPolicy.JointCalendar).Single();if(!r.Valid)issue=r.Reason;
   }catch(InvalidOperationException e){issue=e.Message;}
   if(issue!="OK"){bad++;reason=issue;}else{var a=r!;eh+=a.ElectricityH!.Value;ew+=a.ElectricityW!.Value;th+=a.RuntimeH;tw+=a.RuntimeW;hh+=c.HeatH;hw+=c.HeatW;maxFc=Math.Max(maxFc,Math.Max(a.FcH??0,a.FcW??0));if(a.FcH>=.5||a.FcW>=.5)high++;if(c.HeatH>0){minLift=Math.Min(minLift,sinkH-sourceH);maxLift=Math.Max(maxLift,sinkH-sourceH);}if(Math.Abs(a.RuntimeH*a.MgH*capH-c.HeatH)>1e-8||Math.Abs(a.RuntimeW*a.MgW*capW-c.HeatW)>1e-8)throw new Exception("Heat conservation");checks+=2;}
   cellsOut.WriteLine(JsonSerializer.Serialize(new{x.Id,x.Month,policy=name,c.Daily,c.Hourly,c.Hours,c.HeatH,c.HeatW,sourceH,sinkH,c.SinkW,capH,capW,issue,r},json));
  }
  bool valid=bad==0;if(!valid)invalid++;
  if(name=="Legacy"){if(!valid)throw new Exception("Baseline invalid");foreach(var e in new[]{Math.Abs(eh-x.BaselineH),Math.Abs(ew-x.BaselineW)}){if(e>1e-7)throw new Exception($"Baseline {x.Id} {x.Month}: {e}");worst=Math.Max(worst,e);baseline++;}}
  if(Math.Abs(scheduled.Sum(c=>c.HeatH)-x.Cells.Sum(c=>c.HeatH))>1e-8)throw new Exception("Daily heat allocation not conserved");
  double boilerHeat=x.RequiredH-x.Cells.Sum(c=>c.HeatH);if(boilerHeat< -1e-7)throw new Exception("Invalid heat boundary");
  double boilerRuntime=Math.Max(0,boilerHeat)/x.Rating;
  // Conditional circuit ownership: separate boiler circulation plus HP circulation, HP-only buffer charging, no brine pump.
  double ratedStoreW=x.PumpW*2.5*x.UsefulW/x.Rating;double oldStoreCheck=x.PumpW*2.5*x.UsefulW/x.ChargingRating;if(Math.Abs(oldStoreCheck-x.OldStoreW)>1e-8)throw new Exception("Eq228 prior charging receipt mismatch");
  double newCirc=x.PumpH*(th+boilerRuntime),newStoreH=x.Buffer>0?x.PumpW*th:0,newStoreW=x.OldStoreW;double newAux=x.Aux-x.OldCirc-x.OldStoreH-x.OldStoreW+newCirc+newStoreH+newStoreW;
  months.WriteLine(JsonSerializer.Serialize(new{x.Id,x.Month,policy=name,valid,bad,reason,electricityH=valid?eh:(double?)null,electricityW=valid?ew:(double?)null,runtimeH=valid?th:(double?)null,runtimeW=valid?tw:(double?)null,heatH=x.Cells.Sum(c=>c.HeatH),heatW=x.Cells.Sum(c=>c.HeatW),boilerHeat,boilerRuntime,oldAux=x.Aux,newAux=valid?newAux:(double?)null,newCirc=valid?newCirc:(double?)null,newStoreH=valid?newStoreH:(double?)null,newStoreW,ratedStoreW,newAuxH=valid?x.OldAuxH-x.OldCirc-x.OldStoreH+newCirc+newStoreH:(double?)null,newAuxRated=valid?newAux-newStoreW+ratedStoreW:(double?)null,hebRated=valid&&x.PriorHeb.HasValue?eh+ew+newAux-newStoreW+ratedStoreW:(double?)null,recoveryDelta=valid?.5*(newCirc+newStoreH-x.OldCirc-x.OldStoreH):(double?)null,hebFrozen=valid&&x.PriorHeb.HasValue?eh+ew+x.Aux:(double?)null,hebCoupled=valid&&x.PriorHeb.HasValue?eh+ew+newAux:(double?)null,maxFc,high,minLift=double.IsFinite(minLift)?minLift:(double?)null,maxLift=double.IsFinite(maxLift)?maxLift:(double?)null},json));count++;
 }
}
Console.WriteLine(JsonSerializer.Serialize(new{count,invalid,baseline,checks,worst,admission="HOLD"},json));
internal sealed record Receipt(string Id,int Month,double Days,double Rating,double Buffer,bool Large,bool Mod,double F0,InputCell[] Cells,double BaselineH,double BaselineW,double Aux,double? PriorHeb,double Limit,double Design,double Load,double DesignFlow,double Indoor,double PumpH,double OldCirc,double OldStoreH,double OldStoreW,double RequiredH,double RequiredW,double UsefulW,double OldAuxH,double HeatingFraction,double ChargingRating,double PumpW);
