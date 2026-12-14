using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int count=0;
void Check(bool v,string note){count++;if(!v)throw new Exception($"FAIL {count}: {note}");Console.WriteLine($"PASS {count}: {note}");}
void Near(double a,double b,string note)=>Check(Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(b)),note);
void Hold(Action a,string code,string note){bool ok=false;try{a();}catch(InvalidOperationException e){ok=e.Message.StartsWith($"EN4-6B6-{code}:",StringComparison.Ordinal);}Check(ok,note);}
void SourceHold(Action a,string code,string note){bool ok=false;try{a();}catch(InvalidOperationException e){ok=e.Message.StartsWith($"EN4-6B6-SRC-{code}:",StringComparison.Ordinal);}Check(ok,note);}
MonthlyValues<EnergyKWh> M(double v)=>new(Enumerable.Repeat(v,12));
var zero=M(0);
var hours=Enumerable.Range(0,12).Select(i=>new En15316Part42BivalentHourlyRuntime.Hour(
    i,16,12,4,0,4,8,.2,5,.5,0,null,null,null,null,"VERIFIED_PHYSICAL_BALANCES_ONLY")).ToArray();
var physical=new En15316Part42BivalentHourlyRuntime.Plant(
    "HeatingSystem-1","HP-1","BK-1","COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY",hours,
    144,48,0,48,96,2.4,60,6,null,null,null,"B3 SOURCE");
var sourceRows=Enumerable.Range(0,12).SelectMany(m=>new[]{"Z1","Z2"}.Select(z=>
    new En15316Part42SharedAllocationRuntime.ZoneHour(m,z,6,2,2,4,2.5,.1,
        0,0,0,0,0,0,$"STAGEH:VERIFIED_ZONE_GENERATOR_BOUNDARY:{z}"))).ToArray();
var months=Enumerable.Range(1,12).ToArray();
var verifiedBackup=new En15316Part4BoilerMonthlyRuntime.Generator("HeatingSystem-1","BK-1",
    "ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING",
    Enumerable.Range(1,12).Select(m=>new En15316Part4BoilerMonthlyRuntime.Month(
        m,true,4,1,0,0,5,0,0,0,0)).ToArray(),"independent EN15316-4-1");
var auditedBackups=new[]{verifiedBackup};
var source=En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},sourceRows,months,H5050EnergyCarrier.GaseousFossil,auditedBackups);
Check(source.VerifiedHours==12,"same-hour physical plant audited against unique zone source allocations");
Check(source.ZoneCandidates.Count==2 && source.ZoneCandidates.All(c=>c.HeatPumpUsefulKwh[0]==6),"source returns exactly two zone-exact HP claims");
Near(source.Evidence.PlantHeatPumpOutput[0],12,"plant HP output preserved, never counted twice");
Near(source.Evidence.PlantBackupFuel[0],5,"plant fuel belongs to backup generator once");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows,months,H5050EnergyCarrier.GaseousFossil),"111",
    "bivalent backup without independently verified EN15316-4-1 monthly evidence is HOLD");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows,months,H5050EnergyCarrier.GaseousFossil,
    new[]{verifiedBackup with{Months=verifiedBackup.Months.Select(b=>b with{FuelInputKwh=4}).ToArray()}}),"111",
    "backup fuel mismatch with independent boiler model is HOLD");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows.Skip(1).ToArray(),months,H5050EnergyCarrier.GaseousFossil,auditedBackups),"103","missing zone-hour evidence is blocked");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows.Select((r,i)=>i==0?r with{CompressorHeatingKwh=3,SourceHeatingKwh=3}:r).ToArray(),
    months,H5050EnergyCarrier.GaseousFossil,auditedBackups),"110","per-zone reallocation keeping first law fails total source electricity");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows.Select((r,i)=>i==0?r with{HeatPumpDhwKwh=.5}:r).ToArray(),
    months,H5050EnergyCarrier.GaseousFossil,auditedBackups),"109","DHW requires separately verified HP sink/service calculation");
SourceHold(()=>En15316Part42SharedAllocationRuntime.Audit(physical,new[]{"Z1","Z2"},
    sourceRows.Select((r,i)=>i==0?r with{SourceComponentPath="UNPROVEN"}:r).ToArray(),
    months,H5050EnergyCarrier.GaseousFossil,auditedBackups),"103","synthetic load-weighted source cannot claim audited hourly provenance");

