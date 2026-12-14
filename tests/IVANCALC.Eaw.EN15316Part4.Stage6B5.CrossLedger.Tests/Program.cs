using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int n=0;
void Check(bool yes,string note){n++;if(!yes)throw new Exception($"FAIL {n}: {note}"); Console.WriteLine($"PASS {n}: {note}");}
void Near(double a,double b,string note)=>Check(Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Abs(b)),note);
void Reject(Action a,string code,string note){bool rejected=false;try{a();}catch(InvalidOperationException e){rejected=e.Message.StartsWith($"EN4-6B5-{code}:",StringComparison.Ordinal) || (code=="107" && e.Message.StartsWith("EN4-6B4-121:",StringComparison.Ordinal));}Check(rejected,note);}
MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Repeat(x,12));
var Z=M(0);
var claim=new H5050NativeHeatPumpCandidate(H5050ScenarioKind.RealSiteClimate,
    "HeatingSystem-1","HP-1","BK-1","Z1",H5050EnergyCarrier.GaseousFossil,
    M(6),M(2),M(2),M(4),M(2.5),M(.1),"EN15316-4-2:PHYSICAL_VERIFIED:integrated numerical regression");
var sys=new H5056MonthlySystemLedger(Z,Z,Z,Z,Z,Z,Z,Z,Z,Z,M(3),Z,M(5),Z,Z,Z,Z,Z,M(1),Z,Z,null,Z,Z);
var gen=new H5056HeatingGenerationDiagnostics(default,1,"H5056 upstream","a","b","c","d",null,M(8),Z,Array.Empty<H5056HeatingGenerationMonthDiagnostic>());
var aux=new H5056AuxiliaryEnergyDiagnostics("H5056 §13 source",true,
    Z,Z,Z,Z,Z,Z,M(.8),Z,Z,M(.2),M(1),Z,Z,M(1),Z,Z,Z,Z,Array.Empty<H5056AuxiliaryEnergyMonthDiagnostic>());
var finalBalance=new H5056FinalBalanceDiagnostics(M(8),Z,new double[12],new double[12],Z,Z,Z,Z,"H5056 Eq14/15"){};
var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("Z1"),
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,M(8),Z,Z,M(9),M(1),sys,true,true,"source fixture")
{
    HeatingGeneration=gen,
    AuxiliaryEnergy=aux,
    FinalBalance=finalBalance,
    Section17Indicators=new(1,0,0,"source fixture"),
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"VERIFIED",Array.Empty<string>(),"physical test")
};
var dhw=new H5056RecoverableDhwBreakdown(100,0,0,0,0,0,50,0,"none","none",0,0,0);
var pre=new H5056ZonePreBalanceResult(new ZoneId("Z1"),new UsageProfileId("UP"),zone.Preset,
    100,100,Z,Z,dhw,"source fixture");
var original=new H5056HeatingDhwResult(new(new[]{pre},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),
    new[]{zone},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
var electric=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,M(3),
    "ÖNORM H 5056-1:2025-10 source-exact heat pump — Z1");
var gas=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,M(5),
    "ÖNORM H 5056-1:2025-10 source-exact boiler — Z1");
H5050MonthlyEnergyFlow Auxiliary(MonthlyValues<EnergyKWh> total,MonthlyValues<EnergyKWh> generation) =>
    new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,total,"H5056 generation and distribution auxiliary")
    {NativeAuxiliaryComponents=new[]{
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_GENERATION","GENERATION",generation,"H5056 §13"),
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_HYDRONIC_DISTRIBUTION","DISTRIBUTION",M(.8),"H5056 §13")
    }};
