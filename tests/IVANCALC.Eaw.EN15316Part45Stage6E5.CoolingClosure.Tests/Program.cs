using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Epb.Core.TechnicalSystems;

int passed=0;
void Ok(bool b,string s) {if(!b)throw new Exception("FAIL: "+s);passed++;Console.WriteLine("PASS "+s);}
void Near(double a,double b,string s) => Ok(double.IsFinite(a)&&Math.Abs(a-b)<1e-9,s);
void Reject(Action action,string tag)
{
    try {action();throw new Exception("FAIL UNREJECTED "+tag);}
    catch(InvalidOperationException ex) {Ok(ex.Message.Contains(tag,StringComparison.Ordinal),"REJECT "+tag);}
}
MonthlyValues<EnergyKWh> M(double value) => new(Enumerable.Repeat(value,12));
var zero=M(0);
var cool = M(5);
var aux = M(.2);
H5058Eq61To64FinalLedger Eq61(MonthlyValues<EnergyKWh> compressor,
    MonthlyValues<EnergyKWh> absorption,MonthlyValues<EnergyKWh> chilled)
{
    var q = M(compressor[0]+absorption[0]+chilled[0]+.2);
    return new(compressor,absorption,zero,aux,zero,zero,zero,chilled,q,zero,
        compressor.AnnualSum,absorption.AnnualSum,0,aux.AnnualSum,0,0,0,chilled.AnnualSum,
        q.AnnualSum,100,q.AnnualSum/100,aux.AnnualSum,aux.AnnualSum/100,true,"TEST","EXPLICIT_H5058_SERIES");
}
H5058ZoneResult Zone(string id,H5058CoolingSystemKind kind,H5050EnergyCarrier carrier,
    H5058Eq61To64FinalLedger final) =>
    new(new ZoneId(id),kind,cool,zero,final.MonthlyDistrictCoolingEnergy,aux,zero,
        final.MonthlyCoolingEnergyDemand,carrier,true,"H5058:SOURCE_CLOSED") {Eq61To64=final};
var z = Zone("Z1",H5058CoolingSystemKind.DistrictCooling,
    H5050EnergyCarrier.DistrictCoolingUnrated,Eq61(zero,zero,cool));
var r = new H5058CoolingResult(new[]{z},Array.Empty<Diagnostic>(),true,true);
var transfer = new H5058CoolingCalculator().ToH5050Transfer(r);
Ok(transfer.CarrierResolvedFlows!.Count==2,"H5058 carries district cooling and electric auxiliaries separately");
var physicalFlow=transfer.CarrierResolvedFlows.Single(x=>x.Carrier==H5050EnergyCarrier.DistrictCoolingUnrated);
Near(physicalFlow.EnergyKilowattHours.AnnualSum,60,"physical district chilling energy retained, unconverted");
Near(transfer.CarrierResolvedFlows.Single(x=>x.Carrier==H5050EnergyCarrier.Electricity).EnergyKilowattHours.AnnualSum,2.4,"building auxiliary electricity separated");
Near(transfer.CarrierResolvedFlows.Sum(x=>x.EnergyKilowattHours.AnnualSum),62.4,"physical H5058 to H5050 ledger conservation");
Reject(()=>H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.DistrictCoolingUnrated),"COOLING_CARRIER_HOLD");
Reject(()=>H5050MonthlyConversionFactorCatalog.Resolve(H5050EnergyCarrier.DistrictCoolingUnrated),"COOLING_CARRIER_HOLD");
var input = new H5050ScenarioInput(H5050ScenarioKind.RealSiteClimate,
    new H5050EnergyCarrierLedger(transfer.CarrierResolvedFlows),zero,cool,zero,zero,100,true,"TEST");
Reject(()=>new H5050ScenarioCalculator().Calculate(input),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(input, carrier=>
    H5050ConversionFactorProfile.Constant(carrier,new H5050ConversionFactors(0,0,0,0,"INJECTED"))),"COOLING_AUTHORITY");
Ok(H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.DistrictHeatRenewable).PrimaryTotal==1.27,
    "real district heating national factor unchanged");
Near(H5058EquationKernel.Eq25DistrictCoolingAnnualFinalEnergy(100),104,"H5058 Eq25 physical supply factor unchanged");
var mixed=Zone("Z2",H5058CoolingSystemKind.WaterCooledCentralCompression,
    H5050EnergyCarrier.Electricity,Eq61(M(1),zero,M(5)));
