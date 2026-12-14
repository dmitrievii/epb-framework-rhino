using IVANCALC.Analysis.Contracts;
using System.Text;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
#if !GRASSHOPPER_STUBS
using System.Drawing;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel.Attributes;
using GH_IO.Serialization;
using Rhino.Display;
using Rhino.Geometry;
#endif

namespace IVANCALC.Eaw.Grasshopper.Components;

internal static class EnvelopeAssignmentComponentHelpers
{
    public static object? Unwrap(object? value)=>ZoneAssignmentComponentHelpers.Unwrap(value);
    public static EawWindowSet ResolveWindowSet(BuildingModelSnapshot model,string name,IReadOnlyList<object?> raw,bool invert,string source="WINDOW_SET")
    {
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Window Set Name is required.");
        var refs=model.Openings.Where(x=>x.AreaM2>1e-9).OrderBy(x=>x.OpeningId,StringComparer.Ordinal).Select(x=>AttachNativeOpeningDimensions(EawWindowReference.From(model,x))).ToDictionary(x=>x.OpeningId,StringComparer.Ordinal);
        var selected=new HashSet<string>(StringComparer.Ordinal);var selectors=raw.Select(Unwrap).Where(x=>x is not null).ToArray();
        if(selectors.Length>0)foreach(var s in selectors)switch(s)
        {
            case EawWindowReference w when string.Equals(w.ModelId,model.ModelId,StringComparison.Ordinal):selected.Add(w.OpeningId);break;
            case EawWindowSet set when string.Equals(set.ModelId,model.ModelId,StringComparison.Ordinal):selected.UnionWith(set.OpeningIds);break;
            case OpeningRecord o:selected.Add(o.OpeningId);break;
            case string text:
                var token=text.Trim();if(refs.ContainsKey(token))selected.Add(token);else{var hits=refs.Values.Where(x=>string.Equals(x.Name,token,StringComparison.OrdinalIgnoreCase)).Select(x=>x.OpeningId).ToArray();if(hits.Length==0)throw new ArgumentException($"Window selector '{token}' matches no OpeningId or display name.");selected.UnionWith(hits);}break;
            default:throw new ArgumentException($"Unsupported Window Set selector type '{s!.GetType().FullName}'.");
        }
        selected.RemoveWhere(id=>!refs.ContainsKey(id));if(invert){var all=refs.Keys.ToHashSet(StringComparer.Ordinal);all.ExceptWith(selected);selected=all;}
        var ordered=refs.Values.Where(x=>selected.Contains(x.OpeningId)).OrderBy(x=>x.StoreyIndex).ThenBy(x=>x.ZoneId,StringComparer.Ordinal).ThenBy(x=>x.OpeningId,StringComparer.Ordinal).ToArray();
        return new EawWindowSet($"{name}: {ordered.Length} windows",EawFingerprint.Of(new{model.ModelId,Name=name,Ids=ordered.Select(x=>x.OpeningId).ToArray()}),false){ModelId=model.ModelId,Name=name.Trim(),OpeningIds=ordered.Select(x=>x.OpeningId).ToArray(),Windows=ordered,Source=source};
    }
    internal static EawWindowReference AttachNativeOpeningDimensions(EawWindowReference window)
    {
        if(window.WidthMetres is > 1e-6 && window.HeightMetres is > 1e-6) return window;
#if !GRASSHOPPER_STUBS
        if(!string.IsNullOrWhiteSpace(window.SurfaceElementId) && EawModelGeometryRegistry.TryGet(window.ModelId,out var geo) && geo.Surfaces.TryGetValue(window.SurfaceElementId,out var brep))
        {
            var box=brep.GetBoundingBox(true);
            var a=Rhino.RhinoMath.ToRadians(window.AzimuthDegrees);var t=Rhino.RhinoMath.ToRadians(window.TiltDegrees);
            var n=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!n.Unitize())n=Vector3d.ZAxis;
            var y=Vector3d.ZAxis-n*Vector3d.Multiply(Vector3d.ZAxis,n);if(!y.Unitize()){y=Vector3d.YAxis-n*Vector3d.Multiply(Vector3d.YAxis,n);if(!y.Unitize())y=Vector3d.XAxis;}
            var x=Vector3d.CrossProduct(y,n);
            if(x.Unitize())
            {
                var pts=brep.Vertices.Select(v=>v.Location).ToArray();if(pts.Length<3)pts=box.GetCorners();
                if(pts.Length>=3)
                {
                    var o=box.Center;var px=pts.Select(p=>Vector3d.Multiply(p-o,x)).ToArray();var py=pts.Select(p=>Vector3d.Multiply(p-o,y)).ToArray();
                    var width=px.Max()-px.Min();var height=py.Max()-py.Min();
                    if(width>1e-6&&height>1e-6)return window with{WidthMetres=width,HeightMetres=height};
                }
            }
        }
#endif
        return window;
    }

    public static EawOpaqueSet ResolveOpaqueSet(BuildingModelSnapshot model,string name,IReadOnlyList<object?> raw,bool invert,string source="OPAQUE_SET")
    {
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Opaque Set Name is required.");
        var refs=model.Boundaries.Where(x=>x.NetOpaqueAreaM2>1e-9).OrderBy(x=>x.BoundaryId,StringComparer.Ordinal).Select(x=>EawOpaqueReference.From(model,x)).ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var selected=new HashSet<string>(StringComparer.Ordinal);var selectors=raw.Select(Unwrap).Where(x=>x is not null).ToArray();
        if(selectors.Length==0)selected.UnionWith(refs.Keys);else foreach(var s in selectors)switch(s)
        {
            case EawOpaqueReference o when string.Equals(o.ModelId,model.ModelId,StringComparison.Ordinal):selected.Add(o.BoundaryId);break;
            case EawOpaqueSet set when string.Equals(set.ModelId,model.ModelId,StringComparison.Ordinal):selected.UnionWith(set.BoundaryIds);break;
            case BoundaryRecord b:selected.Add(b.BoundaryId);break;
            case string text:
                var token=text.Trim();if(refs.ContainsKey(token))selected.Add(token);else{var hits=refs.Values.Where(x=>string.Equals(x.Name,token,StringComparison.OrdinalIgnoreCase)).Select(x=>x.BoundaryId).ToArray();if(hits.Length==0)throw new ArgumentException($"Opaque selector '{token}' matches no BoundaryId or display name.");selected.UnionWith(hits);}break;
            default:throw new ArgumentException($"Unsupported Opaque Set selector type '{s!.GetType().FullName}'.");
        }
        selected.RemoveWhere(id=>!refs.ContainsKey(id));if(invert){var all=refs.Keys.ToHashSet(StringComparer.Ordinal);all.ExceptWith(selected);selected=all;}
        var ordered=refs.Values.Where(x=>selected.Contains(x.BoundaryId)).OrderBy(x=>x.StoreyIndex).ThenBy(x=>x.ZoneId,StringComparer.Ordinal).ThenBy(x=>x.BoundaryId,StringComparer.Ordinal).ToArray();
        return new EawOpaqueSet($"{name}: {ordered.Length} surfaces",EawFingerprint.Of(new{model.ModelId,Name=name,Ids=ordered.Select(x=>x.BoundaryId).ToArray()}),false){ModelId=model.ModelId,Name=name.Trim(),BoundaryIds=ordered.Select(x=>x.BoundaryId).ToArray(),Surfaces=ordered,Source=source};
    }
}

