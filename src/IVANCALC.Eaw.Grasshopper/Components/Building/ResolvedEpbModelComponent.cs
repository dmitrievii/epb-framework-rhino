using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Climate;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Resolves stable ownership before any generic ISO 52016 hourly materialization.</summary>
public sealed class ResolvedEpbModelComponent : GH_Component
{
    public ResolvedEpbModelComponent() : base(
        "Resolved EPB Model", "Resolved Model",
        "Resolves Building Model construction, climate, use, technical systems, ground and optional interzone-airflow ownership into the typed pre-solver EPB model. Annex-D transmission and airflow topology remain explicit and fail closed.",
        "EAW", "05 Model") { }

    public override Guid ComponentGuid => new("3A9174FC-8760-50D7-9EA7-E4C35E121722");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage C compatibility shim; canonical production path is EPB Model -> Calculate.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Construction Context", "Constructions", "Construction Assignment with stable Building Model ownership.", GH_ParamAccess.item);
        p.AddGenericParameter("Climate", "Climate", "Generic hourly EpbClimateDataset.", GH_ParamAccess.item);
        p.AddGenericParameter("Use Context", "Use", "Use Context applied to all zones. Per-zone mixed-use ownership is supported by the BuildingIntegration API.", GH_ParamAccess.item);
        p.AddGenericParameter("Systems", "Systems", "Required hourly technical-system ownership. Accepts EawHourlySystemOwnershipSet directly or adapts EawBuildingSystems by stable ZoneId.", GH_ParamAccess.item);
        p.AddGenericParameter("Ground Audit", "Ground", "Optional resolved Ground Audit. Required only when the model has ground-coupled boundaries.", GH_ParamAccess.item);
        p.AddGenericParameter("Interzone Airflow", "qV zy", "Optional explicit EawInterzoneAirflowDefinition list. No numerical interzone airflow is invented when unconnected.", GH_ParamAccess.list);
        p[4].Optional=true; p[5].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Resolved EPB Model", "Resolved Model", "Typed EawResolvedEpbModel consumed by Thermal Balance.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Ownership, Annex-D topology and fail-closed diagnostics.", GH_ParamAccess.item);
        p.AddTextParameter("Diagnostics", "Diagnostics", "Resolution diagnostics.", GH_ParamAccess.list);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Resolved EPB Model", "EPB Model"));
        var construction=Unwrap(EawDataAccess.Object(da,0)) as EawConstructionAssignment ?? throw new ArgumentException("Construction Context is required.");
        var climate=Unwrap(EawDataAccess.Object(da,1)) as EpbClimateDataset ?? throw new ArgumentException("Climate must be EpbClimateDataset.");
        var use=Unwrap(EawDataAccess.Object(da,2)) as EawUseContextDefinition ?? throw new ArgumentException("Use Context is required.");
        var systemsRaw=Unwrap(EawDataAccess.Object(da,3));
        var systems=systemsRaw switch
        {
            EawHourlySystemOwnershipSet direct => direct,
            EawBuildingSystems authored => EawHourlySystemOwnershipAdapter.Resolve(authored,construction.BuildingModel ?? throw new InvalidOperationException("Construction Context has no Building Model.")),
            _ => throw new ArgumentException("Systems is required and must be EawHourlySystemOwnershipSet or EawBuildingSystems."),
        };
        var ground=Unwrap(EawDataAccess.Object(da,4)) as EawGroundAuditResult;
        var airflow=EawDataAccess.ObjectList(da,5).Select(Unwrap).OfType<EawInterzoneAirflowDefinition>().ToArray();
        var resolved=EawResolvedEpbModelMaterializer.Create(construction,climate,use,ground,airflow,systems);
        da.SetData(0,resolved); da.SetData(1,resolved.Report); da.SetDataList(2,resolved.Diagnostics);
        if(!resolved.IsResolved) AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Resolved EPB Model is not complete. Inspect diagnostics; no hourly solver input is synthesized.");
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5 && current is not null;i++)
        {
            if(current is IGH_Goo goo)
            {
                var next=goo.ScriptVariable();
                if(next is not null && !ReferenceEquals(next,current)){current=next;continue;}
            }
            break;
        }
        return current;
    }
}
