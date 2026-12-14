using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Grasshopper.Kernel;

internal static class Ref9oWorkerTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)
    {
        Ref9nWorkerTests.Run(request,expected);
        var n=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF9O: "+name);n++;}
        var plan=request.SharedMonthlyPlan! with{HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic heating service rating"),FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,CalculateBothActualClimates=true,IncludeReferenceVentilation=true};
        var paired=request with{Project=request.Project with{Location=new ClimateLocation("Aalfang",null,547,ClimateRegion.North,7201)},SharedMonthlyPlan=plan};
        var model=new EawModel("REF9O synthetic two zones","ref9o-worker-test",false){CoreProject=paired.Project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE",SharedMonthlyPlan=plan};
        var baseline=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!;
        var d=baseline.SharedAllowableDesign!;
        Check(d.ReferenceComponents is not null&&d.SiteComponents is not null,"independent DHW networks and stores materialized for both climates");
        Check(!d.FullReferenceEnergyAvailable&&d.EnergyHold!.Contains("not authored"),"unmapped reference pipe heat destinations explicitly held");
        Check(d.ReferenceComponents!.Dhw.StorageVolumePerSystemLitres==d.Dimensions.StorageLitres&&d.ReferenceComponents.Dhw.BranchLengthPerSystemMetres==d.Dimensions.DhwBranchMetres&&d.ReferenceComponents.Dhw.BranchTemperatureChangeLosses.AnnualSum>0,"independent reference tank and branch losses");
        Check(d.ReferenceComponents.Dhw.ConditionedStorageLosses.AnnualSum==0&&d.ReferenceComponents.Dhw.UnconditionedStorageLosses.AnnualSum>0&&!d.ReferenceComponents.Equipment.Dhw.HasCirculation,"reference EFH tank placement and circulation");
        var shares=new H5050SharedReferenceSettlement.Allocation(paired.Project.UseZones.Select(z=>new H5050SharedReferenceSettlement.ZonePipes(z.Id,.5,.5,.5,.5,.5)).ToArray(),"synthetic equal-length independent reference pipe layout");
        var configured=model with{SharedMonthlyPlan=plan with{ReferencePipeAllocation=shares}};
        var full=EnergyAssessmentWorker.Execute(configured,allowInstalledMigration:true).Result.Data!;
        Console.WriteLine("REF9O ENERGY HOLD "+full.SharedAllowableDesign?.EnergyHold);
        Check(full.SharedAllowableDesign is {FullReferenceEnergyAvailable:true},"paired independent Zul energy states through normal worker");
        var f=full.SharedAllowableDesign!;
        Check(!f.FgeeApplicable&&f.FgeeAuthority.Contains("2025-10-15")&&full.Scenarios.All(s=>!s.Metrics.ContainsKey("fGEE")),"2025 fGEE explicitly not applicable; no legacy quotient posted");
        Check(full.Scenarios.Count==6&&full.Scenarios.All(s=>s.Metrics.ContainsKey("HEB")&&s.Metrics.ContainsKey("EEB")&&s.Metrics.ContainsKey("PEB")&&s.Metrics.ContainsKey("CO2eq")&&!s.AutomaticCompliance&&!s.IsComplete),"six comparative energy ledgers, no statutory admission");
        foreach(var r in new[]{f.ReferenceEnergy!,f.SiteEnergy!}){
            Check(Enumerable.Range(0,12).All(m=>Math.Abs(r.Energy.Heb[m]-r.Scenario.HeatingEnergyDemand[m])<1e-8&&Math.Abs(r.Zones.Sum(z=>z.RecoverableDhw[m])-r.Components.Dhw.RecoverableLosses[m])<1e-8),"monthly energy and recovery closure "+r.Scenario.Scenario);
            Console.WriteLine($"REF9O ENERGY {r.Scenario.Scenario} HEB={r.Energy.Heb.AnnualSum:R} EEB={r.Scenario.FinalEnergyDemand.AnnualSum:R} PEB={r.Scenario.PrimaryEnergyDemand.AnnualSum:R} CO2={r.Scenario.CarbonDioxideEquivalentKilograms.AnnualSum:R} DHWLOSS={r.Components.Dhw.DistributionLosses.AnnualSum:R} STORAGE={r.Components.Dhw.StorageLosses.AnnualSum:R}");
        }
        Check(!full.WasCacheHit&&EnergyAssessmentWorker.Execute(configured,allowInstalledMigration:true).Result.Data!.WasCacheHit,"reference allocation changes fingerprint and caches");
        var changed=configured with{SharedMonthlyPlan=configured.SharedMonthlyPlan! with{Generator=plan.Generator with{NominalPowerPerSystemKilowatts=36}}};
        var edited=EnergyAssessmentWorker.Execute(changed,allowInstalledMigration:true).Result.Data!;
        Check(edited.SharedAllowableDesign is {FullReferenceEnergyAvailable:true}&&Enumerable.Range(0,12).All(m=>Math.Abs(edited.SharedAllowableDesign.ReferenceEnergy!.Energy.Heb[m]-f.ReferenceEnergy!.Energy.Heb[m])<1e-8&&Math.Abs(edited.SharedAllowableDesign.SiteEnergy!.Energy.Heb[m]-f.SiteEnergy!.Energy.Heb[m])<1e-8),"independent Zul HEB after installed generator edit");
        var invalid=configured with{SharedMonthlyPlan=configured.SharedMonthlyPlan! with{ReferencePipeAllocation=shares with{Zones=shares.Zones.Select(z=>z with{DhwRiser=.6}).ToArray()}}};
        var rejected=EnergyAssessmentWorker.Execute(invalid,allowInstalledMigration:true).Result.Data!;
        Check(rejected.SharedAllowableDesign is {FullReferenceEnergyAvailable:false}&&rejected.SharedAllowableDesign.EnergyHold!.Contains("fractions")&&rejected.Scenarios.Count==6,"nonconserving reference pipe allocation refuses both Zul energy states");
        var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(configured)).WithInput(1,true).WithInput(2,"MONTHLY");new EawCalculateCompleteComponent().TestSolve(da);
        Check((da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data?.SharedAllowableDesign?.FullReferenceEnergyAvailable==true,"ordinary Calculate publishes reference energy pair");
        Console.WriteLine($"REF9O FINAL {n} PASS");
    }
}