public sealed class WindowSetComponent:GH_Component
{
    public WindowSetComponent():base("Window Set","Window Set","Creates an immutable named set of analytical windows. Membership is stored by stable OpeningId, never by baked Rhino geometry.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("539ed1aa-807e-52cb-a870-43de0560a078");public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);p.AddTextParameter("Name","Name","Set name, e.g. SOUTH_BLINDS or OVERHANG_WINDOWS.",GH_ParamAccess.item);var i=p.AddGenericParameter("Windows","Windows","Optional Window Manager references, Window Sets, OpeningIds or OpeningRecord values. Empty selects no windows; use Invert=true with an empty selection to select all windows.",GH_ParamAccess.list);p[i].Optional=true;i=p.AddBooleanParameter("Invert","Invert","Invert final set against all analytical windows.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Window Set","Set","Named analytical Window Set.",GH_ParamAccess.item);p.AddGenericParameter("Windows","Windows","Resolved analytical window references.",GH_ParamAccess.list);p.AddTextParameter("Opening IDs","IDs","Stable OpeningIds.",GH_ParamAccess.list);p.AddIntegerParameter("Count","Count","Window count.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Readable membership.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var model=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");var name=EawDataAccess.Text(da,1,string.Empty);var set=EnvelopeAssignmentComponentHelpers.ResolveWindowSet(model,name,EawDataAccess.ObjectList(da,2).ToArray(),EawDataAccess.Boolean(da,3,false));da.SetData(0,set);da.SetDataList(1,set.Windows);da.SetDataList(2,set.OpeningIds);da.SetData(3,set.OpeningIds.Count);da.SetData(4,$"Window Set {set.Name}\nModel={set.ModelId}\nCount={set.OpeningIds.Count}\n"+string.Join(Environment.NewLine,set.Windows.Select(x=>$"- {x.Name} | {x.OpeningId}")));}
}

public sealed class WindowOverrideComponent:GH_Component
{
#if !GRASSHOPPER_STUBS
    private readonly List<Brep> _shadingBreps=new();
    private readonly List<Mesh> _shadingMeshes=new();
    private BoundingBox _shadingBox=BoundingBox.Empty;
#endif
    public WindowOverrideComponent():base("Window Override","Window Override","Sparse override for a Window Set. Construction, fixed shading and solar protection are independent; unconnected properties inherit defaults.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("4f96fa79-092f-562a-a029-e4880557c19a");public override GH_Exposure Exposure=>GH_Exposure.primary;
#if !GRASSHOPPER_STUBS
    public override BoundingBox ClippingBox=>_shadingBox;
#endif
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Target","Target","Window Set to receive this override.",GH_ParamAccess.item);var i=p.AddGenericParameter("Window Construction","Construction","Optional Window Construction override.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddGenericParameter("Fixed Shading","Fixed Shading","Optional Fixed Shading assigned only to target windows.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddGenericParameter("Solar Protection","Solar Protection","Optional operable Solar Protection assigned only to target windows.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddIntegerParameter("Priority","Priority","Higher priority resolves same-property overlap. Equal-priority contradictory overlaps fail closed.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddBooleanParameter("Enabled","Enabled","Disable without deleting authoring.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Window Override","Override","Addressed window override for Construction Set.",GH_ParamAccess.item);p.AddTextParameter("Adaptive Element IDs","Targets","WIN:<OpeningId> targets for existing Adaptive Product / ISO 52016-3 authoring.",GH_ParamAccess.list);p.AddTextParameter("Report","Report","Override summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var target=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as EawWindowSet??throw new ArgumentException("Target Window Set is required.");var construction=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,1)) as EawWindowConstruction;var fixedShading=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,2)) as EawFixedShading;var solar=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,3)) as EawSolarProtection;var priority=EawDataAccess.Integer(da,4,0);var enabled=EawDataAccess.Boolean(da,5,true);if(construction is null&&fixedShading is null&&solar is null)throw new ArgumentException("Window Override changes no property.");var ov=new EawWindowOverride($"{target.Name}: priority={priority}",EawFingerprint.Of(new{target.ValueFingerprint,C=construction?.ValueFingerprint,F=fixedShading?.ValueFingerprint,S=solar?.ValueFingerprint,priority,enabled}),false){Target=target,Construction=construction,FixedShading=fixedShading,SolarProtection=solar,Priority=priority,Enabled=enabled};
#if !GRASSHOPPER_STUBS
        BuildShadingPreview(target,fixedShading,enabled);
#endif
        da.SetData(0,ov);da.SetDataList(1,ov.AdaptiveElementIds);da.SetData(2,$"Target={target.Name} ({target.OpeningIds.Count})\nConstruction={(construction?.Summary??"inherit")}\nFixed Shading={(fixedShading?.Summary??"inherit")}\nSolar Protection={(solar?.Summary??"inherit")}\nPriority={priority}; Enabled={enabled}");}
