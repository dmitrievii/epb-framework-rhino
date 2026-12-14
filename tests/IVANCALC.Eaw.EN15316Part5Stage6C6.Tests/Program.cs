using System;
using System.Linq;
using S=IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;
using I=IVANCALC.Eaw.Grasshopper.Runtime.StorageIdentity;
using C=IVANCALC.Eaw.Grasshopper.Runtime.SolarStorageTransactionRuntime;
using IVANCALC.Epb.Core.TechnicalSystems;

var n=0;
void Yes(bool x,string name){if(!x)throw new Exception("FAIL: "+name);n++;}
void Near(double a,double b,string name,double eps=1e-8)=>Yes(double.IsFinite(a)&&Math.Abs(a-b)<=eps*Math.Max(1,Math.Abs(b)),name+" "+a+" vs "+b);
void Reject(Action act,string code){try{act();throw new Exception("NOT REJECTED: "+code);}catch(InvalidOperationException ex){Yes(ex.Message.Contains(code,StringComparison.Ordinal),code);}}
var d=new S.Definition("STORAGE_UNIT_A",S.Model.HomogeneousB,1000,1,.00116,2,1,1,20,80,95,new[]{1000.0},"ZONE_MANAGER");
var state=new S.State(new[]{40.0});
Near(S.InitializeAtSetPoint(d).TemperaturesC[0],80,"Method B setpoint initial condition");
var empty=new S.Request(1,Array.Empty<S.Source>(),Array.Empty<S.Demand>(),true,.5,.25);
var standby=S.Step(d,state,empty);
Near(standby.StandbyLossKwh,.12,"B EN(30) UA setpoint standby");
Near(standby.DeltaStoredKwh,-.12,"B standby energy delta");
Near(standby.RecoverableStorageLossKwh,.06,"B recoverable heat");
Near(standby.EnergyResidualKwh,0,"B first law");
var solar=new S.Source("SOLAR_1",S.SourceType.Solar,3,80,10,0,null,.08,.5,true,"COLLECTOR_INLET") { PumpDeviceId="PUMP_SOL" };
var backup=new S.Source("BOILER_1",S.SourceType.Backup,5,82,10,0,null,.12,.5,true,"BOILER_INPUT") { PumpDeviceId="PUMP_BOILER" };
var other=new S.Source("HP_1",S.SourceType.Other,2,70,10,0,1000,.15,.5,true,"HEAT_PUMP_INPUT") { PumpDeviceId="PUMP_HP" };
var dhw=new S.Demand(S.ServiceType.Dhw,1,35,10,4,0,null,"DHW_SERVICE");
var heat=new S.Demand(S.ServiceType.Heating,1.5,33,25,4,0,null,"HEATING_SERVICE");
var req=new S.Request(1,new[]{solar,backup,other},new[]{dhw,heat},true,.75,.25);
var result=S.Step(d,state,req);
Near(result.SolarAcceptedKwh,3,"solar accepted once");
Near(result.BackupAcceptedKwh,5,"backup accepted once");
Near(result.Sources.Single(x=>x.DeviceId=="HP_1").AcceptedKwh,2,"finite HX input");
Near(result.DhwDeliveredKwh,1,"DHW delivered");
Near(result.HeatingDeliveredKwh,1.5,"heating delivered");
Near(result.AuxiliaryElectricityKwh,.175,"three independent pumps (0.08+0.12+0.15)*.5");
Near(result.RecoveredAuxiliaryToMediumKwh,.04375,"auxiliary recovery ownership");
Near(result.EnergyResidualKwh,0,"multi-source physical balance");
Near(result.Sources.Sum(x=>x.AcceptedKwh),result.SolarAcceptedKwh+result.BackupAcceptedKwh+2,"exclusive ledger");
var bLimited=S.Step(d,state,req with{Sources=new[]{solar,backup with{ExchangerUaWK=2}}});
Yes(bLimited.BackupAcceptedKwh<5 && bLimited.BackupAcceptedKwh>0,"finite HX transfer capped");
var bNoBackup=S.Step(d,state,req with{Sources=new[]{solar,backup with{OfferedKwh=0,Authorized=false,PumpOperatingHours=0}}});
Near(bNoBackup.BackupAcceptedKwh,0,"unauthorized back up off");
Reject(()=>S.Step(d,state,req with{Sources=new[]{solar,solar}}),"DUPLICATE-SOURCE");
Reject(()=>S.Step(d,state,req with{Sources=new[]{backup with {Authorized=false}}}),"CONTROL");
Reject(()=>S.Step(d,state,req with{Sources=new[]{solar,backup with {PumpDeviceId="PUMP_SOL"}}}),"DUPLICATE-PUMP");
Reject(()=>S.Step(d,state,req with{Sources=new[]{solar with {PumpDeviceId=""}}}),"PUMP-OWNER");
Reject(()=>S.Step(d,state,req with{Demands=new[]{dhw with {ExchangerUaWK=0}}}),"DEMAND");
Reject(()=>S.Step(d,state,req with{RoomLossFraction=1.1}),"RECOVERY");
Reject(()=>S.Step(d with{LayerVolumesL=new[]{500.0,500.0}},state,req),"METHOD-B");
var a=d with{Method=S.Model.StratifiedA,LayerVolumesL=new[]{200.0,300.0,500.0}};
var as0=new S.State(new[]{30.0,45.0,60.0});
Yes(S.InitializeAtSetPoint(a).TemperaturesC.All(t=>t==80),"Method A step 0 initialization at setpoint");
var aSolar=solar with {LayerIndex=0,OfferedKwh=1.5,SupplyC=80};
var aBackup=backup with {LayerIndex=1,OfferedKwh=2,SupplyC=90,ExchangerUaWK=900};
var aDhw=dhw with {LayerIndex=2,RequiredKwh=.35,MinimumOutletC=50,ReturnC=10};
var aHeat=heat with {LayerIndex=2,RequiredKwh=.25,MinimumOutletC=45,ReturnC=30,ExchangerUaWK=500};
var ar=new S.Request(1,new[]{aSolar,aBackup},new[]{aDhw,aHeat},true,.5,0);
var arResult=S.Step(a,as0,ar);
Near(arResult.EnergyResidualKwh,0,"Method A layer conservation");
Yes(arResult.SolarAcceptedKwh>0,"Method A solar bottom input");
Yes(arResult.BackupAcceptedKwh>0,"Method A backup middle input");
Yes(arResult.DhwDeliveredKwh>0,"Method A direct DHW draw");
Yes(arResult.HeatingDeliveredKwh>0,"Method A exchanger heating delivery");
Yes(arResult.EndState.TemperaturesC[0]<=arResult.EndState.TemperaturesC[1]+1e-9 && arResult.EndState.TemperaturesC[1]<=arResult.EndState.TemperaturesC[2]+1e-9,"Method A stable stratification");
var inverted=S.Step(a,new S.State(new[]{65.0,45.0,55.0}),empty);
Near(inverted.EnergyResidualKwh,0,"Method A inversion enthalpy conservation");
Yes(inverted.EndState.TemperaturesC[0]<=inverted.EndState.TemperaturesC[1]+1e-9,"Method A inversion mixed");
Reject(()=>S.Step(a,as0,ar with{Demands=new[]{aDhw with{LayerIndex=1}}}),"DIRECT-PORT");
Reject(()=>S.Step(a,as0,ar with{Sources=new[]{aSolar with{LayerIndex=4}}}),"SOURCE");
Reject(()=>S.Step(a,as0,ar with{Sources=new[]{aSolar with{ExchangerUaWK=0}}}),"SOURCE");
Reject(()=>S.Step(a with{LayerVolumesL=new[]{500.0,500.0}},new S.State(new[]{30.0,40.0}),empty),"METHOD-A");
Reject(()=>S.Step(a with{LayerVolumesL=new[]{200.0,300.0,600.0}},as0,empty),"VOLUME-CLOSURE");
var prev=as0;double totals=0;
for(var h=0;h<24*7;h++){
  var p=S.Step(a,prev,ar with {Sources=new[]{aSolar with{OfferedKwh=h%24 is >=6 and <=17?1:0},aBackup with{OfferedKwh=h%24 is >=6 and <=17?0:2}}});
  Near(p.EnergyResidualKwh,0,"week per-hour conservation "+h);
  totals+=p.Sources.Sum(x=>x.AcceptedKwh);prev=p.EndState;
}
Yes(totals>0,"week non-zero solar and backup");
var id=I.GetOrCreate("SYSTEM_SET_STABLE_1",null);
Yes(id.StartsWith("STORAGE_",StringComparison.Ordinal),"physical ID prefix");
Yes(id!=I.GetOrCreate("SYSTEM_SET_STABLE_1",""),"different GH documents must not alias the same storage ID");
Yes(id==I.GetOrCreate("SYSTEM_SET_STABLE_1",id),"saved ID preserved across GH document reload");
Yes(id!=I.GetOrCreate("SYSTEM_SET_STABLE_2",null),"independent system sets have distinct ID");
Reject(()=>I.GetOrCreate("",null),"6C6-ID");
Reject(()=>I.Validate("invalid physical ID"),"6C6-ID");
var frozen=En15316Part43FrozenContractValidator.Freeze(new En15316Part43AuthoringSelection(
    "SOLAR_1",En15316Part43SourceKind.SolarThermal,
    En15316Part43Method.SolarThermalHourlyCollectorStorage,"ROOF",4,"PRODUCT:TEST",
    "HOURLY:EPW","HEAT_OWNER","HEATING_AND_DHW","STORAGE_UNIT_A",Array.Empty<string>(),
    Array.Empty<string>(),"ZONE_MANAGER:STAGE6C6"));
