using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed class MaterialLibraryComponent : GH_Component
{
    private string? _lastMaterialCategory;
    public MaterialLibraryComponent():base("Material Library","Material Library","Selects a built-in material by category and returns the same Material Layer contract as custom Material Layer. Moisture metadata is retained for future moisture modules.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("75446e54-c988-523d-aec0-acbc02c57d00");
    public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddTextParameter("Type","Type","Material category; filters the Material list.",GH_ParamAccess.item);p.AddTextParameter("Material","Material","Built-in material ID.",GH_ParamAccess.item);p.AddNumberParameter("Thickness","d","Layer thickness [m].",GH_ParamAccess.item);p[0].Optional=true;p[1].Optional=true;}
    public override void AddedToDocument(GH_Document document){base.AddedToDocument(document);var cats=MaterialLibrary.Categories.Select((x,i)=>new EawValueListItemSpec(H(x),"\""+x+"\"",i==0)).ToArray();EawCanvasControlFactory.ScheduleValueList(document,this,0,"Material Type",cats);var first=MaterialLibrary.ByCategory(MaterialLibrary.Categories.First()).Select((x,i)=>new EawValueListItemSpec(x.Name,"\""+x.Id+"\"",i==0)).ToArray();EawCanvasControlFactory.ScheduleValueList(document,this,1,"Material",first);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Material Layer","Layer","Immutable project snapshot of the selected library material + thickness.",GH_ParamAccess.item);p.AddTextParameter("Info","Info","Thermal, moisture and provenance data.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var cat=EawDataAccess.Text(da,0,MaterialLibrary.Categories.First());var rows=MaterialLibrary.ByCategory(cat);if(!string.Equals(_lastMaterialCategory,cat,StringComparison.OrdinalIgnoreCase)){_lastMaterialCategory=cat;var current=EawDataAccess.Text(da,1,string.Empty);EawCanvasControlFactory.ScheduleRefreshValueList(OnPingDocument(),this,1,"Material",rows.Select((x,i)=>new EawValueListItemSpec(x.Name,"\""+x.Id+"\"",string.Equals(x.Id,current,StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(current)&&i==0)).ToArray());}var id=EawDataAccess.Text(da,1,rows.FirstOrDefault()?.Id??string.Empty);if(rows.Count>0&&!rows.Any(x=>x.Id.Equals(id,StringComparison.OrdinalIgnoreCase))) id=rows[0].Id;var layer=MaterialLibrary.CreateLayer(id,EawDataAccess.Number(da,2,0.1));da.SetData(0,layer);da.SetData(1,MaterialLibrary.Report(layer.Data!));}
    private static string H(string x)=>string.Join(" ",x.Split('_',StringSplitOptions.RemoveEmptyEntries).Select(y=>char.ToUpperInvariant(y[0])+y[1..]));
}

public sealed class OpaqueConstructionComponent : GH_Component
{
    public OpaqueConstructionComponent():base("Opaque Construction","Opaque Construction","Creates an opaque construction without owning its wall/roof/floor role. Layer-based and declared-U simplified ISO 52016 routes are both supported.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("c9b6d47c-acbc-5cfd-bbf2-fdd0f9d3bd94"); public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddTextParameter("Name","Name","Optional construction name.",GH_ParamAccess.item);p.AddGenericParameter("Layers","Layers","Material Layer list; optional when a declared U-value is used.",GH_ParamAccess.list);p.AddNumberParameter("U-value","U","Optional declared U [W/(m²·K)].",GH_ParamAccess.item);p.AddTextParameter("C Class","C","EN ISO 52016-1 Table B.14 κm;op class: AUTO, VERY_LIGHT, LIGHT, MEDIUM, HEAVY, VERY_HEAVY. Required for U-only route.",GH_ParamAccess.item);p.AddTextParameter("Mass Distribution","Mass","AUTO, I, E, IE, D or M. U-only route requires explicit I/E/IE/D/M.",GH_ParamAccess.item);p.AddTextParameter("Surface Colour","Colour","Per-construction solar surface-colour class.",GH_ParamAccess.item);p.AddNumberParameter("Nominal Thickness","d","Optional physical/geometry thickness [m]. Useful for U-only wall constructions where ISO 13370 requires dw,e. It does not invent material layers.",GH_ParamAccess.item);for(var i=0;i<7;i++)p[i].Optional=true;}
    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);EawCanvasControlFactory.ScheduleValueList(d,this,3,"C Class",new[]{new EawValueListItemSpec("Auto","\"AUTO\"",true),new EawValueListItemSpec("Very light","\"VERY_LIGHT\"",false),new EawValueListItemSpec("Light","\"LIGHT\"",false),new EawValueListItemSpec("Medium","\"MEDIUM\"",false),new EawValueListItemSpec("Heavy","\"HEAVY\"",false),new EawValueListItemSpec("Very heavy","\"VERY_HEAVY\"",false)});EawCanvasControlFactory.ScheduleValueList(d,this,4,"Mass Distribution",new[]{new EawValueListItemSpec("Auto","\"AUTO\"",true),new EawValueListItemSpec("I","\"I\"",false),new EawValueListItemSpec("E","\"E\"",false),new EawValueListItemSpec("IE","\"IE\"",false),new EawValueListItemSpec("D","\"D\"",false),new EawValueListItemSpec("M","\"M\"",false)});EawCanvasControlFactory.ScheduleValueList(d,this,5,"Surface Colour",new[]{new EawValueListItemSpec("Light — αsol=0.30","\"LIGHT\"",false),new EawValueListItemSpec("Intermediate — αsol=0.60","\"INTERMEDIATE\"",true),new EawValueListItemSpec("Dark — αsol=0.90","\"DARK\"",false)});}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Opaque Construction","Construction","Typed construction; role is assigned only in Construction Set.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Resolved U, κm;op, mass distribution, capabilities and diagnostics.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var layers=EawDataAccess.ObjectList(da,1).Select(U).Select(x=>x switch{EawMaterialLayer m=>m.Data,EawMaterialLayerGoo g=>g.Value.Data,EawMaterialLayerData d=>d,_=>null}).OfType<EawMaterialLayerData>().ToArray();var c=OpaqueConstructionFactory.Create(EawDataAccess.Text(da,0,string.Empty),layers,EawDataAccess.NullableNumber(da,2),EawDataAccess.Text(da,3,"AUTO"),EawDataAccess.Text(da,4,"AUTO"),EawDataAccess.Text(da,5,"INTERMEDIATE"),out var diag);var nominal=EawDataAccess.NullableNumber(da,6);if(nominal.HasValue)c=OpaqueConstructionFactory.WithNominalThickness(c,nominal,"PROJECT_DECLARED_GEOMETRY");da.SetData(0,c);da.SetData(1,c.Summary+Environment.NewLine+string.Join(Environment.NewLine,diag.Select(x=>$"{x.Severity}: {x.Code}: {x.Message}")));}
    private static object? U(object? v){if(v is IGH_Goo g)return g.ScriptVariable();return v;}
}