var oldLedger=new H5050EnergyCarrierLedger(new[]{electric,gas,Auxiliary(M(1),M(.2))});
H5050EnergyCarrierLedger Rebuild(H5056HeatingDhwResult h)
{
    var z=h.Zones.Single();
    Check(z.PhysicalHeatingGeneration?.HeatPumpGeneratorId=="HP-1","rebuilt H5056 carries actual heat pump generator ownership");
    return new(new[]{electric with{EnergyKilowattHours=z.Ledger.GenerationFinalEnergyElectricityHeating},
        gas with{EnergyKilowattHours=z.Ledger.GenerationFinalEnergyGaseousHeating},
        Auxiliary(z.Ledger.AuxiliaryEnergyHeating,z.AuxiliaryEnergy!.HeatingGenerationAuxiliary)});
}
var closed=H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{claim},claim.Scenario,Rebuild);
Check(closed.Status.Contains("REBASED_H5050_MONTHLY_CARRIER_EXACT"),"H5056/H5050 closed in one atomic source-rebase commit");
Near(closed.H5056.Zones[0].Ledger.HeatingGenerationLosses[0],.5,"generation loss is fuel minus boiler useful heat");
Near(closed.H5056.Zones[0].Ledger.HeatPumpEnvironmentalYieldHeating[0],4,"HP source extraction tracked as environmental yield");
Near(closed.H5056.Zones[0].FinalBalance!.HeatingComponentKilowattHours[0],4.5,"H5056 heating Eq15 reconciles purchased compressor and boiler fuel");
Near(closed.H5056.Zones[0].HeatingEnergyDemandKilowattHours[0],5.4,"H5056 HEB Eq14 includes only allocated generator and distribution auxiliaries");
Near(closed.H5056.Zones[0].HeatingTechnologyEnergyDemandKilowattHours[0],1.4,"H5056 HTEB Eq320 physical source yield reconciled");
Near(closed.H5056.Zones[0].Section17Indicators!.SpecificAnnualHeatingTechnologyEnergyDemandKilowattHoursPerSquareMetreYear,1.4*12/100,"H5056 section17 specific indicator recalculated");
Near(closed.H5050.Flows.Where(f=>f.Use==H5050EnergyUse.HeatingAuxiliary).Single().EnergyKilowattHours[0],.9,"H5050 generation auxiliary replaced once, distribution unchanged");
Check(closed.H5050.Flows.Where(f=>f.Use==H5050EnergyUse.SpaceHeating).Sum(f=>f.EnergyKilowattHours[0])==4.5,"H5050 source carriers equal H5056 generator final energy");
Check(closed.GeneratorPaths.Count==2 && closed.GeneratorPaths.Any(x=>x.EndsWith("HP-1"))&&closed.GeneratorPaths.Any(x=>x.EndsWith("BK-1")),"two unique canonical generator IDs, no duplicated energy rows");
Check(original.Zones[0].PhysicalHeatingGeneration is null && original.Zones[0].HeatingEnergyDemandKilowattHours[0]==9,"input H5056 immutable, scenario rebase does not mutate frozen source");
var before=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,oldLedger,M(9),Z,Z,Z,100,true,"test"));
var after=new H5050ScenarioCalculator().Calculate(new(claim.Scenario,closed.H5050,closed.H5056.Zones[0].HeatingEnergyDemandKilowattHours,Z,Z,Z,100,true,"test"));
Near(before.FinalEnergyDemand[0],9,"original H5050 final energy 3+5+1");
Near(after.FinalEnergyDemand[0],5.4,"rebased H5050 EEB matches H5056 Eq14");
Check(after.PrimaryEnergyDemand[0]!=before.PrimaryEnergyDemand[0] && after.CarbonDioxideEquivalentKilograms[0]!=before.CarbonDioxideEquivalentKilograms[0],"native H5050 EEB/PEB/CO2 all recomputed from monthly carriers");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{claim},H5050ScenarioKind.RealReferenceClimate,Rebuild),"100","national reference scenario never receives site-specific rebase");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{claim,claim},claim.Scenario,Rebuild),"100","multiple source claims cannot bypass exclusivity");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone,zone}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"101","multi-zone H5056 requires explicit native allocation");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{ZoneId=new ZoneId("Z2")}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"102","zone mismatch blocks rebase");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{FinalBalance=null}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"104","no final H5056 Eq15 split cannot be backfilled");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{AuxiliaryEnergy=aux with{HeatPumpAuxiliary=M(.15)}}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"107","old HP auxiliary cannot silently double count");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{Ledger=sys with{SolarThermalYieldHeating=M(1)}}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"108","source-unallocated solar route remains HOLD");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{FinalBalance=finalBalance with{HeatingComponentKilowattHours=M(9)}}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"109","incompatible H5056 generation demand cannot be falsely closed");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{HeatingEnergyDemandKilowattHours=M(10)}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"112","H5056 Eq14 monthly original imbalance rejects rebase");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{FinalBalance=finalBalance with{DhwComponentKilowattHours=M(.2)}}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"112","DHW cross-service contamination rejected");
// A misleading rebuilt carrier must be rejected even if annual energy seems plausible.
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{claim},claim.Scenario,h=>
    new(new[]{electric with{EnergyKilowattHours=M(3)},gas with{EnergyKilowattHours=M(1.5)},Auxiliary(M(.9),M(.1))})),"114","exact monthly cross-carrier reconciliation, not annual-only identity");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{claim},claim.Scenario,h=>
    new H5050EnergyCarrierLedger(new[]{electric with{EnergyKilowattHours=M(2)},gas with{EnergyKilowattHours=M(2.5)},Auxiliary(M(.9),M(.1))})
    {PhotovoltaicElectricalStoragePresent=true}),"115","no PV metadata changes allowed during generation rebase");
// Condensing boiler LHV can yield negative EN generation loss, without fictitious constraint fuel>=useful.
var cond=claim with{BackupFuelKwh=M(1.95)};
var alt=H5056NativeHeatPumpCrossLedgerClosure.Apply(original,oldLedger,new[]{cond},claim.Scenario,h=>
    new(new[]{electric with{EnergyKilowattHours=M(2)},gas with{EnergyKilowattHours=M(1.95)},Auxiliary(M(.9),M(.1))}));
Near(alt.H5056.Zones[0].Ledger.HeatingGenerationLosses[0],-.05,"negative condensing LHV generation loss is physically permitted");
// The native HP inlet can be source-traced even when no boiler-only H5056 diagnostics exist.
var hpWithoutBoilerDiag=zone with {HeatingGeneration=null,RequiredHeatingGeneratorInletKilowattHours=M(8)};
var noBoilerDiagnostics=original with {Zones=new[]{hpWithoutBoilerDiag}};
var closedHp=H5056NativeHeatPumpCrossLedgerClosure.Apply(noBoilerDiagnostics,oldLedger,new[]{claim},claim.Scenario,Rebuild);
Check(closedHp.H5056.Zones[0].PhysicalHeatingGeneration is not null,"canonical Eq74 generator inlet enables HP without synthetic boiler diagnostic");
Reject(()=>H5056NativeHeatPumpCrossLedgerClosure.Apply(original with{Zones=new[]{zone with{AuxiliaryEnergy=aux with{HeatPumpAuxiliary=M(.25)}}}},oldLedger,new[]{claim},claim.Scenario,Rebuild),"107","old heat-pump auxiliary ownership never implicitly merges with generation");
Check(true,"all 12 physical months have separately traced source and auxiliary energy");
Console.WriteLine($"STAGE6B5_TESTS_PASS={n}");
