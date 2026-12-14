using System.Text.Json;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
int checks=0;
void Check(bool x,string name){if(!x)throw new Exception(name);checks++;}
void Near(double x,double y,string name){Check(Math.Abs(x-y)<=1e-9*Math.Max(1,Math.Abs(y)),name);}
void Reject(Action a,string name){try{a();}catch(ArgumentException){checks++;return;}catch(InvalidOperationException){checks++;return;}throw new Exception(name);}
var receipts=new List<D.Result>();
foreach(var technology in Enum.GetValues<D.Technology>())foreach(var mod in new[]{false,true})foreach(var p in new[]{1.2,10.0,100.0}){
 var rating=D.Table68(technology,mod,p);
 Near(rating.Full.OverallEfficiency,rating.Full.ElectricalEfficiency+rating.Full.ThermalEfficiency,"eta identity");
 Check((rating.Half!=null)==(mod&&(technology is D.Technology.Otto or D.Technology.Diesel)),"half point availability");
 foreach(var m in Enumerable.Range(1,12))foreach(var load in new[]{0.0,.1,.499999,.5,.500001,.75,1.0,1.01}){
 int days=DateTime.DaysInMonth(2024,m); double q=p*days*24*load;
 double h=q*.75,w=q-h;
 var input=new D.Request($"{technology}-{mod}-{p}",2024,m,h,w,days-2,days,45,60,20,1.11,.02,true,"synthetic-LHV");
 var r=D.Calculate(input,rating);receipts.Add(r);
 Check(!r.StatutoryAdmitted,"never post");Near(r.RequestedKWh,q,"request retention");Near(r.AvailableHours,days*24,"combined max days");
 if(load>1){Check(!r.CapacityAdequate&&r.PhysicalFuelHhvKWh==null,"overload HOLD");continue;}
 if(p*rating.Full.ElectricalEfficiency/rating.Full.ThermalEfficiency>50+1e-10){Check(r.CapacityAdequate&&r.PhysicalFuelHhvKWh==null&&r.Finding.StartsWith("SCOPE"),"section 15 scope HOLD");continue;}
 if(mod&&rating.Half==null&&q>0){Check(r.CapacityAdequate&&r.PhysicalElectricityKWh==null,"missing 50 percent point HOLD");continue;}
 Check(r.CapacityAdequate&&r.PhysicalFuelHhvKWh.HasValue,"candidate available");
 var fuel=r.PhysicalFuelHhvKWh!.Value;var el=r.PhysicalElectricityKWh!.Value;var loss=r.PhysicalLossHhvKWh!.Value;var a=r.ServiceAllocation!;
 Near(fuel,q+el+loss,"physical closure");Check(loss>=0&&el>=0,"nonnegative carrier quantities");
 Near(fuel,a.HeatingFuelKWh+a.DhwFuelKWh+a.UnallocatedFuelKWh,"fuel allocation");Near(el,a.HeatingElectricityKWh+a.DhwElectricityKWh,"gross credit once");Near(r.ExternalAuxiliaryKWh!.Value,a.HeatingAuxKWh+a.DhwAuxKWh+a.UnallocatedAuxKWh,"auxiliary attribution");
 Check(r.RuntimeHours<=r.AvailableHours+1e-9,"runtime capacity");
 if(q==0){Near(el,0,"zero heat zero electricity");Near(fuel,r.StandbyFuelHhvKWh!.Value,"zero heat warm standby");Near(a.UnallocatedFuelKWh,fuel,"no fictitious service allocation");}
 if(mod&&load==.5){Check(r.LiteralElectricRawKWh<0&&r.LiteralElectricNonnegativeKWh==0&&el>0,"literal midpoint conflict");}
 if(load==1){Near(r.LiteralElectricNonnegativeKWh!.Value,el,"full load endpoint");Near(r.RuntimeHours!.Value,r.AvailableHours,"full runtime");}
 }}
