using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using Grasshopper.Kernel;

internal static class Ref9mWorkerTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)
    {
        Ref9lWorkerTests.Run(request,expected);
        int n=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF9M: "+name);n++;}
        var plan=request.SharedMonthlyPlan! with{HeatingPumpHours=Array.Empty<double>(),HeatingPumpRating=new("G",12,"synthetic heating service rating"),FuelCarrier=H5056EnergyCarrier.NaturalGas,HigherToLowerHeatingValueFactor=0,CalculateBothActualClimates=true,IncludeReferenceVentilation=true,IncludeAllowableDesign=false};
        var paired=request with{Project=request.Project with{Location=new IVANCALC.Eaw.Core.Model.ClimateLocation("Aalfang",null,547,IVANCALC.Eaw.Core.Model.ClimateRegion.North,7201)},SharedMonthlyPlan=plan};
        var states=H5056SharedMonthlyPlan.CalculateClimateStates(paired);
        Check(states.Count==4,"four independent actual/reference ventilation climate runs");
        Check(states.Select(x=>x.SharedMonthlyComparison!.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.ReferenceVentilationReferenceClimate,H5050ScenarioKind.RealSiteClimate,H5050ScenarioKind.ReferenceVentilationSiteClimate}),"correct distinct state identities");
        foreach(var run in states){var b=run.SharedMonthlyHeb!; var c=run.SharedMonthlyComparison!;
            Check(Enumerable.Range(0,12).All(m=>Math.Abs(b.Components.ResolvedHeatingPumpHours[m]-b.Components.Zones.Sum(z=>z.HeatingInlet[m])/12)<1e-8),"rating-based operation equals aggregate service input / rating");
            Check(!b.StatutoryAdmission&&run.H5050FinalEnergy is null&&c.FinalEnergyDemand.ToArray().All(double.IsFinite),"finite comparison ledger, no statutory posting");
            Console.WriteLine($"REF9M STATE {c.Scenario} HEB={b.AnnualHeb:G17} EEB={c.FinalEnergyDemand.ToArray().Sum():G17} PEB={c.PrimaryEnergyDemand.ToArray().Sum():G17} CO2={c.CarbonDioxideEquivalentKilograms.ToArray().Sum():G17}");
        }
        var model=new EawModel("REF9M synthetic two zones","ref9m-worker-test",false){CoreProject=paired.Project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE",SharedMonthlyPlan=plan};
        var rows=plan.Emissions.Select(e=>new EawZoneAssignmentRow(e.Id.Value,e.Id.Value,plan.BuildingId,0,"synthetic","","","","","","","","","","")).ToArray();
        var assignment=new EawZoneAssignmentPlan("REF9M test","assignment",false){Rows=rows,BuildingOwnershipView=plan.Owner};
        var attached=SharedAuthoringRuntime.Attach(assignment,plan);
        Check(attached.SharedMonthlyPlan is not null,"shared equipment is frozen in assignment plan");
        var bound=SharedAuthoringRuntime.Bind(model with{SharedMonthlyPlan=null},attached);
        Check(bound.SharedMonthlyPlan is not null,"assignment binds into EPB model");
        bool held=false;try{SharedAuthoringRuntime.Attach(assignment with{Rows=rows.Take(1).ToArray()},plan);}catch(InvalidOperationException){held=true;}
        Check(held,"incomplete assignment roster rejected");
        model=bound;
        var output=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!;
        if(output.Scenarios.Count!=4)Console.WriteLine(string.Join("\n",output.Diagnostics.Select(d=>d.Message)));
        Check(output.Scenarios.Count==4&&!output.IsComplete&&output.Status=="Partial","worker publishes four partial states");
        Check(output.Scenarios.All(s=>s.Metrics.ContainsKey("HEB")&&s.Metrics.ContainsKey("EEB")&&s.Metrics.ContainsKey("PEB")&&!s.AutomaticCompliance),"comparison metrics without automatic compliance");
        Check(EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!.WasCacheHit,"four-state cache hit");
        var conflict=model with{SharedMonthlyPlan=plan with{HeatingPumpHours=Enumerable.Repeat(100d,12).ToArray()}};
        Check(EnergyAssessmentWorker.Execute(conflict,allowInstalledMigration:true).Result.Data!.Scenarios.Count==0,"conflicting operation authorities rejected");
        var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(da);
        var ghOutput=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Check(ghOutput is not null&&ghOutput.Scenarios.Count==4&&!ghOutput.IsComplete,"Calculate component publishes four partial states");
        Check(output.Scenarios.All(s=>s.Metrics.ContainsKey("CO2eq")&&!s.Metrics.ContainsKey("HTEB")&&!s.Metrics.ContainsKey("KB")&&!s.Metrics.ContainsKey("fGEE")),"no unsupported technology, cooling or compliance indicators");
        Console.WriteLine($"REF9M FINAL {n} PASS");
    }
}