#if !GRASSHOPPER_STUBS
    public override void DrawViewportMeshes(IGH_PreviewArgs args){if(args?.Display is null)return;var material=new DisplayMaterial(Color.Goldenrod){Transparency=0.18};foreach(var b in _shadingBreps)args.Display.DrawBrepShaded(b,material);foreach(var m in _shadingMeshes)args.Display.DrawMeshShaded(m,material);}
    public override void DrawViewportWires(IGH_PreviewArgs args){if(args?.Display is null)return;foreach(var b in _shadingBreps)args.Display.DrawBrepWires(b,Color.DarkOrange,2);foreach(var m in _shadingMeshes)args.Display.DrawMeshWires(m,Color.DarkOrange,2);}
    private void BuildShadingPreview(EawWindowSet target,EawFixedShading? fixedShading,bool enabled)
    {
        _shadingBreps.Clear();_shadingMeshes.Clear();_shadingBox=BoundingBox.Empty;
        if(!enabled||fixedShading?.Data is not { PhysicalElements.Count:>0 } data||string.IsNullOrWhiteSpace(target.ModelId)||!EawModelGeometryRegistry.TryGet(target.ModelId,out var geo))return;
        foreach(var window in target.Windows)
        {
            if(string.IsNullOrWhiteSpace(window.SurfaceElementId)||!geo.Surfaces.TryGetValue(window.SurfaceElementId,out var windowBrep))continue;
            if(!TryWindowFrame(window,windowBrep,out var origin,out var xAxis,out var yAxis,out var normal,out var minX,out var maxX,out var minY,out var maxY))continue;
            foreach(var element in data.PhysicalElements)
            {
                if(element.PreviewGeometry is ShadingPreviewDescriptor d){BuildDescriptor(d,origin,xAxis,yAxis,normal,minX,maxX,minY,maxY);continue;}
                switch(element.PreviewGeometry)
                {
                    case Brep b:AddBrep(b.DuplicateBrep());break;
                    case Surface sf:AddBrep(sf.ToBrep());break;
                    case Mesh m:var copy=m.DuplicateMesh();_shadingMeshes.Add(copy);Union(copy.GetBoundingBox(true));break;
                }
            }
        }
        void BuildDescriptor(ShadingPreviewDescriptor d,Point3d o,Vector3d x,Vector3d y,Vector3d n,double x0,double x1,double y0,double y1)
        {
            if(string.Equals(d.Kind,nameof(EawFixedShadingElementKind.Overhang),StringComparison.OrdinalIgnoreCase))
            {
                var depth=d.ProjectionMetres??1d;var yy=y1+(d.OffsetMetres??0d);var a=x0-(d.Extension1Metres??0d);var b=x1+(d.Extension2Metres??0d);
                AddQuad(o+x*a+y*yy,o+x*b+y*yy,o+x*b+y*yy+n*depth,o+x*a+y*yy+n*depth);return;
            }
            if(string.Equals(d.Kind,nameof(EawFixedShadingElementKind.SideFin),StringComparison.OrdinalIgnoreCase))
            {
                var depth=d.ProjectionMetres??1d;var side=(d.Side??"LEFT").Trim().ToUpperInvariant();var lo=y0-(d.Extension2Metres??0d);var hi=y1+(d.Extension1Metres??0d);
                void Fin(bool right){var xx=right?x1+(d.OffsetMetres??0d):x0-(d.OffsetMetres??0d);AddQuad(o+x*xx+y*lo,o+x*xx+y*hi,o+x*xx+y*hi+n*depth,o+x*xx+y*lo+n*depth);}
                if(side is "LEFT+RIGHT" or "BOTH"){Fin(false);Fin(true);}else Fin(side=="RIGHT");return;
            }
            if(string.Equals(d.Kind,nameof(EawFixedShadingElementKind.Obstacle),StringComparison.OrdinalIgnoreCase))
            {
                var dist=d.ProjectionMetres??2d;var bottom=d.OffsetMetres??0d;var horizontal=d.Extension1Metres??0d;var width=d.WidthMetres??2d;var height=d.HeightMetres??2d;var cx=(x0+x1)*0.5+horizontal;var lo=x*(cx-width*0.5)+y*(y0+bottom)+n*dist;
                AddQuad(o+lo,o+lo+x*width,o+lo+x*width+y*height,o+lo+y*height);
            }
        }
        void AddQuad(Point3d a,Point3d b,Point3d c,Point3d d){var q=Brep.CreateFromCornerPoints(a,b,c,d,1e-7);if(q is not null)AddBrep(q);}
        void AddBrep(Brep b){if(b is null||!b.IsValid)return;_shadingBreps.Add(b);Union(b.GetBoundingBox(true));}
        void Union(BoundingBox b){if(!b.IsValid)return;if(!_shadingBox.IsValid)_shadingBox=b;else _shadingBox.Union(b);}
    }
    private static bool TryWindowFrame(EawWindowReference w,Brep brep,out Point3d origin,out Vector3d xAxis,out Vector3d yAxis,out Vector3d normal,out double minX,out double maxX,out double minY,out double maxY)
    {
        var box=brep.GetBoundingBox(true);origin=box.Center;var a=Rhino.RhinoMath.ToRadians(w.AzimuthDegrees);var t=Rhino.RhinoMath.ToRadians(w.TiltDegrees);normal=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!normal.Unitize())normal=Vector3d.ZAxis;
        yAxis=Vector3d.ZAxis-normal*Vector3d.Multiply(Vector3d.ZAxis,normal);if(!yAxis.Unitize()){yAxis=Vector3d.YAxis-normal*Vector3d.Multiply(Vector3d.YAxis,normal);if(!yAxis.Unitize())yAxis=Vector3d.XAxis;}xAxis=Vector3d.CrossProduct(yAxis,normal);if(!xAxis.Unitize()){minX=maxX=minY=maxY=0;return false;}
        var pts=brep.Vertices.Select(v=>v.Location).ToArray();if(pts.Length<3)pts=box.GetCorners();if(pts.Length<3){minX=maxX=minY=maxY=0;return false;}
        // Native Rhino build: C# forbids capturing out parameters in LINQ lambdas (CS1628).
        // Copy the resolved window-local frame to locals before projecting vertices.
        var frameOrigin=origin;var frameX=xAxis;var frameY=yAxis;
        var px=pts.Select(p=>Vector3d.Multiply(p-frameOrigin,frameX)).ToArray();var py=pts.Select(p=>Vector3d.Multiply(p-frameOrigin,frameY)).ToArray();minX=px.Min();maxX=px.Max();minY=py.Min();maxY=py.Max();return maxX-minX>1e-6&&maxY-minY>1e-6;
    }
#endif
}