public sealed class IndoorConditionsOverrideComponent : GH_Component
{
    private string? _lastMethod;
    private static readonly EawDynamicInputSpec Heating=new("Heating Setpoint","θH","Optional project override [°C].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec Cooling=new("Cooling Setpoint","θC","Optional project override [°C].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec Operating=new("Operating Profile","Operating","Optional hourly operating-profile override.",GH_ParamAccess.item,EawDynamicInputKind.Generic);
    private static readonly EawDynamicInputSpec CoolingGains=new("Residential Cooling Internal Gains","q_i,c","Explicit AT monthly residential cooling internal-gain PROJECT OVERRIDE [W/m²]. It does not create or alter a B 8110-5 profile default and does not replace hourly scheduled gains.",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec IeqCategory=new("IEQ Category","IEQ","Indoor-environment category I, II, III or IV. Default II.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec IaqMethod=new("IAQ Method","IAQ","Advanced IAQ calculation route: METHOD1 perceived air quality, METHOD2 substance dilution, or METHOD3 predefined flow.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec AreaPerPerson=new("Area per Person","A/n","METHOD1/METHOD3 occupancy-density basis [m²/person]. Absolute floor area and person count remain zone-owned.",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec PollutionClass=new("Pollution Class","LPB","METHOD1 only: LPB1, LPB2 or LPB3.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec PollutantGeneration=new("Pollutant Generation Density","Gh/A","METHOD2 pollutant generation density [µg/(s·m²)].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec IndoorGuideline=new("Indoor Guideline","Ci","METHOD2 indoor guideline concentration [µg/m³].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec SupplyConcentration=new("Supply Concentration","Co","METHOD2 supply-air concentration [µg/m³]. Must be lower than Ci.",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec VentilationEffectiveness=new("Ventilation Effectiveness","εv","METHOD2 ventilation effectiveness (>0).",GH_ParamAccess.item,EawDynamicInputKind.Number);

    public IndoorConditionsOverrideComponent():base("Indoor Conditions Override","Indoor Override","Advanced, area-independent project overrides. Routine Indoor Conditions keeps IAQ defaults internal; this component exposes only the inputs required by the selected IAQ method.","EAW","03 Profiles"){}
    public override Guid ComponentGuid=>new("e552930d-9325-5931-9890-cbeed246c124"); public override GH_Exposure Exposure=>GH_Exposure.secondary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
#if GRASSHOPPER_STUBS
        foreach(var spec in new[]{Heating,Cooling,Operating,CoolingGains,IeqCategory,IaqMethod,AreaPerPerson,PollutionClass,PollutantGeneration,IndoorGuideline,SupplyConcentration,VentilationEffectiveness}) Add(p,spec);
#else
        foreach(var spec in DesiredInputs("METHOD1")) Add(p,spec);
#endif
    }

    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);ScheduleControls(d,"METHOD1");}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Override","Override","Typed Indoor Conditions override with explicit IAQ/project provenance.",GH_ParamAccess.item);}

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var method=NormalizeMethod(Text(da,"IAQ Method","METHOD1"));
        if(!DynamicInputs.Ensure(this,DesiredInputs(method),d=>{_lastMethod=method;ScheduleControls(d,method);})) return;
#if !GRASSHOPPER_STUBS
        if(!string.Equals(_lastMethod,method,StringComparison.Ordinal))
        {
            _lastMethod=method;
            if(OnPingDocument() is { } document) ScheduleControls(document,method);
        }
#endif
        method=NormalizeMethod(Text(da,"IAQ Method","METHOD1"));
        var heating=Number(da,"Heating Setpoint");var cooling=Number(da,"Cooling Setpoint");
        if(heating is { } h&&!double.IsFinite(h))throw new ArgumentOutOfRangeException("Heating Setpoint");
        if(cooling is { } c&&!double.IsFinite(c))throw new ArgumentOutOfRangeException("Cooling Setpoint");
        if(heating is { } hh&&cooling is { } cc&&cc<hh)throw new ArgumentException("Cooling Setpoint cannot be below Heating Setpoint.");
        var coolingGains=Number(da,"Residential Cooling Internal Gains");
        if(coolingGains is { } qi&&(!double.IsFinite(qi)||qi<0d))throw new ArgumentOutOfRangeException("Residential Cooling Internal Gains","Value must be finite and >= 0 W/m².");
        var area=Number(da,"Area per Person");if(area is { } a&&(!double.IsFinite(a)||a<=0d))throw new ArgumentOutOfRangeException("Area per Person","Value must be finite and >0 m²/person.");
        var gh=Number(da,"Pollutant Generation Density");var ci=Number(da,"Indoor Guideline");var co=Number(da,"Supply Concentration");var ev=Number(da,"Ventilation Effectiveness");
        if(method=="METHOD2")
        {
            if(gh is null||ci is null||co is null||ev is null)throw new ArgumentException("METHOD2 requires Gh/A, Ci, Co and εv.");
            if(!double.IsFinite(gh.Value)||gh.Value<0d||!double.IsFinite(ci.Value)||ci.Value<=0d||!double.IsFinite(co.Value)||co.Value<0d||!double.IsFinite(ev.Value)||ev.Value<=0d)throw new ArgumentOutOfRangeException("METHOD2","Gh/Co must be >=0; Ci/εv must be >0; all values must be finite.");
            if(ci.Value<=co.Value)throw new ArgumentException("METHOD2 requires Ci > Co.");
        }
        var pollution=method=="METHOD1"?NormalizePollution(Text(da,"Pollution Class","LPB2")):"LPB2";
        var ieq=NormalizeIeq(Text(da,"IEQ Category","II"));
        var op=U(Object(da,"Operating Profile")) as IVANCALC.Epb.Core.Occupancy.EpbOccupancyOperatingProfile;
        var result=new EawIndoorConditionsOverrideDefinition(heating,cooling,op,area,gh,ci,co,ev)
        {
            IndoorEnvironmentCategory=ieq,
            VentilationMethod=method,
            PollutionClass=pollution,
            ResidentialCoolingInternalGainsWattsPerSquareMetre=coolingGains,
        };
        da.SetData(0,result);
    }

    public static IReadOnlyList<string> InputNamesForMethod(string? method)=>DesiredInputs(NormalizeMethod(method)).Select(x=>x.Name).ToArray();

    private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(string method)
    {
        var list=new List<EawDynamicInputSpec>{Heating,Cooling,Operating,CoolingGains,IeqCategory,IaqMethod};
        switch(method)
        {
            case "METHOD1": list.Add(AreaPerPerson);list.Add(PollutionClass);break;
            case "METHOD2": list.Add(PollutantGeneration);list.Add(IndoorGuideline);list.Add(SupplyConcentration);list.Add(VentilationEffectiveness);break;
            case "METHOD3": list.Add(AreaPerPerson);break;
            default: throw new ArgumentOutOfRangeException(nameof(method));
        }
        return list;
    }

    private void ScheduleControls(GH_Document d,string method)
    {
        var ieq=I("IEQ Category");if(ieq>=0)EawCanvasControlFactory.ScheduleValueList(d,this,ieq,"IEQ Category",new[]{new EawValueListItemSpec("I — High","\"I\"",false),new EawValueListItemSpec("II — Medium","\"II\"",true),new EawValueListItemSpec("III — Moderate","\"III\"",false),new EawValueListItemSpec("IV — Low","\"IV\"",false)});
        var m=I("IAQ Method");if(m>=0)EawCanvasControlFactory.ScheduleValueList(d,this,m,"IAQ Method",new[]{new EawValueListItemSpec("Method 1 — perceived air quality","\"METHOD1\"",method=="METHOD1"),new EawValueListItemSpec("Method 2 — substance dilution","\"METHOD2\"",method=="METHOD2"),new EawValueListItemSpec("Method 3 — predefined flow","\"METHOD3\"",method=="METHOD3")});
        var p=I("Pollution Class");if(p>=0)EawCanvasControlFactory.ScheduleValueList(d,this,p,"Pollution Class",new[]{new EawValueListItemSpec("LPB1 — very low polluting","\"LPB1\"",false),new EawValueListItemSpec("LPB2 — low polluting","\"LPB2\"",true),new EawValueListItemSpec("LPB3 — non-low polluting","\"LPB3\"",false)});
    }

    private static string NormalizeIeq(string? value){var x=(value??"II").Trim().ToUpperInvariant();return x switch{"I"=>"I","II"=>"II","III"=>"III","IV"=>"IV",_=>throw new ArgumentException("IEQ Category must be I, II, III or IV.")};}

    private static string NormalizeMethod(string? value){var x=(value??"METHOD1").Trim().ToUpperInvariant().Replace(" ",string.Empty).Replace("_",string.Empty).Replace("-",string.Empty);return x switch{"METHOD1" or "M1"=>"METHOD1","METHOD2" or "M2"=>"METHOD2","METHOD3" or "M3"=>"METHOD3",_=>throw new ArgumentException("IAQ Method must be METHOD1, METHOD2 or METHOD3.")};}
    private static string NormalizePollution(string? value){var x=(value??"LPB2").Trim().ToUpperInvariant().Replace(" ",string.Empty).Replace("_",string.Empty).Replace("-",string.Empty);return x switch{"LPB1"=>"LPB1","LPB2"=>"LPB2","LPB3"=>"LPB3",_=>throw new ArgumentException("Pollution Class must be LPB1, LPB2 or LPB3.")};}
    private int I(string name)=>DynamicInputs.IndexOf(this,name);
    private string Text(IGH_DataAccess da,string name,string fallback){var i=I(name);return i<0?fallback:EawDataAccess.Text(da,i,fallback);}
    private double? Number(IGH_DataAccess da,string name){var i=I(name);return i<0?null:EawDataAccess.NullableNumber(da,i);}
    private object? Object(IGH_DataAccess da,string name){var i=I(name);return i<0?null:EawDataAccess.Object(da,i);}
    private static object? U(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
    private static void Add(GH_InputParamManager p,EawDynamicInputSpec s){var i=s.Kind switch{EawDynamicInputKind.Text=>p.AddTextParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Number=>p.AddNumberParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Integer=>p.AddIntegerParameter(s.Name,s.NickName,s.Description,s.Access),_=>p.AddGenericParameter(s.Name,s.NickName,s.Description,s.Access)};p[i].Optional=s.Optional;}
}

public sealed class GlazingOpticalOverrideComponent : GH_Component
{
    public GlazingOpticalOverrideComponent():base("Glazing Optical Override","Glazing Optics","Advanced declared glazing solar/visible optical properties. Keeps detailed τ/ρ values out of the normal Window Construction component.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("290042d9-b0b1-5488-8672-07fbddff0cf4"); public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p){foreach(var x in new[]{("g","g"),("Tv","Tv"),("Tau e front","τe,f"),("Tau e back","τe,b"),("Rho e front","ρe,f"),("Rho e back","ρe,b"),("Tau v front","τv,f"),("Tau v back","τv,b"),("Rho v front","ρv,f"),("Rho v back","ρv,b")})p.AddNumberParameter(x.Item1,x.Item2,"Optical coefficient [0..1].",GH_ParamAccess.item);for(var i=0;i<10;i++)p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Glazing Optical Override","Optics","Typed optical override.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var vals=Enumerable.Range(0,10).Select(i=>EawDataAccess.NullableNumber(da,i)).ToArray();foreach(var v in vals.Where(x=>x.HasValue))if(v<0||v>1||!double.IsFinite(v!.Value))throw new ArgumentOutOfRangeException("Optical coefficient","All optical coefficients must be within [0,1].");Check(vals[2],vals[4],"front solar");Check(vals[3],vals[5],"back solar");Check(vals[6],vals[8],"front visible");Check(vals[7],vals[9],"back visible");da.SetData(0,new EawGlazingOpticalOverrideDefinition(vals[0],vals[1],vals[2],vals[3],vals[4],vals[5],vals[6],vals[7],vals[8],vals[9]));}
    private static void Check(double? t,double? r,string n){if(t.HasValue&&r.HasValue&&t.Value+r.Value>1+1e-12)throw new ArgumentException($"{n}: τ + ρ must be <= 1.");}
}

public sealed class WindowConstructionComponent : GH_Component
{
    private string? _lastControlSignature;
    private static readonly EawDynamicInputSpec Glazing=new("Glazing Type","Glazing","CUSTOM, OVERRIDE or B 8110-6-1 glazing catalogue ID.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec NameInput=new("Name","Name","Optional name.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec Frame=new("Frame","Frame","Frame preset.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec Spacer=new("Spacer","Spacer","Spacer family.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec FrameWidth=new("Frame Width","wf","Frame profile width [m]. Used with the ISO 10077 reference-window geometry; opening W/H belong to the Building Model.",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec Optics=new("Optical Override","Optics","Optional Glazing Optical Override.",GH_ParamAccess.item,EawDynamicInputKind.Generic);
    private static readonly EawDynamicInputSpec Thermal=new("Thermal Glazing","Thermal","CUSTOM only: SINGLE, DOUBLE, TRIPLE.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec Emissivity=new("Emissivity Group","ε","CUSTOM only: glazing emissivity group.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec GasGap=new("Gas Gap","Gap","CUSTOM double/triple only [mm].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec Gas=new("Gas","Gas","CUSTOM double/triple only.",GH_ParamAccess.item,EawDynamicInputKind.Text);
    private static readonly EawDynamicInputSpec UwOverride=new("Uw Override","Uw","OVERRIDE only [W/(m²K)].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec UfOverride=new("Uf Override","Uf","OVERRIDE only [W/(m²K)].",GH_ParamAccess.item,EawDynamicInputKind.Number);
    private static readonly EawDynamicInputSpec UgOverride=new("Ug Override","Ug","OVERRIDE only [W/(m²K)].",GH_ParamAccess.item,EawDynamicInputKind.Number);

    public WindowConstructionComponent():base("Window Construction","Window Construction","Preset-first glazing. The input schema is genuinely mode-dependent: catalogue has no custom/override ports; CUSTOM adds only physical glazing inputs; OVERRIDE adds only declared Uw/Uf/Ug. ψg remains internal window-product data.","EAW","03 Building Physics"){}
    public override Guid ComponentGuid=>new("a4a0af37-c5e6-556e-9454-7baec982731b"); public override GH_Exposure Exposure=>GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
#if GRASSHOPPER_STUBS
        foreach(var spec in new[]{Glazing,NameInput,Frame,Spacer,FrameWidth,Optics,Thermal,Emissivity,GasGap,Gas,UwOverride,UfOverride,UgOverride}) Add(p,spec);
#else
        foreach(var spec in CommonInputs()) Add(p,spec);
#endif
    }

    public override void AddedToDocument(GH_Document d){base.AddedToDocument(d);ScheduleControls(d,"B01","DOUBLE");}

    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Window Construction","Construction","Resolved window construction.",GH_ParamAccess.item);p.AddNumberParameter("Uw","Uw","Resolved Uw [W/(m²K)].",GH_ParamAccess.item);p.AddNumberParameter("Fg","Fg","Glazing fraction used for the ISO 10077 reference-window construction calculation; opening dimensions remain owned by Building Model.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Resolved glazing/frame/geometry/provenance.",GH_ParamAccess.item);}

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var glazing=Text(da,"Glazing Type","B01").Trim().ToUpperInvariant();
        var thermal=Has("Thermal Glazing")?Text(da,"Thermal Glazing","DOUBLE").Trim().ToUpperInvariant():"DOUBLE";
        var desired=DesiredInputs(glazing,thermal);
        var controlSignature=$"{glazing}|{thermal}";
        if(!DynamicInputs.Ensure(this,desired,d=>{_lastControlSignature=controlSignature;ScheduleControls(d,glazing,thermal);})) return;
#if !GRASSHOPPER_STUBS
        if(!string.Equals(_lastControlSignature,controlSignature,StringComparison.Ordinal))
        {
            _lastControlSignature=controlSignature;
            if(OnPingDocument() is { } document) ScheduleControls(document,glazing,thermal);
        }
#endif

        // Re-read after schema convergence by stable parameter name, never by a mode-dependent slot.
        glazing=Text(da,"Glazing Type","B01").Trim().ToUpperInvariant();
        thermal=Has("Thermal Glazing")?Text(da,"Thermal Glazing","DOUBLE").Trim().ToUpperInvariant():"DOUBLE";
        var opt=U(Object(da,"Optical Override")) as EawGlazingOpticalOverrideDefinition;
        var w=WindowConstructionFactory.Create(
            Text(da,"Name",string.Empty),glazing,Text(da,"Frame","PVC_3_CHAMBER"),Text(da,"Spacer","THERMALLY_IMPROVED"),
            null,null,Number(da,"Frame Width"),opt,
            thermal,Text(da,"Emissivity Group","LE_010"),Number(da,"Gas Gap"),Text(da,"Gas","ARGON"),
            Number(da,"Uw Override"),Number(da,"Uf Override"),Number(da,"Ug Override"),out var dg);
        da.SetData(0,w);da.SetData(1,w.Data?.ThermalTransmittanceWattsPerSquareMetreKelvin);da.SetData(2,w.Data?.EffectiveGlazingFraction);da.SetData(3,w.Summary+Environment.NewLine+string.Join(Environment.NewLine,dg.Select(x=>$"{x.Severity}: {x.Message}")));
    }

    public static IReadOnlyList<string> InputNamesForMode(string glazing,string thermal="DOUBLE") => DesiredInputs((glazing??"B01").Trim().ToUpperInvariant(),(thermal??"DOUBLE").Trim().ToUpperInvariant()).Select(x=>x.Name).ToArray();
    public static int[] SupportedGasGapsForThermal(string thermal)=>string.Equals(thermal,"TRIPLE",StringComparison.OrdinalIgnoreCase)?new[]{6,8,12}:new[]{6,8,12,16,20};

    private static IReadOnlyList<EawDynamicInputSpec> CommonInputs()=>new[]{Glazing,NameInput,Frame,Spacer,FrameWidth,Optics};
    private static IReadOnlyList<EawDynamicInputSpec> DesiredInputs(string glazing,string thermal)
    {
        var list=CommonInputs().ToList();
        if(glazing=="CUSTOM")
        {
            list.Add(Thermal);list.Add(Emissivity);
            if(thermal!="SINGLE"){list.Add(GasGap);list.Add(Gas);}
        }
        else if(glazing=="OVERRIDE") { list.Add(UwOverride);list.Add(UfOverride);list.Add(UgOverride); }
        return list;
    }

    private void ScheduleControls(GH_Document d,string glazing,string thermal)
    {
        var glazingIndex=I("Glazing Type");
        if(glazingIndex>=0){var items=new List<EawValueListItemSpec>{new("Custom","\"CUSTOM\"",glazing=="CUSTOM"),new("Override — declared Uw/Uf/Ug","\"OVERRIDE\"",glazing=="OVERRIDE")};items.AddRange(B8110PublicWindowCatalog.All.Select(x=>new EawValueListItemSpec($"{x.Id} — {x.DisplayName} | Ug={x.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin:0.##}, g={x.SolarEnergyTransmittance:0.##}, Tv={x.VisibleTransmittance:0.##}","\""+x.Id+"\"",string.Equals(x.Id,glazing,StringComparison.OrdinalIgnoreCase)||glazing is not ("CUSTOM" or "OVERRIDE")&&x.Id=="B01")));EawCanvasControlFactory.ScheduleValueList(d,this,glazingIndex,"Glazing Type",items);}
        var frame=I("Frame");if(frame>=0)EawCanvasControlFactory.ScheduleValueList(d,this,frame,"Frame",new[]{new EawValueListItemSpec("PVC hollow — 3 chambers","\"PVC_3_CHAMBER\"",true),new EawValueListItemSpec("PVC hollow — 2 chambers","\"PVC_2_CHAMBER\"",false),new EawValueListItemSpec("PUR + metal core","\"PUR_METAL_CORE\"",false)});
        var spacer=I("Spacer");if(spacer>=0)EawCanvasControlFactory.ScheduleValueList(d,this,spacer,"Spacer",new[]{new EawValueListItemSpec("Thermally improved","\"THERMALLY_IMPROVED\"",true),new EawValueListItemSpec("Usual aluminium / steel","\"USUAL_ALUMINIUM_OR_STEEL\"",false)});
        var fw=I("Frame Width");if(fw>=0)EawCanvasControlFactory.ScheduleNumberSlider(d,this,fw,"Frame Width",0.03,0.20,0.08,3);
        if(glazing=="CUSTOM")
        {
            var th=I("Thermal Glazing");if(th>=0)EawCanvasControlFactory.ScheduleValueList(d,this,th,"Thermal Glazing",new[]{new EawValueListItemSpec("Single","\"SINGLE\"",thermal=="SINGLE"),new EawValueListItemSpec("Double","\"DOUBLE\"",thermal is not ("SINGLE" or "TRIPLE")),new EawValueListItemSpec("Triple","\"TRIPLE\"",thermal=="TRIPLE")});
            var em=I("Emissivity Group");if(em>=0)EawCanvasControlFactory.ScheduleValueList(d,this,em,"Emissivity Group",new[]{new EawValueListItemSpec("Low-e 0.10","\"LE_010\"",true),new EawValueListItemSpec("Low-e 0.15","\"LE_015\"",false),new EawValueListItemSpec("Low-e 0.20","\"LE_020\"",false),new EawValueListItemSpec("Low-e 0.05","\"LE_005\"",false),new EawValueListItemSpec("Uncoated glass — εn 0.89","\"UNCOATED_089\"",false)});
            var gas=I("Gas");if(gas>=0)EawCanvasControlFactory.ScheduleValueList(d,this,gas,"Gas",new[]{new EawValueListItemSpec("Argon","\"ARGON\"",true),new EawValueListItemSpec("Air","\"AIR\"",false),new EawValueListItemSpec("Krypton","\"KRYPTON\"",false)});
            var gap=I("Gas Gap");if(gap>=0){var gaps=SupportedGasGapsForThermal(thermal);var items=gaps.Select((x,i)=>new EawValueListItemSpec($"{x} mm",x.ToString(System.Globalization.CultureInfo.InvariantCulture),x==(thermal=="TRIPLE"?12:16))).ToArray();EawCanvasControlFactory.ScheduleValueList(d,this,gap,"Gas Gap",items);EawCanvasControlFactory.ScheduleRefreshValueList(d,this,gap,"Gas Gap",items);}
        }
    }

    private int I(string name)=>DynamicInputs.IndexOf(this,name);
    private bool Has(string name)=>I(name)>=0;
    private string Text(IGH_DataAccess da,string name,string fallback){var i=I(name);return i<0?fallback:EawDataAccess.Text(da,i,fallback);}
    private double? Number(IGH_DataAccess da,string name){var i=I(name);return i<0?null:EawDataAccess.NullableNumber(da,i);}
    private object? Object(IGH_DataAccess da,string name){var i=I(name);return i<0?null:EawDataAccess.Object(da,i);}
    private static object? U(object? v)=>v is IGH_Goo g?g.ScriptVariable():v;
    private static void Add(GH_InputParamManager p,EawDynamicInputSpec s){var i=s.Kind switch{EawDynamicInputKind.Text=>p.AddTextParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Number=>p.AddNumberParameter(s.Name,s.NickName,s.Description,s.Access),EawDynamicInputKind.Integer=>p.AddIntegerParameter(s.Name,s.NickName,s.Description,s.Access),_=>p.AddGenericParameter(s.Name,s.NickName,s.Description,s.Access)};p[i].Optional=s.Optional;}
}

