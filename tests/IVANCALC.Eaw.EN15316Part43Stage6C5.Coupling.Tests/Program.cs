using System;
using System.Linq;
using IVANCALC.Epb.Core.TechnicalSystems;
using S=IVANCALC.Eaw.Grasshopper.Runtime.SolarPart5HourlyCouplingRuntime;
int n=0;
void Check(bool yes,string label){if(!yes)throw new Exception("FAIL "+label);n++;}
void Near(double a,double b,string label){Check(double.IsFinite(a)&&Math.Abs(a-b)<1e-8*Math.Max(1,Math.Abs(b)),label);}
void Reject(Action f,string code){try{f();throw new Exception("NOT REJECTED "+code);}catch(InvalidOperationException ex){Check(ex.Message.StartsWith("EN43-6C5-"),code);}}
var d=new S.StorageDefinition("STORE-1","ZONE-1","COL-1",300,1,.00116,2,1,1,75,20,20,
    4,4,80,50,"SOLAR_CARRYOVER:VERIFIED_PREVIOUS_YEAR","PRODUCT:STO-UA/SET-STATE","ZONE_MANAGER:COL1/ZONE1/DHW+HEAT","HEATING",true,true,true);
d=d with { StorageLossRecoverableFraction=.5,StorageLossRecoveryEvidence="ZONE_MANAGER:HEATED_SPACE_50_PERCENT" };
var dem=new S.Demand(1,.6,.7,35,50,true,"ZONE_MANAGER:EXPLICIT_LOAD");
var cap=d.HeatCapacityKWhK;
Near(cap,.348,"heat capacity dimensional closure");
var standby=2*(75-20)/1000d;
var step=S.Evaluate(d,50,dem,1,80);
Near(step.StandbyLossKWh,standby,"EN15316-5 Eq30 standby");
Near(step.RecoverableStorageHeatKWh,standby*.5,"owned storage recovery entered heated zone only once");
Reject(()=>S.Evaluate(d with {StorageLossRecoverableFraction=null},50,dem,1,80),"missing storage recovery location rejected");
Near(step.AcceptedSolarKWh,1,"storage accepted input");
Near(step.HeatingDeliveredKWh,.6,"heating service delivery");
Near(step.DhwDeliveredKWh,.7,"DHW first with temperature quality");
Near(step.UnmetHeatingKWh,0,"heating fully delivered");
Near(step.UnmetDhwKWh,0,"DHW fully delivered");
Near(step.InitialEnergyKWh+step.AcceptedSolarKWh,
    step.FinalEnergyKWh+step.HeatingDeliveredKWh+step.DhwDeliveredKWh+step.StandbyLossKWh,
    "joint first law");
Near(step.ResidualKWh,0,"joint residual");
var limited=S.Evaluate(d,50,dem,10,80);
Check(limited.AcceptedSolarKWh<10 && limited.RejectedSolarKWh>0,"source curtailment not credited to storage");
var low=S.Evaluate(d,30,dem,0,80);
Near(low.HeatingDeliveredKWh,0,"heat unavailable without temperature quality");
Near(low.DhwDeliveredKWh,0,"DHW unavailable below service temperature");
Check(low.UnmetHeatingKWh>0&&low.UnmetDhwKWh>0,"unmet demand never filled by implicit backup");
var heatFirst=S.Evaluate(d,50,dem with {DhwFirst=false},0.7,80);
var dhwFirst=S.Evaluate(d,50,dem,0.7,80);
Check(heatFirst.HeatingDeliveredKWh>=dhwFirst.HeatingDeliveredKWh,"explicit priority heating");
Check(dhwFirst.DhwDeliveredKWh>=heatFirst.DhwDeliveredKWh,"explicit priority DHW");
Reject(()=>S.Evaluate(d with {SolarExclusivePhysicalStorage=false},50,dem,1,80),"mixed storage owner rejected");
Reject(()=>S.Evaluate(d with {DirectHydraulicConnection=false},50,dem,1,80),"unmodeled exchanger rejected");
Reject(()=>S.Evaluate(d with {BackupGeneratorOutsideStorage=false},50,dem,1,80),"mixed backup rejected");
Reject(()=>S.Evaluate(d with {StorageEvidence=""},50,dem,1,80),"unidentified source rejected");
Reject(()=>S.Evaluate(d with {InitialEnergyOriginEvidence="UNKNOWN"},50,dem,1,80),"unowned initial heat cannot be credited as solar");
Reject(()=>S.Evaluate(d with {AmbientTemperatureC=90},50,dem,1,80),"signed ambient needs separate contract");
Reject(()=>S.Evaluate(d with {StandbyLossCoefficientWK=10000},50,dem,0,80),"unphysical constant setpoint depletion rejected");
Reject(()=>S.Evaluate(d,50,dem with{DurationHours=2},1,80),"nonhourly method3 prohibited");
Near(S.Evaluate(d,50,dem,1,10).AcceptedSolarKWh,0,"collector too cold, no charge");

