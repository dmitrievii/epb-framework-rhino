using IVANCALC.Epb.Core.TechnicalSystems;
var passed=0;
void Pass(bool yes,string name){if(!yes)throw new Exception("FAIL: "+name);passed++;Console.WriteLine("PASS "+name);}
void Reject(En15316Part45DistrictAuthoring a,string code){try{En15316Part45FrozenDistrictEnergyValidator.Freeze(a);throw new Exception("MISSED: "+code);}catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN45-6E1-"+code,StringComparison.Ordinal),"REJECT "+code);}}
var factor=new En15316Part45Factor("DISTRICT-HEAT",1.4,0,1.4,.22,
    En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,"SUPPLIER:DECLARATION-2026");
var a=new En15316Part45DistrictAuthoring("NETWORK-1","ZONE-SYSTEM-SET-1","BUILDING-HEAT-METER-1",
    "DISTRICT-NETWORK-BOUNDARY-1","SUPPLIER-1", En15316Part45DistrictCarrier.DistrictHeating,
    En15316Part45CalculationMethod.SimplifiedSingleOutput,En15316Part45EvidenceBasis.MeasuredExistingThreeYears,
    En15316Part45TimeStep.Monthly,3,"METERED:2023-2025","ZONE_MANAGER:SYSTEM_SET-1",
    "NATIONAL:AT2025-METHOD-SELECTION","M1-7:ENISO52000-1-2017","M3-6:EN15316-3-2017",
    En15316Part45ChpAllocation.NotApplicable,null,null,null,null,null,new[]{factor},new[]{"GEN-PLANT"},
    new[]{"DISTRICT-PUMP"},new[]{"BUILDING-PUMP"});
var frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a);
Pass(frozen.Authoring.DistrictEnergySystemId=="NETWORK-1","frozen external network identity");
Pass(frozen.Boundary.Contains("NO_H5056_H5050_POSTING",StringComparison.Ordinal),"no automatic energy posting");
En15316Part45FrozenDistrictEnergyValidator.Validate(frozen);Pass(true,"revalidation");
var raw=new[]{factor};var deep=En15316Part45FrozenDistrictEnergyValidator.Freeze(a with {InputCarrierFactors=raw});
raw[0]=factor with{TotalPrimary=5};
Pass(deep.Authoring.InputCarrierFactors[0].TotalPrimary==1.4,"immutable copy of factor input list");
Pass(frozen.Authoring.DistrictNetworkAuxiliaryDeviceIds is not string[],"immutable auxiliary owner collection");
Reject(a with{DistrictEnergySystemId="BUILDING-HEAT-METER-1"},"002");
Reject(a with{SourceProvenance="CALCULATE:LATE_READBACK"},"004");
Reject(a with{NationalChoiceSheetReference="UNDEFINED"},"005");
Reject(a with{PrimaryEnergyProcedureReference="GUESS"},"006");
Reject(a with{EvidenceBasis=En15316Part45EvidenceBasis.MeasuredExistingThreeYears,MeasurementYears=2},"008");
Reject(a with{EvidenceBasis=En15316Part45EvidenceBasis.MeasuredChangedSchemeAtLeastOneYear,MeasurementYears=1},"009");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{EvidenceBasis=En15316Part45EvidenceBasis.MeasuredChangedSchemeAtLeastOneYear,MeasurementYears=1,EvidencePeriodOrDesignReference="CHANGED_SCHEME:2026-CARRIER"}).Authoring.MeasurementYears==1,"changed scheme: one-year data");
Reject(a with{EvidenceBasis=En15316Part45EvidenceBasis.DesignConditions},"010");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{EvidenceBasis=En15316Part45EvidenceBasis.DesignConditions,MeasurementYears=null,EvidencePeriodOrDesignReference="DESIGN:NEW-PLANT-2026"}).Authoring.MeasurementYears is null,"explicit design conditions");
Reject(a with{InputCarrierFactors=Array.Empty<En15316Part45Factor>()},"011");
Reject(a with{InputCarrierFactors=new[]{factor,factor}},"013");
Reject(a with{InputCarrierFactors=new[]{factor with{NonRenewablePrimary=-1}}},"014");
Reject(a with{InputCarrierFactors=new[]{factor with{RenewablePrimary=double.NaN}}},"015");
Reject(a with{InputCarrierFactors=new[]{factor with{TotalPrimary=double.PositiveInfinity}}},"016");
Reject(a with{InputCarrierFactors=new[]{factor with{KgCo2PerKilowattHour=-1}}},"017");
Reject(a with{InputCarrierFactors=new[]{factor with{TotalPrimary=1.7}}},"020");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with {InputCarrierFactors=new[]{factor with{TotalPrimary=1.7,PublishedFactorArithmeticDeviationEvidence="STANDARD:EN15316-4-5:2017/ANNEX_B/TABLE_B2/ROW10"}}}).Authoring.InputCarrierFactors[0].TotalPrimary==1.7,"published mismatch preserved, not silently adjusted");
var informative=factor with{Source=En15316Part45FactorsSource.ExplicitInformativeAnnexB,DataReference="STANDARD:EN15316-4-5:2017/ANNEX_B/TABLE_B2/ROW3"};
Reject(a with {InputCarrierFactors=new[]{informative}},"018");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{InputCarrierFactors=new[]{informative},UseInformativeAnnexB=true,InformativeAnnexBSelectionReference="STANDARD:EN15316-4-5:2017/ANNEX_B/TABLE_B2"}).Authoring.UseInformativeAnnexB,"explicit Annex B evidence");
Reject(a with{UseInformativeAnnexB=true},"021");
Reject(a with{InformativeAnnexBSelectionReference="STANDARD:EN15316-4-5:2017/ANNEX_B/TABLE_B2"},"022");
Reject(a with{DistrictNetworkAuxiliaryDeviceIds=new[]{"BUILDING-PUMP"}},"024");
Reject(a with{DistrictNetworkAuxiliaryDeviceIds=new[]{"BUILDING-HEAT-METER-1"}},"025");
Reject(a with{ExportMeterId="EXPORT-METER"},"026");
Reject(a with{Method=En15316Part45CalculationMethod.SimplifiedMultiOutput},"027");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{Method=En15316Part45CalculationMethod.SimplifiedMultiOutput,ExportMeterId="EXPORT-METER",ExportWeightingFactorsReference="M1-7:CHP-GRID-FACTOR"}).Authoring.ExportMeterId=="EXPORT-METER","multi-output explicit export");
Reject(a with{Method=En15316Part45CalculationMethod.SimplifiedMultiOutput,ExportMeterId="BUILDING-HEAT-METER-1",ExportWeightingFactorsReference="M1-7:EXPORTED-ELECTRICITY"},"028");
Reject(a with{Method=En15316Part45CalculationMethod.Detailed,ExportMeterId="EXPORT-ONE"},"034");
Reject(a with{Method=En15316Part45CalculationMethod.Detailed,ExportWeightingFactorsReference="M1-7:UNOWNED"},"035");
Reject(a with{ChpAllocation=En15316Part45ChpAllocation.CarnotHeatAndElectricity},"029");
Reject(a with{Method=En15316Part45CalculationMethod.Detailed,ChpAllocation=En15316Part45ChpAllocation.CarnotHeatAndElectricity,DistrictChpSystemId="DIFFERENT-GEN",ChpAllocationSelectionReference="NATIONAL:CHP-CARNOT"},"030");
Pass(En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{Method=En15316Part45CalculationMethod.Detailed,ChpAllocation=En15316Part45ChpAllocation.CarnotHeatAndElectricity,DistrictChpSystemId="GEN-PLANT",ChpAllocationSelectionReference="NATIONAL:CHP-CARNOT"}).Authoring.ChpAllocation==En15316Part45ChpAllocation.CarnotHeatAndElectricity,"detailed Carnot method explicitly selected");
Reject(a with{DistrictChpSystemId="GEN-PLANT"},"031");
Reject(a with{DeliveredCarrier=En15316Part45DistrictCarrier.DistrictCooling,Method=En15316Part45CalculationMethod.Detailed,ChpAllocation=En15316Part45ChpAllocation.PowerBonusHeatOnly,DistrictChpSystemId="GEN-PLANT",ChpAllocationSelectionReference="NATIONAL:CHP-HEAT"},"032");
var receipt=new En15316Part45DeliveryRequest("NETWORK-1","BUILDING-HEAT-METER-1","DISTRICT-NETWORK-BOUNDARY-1","SITE",En15316Part45TimeStep.Monthly,744,1234,"METER:JAN-2026","HEATING");
En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(frozen,receipt);Pass(true,"delivery matches frozen network boundary");
void RejectDelivery(En15316Part45DeliveryRequest r,string code){try{En15316Part45FrozenDistrictEnergyValidator.ValidateDelivery(frozen,r);throw new Exception("MISSED DELIVERY "+code);}catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN45-6E1-"+code,StringComparison.Ordinal),"REJECT DELIVERY "+code);}}
RejectDelivery(receipt with{DistrictEnergySystemId="NETWORK-2"},"D01");
RejectDelivery(receipt with{TimeStep=En15316Part45TimeStep.Hourly},"D02");
RejectDelivery(receipt with{ClimateScenarioId=""},"D03");
RejectDelivery(receipt with{DeliveredKilowattHours=double.NaN},"D04");
try{En15316Part45FrozenDistrictEnergyValidator.Validate(frozen with{Boundary="PRODUCTION/READY"});throw new Exception("MISSED FORGED POSTING");}
catch(InvalidOperationException e){Pass(e.Message.StartsWith("EN45-6E1-B01",StringComparison.Ordinal),"no forged production posting");}
Pass(Enum.TryParse<En15316Part45ChpAllocation>("InventedAllocation",out _)==false,"unknown CHP method prohibited");
Console.WriteLine($"Stage 6E.1 frozen district energy contract: {passed}/{passed} PASS");