var baseR=new D.Request("FC",2025,1,75,25,31,31,45,60,20,1.11,.02,true,"Hydrogen");
var fc=D.Table68(D.Technology.FuelCell,false,1.2);
var x=D.Calculate(baseR,fc);var legacy=H5056ChpSourceSemantics.CalculateNonModulatingCombinedMonth(100,1.2,31,fc.Full,1.11,x.StandbyFactor!.Value);
Near(x.LiteralLossKWh!.Value,legacy.GenerationLossKilowattHours,"legacy literal Eq285 parity");Near(x.LiteralElectricNonnegativeKWh!.Value,legacy.ElectricalGenerationKilowattHours,"legacy Eq306 parity");
var off=D.Calculate(baseR with {HeatingKWh=0,DhwKWh=0,StandbyEnabled=false},fc);Near(off.PhysicalFuelHhvKWh!.Value,0,"off no fuel");
var dhw=D.Calculate(baseR with {HeatingKWh=0,DhwKWh=100},fc);Near(dhw.ServiceAllocation!.HeatingFuelKWh,0,"DHW only");
var heating=D.Calculate(baseR with {HeatingKWh=100,DhwKWh=0},fc);Near(heating.ServiceAllocation!.DhwFuelKWh,0,"heating only");
Near(D.SumGrossElectricity(new[]{x,dhw with{Input=dhw.Input with{Month=2}}}),x.PhysicalElectricityKWh!.Value+dhw.PhysicalElectricityKWh!.Value,"unique aggregate");
Reject(()=>D.SumGrossElectricity(new[]{x,x}),"duplicate receipt");Reject(()=>D.SumGrossElectricity(new[]{D.Calculate(baseR,D.Table68(D.Technology.FuelCell,true,1.2))}),"held aggregate");
Reject(()=>D.Calculate(baseR with{UsageDays=32},fc),"calendar guard");Reject(()=>D.Calculate(baseR with{HeatingKWh=-1},fc),"negative demand");Reject(()=>D.Calculate(baseR with{HigherToLowerRatio=.9},fc),"fuel basis guard");Reject(()=>D.Calculate(baseR with{ExternalAuxiliaryKW=double.NaN},fc),"nonfinite aux");
var custom=fc with{Modulating=true,Half=new H5056ChpEfficiencyPoint(.78,.28,.5),Evidence="synthetic explicit half rating"};
var customR=D.Calculate(baseR,custom);Check(customR.PhysicalFuelHhvKWh.HasValue,"explicit part load permitted diagnostic");
Near(D.DefaultCombinedNominalKW(10,4,true,false),14,"Eq288");Near(D.DefaultCombinedNominalKW(10,4,false,false),10,"Eq289");Near(D.DefaultCombinedNominalKW(10,4,true,true),2.8,"Eq290");Near(D.DefaultCombinedNominalKW(10,4,false,true),2,"Eq291");
var bivalentHold=D.Calculate(baseR with{BivalentFullRuntime=true},fc);Check(bivalentHold.PhysicalFuelHhvKWh==null&&bivalentHold.Finding.Contains("Eq293"),"bivalent full-runtime conflict");
var bivalentFull=D.Calculate(baseR with{BivalentFullRuntime=true,HeatingKWh=fc.NominalKW*744,DhwKWh=0},fc);Near(bivalentFull.RuntimeHours!.Value,744,"Eq293 consistent full heat allocation");
var scope=D.Calculate(baseR,D.Table68(D.Technology.FuelCell,false,100));Check(scope.PhysicalFuelHhvKWh==null&&scope.Finding.StartsWith("SCOPE"),"50 kW electrical limit");
File.WriteAllText(args[0],JsonSerializer.Serialize(new{checks,receipts,discriminators=new{x,off,dhw,heating,customR,bivalentHold,bivalentFull,scope}},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS {checks} assertions; {receipts.Count} month-scenarios");
