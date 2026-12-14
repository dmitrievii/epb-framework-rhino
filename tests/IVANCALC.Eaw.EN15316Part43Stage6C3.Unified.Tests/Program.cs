using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using U=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056En15316Part43UnifiedRenewables;
using C=IVANCALC.Epb.Core.TechnicalSystems.En15316Part43UnifiedRenewablePhysics;

int n=0;
void Check(bool good,string description){if(!good)throw new Exception("FAIL: "+description);n++;}
void Close(double actual,double expected,string description,double tolerance=1e-9)
{Check(double.IsFinite(actual) && Math.Abs(actual-expected)<=tolerance*Math.Max(1.0,Math.Abs(expected)),description);}
void Reject(Action a,string description)
{try{a();}catch(ArgumentException){Check(true,description);return;}catch(InvalidOperationException){Check(true,description);return;}throw new Exception("NOT REJECTED: "+description);}

var pvintegrated=U.PvTable53(U.PvMounting.IntegratedUnventilated);
var pvroof=U.PvTable53(U.PvMounting.RoofMountedModeratelyVentilated);
var pvfree=U.PvTable53(U.PvMounting.StronglyVentilatedOrFreeStanding);
Close(pvintegrated.PerformanceFactor,.76,"H5056 Table53 integrated");
Close(pvroof.PerformanceFactor,.80,"H5056 Table53 roof");
Close(pvfree.PerformanceFactor,.82,"H5056 Table53 free-standing");
Close(U.EnPvMethod6FreeRearCoefficient().PerformanceFactor,1,"EN Method6 free-rear source distinction");
foreach(var c in new[]{pvintegrated,pvroof,pvfree,U.EnPvMethod6FreeRearCoefficient()})
{
    var unified=U.PvGrossKWh(85,7,c);
    var enPv=En15316Part43Numerical.PvElectricityKWh(85,7,c.PerformanceFactor,1);
    var h=H5056NormativeEquationKernel.PhotovoltaicGrossYield(7,85,1,c.PerformanceFactor);
    Close(unified,enPv,"EN/H5056 PV unified physical equation "+c.Evidence);
    Close(unified,h,"Austrian H5056 PV native branch "+c.Evidence);
}
Check(U.PvTable53(U.PvMounting.StronglyVentilatedOrFreeStanding).PerformanceFactor!=
    U.EnPvMethod6FreeRearCoefficient().PerformanceFactor,"National vs EN free rear discrepancy is explicit");
Close(C.PvGrossElectricityKWh(0,7,.76,1),0,"zero solar PV");
Reject(()=>C.PvGrossElectricityKWh(120,7,1.2,1),"invalid PV factor");
var engineering=C.H5056EngineeringCollectorGrossKWh(6.25,100,.77,1.9,55,15,100);
Close(engineering,6.25*100*.77-6.25*1.9*(55-15)*100/1000,"H5056 engineering solar collector physical gross");
Close(H5056NormativeEquationKernel.SolarCollectorGrossYield(6.25,100,.77,1.9,55,15,100),
    engineering,"H5056 generic solar delegates shared physical equation");