var mixedFlows=new H5058CoolingCalculator().ToH5050Transfer(
    new H5058CoolingResult(new[]{mixed},Array.Empty<Diagnostic>(),true,true)).CarrierResolvedFlows!;
Near(mixedFlows.Single(x=>x.Carrier==H5050EnergyCarrier.DistrictCoolingUnrated).EnergyKilowattHours.AnnualSum,60,
    "hybrid compression plus district: purchased chilled stream not electrically relabelled");
Near(mixedFlows.Where(x=>x.Carrier==H5050EnergyCarrier.Electricity).Sum(x=>x.EnergyKilowattHours.AnnualSum),14.4,
    "hybrid electrical energy retained separately");
var abs = Zone("Z3",H5058CoolingSystemKind.AbsorptionActivatedSlab,
    H5050EnergyCarrier.DistrictHeatRenewable,Eq61(zero,M(5),zero));
var absFlows=new H5058CoolingCalculator().ToH5050Transfer(
    new H5058CoolingResult(new[]{abs},Array.Empty<Diagnostic>(),true,true)).CarrierResolvedFlows!;
Ok(absFlows.Any(x=>x.Carrier==H5050EnergyCarrier.DistrictHeatRenewable && x.EnergyKilowattHours.AnnualSum==60),
    "absorption heat route not altered");
Ok(!absFlows.Any(x=>x.Carrier==H5050EnergyCarrier.DistrictCoolingUnrated),
    "absorption thermal feed is not falsely district cooling");
var factor=new En15316Part45Factor("ELEC",1.3,.3,1.6,.18,
    En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,"SUPPLIER:GRID");
var author=new En15316Part45DistrictAuthoring("DES_COOL","SET_COOL","METER_COOL","NET_COOL","SUPPLIER_COOL",
    En15316Part45DistrictCarrier.DistrictCooling,En15316Part45CalculationMethod.SimplifiedSingleOutput,
    En15316Part45EvidenceBasis.MeasuredExistingThreeYears,En15316Part45TimeStep.Monthly,3,"2023-2025",
    "ZONE_MANAGER:SET_COOL","NATIONAL:AT2025_COOLING_HOLD","M1-7:SOURCE","M3-6:EXTERNAL",
    En15316Part45ChpAllocation.NotApplicable,null,null,null,null,null,new[]{factor},
    new[]{"EXTERNAL_GEN"},new[]{"NETWORK_PUMP"},new[]{"BUILDING_PUMP"});
var frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(author);
var months=Enumerable.Range(1,12).Select(i=>"2026-"+i.ToString("D2")).ToArray();
var receipts=months.Select(p=>new En15316Part45DeliveryRequest(author.DistrictEnergySystemId,
    author.BuildingDeliveryMeterId,author.DistrictNetworkBoundaryId,
    H5050ScenarioKind.RealSiteClimate.ToString(),En15316Part45TimeStep.Monthly,720,5,
    "METER:"+p,"Z1")).ToArray();
var indicators=receipts.Select(d=>En15316Part45NumericalDistrictEnergy.CalculateSimplified(
    frozen,d,new[]{new En15316Part45NumericalCarrierInput(factor,6,"SOURCE:PLANT")},districtDistributionLossKWh:.5)).ToArray();
var claim=new H5050NativeDistrictEnergyCandidate(H5050ScenarioKind.RealSiteClimate,"Z1",frozen,
    receipts,indicators,null,null){MonthPeriodKeys=months};
var evidence=H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim},claim.Scenario);
Ok(evidence.Count==1 && evidence[0].Status=="MODEL_METER_SAME_BASIS_RECONCILED_NATIONAL_FACTOR_UNDECIDED",
    "physical meter reconciled without legal H5050 factor");
Near(evidence[0].BuildingMeterKilowattHours.AnnualSum,60,"annual metered chilled kWh");
Near(evidence[0].BuildingSideElectricAuxiliaryKilowattHours.AnnualSum,2.4,"building auxiliary physical ownership");
Ok(evidence[0].Periods.SequenceEqual(months),"12 distinct ordered monthly IDs retained");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {
    MonthlyDeliveries=receipts.Select((d,i)=> i==3 ? d with {DeliveredKilowattHours=5.01}:d).ToArray(),
    MonthlyIndicators=indicators.Select((d,i)=>i==3 ? d with{DeliveredKilowattHours=5.01}:d).ToArray()
}},claim.Scenario),"PHYSICAL_BALANCE");
var distinctMeter = H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {
    MonthlyDeliveries=receipts.Select((d,i)=> i==3 ? d with {DeliveredKilowattHours=5.01}:d).ToArray(),
    MonthlyIndicators=indicators.Select((d,i)=>i==3 ? d with{DeliveredKilowattHours=5.01}:d).ToArray()
}},claim.Scenario,requireModeledAndMeterAgreement:false);
Near(distinctMeter[0].MonthlyMeterMinusModeledKilowattHours[3],.01,
    "measured vs normative modeled cooling is separately disclosed, not forced equal");
