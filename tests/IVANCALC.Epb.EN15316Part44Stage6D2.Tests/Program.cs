using System.Globalization;
using IVANCALC.Epb.Core.TechnicalSystems;

int n=0;
void Check(bool condition, string name)
{
    if(!condition) throw new Exception("FAIL: " + name);
    n++;
}
void Near(double actual,double expected,string name,double tolerance=1e-9)
    => Check(double.IsFinite(actual) && Math.Abs(actual-expected)<=tolerance*Math.Max(1,Math.Abs(expected)),name+$" ({actual:R} vs {expected:R})");
void Nullable(double? actual,string expected,string name)
{
    if(expected=="NULL") Check(actual is null,name+" null");
    else{Check(actual.HasValue,name+" defined");Near(actual!.Value,double.Parse(expected,CultureInfo.InvariantCulture),name);}
}
void Reject(Action act,string code)
{
    try{act();throw new Exception("MISSING REJECTION: "+code);}
    catch(InvalidOperationException e){Check(e.Message.StartsWith("EN44-6D2-"+code+":",StringComparison.Ordinal),code);}
}
En15316Part44FrozenChpContract Make(bool negative=false,
    En15316Part44Location loc=En15316Part44Location.INT,
    En15316Part44AuxiliaryBasis aux=En15316Part44AuxiliaryBasis.ExplicitInterpolatedPower,
    En15316Part44TimeBasis basis=En15316Part44TimeBasis.Hourly,
    string generator="CHP-01")
{
    var p0=new En15316Part44ProductPoint(12,4,.4,negative?1.1:.88,negative?.70:.56,negative?.40:.32);
    var p1=new En15316Part44ProductPoint(20,4.1,.7,negative?1.05:.91,negative?.70:.71,negative?.35:.20);
    var a=new En15316Part44Authoring(generator,1,"SET-A",En15316Part44ChpType.CEG,En15316Part44Fuel.NG,
        En15316Part44Use.XY,loc,En15316Part44Hydraulics.HEX,basis,"PLANT-HW","BUS-01","TANK-01",
        "M10-8:CTRL-01","PRODUCT:EN50465-REPORT","EN50465","ZONE_MANAGER:SET_A",p0,p1,
        2,.2,0,.1,0,En15316Part44StandbyHeatBasis.ManufacturerEvidence,0,"PRODUCT:STANDBY-01",
        aux,new[]{"CHP-PUMP-01"},new[]{"HEAT-PUMP-01"});
    return En15316Part44FrozenChpValidator.Freeze(a);
}
En15316Part44DispatchRequest Step(string gen,double q,double h=1,double standby=0,
    En15316Part44TimeBasis basis=En15316Part44TimeBasis.Hourly,
    string receipt="000",string climate="SITE")
    => new(gen,basis,climate,"M10-8:CTRL-01/"+receipt,"Q_CHW,gen,out:"+receipt,q,h,standby);

var fixture=Path.Combine(AppContext.BaseDirectory,"python_v09_reference.csv");
Check(File.Exists(fixture),"Python v0.9 fixture available");
int cases=0;
foreach(var line in File.ReadLines(fixture))
{
    var c=line.Split(',');
    bool neg=c[0]=="1";var loc=c[1]=="INT"?En15316Part44Location.INT:En15316Part44Location.EXT;
    var aux=c[2]=="0"?En15316Part44AuxiliaryBasis.ExplicitInterpolatedPower:En15316Part44AuxiliaryBasis.MeasuredNetOutputWithStandbyAuxiliary;
    double h=double.Parse(c[3],CultureInfo.InvariantCulture);
    double q=double.Parse(c[4],CultureInfo.InvariantCulture);
    var f=Make(neg,loc,aux,h==1?En15316Part44TimeBasis.Hourly:En15316Part44TimeBasis.Monthly);
    var s=En15316Part44LoadProfileCalculator.Calculate(f,Step("CHP-01",q*h,h,h,f.Authoring.TimeBasis, "ROW-"+cases));
    double D(int i)=>double.Parse(c[i],CultureInfo.InvariantCulture);
    Near(s.ThermalPowerKilowatts,D(5),"Eq1 row"+cases);
    Near(s.ElectricalPowerKilowatts,D(6),"Eq2/3 row"+cases);
    Near(s.ElectricalOutputKilowattHours,D(7),"Eq4 row"+cases);
    Nullable(s.AuxiliaryPowerKilowatts,c[8],"Eq5/6 row"+cases);
    Near(s.AuxiliaryKilowattHours,D(9),"Eq7/7a row"+cases);
    Near(s.LossPowerKilowatts,D(10),"Eq13/14 row"+cases);
    Near(s.LossKilowattHours,D(11),"Eq15 row"+cases);
    Near(s.RecoverableLossKilowattHours,D(12),"Eq16/17 row"+cases);
    Near(s.GenerationInputPowerKilowatts,D(13),"Eq18 row"+cases);
    Near(s.GenerationInputKilowattHours,D(14),"Eq19 row"+cases);
    Nullable(s.ElectricalEfficiency,c[15],"Eq25 row"+cases);
    Nullable(s.ThermalEfficiency,c[16],"Eq26 row"+cases);
    Near(s.EquivalentFullLoadHours,D(17),"Eq27 row"+cases);
    Nullable(s.ExpenditureValue,c[18],"Eq28 row"+cases);
    Nullable(s.PowerToHeatRatio,c[19],"Eq29 row"+cases);
    Near(s.RawChp100Sup0LossKilowatts,D(20),"Eq11 row"+cases);
    Near(s.RawChp100Sup100LossKilowatts,D(21),"Eq12 row"+cases);
    Check(s.Fuel==En15316Part44Fuel.NG && s.StorageId=="TANK-01" && s.ElectricalBusId=="BUS-01","identity row"+cases);
    Check(Math.Abs(s.GenerationInputKilowattHours-s.UsefulHeatKilowattHours-s.ElectricalOutputKilowattHours-s.LossKilowattHours)<1e-8,"closure row"+cases);
    cases++;
}
Check(cases==112,"112 independent Python v0.9 fixture rows");
var frozen=Make();
var a=En15316Part44LoadProfileCalculator.Calculate(frozen,Step("CHP-01",12,receipt:"A"));
var b=En15316Part44LoadProfileCalculator.Calculate(frozen,Step("CHP-01",20,receipt:"B"));
Near(a.ThermalPowerKilowatts,12,"CHP100+Sup0 exact knot");
Near(b.ThermalPowerKilowatts,20,"CHP100+Sup100 exact knot");
Reject(()=>En15316Part44LoadProfileCalculator.Calculate(frozen,Step("CHP-01",21)),"002");

