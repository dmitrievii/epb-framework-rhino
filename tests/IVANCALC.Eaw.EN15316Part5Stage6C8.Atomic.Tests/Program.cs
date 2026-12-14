using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

int n=0;
void Check(bool v,string message){if(!v)throw new Exception("FAIL: "+message);n++;}
void Near(double actual,double expected,string msg)=>Check(double.IsFinite(actual)&&
    Math.Abs(actual-expected)<1e-8*Math.Max(1,Math.Abs(expected)),msg+" "+actual+"/"+expected);
void Reject(Action f,string code)
{
    try{f();throw new Exception("DID NOT REJECT "+code);}
    catch(InvalidOperationException e){Check(e.Message.Contains("EN15316-5-6C8-"+code,StringComparison.Ordinal),code+": "+e.Message);}
}
MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Repeat(x,12));
var z=M(0);
var sys=new H5056MonthlySystemLedger(z,z,z,z,z,z,z,z,z,z,M(3),z,M(5),z,z,z,z,z,M(.9),z,z,null,z,z);
var aux=new H5056AuxiliaryEnergyDiagnostics("STAGE6C8:EXPLICIT",true,
    z,z,z,z,z,z,M(.8),z,z,M(.1),M(.9),z,z,M(.9),z,z,z,z,Array.Empty<H5056AuxiliaryEnergyMonthDiagnostic>());
var fb=new H5056FinalBalanceDiagnostics(M(7),z,new double[12],new double[12],z,z,z,z,"STAGE6C8-ORIGINAL");
var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("Z1"),
    H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler,M(7),z,z,M(7.9),M(.9),sys,true,true,"C8 original")
{FinalBalance=fb,AuxiliaryEnergy=aux,Section17Indicators=new(.09,0,0,"ORIGINAL"),
    Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"VERIFIED",Array.Empty<string>(),"C8"),
    ExecutionProfileId=H5056ExecutionProfiles.ReconciledProduction.ProfileId};
var breakdown=new H5056RecoverableDhwBreakdown(100,0,0,0,0,0,50,0,"none","none",0,0,0);
var pre=new H5056ZonePreBalanceResult(new ZoneId("Z1"),new UsageProfileId("UP"),zone.Preset,100,100,z,z,breakdown,"C8");
var original=new H5056HeatingDhwResult(new(new[]{pre},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),
    new[]{zone},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
var e=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,M(3),
    "ÖNORM H 5056-1:2025-10 source-exact HP");
var g=new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,M(5),
    "ÖNORM H 5056-1:2025-10 source-exact boiler");
H5050MonthlyEnergyFlow Auxiliary(MonthlyValues<EnergyKWh> value,MonthlyValues<EnergyKWh> gen)=>
    new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,value,"H5056:source-exact auxiliary")
    {NativeAuxiliaryComponents=new[]{
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_GENERATION","GEN",gen,"C8 physical"),
        new H5050NativeAuxiliaryComponent("H5056/Z1/HEATING_HYDRONIC_DISTRIBUTION","DIST",M(.8),"H5056 §13")}};
var other=new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,M(1),"Other:unchanged");
var old=new H5050EnergyCarrierLedger(new[]{e,g,Auxiliary(M(.9),M(.1)),other});
var months=Enumerable.Range(0,12).Select(i=>new EawUnifiedStorageMonthEvidence(
    i,10,10,0,8,7,0,1,.15,
    new Dictionary<string,double>{{"Electricity",2},{"GaseousFuel",2.5}})
{
    SourceAcceptedHeatByDeviceKwh=new Dictionary<string,double>{{"HP",6},{"BOILER",2}},
    DeviceCarrierReceipts=new[]{new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",2,"HP calculated"),
        new EawUnifiedStorageDeviceCarrierReceipt("BOILER","GaseousFuel",2.5,"boiler calculated")}
}).ToArray();
var physical=new EawUnifiedStoragePhysicalEvidence(new ZoneId("Z1"),"TANK",2025,
    ClimateBasis.Site,true,months,"FROZEN");
physical.Validate();Check(true,"source-specific physical evidence");
var binding=new H5056UnifiedStorageAtomicBinding(H5050ScenarioKind.RealSiteClimate,
    new ZoneId("Z1"),"TANK","SYSTEM",new[]{
        new H5056UnifiedStorageDeviceBinding("HP",H5050EnergyCarrier.Electricity,M(4),z,"HP:COP"),
        new H5056UnifiedStorageDeviceBinding("BOILER",H5050EnergyCarrier.GaseousFossil,z,M(.5),"BOILER:loss")
    },"FROZEN");
