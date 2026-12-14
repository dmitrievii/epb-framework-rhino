using IVANCALC.Epb.Core.TechnicalSystems;
using E=IVANCALC.Epb.Core.TechnicalSystems.En15316Part45NumericalDistrictEnergy;
int pass=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label); pass++;Console.WriteLine("PASS "+label);}
void Close(double actual,double expected,string label,double tol=1e-10){Check(Math.Abs(actual-expected)<=tol*Math.Max(1,Math.Abs(expected)),$"{label}: {actual:G15} ≈ {expected:G15}");}
void Reject(Action action,string code){try{action();throw new Exception("UNEXPECTED PASS "+code);}catch(InvalidOperationException ex){Check(ex.Message.StartsWith("EN45-6E2-"+code,StringComparison.Ordinal),"REJECT "+code);}}
var naturalGas = new En15316Part45Factor("GAS",1.1,.2,1.3,.22,En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,"SUPPLIER:2026");
var grid = new En15316Part45Factor("GRID",2.0,.4,2.4,.31,En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,"SUPPLIER:GRID");
var inputs=new[]{new En15316Part45NumericalCarrierInput(naturalGas,400,"METER:GAS"),new En15316Part45NumericalCarrierInput(grid,100,"METER:GRID")};
Close(E.SingleOutputWeightedFactor(inputs,400,x=>x.NonRenewablePrimary),1.6,"(1) nonrenewable");
Close(E.SingleOutputWeightedFactor(inputs,400,x=>x.RenewablePrimary),.3,"(1) renewable");
Close(E.SingleOutputWeightedFactor(inputs,400,x=>x.TotalPrimary),1.9,"(1) total");
Close(E.SingleOutputWeightedFactor(inputs,400,x=>x.KgCo2PerKilowattHour),.2975,"(1) CO2 kg/kWh");
var exports=new[]{new En15316Part45NumericalExport("GRID-EXPORT",50,"METER:EXPORT",2.0,.4,2.4,.31)};
Close(E.MultiOutputWeightedFactor(inputs,400,exports,x=>x.NonRenewablePrimary,x=>x.NonRenewablePrimaryExportFactor),1.35,"(2) export nren");
Close(E.MultiOutputWeightedFactor(inputs,400,exports,x=>x.RenewablePrimary,x=>x.RenewablePrimaryExportFactor),.25,"(2) export ren");
Close(E.MultiOutputWeightedFactor(inputs,400,exports,x=>x.TotalPrimary,x=>x.TotalPrimaryExportFactor),1.6,"(2) export total");
Close(E.MultiOutputWeightedFactor(inputs,400,exports,x=>x.KgCo2PerKilowattHour,x=>x.KgCo2PerKilowattHourExportFactor),.25875,"(2) export CO2");
Close(E.GenerationOutputKWh(400,50),450,"(17) network physical closure");
Close(E.CogeneratedHeatRatio(60,100),.6,"(22) CHR");
Close(E.MultiInputRenewableRatio(100,100,.5,2,.8),.525,"(19) MIG renewable");
Close(E.DistrictRenewableRatio(100,200,100,.5,2,.8,.525),.59375,"(18) DES renewable");
Close(E.MultiInputWasteHeatRatio(100,100,.6),.3,"(21) MIG WHR");
Close(E.DistrictWasteHeatRatio(100,200,100,.6,.3),.375,"(20) DES WHR");
// (3)-(8) with distinguishable heat-only and electric-only non-cogeneration flows.
var mixed=new En15316Part45ChpNumericalInput(100,55,50,30,1,.4,.4,.9,ReferenceElectricEfficiency:.4);
var split=E.CalculateChp(mixed,En15316Part45ChpAllocation.PowerLossHeatAndElectricity);
Close(split.NonCogenerationHeatKWh,5,"(3) Q non-cogeneration");
Close(split.NonCogenerationHeatFuelKWh,5,"(4) non-cogeneration heat fuel");
Close(split.ChpTotalEfficiency,80.0/95,"(5) total efficiency");
Check(split.FullCogenerationMode==false,"(5) mixed mode when below reference");
Close(split.CogenerationElectricityKWh!.Value,20,"(6) electricity cogenerated");
Close(split.NonCogenerationElectricityKWh!.Value,10,"(7) electricity non-cogenerated");
Close(split.CogenerationFuelKWh!.Value,70,"(8) cogeneration fuel");
Close(split.ElectricityPowerLossKWh!.Value,8,"(9) power loss after excluding heat-only fuel");
Close(split.HeatAllocationFraction!.Value,8.0/38,"(12) power-loss alpha");
Close(split.HeatRelatedFuelKWh!.Value,5+95.0*8/38,"(10) heat + separate non-cog heat fuel");
Close(split.ElectricityRelatedFuelKWh!.Value,95.0*30/38,"(11) electric fuel");
Close(split.HeatRelatedFuelKWh.Value+split.ElectricityRelatedFuelKWh.Value,100,"(10/11) strict fuel conservation");
var powerRef=E.CalculateChp(mixed,En15316Part45ChpAllocation.PowerLossReferenceHeatAndElectricity);
Close(powerRef.HeatAllocationFraction!.Value,8.0/(.4*95),"(16) reference power-loss alpha");
Close(powerRef.HeatRelatedFuelKWh!.Value+powerRef.ElectricityRelatedFuelKWh!.Value,100,"(16) fuel closure");
var residual=E.CalculateChp(mixed,En15316Part45ChpAllocation.ResidualHeatHeatAndElectricity);
Close(residual.HeatAllocationFraction!.Value,1-20.0/(.4*(100-25)),"(15) residual alpha");
Close(residual.HeatRelatedFuelKWh!.Value,25,"(15) residual method includes noncog heat in heat allocation");
Close(residual.ElectricityRelatedFuelKWh!.Value,75,"(15) residual electric includes noncog electricity fuel");
Close(residual.HeatRelatedFuelKWh.Value+residual.ElectricityRelatedFuelKWh.Value,100,"(15) noncog electric fuel preserved");
var pure=new En15316Part45ChpNumericalInput(100,50,50,30,NonCogenerationElectricEfficiency:.4,
    ReferenceHeatEfficiency:.9,ReferenceElectricEfficiency:.4,AmbientKelvin:283.15,HeatSupplyKelvin:363.15,MeasuredFullCogenerationMode:true);
