using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Diagnostics;

int passed=0;
void Ok(bool condition,string label){if(!condition)throw new Exception("FAILED: "+label);passed++;Console.WriteLine("PASS "+label);}
void Close(double a,double b,string label)=>Ok(double.IsFinite(a)&&Math.Abs(a-b)<1e-10*Math.Max(1,Math.Abs(b)),label);
void Reject(Action action,string code)
{
    try { action();throw new Exception("NOT REJECTED "+code); }
    catch(InvalidOperationException x)
    {Ok(x.Message.StartsWith("EN45-6E3-"+code+":",StringComparison.Ordinal),"REJECT "+code+" "+x.Message);}
}
MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Repeat(x,12));
var zero=M(0);
var factor=new En15316Part45Factor("GRID_INPUT",1.3,.3,1.6,.18,
    En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,"SUPPLIER:GRID");
var author=new En15316Part45DistrictAuthoring("DES_A","SYSTEM_SET_A","BUILDING_METER_A","NETWORK_A","SUPPLIER_A",
    En15316Part45DistrictCarrier.DistrictHeating,En15316Part45CalculationMethod.SimplifiedSingleOutput,
    En15316Part45EvidenceBasis.MeasuredExistingThreeYears,En15316Part45TimeStep.Monthly,3,"MEASUREMENTS:2023-25",
    "ZONE_MANAGER:SYSTEM_SET_A","NATIONAL:AT2025_DISTRICT_CLASSIFICATION","M1-7:DECLARED","M3-6:EXTERNAL_NETWORK",
    En15316Part45ChpAllocation.NotApplicable,null,null,null,null,"SUPPLIER:SOURCE",
    new[]{factor},new[]{"EXTERNAL_PLANT"},new[]{"EXTERNAL_PUMP"},new[]{"BUILDING_PUMP"});
var frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(author);
var receipts=Enumerable.Range(0,12).Select(i=>new En15316Part45DeliveryRequest(author.DistrictEnergySystemId,
    author.BuildingDeliveryMeterId,author.DistrictNetworkBoundaryId,H5050ScenarioKind.RealSiteClimate.ToString(),
    En15316Part45TimeStep.Monthly,720,5,"METER:2026-"+(i+1).ToString("D2"),"Z1")).ToArray();
var values=Enumerable.Range(0,12).Select(i=>En15316Part45NumericalDistrictEnergy.CalculateSimplified(
    frozen,receipts[i],new[]{new En15316Part45NumericalCarrierInput(factor,6,"SUPPLIER:INPUT")},
    districtDistributionLossKWh:.5)).ToArray();
var site=new H5050NativeDistrictEnergyCandidate(H5050ScenarioKind.RealSiteClimate,"Z1",frozen,receipts,values,
    H5050EnergyCarrier.DistrictHeatRenewable,"NATIONAL:AT2025_DISTRICT_CLASSIFICATION/EXPLICIT_DISTRICT_SUPPLIER_CATEGORY")
{ MonthPeriodKeys=Enumerable.Range(1,12).Select(m=>"2026-"+m.ToString("D2")).ToArray() };
var refReceipts=receipts.Select(x=>x with {ClimateScenarioId=H5050ScenarioKind.RealReferenceClimate.ToString(),
    MeterOrDesignDataReceipt=x.MeterOrDesignDataReceipt+"/REFERENCE"}).ToArray();
var refResults=refReceipts.Select((x,i)=>values[i] with {ClimateScenarioId=x.ClimateScenarioId}).ToArray();
var reference=site with{Scenario=H5050ScenarioKind.RealReferenceClimate,MonthlyDeliveries=refReceipts,MonthlyIndicators=refResults};
var inputs=new[]{site,reference};
var ledger=new H5050EnergyCarrierLedger(new []{
    new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.DistrictHeatNonRenewable,M(2),"H5056 heating"),
    new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.DistrictHeatNonRenewable,M(3),"H5056 DHW"),
    new H5050MonthlyEnergyFlow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,M(.4),"H5056 BUILDING PUMP"),
    new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,M(.25),"H5059")
});
var hLedger=new H5056MonthlySystemLedger(zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,zero,null,zero,zero);
var final=new H5056FinalBalanceDiagnostics(M(2),M(3),new double[12],new double[12],zero,zero,zero,zero,"H5056:VERIFIED");
var zone=new H5056ZoneHeatingDhwSystemResult(new ZoneId("Z1"),H5056HeatingDhwPreset.EfhDistrictHeating70_55,
    zero,zero,zero,M(5),M(5),hLedger,true,true,"H5056:VERIFIED") {
    FinalBalance=final,Readiness=new(H5056ClosureLevel.EquationChainRecertified,true,"CLOSED",Array.Empty<string>(),"CLOSED")
};
var heating=new H5056HeatingDhwResult(new H5056DhwPreBalanceResult(Array.Empty<H5056ZonePreBalanceResult>(),Array.Empty<Diagnostic>()),
    new []{zone},Array.Empty<Diagnostic>());