var def=new H5056HeatingDhwDefinition(new ZoneId("Z1"),zone.Preset,"SYSTEM")
{
    HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:1000,SourceId:"C8")
        {PhysicalStorageId="TANK"},
    StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.SpaceHeating,
        "TANK:water",1000,"BoilerRoom","C8") {PhysicalStorageId="TANK"}}
};
H5050EnergyCarrierLedger Rebuild(H5056HeatingDhwResult h)
{
    var zz=h.Zones.Single();
    return new(new[]{e with{EnergyKilowattHours=zz.Ledger.GenerationFinalEnergyElectricityHeating},
        g with{EnergyKilowattHours=zz.Ledger.GenerationFinalEnergyGaseousHeating},
        Auxiliary(zz.Ledger.AuxiliaryEnergyHeating,zz.AuxiliaryEnergy!.HeatingGenerationAuxiliary),other});
}
var hpProof=new H5050NativeHeatPumpCandidate(H5050ScenarioKind.RealSiteClimate,"SYSTEM",
    "HP","BOILER","Z1",H5050EnergyCarrier.GaseousFossil,M(6),M(2),M(2),M(4),M(2.5),M(.15),
    "EN15316-4-2:PHYSICAL_VERIFIED:Stage6C8 independently dispatched fixture");
var result=H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding,def,Rebuild,new[]{hpProof});
Check(result.Proof.Contains("ATOMIC"),"atomic status");
Near(result.H5056.Zones.Single().FinalBalance!.HeatingComponentKilowattHours[0],4.5,"H5056 generation carrier reconciled");
Near(result.H5056.Zones.Single().HeatingEnergyDemandKilowattHours[0],5.45,"H5056 complete new HEB");
Near(result.H5056.Zones.Single().HeatingTechnologyEnergyDemandKilowattHours[0],2.45,"H5056 Eq320 HTEB");
Near(result.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.HeatingAuxiliary).EnergyKilowattHours[0],.95,"pump exactly once");
Near(result.H5050.Flows.Single(x=>x.Carrier==H5050EnergyCarrier.Electricity&&x.Use==H5050EnergyUse.SpaceHeating).EnergyKilowattHours[0],2,"HP electricity");
Near(result.H5050.Flows.Single(x=>x.Carrier==H5050EnergyCarrier.GaseousFossil&&x.Use==H5050EnergyUse.SpaceHeating).EnergyKilowattHours[0],2.5,"boiler fuel");
Near(result.H5050.Flows.Single(x=>x.Use==H5050EnergyUse.Lighting).EnergyKilowattHours[0],1,"unrelated lighting preserved");
Near(original.Zones.Single().HeatingEnergyDemandKilowattHours[0],7.9,"original source immutable");
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding with{PhysicalStorageId="WRONG"},def,Rebuild,new[]{hpProof}),"IDENTITY");
var cross=months.ToArray();cross[0]=cross[0] with{HeatingDeliveredKwh=6.8,DhwDeliveredKwh=.2};
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical with{Months=cross},binding,def,Rebuild,new[]{hpProof}),"SHARED-SERVICE");
var bad=months.ToArray();bad[0]=bad[0] with{DeviceCarrierReceipts=new[]{
    new EawUnifiedStorageDeviceCarrierReceipt("HP","Electricity",3,"tampered"),
    new EawUnifiedStorageDeviceCarrierReceipt("BOILER","GaseousFuel",2.5,"boiler")}};
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical with{Months=bad},binding,def,Rebuild,new[]{hpProof}),"CARRIER-TOTAL");
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding with{Devices=binding.Devices.Take(1).ToArray()},def,Rebuild,new[]{hpProof}),"DEVICE-COVERAGE");
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding,def,
    h=>Rebuild(h) with {Flows=new[]{e with{EnergyKilowattHours=M(4)},g,Auxiliary(M(.95),M(.15)),other}},new[]{hpProof}),"REPLAY-CARRIER");
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding,def,
    h=>Rebuild(h) with {Flows=Rebuild(h).Flows.Select(x=>x.Use==H5050EnergyUse.Lighting?
        x with{EnergyKilowattHours=M(100)}:x).ToArray()},new[]{hpProof}),"UNRELATED");
Reject(()=>H5056UnifiedStorageAtomicClosure.Apply(original,old,physical,binding,def,Rebuild),"SOURCE-VERIFICATION");
Console.WriteLine($"PASS {n}/{n} EN15316-5 Stage6C8 atomic H5056/H5050 checks");