var simple=U.CollectorTable50(U.CollectorKind.Simple);
var selective=U.CollectorTable50(U.CollectorKind.HighSelective);
var vacuum=U.CollectorTable50(U.CollectorKind.VacuumTube);
Close(simple.Eta0,.80,"H5056 Table50 simple eta");
Close(simple.A1Wm2K,4.1,"H5056 Table50 simple a1");
Close(selective.A1Wm2K,3.5,"H5056 Table50 selective a1");
Close(vacuum.Eta0,.77,"H5056 Table50 vacuum eta");
Close(vacuum.A1Wm2K,1.9,"H5056 Table50 vacuum a1");
var gross=C.H5056SimplifiedCollectorGrossKWh(6.25,100,.92,.77,1.9,.14);
Close(gross,6.25*100*.92*(.77-1.9*.14),"H5056 Eqs176-177");
Close(C.H5056SimplifiedCollectorNetToStorageKWh(gross,.95,10),Math.Max(0,gross*.95-10),"H5056 Eq160");
Reject(()=>C.H5056SimplifiedCollectorGrossKWh(6,100,1.01,.77,1.9,.14),"cannot accidentally double-use >1 horizon");
Reject(()=>U.SimplifiedMonthly("SOL1",0,U.CollectorKind.VacuumTube,6.25,100,.92,.14,10,false),"H5056 simplified requires eligibility");
var sm=U.SimplifiedMonthly("SOL1",0,U.CollectorKind.VacuumTube,6.25,100,.92,.14,10,true);
Close(sm.EnergyKWh,Math.Max(0,gross*.95-10),"simplified monthly source has H5056 net to storage");
Check(sm.Boundary==U.EnergyBoundary.CollectorToStorageInlet && !sm.SourceIncludesStorageLoss,"collector inlet before tank loss");
Check(sm.Service=="HEATING_AND_DHW_UNALLOCATED","H5056 simplified must be allocated once by national service rules");
Reject(()=>U.ValidateStorageBoundaryForNativePosting(sm,false,true),"do not omit downstream storage loss");
Reject(()=>U.ValidateStorageBoundaryForNativePosting(sm,true,false),"no anonymous storage owner");
U.ValidateStorageBoundaryForNativePosting(sm,true,true);Check(true,"valid typed collector/storage boundary");

En15316Part43FrozenContract NewMethod2Contract()=>En15316Part43FrozenContractValidator.Freeze(new(
 "SOL1",En15316Part43SourceKind.SolarThermal,En15316Part43Method.SolarThermalMonthly,
 "ROOF1",6.25,"STANDARD:AT-H5056-1:2025/TABLE50/VACUUM-TUBE","MONTHLY:EPW-PLANE",
 "HEAT-OWNER","HEATING","STORAGE-15316-5",Array.Empty<string>(),Array.Empty<string>(),
 "ZONE_MANAGER:TEST"));
var input=new En15316Part43Numerical.SolarMethod2MonthlyInputs(NewMethod2Contract(),800,800,6.25,350,260,0,
 4,20,65,16,55,5,1,.92,.94,.78,270,.95,1,-.13,-.04,.02,.002,-.0001,720,45,140,.8,.1);
var seeded=U.BindH5056CollectorToEnMethod2(input,U.CollectorKind.VacuumTube,.01,5);
Close(seeded.CollectorEta0,.77,"H5056 Table50 -> EN method2 eta0");
Close(seeded.CollectorLoopHeatLossWPerM2K,1.9+.4+5/6.25,"EN method2 34 uses 5056 a1 plus independently supplied a2/pipe");
Check(seeded.CorrectionFactor==input.CorrectionFactor && seeded.CollectorIam==input.CollectorIam &&
 seeded.CollectorLoopEfficiency==input.CollectorLoopEfficiency,"independent F-chart/IAM/HEX remain independent");