var carnot=E.CalculateChp(pure,En15316Part45ChpAllocation.CarnotHeatAndElectricity);
var exergy=50*(1-283.15/363.15);
Close(carnot.HeatAllocationFraction!.Value,exergy/(exergy+30),"(13) Carnot alpha with absolute K");
Close(carnot.HeatRelatedFuelKWh!.Value+carnot.ElectricityRelatedFuelKWh!.Value,100,"(13) energy allocation closure");
var alternative=E.CalculateChp(pure,En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity);
Close(alternative.HeatAllocationFraction!.Value,(50/.9)/(50/.9+30/.4),"(14) reference alternative-production alpha");
Close(alternative.HeatRelatedFuelKWh!.Value+alternative.ElectricityRelatedFuelKWh!.Value,100,"(14) fuel closure");
var heatOnly=E.CalculateChp(mixed,En15316Part45ChpAllocation.PowerLossSimpleHeatOnly);
Close(heatOnly.ElectricityPowerLossKWh!.Value,8,"(9) heat-only power loss numerator");
Check(heatOnly.HeatAllocationFraction is null,"no fabricated alpha for heat-only power loss");
var powerBonus=E.CalculateChp(mixed,En15316Part45ChpAllocation.PowerBonusHeatOnly);
Close(powerBonus.CogenerationFuelKWh!.Value,70,"power bonus: isolated CHP fuel eligible for formula (2)");
Check(powerBonus.HeatAllocationFraction is null,"no fake CHP share in power bonus");
var a=new En15316Part45DistrictAuthoring("DISTRICT-1","SET-1","HEAT-METER","NETWORK-BOUNDARY","PROVIDER",
    En15316Part45DistrictCarrier.DistrictHeating,En15316Part45CalculationMethod.SimplifiedSingleOutput,
    En15316Part45EvidenceBasis.MeasuredExistingThreeYears,En15316Part45TimeStep.Monthly,3,"METER:2023-25",
    "ZONE_MANAGER:SET-1","NATIONAL:AT2025","M1-7:M1-7","M3-6:EN15316-3",
    En15316Part45ChpAllocation.NotApplicable,null,null,null,null,"SUPPLIER:SOURCE",
    new[]{naturalGas,grid},new[]{"PLANT"},new[]{"GRID-PUMP"},new[]{"BUILDING-PUMP"});
var frozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a);
var delivery=new En15316Part45DeliveryRequest("DISTRICT-1","HEAT-METER","NETWORK-BOUNDARY","SCENARIO",
    En15316Part45TimeStep.Monthly,744,400,"METER:DELIVERY","SPACE_HEATING");
var result=E.CalculateSimplified(frozen,delivery,inputs,districtDistributionLossKWh:50);
Close(result.NonRenewablePrimaryFactor,1.6,"frozen factor nren");
Close(result.RenewablePrimaryFactor,.3,"frozen factor ren");
Close(result.TotalPrimaryFactor,1.9,"frozen factor total");
Close(result.KgCo2PerKilowattHour,.2975,"frozen factor CO2");
Close(result.GenerationOutputKilowattHours!.Value,450,"frozen M3-6 generated energy");
Check(result.CogeneratedHeatRatio is null && result.RenewableEnergyRatio is null,"no guessed RER/CHR source ratios");
Check(result.CalculationBoundary.Contains("NO_H5056_H5050_POSTING",StringComparison.Ordinal),"no automatic H5056/H5050 posting");
var sources=new En15316Part45SourceRatioInputs("DISTRICT-1",En15316Part45TimeStep.Monthly,"SCENARIO",
    100,250,100,.5,2,.8,.6,100,100,60,100,"METER:PLANT-SOURCES",MultiInputGenerationOutputForWhrNumeratorKWh:100);
var ratios=E.CalculateSourceRatios(sources);
Close(ratios.MultiInputRenewableEnergyRatio,.525,"source ratio MIG renewable");
Close(ratios.MultiInputWasteHeatRatio,.3,"source ratio MIG waste heat");
Close(ratios.RenewableEnergyRatio,(25+200+52.5)/450,"source ratio district renewable");
Close(ratios.WasteHeatRatio,(150.0+30)/450,"source ratio district waste heat");
Close(ratios.CogeneratedHeatRatio!.Value,.6,"source ratio district CHR");
var complete=E.AttachSourceRatios(result,sources);
Close(complete.RenewableEnergyRatio!.Value,ratios.RenewableEnergyRatio,"RER attached with generation closure");
Close(complete.WasteHeatRatio!.Value,ratios.WasteHeatRatio,"WHR attached with generation closure");
Close(complete.CogeneratedHeatRatio!.Value,ratios.CogeneratedHeatRatio!.Value,"CHR attached with generation closure");
var multiFrozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{
    Method=En15316Part45CalculationMethod.SimplifiedMultiOutput,
    ExportMeterId="GRID-EXPORT",ExportWeightingFactorsReference="M1-7:EXPORT"});
var multiResult=E.CalculateSimplified(multiFrozen,delivery,inputs,exports,districtDistributionLossKWh:50);
Close(multiResult.NonRenewablePrimaryFactor,1.35,"frozen multioutput export nren");
Close(multiResult.RenewablePrimaryFactor,.25,"frozen multioutput export ren");
Close(multiResult.TotalPrimaryFactor,1.6,"frozen multioutput export total");
Close(multiResult.KgCo2PerKilowattHour,.25875,"frozen multioutput export CO2");
var inconsistent=new En15316Part45Factor("GAS",1.1,.2,1.9,.22,En15316Part45FactorsSource.SupplierVerifiedSystemSpecific,
    "SUPPLIER:2026","NATIONAL:PUBLISHED_FACTOR_MISMATCH");
