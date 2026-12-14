using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Stage-E normal AVF control. Hourly DAY/HC/RAD/HFLOW are resolved inside Calculate. The user supplies
/// only physical Table-34 air-path ownership and the situation-specific RAD thresholds that ISO 52016-3
/// deliberately does not provide as a universal default.
/// </summary>
public sealed class ActiveFacadeControlComponent : GH_Component
{
    public ActiveFacadeControlComponent():base(
        "Active Facade Control","AVF Control",
        "Defines automatic Table-34 AVF control; hourly control signals are materialized by Calculate from the resolved model and runtime state.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("c7bb9b30-1bfe-578e-8e53-913d4fcd18ec");
    public override GH_Exposure Exposure => GH_Exposure.quarternary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Active Facade States","States","Physical Active Facade states for one transparent element. Current native no-throughflow Table-34 execution needs AVF_II + AVF_EE and an explicit neutral state, normally AVF_BUF.",GH_ParamAccess.list);
        p.AddTextParameter("Part1 Cavity Air Path","Air Path","NONE, SUPPLY, EXTRACT or SUPPLY_AND_EXTRACT. This is the physical ISO 52016-1 ventilation-air path used to resolve Table-34 footnote-a alternatives; it is not an hourly control signal.",GH_ParamAccess.item);
        p.AddNumberParameter("RAD Low","RAD low","Situation-specific low radiation threshold [W/m²] for Table-34 RAD-MODE. ISO 52016-3 Table 33 provides no universal default.",GH_ParamAccess.item);
        p.AddNumberParameter("RAD High","RAD high","Situation-specific high radiation threshold [W/m²] for Table-34 RAD-MODE. Must be greater than RAD Low.",GH_ParamAccess.item);
        p.AddTextParameter("Neutral Mode","Neutral","Explicit physical AVF mode used when automatic HC-MODE=NE, which is outside Table 34. No neutral mode is invented by the runtime.",GH_ParamAccess.item);
        p.AddTextParameter("Control Source","Source","Required provenance for the RAD thresholds and cavity-air-path declaration.",GH_ParamAccess.item);
        p.AddTextParameter("HC Method","HC method","AM1 or AM2. AM1 is the ISO reference default; AM2 is an alternative based on previous completed 24 h outdoor temperature.",GH_ParamAccess.item);p[6].Optional=true;
        p.AddNumberParameter("Property Convergence Tolerance","Tol","Clause 6.5.2 detailed-property convergence tolerance; default 0.03 in the same unit.",GH_ParamAccess.item);p[7].Optional=true;
        p.AddIntegerParameter("Maximum Property Iterations","Max it","Maximum detailed property iterations; default 50.",GH_ParamAccess.item);p[8].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Active Facade Control","Control","Typed Stage-E AVF control definition accepted by canonical Calculate.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Automatic Table-34 mapping and runtime signal ownership summary.",GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Part1 Cavity Air Path",new[]{
            new EawValueListItemSpec("None","\"NONE\"",false),
            new EawValueListItemSpec("Supply","\"SUPPLY\"",false),
            new EawValueListItemSpec("Extract","\"EXTRACT\"",false),
            new EawValueListItemSpec("Supply + extract","\"SUPPLY_AND_EXTRACT\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Neutral Mode",new[]{
            new EawValueListItemSpec("Buffer","\"AVF_BUF\"",false),
            new EawValueListItemSpec("Internal circulation","\"AVF_II\"",false),
            new EawValueListItemSpec("External circulation","\"AVF_EE\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,6,"HC Method",new[]{
            new EawValueListItemSpec("AM1 · 24 h needs + operative T","\"AM1\"",true),
            new EawValueListItemSpec("AM2 · 24 h outdoor T","\"AM2\"",false)});
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var raw=EawDataAccess.ObjectList(da,0).Select(Unwrap).Where(x=>x is not null).ToArray();
        if(raw.Length==0||raw.Any(x=>x is not Iso52016Part3AvfStateBinding))throw new ArgumentException("Active Facade States must contain only physical Iso52016Part3AvfStateBinding values.");
        var catalog=new Iso52016Part3AvfStateCatalog(raw.Cast<Iso52016Part3AvfStateBinding>());
        if(catalog.ElementIds.Count!=1)throw new ArgumentException("One Active Facade Control may own exactly one transparent element; split multiple elements into separate controls.");
        var elementId=catalog.ElementIds[0];
        var path=EawDataAccess.Text(da,1,string.Empty).Trim().ToUpperInvariant();
        var (supply,extract)=path switch
        {
            "NONE"=>(false,false),
            "SUPPLY"=>(true,false),
            "EXTRACT"=>(false,true),
            "SUPPLY_AND_EXTRACT" or "BOTH"=>(true,true),
            _=>throw new ArgumentException("Part1 Cavity Air Path must be NONE, SUPPLY, EXTRACT or SUPPLY_AND_EXTRACT.")
        };
        var low=EawDataAccess.Number(da,2,double.NaN);var high=EawDataAccess.Number(da,3,double.NaN);
        var neutral=Iso52016Part3AvfControlPlan.CanonicalMode(EawDataAccess.Text(da,4,string.Empty));
        var source=EawDataAccess.Text(da,5,string.Empty).Trim();if(string.IsNullOrWhiteSpace(source))throw new ArgumentException("Control Source is required because Table 33 does not provide a universal AVF RAD threshold.");
        var method=EawDataAccess.Text(da,6,"AM1").Trim().ToUpperInvariant() switch
        {
            "AM1"=>Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,
            "AM2"=>Iso52016Part3HcAutomaticMethod.PreviousCompleted24hOutdoorTemperatureAM2,
            _=>throw new ArgumentException("HC Method must be AM1 or AM2.")
        };
        var tol=EawDataAccess.Number(da,7,Iso52016Part3DetailedPropertyConvergence.NormativeDefaultToleranceSameUnit);
        var maxIt=EawDataAccess.Integer(da,8,50);
        var control=new EawAvfControlDefinition($"AVFCTRL:{elementId}",elementId,catalog,supply,extract,low,high,neutral,method,tol,maxIt,source);
        control.Validate();
        var mapping=string.Join("; ",control.PreferredModeByTable34RuleId.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>$"{x.Key}→{x.Value}"));
        da.SetData(0,control);
        da.SetData(1,$"Stage E4 · Automatic AVF Table 34\nElement: {elementId}\nPart1 cavity air path: {path}\nTable-34 mapping: {mapping}\nHC=NE: {neutral} (explicit non-Table34 policy)\nRAD: {low:0.###}…{high:0.###} W/m² with persistence in the deadband\nDAY/HC: automatic runtime\nHFLOW: same-hour ISO 52016-1\nHourly DAY/HC/RAD arrays: NONE\nSource: {source}");
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;
    }
}