H5050EnergyCarrierLedger Run(H5050NativeDistrictEnergyCandidate candidate,H5050EnergyCarrierLedger? l=null,H5056HeatingDhwResult? h=null) =>
    H5050NativeDistrictEnergyCoupling.Apply(l??ledger,h??heating,new[]{candidate},candidate.Scenario);

H5050NativeDistrictEnergyCoupling.ValidateClimatePair(inputs);
Ok(true,"site/reference physical pair independently identified");
var result=Run(site);
Close(result.AnnualImportedKilowattHours,ledger.AnnualImportedKilowattHours,"H5050 input energy invariant");
Close(result.AnnualExportedKilowattHours,ledger.AnnualExportedKilowattHours,"H5050 export invariant");
Ok(result.Flows.Count==ledger.Flows.Count,"no new energy rows");
Ok(result.Flows.Take(2).All(x=>x.Carrier==H5050EnergyCarrier.DistrictHeatRenewable),"national district heat classification");
Ok(result.Flows.Skip(2).SequenceEqual(ledger.Flows.Skip(2)),"internal building pump and lights unchanged");
Ok(ledger.Flows.Take(2).All(x=>x.Carrier==H5050EnergyCarrier.DistrictHeatNonRenewable),"original national ledger immutable");
Ok(result.DistrictEnergyBoundaryEvidence.Count==1,"exactly one supplier lineage record");
var proof=result.DistrictEnergyBoundaryEvidence.Single();
Ok(proof.SupplierId=="SUPPLIER_A" && proof.DistrictNetworkBoundaryId=="NETWORK_A" &&
    proof.BuildingDeliveryMeterId=="BUILDING_METER_A","physical supplier/network/meter identities preserved");
Close(proof.BuildingMeterKilowattHours.AnnualSum,60,"12 monthly physical receipts total");
Ok(proof.SupplierMonthlyIndicators.Count==12,"twelve independently calculated supplier factors");
Ok(proof.MonthPeriodKeys.Count==12 && proof.MonthPeriodKeys[0]=="2026-01" && proof.MonthPeriodKeys[11]=="2026-12", "supplier period lineage retained");
Close(proof.SupplierMonthlyIndicators[0].TotalPrimaryFactor,values[0].TotalPrimaryFactor,"supplier PEF preserved, not national PEF");
Close(H5050ConversionFactorCatalog.Resolve(result.Flows[0].Carrier).PrimaryTotal,1.27,"national AT2025 primary factor selected independently");
Ok(proof.SupplierMonthlyIndicators[0].TotalPrimaryFactor!=1.27,"supplier factor not silently substituted as national factor");
Ok(proof.Status.Contains("NO_EXTERNAL_NETWORK_POSTING",StringComparison.Ordinal),"no external generator fuel and losses posted");
var resultRef=Run(reference);
Close(resultRef.AnnualImportedKilowattHours,ledger.AnnualImportedKilowattHours,"reference climate input conserved");
Ok(resultRef.DistrictEnergyBoundaryEvidence.Single().Scenario==H5050ScenarioKind.RealReferenceClimate,"reference climate evidence distinct");
Ok(ReferenceEquals(ledger,H5050NativeDistrictEnergyCoupling.Apply(ledger,heating,Array.Empty<H5050NativeDistrictEnergyCandidate>(),H5050ScenarioKind.RealSiteClimate)),"empty candidates no-op exactly");
Ok(ReferenceEquals(ledger,H5050NativeDistrictEnergyCoupling.Apply(ledger,heating,new[]{site},H5050ScenarioKind.AllowableSiteClimate)),"allowable state no-op");
Reject(()=>Run(site with {MonthlyDeliveries=receipts.Take(11).ToArray()}),"MONTHS");
Reject(()=>Run(site with {MonthPeriodKeys=Array.Empty<string>()}),"MONTHS");
Reject(()=>Run(site with {MonthPeriodKeys=Enumerable.Repeat("2026-01",12).ToArray()}),"MONTH_KEYS");
Reject(()=>Run(site with {MonthPeriodKeys=Enumerable.Range(1,12).Select(i=>"2025-"+i.ToString("D2")).ToArray()}),"MONTH_RECEIPT");
Reject(()=>Run(site with {MonthlyIndicators=values.Take(11).ToArray()}),"MONTHS");
Reject(()=>Run(site with {ZoneId="Z2"}),"H5056_OWNER");
Reject(()=>Run(site with {NationalCarrier=null}),"NATIONAL_SOURCE");
Reject(()=>Run(site with {NationalCarrier=H5050EnergyCarrier.Electricity}),"NATIONAL_SOURCE");
Reject(()=>Run(site with {NationalCarrierSelectionReference="EN15316-4-5/RER=0.8"}),"NATIONAL_SOURCE");
Reject(()=>Run(site with {NationalCarrierSelectionReference="NATIONAL:OTHER_COUNTRY"}),"NATIONAL_SOURCE");
Reject(()=>Run(site with {Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(author with {DeliveredCarrier=En15316Part45DistrictCarrier.DistrictCooling})}),"COOLING_CARRIER_HOLD");
Reject(()=>Run(site with {Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(author with {TimeStep=En15316Part45TimeStep.Annual})}),"TIME_STEP");
try { Run(site with {MonthlyDeliveries=receipts.Select((x,i)=>i==0?x with{BuildingDeliveryMeterId="OTHER"}:x).ToArray()});throw new Exception("meter mismatch accepted"); }
catch(InvalidOperationException ex){Ok(ex.Message.StartsWith("EN45-6E1-D01:",StringComparison.Ordinal),"frozen meter identity mandatory");}

