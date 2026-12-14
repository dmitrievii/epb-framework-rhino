using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class AdaptiveEnvelopeAutoControlComponent:GH_Component
{
    public AdaptiveEnvelopeAutoControlComponent():base("Explicit Auto Control","Explicit Auto","Advanced/validation route: builds an ISO 52016-3 simplified or detailed control plan from explicit typed hourly Control Signals and initial persistence state. Normal Stage-E workflows use Adaptive Control and let Calculate materialize signals automatically.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("A7200003-9E4C-4B7F-9C49-720000000003");public override GH_Exposure Exposure => GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Adaptive Settings","Settings","Adaptive Control Settings.",GH_ParamAccess.item);p.AddGenericParameter("Adaptive Product States","States","Automated Product States result or existing simplified/detailed state catalog.",GH_ParamAccess.item);p.AddGenericParameter("Control Signals","Signals","Typed hourly signals from Adaptive Control Signals.",GH_ParamAccess.list);p.AddIntegerParameter("Initial Previous State","Initial #","Optional prior occupied state for Manual/Motorized persistence.",GH_ParamAccess.item);p[3].Optional=true;p.AddTextParameter("Initial Previous RAD","Initial RAD","Optional RL/RH for first-hour Annex-C radiation deadband.",GH_ParamAccess.item);p[4].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Adaptive Control","Control","Existing production adaptive-control plan accepted by EPB Thermal Balance.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","High-level auto-control summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var settings=Unwrap(EawDataAccess.Object(da,0)) as Iso52016Part3AdaptiveControlSettings??throw new ArgumentException("Adaptive Settings is required.");var raw=Unwrap(EawDataAccess.Object(da,1))??throw new ArgumentException("Adaptive Product States is required.");if(raw is AdaptiveProductDefinition product)raw=product.ResolveExecutableStateSource();var signals=EawDataAccess.ObjectList(da,2).Select(Unwrap).OfType<Iso52016Part3HourlyControlSignal>().ToArray();if(signals.Length==0)throw new ArgumentException("Typed Control Signals are required.");var initial=EawDataAccess.NullableInteger(da,3);var rad=EawDataAccess.Text(da,4,string.Empty);if(string.IsNullOrWhiteSpace(rad))rad=null;
        if(settings.ElementModel==Iso52016Part3AdaptiveElementModel.Simplified)
        {
            var cat=raw switch{Iso52016Part3AdaptiveStateCatalog c=>c,Iso52016Part3AutomatedProductStateCatalogResult { SimplifiedCatalog:not null } r=>r.SimplifiedCatalog!,_=>throw new ArgumentException("SIMPLIFIED auto control requires an automated product result with simplified catalog or an existing simplified state catalog.")};var plan=new Iso52016Part3AdaptiveControlPlan(settings,cat,signals,initial,rad);da.SetData(0,plan);da.SetData(1,$"ISO 52016-3 SIMPLIFIED auto plan: {signals.Length} hour(s), {cat.ElementIds.Count} element(s); typed automatic signals; same-hour TINT/HFLOW.");return;
        }
        var dcat=raw switch{Iso52016Part3DetailedAdaptiveStateCatalog c=>c,Iso52016Part3AutomatedProductStateCatalogResult { DetailedCatalog:not null } r=>r.DetailedCatalog!,_=>throw new ArgumentException("DETAILED auto control requires an automated product result with detailed catalog or an existing detailed state catalog.")};var dplan=new Iso52016Part3DetailedAdaptiveControlPlan(settings,dcat,signals,initial,rad);da.SetData(0,dplan);da.SetData(1,$"ISO 52016-3 DETAILED auto plan: {signals.Length} hour(s), {dcat.ElementIds.Count} element(s); external detailed property owner preserved.");
    }
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
