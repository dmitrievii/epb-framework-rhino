using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

public sealed record EawEnergyViewSettings(
    string DisplayMode = "Zone",
    string Metric = "Heating demand",
    string Period = "Annual",
    int Month = 1,
    string Normalization = "Absolute",
    string RangeMode = "Auto",
    double? LegendMinimum = null,
    double? LegendMaximum = null,
    string Palette = "Thermal",
    int LegendSteps = 7,
    bool ReversePalette = false,
    double Transparency = 0.18,
    bool ShowLabels = true,
    bool ShowLegend = true,
    bool Preview = true)
{
    public EawEnergyViewSettings Normalize()
    {
        var month = Math.Clamp(Month, 1, 12);
        var steps = Math.Clamp(LegendSteps, 3, 12);
        var alpha = Math.Clamp(Transparency, 0d, 0.90d);
        return this with { Month = month, LegendSteps = steps, Transparency = alpha };
    }
}

/// <summary>Legacy compatibility component. New definitions configure visualization directly on Energy 3D Viewer.</summary>
public sealed class EnergyViewSettingsComponent : GH_Component
{
    public EnergyViewSettingsComponent() : base(
        "Energy View Settings", "View Settings",
        "Creates visualization-only settings for Energy 3D Viewer. Month is an integer 1..12; no physics or result values are modified.",
        "EAW", "07 Results") { }

    public override Guid ComponentGuid => new("C5FB40E2-A6CE-58B2-9539-9CE1CFC7A821");
    public override GH_Exposure Exposure => GH_Exposure.hidden;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Display Mode", "Mode", "Building, Zone or Surface.", GH_ParamAccess.item);
        p.AddTextParameter("Metric", "Metric", "Metric to visualize. Thermal Balance supports heating/cooling need, temperatures, RH and solar where calculated.", GH_ParamAccess.item);
        p.AddTextParameter("Period", "Period", "Annual or Monthly.", GH_ParamAccess.item);
        p.AddIntegerParameter("Month", "Month", "Month number 1..12 when Period=Monthly.", GH_ParamAccess.item);
        p.AddTextParameter("Normalization", "Normalize", "Absolute, Per floor area, Per volume or Per surface area.", GH_ParamAccess.item);
        p.AddTextParameter("Range Mode", "Range", "Auto or Manual.", GH_ParamAccess.item);
        p.AddNumberParameter("Legend Minimum", "Min", "Manual minimum.", GH_ParamAccess.item);
        p.AddNumberParameter("Legend Maximum", "Max", "Manual maximum.", GH_ParamAccess.item);
        p.AddTextParameter("Palette", "Palette", "Thermal, Cool, Diverging, Viridis or Monochrome.", GH_ParamAccess.item);
        p.AddIntegerParameter("Legend Steps", "Steps", "Legend swatches, 3..12.", GH_ParamAccess.item);
        p.AddBooleanParameter("Reverse Palette", "Reverse", "Reverse low/high palette mapping.", GH_ParamAccess.item);
        p.AddNumberParameter("Transparency", "Alpha", "0 opaque .. 0.90 transparent.", GH_ParamAccess.item);
        p.AddBooleanParameter("Show Labels", "Labels", "Show stable IDs and values.", GH_ParamAccess.item);
        p.AddBooleanParameter("Show Legend", "Legend", "Show viewport legend.", GH_ParamAccess.item);
        p.AddBooleanParameter("Preview", "Preview", "Enable colored viewport preview.", GH_ParamAccess.item);
        for (var i = 0; i < 15; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p) =>
        p.AddGenericParameter("View Settings", "Settings", "Typed EawEnergyViewSettings.", GH_ParamAccess.item);

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 0, "Display Mode", new[] { Item("Building", "Building", false), Item("Zones", "Zone", true), Item("Surfaces", "Surface", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Metric", new[]
        {
            Item("Heating demand", "Heating demand", true), Item("Cooling demand", "Cooling demand", false),
            Item("Heating load", "Heating load", false), Item("Cooling load", "Cooling load", false),
            Item("Operative temperature", "Operative temperature", false), Item("Air temperature", "Air temperature", false),
            Item("Mean radiant temperature", "Mean radiant temperature", false), Item("Free-floating operative temperature", "Free-floating operative temperature", false),
            Item("Relative humidity", "Relative humidity", false), Item("Humidification load", "Humidification load", false), Item("Dehumidification load", "Dehumidification load", false), Item("Solar gains", "Solar gains", false),
            Item("Transmission losses — heating", "Transmission losses — heating", false), Item("Ventilation losses — heating", "Ventilation losses — heating", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Period", new[] { Item("Annual", "Annual", true), Item("Monthly", "Monthly", false) });
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, 3, "Month", 1, 12, 1, 0);
        EawCanvasControlFactory.ScheduleValueList(document, this, 4, "Normalization", new[] { Item("Absolute", "Absolute", true), Item("Per floor area", "Per floor area", false), Item("Per volume", "Per volume", false), Item("Per surface area", "Per surface area", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, 5, "Range Mode", new[] { Item("Automatic", "Auto", true), Item("Manual", "Manual", false) });
        EawCanvasControlFactory.ScheduleValueList(document, this, 8, "Palette", new[] { Item("Thermal", "Thermal", true), Item("Cool", "Cool", false), Item("Diverging", "Diverging", false), Item("Viridis", "Viridis", false), Item("Monochrome", "Monochrome", false) });
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, 9, "Legend Steps", 3, 12, 7, 0);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 10, "Reverse Palette", false);
        EawCanvasControlFactory.ScheduleNumberSlider(document, this, 11, "Transparency", 0, 0.90, 0.18, 2);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 12, "Show Labels", true);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 13, "Show Legend", true);
        EawCanvasControlFactory.ScheduleBooleanToggle(document, this, 14, "Preview", true);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var settings = new EawEnergyViewSettings(
            EawDataAccess.Text(da, 0, "Zone"), EawDataAccess.Text(da, 1, "Heating demand"), EawDataAccess.Text(da, 2, "Annual"),
            EawDataAccess.Integer(da, 3, 1), EawDataAccess.Text(da, 4, "Absolute"), EawDataAccess.Text(da, 5, "Auto"),
            EawDataAccess.NullableNumber(da, 6), EawDataAccess.NullableNumber(da, 7), EawDataAccess.Text(da, 8, "Thermal"),
            EawDataAccess.Integer(da, 9, 7), EawDataAccess.Boolean(da, 10, false), EawDataAccess.Number(da, 11, 0.18),
            EawDataAccess.Boolean(da, 12, true), EawDataAccess.Boolean(da, 13, true), EawDataAccess.Boolean(da, 14, true)).Normalize();
        da.SetData(0, settings);
    }

    private static EawValueListItemSpec Item(string label, string value, bool selected) =>
        new(label, $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"", selected);
}
