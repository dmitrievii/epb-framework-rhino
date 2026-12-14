using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Grasshopper.Kernel;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
internal static class Ref9pWorkerTests
{
 public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)
 {
  Ref9oWorkerTests.Run(request,expected);
  int n=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF9P: "+name);n++;}
  var plan=request.SharedMonthlyPlan! with{HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic heating service rating"),FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,CalculateBothActualClimates=true,IncludeReferenceVentilation=true};
  var project=request.Project with{Location=new ClimateLocation("Aalfang",null,547,ClimateRegion.North,7201)};
  var model=new EawModel("REF9P synthetic two zones","ref9p-worker-test",false){CoreProject=project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE",SharedMonthlyPlan=plan};
  var manager=new ZoneManagerComponent(); Check(manager.Params.Input.Count==9&&manager.Params.Input[8].Name=="Automatic Reference Topology"&&manager.Params.Input[8].Optional,"optional authoring control");
  var auto=SharedAuthoringRuntime.SelectReferenceTopology(plan,true);
  var rows=plan.Emissions.Select(e=>new EawZoneAssignmentRow(e.Id.Value,e.Id.Value,plan.BuildingId,0,"synthetic","","","","","","","","","","")).ToArray();
  var assignment=new EawZoneAssignmentPlan("REF9P test","assignment",false){Rows=rows,BuildingOwnershipView=plan.Owner};
  var configured=SharedAuthoringRuntime.Bind(model with{SharedMonthlyPlan=null},SharedAuthoringRuntime.Attach(assignment,auto));
  Check(configured.SharedMonthlyPlan is {UseZoneBasedReferenceTopology:true,ReferencePipeAllocation:null},"automatic topology survives assignment/model binding");
  var output=EnergyAssessmentWorker.Execute(configured,allowInstalledMigration:true).Result.Data!;Console.WriteLine("REF9P GAS HOLD "+output.SharedAllowableDesign?.EnergyHold);
  Check(output.SharedAllowableDesign is {FullReferenceEnergyAvailable:true,ResolvedPipeAllocation:not null}&&output.Scenarios.Count==6,"automatic modeled reference network and six energy states");
  var design=output.SharedAllowableDesign!; var shares=design.ResolvedPipeAllocation!;
  Check(shares.Zones.All(z=>new[]{z.HeatingMain,z.HeatingRiser,z.HeatingBranch,z.DhwRiser,z.DhwBranch}.All(x=>Math.Abs(x-.5)<1e-12)),"equal-zone length fractions");
  var manual=EnergyAssessmentWorker.Execute(model with{SharedMonthlyPlan=plan with{ReferencePipeAllocation=shares}},allowInstalledMigration:true).Result.Data!;
  Check(manual.SharedAllowableDesign is {FullReferenceEnergyAvailable:true}&&manual.SharedAllowableDesign.ReferenceEnergy!.Energy.Heb.ToArray().SequenceEqual(design.ReferenceEnergy!.Energy.Heb.ToArray())&&manual.SharedAllowableDesign.SiteEnergy!.Energy.Heb.ToArray().SequenceEqual(design.SiteEnergy!.Energy.Heb.ToArray()),"exact automatic/manual HEB parity RK/SK");
  var unequal=project with{UseZones=project.UseZones.Select((z,i)=>z with{ConditionedGrossFloorAreaSquareMetres=design.GrossAreaSquareMetres*(i==0?.25:.75)}).ToArray()};
  var ua=H5050SharedReferenceSettlement.MaterializeZoneBasedAllocation(unequal,design);Check(ua.Zones.Select((z,i)=>new[]{z.HeatingMain,z.HeatingRiser,z.HeatingBranch,z.DhwRiser,z.DhwBranch}.All(x=>Math.Abs(x-(i==0?.25:.75))<1e-12)).All(x=>x),"unequal zone BF reconstructs lengths");
  bool held=false;try{SharedAuthoringRuntime.SelectReferenceTopology(plan with{ReferencePipeAllocation=shares},true);}catch(InvalidOperationException){held=true;}Check(held,"conflicting explicit and automatic topology refused");
  Check(EnergyAssessmentWorker.Execute(configured,allowInstalledMigration:true).Result.Data!.WasCacheHit,"automatic topology cache");
  if(!H5056HeatingGenerationCatalog.TryResolve(H5056HeatingDhwPreset.EfhPelletLowTemperature70_55,out var pelletRow))throw new Exception("pellet generator row absent");
  var pellet=auto with{Generator=pelletRow with{NominalPowerPerSystemKilowatts=24},FuelCarrier=H5056EnergyCarrier.Biomass,Auxiliary=auto.Auxiliary with{BurnerFanType=H5056AuxiliaryBurnerFanType.SolidFuel,BiomassFeedType=H5056AuxiliaryBiomassFeedType.Screw,ComponentAge=H5056AuxiliaryComponentAge.From2004}};
  var pm=configured with{SharedMonthlyPlan=pellet};var pr=EnergyAssessmentWorker.Execute(pm,allowInstalledMigration:true).Result.Data!;
  Console.WriteLine("REF9P PELLET HOLD "+pr.SharedAllowableDesign?.EnergyHold+" "+string.Join("; ",pr.Diagnostics.Select(x=>x.Message)));
  Check(pr.SharedAllowableDesign is {FullReferenceEnergyAvailable:true}&&pr.Scenarios.Count==6,"independent pellet six-state comparative calculation");
  Check(pr.Scenarios.All(s=>s.Metrics.ContainsKey("HEB")&&s.Metrics.ContainsKey("EEB")&&s.Metrics.ContainsKey("PEB")&&s.Metrics.ContainsKey("CO2eq")&&!s.Metrics.ContainsKey("fGEE")&&!s.AutomaticCompliance&&!s.IsComplete),"pellet metrics without statutory admission");
  var pd=pr.SharedAllowableDesign!;var co=H5056ExactDefaultCatalog.ReferenceBoiler(H5056EnergyCarrier.Biomass);
  Check(pd.Generator.Fuel==H5056BoilerFuel.Solid&&pd.Generator.EfficiencyA==co.A&&pd.Generator.NominalPowerPerSystemKilowatts==design.Generator.NominalPowerPerSystemKilowatts,"independent pellet reference coefficient and shared RK sizing");
  foreach(var r in new[]{pd.ReferenceEnergy!,pd.SiteEnergy!}){
   var e=r.Energy;var b=e.HeatingBuffer!;
   Check(b.VolumeLitres==H5056HeatingStorageCatalog.DefaultVolumeLitres(H5056HeatingStorageSizingRoute.OtherHeatingSystem,pd.Generator.NominalPowerPerSystemKilowatts)&&b.TotalMonthlyLosses.AnnualSum>0&&b.ConditionedMonthlyLosses.AnnualSum==0&&e.HeatingBufferPump.AnnualSum>0&&e.BiomassBlower.AnnualSum>0,"reference buffer pump blower "+r.Scenario.Scenario);
   Check(r.Scenario.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater).All(f=>f.Carrier==H5050EnergyCarrier.SolidBiogenic)&&Enumerable.Range(0,12).All(m=>Math.Abs(e.Heb[m]-r.Scenario.HeatingEnergyDemand[m])<1e-8),"reference carrier closure "+r.Scenario.Scenario);
   Console.WriteLine($"REF9P PELLET ZUL {r.Scenario.Scenario} HEB={e.Heb.AnnualSum:R} EEB={r.Scenario.FinalEnergyDemand.AnnualSum:R} PEB={r.Scenario.PrimaryEnergyDemand.AnnualSum:R} CO2={r.Scenario.CarbonDioxideEquivalentKilograms.AnnualSum:R} BUFFER={b.VolumeLitres:R} BUFFERLOSS={b.TotalMonthlyLosses.AnnualSum:R} PUMP={e.HeatingBufferPump.AnnualSum:R} BLOWER={e.BiomassBlower.AnnualSum:R}");}
  var direct=H5056SharedMonthlyPlan.CalculateClimateStates(request with{Project=project,SharedMonthlyPlan=pellet});
  Check(direct.All(r=>r.SharedMonthlyComparison!.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater).All(f=>f.Carrier==H5050EnergyCarrier.SolidBiogenic)),"actual pellet carrier distinct from gas");
  foreach(var r in direct){var b=r.SharedMonthlyHeb!;var s=b.Components.Settlement;var pow=K.Table57BiomassFeedPowerKilowatts(24,true,true);
   Check(s.BiomassFeedAuxiliary.AnnualSum>0&&Enumerable.Range(0,12).All(m=>Math.Abs(s.BiomassFeedAuxiliary[m]-K.Eq252HeatingBiomassScrewAuxiliary(pow,s.ZoneInlets.Sum(z=>z.Heating[m]+z.Dhw[m])/24))<1e-8),"actual shared screw feed operator "+r.SharedMonthlyComparison!.Scenario);
   var c=r.SharedMonthlyComparison!;Console.WriteLine($"REF9P PELLET ACTUAL {c.Scenario} HEB={b.AnnualHeb:R} EEB={c.FinalEnergyDemand.AnnualSum:R} PEB={c.PrimaryEnergyDemand.AnnualSum:R} CO2={c.CarbonDioxideEquivalentKilograms.AnnualSum:R}");}
  var edited=EnergyAssessmentWorker.Execute(pm with{SharedMonthlyPlan=pellet with{Generator=pellet.Generator with{NominalPowerPerSystemKilowatts=36}}},allowInstalledMigration:true).Result.Data!;
  Check(edited.SharedAllowableDesign is {FullReferenceEnergyAvailable:true}&&edited.SharedAllowableDesign.ReferenceEnergy!.Energy.Heb.ToArray().SequenceEqual(pd.ReferenceEnergy!.Energy.Heb.ToArray())&&edited.SharedAllowableDesign.SiteEnergy!.Energy.Heb.ToArray().SequenceEqual(pd.SiteEnergy!.Energy.Heb.ToArray())&&!edited.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(pr.Scenarios[0].Metrics["HEB"].Values),"pellet Zul independent of actual rating");
  Check(EnergyAssessmentWorker.Execute(pm with{SharedMonthlyPlan=pellet with{FuelCarrier=H5056EnergyCarrier.NaturalGas}},allowInstalledMigration:true).Result.Data!.Scenarios.Count==0,"reject fuel mismatch");
  Check(EnergyAssessmentWorker.Execute(pm with{SharedMonthlyPlan=pellet with{Auxiliary=pellet.Auxiliary with{BiomassFeedType=H5056AuxiliaryBiomassFeedType.Blower}}},allowInstalledMigration:true).Result.Data!.Scenarios.Count==0,"reject unsupported actual biomass auxiliary");
  var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(pm)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);
  Check((da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data?.SharedAllowableDesign?.FullReferenceEnergyAvailable==true,"ordinary Calculate publishes six pellet comparison states");
  Console.WriteLine($"REF9P FINAL {n} PASS");
 }
}
