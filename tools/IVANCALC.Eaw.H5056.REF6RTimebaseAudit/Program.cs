using System.Text.Json;
using System.Globalization;
using A=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ClimateTimebaseAuthority;
using E=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpElectricalRatioAuthority;
using C=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
var input=File.ReadLines(args[0]).Skip(1).Select(l=>l.Split(',')).GroupBy(r=>(cl:r[0],anchor:r[1],month:int.Parse(r[2])));
var receipts=new List<object>(); int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
void Reject(Action a){try{a();}catch(ArgumentException){checks++;return;}catch(InvalidOperationException){checks++;return;}throw new Exception("Expected refusal");}
foreach(var g in input){var days=g.GroupBy(r=>int.Parse(r[3])).OrderBy(d=>d.Key).Select(d=>(IReadOnlyList<double>)d.OrderBy(r=>int.Parse(r[4])).Select(r=>double.Parse(r[6],CultureInfo.InvariantCulture)).ToArray()).ToArray();
    var source=new A.Source(g.Key.cl=="RK"?A.Origin.AnnexCReferenceCandidate:A.Origin.AnnexCSite,g.Key.cl,"REF6Q independent normative tables",g.Key.anchor);
    // Explicit synthetic heating-day selection, not H5050 calendar authority.
    var membership=days.Select(d=>d.Average()<=19.5).ToArray(); var x=A.Calculate(source,2025,g.Key.month,days,membership,20);
    Check(x.Cells.Sum(c=>c.Hours)==24*x.CalendarDays,"total hours");Check(x.Cells.Where(c=>c.HeatingDay).Sum(c=>c.Hours)==24*x.HeatingDays,"eligible hours");
    Check(x.HeatingClasses.Sum(c=>c.Days)==x.HeatingDays,"daily counts"); Check(x.DhwHours.Values.Sum()==24*x.CalendarDays,"DHW hours");
    foreach(var k in x.DhwHours)Check(x.Cells.Where(c=>c.HourlyClass==k.Key).Sum(c=>c.Hours)==k.Value,"hourly marginal");
    foreach(var c in x.HeatingClasses)Check(x.Cells.Where(v=>v.HeatingDay&&v.DailyClass==c.Celsius).Sum(v=>v.Hours)==24*c.Days,"daily marginal");
    if(x.ExactHgt>0)Check(Math.Abs(x.HeatingClasses.Sum(c=>c.ExactGroupedWeight!.Value)-1)<1e-12,"exact weight closure");
    if(x.ClassHgt>0)Check(Math.Abs(x.HeatingClasses.Sum(c=>c.NormalizedClassWeight!.Value)-1)<1e-12,"class weight closure");
    Check(!x.StatutoryAdmitted,"no admission"); receipts.Add(new {g.Key.cl,g.Key.anchor,g.Key.month,receipt=x});
}
var src=new A.Source(A.Origin.MeasuredSite,"synthetic", "test","hourly");
var t=Enumerable.Range(0,29).Select(_=>(IReadOnlyList<double>)Enumerable.Repeat(0.25,24).ToArray()).ToArray();var mask=Enumerable.Range(0,29).Select(i=>i%2==0).ToArray();
var leap=A.Calculate(src,2024,2,t,mask,20);Check(leap.CalendarDays==29&&leap.HeatingDays==15,"leap/partial");
Check(leap.Cells.Count==2&&leap.Cells.Single(c=>c.HeatingDay).Hours==360,"same class different membership");
Reject(()=>A.Calculate(src,2025,2,t,mask,20));Reject(()=>A.Calculate(src with {Kind=A.Origin.HistoricalReplay},2024,2,t,mask,20));Reject(()=>A.Calculate(src with {DataId=""},2024,2,t,mask,20));Reject(()=>A.Calculate(src,2024,2,t,mask,0));
var full=C.Table68(C.Technology.FuelCell,false,1.2);var mod=C.Table68(C.Technology.FuelCell,true,1.2);
Check(mod.Half is null,"no C/D");var request=new C.Request("T59 synthetic",2025,1,100,10,31,31,50,45,20,1.18,0,true,"Hydrogen",true);
Check(C.Calculate(request,full).RuntimeHours is null,"Eq293 deficit not silently accepted");Check(C.Calculate(request,mod).RuntimeHours is null,"modulation blocked");
var fullRequest=request with {HeatingKWh=1.2*744-10};Check(C.Calculate(fullRequest,full).RuntimeHours is double rt && Math.Abs(rt-744)<1e-9,"full runtime witness");
// Same daily means and hourly marginal; joint calendar differs after exchanging equal-sum pairs.
var daysA=Enumerable.Range(0,28).Select(i=>(IReadOnlyList<double>)(i==0?Enumerable.Repeat(-2.0,12).Concat(Enumerable.Repeat(2.0,12)).ToArray():i==1?Enumerable.Repeat(0.0,12).Concat(Enumerable.Repeat(4.0,12)).ToArray():Enumerable.Repeat(0.0,24).ToArray())).ToArray();
var daysB=daysA.Select(a=>(IReadOnlyList<double>)a.ToArray()).ToArray(); var da=(double[])daysB[0];var db=(double[])daysB[1];(da[0],db[0])=(db[0],da[0]);(da[12],db[1])=(db[1],da[12]);
var all=Enumerable.Repeat(true,28).ToArray();var ja=A.Calculate(src,2025,2,daysA,all,20);var jb=A.Calculate(src,2025,2,daysB,all,20);
Check(ja.DhwHours.OrderBy(x=>x.Key).SequenceEqual(jb.DhwHours.OrderBy(x=>x.Key)),"same hourly margins");Check(ja.HeatingClasses.SequenceEqual(jb.HeatingClasses),"same daily margins");Check(!ja.Cells.SequenceEqual(jb.Cells),"different joint calendar");
var electrical=new List<object>();double ratio=E.Ratio(E.Table68FuelCellGPercent);
foreach(double overall in new[]{.1,.3,.5,.75,.9})Check(Math.Abs((overall*.364)/(overall*(1-.364))-ratio)<1e-12,"ratio independent of positive overall efficiency");
foreach(var f in new[]{0.0,.25,.499999,.5,.6,2.0/3,.75,1.0}){var e=E.Calculate(100*f,1,100,36.4); Check(Math.Abs(e.LiteralModulatingElectricityRaw-(f<.5?100*f*ratio:100*(3*f-2)*ratio))<1e-12,"literal equation");Check(!e.StatutoryAdmitted,"no admission");}
var half=E.Calculate(50,1,100,36.4);Check(!half.LiteralNonnegativeConstraintSatisfied&&half.NonnegativeClippingCandidate==0,"negative branch at half");Reject(()=>E.Calculate(101,1,100,36.4));Reject(()=>E.Ratio(100));
using(var doc=JsonDocument.Parse(File.ReadAllText(args[2])))foreach(var r in doc.RootElement.GetProperty("rows").EnumerateArray()){
    var id=r.GetProperty("id").GetString();int m=r.GetProperty("month").GetInt32();double heat=r.GetProperty("chpH").GetDouble()+r.GetProperty("chpTW").GetDouble();var e=E.Calculate(heat,1.2,24*DateTime.DaysInMonth(2025,m),36.4);
    Check(Math.Abs(e.Eq306AssignedRuntimeElectricity-r.GetProperty("grossElectric").GetDouble())<1e-8,"Eq306 parity");Check(Math.Abs(e.FullRuntimeHeatKWh-e.AssignedHeatKWh-e.FullRuntimeSurplusHeat)<1e-8,"surplus ledger");Check(!e.StatutoryAdmitted,"no T59 admission");electrical.Add(new{id,month=m,receipt=e});}
File.WriteAllText(args[1],JsonSerializer.Serialize(new{checks,months=receipts,electrical},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"PASS {checks} checks; {receipts.Count} monthly source-tagged receipts");
