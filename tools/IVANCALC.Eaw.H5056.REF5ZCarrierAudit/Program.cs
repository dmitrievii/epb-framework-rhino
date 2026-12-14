using System.Text.Json;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using C = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056ChpCombinedDiagnostic;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
// Diagnostic only. No official HEB values or AP results are read by this executable.
var rows = new List<object>(); var checks = new List<object>();
void Check(string id, int month, string name, bool pass) { checks.Add(new {id,month,name,pass}); if(!pass) throw new Exception($"{id} {month} {name}"); }
bool Near(double a,double b) => Math.Abs(a-b)<1e-8;
var full=C.Table68(C.Technology.FuelCell,false,1.2); var mod=C.Table68(C.Technology.FuelCell,true,1.2);
var boiler=K.Eq325To327BoilerDefaults(24,89,1,84,1,1.8,0);
const double bf=153.6, pH=.0556736;
// No storage: pipe-temperature analogy is explicit, not an accepted Eq296 replacement.
var dhwTemp=23+37*(1-Math.Exp(-bf/1550));
foreach(var path in args.Skip(1)) {
 using var doc=JsonDocument.Parse(File.ReadAllText(path));
 foreach(var item in doc.RootElement.EnumerateArray()) {
  var id=item.GetProperty("id").GetString()!; var d=item.GetProperty("data"); var mode=d.GetProperty("mode").GetString()!; id+="/"+mode;
  var months=d.GetProperty("months").EnumerateArray().Select(m=> {
   var b=m.GetProperty("balance"); var c=m.GetProperty("circuit"); int i=m.GetProperty("month").GetInt32(), days=c.GetProperty("calendarDays").GetInt32();
   double h=b.GetProperty("requiredHeating").GetDouble(), w=b.GetProperty("requiredDhw").GetDouble(), q=h+w; double chp=Math.Min(q,1.2*(days*24.0)), share=q==0?0:h/q; double hh=chp*share, hw=chp-hh; if(hh+hw>1.2*(days*24.0)) hw=Math.BitDecrement(hw);
   return new {i,days,hd=b.GetProperty("heatingDays").GetInt32(),h,w,chp,hh,hw,bh=h-hh,bw=w-hw,mean=c.GetProperty("meanHeatingCircuitTemperatureCelsius").GetDouble(),household=d.GetProperty("household")[i-1].GetDouble()};
  }).ToArray();
  double annualBh=months.Sum(m=>m.bh), annualDays=months.Sum(m=>m.hd);
  var receipts=new List<C.Result>();
  foreach(var m in months) {
   var r=new C.Request(id,2025,m.i,m.hh,m.hw,m.days,m.hd,m.mean,dhwTemp,20,1.18,0,true,"Hydrogen");
   var blocked=C.Calculate(r,mod); Check(id,m.i,"missing half rating stays blocked",m.chp==0||blocked.Finding.Contains("50%-load"));
   var strict=C.Calculate(r with {BivalentFullRuntime=true},full); Check(id,m.i,"Eq293 mismatch blocked",Near(m.chp,1.2*m.days*24)||strict.RuntimeHours is null);
   var x=C.Calculate(r,full); receipts.Add(x); double h2=x.PhysicalFuelHhvKWh!.Value, el=x.PhysicalElectricityKWh!.Value, loss=x.PhysicalLossHhvKWh!.Value, rt=x.RuntimeHours!.Value;
   double bq=m.bh+m.bw, hours=m.days*24, brt=bq/24, bshare=bq==0?0:m.bw/bq;
   Check(id,m.i,"backup capacity",bq<=24*hours+1e-8);
   var temp=K.Eq114CombinedBoilerMeanTemperature(m.mean,dhwTemp,bshare);
   var standby=K.Eq82Or83StandbyLossFraction(boiler.QbbPb,temp,20);
   var bl=K.Eq87Or88ModulatingBoilerLoss(24,hours,bq/(24*hours),1.11,boiler.Eta100,boiler.Eta30,standby);
   var cycling=.6*(K.Eq92HeatingCyclingLoss(.25,.5,K.Table35HeatingCyclingFactor(bf,0),m.hd,annualDays,annualBh)+K.Eq52DhwCyclingLoss(.25,.5,K.Table19DhwCyclingFactor(bf,0),m.bw));
   var gas=bq+bl+cycling; var aux=.12*1.5*brt+pH*(rt+brt); // conditional common pump; FC auxiliary and ventilation not known, excluded
   var a=H5050OnSiteElectricitySemantics.AllocateMonth(m.household+aux,el,0); var grid=m.household+aux-a.DirectUseKilowattHours;
   Check(id,m.i,"heat H",Near(m.h,m.hh+m.bh)); Check(id,m.i,"heat TW",Near(m.w,m.hw+m.bw)); Check(id,m.i,"H2 physical HHV",Near(h2,m.chp+el+loss)); Check(id,m.i,"H2 literal",Near(x.LiteralDerivedFuelKWh!.Value,m.chp+x.LiteralLossKWh!.Value+x.LiteralElectricNonnegativeKWh!.Value));
   Check(id,m.i,"gas",Near(gas,bq+bl+cycling)); Check(id,m.i,"CHP fuel service allocation",Near(h2,x.ServiceAllocation!.HeatingFuelKWh+x.ServiceAllocation.DhwFuelKWh+x.ServiceAllocation.UnallocatedFuelKWh)); Check(id,m.i,"CHP electrical service allocation",Near(el,x.ServiceAllocation.HeatingElectricityKWh+x.ServiceAllocation.DhwElectricityKWh)); Check(id,m.i,"gross electricity",Near(el,a.DirectUseKilowattHours+a.ExportKilowattHours)); Check(id,m.i,"electric load",Near(m.household+aux,grid+a.DirectUseKilowattHours)); Check(id,m.i,"nonnegative",new[]{gas,h2,el,loss,aux,grid,m.bh,m.bw}.All(v=>v>=-1e-9)); Check(id,m.i,"not statutory",!x.StatutoryAdmitted&&!blocked.StatutoryAdmitted);
   rows.Add(new {id,month=m.i,requiredH=m.h,requiredTW=m.w,chpH=m.hh,chpTW=m.hw,backupH=m.bh,backupTW=m.bw,h2Physical=h2,h2Literal=x.LiteralDerivedFuelKWh,physicalLoss=loss,literalLoss=x.LiteralLossKWh,gas,boilerLoss=bl,cycling,aux,household=m.household,grossElectric=el,selfUse=a.DirectUseKilowattHours,export=a.ExportKilowattHours,grid,chpRuntime=rt,boilerRuntime=brt,physicalGrossHeatingOnly=h2+gas+aux,literalGrossHeatingOnly=x.LiteralDerivedFuelKWh+gas+aux,blocked=blocked.Finding,eq293=strict.Finding,statutoryAdmitted=false});
  }
  Check(id,0,"one receipt per generator/month",Near(C.SumGrossElectricity(receipts),receipts.Sum(x=>x.PhysicalElectricityKWh!.Value)));
  bool duplicate=false;try { C.SumGrossElectricity(new[]{receipts[0],receipts[0]}); } catch(InvalidOperationException){duplicate=true;} Check(id,0,"duplicate rejected",duplicate);
 }
}
var sample=new C.Request("sample",2025,1,100,0,31,31,40,40,20,1.18,0,false,"Hydrogen");
var witness=C.Calculate(sample,full); Check("synthetic",0,"capacity reject",!C.Calculate(sample with {HeatingKWh=10000},full).CapacityAdequate); Check("synthetic",0,"mixed export not invented",!H5050OnSiteElectricitySemantics.AllocateMonth(10,20,30).ComponentExportAttributionSourceClosed); Check("synthetic",0,"zero heat",Near(C.Calculate(sample with {HeatingKWh=0},full).PhysicalElectricityKWh!.Value,0));
File.WriteAllText(args[0],JsonSerializer.Serialize(new{rows,checks,full,mod,witness,dhwTemp},new JsonSerializerOptions{WriteIndented=true})); Console.WriteLine($"PASS {checks.Count} checks, {rows.Count} conditional months; statutory admissions 0");