Ok(distinctMeter[0].Status.Contains("RETAINED_SEPARATELY"),
    "meter-to-model difference does not claim normative physical parity");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim,claim},claim.Scenario),"DUPLICATE");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {MonthPeriodKeys=months.Skip(1).Append(months[0]).ToArray()}},claim.Scenario),"PERIODS");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {ZoneId="OTHER"}},claim.Scenario),"ZONE");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with{Frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(author with{DeliveredCarrier=En15316Part45DistrictCarrier.DistrictHeating})}},claim.Scenario),"WRONG_CARRIER");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,Array.Empty<H5050NativeDistrictEnergyCandidate>(),claim.Scenario),"SOURCE_MISSING");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim},H5050ScenarioKind.AllowableSiteClimate),"SCENARIO");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r with {SourceSurfaceClosed=false},new[]{claim},claim.Scenario),"H5058_RESULT");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r with {Diagnostics=new[]{new Diagnostic("H5058-TEST", DiagnosticSeverity.Error, "Invalid physical input")}},new[]{claim},claim.Scenario),"H5058_RESULT");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {MonthlyDeliveries=receipts.Take(11).ToArray()}},claim.Scenario),"PERIODS");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(r,new[]{claim with {MonthlyDeliveries=receipts.Select((x,i)=> i==1? x with{BuildingServiceOwnerId="Z2"}:x).ToArray()}},claim.Scenario),"SOURCE_ID");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(
    new H5058CoolingResult(new[]{z with {Eq61To64=z.Eq61To64! with{SourceInputsClosed=false}}},Array.Empty<Diagnostic>(),true,true),
    new[]{claim},claim.Scenario),"H5058_SOURCE");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(
    new H5058CoolingResult(new[]{z with{ZoneId=new ZoneId("Z2")}},Array.Empty<Diagnostic>(),true,true),
    new[]{claim},claim.Scenario),"ZONE");
Reject(()=>H5058NativeDistrictCoolingBoundary.Reconcile(
    new H5058CoolingResult(new[]{z,Zone("Z2",H5058CoolingSystemKind.DistrictCooling,H5050EnergyCarrier.DistrictCoolingUnrated,Eq61(zero,zero,M(1)))},
        Array.Empty<Diagnostic>(),true,true),new[]{claim},claim.Scenario),"ZONE_COVERAGE");
// Stage 6E.5R1 authorized, explicitly external authority decision: numerical test only.
// The dummy document and decision are NOT valid regulatory approval for a real building.
const string decision = "TEST-REGULATORY-DECISION-2025-X";
const string authority = "TEST AUTHORITY ONLY";
var row = new H5050ConversionFactors(.42,.13,.29,42,$"{decision}; TEST EXPLICIT FACTOR");
var nationalProfile = H5050ConversionFactorProfile.Constant(H5050EnergyCarrier.DistrictCoolingUnrated,row)
    with {Source=$"{authority}; {decision}; NOT VALID FOR REAL CERTIFICATION"};
var approval = new H5050DistrictCoolingConversionApproval(decision,authority,
    "TEST: explicit permitted individual network proof under national rules, not supplier calculated factors",
    "OIB-RL6:2025","NET_COOL","SUPPLIER_COOL","METER_COOL", "2026-01","2026-12",
    new string('a',64),true,nationalProfile);
var approved = input with {DistrictCoolingConversionApproval=approval};
var calculated = new H5050ScenarioCalculator().Calculate(approved);
Near(calculated.FinalEnergyDemand.AnnualSum,62.4,"approved final energy includes distinct chilled water plus auxiliaries");
Near(calculated.PrimaryEnergyDemand.AnnualSum,60*.42+2.4*1.43,"approved PEB annual conversion with distinct OIB electrical auxiliaries");
Near(calculated.PrimaryEnergyNonRenewable.AnnualSum,60*.13+2.4*.43,"approved nonrenewable share");
Near(calculated.PrimaryEnergyRenewable.AnnualSum,60*.29+2.4*1.0,"approved renewable share");
Near(calculated.CarbonDioxideEquivalentKilograms.AnnualSum,60*.042+2.4*.074,"approved carbon emissions, g/kWh -> kg");
Near(calculated.PrimaryEnergyDemand.AnnualSum,calculated.PrimaryEnergyNonRenewable.AnnualSum+
    calculated.PrimaryEnergyRenewable.AnnualSum,"primary energy closure");
