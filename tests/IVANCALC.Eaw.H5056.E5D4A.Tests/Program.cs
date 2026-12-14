using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

var root = Path.GetFullPath(args[0]);
int checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Console.WriteLine("PASS | " + name); }
void Near(double a,double b,string name) => Check(double.IsFinite(a) && Math.Abs(a-b)<=1e-8,name+ $" | actual={a:R} expected={b:R}");
void Reject(Action a,string name) { try { a(); } catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException) {Check(true,name);return;} throw new Exception(name); }

// Source independent hand reconstruction: Eq.71, Table 29/31/34, Eq.20.
var preset=H5056HeatingDhwPreset.EfhSolarThermalWoodChip;
Check(H5056HeatingStorageCatalog.TryResolve(preset,null,out var storage),"Table49 heating storage exists");
var days=new double[]{31,28,31,15,0,0,0,0,0,15,30,31};
var outside=new double[]{-5,-2,3,8,13,17,20,19,15,9,3,-2};
foreach(var location in new[]{H5056PipeLocation.Conditioned,H5056PipeLocation.Unconditioned}) {
 var row=storage with { Location=location };
 var result=H5056HeatingStorageCalculator.Calculate(row,25,Enumerable.Repeat(35.0,12).ToArray(),days,outside,20);
 var qb=0.5+0.25*Math.Pow(625,0.4);
 for(int i=0;i<12;i++) {
  var ambient=location==H5056PipeLocation.Conditioned?20:(outside[i]+20)/2;
  var expected=(qb/45+0.66*24/1000)*(55-ambient)*days[i];
  Near(result.TotalMonthlyLosses[i],expected,$"{location} month {i+1} Eq71 total");
  Near(result.ConditionedMonthlyLosses[i]+result.UnconditionedMonthlyLosses[i],expected,$"{location} month {i+1} storage partition");
  var gain=location==H5056PipeLocation.Conditioned?expected:0;
  Near(H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(7,11,result.ConditionedMonthlyLosses[i]),18+gain,$"{location} month {i+1} Eq20 recovery");
 }
}
Reject(()=>H5056NormativeEquationKernel.Eq20RecoverableHeatingLosses(1,1,-1),"negative storage recovery rejected");
Reject(()=>H5056ConventionalGeneratorSourceSemantics.EnsureProductionExecutionAllowed(H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe,false),"Annex C source-conflict hold retained");
Reject(()=>H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(1,0,0),"positive combined loss without demand remains fail closed");
var split=H5056NormativeEquationKernel.Eq27And58AllocateCombinedGenerationLoss(20,60,40);
Near(split.HeatingAllocatedLossKilowattHours,12,"combined generation heating allocation");
Near(split.DhwAllocatedLossKilowattHours,8,"combined generation DHW allocation");
Near(split.AllocationIdentityDeltaKilowattHours,0,"combined generation conservation");

// A synthetic low-yield solar system, not the Part2 oracle. Keep DHW demand positive in
// summer so that the disputed no-load combined-boiler allocation is not exercised.
var project=EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation/B8110_6_2_2025/execution/projects/B8110_6_2_EFH_V2/heating-3.json")));
if (!project.Location.CadastralCommunityNumber.HasValue) {
 var match=new At2025ClimateDataRepository().FindLocationsByName(project.Location.Municipality).Single(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres);
 project=project with {Location=project.Location with {CadastralCommunityNumber=match.CadastralCommunityNumber}};
}
var zone=project.UseZones.Single();
foreach(var location in new[]{H5056PipeLocation.Conditioned,H5056PipeLocation.Unconditioned}) {
 var def=new H5056HeatingDhwDefinition(zone.Id,preset,"E5D4A synthetic storage-location test",new H5056SystemOverrides(SolarCollectorAreaSquareMetres:0.1)) {HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(Location:location,SourceId:"E5D4A synthetic")};
 var request=new EawCalculationRequest(project,ClimateBasis.Reference,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{def},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
 var calc=new At2025EawCalculationOrchestrator().Calculate(request);
 var hz=calc.H5056HeatingDhw?.Zones.SingleOrDefault() ?? throw new Exception("Synthetic case failed: "+string.Join(" | ",calc.Diagnostics.Select(x=>x.Code+":"+x.Message)));
 var hs=hz.HeatingStorage ?? throw new Exception("No heating storage receipt");
 var f=hz.FinalBalance ?? throw new Exception("No final balance receipt");
 var d=hz.HeatingDistribution ?? throw new Exception("No distribution receipt");
 Check(hs.TotalMonthlyLosses.AnnualSum>0,$"{location} positive storage losses retained");
 for(int i=0;i<12;i++) {
  Near(hz.Ledger.HeatingStorageLosses[i],hs.TotalMonthlyLosses[i],$"{location} month {i+1} total storage loss in ledger");
  Near(f.RecoverableHeatingLossesKilowattHours[i],hz.Ledger.HeatingEmissionLosses[i]+d.Months[i].ConditionedDistributionLossKilowattHours+hs.ConditionedMonthlyLosses[i],$"{location} month {i+1} full-system Eq20");
 }
 Console.WriteLine($"RESULT | {location} totalStorage={hs.TotalMonthlyLosses.AnnualSum:R} conditioned={hs.ConditionedMonthlyLosses.AnnualSum:R} recoverable={f.RecoverableHeatingLossesKilowattHours.AnnualSum:R} HEB={hz.AnnualHeatingEnergyDemandKilowattHours:R}");
}
Console.WriteLine($"E5D4A TARGETED PASS {checks}/{checks}");