var immutableMismatch=En15316Part45FrozenDistrictEnergyValidator.Freeze(a with{InputCarrierFactors=new[]{inconsistent,grid}});
var mismatchInput=new[]{new En15316Part45NumericalCarrierInput(inconsistent,400,"METER:GAS"),inputs[1]};
var mismatch=E.CalculateSimplified(immutableMismatch,delivery,mismatchInput);
Close(mismatch.NonRenewablePrimaryFactor,1.6,"published nren preserved");
Close(mismatch.RenewablePrimaryFactor,.3,"published pren preserved");
Close(mismatch.TotalPrimaryFactor,2.5,"published total factor mismatch not silently corrected");
Reject(()=>E.SingleOutputWeightedFactor(inputs,0,x=>x.TotalPrimary),"ZERO_DELIVERY");
Reject(()=>E.SingleOutputWeightedFactor(new[]{inputs[0],inputs[0]},400,x=>x.TotalPrimary),"DUPLICATE");
Reject(()=>E.SingleOutputWeightedFactor(new[]{inputs[0] with{InputKilowattHours=-1}},400,x=>x.TotalPrimary),"ENERGY");
Reject(()=>E.SingleOutputWeightedFactor(new[]{inputs[0] with{InputKilowattHours=double.NaN}},400,x=>x.TotalPrimary),"ENERGY");
Reject(()=>E.MultiOutputWeightedFactor(inputs,400,exports,x=>x.TotalPrimary,_=>-1),"FACTOR");
Reject(()=>E.MultiOutputWeightedFactor(inputs,400,exports.Concat(exports).ToArray(),x=>x.TotalPrimary,x=>x.TotalPrimaryExportFactor),"EXPORT_DUP");
Reject(()=>E.MultiOutputWeightedFactor(inputs,400,Array.Empty<En15316Part45NumericalExport>(),x=>x.TotalPrimary,x=>x.TotalPrimaryExportFactor),"EXPORT_REQUIRED");
Reject(()=>E.GenerationOutputKWh(100,-1),"ENERGY");
Reject(()=>E.CogeneratedHeatRatio(101,100),"CHR_ENERGY");
Reject(()=>E.CogeneratedHeatRatio(0,0),"DIV");
Reject(()=>E.MultiInputRenewableRatio(100,0,1.2,1,0),"FRACTION");
Reject(()=>E.MultiInputRenewableRatio(100,0,0,0,0),"DIV");
Reject(()=>E.DistrictWasteHeatRatio(0,0,0,0,0),"DIV");
Reject(()=>E.CalculateChp(mixed with{CogeneratedHeatKWh=60},En15316Part45ChpAllocation.PowerLossHeatAndElectricity),"CHP_HEAT");
Reject(()=>E.CalculateChp(mixed with{NonCogenerationHeatEfficiency=null},En15316Part45ChpAllocation.PowerLossHeatAndElectricity),"CHP_PARAMETER");
Reject(()=>E.CalculateChp(mixed with{FullCogenerationElectricityToHeatRatio=2},En15316Part45ChpAllocation.PowerLossHeatAndElectricity),"CHP_ELECTRICITY");
Reject(()=>E.CalculateChp(pure with{AmbientKelvin=373.15},En15316Part45ChpAllocation.CarnotHeatAndElectricity),"CARNOT_TEMPERATURE");
var mixedCarnot=E.CalculateChp(mixed with{AmbientKelvin=283.15,HeatSupplyKelvin=363.15},En15316Part45ChpAllocation.CarnotHeatAndElectricity);
Close(mixedCarnot.HeatAllocationFraction!.Value,50*(1-283.15/363.15)/(20+50*(1-283.15/363.15)),"mixed Carnot excludes noncog electricity");
Close(mixedCarnot.HeatRelatedFuelKWh!.Value+mixedCarnot.ElectricityRelatedFuelKWh!.Value,100,"mixed Carnot fuel closure");
Reject(()=>E.CalculateChp(mixed with{FullCogenerationElectricityToHeatRatio=null,NonCogenerationElectricEfficiency=.1},En15316Part45ChpAllocation.PowerLossHeatAndElectricity),"CHP_NEGATIVE_POWER_LOSS");
Reject(()=>E.CalculateSimplified(frozen,delivery,inputs,exports),"UNAUTHORIZED_EXPORT");
Reject(()=>E.CalculateSimplified(multiFrozen,delivery,inputs),"EXPORT_BOUNDARY");
Reject(()=>E.CalculateSimplified(frozen,delivery,new[]{inputs[0]}),"INPUT_SET");
Reject(()=>E.CalculateSimplified(frozen,delivery,new[]{inputs[0] with{Factors=naturalGas with {TotalPrimary=1.5}},inputs[1]}),"INPUT_FACTOR");
Reject(()=>E.CalculateSimplified(frozen,delivery,inputs,districtDistributionLossKWh:-1),"ENERGY");
Reject(()=>E.AttachSourceRatios(result,sources with{MultiOutputGenerationKWh=249}),"SOURCE_BALANCE");
Reject(()=>E.AttachSourceRatios(result,sources with{DistrictEnergySystemId="OTHER-SUPPLIER"}),"SOURCE_IDENTITY");
Reject(()=>E.AttachSourceRatios(result,sources with{TimeStep=En15316Part45TimeStep.Annual}),"SOURCE_IDENTITY");
Reject(()=>E.AttachSourceRatios(result,sources with{ClimateScenarioId="WRONG-YEAR"}),"SOURCE_IDENTITY");
Reject(()=>E.AttachSourceRatios(E.CalculateSimplified(frozen,delivery,inputs),sources),"SOURCE_NETWORK_LOSS");
Reject(()=>E.CalculateSourceRatios(sources with{GenerationFlowEvidenceReference=""}),"SOURCE_EVIDENCE");
var cooling=E.CalculateSourceRatios(sources with{CogeneratedHeatKWh=0,TotalGeneratedHeatKWh=0});
Check(cooling.CogeneratedHeatRatio is null,"zero-heat district cooling: CHR undefined, not fabricated zero");
Close(cooling.RenewableEnergyRatio,ratios.RenewableEnergyRatio,"zero-heat cooling: RER remains evaluable");
Reject(()=>E.CalculateSourceRatios(sources with{CogeneratedHeatKWh=2,TotalGeneratedHeatKWh=0}),"CHR_ENERGY");
Reject(()=>E.CalculateChp(pure with{MeasuredFullCogenerationMode=false},En15316Part45ChpAllocation.CarnotHeatAndElectricity),"CARNOT_MODE");
Reject(()=>E.CalculateChp(pure with{ReferenceTotalEfficiency=.9},En15316Part45ChpAllocation.CarnotHeatAndElectricity),"CHP_MODE_CONFLICT");
// Detailed external plant: explicit CHP, secondary boiler, external pump, physical output closure.
var detailedA=a with{Method=En15316Part45CalculationMethod.Detailed,
    DistrictGenerationDeviceIds=new[]{"PLANT","BOILER-2"},
    ChpAllocation=En15316Part45ChpAllocation.PowerLossHeatAndElectricity,
    DistrictChpSystemId="PLANT",ChpAllocationSelectionReference="NATIONAL:POWERLOSS-CALC"};
