using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f5StoredBoilerProbe {
 internal static H5056HeatingDhwDefinition Materialize(ZoneId zone,H5056HeatingDhwPreset preset,double bf) {
  var (kind,fuel,family,year,fan,age)=preset switch {
   H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 => (H5056GeneratorKind.Boiler,H5056EnergyCarrier.Biomass,H5056Section18BoilerFamily.PelletAutomatic,1995,H5056AuxiliaryBurnerFanType.SolidFuel,H5056AuxiliaryComponentAge.Before2004),
   H5056HeatingDhwPreset.MfhPelletCondensing70_55 => (H5056GeneratorKind.CondensingBoiler,H5056EnergyCarrier.Biomass,H5056Section18BoilerFamily.PelletCondensing,2015,H5056AuxiliaryBurnerFanType.SolidFuel,H5056AuxiliaryComponentAge.From2004),
   H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 => (H5056GeneratorKind.CondensingBoiler,H5056EnergyCarrier.NaturalGas,H5056Section18BoilerFamily.Condensing,2015,H5056AuxiliaryBurnerFanType.GasOrOil,H5056AuxiliaryComponentAge.From2004),_=>throw new ArgumentException("Unsupported stored boiler fixture")};
  var g=H5056HeatingGenerationCatalog.Resolve(preset);var t=H5056DhwLossCatalog.Resolve(preset);var d=H5056HeatingDistributionCatalog.Resolve(preset);var e=H5056HeatingEmissionCatalog.Resolve(preset);
  const string owner="INSTALLED-BOILER";const string src="H5056-2:2025 Tables 1/12/19; default lengths and cylinder volume; representative lower-bound class year";
  double v=H5056DhwLossCatalog.StorageVolumeLitres(t.StorageType,bf);
  return new(zone,preset,src,new H5056SystemOverrides(NominalHeatingPowerKilowatts:g.NominalPowerPerSystemKilowatts)) {
   GeneratorClassification=new(kind,fuel,"PHYSICAL-BOILER",year.ToString(),g.NominalPowerPerSystemKilowatts){IndependentProductionGenerator=true,ConstructionYear=year,Section18BoilerFamily=family,BoilerInstallation=new(g.Placement,g.Modulating,fan,age,src)},
   NativeGeneratorIdentity=new("INSTALLED-SYSTEM",owner,zone,kind,fuel,true,true,"ZONE_MANAGER:PHYSICAL_FIXTURE_AUTHORING_API"),
   DhwTopology=new(t with {StorageVolumeLitres=v},H5056DhwGeneratorConnection.SharedHeatingGenerator,owner,src),
   StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater,t.StorageType.ToString(),v,t.StorageLocation.ToString(),src){PhysicalStorageId="INSTALLED-CYLINDER"}},
   HeatingDistributionAuthoring=new(d.DistributionLocation,d.RiserLocation,d.DistributionInsulation,d.RiserInsulation,d.BranchInsulation,d.DistributionFittingsInsulated,d.RiserFittingsInsulated,d.BranchFittingsInsulated,SharedTwoPipeDistribution:d.SharedTwoPipeDistribution,SourceId:d.Source,DesignFlowTemperatureCelsius:d.DesignFlowTemperatureCelsius,DesignReturnTemperatureCelsius:d.DesignReturnTemperatureCelsius),
   HeatingEmissionAuthoring=new(e.RoomControlType,e.EmitterType,e.HeatingCostAccountingType,e.Source)};
 }
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases,bool requireGuard) {
  int checks=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F5 "+s);checks++;}void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-8,s+" "+a+" != "+b);
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;var def=Materialize(project.UseZones.Single().Id,preset,bf);
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
   var lengths=H5056PhysicalPipeLengths.MaterializeSingleUnit(def,bgf,bf);var results=new Dictionary<string,H5056ZoneHeatingDhwSystemResult>();
   foreach(var (label,d) in new[]{("Catalog",new H5056HeatingDhwDefinition(def.ZoneId,preset,def.SourceId)),("Physical",def),("ExplicitLengths",lengths),("MissingCylinderIdentity",def with {StorageTopology=Array.Empty<H5056StorageTopologyDescriptor>()}),("WrongOwner",def with {DhwTopology=def.DhwTopology! with {GeneratorPhysicalId="OTHER-OWNER"}})}){
    var run=new At2025EawCalculationOrchestrator().Calculate(req with {HeatingDhwDefinitions=new[]{d}});Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"ordinary request");var z=run.H5056HeatingDhw?.Zones.SingleOrDefault();
    if(label is "MissingCylinderIdentity" or "WrongOwner") {Console.WriteLine("REF8F5_INVALID,"+JsonSerializer.Serialize(new{id,label,exception=run.Exception?.ToString(),accepted=run.H5050FinalEnergy?.H5050_2NumericallyAccepted,gen=z?.HeatingGeneration?.Months.FirstOrDefault()}));if(requireGuard)Check(run.Exception is not null && run.H5050FinalEnergy is null,"invalid installed storage rejected");continue;}
    if(run.Exception is not null || z is null)throw new InvalidOperationException(id+" "+label,run.Exception);results.Add(label,z);var gen=z.HeatingGeneration!.Months;var tw=z.DhwLosses!;var pre=run.H5056HeatingDhw!.PreBalance.Zones.Single();Near(pre.ReferenceFloorAreaSquareMetres,bf,"BF");Check(gen.Count==12,"12 months");
    for(int m=0;m<12;m++){var g=gen[m];Check(g.Eq114PrintedStorageTemperatureIsDefined,"storage boundary");Near(g.DhwCyclingStorageVolumePerSystemLitres,def.DhwTopology!.LossInput.StorageVolumeLitres!.Value,"Eq53 cylinder volume");Near(g.DhwTemperatureBasisCelsius,tw.StorageMeanTemperatureCelsius,"Table16 temperature");Near(g.CombinedBoilerMeanTemperatureCelsius,Math.Max(40,g.MeanHeatingCircuitTemperatureCelsius+(g.DhwTemperatureBasisCelsius-g.MeanHeatingCircuitTemperatureCelsius)*g.DhwShare),"Eq114");Near(g.CombinedCyclingLossKilowattHours,.6*(g.HeatingCyclingLossKilowattHours+g.DhwCyclingLossKilowattHours),"Eq118");Near(g.HeatingGenerationLossKilowattHours+g.DhwGenerationLossKilowattHours,g.CombinedGenerationLossBeforeAllocationKilowattHours,"Eq27/58 allocation");Near(pre.RecoverableDhwLossesKilowattHours[m],tw.RecoverableLosses[m],"pre/full recovery");if(label!="Catalog")Near(z.Ledger.GenerationFinalEnergyGaseousHeating[m]+z.Ledger.GenerationFinalEnergyGaseousDhw[m]+z.Ledger.GenerationFinalEnergySolidBiogenicHeating[m]+z.Ledger.GenerationFinalEnergySolidBiogenicDhw[m]+z.Ledger.AuxiliaryEnergyHeating[m]+z.Ledger.AuxiliaryEnergyDhw[m],z.HeatingEnergyDemandKilowattHours[m],"carrier balance");}
    Console.WriteLine("REF8F5_RESULT,"+JsonSerializer.Serialize(new{id,label,basis=basis.ToString(),preset=preset.ToString(),bgf,bf,definition=d,gen,heb=z.HeatingEnergyDemandKilowattHours.ToArray(),hwb=z.UsefulSpaceHeatingDemandKilowattHours.ToArray(),dhw=z.UsefulDhwHeatDemandKilowattHours.ToArray(),recovery=tw.RecoverableLosses.ToArray(),heatDist=z.Ledger.HeatingDistributionLosses.ToArray(),dhwDist=z.Ledger.DhwDistributionLosses.ToArray(),auxH=z.Ledger.AuxiliaryEnergyHeating.ToArray(),auxW=z.Ledger.AuxiliaryEnergyDhw.ToArray(),gasH=z.Ledger.GenerationFinalEnergyGaseousHeating.ToArray(),gasW=z.Ledger.GenerationFinalEnergyGaseousDhw.ToArray(),solidH=z.Ledger.GenerationFinalEnergySolidBiogenicHeating.ToArray(),solidW=z.Ledger.GenerationFinalEnergySolidBiogenicDhw.ToArray(),complete=z.CompleteHeatingEnergyDemandCalculated,readiness=z.Readiness,nationalAccepted=run.H5050FinalEnergy?.H5050_2NumericallyAccepted,nationalClosed=run.H5050FinalEnergy?.SourceSurfaceClosed}));
   }for(int m=0;m<12;m++)Near(results["Physical"].HeatingEnergyDemandKilowattHours[m],results["ExplicitLengths"].HeatingEnergyDemandKilowattHours[m],"explicit length parity");
  }Console.WriteLine($"REF8F5 checks {checks}/{checks}");
 }
}
