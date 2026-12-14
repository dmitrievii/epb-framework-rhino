using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Climate;
using IVANCALC.Epb.Iso52010;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Standalone EN ISO 52010-1 M1-13 irradiance transposition for one generic analytical surface orientation.</summary>
public sealed class ExternalClimateComponent : GH_Component
{
    public ExternalClimateComponent() : base(
        "External Climate", "External Climate",
        "EN ISO 52010-1 hourly external-climate conversion and Perez irradiance transposition. In a complete EPB workflow surface orientation will normally come from analytical building geometry.",
        "EAW", "02 Climate") { }

    public override Guid ComponentGuid => new("6BC97BE5-2E48-42A3-A02B-6E7550FB42F3");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Climate Dataset", "Climate", "EpbClimateDataset, normally from Weather Data.", GH_ParamAccess.item);
        p.AddNumberParameter("Surface Tilt", "β", "Tilt from horizontal [°], 0..180.", GH_ParamAccess.item);
        p.AddNumberParameter("Surface Azimuth", "Az", "Geographical azimuth of outward normal [°], North=0, East=90, South=180, West=270.", GH_ParamAccess.item);
        p.AddNumberParameter("Ground Reflectivity", "ρg", "Fixed ground solar reflectivity. Annex-B default = 0.20.", GH_ParamAccess.item);
        p.AddTextParameter("Perez Constant", "Perez", "NORMATIVE uses Table-9 K=1.014. DEMO_XLS is validation-only K=1.104 and is not normative production output.", GH_ParamAccess.item);
        p[3].Optional=true; p[4].Optional=true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,4,"Perez Constant",new[]
        {
            new EawValueListItemSpec("Normative Table 9 — K=1.014","\"NORMATIVE\"",true),
            new EawValueListItemSpec("Demo spreadsheet validation — K=1.104","\"DEMO_XLS\"",false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("External Climate", "Result", "Iso52010ClimateResult including hourly direct/diffuse/total irradiance and solar position.", GH_ParamAccess.item);
        p.AddNumberParameter("Annual Irradiation", "H", "Annual unshaded hemispherical irradiation [kWh/m²].", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "EN ISO 52010-1 calculation/provenance report.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("External Climate", "Climate Reader"));
        var raw=Unwrap(EawDataAccess.Object(da,0));
        if(raw is not EpbClimateDataset climate) throw new ArgumentException("Climate Dataset must be an EpbClimateDataset from Weather Data or another IEpbClimateProvider.");
        var tilt=EawDataAccess.Number(da,1,90d);
        var northAz=EawDataAccess.Number(da,2,180d);
        var rho=EawDataAccess.Number(da,3,.20);
        var perez=EawDataAccess.Text(da,4,"NORMATIVE").Trim().ToUpperInvariant();
        var mode=perez switch
        {
            "NORMATIVE"=>Iso52010PerezConstantMode.NormativeTable9,
            "DEMO_XLS"=>Iso52010PerezConstantMode.DemoSpreadsheetCompatibility,
            _=>throw new ArgumentOutOfRangeException("Perez Constant",perez,"Use NORMATIVE or DEMO_XLS.")
        };
        var choices=Iso52010ChoiceSet.AnnexBDefault with{FixedGroundReflectivity=rho,PerezConstantMode=mode};
        var surface=EpbSolarSurfaceOrientation.FromNorthClockwise(tilt,northAz);
        var result=Iso52010Calculator.Calculate(climate,surface,choices);
        da.SetData(0,result); da.SetData(1,result.AnnualTotalHemisphericalIrradiationKWhM2); da.SetData(2,Iso52010Reporting.Report(result));
    }

    private static object? Unwrap(object? value)
    {
        object? current=value;
        for(int i=0;i<5&&current!=null;i++)
        {
            if(current is IGH_Goo goo){var next=goo.ScriptVariable();if(next!=null&&!ReferenceEquals(next,current)){current=next;continue;}}
            break;
        }
        return current;
    }
}