Reject(()=>Run(site with {MonthlyDeliveries=receipts.Select((x,i)=>i==0?x with{ClimateScenarioId="WRONG"}:x).ToArray()}),"RECEIPT_ID");
Reject(()=>Run(site with {MonthlyIndicators=values.Select((x,i)=>i==0?x with{BuildingDeliveryMeterId="WRONG"}:x).ToArray()}),"RECEIPT_ID");
Reject(()=>Run(site with {MonthlyDeliveries=receipts.Select((x,i)=>i==0?x with{BuildingServiceOwnerId="Z2"}:x).ToArray()}),"RECEIPT_OWNER");
Reject(()=>Run(site with {MonthlyDeliveries=receipts.Select((x,i)=>i==0?x with{DeliveredKilowattHours=6}:x).ToArray()}),"NETWORK_BALANCE");
Reject(()=>Run(site with {MonthlyIndicators=values.Select((x,i)=>i==0?x with{GenerationOutputKilowattHours=3}:x).ToArray()}),"NETWORK_BALANCE");
Reject(()=>Run(site with {MonthlyIndicators=values.Select((x,i)=>i==0?x with{NonRenewablePrimaryFactor=double.NaN}:x).ToArray()}),"INDICATORS");
Reject(()=>Run(site with {MonthlyDeliveries=receipts.Select((x,i)=>i==0?x with{DeliveredKilowattHours=4.9}:x).ToArray(),
 MonthlyIndicators=values.Select((x,i)=>i==0?x with{DeliveredKilowattHours=4.9}:x).ToArray()}),"H5056_METER");
Reject(()=>Run(site,ledger with {Flows=ledger.Flows.Concat(new[]{ledger.Flows[0]}).ToArray()}),"H5050_LINES");
Reject(()=>Run(site,ledger with {Flows=ledger.Flows.Where(x=>x.Use!=H5050EnergyUse.DomesticHotWater).ToArray()}),"H5050_SERVICE");
Reject(()=>Run(site,ledger with {Flows=ledger.Flows.Select((x,i)=>i==0?x with{EnergyKilowattHours=M(1.9)}:x).ToArray()}),"H5050_SERVICE");
Reject(()=>Run(site,result),"DOUBLE_BOUNDARY");
Reject(()=>Run(site,h:heating with {Zones=new[]{zone with {CompleteHeatingEnergyDemandCalculated=false}}}),"H5056_SOURCE");
Reject(()=>Run(site,h:heating with {Zones=new[]{zone with {NativeGeneratorIdentity=new H5056NativeGeneratorIdentity(
 "SYS","G",new ZoneId("Z1"),H5056GeneratorKind.Boiler,H5056EnergyCarrier.DistrictHeat,true,false,"FROZEN")}}}),"ONSITE_DUP");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site}),"CLIMATE_PAIR");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,site}),"CLIMATE_PAIR");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,reference with {ZoneId="Z2"}}),"ZONE_PAIR");
