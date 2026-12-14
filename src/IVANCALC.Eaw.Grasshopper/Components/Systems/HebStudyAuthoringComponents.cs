using Grasshopper.Kernel;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Native numeric authoring; no JSON, output targets, or hidden validation selection.</summary>
public sealed class HebStudyAuthoringComponent : GH_Component
{
    public HebStudyAuthoringComponent():base("HEB Study","HEB Study","Non-statutory HEB study for the Zone Manager Assignment Plan. Use the existing equipment authoring; compare actual RK/SK and independent allowable RK. No EAW certificate.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("b7b57622-0517-4af6-912f-d89a8de602f0");
    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Study Mode","Mode","ActualReference, ActualSite, AllowableReference, HeatingComparison, SixStateComparison (physical EFH gas (instantaneous or explicitly owned indirect cylinder) with natural ventilation only).",GH_ParamAccess.item);
        p.AddTextParameter("Method Source","Source","Explicit project method/provenance label; not certification.",GH_ParamAccess.item);
        p.AddTextParameter("Allowable Benchmark","Benchmark","MajorRenovation or TightenedNewBuilding. Required only for an allowable comparison.",GH_ParamAccess.item);
        p.AddGenericParameter("RK Climate Classes","RK Classes","Typed HEB Climate Classes; source-declared RK frequency input where applicable.",GH_ParamAccess.item);
        p.AddGenericParameter("SK Climate Classes","SK Classes","Typed HEB Climate Classes; source-declared SK frequency input where applicable.",GH_ParamAccess.item);
        p.AddGenericParameter("Actual Heat Pump Ratings","HP Ratings","Typed HEB HP Ratings, matching the installed generator and storage. Never inherited by allowable equipment.",GH_ParamAccess.item);
        p.AddNumberParameter("RK Design Outdoor Temperature","RK NAT","Optional explicitly sourced actual design temperature [°C].",GH_ParamAccess.item);
        p.AddNumberParameter("SK Design Outdoor Temperature","SK NAT","Optional explicitly sourced actual design temperature [°C].",GH_ParamAccess.item);
        for(var i=2;i<8;i++)p[i].Optional=true;
    }
    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,0,"Study Mode",Enum.GetNames<EawHebStudyMode>().Select(x=>new EawValueListItemSpec(x,$"\"{x}\"",x=="ActualReference")).ToArray());
        EawCanvasControlFactory.ScheduleValueList(document,this,2,"Allowable Benchmark",new[]{new EawValueListItemSpec("Not applicable","\"\"",true)}.Concat(Enum.GetNames<H5050AllowableHwbDiagnostic.DesignBenchmark>().Select(x=>new EawValueListItemSpec(x,$"\"{x}\"",false))).ToArray());
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {p.AddGenericParameter("HEB Study","Study","Connect to Zone Manager HEB Study. Bound into Assignment Plan and EPB Model.",GH_ParamAccess.item);}
    internal static T? Optional<T>(IGH_DataAccess da,int index) where T:class
    {
        var raw=ZoneAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,index));
        return raw is null?null:raw as T??throw new InvalidOperationException($"HEB authoring: input {index} must be {typeof(T).Name}.");
    }
    internal static T Parse<T>(string text) where T:struct,Enum=>Enum.GetNames<T>().Contains(text,StringComparer.OrdinalIgnoreCase)?Enum.Parse<T>(text,true):throw new ArgumentException($"Invalid {typeof(T).Name}: {text}");
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var mode=Parse<EawHebStudyMode>(EawDataAccess.Text(da,0));var source=EawDataAccess.Text(da,1);
        var b=EawDataAccess.Text(da,2);
        var study=new EawHebStudy(mode,source,b.Length==0?null:Parse<H5050AllowableHwbDiagnostic.DesignBenchmark>(b),
            Optional<H5056ComparisonClimateClasses>(da,3),Optional<H5056ComparisonClimateClasses>(da,4),Optional<H5056LocalHeatPumpEquipment>(da,5),
            EawDataAccess.NullableNumber(da,6),EawDataAccess.NullableNumber(da,7)).Freeze();
        da.SetData(0,study);
    }
}