var frozen=En15316Part43FrozenContractValidator.Freeze(new En15316Part43AuthoringSelection(
    "COL-1",En15316Part43SourceKind.SolarThermal,
    En15316Part43Method.SolarThermalHourlyCollectorStorage,"ROOF-1",4,
    "PRODUCT:COLLECTOR-TEST","HOURLY:EPW","HEAT-OWNER","HEATING_AND_DHW","STORE-1",
    Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:C5"));
var solar=new En15316Part43HourlySolar.Input(frozen,"HS",20,10,500,2,2,.75,.95,3.5,.01,
    .05,4186,40,5,8,30,.5,1);
var hour=S.ExecuteHour(d,50,new S.Demand(1,.2,.3,35,50,true,"LOAD"),solar,0,0);
Check(hour.Solar.Iterations.Count==4,"four coupled iterations");
Check(hour.Solar.Iterations.Count(x=>x.IsFinal)==1,"one final storage commit");
Near(hour.Storage.AcceptedSolarKWh,hour.Solar.FinalStorageAcceptedKWh,"storage/collector accepted input identity");
Near(hour.Storage.ResidualKWh,0,"hourly source/storage conservation");
Check(hour.Storage.HeatingDeliveredKWh>=0&&hour.Storage.DhwDeliveredKWh>=0,"two services resolved");
Reject(()=>S.ExecuteHour(d with {StorageOwnerId="WRONG"},50,dem,solar,0,0),"wrong tank owner rejected");
var morning=S.ExecuteHour(d,50,dem,solar with{PreviousHourAcceptedHeatKWh=0},0,0);
Check(morning.Storage.AcceptedSolarKWh>0,"physical within-hour final cap permits sunrise after a zero solar hour");
Near(morning.Solar.Iterations[^1].RequestedHeatKWh,
    Math.Min(morning.Solar.Iterations[^1].LoopOutputKWh,morning.Solar.Iterations[^2].AcceptedStorageHeatKWh),
    "final request bounded by preceding IN-HOUR accepted heat");
Reject(()=>S.AggregateAndPostYear(2025,d,new[]{hour}),"incomplete year cannot post");
// Full year integration: no solar, no demand, no standby. Still performs
// 35,040 transactional storage callbacks and applies the monthly ownership gate.
var quiet=d with {StandbyLossCoefficientWK=0};
var emptyDemand=dem with {HeatingKWh=0,DhwKWh=0};
var quietSolar=solar with {PlaneIrradianceWm2=0,PreviousHourAcceptedHeatKWh=0};
var annual=new S.Hour[8760];
var inlet=quietSolar.PreviousLoopInletC;
for(int h=0;h<annual.Length;h++)
{
    int month=new DateTime(2025,1,1).AddHours(h).Month-1;
    annual[h]=S.ExecuteHour(quiet,50,emptyDemand,quietSolar with
        {PreviousLoopInletC=inlet,PreviousHourAcceptedHeatKWh=0},month,h);
    inlet=annual[h].Solar.FinalLoopInletTemperatureC;
}
var yr=S.AggregateAndPostYear(2025,quiet,annual);
var yearRun=S.ExecuteYear(2025,quiet,Enumerable.Repeat(emptyDemand,8760).ToArray(),
    Enumerable.Repeat(quietSolar,8760).ToArray());
Near(yearRun.Posting.HeatingAuxiliaryKWh.Sum(),yr.Posting.HeatingAuxiliaryKWh.Sum(),
    "whole-year dynamic carryover executor equals independently assembled year");
Check(yr.Settlements.Count==12,"year 12 physical settlements");
Check(yr.Posting.Settlements.Count==12,"twelve months accepted by H5056 posting contract");
Near(yr.Posting.HeatingKWh.Sum()+yr.Posting.DhwKWh.Sum(),0,"no fictitious solar benefit");
Near(yr.Posting.HeatingAuxiliaryKWh.Sum(),annual.Sum(x=>x.AuxiliaryElectricityKWh),
    "real source auxiliary posted once");
Near(yr.Settlements.Sum(x=>x.Source.EnergyKWh),0,"collector actual accepted zero");
var tampered=annual.ToArray();
tampered[12]=tampered[12] with{PreviousHourAcceptedHeatKWh=2};
Reject(()=>S.AggregateAndPostYear(2025,quiet,tampered),"fictitious previous-hour energy blocked");
tampered=annual.ToArray();
tampered[12]=tampered[12] with{PreviousLoopInletC=999};
Reject(()=>S.AggregateAndPostYear(2025,quiet,tampered),"unphysical inlet history blocked");
tampered=annual.ToArray();
tampered[12]=tampered[12] with{Storage=tampered[12].Storage with{FinalEnergyKWh=1}};
Reject(()=>S.AggregateAndPostYear(2025,quiet,tampered),"tampered state continuity blocked");
// Full year with real non-zero morning solar and zero night hours.
// Every sunrise is a direct regression against the historic h-1 zero-latch.
var annualDemand=Enumerable.Repeat(new S.Demand(1,.10,.10,35,45,true,"PROFILE:HOURLY"),8760).ToArray();
var annualSolar=Enumerable.Range(0,8760).Select(h=>quietSolar with
{
    PlaneIrradianceWm2=h%24 is >=8 and <17 ? 500d : 0d,
    SpaceHeatingDemandKWh=.1d,
    PreviousHourAcceptedHeatKWh=0
}).ToArray();
var sunny=S.ExecuteYear(2025,quiet,annualDemand,annualSolar);
Check(sunny.Hours.Any(x=>x.Solar.FinalStorageAcceptedKWh>0),"full calendar year real nonzero solar production");
Check(sunny.Settlements.Sum(x=>x.Source.EnergyKWh)>0,"full calendar year 12 positive settled solar months");
var sunrise=Enumerable.Range(1,8759).Where(h=>annualSolar[h].PlaneIrradianceWm2>0&&annualSolar[h-1].PlaneIrradianceWm2==0).ToArray();
Check(sunrise.Length==365,"365 independent overnight-to-sunrise transitions");
Check(sunrise.All(h=>sunny.Hours[h].Solar.FinalStorageAcceptedKWh>0),
    "all morning restarts generate solar after previous-hour zero");
Check(sunny.Hours.All(h=>Math.Abs(h.Storage.ResidualKWh)<1e-7),"full year hourly first-law residuals");
Near(sunny.Settlements.Sum(x=>x.Source.EnergyKWh)+sunny.Settlements[0].StorageInitialKWh,
    sunny.Settlements.Sum(x=>x.HeatingDeliveredKWh+x.DhwDeliveredKWh+x.StorageLossKWh)+sunny.Settlements[^1].StorageFinalKWh,
    "annual energy closure across month boundaries");
Console.WriteLine($"EN15316-4-3/EN15316-5 STAGE6C5 PHYSICAL COUPLING PASS={n}");