Ok(calculated.Ledger.Flows.Count==2,"conversion does not re-add external network or generation energy");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorityDecisionExternallyConfirmed=false}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{ReviewedSourceDocumentSha256="unknown"}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{ApplicableOibEdition="OIB-RL6:2023"}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{LegalApplicabilityReference=""}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{DistrictCoolingNetworkId=""}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{ValidFromMonth="2026-12",ValidThroughMonth="2026-01"}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorizedFactors=nationalProfile with{
        MonthlyFactors=Enumerable.Repeat(row with{PrimaryTotal=.41},12).ToArray()}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorizedFactors=nationalProfile with{
        MonthlyFactors=Enumerable.Repeat(row with{CarbonDioxideEquivalentGramsPerKilowattHour=-4},12).ToArray()}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorizedFactors=nationalProfile with{
        Carrier=H5050EnergyCarrier.Electricity}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorizedFactors=nationalProfile with{
        Source="TEST unrelated provider"}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    DistrictCoolingConversionApproval=approval with{AuthorizedFactors=nationalProfile with{
        MonthlyFactors=Enumerable.Repeat(row,11).ToArray()}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(approved with{
    SystemFlowMetrics=new Dictionary<string,MonthlyValues<EnergyKWh>>{{"SYS.COOLING.DISTRICT",M(6)}}}),"COOLING_AUTHORITY");
// A custom factor resolver cannot replace the specifically authorized Fernkälte factors.
var forced = new H5050ScenarioCalculator().Calculate(approved,
    carrier => H5050ConversionFactorProfile.Constant(carrier,new H5050ConversionFactors(0,0,0,0,"UNTRUSTED")));
Near(forced.PrimaryEnergyDemand.AnnualSum,60*.42,"untrusted resolver cannot override authority-specific cold profile");
// Multi-zone network: two independent meters, single source-specific national factor.
var evidenceIndicators = Enumerable.Repeat(new H5050DistrictEnergySupplierIndicator(
    .13,.29,.42,.042,null,null,null,"TEST SUPPLIER"),12).ToArray();
H5050DistrictEnergyBoundaryEvidence MeterProof(string meter,string zone,double amount) =>
    new("DES_COOL","SUPPLIER_COOL","NET_COOL",meter,"SET_COOL",zone,
        H5050ScenarioKind.RealSiteClimate,"DistrictCooling",evidenceIndicators,M(amount),
        "TEST AUTHORITY", "TEST PHYSICAL RECEIPT") { MonthPeriodKeys = months };
var combined = approved with { Ledger=approved.Ledger with{
    DistrictEnergyBoundaryEvidence=new[]{MeterProof("METER_COOL","Z1",2.5),MeterProof("METER_B","Z2",2.5)}},
    DistrictCoolingConversionApproval=approval with {AdditionalApprovedBuildingMeterIds=new[]{"METER_B"}}};
Near(new H5050ScenarioCalculator().Calculate(combined).PrimaryEnergyDemand.AnnualSum,
    calculated.PrimaryEnergyDemand.AnnualSum,"two independently metered zones preserve aggregate factor-based PEB");
Reject(()=>new H5050ScenarioCalculator().Calculate(combined with{
    DistrictCoolingConversionApproval=approval}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(combined with{
    DistrictCoolingConversionApproval=approval with {AdditionalApprovedBuildingMeterIds=new[]{"METER_COOL"}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(combined with{
    Ledger=combined.Ledger with {DistrictEnergyBoundaryEvidence=new[]{MeterProof("METER_COOL","Z1",2.5),MeterProof("METER_B","Z2",2.6)}}}),"COOLING_AUTHORITY");
Reject(()=>new H5050ScenarioCalculator().Calculate(combined with{
    Ledger=combined.Ledger with {DistrictEnergyBoundaryEvidence=new[]{MeterProof("METER_COOL","Z1",5),MeterProof("METER_COOL","Z2",0)}}}),"COOLING_AUTHORITY");
Console.WriteLine($"STAGE6E5R1 PASS {passed}/{passed}");