Reject(()=>H5050NativeDistrictEnergyCoupling.Apply(ledger,heating,new[]{site,site},H5050ScenarioKind.RealSiteClimate),"MULTI_OWNER");
Reject(()=>H5050NativeDistrictEnergyCoupling.Apply(ledger,heating,new[]{site with {Scenario=H5050ScenarioKind.AllowableSiteClimate}},H5050ScenarioKind.AllowableSiteClimate),"SCENARIO");
for(int i=0;i<12;i++)
{
    Close(proof.BuildingMeterKilowattHours[i],receipts[i].DeliveredKilowattHours,"monthly meter "+(i+1));
    Close(result.Flows[0].EnergyKilowattHours[i]+result.Flows[1].EnergyKilowattHours[i],
        proof.BuildingMeterKilowattHours[i],"monthly native carrier closure "+(i+1));
    Close(proof.SupplierMonthlyIndicators[i].KgCo2PerKilowattHour,values[i].KgCo2PerKilowattHour,"monthly supplier CO2 "+(i+1));
}
Console.WriteLine($"STAGE6E3 PASS {passed}/{passed}");

// STAGE 6E.4: independent, explicitly sourced monthly meters feeding two zones of
// the SAME external supplier network. No artificial energy-share coefficient is used.
var a2=author with{DistrictEnergySystemId=author.DistrictEnergySystemId,BuildingDeliveryMeterId="BUILDING_METER_B",
 SystemSetId="SYSTEM_SET_B",SourceProvenance="ZONE_MANAGER:SYSTEM_SET_B"};
var frozen2=En15316Part45FrozenDistrictEnergyValidator.Freeze(a2);
var z2=zone with{ZoneId=new ZoneId("Z2"),FinalBalance=final with{
 HeatingComponentKilowattHours=M(1),DhwComponentKilowattHours=M(4)}};
var dz2=Enumerable.Range(0,12).Select(i=>new En15316Part45DeliveryRequest(
 a2.DistrictEnergySystemId,a2.BuildingDeliveryMeterId,a2.DistrictNetworkBoundaryId,
 H5050ScenarioKind.RealSiteClimate.ToString(),En15316Part45TimeStep.Monthly,720,5,
 "METER:2026-"+(i+1).ToString("D2"),"Z2")).ToArray();
var i2=dz2.Select(d=>En15316Part45NumericalDistrictEnergy.CalculateSimplified(
 frozen2,d,new[]{new En15316Part45NumericalCarrierInput(factor,6,"SUPPLIER:INPUT")},
 districtDistributionLossKWh:.5)).ToArray();
var site2=new H5050NativeDistrictEnergyCandidate(H5050ScenarioKind.RealSiteClimate,"Z2",frozen2,
 dz2,i2,H5050EnergyCarrier.DistrictHeatRenewable,
 "NATIONAL:AT2025_DISTRICT_CLASSIFICATION/EXPLICIT_DISTRICT_SUPPLIER_CATEGORY")
 {MonthPeriodKeys=Enumerable.Range(1,12).Select(m=>"2026-"+m.ToString("D2")).ToArray()};
var dz2ref=dz2.Select(d=>d with{ClimateScenarioId=H5050ScenarioKind.RealReferenceClimate.ToString(),
 MeterOrDesignDataReceipt=d.MeterOrDesignDataReceipt+"/REFERENCE"}).ToArray();
var ref2=site2 with{Scenario=H5050ScenarioKind.RealReferenceClimate,
 MonthlyDeliveries=dz2ref,MonthlyIndicators=i2.Select((x,i)=>x with{
 ClimateScenarioId=H5050ScenarioKind.RealReferenceClimate.ToString()}).ToArray()};
var multiH=heating with{Zones=new[]{zone,z2}};
var multiLedger=ledger with{Flows=new[]{
 new H5050MonthlyEnergyFlow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.DistrictHeatNonRenewable,M(3),"H5056 all heat"),
 new H5050MonthlyEnergyFlow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.DistrictHeatNonRenewable,M(7),"H5056 all DHW"),
 ledger.Flows[2],ledger.Flows[3]}};