public sealed class OpaqueSetComponent:GH_Component
{
    public OpaqueSetComponent():base("Opaque Set","Opaque Set","Creates an immutable named set of analytical opaque boundaries. Membership is stored by stable BoundaryId.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("7691bce1-b95d-5ab3-8022-179a1a970806");public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);p.AddTextParameter("Name","Name","Set name, e.g. OLD_NORTH_WALLS or GREEN_ROOF.",GH_ParamAccess.item);var i=p.AddGenericParameter("Surfaces","Surfaces","Optional Opaque Manager references, Opaque Sets, BoundaryIds or BoundaryRecord values. Empty selects all opaque boundaries.",GH_ParamAccess.list);p[i].Optional=true;i=p.AddBooleanParameter("Invert","Invert","Invert final set against all opaque analytical boundaries.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Opaque Set","Set","Named analytical Opaque Set.",GH_ParamAccess.item);p.AddGenericParameter("Surfaces","Surfaces","Resolved analytical opaque references.",GH_ParamAccess.list);p.AddTextParameter("Boundary IDs","IDs","Stable BoundaryIds.",GH_ParamAccess.list);p.AddIntegerParameter("Count","Count","Surface count.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Readable membership.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var model=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");var name=EawDataAccess.Text(da,1,string.Empty);var set=EnvelopeAssignmentComponentHelpers.ResolveOpaqueSet(model,name,EawDataAccess.ObjectList(da,2).ToArray(),EawDataAccess.Boolean(da,3,false));da.SetData(0,set);da.SetDataList(1,set.Surfaces);da.SetDataList(2,set.BoundaryIds);da.SetData(3,set.BoundaryIds.Count);da.SetData(4,$"Opaque Set {set.Name}\nModel={set.ModelId}\nCount={set.BoundaryIds.Count}\n"+string.Join(Environment.NewLine,set.Surfaces.Select(x=>$"- {x.Name} | {x.BoundaryId}")));}
}

public sealed class OpaqueOverrideComponent:GH_Component
{
    public OpaqueOverrideComponent():base("Opaque Override","Opaque Override","Assigns a different Opaque Construction to an addressed Opaque Set. All other boundaries continue to inherit Construction Set defaults.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("0be62efb-ff22-5358-bc7c-71ce05585c3d");public override GH_Exposure Exposure=>GH_Exposure.primary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Target","Target","Opaque Set to receive this override.",GH_ParamAccess.item);p.AddGenericParameter("Opaque Construction","Construction","Opaque Construction override.",GH_ParamAccess.item);var i=p.AddIntegerParameter("Priority","Priority","Higher priority resolves overlap. Equal-priority contradictory overlaps fail closed.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddBooleanParameter("Enabled","Enabled","Disable without deleting authoring.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Opaque Override","Override","Addressed opaque override for Construction Set.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Override summary.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var target=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as EawOpaqueSet??throw new ArgumentException("Target Opaque Set is required.");var construction=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,1)) as EawOpaqueConstruction??throw new ArgumentException("Opaque Construction is required.");var priority=EawDataAccess.Integer(da,2,0);var enabled=EawDataAccess.Boolean(da,3,true);var ov=new EawOpaqueOverride($"{target.Name}: priority={priority}",EawFingerprint.Of(new{target.ValueFingerprint,C=construction.ValueFingerprint,priority,enabled}),false){Target=target,Construction=construction,Priority=priority,Enabled=enabled};da.SetData(0,ov);da.SetData(1,$"Target={target.Name} ({target.BoundaryIds.Count})\nConstruction={construction.Summary}\nPriority={priority}; Enabled={enabled}");}
}

