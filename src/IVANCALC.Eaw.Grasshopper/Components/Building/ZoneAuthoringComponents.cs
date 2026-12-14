using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Names one explicit-zone geometry list before it enters BuildingCreator.</summary>
public sealed class ExplicitZoneGroupComponent : GH_Component
{
    public ExplicitZoneGroupComponent() : base(
        "Explicit Zone Group", "Zone Group",
        "Groups a list of explicit closed zone Breps under one semantic name before Zone Generator. The group survives as SourceGroup metadata; it does not replace stable ZoneId identity.",
        "EAW", "02 Geometry") { }

    public override Guid ComponentGuid => new("0f9121b6-1f67-5db0-a02e-42ff0cf72dc0");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Zones", "Zones", "Explicit closed zone Breps belonging to this semantic group.", GH_ParamAccess.list);
        p.AddTextParameter("Name", "Name", "User-facing group name, e.g. Offices, Corridors or Stairs.", GH_ParamAccess.item);
        var i=p.AddTextParameter("Zone Keys", "Keys", "Optional persistent external keys parallel to Zones. Empty keeps geometry-derived stable identity.", GH_ParamAccess.list); p[i].Optional=true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Zone Group", "Group", "Typed explicit-zone input group. Connect one or more groups to Zone Generator → Zones.", GH_ParamAccess.item);
        p.AddIntegerParameter("Count", "Count", "Number of source zone geometries.", GH_ParamAccess.item);
        p.AddTextParameter("Name", "Name", "Group name for downstream Zone Set filtering if desired.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var zones=EawDataAccess.ObjectList(da,0).Select(Unwrap).Where(x=>x is not null).Cast<object>().ToArray();
        var name=(EawDataAccess.Text(da,1,string.Empty)??string.Empty).Trim();
        var keys=EawDataAccess.TextList(da,2).Select(x=>x?.Trim()??string.Empty).ToArray();
        if(string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Zone Group Name is required.");
        if(zones.Length==0) throw new ArgumentException("Zone Group requires at least one zone geometry.");
        if(keys.Length!=0 && keys.Length!=zones.Length) throw new ArgumentException($"Zone Keys count is {keys.Length}; expected 0 or {zones.Length}.");
        if(keys.Length==0) keys=Enumerable.Repeat(string.Empty,zones.Length).ToArray();
        var group=new EawExplicitZoneGroup(name,zones,keys);
        da.SetData(0,group); da.SetData(1,group.Count); da.SetData(2,name);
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