H5050EnergyCarrierLedger Multi(params H5050NativeDistrictEnergyCandidate[] candidates) =>
 H5050NativeDistrictEnergyCoupling.Apply(multiLedger,multiH,candidates,H5050ScenarioKind.RealSiteClimate);
H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,reference,site2,ref2});
Ok(true,"two independent site/reference climate pairs with same external supplier network");
var combined=Multi(site,site2);
Ok(combined.DistrictEnergyBoundaryEvidence.Count==2,"per-zone meter and factor evidence retained separately");
Close(combined.AnnualImportedKilowattHours,multiLedger.AnnualImportedKilowattHours,"multizone national imported energy invariant");
Close(combined.AnnualExportedKilowattHours,multiLedger.AnnualExportedKilowattHours,"multizone exported energy invariant");
Ok(combined.Flows.Count==multiLedger.Flows.Count,"multizone no extra energy flow posted");
Ok(combined.Flows.Skip(2).SequenceEqual(multiLedger.Flows.Skip(2)),"auxiliary and lighting remain unchanged");
Ok(combined.Flows.Take(2).All(x=>x.Carrier==H5050EnergyCarrier.DistrictHeatRenewable),"uniform national district carrier classification");
Ok(combined.DistrictEnergyBoundaryEvidence.Select(x=>x.BuildingDeliveryMeterId).Distinct().Count()==2,"two different meter identities");
Ok(combined.DistrictEnergyBoundaryEvidence.All(x=>x.DistrictNetworkBoundaryId=="NETWORK_A" && x.DistrictEnergySystemId=="DES_A"),"one external energy system and network shared, no duplicate network loss");
Close(combined.DistrictEnergyBoundaryEvidence.Sum(x=>x.BuildingMeterKilowattHours.AnnualSum),120,"all physical meter energy summed once");
Ok(multiLedger.Flows.Take(2).All(x=>x.Carrier==H5050EnergyCarrier.DistrictHeatNonRenewable),"source ledger immutable after multi apply");
Reject(()=>Multi(site,site),"MULTI_OWNER");
Reject(()=>Multi(site),"AGGREGATE_OWNER");
Reject(()=>Multi(site,site2 with{NationalCarrier=H5050EnergyCarrier.DistrictHeatChp}),"MIXED_CLASS_HOLD");
Reject(()=>Multi(site,site2 with{MonthPeriodKeys=Enumerable.Range(1,12).Select(m=>"2027-"+m.ToString("D2")).ToArray()}),"PERIOD_MISMATCH");
Reject(()=>Multi(site,site2 with{MonthlyIndicators=i2.Select((x,i)=>i==0?x with{
 NonRenewablePrimaryFactor=x.NonRenewablePrimaryFactor+.1}:x).ToArray()}),"NETWORK_FACTOR");
Reject(()=>Multi(site,site2 with{Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a2 with{
 NationalChoiceSheetReference="NATIONAL:ANOTHER_SHEET"})}),"NATIONAL_SHEET_HOLD");

Reject(()=>Multi(site,site2 with{Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a2 with{
 BuildingDeliveryMeterId=author.BuildingDeliveryMeterId})}),"METER_COLLISION");
Reject(()=>H5050NativeDistrictEnergyCoupling.Apply(multiLedger with{Flows=multiLedger.Flows.Select((f,i)=>
 i==0?f with{EnergyKilowattHours=M(3.01)}:f).ToArray()},multiH,new[]{site,site2},
 H5050ScenarioKind.RealSiteClimate),"H5050_METER");
Reject(()=>Multi(site,site2 with{Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a2 with{
 DeliveredCarrier=En15316Part45DistrictCarrier.DistrictCooling})}),"COOLING_CARRIER_HOLD");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,reference,site2}),"CLIMATE_PAIR");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,reference,site2,site2}),"CLIMATE_PAIR");
Reject(()=>H5050NativeDistrictEnergyCoupling.ValidateClimatePair(new[]{site,reference,site2,ref2 with{
 NationalCarrier=H5050EnergyCarrier.DistrictHeatChp}}),"ZONE_PAIR");
for(int month=0;month<12;month++)
{
 Close(combined.DistrictEnergyBoundaryEvidence.Sum(x=>x.BuildingMeterKilowattHours[month]),10,
  "two independent building meters month "+(month+1));
 Close(combined.Flows.Take(2).Sum(x=>x.EnergyKilowattHours[month]),10,
  "national total equals summed zone service months "+(month+1));
}
Console.WriteLine($"STAGE6E4 MULTIZONE + REGRESSION PASS {passed}/{passed}");
