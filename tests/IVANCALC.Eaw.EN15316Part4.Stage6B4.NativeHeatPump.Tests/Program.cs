using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int n=0;
void Check(bool yes,string s){n++;if(!yes)throw new Exception($"FAIL {n}: {s}");Console.WriteLine($"PASS {n}: {s}");}
void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-7*Math.Max(1,Math.Abs(b)),s);
void Reject(Action action,string code,string s){bool ok=false;try{action();}catch(InvalidOperationException e){ok=e.Message.StartsWith($"EN4-6B4-{code}:",StringComparison.Ordinal);}Check(ok,s);}
MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Repeat(x,12));
var Z=M(0);var hp=M(6);var backup=M(2);var comp=M(2);var source=M(4);var fuel=M(2.5);var auxHp=M(.1);
var normLedger=new H5056MonthlySystemLedger(Z,Z,Z,Z,Z,Z,Z,Z,Z,Z,M(3),Z,M(3),Z,Z,Z,Z,Z,Z,Z,Z,null,Z,Z);
var genDiag=new H5056HeatingGenerationDiagnostics(default,1,"source","a","b","c","d",null,M(8),Z,Array.Empty<H5056HeatingGenerationMonthDiagnostic>());
var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("Z1"),H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,
    M(8),Z,Z,M(13),M(13),normLedger,true,true,"fixture") {
    HeatingGeneration=genDiag,
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"VERIFIED",Array.Empty<string>(),"exact H5056")
};
var heatingElectric=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,M(3),
    "ÖNORM H 5056-1:2025-10 source-exact electric heat-pump drive — Z1");
var heatingGas=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,M(3),
    "ÖNORM H 5056-1:2025-10 source-exact gas heating — Z1");
var auxiliary=new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,M(1),"H5056 Aux") {
    NativeAuxiliaryComponents=new[]{
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_GENERATION","GENERATION",M(.2),"H5056 §13"),
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_HYDRONIC_DISTRIBUTION","DISTRIBUTION",M(.8),"H5056 §13")
    }
};
var ledger=new H5050EnergyCarrierLedger(new[]{heatingElectric,heatingGas,auxiliary});
var claim=new H5050NativeHeatPumpCandidate(H5050ScenarioKind.RealSiteClimate,"HeatingSystem-1","G1","G2","Z1",
    H5050EnergyCarrier.GaseousFossil,hp,backup,comp,source,fuel,auxHp,
    "EN15316-4-2:PHYSICAL_VERIFIED:standalone controlled test");
