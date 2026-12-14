using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using Grasshopper.Kernel;

internal static class Ref9nWorkerTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)
    {
        Ref9mWorkerTests.Run(request,expected);
        var n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF9N: "+name);n++;}
        var plan=request.SharedMonthlyPlan! with{HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic heating service rating"),FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,CalculateBothActualClimates=true,IncludeReferenceVentilation=true};
        var paired=request with{Project=request.Project with{Location=new ClimateLocation("Aalfang",null,547,ClimateRegion.North,7201)},SharedMonthlyPlan=plan};
        var model=new EawModel("REF9N synthetic two zones","ref9n-worker-test",false){CoreProject=paired.Project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE",SharedMonthlyPlan=plan};
        var result=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!;
        if(result.SharedAllowableDesign is null)Console.WriteLine(string.Join("\n",result.Diagnostics.Select(d=>d.Message)));
        Check(result.SharedAllowableDesign is not null,"automatic allowable design reached through native worker");
        var d=result.SharedAllowableDesign!;
        Check(result.Scenarios.Count==6&&!result.IsComplete&&result.Status=="Partial","six building demand states, partial energy results");
        Check(result.Scenarios.Select(x=>x.CoreScenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.AllowableReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate,H5050ScenarioKind.AllowableSiteClimate}),"six distinct state identities in RK/SK order");
        var zul=result.Scenarios.Where(s=>s.CoreScenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
        Check(zul.All(s=>s.Metrics.Count==1&&s.Metrics.ContainsKey("HWB")&&!s.IsComplete&&!s.AutomaticCompliance&&s.CarrierLedger.Count==0&&s.RequirementChecks.Count==0),"Zul building-only metrics: no invented energy or compliance");
        Check(d.Iteration.Converged&&d.Iteration.AbsoluteDemandResidual<=H5050EquationKernel.ApprovedSpecificHwbAbsoluteTolerance&&!d.StatutoryAdmission&&!d.FullReferenceEnergyAvailable,"RK allowable iteration and explicit non-admission");
        Check(Math.Abs(d.Reference.AnnualHwbKilowattHours/d.GrossAreaSquareMetres-d.Iteration.TargetAnnualHeatingDemand)<=0.01,"replayed RK demand meets numerical target");
        Check(d.Reference.Zones.Count==2&&d.Site.Zones.Count==2&&new[]{d.Reference,d.Site}.All(c=>Enumerable.Range(0,12).All(m=>Math.Abs(c.MonthlyHwbKilowattHours[m]-c.Zones.Sum(z=>z.MonthlyHwbKilowattHours[m]))<1e-8)),"zone-to-building conservation in RK and SK");
        Check(!d.Reference.MonthlyHwbKilowattHours.SequenceEqual(d.Site.MonthlyHwbKilowattHours),"independent SK demand with fixed RK design");
        var coefficients=H5056ExactDefaultCatalog.ReferenceBoiler(H5056EnergyCarrier.NaturalGas);
        Check(d.Generator.EfficiencyA==coefficients.A&&d.Generator.StandbyF==coefficients.F&&d.Generator.NominalPowerPerSystemKilowatts==H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(d.HeatingPowerKilowatts,d.DhwPowerKilowatts),"reference gas coefficients and combined rating resolved independently");
        Check(d.Dimensions.StorageLitres==H5056DhwLossCatalog.StorageVolumeLitres(H5056DhwStorageType.IndirectPost1994,d.ReferenceAreaSquareMetres)&&d.Dimensions.HeatingBranchMetres>0&&d.Dimensions.DhwBranchMetres>0,"reference default storage and nonzero branch lengths materialized");
        Check(EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!.WasCacheHit,"design and partial scenarios cached");
        var edited=model with{SharedMonthlyPlan=plan with{Generator=plan.Generator with{NominalPowerPerSystemKilowatts=36}}};
        var next=EnergyAssessmentWorker.Execute(edited,allowInstalledMigration:true).Result.Data!;
        Check(next.SharedAllowableDesign is not null&&!next.WasCacheHit&&next.CalculationFingerprint!=result.CalculationFingerprint,"installed power edit recalculates");
        Check(next.SharedAllowableDesign!.Generator==d.Generator&&next.SharedAllowableDesign.Iteration==d.Iteration&&next.SharedAllowableDesign.Reference.MonthlyHwbKilowattHours.SequenceEqual(d.Reference.MonthlyHwbKilowattHours)&&next.SharedAllowableDesign.Site.MonthlyHwbKilowattHours.SequenceEqual(d.Site.MonthlyHwbKilowattHours),"Zul building/plant design independent of installed power");
        Check(!next.Scenarios[0].Metrics["HEB"].Values.SequenceEqual(result.Scenarios[0].Metrics["HEB"].Values),"installed power changes Actual HEB");
        var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(da);
        var ghOutput=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Check(ghOutput?.SharedAllowableDesign is not null&&ghOutput.Scenarios.Count==6&&!ghOutput.IsComplete,"canonical Calculate publishes reference design and partial scenario set");
        Console.WriteLine($"REF9N DESIGN target={d.Iteration.TargetAnnualHeatingDemand:R} achieved={d.Iteration.AchievedAnnualHeatingDemand:R} residual={d.Iteration.AbsoluteDemandResidual:R} LT={d.Iteration.TransmissionConductanceWattsPerKelvin:R} LV={d.ReferenceVentilationWattsPerKelvin:R} H={d.HeatingPowerKilowatts:R} W={d.DhwPowerKilowatts:R} Combined={d.Generator.NominalPowerPerSystemKilowatts:R} tank={d.Dimensions.StorageLitres:R} RK={d.Reference.AnnualHwbKilowattHours:R} SK={d.Site.AnnualHwbKilowattHours:R}");
        Console.WriteLine($"REF9N FINAL {n} PASS");
    }
}