var detailedFrozen=En15316Part45FrozenDistrictEnergyValidator.Freeze(detailedA);
var detailedOther=new[]{
    new En15316Part45DetailedDeviceFlow("BOILER-2","BOILER-GAS-FUEL",naturalGas,500,"METER:BOILER-FUEL",395,"METER:BOILER-OUTPUT"),
    new En15316Part45DetailedDeviceFlow("GRID-PUMP","EXTERNAL-PUMP-ELECTRICITY",grid,100,"METER:DISTRICT-PUMP")};
var detailedChp=new En15316Part45DetailedChpFlow("PLANT","CHP-GAS-FUEL",naturalGas,mixed,"METER:CHP-FUEL");
var dr=En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,detailedChp,50,"M3-6:METER:LOSS");
var chpHeatFuel=5+95.0*8/38;
Close(dr.GenerationOutputKilowattHours!.Value,450,"detailed generation + network loss closure");
Close(dr.NonRenewablePrimaryFactor,((500+chpHeatFuel)*1.1+100*2.0)/400,"detailed CHP+boiler+M3-6 pump fPnren");
Close(dr.RenewablePrimaryFactor,((500+chpHeatFuel)*.2+100*.4)/400,"detailed CHP+boiler+M3-6 pump fPren");
Close(dr.TotalPrimaryFactor,((500+chpHeatFuel)*1.3+100*2.4)/400,"detailed CHP+boiler+M3-6 pump fPtot");
Close(dr.KgCo2PerKilowattHour,((500+chpHeatFuel)*.22+100*.31)/400,"detailed CHP+boiler+M3-6 pump fCO2");
Check(dr.CalculationBoundary.Contains("NO_H5056_H5050_POSTING",StringComparison.Ordinal),"detailed no H505x posting");
var detailedR=E.AttachSourceRatios(dr,sources);
Close(detailedR.RenewableEnergyRatio!.Value,ratios.RenewableEnergyRatio,"detailed RER separately joined after owner closure");
var electricityFactors=new En15316Part45DetailedElectricityReference(2,.4,2.4,.31,"M1-7:EXTERNAL-ELECTRICITY");
var heatBonusA=detailedA with{ChpAllocation=En15316Part45ChpAllocation.PowerBonusHeatOnly};
var heatBonus=En15316Part45DetailedDistrictEnergy.Calculate(
    En15316Part45FrozenDistrictEnergyValidator.Freeze(heatBonusA),delivery,detailedOther,
    detailedChp with{ElectricityReference=electricityFactors},50,"M3-6:LOSS");
