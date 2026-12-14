using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

if(args.Length!=2) throw new ArgumentException("B11D capacity-control maximum-reference-trace.json and output JSON required.");
using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));
var p=doc.RootElement[0].GetProperty("data").GetProperty("b11D");
var z=p.GetProperty("heating").GetProperty("zones")[0];
if(p.GetProperty("statutoryAdmission").GetBoolean()||p.GetProperty("combinedPowerKw").GetDouble()!=24||p.GetProperty("mode").GetString()!="b11d-air-water-capacity-control")throw new InvalidOperationException("Wrong B11D receipt.");
var fixtures=z.GetProperty("referenceHeatPumpIntervals").EnumerateArray().ToArray();
var rk=new double[]{.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19};
var ad=new double[]{7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8};
var am=new double[]{3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8};
var year=B8110_5SemiSyntheticTemperatureCalculator.Materialize(rk,ad,am);
const double bf=153.6,bgf=192;
var cells=new List<object>();var months=new List<object>();var tests=0;
void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);tests++;}
int Class(double t)=>(int)Math.Round(t,MidpointRounding.AwayFromZero);
double D(JsonElement x,string n)=>x.GetProperty(n).GetDouble();
double Cap(double rating,double sink,int source)=>H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,rating,sink,source);
var testCal=new Dictionary<(int,int),int>{{(0,0),10},{(0,1),10},{(1,1),10}};
var testH=new Dictionary<int,double>{{0,10}};var testW=new Dictionary<int,double>{{1,10}};
var test=H5056JointTimebaseDiagnostic.Allocate(testCal,testH,testW,2);
Check(Math.Abs(test.Cells.Sum(x=>x.HeatingHours)-5)<1e-10,"synthetic H conservation");
Check(Math.Abs(test.Cells.Sum(x=>x.DhwHours)-5)<1e-10,"synthetic DHW conservation");
Check(test.Cells.All(x=>x.HeatingHours+x.DhwHours<=x.CalendarHours),"synthetic exclusive time");
void Reject(Action a){bool rejected=false;try{a();}catch(InvalidOperationException){rejected=true;}catch(ArgumentException){rejected=true;}Check(rejected,"negative synthetic test");}
Reject(()=>H5056JointTimebaseDiagnostic.Allocate(testCal,testH,testW,.5));
Reject(()=>H5056JointTimebaseDiagnostic.Allocate(testCal,new Dictionary<int,double>{{9,1}},testW,2));
Reject(()=>H5056JointTimebaseDiagnostic.Allocate(testCal,testH,new Dictionary<int,double>{{1,double.NaN}},2));
Reject(()=>H5056JointTimebaseDiagnostic.Allocate(testCal,testH,testW,0));
foreach(var rating in new[]{12.0,24.0})
for(var i=0;i<12;i++){
    var calendar=new Dictionary<(int Daily,int Hourly),int>();
    foreach(var t in year.Months[i].DailyMeanOutdoorTemperatureCelsius)
    for(int h=1;h<=24;h++){
        var key=(Class(t),Class(B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(t,ad[i],h)));
        calendar[key]=calendar.GetValueOrDefault(key)+1;
    }
    var r=fixtures.Where(x=>x.GetProperty("month").GetInt32()==i+1).ToArray();
    var sh=D(r[0],"heatingSink");const double st=45;
    var hr=new Dictionary<int,double>();var wr=new Dictionary<int,double>();
    foreach(var x in r){int k=x.GetProperty("interval").GetInt32();double qh=D(x,"heatingHeat"),qw=D(x,"dhwHeat");
        Check(calendar.Where(v=>v.Key.Hourly==k).Sum(v=>v.Value)==D(x,"hours"),"hour margin");
        if(qh>0){Check(calendar.Where(v=>v.Key.Daily==k).Sum(v=>v.Value)==D(x,"heatingHours"),"heating margin");hr[k]=qh/Cap(1,sh,k);Check(Math.Abs(hr[k]-24*D(x,"heatingRuntime"))<1e-8,"H normalized runtime");}
        if(qw>0){wr[k]=qw/Cap(1,st,k);Check(Math.Abs(wr[k]-24*D(x,"dhwRuntime"))<1e-8,"DHW normalized runtime");}
    }
    var alloc=H5056JointTimebaseDiagnostic.Allocate(calendar,hr,wr,rating);
    double qH=0,qW=0,eH=0,eW=0,tH=0,tW=0;
    foreach(var c in alloc.Cells){
        var occupancy=(c.HeatingHours+c.DhwHours)/c.CalendarHours;
        var pl=H5056HeatPumpIntervalEquations.Table44PartLoadFactor(true,occupancy,0,rating);
        var h=c.HeatingHours>0?c.HeatingHours*Cap(rating,sh,c.DailyClass):0;
        var w=c.DhwHours>0?c.DhwHours*Cap(rating,st,c.HourlyClass):0;
        var eh=h>0?H5056HeatPumpIntervalEquations.CalculateEnergy(h,.36,sh,c.DailyClass,pl,1).DriveEnergyKilowattHours:0;
        var ew=w>0?H5056HeatPumpIntervalEquations.CalculateEnergy(w,.36,st,c.HourlyClass,pl,1).DriveEnergyKilowattHours:0;
        qH+=h;qW+=w;eH+=eh;eW+=ew;tH+=c.HeatingHours;tW+=c.DhwHours;
        cells.Add(new{rating,month=i+1,c.DailyClass,c.HourlyClass,c.CalendarHours,c.HeatingHours,c.DhwHours,occupancy,partLoad=pl,heat=h,dhw=w,heatingDrive=eh,dhwDrive=ew});
    }
    Check(Math.Abs(qH-r.Sum(x=>D(x,"heatingHeat")))<1e-8,"monthly heating heat");Check(Math.Abs(qW-r.Sum(x=>D(x,"dhwHeat")))<1e-8,"monthly DHW heat");
    Check(Math.Abs(tH-hr.Values.Sum()/rating)<1e-8,"monthly heating time");Check(Math.Abs(tW-wr.Values.Sum()/rating)<1e-8,"monthly DHW time");
    var a=z.GetProperty("auxiliaryEnergy").GetProperty("months")[i];
    var pumpH=.001*(45+.11*bf);var pumpW=.001*(44+.076*bf);
    var auxH=pumpH*qH/rating;var auxW=D(a,"dhwStorageAuxiliaryKilowattHours");
    var auxHSync=pumpH*tH;var auxWSync=pumpW*tW;
    Check(D(a,"dhwDistributionAuxiliaryKilowattHours")==0&&D(a,"dhwHeatExchangerAuxiliaryKilowattHours")==0,"Eq143 only WV/WT credit; charging separate");
    Check(D(a,"heatPumpAuxiliaryKilowattHours")==0,"no liquid source pump");
    var monthHours=calendar.Values.Sum();Check(tH+tW<monthHours,"monthly shared resource");
    var store=z.GetProperty("dhwLosses").GetProperty("storageLosses").EnumerateObject().ElementAt(i).Value.GetDouble();
    months.Add(new{rating,month=i+1,sourceFamily="OutdoorAirToWater",sourceClosed=false,calendarHours=monthHours,minimumUniformRatingKw=alloc.MinimumRatingForUniformPolicy,maxCellOccupancy=alloc.MaximumCellOccupancy,heat=qH,dhw=qW,heatingDrive=eH,dhwDrive=eW,environmentHeating=qH-eH,environmentDhw=qW-eW,heatingRuntime=tH,dhwRuntime=tW,storageLoss=store,auxHeatingDefault=auxH,auxDhwDefault=auxW,auxHeatingSynchronous=auxHSync,auxDhwSynchronous=auxWSync,hebConditional=eH+eW+auxH+auxW,hebSynchronous=eH+eW+auxHSync+auxWSync,hebSpecific=(eH+eW+auxH+auxW)/bgf});
}
File.WriteAllText(args[1],JsonSerializer.Serialize(new{profile="B11E_UNIFORM_CROSS_CLASS_VALIDATION_ONLY",statutoryAdmission=false,tests,months,cells},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS {tests} checks; {months.Count} month/rating states; {cells.Count} intersection cells.");
