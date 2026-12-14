using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
internal static class Ref8f10ReceiptProbe {
 internal static void Run(IEnumerable<(string id,EawProject project,ClimateBasis basis,H5056HeatingDhwPreset preset)> cases) {
  int checks=0;
  void Check(bool ok,string s){if(!ok)throw new InvalidOperationException("REF8F10 "+s);checks++;}
  // Check truth table, including an optional absent diagnostic, without invoking a validation case.
  foreach(bool required in new[]{false,true}) foreach(bool missing in new[]{false,true}) foreach(bool? observed in new bool?[]{null,false,true}) {
   var r=new H5056ComponentSourceReceipt("test",observed,required,missing,"synthetic truth-table test");
   Check(r.GateSatisfied==(!required || (observed.HasValue ? observed.Value : missing)),"receipt logic");
  }
  Check(!new H5056RuntimeSourceEvidence("empty",false,Array.Empty<H5056ComponentSourceReceipt>()).LocalGateSatisfied,"empty evidence cannot satisfy gate");
  foreach(var (id,project,basis,preset) in cases){
   double bgf=project.Building.ConditionedGrossFloorAreaSquareMetres,bf=bgf*.8;
   var physical=Ref8f5StoredBoilerProbe.Materialize(project.UseZones.Single().Id,preset,bf);
   var req=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{physical},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
   var explicitLengths=H5056PhysicalPipeLengths.MaterializeSingleUnit(physical,bgf,bf);
   var variants=new List<(string Label,H5056HeatingDhwDefinition Definition,EawSiteDesignTemperature? Nat)>{("Physical",physical,null),("ExplicitLengths",explicitLengths,null)};
   if(id.StartsWith("T26-")||id.StartsWith("T31-")){
    var nat=new EawSiteDesignTemperature(-13.4,project.Location.CadastralCommunityNumber!.Value,project.Location.ElevationMetres,"H5056-2 Table 19 NAT");
    variants.Add(("DeclaredSiteNAT",explicitLengths,nat));
    variants.Add(("SyntheticRating",explicitLengths with {ActualHeatingServiceRating=new H5056ActualHeatingServiceRating("INSTALLED-BOILER",180,"synthetic negative admission witness")},nat));
   }
   double[]? physicalHeb=null;
   foreach(var (label,d,nat) in variants){
    var run=new At2025EawCalculationOrchestrator().Calculate(req with {HeatingDhwDefinitions=new[]{d},SiteDesignTemperature=nat});
    if(run.Exception is not null||run.H5056HeatingDhw is null)throw new InvalidOperationException(id+" "+label,run.Exception);
    var z=run.H5056HeatingDhw.Zones.Single();var e=z.RuntimeSourceEvidence??throw new InvalidOperationException("missing receipts");
    Check(e.Route=="Conventional"&&!e.ValidationOnly,"normal conventional route");
    Check(e.Components.Count==20 && e.Components.Select(x=>x.Component).Distinct().Count()==20,"complete unique component list");
    Check(e.Components.All(x=>!string.IsNullOrWhiteSpace(x.Detail)),"details present");
    Check(e.LocalGateSatisfied==e.Components.Where(x=>x.ContributesToGate).All(x=>x.ObservedPredicate??x.MissingObservationAllowed),"aggregate identity");
    Check(e.LocalGateSatisfied==z.CompleteHeatingEnergyDemandCalculated,"local gate agrees with original public flag on ordinary route");
    Check(!e.LocalGateSatisfied&&!z.Readiness.NormativelyClosed&&!z.ValidationCaseNumericallyAccepted,"no false source promotion");
    Check(e.Components.Single(x=>x.Component=="CatalogDefaults").ObservedPredicate==false,"catalog hold exposed");
    Check(e.Components.Single(x=>x.Component=="ExactTableRows").ObservedPredicate==false,"dependent table hold exposed");
    Check(e.Components.Single(x=>x.Component=="Distribution").ContributesToGate==false,"distribution observed but not a conventional gate");
    Check(e.Components.Single(x=>x.Component=="DhwLosses").ContributesToGate==false,"DHW observed but not a conventional gate");
    Check(e.Components.Single(x=>x.Component=="IndependentHeatingRatingQualification").GateSatisfied==(label!="SyntheticRating"),"rating qualification hold");
    Check(e.Components.Single(x=>x.Component=="ConventionalGeneration").ObservedPredicate==true,"stored generator local predicate");
    Check(run.H5050FinalEnergy?.SourceSurfaceClosed!=true,"national gate remains closed");
    var heb=z.HeatingEnergyDemandKilowattHours.ToArray();
    if(label=="Physical")physicalHeb=heb;
    if(label=="ExplicitLengths")for(int m=0;m<12;m++)Check(Math.Abs(heb[m]-physicalHeb![m])<1e-8,"explicit geometry parity");
    Check(z.HeatingGeneration!.Months.All(m=>m.Eq114PrintedStorageTemperatureIsDefined),"stored temperature boundary present");
    Console.WriteLine("REF8F10_RESULT,"+JsonSerializer.Serialize(new{id,label,basis=basis.ToString(),bgf,bf,definition=d,nat,heb,evidence=e,z.Readiness,z.CompleteHeatingEnergyDemandCalculated,z.ValidationCaseNumericallyAccepted,nationalClosed=run.H5050FinalEnergy?.SourceSurfaceClosed,nationalStates=run.H5050FinalEnergy?.Scenarios.Count}));
   }
  }
  Console.WriteLine($"REF8F10 checks {checks}/{checks}");
 }
}
