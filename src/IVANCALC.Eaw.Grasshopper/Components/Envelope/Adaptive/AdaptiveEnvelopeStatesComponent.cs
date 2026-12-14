using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Explicit physical adaptive-envelope state catalog for the ISO 52016-3 advanced hourly route.</summary>
public sealed class AdaptiveEnvelopeStatesComponent : GH_Component
{
    public AdaptiveEnvelopeStatesComponent():base("Adaptive State Override","State Override","Maps normative ISO 52016-3 state numbers/extensions to explicit physical U, g and daylight-transmittance properties. Annex C statistical fractions are not treated as physical properties.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("D18EE733-93C2-4F15-89B1-FD482937C3E5"); public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Element Id","Element","ISO 52016-1 transparent element id(s).",GH_ParamAccess.list);
        p.AddIntegerParameter("State Number","State #","Annex C normative state number, 1..23.",GH_ParamAccess.list);
        p.AddIntegerParameter("State Extension","Ext","Annex C state-extension number. Optional; defaults to 1 for all rows.",GH_ParamAccess.list);
        p.AddTextParameter("State Id","State Id","Physical state identifier(s).",GH_ParamAccess.list);
        p.AddNumberParameter("U-value","U","Physical state U-value [W/(m²K)].",GH_ParamAccess.list);
        p.AddNumberParameter("g-value","g","Physical total solar energy transmittance, 0..1.",GH_ParamAccess.list);
        p.AddNumberParameter("Daylight Transmittance","tau-v","Physical daylight transmittance, 0..1.",GH_ParamAccess.list);
        p.AddTextParameter("Provenance","Source","Physical-property provenance. One text applies to all rows.",GH_ParamAccess.item); p[2].Optional=true;p[7].Optional=true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Adaptive State Catalog","States","Iso52016Part3AdaptiveStateCatalog.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Catalog summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var ids=Strings(da,0);var numbers=Ints(da,1);var ext=Ints(da,2);var stateIds=Strings(da,3);var u=EawDataAccess.NumberList(da,4);var g=EawDataAccess.NumberList(da,5);var tau=EawDataAccess.NumberList(da,6);var prov=EawDataAccess.Text(da,7,"Explicit adaptive-envelope state data");
        var n=ids.Count;if(n==0)throw new ArgumentException("At least one state row is required."); Require(n,numbers.Count,"State Number");Require(n,stateIds.Count,"State Id");Require(n,u.Count,"U-value");Require(n,g.Count,"g-value");Require(n,tau.Count,"Daylight Transmittance");if(ext.Count!=0)Require(n,ext.Count,"State Extension");
        var rows=new List<Iso52016Part3AdaptiveStateBinding>(n);for(var i=0;i<n;i++)rows.Add(new(ids[i],numbers[i],ext.Count==0?1:ext[i],new(stateIds[i],u[i],g[i],tau[i],prov)));
        var catalog=new Iso52016Part3AdaptiveStateCatalog(rows);da.SetData(0,catalog);da.SetData(1,$"ISO 52016-3 physical adaptive states: {rows.Count} bindings / {catalog.ElementIds.Count} element(s). Normative Annex C fractions remain separate decision data.");
    }
    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int index){var x=new List<string>();da.GetDataList(index,x);return x;}
    private static IReadOnlyList<int> Ints(IGH_DataAccess da,int index){var x=new List<int>();da.GetDataList(index,x);return x;}
    private static void Require(int n,int actual,string name){if(actual!=n)throw new ArgumentException($"{name} must contain {n} values; got {actual}.");}
}
