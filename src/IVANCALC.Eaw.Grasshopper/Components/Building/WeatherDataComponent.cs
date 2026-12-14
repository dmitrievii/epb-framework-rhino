using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Iso52010;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Generic external hourly weather source. EPW is parsed as an external physical source, not certified as ISO 15927-4.</summary>
public sealed class WeatherDataComponent : GH_Component
{
    public WeatherDataComponent() : base(
        "Weather Data", "Weather Data",
        "Loads an external hourly weather dataset for the generic EPB path. EPW is supported natively. Loading an EPW file does not assert ISO 15927-4 compliance.",
        "EAW", "02 Climate") { }

    public override Guid ComponentGuid => new("D5A9B364-55E1-4D8B-BEAF-B9547A5184B8");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Weather File", "File", "Path to hourly weather file.", GH_ParamAccess.item);
        p.AddTextParameter("Format", "Format", "EPW. TMY/CUSTOM can be supplied through IEpbClimateProvider in code; no parser is guessed here.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document,this,1,"Format",new[]
        {
            new EawValueListItemSpec("EPW — external hourly source","\"EPW\"",true),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Climate Dataset", "Climate", "Generic EpbClimateDataset for ISO 52010-1 and future EPB standards.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Weather-source metadata/provenance report.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Weather Data", "Climate"));
        var path=EawDataAccess.Text(da,0,string.Empty).Trim();
        if(string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Weather File is required.");
        var format=EawDataAccess.Text(da,1,"EPW").Trim().ToUpperInvariant();
        if(format!="EPW") throw new NotSupportedException("Only EPW parsing is native in Phase 7.7. Other hourly sources must implement IEpbClimateProvider; no file semantics are guessed.");
        var ds=new Iso52010EpwProvider().Load(path);
        var tz=ds.Metadata?.TimeZoneHours ?? 0d;
        da.SetData(0,ds);
        da.SetData(1,$"Generic Weather Data\nSource: EPW_EXTERNAL\nDataset: {ds.Id}\nStation: {ds.Metadata?.StationName}\nLat/Lon: {ds.LatitudeDeg:0.####} / {ds.LongitudeDeg:0.####}°\nTime zone: UTC{tz:+0.##;-0.##;0}\nHours: {ds.Samples.Count}\nISO 15927-4 compliance: NOT CLAIMED\nTimestamp semantics: {ds.Metadata?.TimestampMeaning}");
    }
}
