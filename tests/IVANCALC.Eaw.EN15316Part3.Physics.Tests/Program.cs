using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Runtime;
using P=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part3PhysicalRuntime;

int passed=0;
void Test(string name,Action run) { run(); Console.WriteLine("PASS " + name);passed++; }
void Near(double a,double b,double tol=1e-9) {if(!double.IsFinite(a)||Math.Abs(a-b)>tol*Math.Max(1d,Math.Abs(a)+Math.Abs(b)))throw new Exception($"expected {b:R}; got {a:R}");}
void Throws(Action run) {try{run();}catch(InvalidOperationException){return;}throw new Exception("expected validation failure");}
P.PipeSection S(string id,P.Service service,double water,double ambient,bool conditioned=true,double psi=1,double length=10,double eq=0,double t=1) =>
 new(id,"Z1",service,psi,length,eq,water,ambient,t,conditioned,"MODEL:unit-test");
P.PumpDevice Pump(string id,double flow=3.6,double head=10,double power=20,double hours=1)=>
 new(id,flow,head,power,hours,"MEASURED:unit-test");
P.PumpHeatFractions Split(double water=0.5,double zone=0.25,double external=0.25)=>
 new(water,zone,external,"MEASURED:unit-test");

Test("EN3-3 Eq3 physical concentric resistance",()=>{
 double v=P.InsulatedPipePsiWattsPerMetreKelvin(.02,.06,.04,8);
 Near(v,1/(Math.Log(3)/(2*Math.PI*.04)+1/(Math.PI*.06*8))); });
Test("EN3-3 Eq3 zero-insulation limit",()=>Near(P.InsulatedPipePsiWattsPerMetreKelvin(.02,.02,.04,8),Math.PI*.02*8));
Test("EN3-3 Eq3 disallow reversed diameters",()=>Throws(()=>P.InsulatedPipePsiWattsPerMetreKelvin(.03,.02,.04,8)));
Test("EN3-3 Eq5 bare thermal resistance",()=>Near(P.BarePipePsiWattsPerMetreKelvin(.019,.022,380,14),1/(Math.Log(.022/.019)/(2*Math.PI*380)+1/(Math.PI*.022*14))));
Test("EN3-3 Eq5 source worked example hidden outer h=14",()=>Near(P.BarePipePsiWattsPerMetreKelvin(.019,.022,380,14),.9671,.002));
Test("EN3-3 Eq7 heating signed water→zone",()=>{
 var x=P.EvaluatePipes(new[]{S("H",P.Service.Heating,50,20)});
 Near(x.HeatWaterToAmbientKwh,.3);Near(x.HeatWaterToConditionedZoneKwh,.3);Near(x.FirstLawResidualKwh,0);});
Test("EN3-3 Eq7 cooling sign not abs",()=>{
 var x=P.EvaluatePipes(new[]{S("C",P.Service.Cooling,7,25)});
 Near(x.HeatWaterToAmbientKwh,-.18);Near(x.HeatWaterToConditionedZoneKwh,-.18);Near(x.CoolingPenaltyInZoneKwh,.18);});
Test("EN3-3 Eq7 service has no sign erasure",()=>{
 var x=P.EvaluatePipes(new[]{S("H",P.Service.Heating,10,20)});
 Near(x.HeatWaterToAmbientKwh,-.1);Near(x.CoolingPenaltyInZoneKwh,0);});
Test("EN3-3 Eq7 external heat cannot be recovered inside",()=>{
 var x=P.EvaluatePipes(new[]{S("OUT",P.Service.Heating,50,20,false)});
 Near(x.HeatWaterToAmbientKwh,.3);Near(x.HeatWaterToConditionedZoneKwh,0);Near(x.HeatWaterToExternalKwh,.3);});
Test("EN3-3 Eq7 equivalent pipe length included",()=>{
 var x=P.EvaluatePipes(new[]{S("E",P.Service.Heating,50,20,true,1,10,5,2)});
 Near(x.HeatWaterToAmbientKwh,.9);});
