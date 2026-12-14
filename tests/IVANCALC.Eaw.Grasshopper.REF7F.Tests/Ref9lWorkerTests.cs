using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Orchestration;
using Grasshopper.Kernel;

internal static class Ref9lWorkerTests
{
    public static void Run(EawCalculationRequest request,EawOrchestrationResult expected)
    {
        int count=0;
        void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS REF9L WORKER: "+name);count++;}
        var model=new EawModel("REF9L synthetic two zones","ref9l-worker-test",false){CoreProject=request.Project,ClimateBasis=request.ClimateBasis,ThermalBridgeMethod=request.Policies.ThermalBridgeMethod,AuthoringRoute="AT_NORMATIVE",SharedMonthlyPlan=request.SharedMonthlyPlan};
        var first=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!;
        if(first.Scenarios.Count==0)Console.WriteLine(string.Join("\n",first.Diagnostics.Select(d=>d.Message)));
        Check(first.Scenarios.Count==1&&!first.IsComplete&&first.Status=="Partial","ordinary worker publishes only actual partial state");
        Check(first.Scenarios.Single().Metrics["HEB"].Values.SequenceEqual(expected.SharedMonthlyHeb!.Heb.ToArray()),"worker HEB equals direct orchestrator");
        var second=EnergyAssessmentWorker.Execute(model,allowInstalledMigration:true).Result.Data!;
        Check(second.WasCacheHit,"repeat request cached");
        var changed=model with{SharedMonthlyPlan=model.SharedMonthlyPlan! with{HeatingPumpHours=Enumerable.Repeat(50d,12).ToArray()}};
        var third=EnergyAssessmentWorker.Execute(changed,allowInstalledMigration:true).Result.Data!;
        Check(!third.WasCacheHit&&third.Scenarios.Count==1&&third.CalculationFingerprint!=first.CalculationFingerprint,"physical operating input invalidates cache");
        Check(!third.Scenarios.Single().Metrics["HEB"].Values.SequenceEqual(first.Scenarios.Single().Metrics["HEB"].Values),"changed pump operation affects HEB");
        Check(EnergyAssessmentWorker.Execute(model).Result.Data!.Scenarios.Count==0,"non-native route rejected");
        var da=new GH_TestDataAccess().WithInput(0,new EawModelGoo(model)).WithInput(1,true).WithInput(2,"MONTHLY");
        new EawCalculateCompleteComponent().TestSolve(da);
        var output=(da.Data.GetValueOrDefault(0) as EawResultGoo)?.Value.Data;
        Check(output is not null&&output.Scenarios.Count==1&&!output.IsComplete,"canonical Calculate component returns actual HEB");
        Console.WriteLine($"REF9L WORKER FINAL {count}/7 PASS");
    }
}
