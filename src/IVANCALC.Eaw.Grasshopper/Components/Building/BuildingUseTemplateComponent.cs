using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Source-preserving mixed-use composition template. It never collapses multiple room uses to one averaged zone profile.</summary>
public sealed class BuildingUseTemplateComponent : GH_Component
{
    public BuildingUseTemplateComponent():base("Building Use Template","Use Mix","Source-preserving mixed-use building archetype composition. Output is a suggestion/template for zone assignment, not a weighted-average use profile.","EAW","03 Profiles"){}
    public override Guid ComponentGuid=>new("6F2EAA3E-BA2D-4E5C-AC84-3BDFD72FAE11");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Template","Template","SIA2024 user-code building template.",GH_ParamAccess.item);
        p[0].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Building Use Template",
            Sia2024UserCodeProfileLibrary.BuildingTemplates.Select((x,i)=>new EawValueListItemSpec(x.DisplayName,"\""+x.Id+"\"",i==0)).ToArray());
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Use Mix","Mix","Typed profile/floor-area composition for downstream zone assignment tooling.",GH_ParamAccess.item);
        p.AddTextParameter("Profiles","Profiles","Profile IDs in source order.",GH_ParamAccess.list);
        p.AddNumberParameter("Area %","Area %","Floor-area percentages in source order.",GH_ParamAccess.list);
        p.AddTextParameter("Report","Report","Composition, closure check and provenance.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var id=EawDataAccess.Text(da,0,Sia2024UserCodeProfileLibrary.BuildingTemplates[0].Id);
        var mix=Sia2024UserCodeProfileLibrary.ResolveBuildingTemplate(id);
        da.SetData(0,mix);
        da.SetDataList(1,mix.Entries.Select(x=>x.ProfileId));
        da.SetDataList(2,mix.Entries.Select(x=>x.FloorAreaPercent));
        var closure=mix.IsAreaClosed?"PASS":"WARNING";
        if(!mix.IsAreaClosed) AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,$"Template '{mix.DisplayName}' totals {mix.TotalPercent:0.###}% rather than 100%. Values are not silently normalized.");
        if(mix.IsCorrected) AddRuntimeMessage(GH_RuntimeMessageLevel.Remark,$"Template '{mix.DisplayName}' applies an explicit user correction overlay: source total {mix.SourceTotalPercent:0.###}% -> {mix.TotalPercent:0.###}%.");
        da.SetData(3,string.Join(Environment.NewLine,new[]{
            $"Building Use Template: {mix.DisplayName}",
            $"Source: {mix.Source}",
            $"Entries: {mix.Entries.Count}",
            $"Area closure: {mix.TotalPercent:0.###}% [{closure}]",
            mix.IsCorrected?$"Correction: USER_PROVIDED · source total {mix.SourceTotalPercent:0.###}% · {mix.CorrectionNote}":"Correction: none",
            "Semantics: suggestion/template only; no weighted-average zone profile is produced.",
        }.Concat(mix.Entries.Select(x=>$"- {x.ProfileId} · {x.DisplayName}: {x.FloorAreaPercent:0.###}%"))));
    }
}