var unchanged=H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim},H5050ScenarioKind.RealReferenceClimate);
Check(ReferenceEquals(unchanged,ledger),"other H5050 scenario NEVER receives same-site physics");
var replaced=H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim},claim.Scenario);
Check(replaced.Flows.Count==ledger.Flows.Count,"bivalent native ledger preserves row count");
Near(replaced.Flows[0].EnergyKilowattHours[0],2,"compressor electricity replaces ONLY H5056 electric generator row");
Near(replaced.Flows[1].EnergyKilowattHours[0],2.5,"independently verified backup fuel replaces only fuel row");
Near(replaced.Flows[2].EnergyKilowattHours[0],.9,"generation aux replaces .2 with .1; distribution .8 untouched");
Near(replaced.Flows[2].NativeAuxiliaryComponents[1].MonthlyKilowattHours[0],.8,"distribution pump ownership unchanged");
Check(replaced.Flows[0].NativeGeneratorComponents.Single().GeneratorId=="G1","HP canonical ID is attached nonadditively");
Check(replaced.Flows[1].NativeGeneratorComponents.Single().GeneratorId=="G2","backup canonical ID is attached nonadditively");
Check(!replaced.Flows[0].NativeGeneratorComponents[0].SingleGeneratorTopologyVerified,"bivalent topology cannot masquerade as a single-generator plant");
H5050NativeAuxiliaryProvenance.Validate(replaced.Flows[2].EnergyKilowattHours,replaced.Flows[2].NativeAuxiliaryComponents);
Check(true,"replaced auxiliary exactly reconciles remaining H5056 components");
var initial=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,ledger,M(8),Z,Z,Z,100,true,"test"));
var final=new H5050ScenarioCalculator().Calculate(new(H5050ScenarioKind.RealSiteClimate,replaced,M(8),Z,Z,Z,100,true,"test"));
Near(initial.FinalEnergyDemand[0],7,"H5050 original electricity+fuel+auxiliary=7");
Near(final.FinalEnergyDemand[0],5.4,"H5050 EEB physically replaced (2+2.5+.9)");
Check(final.PrimaryEnergyDemand[0]!=initial.PrimaryEnergyDemand[0],"H5050 PEB re-evaluated from actual source ledger");
Check(final.CarbonDioxideEquivalentKilograms[0]!=initial.CarbonDioxideEquivalentKilograms[0],"H5050 CO2 re-evaluated from actual source ledger");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim,claim},claim.Scenario),"100","no multiple physical claims on zone");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim with{Source="FORGED"}},claim.Scenario),"103","no arbitrary authoring of HP replacement");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim with{HeatPumpUsefulKwh=M(7)}},claim.Scenario),"107","HP compressor/source conservation mandatory");
Check(H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},
    new[]{claim with{BackupFuelKwh=M(1.95)}},claim.Scenario).Flows[1].EnergyKilowattHours[0]==1.95,
    "condensing boiler LHV input below useful heat is not falsely rejected; independent source audit required");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim with{BackupGeneratorId="G1"}},claim.Scenario),"104","backup cannot reuse HP ID");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone},new[]{claim with{BackupGeneratorId=null}},claim.Scenario),"105","unclaimed backup cannot be silently dropped");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone with{HeatingGeneration=genDiag with{RequiredHeatingEnergy=M(9)}}},new[]{claim},claim.Scenario),"111","independent native generator inlet must equal both physical sources");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone with{UsefulDhwHeatDemandKilowattHours=M(1)}},new[]{claim},claim.Scenario),"110","DHW must not be smuggled into space heating source");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone with{Readiness=zone.Readiness with{Level=H5056ClosureLevel.TypedContractComplete}}},new[]{claim},claim.Scenario),"110","H5056 source-open blocks any change");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(ledger,new[]{zone,zone},new[]{claim},claim.Scenario),"109","shared zone not an exclusive national source");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(new(new[]{heatingElectric,auxiliary}),new[]{zone},new[]{claim},claim.Scenario),"113","no invented fuel row for backup");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(new(new[]{heatingElectric,heatingGas}),new[]{zone},new[]{claim},claim.Scenario),"118","no invented generator auxiliary if H5056 component missing");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(new(new[]{heatingElectric,heatingGas,auxiliary,
    new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.LiquidFossil,M(1),"OTHER")}),new[]{zone},new[]{claim},claim.Scenario),"116","foreign generator carrier not silently replaced");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(new(new[]{heatingElectric with { SourceId="MIXED/FALLBACK" },heatingGas,auxiliary}),new[]{zone},new[]{claim},claim.Scenario),"112","mixed fallback source cannot be treated as explicit H5056 generator carrier");
Reject(()=>H5050NativeHeatPumpReplacement.Apply(new(new[]{heatingElectric with { EnergyKilowattHours=M(4) },heatingGas,auxiliary}),new[]{zone},new[]{claim},claim.Scenario),"112","national native electricity must match its H5056 source");
var mono=claim with { BackupGeneratorId=null,BackupCarrier=null,BackupUsefulKwh=Z,BackupFuelKwh=Z };
var monoZone=zone with { HeatingGeneration=genDiag with{RequiredHeatingEnergy=hp},
    Ledger=normLedger with{GenerationFinalEnergyGaseousHeating=Z} };
var single=new H5050EnergyCarrierLedger(new[]{heatingElectric,auxiliary});
var singlePosted=H5050NativeHeatPumpReplacement.Apply(single,new[]{monoZone},new[]{mono},claim.Scenario);
Near(singlePosted.Flows[0].EnergyKilowattHours[0],2,"single HP no-backup route supports same native overwrite");
Check(singlePosted.Flows.Count==2,"single HP no ghost backup fuel row");
Check(singlePosted.Flows[0].NativeGeneratorComponents[0].SingleGeneratorTopologyVerified,"single HP topology may assert single generator");
// Calendar guard: never reinterpret initialization hours as annual measurements.
Reject(()=>En15316Part42NativePostingRuntime.Propose(new EawBuildingSystems(),
    new("NO",Array.Empty<En15316Part42BivalentHourlyRuntime.Plant>(),0,0,""),
    new("",Array.Empty<En15316Part4BoilerMonthlyRuntime.Generator>(),Array.Empty<En15316Part4BoilerMonthlyRuntime.NativeComparison>(),""),
    Enumerable.Repeat(1,12).ToArray(),1,12,true),"200","missing canonical annual month axis is rejected");
