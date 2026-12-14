using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using System.Text.Json;

internal static class Ref7fStudyProbe
{
    public static EawHebStudy Author(EawHebStudy study)
    {
        var da=new GH_TestDataAccess().WithInput(0,study.Mode.ToString()).WithInput(1,study.MethodSourceId);
        if(study.Benchmark is {} b)da.WithInput(2,b.ToString());
        H5056ComparisonClimateClasses Classes(H5056ComparisonClimateClasses x)
        {
            var d=new GH_TestDataAccess().WithInput(0,x.SourceId).WithInput(1,x.Basis!.Value.ToString()).WithInput(2,x.Hours.SelectMany(v=>v).ToArray());
            new HebClimateClassesComponent().TestSolve(d);return (H5056ComparisonClimateClasses)d.Data[0]!;
        }
        if(study.ReferenceClasses is {} rk)da.WithInput(3,Classes(rk));
        if(study.SiteClasses is {} sk)da.WithInput(4,Classes(sk));
        if(study.ActualHeatPump is {} eq)
        {
            var d=new GH_TestDataAccess().WithInput(0,eq.SourceId).WithInput(1,eq.NominalHeatPumpKilowatts).WithInput(2,eq.HeatingBufferLitres).WithInput(3,eq.DhwStorageLitres).WithInput(4,eq.BackupBoilerKilowatts).WithInput(5,eq.FanPowerKilowatts);
            new HebHeatPumpRatingsComponent().TestSolve(d);da.WithInput(5,d.Data[0]);
        }
        if(study.ReferenceDesignOutdoorCelsius is {} tr)da.WithInput(6,tr);
        if(study.SiteDesignOutdoorCelsius is {} ts)da.WithInput(7,ts);
        new HebStudyAuthoringComponent().TestSolve(da);return (EawHebStudy)da.Data[0]!;
    }
    public static void Pair(EawModel model,EawHebStudy study,EawReferenceCompatibleResult expected,string id)
    {
        var group=Author(study with {Mode=EawHebStudyMode.HeatingComparison,Benchmark=H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,SiteDesignOutdoorCelsius=-13.4});
        var plan=HebAuthoringRuntime.Attach(new EawZoneAssignmentPlan("Prepared fixture",id,false),group);
        var bound=HebAuthoringRuntime.Bind(model,plan);
        var d=new GH_TestDataAccess().WithInput(0,new EawModelGoo(bound)).WithInput(1,true).WithInput(2,"MONTHLY");
        var c=new EawCalculateCompleteComponent();c.TestSolve(d);
        if(d.Data.GetValueOrDefault(10) is not EawHebStudyResult g || g.StatutoryAdmission || g.States.Count!=3 || g.ActualReference is null || g.ActualSite is null || g.AllowableReference is null ||
            g.ActualReference.MonthlyHebKilowattHours.Zip(expected.MonthlyHebKilowattHours,(a,b)=>Math.Abs(a-b)).Any(x=>x>1e-8) ||
            d.Data.GetValueOrDefault(0) is not null || d.Data.GetValueOrDefault(7) is not null || d.Data.GetValueOrDefault(9) is not null)
            throw new InvalidOperationException("REF7F grouped study mismatch: "+id+"; "+d.Data.GetValueOrDefault(1)+"; "+d.Data.GetValueOrDefault(2));
        Console.WriteLine("REF7F_GROUP,"+JsonSerializer.Serialize(new{Id=id,Result=g}));
        void Reject(GH_TestDataAccess bad,string expectedStatus)
        {
            c.TestSolve(bad);
            if(bad.Data.GetValueOrDefault(0) is not null || bad.Data.GetValueOrDefault(7) is not null || bad.Data.GetValueOrDefault(10) is not null || !(bad.Data.GetValueOrDefault(1)?.ToString()??"").EndsWith(expectedStatus))throw new InvalidOperationException("REF7F group rejection failed.");
            Console.WriteLine("REF7F_NEGATIVE_PASS");
        }
        Reject(new GH_TestDataAccess().WithInput(0,bound).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(9,"{}"),"Failed");
        Reject(new GH_TestDataAccess().WithInput(0,bound).WithInput(1,false).WithInput(2,"MONTHLY"),"NotRun");
        Reject(new GH_TestDataAccess().WithInput(0,bound).WithInput(1,true).WithInput(2,"ISO52016"),"Failed");
        Reject(new GH_TestDataAccess().WithInput(0,bound).WithInput(1,true).WithInput(2,"MONTHLY").WithInput(8,new object()),"Failed");
    }
}