public sealed class HebClimateClassesComponent : GH_Component
{
    public HebClimateClassesComponent():base("HEB Climate Classes","HEB Classes","Explicit source-declared common-year hourly classes for HEB comparison. Not an independent climate or daily chronology.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("0282a716-36a8-457b-8cd2-37b4c6e1d874");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Climate Source","Source","Source identity of temperature frequencies.",GH_ParamAccess.item);
        p.AddTextParameter("Climate Basis","Basis","Reference or Site; no reuse across climates.",GH_ParamAccess.item);
        p.AddNumberParameter("Monthly Class Hours","Hours","792 values in month-major order, 66 lower-edge classes (-30 through 35 °C) per month. Calendar totals checked.",GH_ParamAccess.list);
    }
    public override void AddedToDocument(GH_Document doc)
    {base.AddedToDocument(doc);EawCanvasControlFactory.ScheduleValueList(doc,this,1,"Climate Basis",Enum.GetNames<ClimateBasis>().Select(x=>new EawValueListItemSpec(x,$"\"{x}\"",x=="Reference")).ToArray());}
    protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddGenericParameter("Climate Classes","Classes","Source-declared typed classes; connect to matching HEB Study climate input.",GH_ParamAccess.item);
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var values=EawDataAccess.NumberList(da,2);if(values.Count!=792)throw new ArgumentException("Exactly 12 x 66 climate frequency values required.");
        var classes=new H5056ComparisonClimateClasses(EawDataAccess.Text(da,0),values.Chunk(66).ToArray(),HebStudyAuthoringComponent.Parse<ClimateBasis>(EawDataAccess.Text(da,1)));
        da.SetData(0,classes with {Hours=classes.CopyHours()});
    }
}

public sealed class HebHeatPumpRatingsComponent : GH_Component
{
    public HebHeatPumpRatingsComponent():base("HEB Heat Pump Ratings","HEB HP Ratings","Explicit installed-equipment characteristics for currently supported local heat-pump HEB comparison. Ratings must match existing equipment definitions; no reference inheritance.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("c38ec2e8-5851-45f0-8563-55ea6ce08771");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Equipment Source","Source","Manufacturer or project equipment source reference.",GH_ParamAccess.item);
        p.AddNumberParameter("Rated Heat Pump","HP kW","Nominal heat-pump thermal power [kW].",GH_ParamAccess.item);
        p.AddNumberParameter("Heating Buffer","Buffer L","Heating buffer [L]; explicit 0 if absent.",GH_ParamAccess.item);
        p.AddNumberParameter("DHW Storage","DHW L","Shared HP DHW storage [L]; explicit 0 if absent.",GH_ParamAccess.item);
        p.AddNumberParameter("Backup Boiler","Backup kW","Backup boiler thermal power [kW]; explicit 0 if absent.",GH_ParamAccess.item);
        p.AddNumberParameter("Fan Power","Fan kW","Electric fan power [kW].",GH_ParamAccess.item);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddGenericParameter("Heat Pump Ratings","Ratings","Typed actual-equipment ratings.",GH_ParamAccess.item);
    protected override void SolveInstance(IGH_DataAccess da)
    {
        var source=EawDataAccess.Text(da,0);var x=Enumerable.Range(1,5).Select(i=>EawDataAccess.NullableNumber(da,i)??throw new ArgumentException("Explicit equipment value required: input "+i)).ToArray();
        if(string.IsNullOrWhiteSpace(source)||x.Any(v=>!double.IsFinite(v)||v<0)||x[0]<=0)throw new ArgumentException("Invalid source or heat-pump ratings.");
        da.SetData(0,new H5056LocalHeatPumpEquipment(source,x[0],x[1],x[2],x[3],x[4]));
    }
}
