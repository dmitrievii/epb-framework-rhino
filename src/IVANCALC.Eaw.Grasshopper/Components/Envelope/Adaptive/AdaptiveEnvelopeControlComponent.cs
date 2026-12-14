using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class AdaptiveEnvelopeControlComponent : GH_Component
{
    public AdaptiveEnvelopeControlComponent():base("Explicit Adaptive Control","Explicit Control","Builds an explicit hourly ISO 52016-3 adaptive-control plan. DAY/HC/RAD/OCC/GLARE/DAYL are supplied explicitly; TINT and HFLOW are derived from the provisional same-hour ISO 52016-1 thermal state.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("EE6C94AD-38DB-41D9-8C14-26B9497F840B"); public override GH_Exposure Exposure => GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Adaptive Settings","Settings","Adaptive Control Settings.",GH_ParamAccess.item);p.AddGenericParameter("Adaptive Envelope States","States","For SIMPLIFIED: one Adaptive State Catalog. For DETAILED: one Detailed State Catalog or a list of Detailed Adaptive Envelope State bindings.",GH_ParamAccess.list);
        p.AddTextParameter("DAY","DAY","Hourly DA/NI series.",GH_ParamAccess.list);p.AddTextParameter("HC","HC","Hourly HE/NE/CO series.",GH_ParamAccess.list);p.AddTextParameter("RAD","RAD","Hourly RL/RH/RX series.",GH_ParamAccess.list);p.AddTextParameter("OCC","OCC","Hourly OCC-AW/OCC-SLP/UNOCC series.",GH_ParamAccess.list);p.AddTextParameter("GLARE","GLARE","Hourly GN/GY/GX series.",GH_ParamAccess.list);p.AddTextParameter("DAYL","DAYL","Hourly LN/LL/LX series.",GH_ParamAccess.list);p.AddIntegerParameter("Initial Previous State","Initial #","Required when the first Manual/Motorized hour is sleeping/unoccupied and no prior occupied hour exists in the supplied series.",GH_ParamAccess.item);p[8].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Adaptive Control","Control","Iso52016Part3AdaptiveControlPlan for EPB Thermal Balance hourly ISO52016 route.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Control-plan summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var settings=Unwrap(EawDataAccess.Object(da,0)) as Iso52016Part3AdaptiveControlSettings??throw new ArgumentException("Adaptive Settings is required.");var rawStates=EawDataAccess.ObjectList(da,1).Select(Unwrap).Where(x=>x is not null).ToArray();if(rawStates.Length==0)throw new ArgumentException("Adaptive Envelope States is required.");
        var day=S(da,2);var hc=S(da,3);var rad=S(da,4);var occ=S(da,5);var glare=S(da,6);var dayl=S(da,7);var n=day.Count;if(n==0)throw new ArgumentException("Hourly control series are required.");Req(n,hc.Count,"HC");Req(n,rad.Count,"RAD");Req(n,occ.Count,"OCC");Req(n,glare.Count,"GLARE");Req(n,dayl.Count,"DAYL");
        var sig=Enumerable.Range(0,n).Select(i=>new Iso52016Part3HourlyControlSignal(day[i].Trim().ToUpperInvariant(),hc[i].Trim().ToUpperInvariant(),rad[i].Trim().ToUpperInvariant(),occ[i].Trim().ToUpperInvariant(),glare[i].Trim().ToUpperInvariant(),dayl[i].Trim().ToUpperInvariant())).ToArray();foreach(var x in sig)x.Validate();
        if(settings.ElementModel==Iso52016Part3AdaptiveElementModel.Detailed)
        {
            Iso52016Part3DetailedAdaptiveStateCatalog catalog;if(rawStates.Length==1&&rawStates[0] is Iso52016Part3DetailedAdaptiveStateCatalog c)catalog=c;else if(rawStates.All(x=>x is Iso52016Part3DetailedAdaptiveStateBinding))catalog=new(rawStates.Cast<Iso52016Part3DetailedAdaptiveStateBinding>());else throw new ArgumentException("DETAILED model requires one detailed catalog or only Detailed Adaptive Envelope State bindings.");
            var plan=new Iso52016Part3DetailedAdaptiveControlPlan(settings,catalog,sig,EawDataAccess.NullableInteger(da,8));da.SetData(0,plan);da.SetData(1,$"ISO 52016-3 DETAILED adaptive plan: {n} hour(s), {catalog.ElementIds.Count} element(s), control={settings.ControlType}; Table 8 nodes couple directly into ISO 52016-1 with 0.03 property convergence.");
        }
        else
        {
            if(rawStates.Length!=1||rawStates[0] is not Iso52016Part3AdaptiveStateCatalog states)throw new ArgumentException("SIMPLIFIED model requires exactly one Adaptive Envelope States catalog.");var plan=new Iso52016Part3AdaptiveControlPlan(settings,states,sig,EawDataAccess.NullableInteger(da,8));da.SetData(0,plan);da.SetData(1,$"ISO 52016-3 SIMPLIFIED adaptive plan: {n} hour(s), {states.ElementIds.Count} element(s), control={settings.ControlType}.");
        }
    }
    private static IReadOnlyList<string>S(IGH_DataAccess da,int i){var x=new List<string>();da.GetDataList(i,x);return x;}private static void Req(int n,int a,string x){if(a!=n)throw new ArgumentException($"{x} must contain {n} values; got {a}.");}
    private static object? Unwrap(object? value){object? current=value;for(var i=0;i<5&&current is not null;i++){if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next is not null&&!ReferenceEquals(next,current)){current=next;continue;}}break;}return current;}
}