public sealed class WindowManagerComponent:GH_Component
{
    private readonly HashSet<string> _picked=new(StringComparer.Ordinal);private BuildingModelSnapshot? _model;private string _filter=string.Empty;private string _name="Selected Windows";private IReadOnlyList<EawWindowReference> _visible=Array.Empty<EawWindowReference>();
#if !GRASSHOPPER_STUBS
    private readonly List<(Brep Geometry,DisplayMaterial Material,bool Selected)> _preview=new();private BoundingBox _box=BoundingBox.Empty;
#endif
    public WindowManagerComponent():base("Window Manager","Window Manager","Interactive analytical-window overview. Select rows without baking; selection persists by OpeningId and selected windows are highlighted in Rhino preview.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("a183a43b-e9fb-543a-9a1a-34ddc57e33d7");public override GH_Exposure Exposure=>GH_Exposure.primary;
#if !GRASSHOPPER_STUBS
    public override BoundingBox ClippingBox=>_box;public override void CreateAttributes()=>m_attributes=new ManagerAttributes(this);
#endif
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);var i=p.AddTextParameter("Filter","Filter","Text filter against name, OpeningId, ZoneId, storey, orientation or host boundary.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddGenericParameter("Selection","Selection","Optional external Window references/Sets/IDs, unioned with interactive row selection.",GH_ParamAccess.list);p[i].Optional=true;i=p.AddTextParameter("Selection Name","Name","Name for Selected Set.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddBooleanParameter("Preview","Preview","Highlight selected analytical windows without Bake.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Windows","Windows","All analytical window references.",GH_ParamAccess.list);p.AddGenericParameter("Selected Windows","Selected","Selected analytical window references.",GH_ParamAccess.list);p.AddGenericParameter("Selected Set","Set","Persistent OpeningId selection set.",GH_ParamAccess.item);p.AddTextParameter("Table","Table","Window overview.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Selection report.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){_model=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");_filter=(EawDataAccess.Text(da,1,string.Empty)??string.Empty).Trim();_name=(EawDataAccess.Text(da,3,"Selected Windows")??"Selected Windows").Trim();if(_name.Length==0)_name="Selected Windows";var all=_model.Openings.Where(x=>x.AreaM2>1e-9).OrderBy(x=>x.OpeningId,StringComparer.Ordinal).Select(x=>EnvelopeAssignmentComponentHelpers.AttachNativeOpeningDimensions(EawWindowReference.From(_model,x))).ToArray();_picked.RemoveWhere(id=>!all.Any(x=>x.OpeningId==id));var raw=EawDataAccess.ObjectList(da,2);var selected=_picked.ToHashSet(StringComparer.Ordinal);if(raw.Count>0)selected.UnionWith(EnvelopeAssignmentComponentHelpers.ResolveWindowSet(_model,"External",raw.ToArray(),false,"WINDOW_MANAGER_EXTERNAL").OpeningIds);_visible=all.Where(Matches).ToArray();var selectedRefs=all.Where(x=>selected.Contains(x.OpeningId)).ToArray();var set=new EawWindowSet($"Window Manager selection '{_name}': {selectedRefs.Length}",EawFingerprint.Of(new{_model.ModelId,_name,Ids=selectedRefs.Select(x=>x.OpeningId).ToArray()}),false){ModelId=_model.ModelId,Name=_name,OpeningIds=selectedRefs.Select(x=>x.OpeningId).ToArray(),Windows=selectedRefs,Source="WINDOW_MANAGER"};da.SetDataList(0,all);da.SetDataList(1,selectedRefs);da.SetData(2,set);da.SetData(3,BuildTable(_visible,selected));da.SetData(4,$"Model={_model.ModelId}\nWindows={all.Length}\nVisible={_visible.Count}\nSelected={selectedRefs.Length}\nSet={_name}\nFilter={_filter}\nBake required=NO");
#if !GRASSHOPPER_STUBS
        BuildPreview(EawDataAccess.Boolean(da,4,true),selected);
#endif
    }
    private bool Matches(EawWindowReference w)=>string.IsNullOrWhiteSpace(_filter)||string.Join(" | ",w.Name,w.OpeningId,w.ZoneId,w.StoreyIndex,w.HostBoundaryId,w.AzimuthDegrees.ToString("0.#"),w.TiltDegrees.ToString("0.#")).Contains(_filter,StringComparison.OrdinalIgnoreCase);
    private static string BuildTable(IEnumerable<EawWindowReference> rows,IReadOnlySet<string> selected){var sb=new StringBuilder("Sel | Window | Storey | Zone | Azimuth | Area\n");foreach(var w in rows)sb.AppendLine($"{(selected.Contains(w.OpeningId)?"X":" ")} | {w.Name} | {w.StoreyIndex} | {w.ZoneId} | {w.AzimuthDegrees:0.#}° | {w.AreaSquareMetres:0.###} m²");return sb.ToString().TrimEnd();}
    internal IReadOnlyList<EawWindowReference> VisibleRows=>_visible;internal bool IsPicked(string id)=>_picked.Contains(id);internal void Toggle(string id){if(!_picked.Remove(id))_picked.Add(id);Refresh();}internal void All(){foreach(var x in _visible)_picked.Add(x.OpeningId);Refresh();}internal void None(){_picked.Clear();Refresh();}internal void Invert(){foreach(var x in _visible)if(!_picked.Remove(x.OpeningId))_picked.Add(x.OpeningId);Refresh();}private void Refresh(){
#if !GRASSHOPPER_STUBS
        ExpireSolution(true);
#endif
    }
#if !GRASSHOPPER_STUBS
    public override bool Write(GH_IWriter w){w.SetInt32("G2WindowCount",_picked.Count);var i=0;foreach(var id in _picked.OrderBy(x=>x,StringComparer.Ordinal))w.SetString($"G2Window{i++}",id);return base.Write(w);}public override bool Read(GH_IReader r){_picked.Clear();var n=r.ItemExists("G2WindowCount")?r.GetInt32("G2WindowCount"):0;for(var i=0;i<n;i++){var k=$"G2Window{i}";if(r.ItemExists(k))_picked.Add(r.GetString(k));}return base.Read(r);}public override void DrawViewportMeshes(IGH_PreviewArgs a){if(a?.Display is null)return;foreach(var x in _preview)a.Display.DrawBrepShaded(x.Geometry,x.Material);}public override void DrawViewportWires(IGH_PreviewArgs a){if(a?.Display is null)return;foreach(var x in _preview)a.Display.DrawBrepWires(x.Geometry,x.Selected?Color.OrangeRed:Color.DarkSlateGray,x.Selected?4:2);}private void BuildPreview(bool enabled,IReadOnlySet<string> selected){_preview.Clear();_box=BoundingBox.Empty;if(!enabled||_model is null||!EawModelGeometryRegistry.TryGet(_model.ModelId,out var geo))return;foreach(var w in _visible){if(string.IsNullOrWhiteSpace(w.SurfaceElementId)||!geo.Surfaces.TryGetValue(w.SurfaceElementId,out var b))continue;var isSelected=selected.Contains(w.OpeningId);if(!isSelected){var c=b.DuplicateBrep();_preview.Add((c,new DisplayMaterial(Color.CadetBlue){Transparency=0.35},false));Union(c);continue;}var normal=NormalFromOrientation(w.AzimuthDegrees,w.TiltDegrees);var bb=b.GetBoundingBox(true);var offset=Math.Clamp(bb.Diagonal.Length*0.004,0.008,0.03);foreach(var sign in new[]{-1d,1d}){var c=b.DuplicateBrep();c.Transform(Transform.Translation(normal*(sign*offset)));_preview.Add((c,new DisplayMaterial(Color.OrangeRed){Transparency=0.02},true));Union(c);}}void Union(Brep c){var box=c.GetBoundingBox(true);if(!_box.IsValid)_box=box;else _box.Union(box);}}private static Vector3d NormalFromOrientation(double azimuthDeg,double tiltDeg){var a=Rhino.RhinoMath.ToRadians(azimuthDeg);var t=Rhino.RhinoMath.ToRadians(tiltDeg);var n=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!n.Unitize())n=Vector3d.ZAxis;return n;}
    private sealed class ManagerAttributes:GH_ComponentAttributes{private readonly WindowManagerComponent _o;private RectangleF _base,_panel,_all,_none,_invert;private readonly List<(RectangleF R,string Id)> _rows=new();public ManagerAttributes(WindowManagerComponent o):base(o){_o=o;}protected override void Layout(){base.Layout();_base=Bounds;var h=60+Math.Min(28,_o.VisibleRows.Count)*22;_panel=new RectangleF(_base.Right+18,_base.Top,600,Math.Max(120,h));Bounds=RectangleF.Union(_base,_panel);}protected override void Render(GH_Canvas c,Graphics g,GH_CanvasChannel ch){var all=Bounds;Bounds=_base;base.Render(c,g,ch);Bounds=all;if(ch!=GH_CanvasChannel.Objects)return;using var bg=new SolidBrush(Color.FromArgb(250,251,252));using var text=new SolidBrush(Color.FromArgb(35,40,45));using var head=new Font("Segoe UI",9f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel);using var font=new Font("Segoe UI",7.5f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel);g.FillRectangle(bg,_panel);g.DrawRectangle(Pens.Gray,_panel.X,_panel.Y,_panel.Width,_panel.Height);g.DrawString("Window Manager — row selection, no Bake",head,text,_panel.X+12,_panel.Y+10);_all=new(_panel.Right-168,_panel.Y+8,46,20);_none=new(_panel.Right-116,_panel.Y+8,46,20);_invert=new(_panel.Right-64,_panel.Y+8,54,20);foreach(var b in new[]{_all,_none,_invert}){g.FillRectangle(Brushes.WhiteSmoke,b);g.DrawRectangle(Pens.Silver,b.X,b.Y,b.Width,b.Height);}g.DrawString("All",font,text,_all.X+12,_all.Y+4);g.DrawString("None",font,text,_none.X+8,_none.Y+4);g.DrawString("Invert",font,text,_invert.X+7,_invert.Y+4);_rows.Clear();var y=_panel.Y+42;foreach(var w in _o.VisibleRows.Take(28)){var r=new RectangleF(_panel.X+8,y,_panel.Width-16,20);_rows.Add((r,w.OpeningId));if(_o.IsPicked(w.OpeningId)){using var s=new SolidBrush(Color.FromArgb(225,238,248));g.FillRectangle(s,r);}g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);g.DrawString(($"{(_o.IsPicked(w.OpeningId)?"[x]":"[ ]")} {w.Name} | L{w.StoreyIndex} | A={w.AreaSquareMetres:0.##} m² | az={w.AzimuthDegrees:0.#}°"),font,text,r.X+5,r.Y+3);y+=22;}}public override GH_ObjectResponse RespondToMouseDown(GH_Canvas s,GH_CanvasMouseEvent e){if(e.Button==MouseButtons.Left){if(_all.Contains(e.CanvasLocation)){_o.All();return GH_ObjectResponse.Handled;}if(_none.Contains(e.CanvasLocation)){_o.None();return GH_ObjectResponse.Handled;}if(_invert.Contains(e.CanvasLocation)){_o.Invert();return GH_ObjectResponse.Handled;}var h=_rows.FirstOrDefault(x=>x.R.Contains(e.CanvasLocation));if(!string.IsNullOrWhiteSpace(h.Id)){_o.Toggle(h.Id);return GH_ObjectResponse.Handled;}}return base.RespondToMouseDown(s,e);}}
#endif
}

