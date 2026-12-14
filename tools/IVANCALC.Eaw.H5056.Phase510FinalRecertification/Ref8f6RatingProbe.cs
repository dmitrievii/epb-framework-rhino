using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f6RatingProbe {
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases) {
  int checks=0;void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F6 "+s);checks++;}void Near(double a,double b,string s)=>Check(Math.Abs(a-b)<1e-8,s+" "+a+" != "+b);
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;var original=Ref8f5StoredBoilerProbe.Materialize(project.UseZones.Single().Id,preset,bf);
   // These are synthetic contract witnesses, not vendor-derived equipment evidence.
   var declared=original with {DhwTopology=original.DhwTopology! with {LossInput=original.DhwTopology!.LossInput with {ProjectDeclaredAndValidated=true}}};
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{original},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
   H5056ZoneHeatingDhwSystemResult Run(H5056HeatingDhwDefinition d) {var run=new At2025EawCalculationOrchestrator().Calculate(req with {HeatingDhwDefinitions=new[]{d}});Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"ordinary request");if(run.Exception is not null || run.H5056HeatingDhw is null)throw new InvalidOperationException(id,run.Exception);return run.H5056HeatingDhw.Zones.Single();}
   var baseline=Run(original);var rating=baseline.HeatingGeneration!.Months[0].DhwNominalPowerPerSystemKilowatts;
   foreach(var (label,d) in new[]{("Default",original),("DeclaredDefaultSynthetic",declared with {ActualDhwServiceRating=new H5056ActualDhwServiceRating("INSTALLED-BOILER","INSTALLED-CYLINDER",rating,"REF8F6 synthetic equivalence witness; NOT vendor evidence")}),("Declared220Synthetic",declared with {ActualDhwServiceRating=new H5056ActualDhwServiceRating("INSTALLED-BOILER","INSTALLED-CYLINDER",220,"REF8F6 synthetic sensitivity witness; NOT vendor evidence")})}) {
    var z=Run(d);var gen=z.HeatingGeneration!.Months;var aux=z.AuxiliaryEnergy!.Months;var p=d.ActualDhwServiceRating?.Kilowatts??rating;
    for(int m=0;m<12;m++){var g=gen[m];var a=aux[m];Near(g.DhwNominalPowerPerSystemKilowatts,p,"generation rating");Near(a.DhwChargingPowerKilowatts,p,"aux charging rating");Near(g.DhwStorageBridgeMinutes,g.DhwCyclingStorageVolumePerSystemLitres*7*60/(p*860),"Eq53");Near(a.DhwStorageAuxiliaryKilowattHours,.001*(44+.076*bf)*2.5*z.UsefulDhwHeatDemandKilowattHours[m]/p,"Eq227/228");Near(a.HeatingHydronicDistributionAuxiliaryKilowattHours,a.HeatingPumpPowerKilowatts*a.HydronicDistributionRuntimeHours,"Eq243");if(label=="DeclaredDefaultSynthetic")Near(z.HeatingEnergyDemandKilowattHours[m],baseline.HeatingEnergyDemandKilowattHours[m],"declared Eq43 parity");}
    Console.WriteLine("REF8F6_RESULT,"+JsonSerializer.Serialize(new{id,label,bgf,bf,rating=p,gen,aux,heb=z.HeatingEnergyDemandKilowattHours.ToArray(),hwb=z.UsefulSpaceHeatingDemandKilowattHours.ToArray(),dhw=z.UsefulDhwHeatDemandKilowattHours.ToArray(),readiness=z.Readiness}));
   }
  }Console.WriteLine($"REF8F6 checks {checks}/{checks}");
 }
}