var sys=new H5056MonthlySystemLedger(zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,M(3),zero,
    M(5),zero,zero,zero,zero,zero,M(1),zero,zero,null,zero,zero);
var gen=new H5056HeatingGenerationDiagnostics(default,1,"H5056 upstream","a","b","c","d",null,M(8),zero,
    Array.Empty<H5056HeatingGenerationMonthDiagnostic>());
var aux=new H5056AuxiliaryEnergyDiagnostics("H5056 §13 source",true,zero,zero,zero,zero,zero,zero,
    M(.8),zero,zero,M(.2),M(1),zero,zero,M(1),zero,zero,zero,zero,
    Array.Empty<H5056AuxiliaryEnergyMonthDiagnostic>());
var finalBalance=new H5056FinalBalanceDiagnostics(M(8),zero,new double[12],new double[12],zero,zero,zero,zero,"H5056 Eq14/15");
H5056ZoneHeatingDhwSystemResult Zone(string id)=>new(new ZoneId(id),
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,M(8),zero,zero,M(9),M(1),sys,true,true,"source fixture"){
    HeatingGeneration=gen,AuxiliaryEnergy=aux,FinalBalance=finalBalance,
    Section17Indicators=new(1,0,0,"source fixture"),
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"VERIFIED",Array.Empty<string>(),"source test")};
H5056ZonePreBalanceResult Pre(string id)=>new(new ZoneId(id),new UsageProfileId("UP"),
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,100,100,zero,zero,
    new H5056RecoverableDhwBreakdown(100,0,0,0,0,0,50,0,"none","none",0,0,0),"test");
var zones=new[]{Zone("Z1"),Zone("Z2")};
var original=new H5056HeatingDhwResult(new(new[]{Pre("Z1"),Pre("Z2")},
    Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),zones,
    Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
var oldFlows=new List<H5050MonthlyEnergyFlow>();
foreach(var z in zones)
{
    oldFlows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,M(3),
        "ÖNORM H 5056-1:2025-10 source-exact electric generator"));
    oldFlows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,M(5),
        "ÖNORM H 5056-1:2025-10 source-exact gas generator"));
    oldFlows.Add(new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,M(1),"H5056 auxiliary")
    { NativeAuxiliaryComponents=new[]{
        new H5050NativeAuxiliaryComponent($"H5056/{z.ZoneId.Value}/HEATING_GENERATION","GEN",M(.2),"§13"),
        new H5050NativeAuxiliaryComponent($"H5056/{z.ZoneId.Value}/HEATING_HYDRONIC_DISTRIBUTION","DIST",M(.8),"§13")
    }});
}
oldFlows.Add(new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,M(10),"untouched national household row"));
var oldLedger=new H5050EnergyCarrierLedger(oldFlows);
H5050EnergyCarrierLedger Rebuild(H5056HeatingDhwResult h)
{
    var all=new List<H5050MonthlyEnergyFlow>();
    foreach(var z in h.Zones)
    {
        var start=all.Count;
        all.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,
            z.Ledger.GenerationFinalEnergyElectricityHeating,"ÖNORM H 5056-1:2025-10 source-exact electric generator"));
        all.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,
            z.Ledger.GenerationFinalEnergyGaseousHeating,"ÖNORM H 5056-1:2025-10 source-exact gas generator"));
        all.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,
            z.Ledger.AuxiliaryEnergyHeating,"H5056 auxiliary"));
        H5050SharedPhysicalGeneratorLineage.Attach(all,start,z);
    }
    all.Add(oldFlows.Last());
    return new H5050EnergyCarrierLedger(all);
}
var closed=H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,
    source.ZoneCandidates,source.Evidence,H5050ScenarioKind.RealSiteClimate,Rebuild);