Test("EN3-3 Eq7 zero-hours",()=>Near(P.EvaluatePipes(new[]{S("I",P.Service.Heating,50,20,true,1,10,0,0)}).HeatWaterToAmbientKwh,0));
Test("EN3-3 mixed inside/outside energy conservation",()=>{
 var x=P.EvaluatePipes(new[]{S("1",P.Service.Heating,50,20,true),S("2",P.Service.Heating,50,20,false)});
 Near(x.HeatWaterToAmbientKwh,.6);Near(x.HeatWaterToConditionedZoneKwh,.3);Near(x.HeatWaterToExternalKwh,.3);});
Test("EN3-3 duplicate section rejected",()=>Throws(()=>P.EvaluatePipes(new[]{S("x",P.Service.Heating,50,20),S("x",P.Service.Heating,50,20)})));
Test("EN3-3 unsourced section rejected",()=>Throws(()=>P.EvaluatePipes(new[]{S("x",P.Service.Heating,50,20) with{Provenance=""}})));
Test("EN3-3 transients Eq12 exact exponential",()=>{
 double c=10*0.001163+1*.000106;
 double r=P.CoolPipeAfterHours(60,20,1,10,1,10,.001163,1,.000106);
 Near(r,20+40*Math.Exp(-.01/c));});
Test("EN3-3 Eq12 initial=ambient no 0/0",()=>Near(P.CoolPipeAfterHours(20,20,1,10,1,10,.001163,1,.000106),20));
Test("EN3-3 Eq12 water and pipe heat capacity input scaled explicitly",()=>{
 var a=P.CoolPipeAfterHours(60,20,1,10,1,10,.001163,1,.000106);
 var b=P.CoolPipeAfterHours(60,20,1,10,1,10,1.163,1,.106);
 if(!(a<b&&a>20))throw new Exception("expected strong unit-scale sensitivity");});
Test("EN3-3 Eq12 no thermal capacitance fail closed",()=>Throws(()=>P.CoolPipeAfterHours(50,20,1,10,1,0,0,0,0)));
Test("EN3-3 Eq12 zero heat transfer no capacitance allowed",()=>Near(P.CoolPipeAfterHours(50,20,0,10,1,0,0,0,0),50));
Test("EN3-3 Eq8-9 open-stub in kWh not Wh",()=>{
 double q=P.DhwOpenStubHeatKwh(.005,1,990,.001163,60,36.42,1);
 Near(q,.005*990*.001163*(60-36.42));if(q>=1)throw new Exception("unit factor 1000 regression");});
Test("EN3-3 Eq8-9 zero tapping zero loss",()=>Near(P.DhwOpenStubHeatKwh(.01,0,990,.001163,60,20,1),0));
Test("EN3-3 pump hydraulic conversion kPa m3/h to kWh",()=>{
 var x=P.EvaluatePump(Pump("P"),Split());Near(x.HydraulicEnergyKwh,.01);Near(x.ElectricalEnergyKwh,.02);
 Near(x.ToWaterKwh,.01);Near(x.ToConditionedZoneKwh,.005);Near(x.ToExternalKwh,.005);Near(x.FirstLawResidualKwh,0);});
Test("EN3-3 pump hydraulic > electric impossible",()=>Throws(()=>P.EvaluatePump(Pump("P",3.6,10,9),Split())));
Test("EN3-3 incomplete heat fractions fail closed",()=>Throws(()=>P.EvaluatePump(Pump("P"),Split(.5,.2,.2))));
Test("EN3-3 hydraulic heat to water cannot vanish",()=>Throws(()=>P.EvaluatePump(Pump("P"),Split(.4,.3,.3))));
Test("EN3-3 pump electricity exact once across zones",()=>{
 var a=P.EvaluateUniquePumps(new[]{(Pump("P"),Split()),(Pump("Q"),Split())});
 Near(a.Sum(x=>x.ElectricalEnergyKwh),.04);});
Test("EN3-3 duplicate device id across zones rejected",()=>Throws(()=>P.EvaluateUniquePumps(new[]{(Pump("P"),Split()),(Pump("P"),Split())})));
Test("EN3-3 no invented pumping when stopped",()=>{
 var x=P.EvaluatePump(Pump("P",0,0,0,0),Split());Near(x.ElectricalEnergyKwh,0);Near(x.HydraulicEnergyKwh,0);});
Console.WriteLine($"TOTAL {passed}/{passed} PASS");
