using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Stage-E normal-workflow adaptive control. It carries product + reference-control settings only;
/// hourly DAY/OCC/HC/RAD/GLARE/DAYL signals are owned by Calculate/runtime, not by the user graph.
/// </summary>
public sealed class AdaptiveControlComponent : GH_Component
{
    public AdaptiveControlComponent():base(
        "Adaptive Control","Adaptive Control",
        "Binds an Adaptive Product to an Adaptive Control Strategy for automatic ISO 52016-3 execution. Hourly DAY/OCC/HC/RAD/GLARE/DAYL signals are materialized inside Calculate from Climate, Indoor Conditions and completed ISO 52016-1 history; TINT/HFLOW remain same-hour solver-coupled.",
        "EAW",UiNormalization.AdaptivePanel){}

    public override Guid ComponentGuid=>new("d612fc28-645c-568e-be73-6499cc90ab22");
    public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Adaptive Product","Product","Stage-E Adaptive Product with source-backed executable Physical States.",GH_ParamAccess.item);
        p.AddGenericParameter("Adaptive Settings","Settings","Stage-E Adaptive Control Strategy settings. ScenarioId is already source-resolved by the strategy component.",GH_ParamAccess.item);
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Adaptive Control","Control","Typed Stage-E control definition accepted by canonical Calculate as an optional list input.",GH_ParamAccess.item);
        p.AddTextParameter("Report","Report","Automatic-runtime ownership, source and fail-closed scope.",GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var product=Unwrap(EawDataAccess.Object(da,0)) as AdaptiveProductDefinition
            ?? throw new ArgumentException("Adaptive Product expects the Stage-E Adaptive Product component output.");
        var settings=Unwrap(EawDataAccess.Object(da,1)) as Iso52016Part3AdaptiveControlSettings
            ?? throw new ArgumentException("Adaptive Settings expects the Stage-E Adaptive Control Strategy output.");
        product.Validate();settings.Validate();
        if(settings.ControlType==Iso52016Part3ControlType.Integrated)
            throw new NotSupportedException("CNTRL_INTEGR remains fail-closed; no ISO 52016-3 reference predictive/MPC algorithm is available.");
        if(!string.Equals(Iso52016Part3AdaptiveScenarioResolver.CanonicalFamily(settings.ElementFamily),product.ElementFamily,StringComparison.Ordinal))
            throw new InvalidOperationException($"Adaptive Settings family '{settings.ElementFamily}' does not match Adaptive Product family '{product.ElementFamily}'.");
        if(settings.ElementModel!=product.ElementModel)
            throw new InvalidOperationException($"Adaptive Settings element model {settings.ElementModel} does not match Adaptive Product model {product.ElementModel}.");

        var source=product.ResolveExecutableStateSource();
        var controlId=$"CTRL:{product.ProductId}:{product.ElementId}";
        EawAdaptiveControlDefinition definition=source switch
        {
            Iso52016Part3AdaptiveStateCatalog simplified=>new(controlId,product.ElementId,settings,simplified,null,
                Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,
                $"ISO 52016-3 A1 Annex C automatic runtime; product={product.ProductId}; product-source={product.Provenance}"),
            Iso52016Part3DetailedAdaptiveStateCatalog detailed=>new(controlId,product.ElementId,settings,null,detailed,
                Iso52016Part3HcAutomaticMethod.PreviousCompleted24hNeedsAndOperativeTemperatureAM1,
                $"ISO 52016-3 A1 Annex C automatic runtime; product={product.ProductId}; product-source={product.Provenance}"),
            _=>throw new InvalidOperationException($"Unsupported executable Physical States type '{source.GetType().Name}'.")
        };
        definition=definition.RestrictToElement();definition.Validate();
        da.SetData(0,definition);
        da.SetData(1,$"Stage E · Automatic Runtime Control\nControl: {definition.ControlId}\nElement: {definition.ElementId}\nModel: {definition.ElementModel}\nHC: AM1 previous completed 24 h ISO 52016-1 need + operative temperature\nDAY/RAD/GLARE: Climate + incident-plane irradiance\nOCC: resolved Indoor Conditions/use\nDAYL: LX until a source-backed internal desk-illuminance model exists\nTINT/HFLOW: same-hour solver-coupled\nRaw signals: NONE\nSource: {definition.Source}");
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(var i=0;i<5&&current is not null;i++)
        {
            if(current is IGH_Goo goo)
            {
                var next=goo.ScriptVariable();
                if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}
            }
            break;
        }
        return current;
    }
}