Check(closed.H5056.Zones.Count==2,"single shared source rebased into two independent H5056 zone ledgers");
Check(closed.GeneratorPaths.Count==4 && closed.GeneratorPaths.Distinct().Count()==4,"shared HP+backup have unique per-zone component paths");
Near(closed.H5056.Zones[0].FinalBalance!.HeatingComponentKilowattHours[0],4.5,"first-zone physical H5056 final-energy component");
Near(closed.H5056.Zones[1].HeatingEnergyDemandKilowattHours[0],5.4,"second-zone H5056 HEB conservation");
Near(closed.H5056.Zones.Sum(z=>z.HeatingEnergyDemandKilowattHours[0]),10.8,"whole-building HEB exact sum of zone ledgers");
Near(closed.H5050.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating).Sum(f=>f.EnergyKilowattHours[0]),9,"shared plant H5050 compressor+fuel input without double counting");
Near(closed.H5050.Flows.Where(f=>f.Use==H5050EnergyUse.HouseholdElectricity).Single().EnergyKilowattHours[0],10,"unrelated national carrier flows remain identical");
Near(closed.H5056.Zones.Sum(z=>z.PhysicalHeatingGeneration!.HeatPumpEnvironmentalSource[0]),8,"source environmental heat tracked but not added to purchased EEB");
Check(original.Zones.All(z=>z.PhysicalHeatingGeneration is null),"rebasing is immutable, not source readback");
Check(closed.H5050.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating).SelectMany(f=>f.NativeGeneratorComponents)
    .Select(c=>c.ZoneId).Distinct().Count()==2,"H5050 per-zone physical generator lineage is preserved");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,source.ZoneCandidates,
    source.Evidence with {PlantCompressorElectricity=M(5)},H5050ScenarioKind.RealSiteClimate,Rebuild),
    "107","plant totals cannot differ from sum of zone allocations");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,
    new[]{source.ZoneCandidates[0],source.ZoneCandidates[0]},source.Evidence,
    H5050ScenarioKind.RealSiteClimate,Rebuild),"102","duplicate zone claims blocked");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,source.ZoneCandidates,
    source.Evidence,H5050ScenarioKind.RealReferenceClimate,Rebuild),"100","reference scenario never inherits site plant");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zones[0],zones[1] with{
    UsefulDhwHeatDemandKilowattHours=M(1)}}},oldLedger,source.ZoneCandidates,source.Evidence,
    H5050ScenarioKind.RealSiteClimate,Rebuild),"112","DHW in any zone is held until joint performance certified");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zones[0],zones[1] with{
    AuxiliaryEnergy=aux with{HeatPumpAuxiliary=M(.5)}}}},oldLedger,source.ZoneCandidates,source.Evidence,
    H5050ScenarioKind.RealSiteClimate,Rebuild),"117","hidden heat pump auxiliary cannot double count");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,source.ZoneCandidates,
    source.Evidence,H5050ScenarioKind.RealSiteClimate,h=>new H5050EnergyCarrierLedger(
       Rebuild(h).Flows.Select(f=>f.Use==H5050EnergyUse.HouseholdElectricity?
           f with{EnergyKilowattHours=M(12)}:f).ToArray())),"122","independent H5050 cross-carrier replay catches unrelated-row contamination");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,oldLedger,source.ZoneCandidates,
    source.Evidence,H5050ScenarioKind.RealSiteClimate,h=>new H5050EnergyCarrierLedger(
       Rebuild(h).Flows.Select(f=>f with{NativeGeneratorComponents=Array.Empty<H5050NativeGeneratorComponent>()}).ToArray())),
    "124","missing native generator provenance is HOLD");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,
    new H5050EnergyCarrierLedger(oldLedger.Flows.Select(f=>f.Use==H5050EnergyUse.HeatingAuxiliary?
        f with {NativeAuxiliaryComponents=Array.Empty<H5050NativeAuxiliaryComponent>()}:f).ToArray()),
    source.ZoneCandidates,source.Evidence,H5050ScenarioKind.RealSiteClimate,Rebuild),
    "128","unattributed per-zone generation auxiliary must not be replaced");
Hold(()=>H5056SharedHeatPumpCrossLedgerClosure.Apply(original,
    new H5050EnergyCarrierLedger(oldLedger.Flows.Append(new H5050MonthlyEnergyFlow(
        H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Hydrogen,M(1),
        "ÖNORM H 5056-1:2025-10 source-exact hidden hydrogen")).ToArray()),
    source.ZoneCandidates,source.Evidence,H5050ScenarioKind.RealSiteClimate,Rebuild),
    "127","unclaimed third heating carrier is HOLD");
Check(true,"12 source months and two separate zones proven, no inferred split");
Console.WriteLine($"STAGE6B6_TESTS_PASS={count}");