Reject(()=>U.BindH5056CollectorToEnMethod2(input,U.CollectorKind.VacuumTube,-.1,5),"a2 must be explicit valid input");
var en=En15316Part43Numerical.CalculateSolarMethod2(seeded);
var detailed=U.FromEnMethod2(en,0,"STANDARD:EN15316-4-3:2017/METHOD2;STANDARD:AT-H5056/TABLE50", "HEATING");
Close(detailed.EnergyKWh,en.SolarUsefulHeatKWh,"detailed useful solar after storage");
Check(detailed.Service=="HEATING","Method2 already service owned");
Reject(()=>U.FromEnMethod2(en,0,"STANDARD:EN15316-4-3:2017/METHOD2","HEATING_AND_DHW"),"unallocated combined Method2 service rejected");
Check(detailed.Boundary==U.EnergyBoundary.UsefulSolarHeatAfterStorage && detailed.SourceIncludesStorageLoss,"EN method2 storage is included");
Reject(()=>U.ValidateStorageBoundaryForNativePosting(detailed,true,true),"double storage loss prevented");
U.ValidateStorageBoundaryForNativePosting(detailed,false,true);Check(true,"EN method2 no duplicate storage losses");
Reject(()=>U.ValidateExclusiveMonths(new[]{sm,detailed}),"cannot sum two methods for one device/month");
Check(U.ValidateExclusiveMonths(new[]{sm,detailed with{MonthIndex=1}}).Count==2,"different month can use one method per month");
var pvm=U.FromPvMonth("PV1",0,U.RenewableMethod.En15316Part43Pv5,85,7,pvintegrated);
Close(pvm.EnergyKWh,85*7*.76,"monthly PV common kernel");
Check(pvm.Service=="BUILDING_ELECTRICITY","PV building bus ownership");
var hourlyIrradiances = Enumerable.Repeat(85d/720d,720).ToArray();
Close(hourlyIrradiances.Sum(x=>C.PvGrossElectricityKWh(x,7,.76,1)),pvm.EnergyKWh,
    "PV hourly-to-monthly exact algebraic identity with same factor");
Reject(()=>U.ValidateStorageBoundaryForNativePosting(pvm,false,true),"PV never to thermal storage");
Reject(()=>U.ValidateExclusiveMonths(new[]{pvm,pvm with{Method=U.RenewableMethod.En15316Part43Pv6}}),"cannot double count PV methods");
Reject(()=>U.FromPvMonth("PV1",0,U.RenewableMethod.En15316Part43Method2,85,7,pvintegrated),"bad PV method rejected");
var hourly2025 = Enumerable.Repeat(0.2,8760).ToArray();
var pvMonths=U.AggregatePvMethod6Hours("PV_ANNUAL",2025,hourly2025,7,pvintegrated);
Close(pvMonths.Sum(x=>x.EnergyKWh),8760*.2*7*.76,"PV 8760 hourly exact annual sum");
Close(pvMonths[1].EnergyKWh,28*24*.2*7*.76,"PV February 28 days");
var hourly2024 = Enumerable.Repeat(.2,8784).ToArray();
var pvLeap=U.AggregatePvMethod6Hours("PV_ANNUAL",2024,hourly2024,7,pvintegrated);
Close(pvLeap[1].EnergyKWh,29*24*.2*7*.76,"PV February 29 days");
Reject(()=>U.AggregatePvMethod6Hours("PV_ANNUAL",2024,hourly2025,7,pvintegrated),"reject incomplete leap year");
var r3 = new En15316Part43HourlySolar.Result("SOL_H",Array.Empty<En15316Part43HourlySolar.Pass>(),
 .25,.3,.3,.25,.05,.02,.01,.24,30,32,"NO_H5056_POSTING");
var solarHourly=U.AggregateSolarMethod3Hours("SOL_H",2025,Enumerable.Repeat(r3,8760).ToArray(),
 "STANDARD:EN15316-5:2017/REAL-STORAGE-OWNER");
Close(solarHourly.Sum(x=>x.EnergyKWh),8760*.24,"Method3 monthly aggregation accepted-to-storage heat");
Check(solarHourly.All(x=>x.Boundary==U.EnergyBoundary.CollectorToStorageInlet),"Method3 hourly does not fake useful heat");
Reject(()=>U.AggregateSolarMethod3Hours("SOL_H",2025,Enumerable.Repeat(r3,8760).ToArray(),""),"Method3 requires storage evidence");
Reject(()=>U.AggregateSolarMethod3Hours("OTHER",2025,Enumerable.Repeat(r3,8760).ToArray(),"STORAGE:VALID"),"Method3 rejects mixed collector device identity");
Console.WriteLine($"STAGE6C3 UNIFIED ENERGY PHYSICS PASS={n}");
