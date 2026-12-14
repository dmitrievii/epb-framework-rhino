using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>High-level Table 18 product-state automation for the common declared simplified-property workflow.</summary>
public sealed class AdaptiveProductStatesComponent:GH_Component
{
    public AdaptiveProductStatesComponent():base("Adaptive State Catalog Override","State Catalog","Materializes ISO 52016-3 Table 18 product-compatible physical states and maps them explicitly to normative control-state numbers. U/g/tau-v remain owned by declared external property sources; multidimensional products require an explicit compatibility matrix.","EAW",UiNormalization.AdaptivePanel){}
    public override Guid ComponentGuid=>new("A7200001-9E4C-4B7F-9C49-720000000001");public override GH_Exposure Exposure => GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Element Id","Element","ISO 52016-1 transparent exterior element id.",GH_ParamAccess.item);
        p.AddTextParameter("Product Id","Product","Adaptive product identifier.",GH_ParamAccess.item);
        p.AddTextParameter("Primary States","Primary","Table 18 primary option ids.",GH_ParamAccess.list);
        p.AddTextParameter("Secondary Option 1","Secondary 1","Optional Table 18 secondary-option-1 ids.",GH_ParamAccess.list);p[3].Optional=true;
        p.AddTextParameter("Secondary Option 2","Secondary 2","Optional Table 18 secondary-option-2 ids.",GH_ParamAccess.list);p[4].Optional=true;
        p.AddTextParameter("Allowed Combinations","Compatibility","For multidimensional products: stateId|primary|secondary1|secondary2. Required; no Cartesian product is assumed.",GH_ParamAccess.list);p[5].Optional=true;
        p.AddIntegerParameter("Reference State Numbers","State #","Normative Annex-C/control state numbers aligned with the materialized physical-state order.",GH_ParamAccess.list);
        p.AddIntegerParameter("Reference Extensions","Extension","Normative state extensions aligned with states. Defaults to 1 when omitted.",GH_ParamAccess.list);p[7].Optional=true;
        p.AddNumberParameter("U","U","Declared externally calculated U-values [W/(m²K)] aligned with materialized physical-state order.",GH_ParamAccess.list);
        p.AddNumberParameter("g","g","Declared externally calculated total solar energy transmittance aligned with states.",GH_ParamAccess.list);
        p.AddNumberParameter("tau-v","tau-v","Declared externally calculated daylight transmittance aligned with states.",GH_ParamAccess.list);
        p.AddTextParameter("U Owner","U owner","Property owner/provenance, e.g. ISO10077.",GH_ParamAccess.item);
        p.AddTextParameter("g Owner","g owner","Property owner/provenance, e.g. ISO52022-3.",GH_ParamAccess.item);
        p.AddTextParameter("tau-v Owner","tau owner","Property owner/provenance, e.g. ISO52022-3.",GH_ParamAccess.item);
        p.AddTextParameter("Product Provenance","Evidence","Product/datasheet/project evidence identifier.",GH_ParamAccess.item);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Automated Product States","States","Iso52016Part3AutomatedProductStateCatalogResult.",GH_ParamAccess.item);p.AddGenericParameter("Adaptive Envelope States","Catalog","Existing Iso52016Part3AdaptiveStateCatalog for Adaptive Envelope Auto Control.",GH_ParamAccess.item);p.AddTextParameter("Physical State Ids","Ids","Deterministic physical Table 18 state ids.",GH_ParamAccess.list);p.AddTextParameter("Report","Report","Materialization and property-owner summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var element=EawDataAccess.Text(da,0,string.Empty);var productId=EawDataAccess.Text(da,1,string.Empty);var primary=Strings(da,2);var s1=Strings(da,3);var s2=Strings(da,4);var comboText=Strings(da,5);var prov=EawDataAccess.Text(da,14,string.Empty);
        var opts=new List<Iso52016Part3ProductStateOption>();opts.AddRange(primary.Select(x=>new Iso52016Part3ProductStateOption(Iso52016Part3ProductStateAxis.Primary,x,x,x,prov)));opts.AddRange(s1.Select(x=>new Iso52016Part3ProductStateOption(Iso52016Part3ProductStateAxis.SecondaryOption1,x,x,x,prov)));opts.AddRange(s2.Select(x=>new Iso52016Part3ProductStateOption(Iso52016Part3ProductStateAxis.SecondaryOption2,x,x,x,prov)));
        IReadOnlyList<Iso52016Part3ProductStateCombination>? combos=null;if(comboText.Count>0){var list=new List<Iso52016Part3ProductStateCombination>();foreach(var raw in comboText){var t=raw.Split('|');if(t.Length<2||t.Length>4)throw new ArgumentException("Allowed Combination must be stateId|primary|secondary1|secondary2.");list.Add(new(t[0].Trim(),t[1].Trim(),t.Length>2&&!string.IsNullOrWhiteSpace(t[2])?t[2].Trim():null,t.Length>3&&!string.IsNullOrWhiteSpace(t[3])?t[3].Trim():null,"GH explicit compatibility"));}combos=list;}
        var product=new Iso52016Part3AdaptiveProductDefinition(productId,element,opts,combos,prov);var physical=Iso52016Part3Table18ProductStateMaterializer.Materialize(product);var stateNumbers=Integers(da,6);var exts=Integers(da,7);if(stateNumbers.Count!=physical.Count)throw new ArgumentException($"Reference State Numbers must contain {physical.Count} values aligned with materialized state order.");if(exts.Count==0)exts=Enumerable.Repeat(1,physical.Count).ToArray();if(exts.Count!=physical.Count)throw new ArgumentException($"Reference Extensions must contain {physical.Count} values or be omitted.");var u=EawDataAccess.NumberList(da,8);var g=EawDataAccess.NumberList(da,9);var tau=EawDataAccess.NumberList(da,10);Req(physical.Count,u.Count,"U");Req(physical.Count,g.Count,"g");Req(physical.Count,tau.Count,"tau-v");var uOwner=EawDataAccess.Text(da,11,string.Empty);var gOwner=EawDataAccess.Text(da,12,string.Empty);var tOwner=EawDataAccess.Text(da,13,string.Empty);
        var map=Enumerable.Range(0,physical.Count).Select(i=>new Iso52016Part3ReferenceToPhysicalStateMap(stateNumbers[i],exts[i],physical[i].PhysicalStateId,"GH explicit reference→physical map")).ToArray();var dict=new Dictionary<string,Iso52016Part3SimplifiedProductPropertyResult>(StringComparer.Ordinal);for(var i=0;i<physical.Count;i++)dict[physical[i].PhysicalStateId]=new(u[i],g[i],tau[i],uOwner,gOwner,tOwner,$"{prov}; GH declared physical properties");var provider=new Iso52016Part3DeclaredSimplifiedProductPropertyProvider("GH_DECLARED_PRODUCT_PROPERTIES",dict);var result=Iso52016Part3ProductStateCatalogMaterializer.MaterializeSimplified(product,map,provider);
        da.SetData(0,result);da.SetData(1,result.SimplifiedCatalog!);da.SetDataList(2,result.PhysicalStates.Select(x=>x.PhysicalStateId));da.SetData(3,$"ISO 52016-3 Table 18 product={productId}; element={element}; physical states={physical.Count}; explicit combinations={(combos?.Count??0)}; U owner={uOwner}; g owner={gOwner}; tau-v owner={tOwner}.");
    }
    private static IReadOnlyList<string> Strings(IGH_DataAccess da,int i){var x=new List<string>();da.GetDataList(i,x);return x.Select(v=>v.Trim()).Where(v=>v.Length>0).ToArray();}
    private static IReadOnlyList<int> Integers(IGH_DataAccess da,int i){var x=new List<int>();da.GetDataList(i,x);return x;}
    private static void Req(int n,int actual,string name){if(actual!=n)throw new ArgumentException($"{name} must contain {n} values; got {actual}.");}
}
