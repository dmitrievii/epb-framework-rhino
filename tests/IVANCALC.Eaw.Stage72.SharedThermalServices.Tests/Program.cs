using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Orchestration;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using A = IVANCALC.Eaw.Orchestration.IntegratedPhysicalClosureAudit;

var total=0;var failed=0;
void Run(string title,Action action)
{ total++; try {action();} catch(Exception e){failed++;Console.WriteLine("FAIL "+title+": "+e);} }
void Require(bool condition){if(!condition)throw new InvalidOperationException("ASSERTION");}
void Reject(string title,Action action,string code)=>Run(title,()=>
{try{action();}catch(InvalidOperationException e) when(e.Message.Contains(code,StringComparison.Ordinal)){return;}
throw new InvalidOperationException("Expected diagnostic "+code);});
int Year=2026,N=8760;
P.Plan Plan(ClimateBasis climate,bool withIso=true)
{
    var circuits=new List<P.Hour>(N*3);
    var iso=new List<P.IsoZoneHour>(N*2);
    for(var h=0;h<N;h++)
    {
        circuits.Add(new(h,"heating-loop",P.Service.Heating,"Z1","Z2","pump-H",2,1.8,0.3,0.2,0.25,0.1,0.05,"EN3:heat", "tank-1"));
        circuits.Add(new(h,"dhw-loop",P.Service.Dhw,"DHW-TAP","Z2","pump-DHW",1,0.9,0.15,0.1,0.12,0.05,0.04,"EN3:dhw","tank-1"));
        circuits.Add(new(h,"cool-loop",P.Service.Cooling,"Z2","Z1","pump-C",1.3,1,0.2,0.15,0.15,0.1,0.025,"EN3:cool"));
        iso.Add(new(h,"Z1",1.8-0.15+0.025,"ISO52016:source-backed"));
        iso.Add(new(h,"Z2",0.2+0.05+0.1+0.04-1,"ISO52016:source-backed"));
    }
    return new(Year,climate,"ZONE_MANAGER:shared-building-v1",circuits,withIso?iso:null);
}
EawUnifiedStoragePhysicalEvidence Tank(ClimateBasis climate)
{
    var months=Enumerable.Range(1,12).Select(m=>
    {
        var n=DateTime.DaysInMonth(Year,m)*24;
        return new EawUnifiedStorageMonthEvidence(m-1,0,0,0,3*n,2*n,n,0,0,
            new Dictionary<string,double>{{"GaseousFuel",4*n}})
        {
            SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"boiler",3*n}},
            DeviceCarrierReceipts=new[]{new EawUnifiedStorageDeviceCarrierReceipt("boiler","GaseousFuel",4*n,"EN4-1:hourly:boiler")}
        };
    }).ToArray();
    return new(new ZoneId("plant-owner"),"tank-1",Year,climate,false,months,"ZONE_MANAGER:shared-building-v1");
}
Dictionary<ClimateBasis,IReadOnlyDictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>> StoragePair()=>
    new(){{ClimateBasis.Site,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{new ZoneId("plant-owner"),Tank(ClimateBasis.Site)}}},
    {ClimateBasis.Reference,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>{{new ZoneId("plant-owner"),Tank(ClimateBasis.Reference)}}}};
Dictionary<ClimateBasis,P.Plan> PlanPair()=>new(){{ClimateBasis.Site,Plan(ClimateBasis.Site)},
    {ClimateBasis.Reference,Plan(ClimateBasis.Reference)}};

Run("general EN15316 three service balances",()=>
{
    var x=P.Audit(Plan(ClimateBasis.Site),StoragePair()[ClimateBasis.Site]);
    Require(x.Months.Count==36&&x.IndependentlyVerifiedIsoFeedback&&x.AnnualZoneSystemHeatKwh.Count==2);
    Require(Math.Abs(x.AnnualZoneSystemHeatKwh["Z1"]-N*1.675)<1e-7);
    Require(Math.Abs(x.AnnualZoneSystemHeatKwh["Z2"]-N*(-0.61))<1e-7);
    Require(x.Months.Where(m=>m.Service==P.Service.Cooling).Sum(m=>m.SourceThermalKwh)>0);
    Require(x.Months.Where(m=>m.Service==P.Service.Dhw).Sum(m=>m.StorageHeatInputKwh)==N);
});
Run("one physical ledger without duplicate normative profiles",()=>
{
    var x=P.Audit(Plan(ClimateBasis.Site),StoragePair()[ClimateBasis.Site]);
    Require(x.Months.Count==36 && !x.NationalH505xPosted &&
        !typeof(P).GetMethods().Any(m=>m.Name=="View") &&
        x.NationalPostingBlockers.Contains("NATIONAL_H5056_H5058_H5050_SOURCE_REPLAY_REQUIRED"));
});
Run("full Stage7 paired thermal evidence",()=>
{
    var result=A.Audit(StoragePair(),Array.Empty<HourlyDispatchResult>(),PlanPair());
    Require(result.SharedServicePhysicalLedgerValidated&&result.SharedServiceIsoFeedbackIndependentlyVerified&&
        !result.NationalServiceAllocationClosed && !result.AustrianServicePostingReconciled &&
        result.OutstandingSourceBlockers.Contains("UNIFIED_EN15316_H505X_EFFECTIVE_RULE_RECONCILIATION_UNPROVEN"));
});
Run("missing independent ISO evidence explicitly blocked",()=>
{
    var x=P.Audit(Plan(ClimateBasis.Site,false),StoragePair()[ClimateBasis.Site]);
    Require(!x.IndependentlyVerifiedIsoFeedback&&x.NationalPostingBlockers.Contains("ISO_52016_INDEPENDENT_ZONE_RECEIPTS_MISSING"));
});
Reject("false energy balance heating",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[0]=r[0] with{SourceThermalKwh=1};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"HEAT_FIRST_LAW");
Reject("false energy balance cooling",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[2]=r[2] with{SourceThermalKwh=1.2};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"COOLING_FIRST_LAW");
Reject("duplicated pump thermal and electrical owner",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[1]=r[1] with{PumpId="pump-H"};
    P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"DUPLICATE_PUMP_OWNER");