// Source-backed off state: standby power is NOT inferred from on-state auxiliary.
const string reference="PRODUCT:G1-MAP";
var map=new EawEn15316Part42PerformanceMap(new[]{
    new EawEn15316Part42MapPoint(0,30,3,8),new EawEn15316Part42MapPoint(10,30,5,12),
    new EawEn15316Part42MapPoint(0,50,2,6),new EawEn15316Part42MapPoint(10,50,4,10)},
    .4,.85,.1,"COMPRESSOR_ELECTRICITY_ONLY",reference) {
        MinimumContinuousFactorEvidenceReference="PRODUCT:G1-MIN",
        AuxiliaryPowerEvidenceReference="PRODUCT:G1-FAN"
    };
var frozen=new EawEn15316Part42FrozenHeatPump("G1",H5056GeneratorKind.HeatPump,
    H5056EnergyCarrier.Electricity,12,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,
    "OutdoorAir","Water",EawEn15316Part42Method.MethodA,
    EawEn15316Part42PerformanceSource.ManufacturerEN14511,"TYPE","USE","FUEL",
    "CLIMATE:CALCULATE_PREPARED_WEATHER/AIR_TEMPERATURE","HEATING_CURVE:HEATING:0/SINK",
    null,reference,false,new[]{"G1"},Array.Empty<string>(),"ZONE_MANAGER:FIXTURE") { PerformanceMap=map};
var off=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(frozen,0,0,1,null,null);
Check(off.Status=="HOLD_OFF_AND_STANDBY_AUXILIARIES_UNVERIFIED","OFF requires product-source consumption, never assumed zero");
var withOff=map with{OffStandbyAuxiliaryPowerKilowatts=.03,OffStandbyEvidenceReference="PRODUCT:G1-OFF"};
var sourcedOff=En15316Part42HeatPumpNumericalRuntime.EvaluateInterval(frozen with{PerformanceMap=withOff},0,0,2,null,null);
Check(sourcedOff.Status=="CALCULATED_OFF_SOURCE_BACKED_STANDBY","OFF with frozen product-backed standby can close");
Near(sourcedOff.CompressorElectricityKilowattHours!.Value,0,"OFF compressor does not consume electricity");
Near(sourcedOff.GeneratorAuxiliaryElectricityKilowattHours!.Value,.06,"OFF standby generator electricity integrated once");
Reject(()=>En15316Part42NativePostingRuntime.Propose(new EawBuildingSystems(),
    new("",Array.Empty<En15316Part42BivalentHourlyRuntime.Plant>(),0,0,""),
    new("",Array.Empty<En15316Part4BoilerMonthlyRuntime.Generator>(),Array.Empty<En15316Part4BoilerMonthlyRuntime.NativeComparison>(),""),
    Enumerable.Repeat(1,13).ToArray(),1,12,true),"200","calendar must contain all 12 months");
Check(En15316Part42NativePostingRuntime.Propose(null,
    new("",Array.Empty<En15316Part42BivalentHourlyRuntime.Plant>(),0,0,""),
    new("",Array.Empty<En15316Part4BoilerMonthlyRuntime.Generator>(),Array.Empty<En15316Part4BoilerMonthlyRuntime.NativeComparison>(),""),
    Array.Empty<int>(),0,0,false).Candidates.Count==0,"absent source graph cannot post to H5050");
// Full Stage6B4 proposal: MONTHLY amounts are derived from the already verified
// Stage6B3 hourly source, never from an independently re-run bivalent dispatch.
var proposalHp=frozen with {HeatPumpTypeCode="HP_TYPE_AIR_WATER",HeatPumpUseCode="HP_USE_ALL",HeatPumpFuelCode="HP_FUEL_EL"};
var physicalHp=new EawUniversalGenerator("G1",H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    12,null,null,.4,.5,null,H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,"From2025",
    "OutdoorAir","Water",true,false,"ZONE_MANAGER:HP") {En15316Part42HeatPump=proposalHp};
var physicalBackup=new EawUniversalGenerator("G2",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
    8,null,null,null,null,.8,null,"From2025",null,"Water",true,false,"ZONE_MANAGER:BACKUP") {En15316Part4Boiler=new EawEn15316Part4FrozenBoiler(
    "G2",H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,8,
    EawEn15316Part4BoilerDataRoute.ProductValues,"NaturalGas","BOILER","BURNER","CONTROL",
    "HEATING","ROOM","PRODUCT:G2",false,Array.Empty<string>(),Array.Empty<string>(),"ZONE_MANAGER:BACKUP")};
