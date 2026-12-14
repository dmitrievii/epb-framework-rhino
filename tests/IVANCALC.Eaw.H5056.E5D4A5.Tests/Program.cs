using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;
var root=Path.GetFullPath(args[0]); int n=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name); n++;}
void Near(double x,double y,string name)=>Check(double.IsFinite(x)&&Math.Abs(x-y)<=1e-8*Math.Max(1,Math.Abs(y)),name+$" actual={x:R} expected={y:R}");
void Reject(Action a,string name){try{a();}catch(InvalidOperationException){n++;return;}throw new Exception(name);}
var repo=new At2025ClimateDataRepository();
EawProject Load(string path){var p=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects",path))); if(!p.Location.CadastralCommunityNumber.HasValue){var loc=repo.FindLocationsByName(p.Location.Municipality).Single(x=>p.Location.ElevationMetres>=x.ElevationMinimumMetres&&p.Location.ElevationMetres<=x.ElevationMaximumMetres);p=p with {Location=p.Location with {CadastralCommunityNumber=loc.CadastralCommunityNumber}};}return p;}
var nwg=Load("B8110_6_2_NWG_V1/heating-3.json");var np=H5056HeatingDhwPreset.NwgDistrictHeating60_35;
var def=new H5056HeatingDhwDefinition(nwg.UseZones.Single().Id,np,"E5D4A5 test");
var profiles=new At2025UsageProfileService(repo);
var calc=new H5056HeatingDhwCalculator();
var preset=calc.CalculatePreBalance(nwg,new[]{def},profiles).Zones.Single();
var pr=preset.RecoverableDhwBreakdown;Near(pr.DistributionPipeSource!.HeatEmissionWattsPerMetreKelvin,.20,"distribution Table10");Near(pr.RiserPipeSource!.HeatEmissionWattsPerMetreKelvin,.20,"riser Table10");Near(pr.DistributionPipeSource.EquivalentLengthFactor,1.70,"distribution Table11");Near(pr.RiserPipeSource.EquivalentLengthFactor,1.35,"riser Table11");Near(pr.ConditionedPipeEquivalentLengthFactor,1.35,"legacy conditioned factor");Check(!pr.RiserPipeSource.ProjectTopologyDeclaredAndValidated,"fixture not independently authored");
var row=H5056DhwLossCatalog.Resolve(np) with { DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025, RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025, Source="Synthetic explicit historical insulation declaration", SourceTranscribed=false, ProjectDeclaredAndValidated=true };
var historical=calc.CalculatePreBalance(nwg,new[]{def with {DhwTopology=new(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"test-ahu-district","synthetic explicit owner")}},profiles).Zones.Single();
var hr=historical.RecoverableDhwBreakdown;Near(hr.DistributionPipeSource!.HeatEmissionWattsPerMetreKelvin,.24,"historical distribution");Near(hr.RiserPipeSource!.HeatEmissionWattsPerMetreKelvin,.24,"historical riser");Check(hr.RiserPipeSource.ProjectTopologyDeclaredAndValidated,"explicit owner");Check(hr.PipeSourceOwnership.Contains("synthetic explicit owner"),"source retained");
for(int i=0;i<12;i++){Near(historical.UsefulDhwHeatDemandKilowattHours[i],preset.UsefulDhwHeatDemandKilowattHours[i],"useful demand unchanged"); Check(historical.RecoverableDhwLossesKilowattHours[i]>preset.RecoverableDhwLossesKilowattHours[i],"insulation sensitivity");}
Console.WriteLine($"NWG default recovery={preset.AnnualRecoverableDhwLossesKilowattHours:R}; historical recovery={historical.AnnualRecoverableDhwLossesKilowattHours:R}");
foreach(var (fuel,expected) in new[]{(H5056EnergyCarrier.LogWood,71.30),(H5056EnergyCarrier.Biomass,87.20),(H5056EnergyCarrier.NaturalGas,100.0),(H5056EnergyCarrier.HeatingOil,95.40)}) Near(H5056ExactDefaultCatalog.ReferenceBoiler(fuel).A,expected,"reference family A");
Reject(()=>H5056ExactDefaultCatalog.ReferenceBoiler(H5056EnergyCarrier.Mixed),"mixed carrier must not default to liquid");
Reject(()=>H5056HeatingGenerationCatalog.ApplyOibReferenceCoefficients(np,H5056HeatingGenerationCatalog.Resolve(np)),"district is not boiler");
var p=Load("B8110_6_2_EFH_V1/heating-3.json"); var gas=H5056HeatingDhwPreset.EfhGasCombination70_55; var g=new H5056HeatingDhwDefinition(p.UseZones.Single().Id,gas,"E5D4A5 reference scope test");
var request=new EawCalculationRequest(p,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(p,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{g},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
var orchestrator=new At2025EawCalculationOrchestrator();
Reject(()=>orchestrator.Calculate(request with { HeatingDhwDefinitions=new[]{g with {UseOibReferenceBoilerCoefficients=true}} }),"installed input cannot own reference coefficients");
var a=orchestrator.Calculate(request);var b=orchestrator.Calculate(request with {UseOibReferenceBoilerCoefficientsInAllowableScenarios=true});
var aa=a.H5050FinalEnergy??throw new Exception(a.Exception?.ToString());var bb=b.H5050FinalEnergy??throw new Exception(b.Exception?.ToString());
Check(aa.Scenarios.Count==6&&bb.Scenarios.Count==6,"all six states");
foreach(var state in aa.Scenarios){var other=bb.Scenarios.Single(x=>x.Scenario==state.Scenario);bool allowable=state.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
 if(allowable){Check(!other.IsComplete && other.CompletenessNote.Contains("OIB_REFERENCE_COEFFICIENTS_ONLY"),"explicit reference HOLD");Check(Math.Abs(state.HeatingEnergyDemand.AnnualSum-other.HeatingEnergyDemand.AnnualSum)>1,"reference overlay changes HEB");}
 for(int i=0;i<12;i++){
  if(!allowable){Near(state.HeatingEnergyDemand[i],other.HeatingEnergyDemand[i],"unchanged HEB");Near(state.FinalEnergyDemand[i],other.FinalEnergyDemand[i],"unchanged EEB");Near(state.PrimaryEnergyDemand[i],other.PrimaryEnergyDemand[i],"unchanged PEB");Near(state.CarbonDioxideEquivalentKilograms[i],other.CarbonDioxideEquivalentKilograms[i],"unchanged CO2");}
  foreach(var s in new[]{state,other}){
   double Flow(H5050EnergyUse use,H5050EnergyCarrier carrier)=>s.Ledger.Flows.Where(f=>!f.IsExport&&f.Use==use&&f.Carrier==carrier).Sum(f=>f.EnergyKilowattHours[i]);
   var heating=Flow(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil);var dhw=Flow(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.GaseousFossil);var aux=Flow(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity);
   Near(heating+dhw+aux,s.HeatingEnergyDemand[i],"service/carrier HEB reconciliation");Near(aux,s.SystemFlowMetrics["SYS.HEATING.AUXILIARY"][i]+s.SystemFlowMetrics["SYS.DHW.AUXILIARY"][i],"auxiliary attribution");
  }
 }
 Console.WriteLine($"{state.Scenario}: HEB {state.HeatingEnergyDemand.AnnualSum:R} -> {other.HeatingEnergyDemand.AnnualSum:R}; complete {state.IsComplete} -> {other.IsComplete}");
}
foreach(var (h,d,l) in new[]{(100d,20d,17d),(0d,20d,17d),(100d,0d,17d),(0d,0d,0d)}){var v=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(l,h,d);Near(v.HeatingAllocatedLossKilowattHours+v.DhwAllocatedLossKilowattHours,l,"allocation conservation");Near(v.HeatingAllocatedLossKilowattHours,h+d>0?l*h/(h+d):0,"heating allocation");Near(v.DhwAllocatedLossKilowattHours,h+d>0?l*d/(h+d):0,"DHW allocation");}
Reject(()=>H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(1,0,0),"unresolved positive zero-demand loss");
Console.WriteLine($"E5D4A5 TARGETED PASS {n}/{n}");