Reject("pump electrical partition exceeds input",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[0]=r[0] with{PumpHeatToZoneKwh=0.2};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"RECOVERY_OR_PUMP_PARTITION");
Reject("distribution recovery exceeds physical exchange",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[0]=r[0] with{DistributionExchangeInZoneKwh=0.4};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"RECOVERY_OR_PUMP_PARTITION");
Reject("wrong ISO zone receipt",()=>
{
    var p=Plan(ClimateBasis.Site);var iso=p.IndependentIsoZoneHours!.ToArray();iso[0]=iso[0] with{SignedSystemHeatKwh=2};P.Audit(p with{IndependentIsoZoneHours=iso},StoragePair()[ClimateBasis.Site]);
},"ISO_CROSS_ZONE_REPLAY");
Reject("missing ISO zone receipt",()=>
{
    var p=Plan(ClimateBasis.Site);P.Audit(p with{IndependentIsoZoneHours=p.IndependentIsoZoneHours!.Skip(1).ToArray()},StoragePair()[ClimateBasis.Site]);
},"ISO_ZONE_MISSING");
Reject("duplicate ISO zone receipt",()=>
{
    var p=Plan(ClimateBasis.Site);P.Audit(p with{IndependentIsoZoneHours=p.IndependentIsoZoneHours!.Append(p.IndependentIsoZoneHours![0]).ToArray()},StoragePair()[ClimateBasis.Site]);
},"ISO_RECEIPT_IDENTITY");
Reject("unreconciled storage service",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[1]=r[1] with{SourceThermalKwh=2,TerminalUsefulKwh=1.9};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"STORAGE_SERVICE_PORT_REPLAY");
Reject("mix cooling and hot storage",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[2]=r[2] with{PhysicalStorageId="tank-1"};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"COOLING_HOT_TANK");
Reject("duplicate circuit hour",()=>
{
    var p=Plan(ClimateBasis.Site);P.Audit(p with{Circuits=p.Circuits.Append(p.Circuits[0]).ToArray()},StoragePair()[ClimateBasis.Site]);
},"DUPLICATE_CIRCUIT_HOUR");
Reject("incomplete annual source series",()=>
{
    var p=Plan(ClimateBasis.Site);P.Audit(p with{Circuits=p.Circuits.Skip(1).ToArray()},StoragePair()[ClimateBasis.Site]);
},"INCOMPLETE_HOURLY_SERIES");
Reject("different physical topology within year",()=>
{
    var p=Plan(ClimateBasis.Site);var r=p.Circuits.ToArray();r[3]=r[3] with{DistributionZoneId="Z1"};P.Audit(p with{Circuits=r},StoragePair()[ClimateBasis.Site]);
},"MUTABLE_TOPOLOGY");
Reject("wrong climate storage evidence",()=>P.Audit(Plan(ClimateBasis.Site),StoragePair()[ClimateBasis.Reference]),"STORAGE_CLIMATE_CALENDAR");
Reject("unowned tank",()=>
{
    var p=Plan(ClimateBasis.Site);P.Audit(p,new Dictionary<ZoneId,EawUnifiedStoragePhysicalEvidence>());
},"UNKNOWN_STORAGE_OWNER");
Reject("same SITE/REFERENCE physical networks required",()=>
{
    var pair=PlanPair();pair[ClimateBasis.Reference]=pair[ClimateBasis.Reference] with{FrozenTopologyEvidence="OTHER"};
    A.Audit(StoragePair(),Array.Empty<HourlyDispatchResult>(),pair);
},"THERMAL_FROZEN_PAIR");
Reject("no silent site-only audit",()=>
{
    A.Audit(StoragePair(),Array.Empty<HourlyDispatchResult>(),
        new Dictionary<ClimateBasis,P.Plan>{{ClimateBasis.Site,Plan(ClimateBasis.Site)}});
},"THERMAL_CLIMATE_PAIR");
Run("2028 leap year 8784-hour calendar",()=>
{
    Year=2028;N=8784;
    var result=P.Audit(Plan(ClimateBasis.Site,false),StoragePair()[ClimateBasis.Site]);
    Require(result.Months.Count==36&&Math.Abs(result.Months.Where(x=>x.Service==P.Service.Heating).Sum(x=>x.StorageHeatInputKwh)-2*N)<1e-8);
});
Console.WriteLine($"Stage7.2 shared thermal service tests {total-failed}/{total} PASS");return failed==0?0:1;