Close(heatBonus.NonRenewablePrimaryFactor,((500+75.0)*1.1+100*2-20.0*2)/400,"power bonus: cogenerated electricity credited once");
var heatLossA=detailedA with{ChpAllocation=En15316Part45ChpAllocation.PowerLossSimpleHeatOnly};
var heatLoss=En15316Part45DetailedDistrictEnergy.Calculate(
    En15316Part45FrozenDistrictEnergyValidator.Freeze(heatLossA),delivery,detailedOther,
    detailedChp with{ElectricityReference=electricityFactors},50,"M3-6:LOSS");
Close(heatLoss.NonRenewablePrimaryFactor,((500+5.0)*1.1+100*2+8.0*2)/400,"power loss simple: lost electricity weighted once");
var otherOnlyA=a with{Method=En15316Part45CalculationMethod.Detailed,DistrictGenerationDeviceIds=new[]{"PLANT","BOILER-2"}};
var otherOnly=new[]{new En15316Part45DetailedDeviceFlow("BOILER-2","BOILER-METER",naturalGas,600,"METER:BOILER",450,"METER:BOILER-HEAT")};
var otherOnlyResult=En15316Part45DetailedDistrictEnergy.Calculate(
    En15316Part45FrozenDistrictEnergyValidator.Freeze(otherOnlyA),delivery,otherOnly,null,50,"M3-6:LOSS");
Close(otherOnlyResult.NonRenewablePrimaryFactor,1.65,"detailed no-CHP network nren");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(frozen,delivery,detailedOther,null,50,"M3-6:LOSS"),"DETAILED_METHOD");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,null,50,"M3-6:LOSS"),"DETAILED_CHP_REQUIRED");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,
    detailedChp with{ChpDeviceId="BOILER-2"},50,"M3-6:LOSS"),"DETAILED_CHP_ID");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,
    detailedChp,51,"M3-6:LOSS"),"DETAILED_GENERATION_BALANCE");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,
    detailedChp,50,""),"DETAILED_EVIDENCE");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,detailedOther,
    detailedChp with{ElectricityReference=electricityFactors},50,"M3-6:LOSS"),"DETAILED_CHP_DOUBLE_CREDIT");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(
    En15316Part45FrozenDistrictEnergyValidator.Freeze(heatBonusA),delivery,detailedOther,detailedChp,50,"M3-6:LOSS"),
    "DETAILED_CHP_ELECTRICITY_FACTOR");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    new[]{detailedOther[0],detailedOther[1] with{DeviceId="BUILDING-PUMP"}},detailedChp,50,"M3-6:LOSS"),"DETAILED_OWNER");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    new[]{detailedOther[0],detailedOther[1] with{MeterId="BOILER-GAS-FUEL"}},detailedChp,50,"M3-6:LOSS"),"DETAILED_METER_DUP");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    new[]{detailedOther[0],detailedOther[1] with{GenerationOutputKilowattHours=20,
        GenerationOutputMeterId="PUMP-PRETENDS-HEAT"}},detailedChp,50,"M3-6:LOSS"),"DETAILED_OUTPUT_OWNER");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    new[]{detailedOther[0] with{CarrierFactors=naturalGas with{NonRenewablePrimary=3}},detailedOther[1]},
    detailedChp,50,"M3-6:LOSS"),"DETAILED_FACTOR");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    detailedOther.Concat(new[]{detailedOther[0] with{DeviceId="PLANT",MeterId="OTHER-METER",InputKilowattHours=1,
        GenerationOutputKilowattHours=0,GenerationOutputMeterId=null}}).ToArray(),
    detailedChp,50,"M3-6:LOSS"),"DETAILED_CHP_DUP");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    new[]{detailedOther[0] with{GenerationOutputMeterId=a.BuildingDeliveryMeterId},detailedOther[1]},
    detailedChp,50,"M3-6:LOSS"),"DETAILED_METER_BOUNDARY");
