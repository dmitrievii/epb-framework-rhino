using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.En16798;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>EN 16798-1 Annex-C informative occupancy/operating profile authoring for the generic EPB path.</summary>
public sealed class OccupancyProfileComponent : GH_Component
{
    public OccupancyProfileComponent() : base(
        "Occupancy Profile", "Occupancy Profile",
        "Selects an EN 16798-1 Annex-C informative default occupancy/operating profile for the generic EPB path. This does not replace the AT2025/B 8110-5 Zone Use component.",
        "EAW", "03 Profiles") { }

    public override Guid ComponentGuid => new("26707052-4F9D-4F83-AE2C-9A7B19D6646B");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Profile", "Profile", "EN 16798-1 Annex-C profile identifier.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 0, "Profile", new[]
        {
            new EawValueListItemSpec("Office — Landscaped", "\"office_landscaped\"", true),
            new EawValueListItemSpec("Office — Single", "\"office_single\"", false),
            new EawValueListItemSpec("School Classroom", "\"school_classroom\"", false),
            new EawValueListItemSpec("Day-care / Kindergarten", "\"day_care_kindergarten\"", false),
            new EawValueListItemSpec("Department Store", "\"department_store\"", false),
            new EawValueListItemSpec("Meeting Room", "\"meeting_room\"", false),
            new EawValueListItemSpec("Restaurant", "\"restaurant\"", false),
            new EawValueListItemSpec("Residential Apartment", "\"residential_apartment\"", false),
            new EawValueListItemSpec("Residential Apartment — Retired", "\"residential_apartment_retired\"", false),
            new EawValueListItemSpec("Residential Detached House", "\"residential_detached_house\"", false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Occupancy Profile", "Profile", "Generic EpbOccupancyOperatingProfile with Annex-C base values and weekday/weekend hourly diversity factors.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Profile/provenance report. Missing values remain explicitly missing.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Occupancy Profile", "Indoor Conditions"));
        var id = EawDataAccess.Text(da, 0, "office_landscaped");
        var profile = En16798Schedules.Get(id);
        da.SetData(0, profile);
        da.SetData(1, En16798Reporting.ProfileReport(profile));
    }
}
