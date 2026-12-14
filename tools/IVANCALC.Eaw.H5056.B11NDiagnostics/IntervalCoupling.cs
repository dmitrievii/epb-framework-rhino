using IVANCALC.Eaw.Normative.At2025.H5056_1;
// Diagnostic only. Index projections are not physical shared calendars.
internal enum IntervalPolicy { JointCalendar, HourlyCalendar, DailyCalendar, HourlySeparateModulation, SourceIndexHourly, SourceIndexSplit }
internal sealed record InputCell(int Daily,int Hourly,double Hours,double HeatH,double HeatW,double CapacityH,double CapacityW,double SinkH,double SinkW);
internal sealed record GroupResult(string Index,double HoursH,double HoursW,double FcHoursH,double FullH,double FullW,double RawMgH,double RawMgW,double MgH,double MgW,double RuntimeH,double RuntimeW,double? FcH,double? FcW,double? PlH,double? PlW,double? ElectricityH,double? ElectricityW,bool Valid,string Reason);
internal static class IntervalCoupling
{
 public static IEnumerable<GroupResult> Evaluate(IReadOnlyList<InputCell> cells,double heatDays,double nominal,double buffer,bool largeArea,bool modulating,double f0,IntervalPolicy policy)
 {
  bool index=policy is IntervalPolicy.SourceIndexHourly or IntervalPolicy.SourceIndexSplit;
  bool separate=policy is IntervalPolicy.HourlySeparateModulation or IntervalPolicy.SourceIndexSplit;
  if(cells.Count==0||nominal<=0||buffer<0||f0<=0||cells.Any(c=>c.Hours<=0||c.HeatH<0||c.HeatW<0||c.HeatH>0&&c.CapacityH<=0||c.HeatW>0&&c.CapacityW<=0))throw new ArgumentException("Invalid receipt");
  var daily=heatDays>0?cells.GroupBy(c=>c.Daily).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.Hours)):new Dictionary<int,double>();
  var hourly=cells.GroupBy(c=>c.Hourly).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.Hours));
  var slices=index?cells.SelectMany(c=>new[]{(Key:c.Daily.ToString(),Class:c.Daily,Cell:c with{HeatW=0}),(Key:c.Hourly.ToString(),Class:c.Hourly,Cell:c with{HeatH=0})}):cells.Select(c=>(Key:policy==IntervalPolicy.JointCalendar?$"{c.Daily}:{c.Hourly}":(policy==IntervalPolicy.DailyCalendar?c.Daily:c.Hourly).ToString(),Class:policy==IntervalPolicy.DailyCalendar?c.Daily:c.Hourly,Cell:c));
  foreach(var g in slices.GroupBy(x=>x.Key)){
   var a=g.Select(x=>x.Cell).ToArray();var k=g.First().Class;
   double h=a.Sum(c=>c.HeatH>0?c.HeatH/c.CapacityH:0),w=a.Sum(c=>c.HeatW>0?c.HeatW/c.CapacityW:0);if(h+w<=0)continue;
   double nh=index?hourly.GetValueOrDefault(k):a.Sum(c=>c.Hours),nw=nh;
   double fcHoursH=policy==IntervalPolicy.SourceIndexSplit?daily.GetValueOrDefault(k):nh;
   double rawH=nh>0?(separate?h:h+w)/nh:0,rawW=nw>0?(separate?w:h+w)/nw:0;
   double mgH=modulating?Math.Max(.5,rawH):1,mgW=modulating?Math.Max(.5,rawW):1;
   double th=h/mgH,tw=w/mgW,total=th+tw;
   double? fcH=h>0&&fcHoursH>0?total/fcHoursH:null,fcW=w>0&&nw>0?total/nw:null;
   string reason=nh<=0||nw<=0?"NO_HOURLY_MARGIN":mgH>1+1e-10||mgW>1+1e-10?"MODULATION_ABOVE_ONE":total>nw+1e-10?"COMBINED_RUNTIME_ABOVE_HOURLY_MARGIN":h>0&&fcH is null?"NO_HEATING_MARGIN":fcH>1+1e-10||fcW>1+1e-10?"FC_ABOVE_ONE":"OK";
   if(reason!="OK"){yield return new(g.Key,nh,nw,fcHoursH,h,w,rawH,rawW,mgH,mgW,th,tw,fcH,fcW,null,null,null,null,false,reason);continue;}
   double? plH=fcH.HasValue?H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeArea,Math.Min(1,fcH.Value),buffer,nominal):null;
   double? plW=fcW.HasValue?H5056HeatPumpIntervalEquations.Table44PartLoadFactor(largeArea,Math.Min(1,fcW.Value),buffer,nominal):null;
   double eh=a.Sum(c=>c.HeatH>0?H5056HeatPumpIntervalEquations.CalculateEnergy(c.HeatH,f0,c.SinkH,c.Daily,plH!.Value,modulating?1+.2*(1-mgH):1).DriveEnergyKilowattHours:0);
   double ew=a.Sum(c=>c.HeatW>0?H5056HeatPumpIntervalEquations.CalculateEnergy(c.HeatW,f0,c.SinkW,c.Hourly,plW!.Value,modulating?1+.2*(1-mgW):1).DriveEnergyKilowattHours:0);
   yield return new(g.Key,nh,nw,fcHoursH,h,w,rawH,rawW,mgH,mgW,th,tw,fcH,fcW,plH,plW,eh,ew,true,"OK");
  }
 }
}