Reject(()=>En15316Part45DetailedDistrictEnergy.Calculate(detailedFrozen,delivery,
    detailedOther,detailedChp,50,"EVIDENCE:NOT-M3-6"),"DETAILED_NETWORK_OWNER");
// Metamorphic invariants: simultaneous scaling of all energies may not alter indicators;
// disconnected system outputs cannot be recounted as source input.
foreach(double scale in new[]{.01,.1,1.0,10,1000})
{
    var scaled=inputs.Select(x=>x with{InputKilowattHours=x.InputKilowattHours*scale}).ToArray();
    Close(E.SingleOutputWeightedFactor(scaled,400*scale,x=>x.NonRenewablePrimary),1.6,"scale-invariant formula (1) "+scale);
    Close(E.MultiOutputWeightedFactor(scaled,400*scale, exports.Select(x=>x with{ExportedKilowattHours=x.ExportedKilowattHours*scale}).ToArray(),
        x=>x.NonRenewablePrimary,x=>x.NonRenewablePrimaryExportFactor),1.35,"scale-invariant formula (2) "+scale);
    Close(E.CogeneratedHeatRatio(60*scale,100*scale),.6,"scale-invariant CHR "+scale);
}
// Independent Python v1.0 equivalence also needs to survive the district-source API, not merely raw formula calls.
Reject(()=>E.CalculateSourceRatios(sources with{MultiInputGenerationOutputForWhrNumeratorKWh=null}),"SOURCE_MIG_WHR_SYMBOL");
Reject(()=>E.CalculateSourceRatios(sources with{SingleOutputSources=new[]{new En15316Part45SingleOutputSource(101,.5,2)}}),"SOURCE_COMPONENT_SUM");
var splitSources=sources with{
    SingleOutputSources=new[]{new En15316Part45SingleOutputSource(40,.2,1),new En15316Part45SingleOutputSource(60,.8,1)},
    MultiOutputSources=new[]{new En15316Part45MultiOutputSource(100,.6,.4),new En15316Part45MultiOutputSource(150,.9,.8)},
    MultiInputGenerationOutputForWhrNumeratorKWh=75};
var splitRatios=E.CalculateSourceRatios(splitSources);
Close(splitRatios.RenewableEnergyRatio, (40*.2+60*.8+100*.6+150*.9+100*.525)/450,"multiple source RER retains individual factors");
Close(splitRatios.WasteHeatRatio,(100*.4+150*.8+75*.3)/450,"WHR distinct MIG numerator retained");
Close(E.AttachSourceRatios(result,splitSources).WasteHeatRatio!.Value,splitRatios.WasteHeatRatio,"WHR distinct numerator survives source attachment");
var b7HighLevel=sources with {
    SingleOutputGenerationKWh=21.6,MultiOutputGenerationKWh=14.4,MultiInputGenerationOutputKWh=0,
    CogeneratedHeatKWh=12.24,TotalGeneratedHeatKWh=36,
    SingleOutputSources=new[]{new En15316Part45SingleOutputSource(10.8,1,1),new En15316Part45SingleOutputSource(10.8,.2,2.5)},
    MultiOutputSources=new[]{new En15316Part45MultiOutputSource(14.4,0,0)},
    MultiInputGenerationOutputForWhrNumeratorKWh=0};
var b7High=E.CalculateSourceRatios(b7HighLevel);
Close(b7High.RenewableEnergyRatio,.324,"companion TR B.7 multiple SOS source entries through high-level API");
Close(b7High.WasteHeatRatio,0,"companion TR B.7 zero WHR high-level API");
Close(b7High.CogeneratedHeatRatio!.Value,.34,"companion TR B.7 CHP heat ratio high-level API");
var mixedAlternative=E.CalculateChp(mixed with{ReferenceHeatEfficiency=.9,ReferenceElectricEfficiency=.4},
    En15316Part45ChpAllocation.AlternativeProductionHeatAndElectricity);
Close(mixedAlternative.HeatAllocationFraction!.Value,(50/.9)/(50/.9+20/.4),"mixed alternative-production excludes noncogen electricity");
Close(mixedAlternative.HeatRelatedFuelKWh!.Value+mixedAlternative.ElectricityRelatedFuelKWh!.Value,100,"mixed alternative-production fuel closure");
CompanionTrParity.Run(Check);
Console.WriteLine($"EN15316-4-5 Stage6E.2 numerical tests: {pass}/{pass} PASS");