var standby=Make(aux:En15316Part44AuxiliaryBasis.MeasuredNetOutputWithStandbyAuxiliary);
Reject(()=>En15316Part44LoadProfileCalculator.Calculate(standby,Step("CHP-01",8,standby:0)),"005");
var r7a=En15316Part44LoadProfileCalculator.Calculate(standby,Step("CHP-01",8,standby:1));
Near(r7a.AuxiliaryKilowattHours,.1,"Eq7a standby-only auxiliary");
Check(r7a.AuxiliaryPowerKilowatts is null,"Eq7a no invented load-dependent auxiliary power");
var nonzeroStandby=En15316Part44FrozenChpValidator.Freeze(frozen.Authoring with {
    StandbyThermalPowerKilowatts=2,StandbyBasisEvidence="PRODUCT:MEASURED_STANDBY_2KW"});
Reject(()=>En15316Part44LoadProfileCalculator.Calculate(nonzeroStandby,Step("CHP-01",1)),"003");
Reject(()=>En15316Part44LoadProfileCalculator.Calculate(
    Make(basis:En15316Part44TimeBasis.Monthly),Step("CHP-01",4,.5,0,En15316Part44TimeBasis.Monthly)),"004");
var agg=En15316Part44LoadProfileCalculator.Aggregate(new[]{a,b});
Near(agg.GenerationInputKilowattHours,a.GenerationInputKilowattHours+b.GenerationInputKilowattHours,"two-step input sum");
Near(agg.ElectricalOutputKilowattHours,a.ElectricalOutputKilowattHours+b.ElectricalOutputKilowattHours,"two-step electricity sum");
Reject(()=>En15316Part44LoadProfileCalculator.Aggregate(Array.Empty<En15316Part44GenerationStep>()),"A01");
Reject(()=>En15316Part44LoadProfileCalculator.Aggregate(new[]{a,a}),"A03");
var other=En15316Part44LoadProfileCalculator.Calculate(Make(generator:"CHP-02"),Step("CHP-02",8,receipt:"OTHER"));
Reject(()=>En15316Part44LoadProfileCalculator.Aggregate(new[]{a,other}),"A02");
var otherClimate=En15316Part44LoadProfileCalculator.Calculate(frozen,Step("CHP-01",10,receipt:"CLIMATE",climate:"REFERENCE"));
Reject(()=>En15316Part44LoadProfileCalculator.Aggregate(new[]{a,otherClimate}),"A02");
var otherStorage=En15316Part44LoadProfileCalculator.Calculate(
   En15316Part44FrozenChpValidator.Freeze(frozen.Authoring with {PhysicalStorageId="TANK-OTHER"}),
   Step("CHP-01",8,receipt:"STORAGE"));
Reject(()=>En15316Part44LoadProfileCalculator.Aggregate(new[]{a,otherStorage}),"A02");
var inputs=new List<En15316Part44GenerationStep>(8760);
for(int h=0;h<8760;h++)
{
    var q=h%24<6 ? 0 : (h%2==0 ? 6 : 18);
    var s=En15316Part44LoadProfileCalculator.Calculate(frozen,Step("CHP-01",q,receipt:$"H{h:D4}"));
    Check(Math.Abs(s.GenerationInputKilowattHours-s.UsefulHeatKilowattHours-
             s.ElectricalOutputKilowattHours-s.LossKilowattHours)<1e-9,"annual hourly closure "+h);
    inputs.Add(s);
}
var year=En15316Part44LoadProfileCalculator.Aggregate(inputs);
Check(year.Steps==8760 && year.Hours==8760,"complete 8760-hour aggregation");
Near(year.GenerationInputKilowattHours,year.UsefulHeatKilowattHours+
     year.ElectricalOutputKilowattHours+year.LossKilowattHours,"annual energy closure");
Check(year.AuxiliaryKilowattHours>0,"annual auxiliary independently accounted");
Check(year.RecoverableLossKilowattHours>0,"annual recoverable standby loss independently accounted");
Console.WriteLine($"Stage 6D.2 EN15316-4-4 normative numerical CHP: {n}/{n} PASS ({cases} independent Python v0.9 parity cases; 8760 hourly conservation checks)");