var bivalentPlant=new EawUniversalGenerationPlant(new[]{physicalHp,physicalBackup},
    new EawUniversalGenerationControl("Parallel","G1","G2",2,null),"ZONE_MANAGER:TEST");
var authored=new EawHeatGeneratorData(H5056GeneratorKind.HeatPump,H5056EnergyCarrier.Electricity,
    12,false,"HP","From2025",null,null,"OutdoorAir","Water",null,null,null,
    new H5056SystemOverrides(),true,"ZONE_MANAGER:TEST");
var heatData=new EawHeatingSystemData(new[]{new ZoneId("Z1")},null,null,null,authored,null,
    Array.Empty<H5056HeatingDhwDefinition>(),H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,true,"test")
    {ResolvedGenerationPlant=bivalentPlant};
var testSystems=new EawBuildingSystems{Heating=new[]{new EawHeatingSystem{IsPlaceholder=false,Data=heatData}}};
var hourly=Enumerable.Range(0,12).Select(j=>new En15316Part42BivalentHourlyRuntime.Hour(
    j,8,6,2,0,2,4,.1,2.5,.5,0,null,null,null,null,"VERIFIED_PHYSICAL_BALANCES_ONLY")).ToArray();
var physicalPlant=new En15316Part42BivalentHourlyRuntime.Plant(
    "HeatingSystem-1","G1","G2","COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY",hourly,
    72,24,0,24,48,1.2,30,6,null,null,null,"EXISTING_DISPATCH");
var physicalResult=new En15316Part42BivalentHourlyRuntime.Result("COMPLETE_PHYSICAL_DIAGNOSTIC_ONLY",
    new[]{physicalPlant},12,0,"EXISTING_DISPATCH");
var boilerMonths=Enumerable.Range(1,12).Select(m=>new En15316Part4BoilerMonthlyRuntime.Month(
    m,true,2,.5,0,0,2.5,0,0,0,0)).ToArray();
var verifiedBoilers=new En15316Part4BoilerMonthlyRuntime.Result("PHYSICAL_12_MONTHS_ONLY_NO_H505X_POSTING",
    new[]{new En15316Part4BoilerMonthlyRuntime.Generator("HeatingSystem-1","G2",
        "ALL_12_MONTHS_PHYSICAL_VERIFIED_NO_NATIONAL_POSTING",boilerMonths,"PRODUCT:G2")},
    Array.Empty<En15316Part4BoilerMonthlyRuntime.NativeComparison>(),"audit");
var cal=Enumerable.Range(1,12).ToArray();
var proposals=En15316Part42NativePostingRuntime.Propose(testSystems,physicalResult,verifiedBoilers,cal,0,12,true);
Console.WriteLine("PROPOSAL HOLDS: "+string.Join(";",proposals.Holds));
Check(proposals.Candidates.Count==1,"existing hourly dispatch and independently audited backup produce one national proposal");
Near(proposals.Candidates[0].CompressorElectricityKwh[0],2,"proposal month comes only from original physical compressor");
Near(proposals.Candidates[0].BackupFuelKwh[0],2.5,"proposal boiler fuel agrees with independently audited EN4-1 monthly source");
Check(En15316Part42NativePostingRuntime.Propose(testSystems,physicalResult,verifiedBoilers,cal,0,12,false)
    .Candidates.Count==0,"no national thermal rebase means no H5050 proposal");
Check(En15316Part42NativePostingRuntime.Propose(testSystems,physicalResult,
    verifiedBoilers with {Generators=Array.Empty<En15316Part4BoilerMonthlyRuntime.Generator>()},
    cal,0,12,true).Candidates.Count==0,"unverified boiler backup fuel cannot be posted to national ledger");
Check(En15316Part42NativePostingRuntime.Propose(testSystems,
    physicalResult with {Plants=new[]{physicalPlant with{Status="HOLD_INCOMPLETE_HP_PERFORMANCE"}}},
    verifiedBoilers,cal,0,12,true).Candidates.Count==0,"unresolved HP ON/OFF hours cannot supply a complete yearly certificate");
Check(En15316Part42NativePostingRuntime.Propose(testSystems,physicalResult,verifiedBoilers,
    new[]{1}.Concat(cal).ToArray(),1,12,true).Candidates.Count==1,
    "initialization hour is excluded and preserves the canonical monthly year");
Console.WriteLine($"STAGE6B4_TESTS_PASS={n}");