public sealed class OpaqueManagerComponent:GH_Component
{
    private readonly Dictionary<string,string> _overrides=new(StringComparer.Ordinal);
    private BuildingModelSnapshot? _sourceModel;
    private HashSet<string> _effectiveSelection=new(StringComparer.Ordinal);
    private readonly HashSet<string> _picked=new(StringComparer.Ordinal);private BuildingModelSnapshot? _model;private string _filter=string.Empty;private string _name="Selected Opaque";private IReadOnlyList<EawOpaqueReference> _visible=Array.Empty<EawOpaqueReference>();
#if !GRASSHOPPER_STUBS
    private readonly List<(Brep Geometry,DisplayMaterial Material,bool Selected)> _preview=new();private BoundingBox _box=BoundingBox.Empty;
#endif
    public OpaqueManagerComponent():base("Opaque Manager","Opaque Manager","Interactive analytical opaque-boundary overview and manual boundary overrides. Connect the appended Effective Model output downstream when using overrides.","EAW","03 Assignments"){}
    public override Guid ComponentGuid=>new("29375221-df37-51f8-b639-b99885778276");public override GH_Exposure Exposure=>GH_Exposure.primary;
#if !GRASSHOPPER_STUBS
    public override BoundingBox ClippingBox=>_box;public override void CreateAttributes()=>m_attributes=new ManagerAttributes(this);
#endif
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Building Model","Model","BuildingModelSnapshot from Zone Generator.",GH_ParamAccess.item);var i=p.AddTextParameter("Filter","Filter","Text filter against name, BoundaryId, ZoneId, role, condition, storey or orientation.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddGenericParameter("Selection","Selection","Optional external Opaque references/Sets/IDs, unioned with interactive row selection.",GH_ParamAccess.list);p[i].Optional=true;i=p.AddTextParameter("Selection Name","Name","Name for Selected Set.",GH_ParamAccess.item);p[i].Optional=true;i=p.AddBooleanParameter("Preview","Preview","Highlight selected analytical opaque surfaces without Bake.",GH_ParamAccess.item);p[i].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Surfaces","Surfaces","All analytical opaque references.",GH_ParamAccess.list);p.AddGenericParameter("Selected Surfaces","Selected","Selected analytical opaque references.",GH_ParamAccess.list);p.AddGenericParameter("Selected Set","Set","Persistent BoundaryId selection set.",GH_ParamAccess.item);p.AddTextParameter("Table","Table","Opaque overview.",GH_ParamAccess.item);p.AddTextParameter("Report","Report","Selection report.",GH_ParamAccess.item);p.AddGenericParameter("Effective Model","Model","Building model with validated manual thermal boundary overrides. Use this output downstream instead of the original Building Creator model.",GH_ParamAccess.item);p.AddGenericParameter("Solar Targets","Solar","Outdoor-only targets for the effective model. Connect to Solar Geometry Exchange if using external raytracing.",GH_ParamAccess.list);}
    protected override void SolveInstance(IGH_DataAccess da)
    {
        _sourceModel=EnvelopeAssignmentComponentHelpers.Unwrap(EawDataAccess.Object(da,0)) as BuildingModelSnapshot??throw new ArgumentException("Building Model is required.");
        _filter=(EawDataAccess.Text(da,1,string.Empty)??string.Empty).Trim();_name=(EawDataAccess.Text(da,3,"Selected Opaque")??"Selected Opaque").Trim();if(_name.Length==0)_name="Selected Opaque";
        _model=ManualBoundaryOverrides.Apply(_sourceModel,_overrides,out var changed);
#if !GRASSHOPPER_STUBS
        if(EawModelGeometryRegistry.TryGet(_sourceModel.ModelId,out var geometry))
        {
            EawModelGeometryRegistry.Alias(_model.ModelId,geometry);
            if(changed && _sourceModel.IsValid && !_model.Validation.Any(v=>v.Severity==ValidationSeverity.Error && v.Code!="BC_MANUAL_NATIVE_PENDING"))
            {
                try {
                    IVANCALC.BuildingCreator.Rhino.BuildingCreatorEngine.RebuildManualBoundaryDerivedGeometry(_model,geometry.Boundaries,geometry.Openings,geometry.Normals,geometry.ModelToMetres,geometry.GapMetres,geometry.ToleranceModel,_sourceModel.AnalyticalJunctions);
                    _model.Validation=_model.Validation.Where(v=>v.Code!="BC_MANUAL_NATIVE_PENDING").ToArray();_model.IsValid=true;
                }
                catch(Exception ex){Hold("Rebuild of ground regions and thermal junctions failed: "+ex.Message);}
            }
            if(_model.IsValid && Params.Output[6].Recipients.Count>0)
            {
                var solar=new List<IVANCALC.BuildingCreator.Rhino.SolarSurfaceTarget>();
                var original=geometry.SolarTargets.ToDictionary(t=>t.SurfaceElementId,StringComparer.Ordinal);
                foreach(var e in _model.SurfaceElements.Where(x=>x.Condition==BoundaryConditionKind.Outdoors && x.AreaM2>1e-9))
                {
                    Brep? g=null;
                    if(original.TryGetValue(e.SurfaceElementId,out var t))g=t.Geometry;
                    else if(geometry.Surfaces.TryGetValue(e.SurfaceElementId,out var sg))
                    {
                        var host=_model.Boundaries.First(x=>x.BoundaryId==e.ParentBoundaryId);
                        // No gross opaque host may masquerade as net area. The existing exchange handles exact openings separately.
                        if(e.Kind is SurfaceElementKind.Window or SurfaceElementKind.Rooflight or SurfaceElementKind.Door || (host.OpeningAreaM2<=1e-9 && Math.Abs(host.GrossAreaM2-e.AreaM2)<1e-8))g=sg;
                    }
                    if(g is null){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Solar geometry unavailable for "+e.SurfaceElementId+"; external exchange must reject incomplete targets.");continue;}
                    solar.Add(new(new SolarSurfaceReference(new SurfaceIdentity(_model.ModelId,e.BuildingId,e.StoreyId,e.ZoneId,e.ParentBoundaryId,e.SurfaceElementId,e.GeometryRevision),e.Kind,e.Condition,e.AreaM2,e.AreaByOrientationM2),g.DuplicateBrep()));
                }
                da.SetDataList(6,solar);
            }
        }
        else if(changed)Hold("Native gross boundary geometry unavailable. Recompute Building Creator before using overrides.");
#else
        if(changed)Hold("Native geometry reconciliation is required before calculation admission.");
#endif
        void Hold(string message){_model.IsValid=false;_model.Validation=_model.Validation.Append(new ValidationMessage(ValidationSeverity.Error,"BC_MANUAL_DERIVED_HOLD",message)).ToArray();}
        var all=_model.Boundaries.Where(x=>x.NetOpaqueAreaM2>1e-9).OrderBy(x=>x.BoundaryId,StringComparer.Ordinal).Select(x=>EawOpaqueReference.From(_model,x)).ToArray();
        _picked.RemoveWhere(id=>!all.Any(x=>x.BoundaryId==id));var raw=EawDataAccess.ObjectList(da,2);var selected=_picked.ToHashSet(StringComparer.Ordinal);
        if(raw.Count>0)selected.UnionWith(EnvelopeAssignmentComponentHelpers.ResolveOpaqueSet(_sourceModel,"External",raw.ToArray(),false,"OPAQUE_MANAGER_EXTERNAL").BoundaryIds);
        _effectiveSelection=selected;_visible=all.Where(Matches).ToArray();var selectedRefs=all.Where(x=>selected.Contains(x.BoundaryId)).ToArray();
        var set=new EawOpaqueSet($"Opaque Manager selection '{_name}': {selectedRefs.Length}",EawFingerprint.Of(new{_model.ModelId,_name,Ids=selectedRefs.Select(x=>x.BoundaryId).ToArray()}),false){ModelId=_model.ModelId,Name=_name,BoundaryIds=selectedRefs.Select(x=>x.BoundaryId).ToArray(),Surfaces=selectedRefs,Source="OPAQUE_MANAGER"};
        da.SetDataList(0,all);da.SetDataList(1,selectedRefs);da.SetData(2,set);da.SetData(3,BuildTable(_visible,selected));
        var manual=_model.Validation.Where(v=>v.Code.StartsWith("BC_MANUAL_",StringComparison.Ordinal)).ToArray();
        da.SetData(4,$"Model={_model.ModelId}\nOpaque boundaries={all.Length}\nVisible={_visible.Count}\nSelected={selectedRefs.Length}\nSet={_name}\nFilter={_filter}\nManual overrides={_overrides.Count}\nEffective model valid={_model.IsValid}\nIMPORTANT: use Effective Model downstream when overriding.\n"+string.Join("\n",manual.Select(v=>v.EntityId+": "+v.Text)));
        da.SetData(5,_model);
        foreach(var v in manual)AddRuntimeMessage(v.Severity==ValidationSeverity.Error?GH_RuntimeMessageLevel.Error:GH_RuntimeMessageLevel.Warning,v.Code+": "+v.Text);
#if !GRASSHOPPER_STUBS
        if(_overrides.Count>0 && Params.Output[5].Recipients.Count==0)AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,"Boundary overrides are not connected downstream. Connect Effective Model instead of the original Building Creator Model.");
        BuildPreview(EawDataAccess.Boolean(da,4,true),selected);
#endif
    }
    private bool Matches(EawOpaqueReference o)=>string.IsNullOrWhiteSpace(_filter)||string.Join(" | ",o.Name,o.BoundaryId,o.ZoneId,o.StoreyIndex,o.Role,o.Condition,o.PrimaryOrientation,o.AzimuthDegrees.ToString("0.#")).Contains(_filter,StringComparison.OrdinalIgnoreCase);
    private static string BuildTable(IEnumerable<EawOpaqueReference> rows,IReadOnlySet<string> selected){var sb=new StringBuilder("Sel | Surface | Storey | Role | Boundary | Area\n");foreach(var o in rows)sb.AppendLine($"{(selected.Contains(o.BoundaryId)?"X":" ")} | {o.Name} | {o.StoreyIndex} | {o.Role} | {o.Condition} | {o.NetOpaqueAreaSquareMetres:0.###} m²");return sb.ToString().TrimEnd();}
    internal IReadOnlyList<EawOpaqueReference> VisibleRows=>_visible;internal bool IsPicked(string id)=>_effectiveSelection.Contains(id);internal bool IsManual(string id)=>_overrides.ContainsKey(id);internal string ManualLabel(string id)=>_overrides.TryGetValue(id,out var v)?" [manual: "+(v??"INVALID").Split('|')[0]+"]":"";internal void Toggle(string id){if(!_picked.Remove(id))_picked.Add(id);Refresh();}internal void All(){foreach(var x in _visible)_picked.Add(x.BoundaryId);Refresh();}internal void None(){_picked.Clear();Refresh();}internal void Invert(){foreach(var x in _visible)if(!_picked.Remove(x.BoundaryId))_picked.Add(x.BoundaryId);Refresh();}private void Refresh(){
#if !GRASSHOPPER_STUBS
        ExpireSolution(true);
#endif
    }
#if !GRASSHOPPER_STUBS
    internal void EditBoundaryCondition()
    {
        if(_sourceModel is null)return;
        using var form=new Form { Text="Manual thermal boundary",Width=560,Height=210,StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false };
        var label=new Label{Left=12,Top=10,Width=520,Height=48,Text=$"{_effectiveSelection.Count} selected boundaries. Choose a condition. Existing adjacent connections must be reciprocal. Ground requires actual terrain contact."};
        var combo=new ComboBox{Left=12,Top=64,Width=520,DropDownStyle=ComboBoxStyle.DropDownList};
        combo.Items.AddRange(new object[]{"Automatic / reset selected","Outdoors","Ground","Adiabatic / InteriorUnmodelledSpace","AdjacentZone (select both matching sides)","AdjacentBuilding (select both matching sides)","Unresolved (hold calculation)","Reset ALL manual overrides"});combo.SelectedIndex=0;
        var ok=new Button{Text="Apply",Left=350,Top=105,Width=85,DialogResult=DialogResult.OK};var cancel=new Button{Text="Cancel",Left=445,Top=105,Width=85,DialogResult=DialogResult.Cancel};
        form.Controls.AddRange(new Control[]{label,combo,ok,cancel});form.AcceptButton=ok;form.CancelButton=cancel;
        if(form.ShowDialog()!=DialogResult.OK)return;
        if(combo.SelectedIndex!=7 && _effectiveSelection.Count==0){MessageBox.Show("Select one or more opaque surfaces first, or use Reset ALL.");return;}
        var proposed=new Dictionary<string,string>(_overrides,StringComparer.Ordinal);
        if(combo.SelectedIndex==7)proposed.Clear();
        else foreach(var b in _sourceModel.Boundaries.Where(b=>_effectiveSelection.Contains(b.BoundaryId)))
        {
            if(combo.SelectedIndex==0)proposed.Remove(b.BoundaryId);
            else { var condition=combo.SelectedIndex switch {1=>BoundaryConditionKind.Outdoors,2=>BoundaryConditionKind.Ground,3=>BoundaryConditionKind.InteriorUnmodelledSpace,4=>BoundaryConditionKind.AdjacentZone,5=>BoundaryConditionKind.AdjacentBuilding,_=>BoundaryConditionKind.Unresolved};
                string partner="";
                if(condition is BoundaryConditionKind.AdjacentZone or BoundaryConditionKind.AdjacentBuilding)
                {
                    if(!string.IsNullOrEmpty(b.PairId))partner=_sourceModel.Boundaries.FirstOrDefault(x=>x.PairId==b.PairId && x.BoundaryId!=b.BoundaryId)?.BoundaryId??"";
                    else if(_effectiveSelection.Count==2)partner=_effectiveSelection.First(x=>x!=b.BoundaryId);
                }
                proposed[b.BoundaryId]=ManualBoundaryOverrides.Entry(b,condition,partner); }
        }
        // Invalid selections remain visible and fail closed, rather than silently using the automatic model.
        RecordUndoEvent("Manual thermal boundary");_overrides.Clear();foreach(var kv in proposed)_overrides.Add(kv.Key,kv.Value);Refresh();
    }
    public override bool Write(GH_IWriter w){w.SetString("HF3BoundaryOverrides",System.Text.Json.JsonSerializer.Serialize(_overrides));w.SetInt32("G2OpaqueCount",_picked.Count);var i=0;foreach(var id in _picked.OrderBy(x=>x,StringComparer.Ordinal))w.SetString($"G2Opaque{i++}",id);return base.Write(w);}public override bool Read(GH_IReader r){_overrides.Clear();if(r.ItemExists("HF3BoundaryOverrides")){try{var saved=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(r.GetString("HF3BoundaryOverrides"));if(saved is not null)foreach(var kv in saved)_overrides[kv.Key]=kv.Value;}catch{_overrides["INVALID_SERIALIZED_OVERRIDE"]="INVALID";}}_picked.Clear();var n=r.ItemExists("G2OpaqueCount")?r.GetInt32("G2OpaqueCount"):0;for(var i=0;i<n;i++){var k=$"G2Opaque{i}";if(r.ItemExists(k))_picked.Add(r.GetString(k));}return base.Read(r);}public override void DrawViewportMeshes(IGH_PreviewArgs a){if(a?.Display is null)return;foreach(var x in _preview)a.Display.DrawBrepShaded(x.Geometry,x.Material);}public override void DrawViewportWires(IGH_PreviewArgs a){if(a?.Display is null)return;foreach(var x in _preview)a.Display.DrawBrepWires(x.Geometry,x.Selected?Color.OrangeRed:Color.DimGray,x.Selected?4:1);}private void BuildPreview(bool enabled,IReadOnlySet<string> selected){_preview.Clear();_box=BoundingBox.Empty;if(!enabled||_model is null||!EawModelGeometryRegistry.TryGet(_model.ModelId,out var geo))return;var byId=_model.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);foreach(var o in _visible){if(!byId.TryGetValue(o.BoundaryId,out var boundary))continue;foreach(var sid in boundary.SurfaceElementIds){if(!geo.Surfaces.TryGetValue(sid,out var b))continue;var c=b.DuplicateBrep();var s=selected.Contains(o.BoundaryId);_preview.Add((c,new DisplayMaterial(s?Color.OrangeRed:IsManual(o.BoundaryId)?Color.MediumPurple:Color.SlateGray){Transparency=s?0.1:0.55},s));var box=c.GetBoundingBox(true);if(!_box.IsValid)_box=box;else _box.Union(box);}}}
    private sealed class ManagerAttributes:GH_ComponentAttributes{private readonly OpaqueManagerComponent _o;private RectangleF _base,_panel,_all,_none,_invert,_boundary;private readonly List<(RectangleF R,string Id)> _rows=new();public ManagerAttributes(OpaqueManagerComponent o):base(o){_o=o;}protected override void Layout(){base.Layout();_base=Bounds;var h=88+Math.Min(28,_o.VisibleRows.Count)*22;_panel=new RectangleF(_base.Right+18,_base.Top,620,Math.Max(120,h));Bounds=RectangleF.Union(_base,_panel);}protected override void Render(GH_Canvas c,Graphics g,GH_CanvasChannel ch){var all=Bounds;Bounds=_base;base.Render(c,g,ch);Bounds=all;if(ch!=GH_CanvasChannel.Objects)return;using var bg=new SolidBrush(Color.FromArgb(250,251,252));using var text=new SolidBrush(Color.FromArgb(35,40,45));using var head=new Font("Segoe UI",9f*4f/3f,FontStyle.Bold,GraphicsUnit.Pixel);using var font=new Font("Segoe UI",7.5f*4f/3f,FontStyle.Regular,GraphicsUnit.Pixel);g.FillRectangle(bg,_panel);g.DrawRectangle(Pens.Gray,_panel.X,_panel.Y,_panel.Width,_panel.Height);g.DrawString("Opaque Manager — select surfaces",head,text,_panel.X+12,_panel.Y+10);_all=new(_panel.Right-168,_panel.Y+8,46,20);_none=new(_panel.Right-116,_panel.Y+8,46,20);_invert=new(_panel.Right-64,_panel.Y+8,54,20);foreach(var b in new[]{_all,_none,_invert}){g.FillRectangle(Brushes.WhiteSmoke,b);g.DrawRectangle(Pens.Silver,b.X,b.Y,b.Width,b.Height);}g.DrawString("All",font,text,_all.X+12,_all.Y+4);g.DrawString("None",font,text,_none.X+8,_none.Y+4);g.DrawString("Invert",font,text,_invert.X+7,_invert.Y+4);_boundary=new RectangleF(_panel.X+8,_panel.Y+33,190,24);g.FillRectangle(Brushes.WhiteSmoke,_boundary);g.DrawRectangle(Pens.Silver,_boundary.X,_boundary.Y,_boundary.Width,_boundary.Height);g.DrawString("Set thermal boundary...",font,text,_boundary.X+7,_boundary.Y+5);_rows.Clear();var y=_panel.Y+64;foreach(var o in _o.VisibleRows.Take(28)){var r=new RectangleF(_panel.X+8,y,_panel.Width-16,20);_rows.Add((r,o.BoundaryId));if(_o.IsPicked(o.BoundaryId)){using var s=new SolidBrush(Color.FromArgb(225,238,248));g.FillRectangle(s,r);}g.DrawRectangle(Pens.Gainsboro,r.X,r.Y,r.Width,r.Height);g.DrawString(($"{(_o.IsPicked(o.BoundaryId)?"[x]":"[ ]")} {o.Name} | L{o.StoreyIndex} | {o.Role} | {o.Condition}{_o.ManualLabel(o.BoundaryId)} | A={o.NetOpaqueAreaSquareMetres:0.##} m²"),font,text,r.X+5,r.Y+3);y+=22;}}public override GH_ObjectResponse RespondToMouseDown(GH_Canvas s,GH_CanvasMouseEvent e){if(e.Button==MouseButtons.Left){if(_boundary.Contains(e.CanvasLocation)){_o.EditBoundaryCondition();return GH_ObjectResponse.Handled;}if(_all.Contains(e.CanvasLocation)){_o.All();return GH_ObjectResponse.Handled;}if(_none.Contains(e.CanvasLocation)){_o.None();return GH_ObjectResponse.Handled;}if(_invert.Contains(e.CanvasLocation)){_o.Invert();return GH_ObjectResponse.Handled;}var h=_rows.FirstOrDefault(x=>x.R.Contains(e.CanvasLocation));if(!string.IsNullOrWhiteSpace(h.Id)){_o.Toggle(h.Id);return GH_ObjectResponse.Handled;}}return base.RespondToMouseDown(s,e);}}
#endif
}
