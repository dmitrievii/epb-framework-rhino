using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Normal-workflow ISO 52016-3 control settings with source-backed automatic ScenarioId resolution.</summary>
public sealed class AdaptiveControlStrategyComponent : GH_Component
{
    public AdaptiveControlStrategyComponent():base(
        "Adaptive Settings","Adaptive Settings",
        "Defines normal adaptive-control settings; the Annex-C scenario is resolved automatically from product, control and space context.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("4d6c0b41-41c1-5983-ae4d-2f673d1ac93f");
    public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Adaptive Product","Product","Stage-E Adaptive Product.",GH_ParamAccess.item);
        p.AddTextParameter("Control Type","Control","PASSIVE, MANUAL, MOTORIZED, AUTOMATIC or INTEGRATED.",GH_ParamAccess.item);
        p.AddTextParameter("Space Category","Space","RESIDENTIAL or OFFICE.",GH_ParamAccess.item);
        p.AddBooleanParameter("Heating Available","Heating","Heating service available in the controlled space/context. Used only to resolve the source-backed office Table-C.1 scenario.",GH_ParamAccess.item);p[3].Optional=true;
        p.AddBooleanParameter("Cooling Available","Cooling","Cooling service available in the controlled space/context. Used only to resolve the source-backed office Table-C.1 scenario.",GH_ParamAccess.item);p[4].Optional=true;
        p.AddBooleanParameter("Occupant Correction","Occupant","Apply Annex-C Approach-1 occupant correction where permitted.",GH_ParamAccess.item);p[5].Optional=true;
        p.AddNumberParameter("TINT Fine→High","TINT 1","Operative-temperature threshold [°C], default 22.",GH_ParamAccess.item);p[6].Optional=true;
        p.AddNumberParameter("TINT High→Very High","TINT 2","Operative-temperature threshold [°C], default 24.",GH_ParamAccess.item);p[7].Optional=true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Control Type",new[]{
            new EawValueListItemSpec("Automatic","\"AUTOMATIC\"",true),
            new EawValueListItemSpec("Manual","\"MANUAL\"",false),
            new EawValueListItemSpec("Motorized","\"MOTORIZED\"",false),
            new EawValueListItemSpec("Passive","\"PASSIVE\"",false),
            new EawValueListItemSpec("Integrated (unsupported)","\"INTEGRATED\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Space Category",new[]{
            new EawValueListItemSpec("Residential","\"RESIDENTIAL\"",true),
            new EawValueListItemSpec("Office","\"OFFICE\"",false)});
        EawCanvasControlFactory.ScheduleBooleanToggle(document,this,3,"Heating Available",true);
        EawCanvasControlFactory.ScheduleBooleanToggle(document,this,4,"Cooling Available",false);
        EawCanvasControlFactory.ScheduleBooleanToggle(document,this,5,"Occupant Correction",true);
        UiNormalization.ApplyAdaptiveStrategyVisibility(this,"RESIDENTIAL");
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Adaptive Settings","Settings","Iso52016Part3AdaptiveControlSettings for the existing same-hour ISO 52016-1↔3 control runtime.",GH_ParamAccess.item);
        p.AddTextParameter("Resolved Scenario","Scenario","Internally resolved A1 Table-C.1 ScenarioId, NOT_REQUIRED for passive control.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Scenario-resolution evidence and fail-closed status.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var product=Unwrap(EawDataAccess.Object(da,0)) as AdaptiveProductDefinition??throw new ArgumentException("Adaptive Product expects the Stage-E Adaptive Product component output.");
        product.Validate();
        var type=EawDataAccess.Text(da,1,"AUTOMATIC").Trim().ToUpperInvariant() switch
        {
            "PASSIVE"=>Iso52016Part3ControlType.Passive,
            "MANUAL"=>Iso52016Part3ControlType.Manual,
            "MOTORIZED"=>Iso52016Part3ControlType.Motorized,
            "AUTOMATIC"=>Iso52016Part3ControlType.Automatic,
            "INTEGRATED"=>Iso52016Part3ControlType.Integrated,
            var x=>throw new ArgumentOutOfRangeException("Control Type",x,null)
        };
        var spaceToken=EawDataAccess.Text(da,2,"RESIDENTIAL").Trim().ToUpperInvariant();
        UiNormalization.ApplyAdaptiveStrategyVisibility(this,spaceToken);
        var space=spaceToken switch
        {
            "RESIDENTIAL"=>"residential",
            "OFFICE"=>"office",
            var x=>throw new ArgumentOutOfRangeException("Space Category",x,null)
        };
        var heating=EawDataAccess.Boolean(da,3,true);var cooling=EawDataAccess.Boolean(da,4,false);
        var resolution=Iso52016Part3AdaptiveScenarioResolver.Resolve(product.ElementFamily,type,space,heating,cooling);
        if(resolution.Status==Iso52016Part3ScenarioResolutionStatus.Unsupported)throw new NotSupportedException($"UNSUPPORTED: {resolution.Reason}");
        if(resolution.Status==Iso52016Part3ScenarioResolutionStatus.Unresolved)throw new InvalidOperationException($"UNRESOLVED: {resolution.Reason}");
        var settings=new Iso52016Part3AdaptiveControlSettings(type,product.ElementFamily,space,resolution.ScenarioId,product.ElementModel,EawDataAccess.Boolean(da,5,true),1,1,EawDataAccess.Number(da,6,22),EawDataAccess.Number(da,7,24));settings.Validate();
        da.SetData(0,settings);da.SetData(1,resolution.ScenarioId??"NOT_REQUIRED");da.SetData(2,$"ISO 52016-3 Adaptive Control Strategy\nControl: {type}\nProduct family: {product.ElementFamily}\nSpace: {space}\nHeating/Cooling: {heating}/{cooling}\nScenario: {resolution.ScenarioId??"NOT_REQUIRED"}\nStatus: {resolution.Status}\nSource: {resolution.SourceReference}\n{resolution.Reason}");
    }
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