var collector=new En15316Part43HourlySolar.Input(frozen,"HS",20,5,600,2,2,.78,.95,3,.01,
    .05,4186,40,5,8,30,0,1);
var plan=new C.Plan(a with {PhysicalStorageId="STORAGE_UNIT_A"},as0,collector,
    ar with{Sources=new[]{aSolar with{PumpPowerKw=0,PumpOperatingHours=0},aBackup}},"SOLAR_1",80,"ZONE_MANAGER:SOLAR+BOILER");
var coupled=C.Execute(plan);
Yes(coupled.CallCount==4,"Method 3 4-pass callback with Method A");
Yes(coupled.Collector.Iterations.Count(x=>x.IsFinal)==1,"Method 3 exactly one final pass");
Near(coupled.Collector.FinalStorageAcceptedKWh,coupled.Storage.SolarAcceptedKwh,"Method 3 final owned input");
Near(coupled.Storage.EnergyResidualKwh,0,"Method 3 + storage closure");
Near(coupled.Storage.BackupAcceptedKwh,aBackup.OfferedKwh,"Method 3 backup only once");
Near(coupled.Storage.AuxiliaryElectricityKwh,aBackup.PumpPowerKw*.5,"Method 3 independent storage auxiliaries only once");
Near(coupled.CollectorAuxiliaryKwh,coupled.Collector.AuxiliaryElectricityKWh,"Method 3 collector owns own pump");
Reject(()=>C.Execute(plan with{StorageRequest=ar}),"PUMP-OWNER");
Yes(coupled.Collector.FinalStorageAcceptedKWh>0,"solar nonzero after zero prior hour");
Reject(()=>C.Execute(plan with{CollectorSourceId="NOT_MATCHING"}),"OWNER");
Reject(()=>C.Execute(plan with{StorageRequest=ar with{Sources=new[]{aSolar,aSolar}}}),"SOLAR");
// Exact 365-day calendar test, with a one-volume tank, daytime solar + backup.
var previous=state;var annualSolar=0.0;var annualBackup=0.0;
for(int h=0;h<8760;h++)
{
    var daylight=h%24 is >=7 and <=16;
    var q=S.Step(d,previous,req with{Sources=new[]{solar with{OfferedKwh=daylight?1:0},backup with{OfferedKwh=daylight?0:.8}},
        Demands=new[]{dhw with{RequiredKwh=.3},heat with{RequiredKwh=.25}}});
    Near(q.EnergyResidualKwh,0,"8760h daily cycle closure "+h);
    annualSolar+=q.SolarAcceptedKwh;annualBackup+=q.BackupAcceptedKwh;
    previous=q.EndState;
}
Yes(annualSolar>0&&annualBackup>0,"8760h physically accepted solar and backup");

Console.WriteLine($"PASS {n}/{n} Stage6C6 Method A/B numerical and persistent identity assertions");
