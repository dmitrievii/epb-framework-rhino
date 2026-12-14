using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class H5050ProductionReportComponent : GH_Component
{
    public H5050ProductionReportComponent():base("H5050 Results","H5050 Results","Read the six independent states, RK requirement and restricted accounting. Empty metrics are unavailable, not zero. No calculation or statutory promotion.","EAW","07 Results"){}
    public override Guid ComponentGuid=>new("1f4fe865-2edb-4bb5-b109-a14ca3b98d31");
    public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p)=>p.AddGenericParameter("Result","Result","Calculate Result containing the six-state production receipt.",GH_ParamAccess.item);
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Report","Report","Typed report, including restricted candidates and diagnostics.",GH_ParamAccess.item);
        p.AddTextParameter("Six States","States","CSV rows in Actual RK/SK, Ref RK/SK, Zul RK/SK order; separate candidates follow.",GH_ParamAccess.item);
        p.AddTextParameter("RK Requirement","Requirement","Independent RK requirement values and authority; blank means unavailable.",GH_ParamAccess.item);
        p.AddTextParameter("Diagnostics","Holds","State-specific holds and authority.",GH_ParamAccess.list);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        if(!EawDataAccess.Contract<EawResult>(da,0,out var result)||result.Data is null)throw new ArgumentException("Calculate Result required.");
        var report=H5050ProductionReporting.Build(result.Data);
        if(report is null){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"No six-state H5050 receipt; use the appropriate thermal or hourly result reader.");return;}
        da.SetData(0,report);da.SetData(1,H5050ProductionReporting.StateCsv(report));da.SetData(2,H5050ProductionReporting.RequirementCsv(report));
        da.SetDataList(3,report.States.Concat(report.SeparateCandidates).SelectMany(r=>r.Holds.Select(h=>$"{r.State} [{r.Status}]: {h}")));
    }
}
