using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Stage-E normal-workflow adaptive-product authoring surface.</summary>
public sealed class AdaptiveProductComponent : GH_Component
{
    public AdaptiveProductComponent():base(
        "Adaptive Product","Adaptive Product",
        "Defines a source-backed adaptive product for the normal ISO 52016-3 workflow; low-level state mapping remains in Advanced.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("68b32ffb-7fb8-5a60-929e-d6bf54e92c1b");
    public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Element Id","Element","ISO 52016-1 transparent exterior element/window id.",GH_ParamAccess.item);
        p.AddTextParameter("Product Id","Product","Project or product-library adaptive-product identifier.",GH_ParamAccess.item);
        p.AddTextParameter("Product Type","Type","Source-backed Annex-C adaptive-product family.",GH_ParamAccess.item);
        p.AddGenericParameter("Physical States","States","Optional source-backed simplified/detailed state catalog. If omitted, the product remains authorable but is not executable; Stage E does not invent U/g/tau-v or reference-state mappings.",GH_ParamAccess.item);p[3].Optional=true;
        p.AddTextParameter("Element Model","Model","SIMPLIFIED or DETAILED. AUTO infers from the supplied state catalog when possible.",GH_ParamAccess.item);p[4].Optional=true;
        p.AddTextParameter("Provenance","Source","Product/datasheet/library/project evidence identifier.",GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Product Type",new[]{
            new EawValueListItemSpec("External roller / chromogenic","\"EXTERNAL_ROLLER_CHROMOGENIC\"",true),
            new EawValueListItemSpec("Internal roller or chromogenic","\"INTERNAL_ROLLER_CHROMOGENIC\"",false),
            new EawValueListItemSpec("External shutter","\"EXTERNAL_SHUTTER\"",false),
            new EawValueListItemSpec("External venetian","\"EXTERNAL_VENETIAN\"",false),
            new EawValueListItemSpec("Internal venetian","\"INTERNAL_VENETIAN\"",false)});
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Element Model",new[]{
            new EawValueListItemSpec("Auto","\"AUTO\"",true),
            new EawValueListItemSpec("Simplified","\"SIMPLIFIED\"",false),
            new EawValueListItemSpec("Detailed","\"DETAILED\"",false)});
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Adaptive Product","Product","Stage-E typed adaptive-product definition for Adaptive Control Strategy / Auto Control.",GH_ParamAccess.item);
        p.AddGenericParameter("Physical States","States","Resolved executable state catalog when supplied; otherwise null.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Product family/model/state-source resolution and provenance.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var element=EawDataAccess.Text(da,0,string.Empty).Trim();
        var productId=EawDataAccess.Text(da,1,string.Empty).Trim();
        var family=Iso52016Part3AdaptiveScenarioResolver.CanonicalFamily(EawDataAccess.Text(da,2,string.Empty));
        var raw=Unwrap(EawDataAccess.Object(da,3));
        var requested=EawDataAccess.Text(da,4,"AUTO").Trim().ToUpperInvariant();
        var model=requested switch
        {
            "SIMPLIFIED"=>Iso52016Part3AdaptiveElementModel.Simplified,
            "DETAILED"=>Iso52016Part3AdaptiveElementModel.Detailed,
            "AUTO"=>InferModel(raw),
            _=>throw new ArgumentOutOfRangeException("Element Model",requested,null)
        };
        var provenance=EawDataAccess.Text(da,5,string.Empty).Trim();
        var result=new AdaptiveProductDefinition(element,productId,family,model,raw,provenance);result.Validate();
        object? states=null;if(result.HasExecutableStateSource)states=result.ResolveExecutableStateSource();
        da.SetData(0,result);da.SetData(1,states);da.SetData(2,$"ISO 52016-3 Adaptive Product\nElement: {element}\nProduct: {productId}\nFamily: {family}\nModel: {model}\nPhysical states: {(states is null?"UNRESOLVED — source-backed catalog required for execution":states.GetType().Name)}\nSource: {provenance}\nReference State # / extensions / Table-18 axes are not exposed in the normal workflow.");
    }

    private static Iso52016Part3AdaptiveElementModel InferModel(object? source)=>source switch
    {
        Iso52016Part3DetailedAdaptiveStateCatalog=>Iso52016Part3AdaptiveElementModel.Detailed,
        Iso52016Part3AutomatedProductStateCatalogResult { DetailedCatalog:not null, SimplifiedCatalog:null }=>Iso52016Part3AdaptiveElementModel.Detailed,
        _=>Iso52016Part3AdaptiveElementModel.Simplified
    };
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
