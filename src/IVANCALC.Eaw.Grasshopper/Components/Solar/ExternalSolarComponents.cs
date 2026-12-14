using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Analysis.Contracts;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
#if !GRASSHOPPER_STUBS
using Rhino.Geometry;
#endif

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Additive Stage-H-SOLAR exchange component. It exports geometry and a stable identity manifest only;
/// it never references or executes the external raytracing assembly.
/// </summary>
public sealed class EawSolarGeometryExchangeComponent : GH_Component
{
    public EawSolarGeometryExchangeComponent() : base(
        "Solar Geometry Exchange",
        "Solar Exchange",
        "Exports deterministic outdoor EPB targets plus fixed/context shading geometry for an external raytracer. The external solver remains a separate package. Target order is bound by a fail-closed manifest.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("A90C3DA1-DA0C-5B74-8D52-1F83C8806724");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Building Model", "Model", "BuildingCreator Building Model snapshot.", GH_ParamAccess.item);
        p.AddGenericParameter("Solar Targets", "Targets", "BuildingCreator SolarTargets output. Connect the complete list; target identity/revision is checked fail-closed.", GH_ParamAccess.list);
        p.AddGenericParameter("Fixed Shading", "Fixed", "Optional typed Fixed Shading / Shading Element list. Only actually placed geometry is exportable; unresolved parametric preview descriptors fail closed.", GH_ParamAccess.list);
        p.AddGenericParameter("Context Geometry", "Context", "Optional additional opaque external context geometry such as neighbouring buildings/terrain proxies. This is raytracing context only and is not assigned EPB surface identity.", GH_ParamAccess.list);
        p.AddGenericParameter("Construction Context", "Construction", "Optional resolved Construction Set context. When window overrides retain parametric Overhang/SideFin/Obstacle data, the exchange places that local geometry on each addressed opening before external raytracing.", GH_ParamAccess.item);
        p[2].Optional = true;
        p[3].Optional = true;
        p[4].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Targets", "Targets", "Ordered target geometry. Connect directly to the external Solar Radiation targets input without reordering.", GH_ParamAccess.list);
        p.AddGenericParameter("Context", "Context", "Placed fixed-shading geometry plus optional external context. Connect to the external raytracer context input.", GH_ParamAccess.list);
        p.AddGenericParameter("Manifest", "Manifest", "Typed target-index ↔ SurfaceElementId exchange manifest required by Solar Irradiation / External Raytracing import.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Exchange identity, gross/net area and fixed-shading diagnostics.", GH_ParamAccess.item);
        // Geometry is an exchange payload, not a viewport product. Keep it connectable but never preview it by default.
        if (p[0] is IGH_PreviewObject targetPreview) targetPreview.Hidden = true;
        if (p[1] is IGH_PreviewObject contextPreview) contextPreview.Hidden = true;
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var model = Unwrap(EawDataAccess.Object(da, 0)) as BuildingModelSnapshot
            ?? throw new ArgumentException("Building Model must be a BuildingCreator BuildingModelSnapshot.");

        var targetRaw = EawDataAccess.ObjectList(da, 1).Select(Unwrap).Where(x => x is not null).ToArray();
        var bindings = new List<EawSolarGeometryBinding>(targetRaw.Length);
        var extractionDiagnostics = new List<string>();
        foreach (var raw in targetRaw)
        {
            if (!TryReadSolarTarget(raw!, out var binding, out var error))
            {
                extractionDiagnostics.Add("ERROR:EXTERNAL_SOLAR_TARGET_UNREADABLE:" + error);
                continue;
            }
            bindings.Add(binding!);
        }
#if !GRASSHOPPER_STUBS
        bindings = MaterializeNetOpaqueTargets(model, bindings, extractionDiagnostics).ToList();
#endif

        var context = new List<object>();
        var fixedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in EawDataAccess.ObjectList(da, 2).Select(Unwrap).Where(x => x is not null))
            CollectFixedShading(raw!, context, fixedIds, extractionDiagnostics);

        var construction = Unwrap(EawDataAccess.Object(da, 4)) as EawConstructionAssignment;
        if(construction is not null)
            CollectConstructionFixedShading(model, construction, context, fixedIds, extractionDiagnostics);

        var explicitContext = EawDataAccess.ObjectList(da, 3).Select(Unwrap).Where(x => x is not null).ToArray();
        context.AddRange(explicitContext!);

        var fixedGeometryIncluded = fixedIds.Count > 0 && !extractionDiagnostics.Any(x => x.StartsWith("ERROR:EXTERNAL_SOLAR_FIXED_SHADING", StringComparison.Ordinal));
        var built = EawSolarExchangeManifestFactory.Create(
            model,
            bindings,
            fixedIds.OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
            fixedGeometryIncluded,
            extractionDiagnostics);

        da.SetDataList(0, built.OrderedTargetGeometry);
        da.SetDataList(1, context);
        da.SetData(2, built.Manifest);
        da.SetData(3, BuildReport(built.Manifest, explicitContext.Length));

        foreach (var diagnostic in built.Manifest.Diagnostics.Where(x => x.StartsWith("ERROR:", StringComparison.Ordinal)))
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, diagnostic);
    }

    private static bool TryReadSolarTarget(object value, out EawSolarGeometryBinding? binding, out string error)
    {
        binding = null;
        error = string.Empty;
        var type = value.GetType();
        var id = Convert.ToString(type.GetProperty("SurfaceElementId")?.GetValue(value)) ?? string.Empty;
        var revision = Convert.ToString(type.GetProperty("GeometryRevision")?.GetValue(value)) ?? string.Empty;
        var geometry = type.GetProperty("Geometry")?.GetValue(value);
        geometry = Unwrap(geometry) ?? geometry;
        if (string.IsNullOrWhiteSpace(id)) { error = $"{type.FullName}: SurfaceElementId missing"; return false; }
        if (string.IsNullOrWhiteSpace(revision)) { error = $"{id}: GeometryRevision missing"; return false; }
        if (geometry is null) { error = $"{id}: Geometry missing"; return false; }
        binding = new EawSolarGeometryBinding(id, revision, geometry);
        return true;
    }


#if !GRASSHOPPER_STUBS
    private static IReadOnlyList<EawSolarGeometryBinding> MaterializeNetOpaqueTargets(
        BuildingModelSnapshot model,
        IReadOnlyList<EawSolarGeometryBinding> source,
        List<string> diagnostics)
    {
        var byId=source.ToDictionary(x=>x.SurfaceElementId,StringComparer.Ordinal);
        var boundaryById=model.Boundaries.ToDictionary(x=>x.BoundaryId,StringComparer.Ordinal);
        var elementById=model.SurfaceElements.ToDictionary(x=>x.SurfaceElementId,StringComparer.Ordinal);
        var result=new List<EawSolarGeometryBinding>(source.Count);
        foreach(var binding in source)
        {
            if(!elementById.TryGetValue(binding.SurfaceElementId,out var element) ||
               element.Kind is not (SurfaceElementKind.OpaqueWall or SurfaceElementKind.OpaqueRoof))
            {
                result.Add(binding);continue;
            }
            var openingIds=model.Openings
                .Where(o=>string.Equals(o.HostBoundaryId,element.ParentBoundaryId,StringComparison.Ordinal) && o.AreaM2>1e-9 && !string.IsNullOrWhiteSpace(o.SurfaceElementId))
                .Where(o=>element.Kind==SurfaceElementKind.OpaqueWall
                    ? o.Kind is SurfaceElementKind.Window or SurfaceElementKind.Door
                    : o.Kind==SurfaceElementKind.Rooflight)
                .Select(o=>o.SurfaceElementId)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x=>x,StringComparer.Ordinal)
                .ToArray();
            if(openingIds.Length==0){result.Add(binding);continue;}
            if(binding.Geometry is not Brep gross)
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_CUT_HOST_NOT_BREP:{binding.SurfaceElementId}:{binding.Geometry.GetType().FullName}");
                result.Add(binding);continue;
            }
            var childBreps=new List<Brep>();var missing=false;
            foreach(var childId in openingIds)
            {
                if(!byId.TryGetValue(childId,out var child) || child.Geometry is not Brep childBrep)
                {
                    diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_CUT_OPENING_GEOMETRY_MISSING:{binding.SurfaceElementId}:{childId}");
                    missing=true;continue;
                }
                childBreps.Add(childBrep);
            }
            if(missing){result.Add(binding);continue;}
            if(!boundaryById.TryGetValue(element.ParentBoundaryId,out var boundary))
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_CUT_BOUNDARY_MISSING:{binding.SurfaceElementId}:{element.ParentBoundaryId}");
                result.Add(binding);continue;
            }
            var analyticalGross=element.Kind==SurfaceElementKind.OpaqueWall?boundary.WallLikeAreaM2:boundary.RoofLikeAreaM2;
            if(!TryCreatePlanarNetOpaque(gross,childBreps,element.AreaM2,analyticalGross,out var net,out var reason))
            {
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_NET_CUT_FAILED:{binding.SurfaceElementId}:{reason}");
                result.Add(binding);continue;
            }
            result.Add(binding with { Geometry=net, ExportedAreaM2Override=element.AreaM2, NetOpaqueGeometry=true });
            diagnostics.Add($"EXTERNAL_SOLAR_NET_CUT_APPLIED:{binding.SurfaceElementId}:openings={openingIds.Length}:analytical-gross={analyticalGross:R}:analytical-net={element.AreaM2:R}");
        }
        return result;
    }

    private static bool TryCreatePlanarNetOpaque(
        Brep gross,
        IReadOnlyList<Brep> openings,
        double analyticalNetAreaM2,
        double analyticalGrossAreaM2,
        out Brep net,
        out string reason)
    {
        net=null!;reason=string.Empty;
        var tol=Rhino.RhinoDoc.ActiveDoc?.ModelAbsoluteTolerance ?? 1e-6;
        if(gross.Faces.Count!=1){reason=$"host has {gross.Faces.Count} faces; safe planar net-cut currently requires one analytical face";return false;}
        if(!gross.Faces[0].TryGetPlane(out var plane,tol)){reason="host face is not planar; overlapping opaque/window targets are refused instead of being raytraced twice";return false;}
        var hostLoops=Curve.JoinCurves(gross.DuplicateNakedEdgeCurves(true,true),tol).Where(c=>c.IsClosed).Select(c=>c.DuplicateCurve()).ToList();
        if(hostLoops.Count==0){reason="host has no closed naked-edge loop";return false;}
        var loops=new List<Curve>(hostLoops);
        foreach(var opening in openings)
        {
            var joined=Curve.JoinCurves(opening.DuplicateNakedEdgeCurves(true,true),tol).Where(c=>c.IsClosed).ToArray();
            if(joined.Length==0){reason="an opening has no closed boundary loop";return false;}
            foreach(var c in joined)
            {
                var projected=Curve.ProjectToPlane(c,plane);
                if(projected is null || !projected.IsClosed){reason="an opening boundary could not be projected to the host plane";return false;}
                loops.Add(projected);
            }
        }
        var regions=Brep.CreatePlanarBreps(loops,tol);
        if(regions is null || regions.Length==0){reason="Rhino planar region construction returned no net surface";return false;}
        var grossAmp=AreaMassProperties.Compute(gross);
        if(grossAmp is null || !(grossAmp.Area>0d)){reason="gross geometry area could not be measured";return false;}
        if(!(analyticalGrossAreaM2>0d) || !(analyticalNetAreaM2>0d) || analyticalNetAreaM2>analyticalGrossAreaM2+1e-9){reason="analytical gross/net area contract is invalid";return false;}
        var expectedGeomArea=grossAmp.Area*(analyticalNetAreaM2/analyticalGrossAreaM2);
        var ranked=regions.Select(b=>(Brep:b, Amp:AreaMassProperties.Compute(b))).Where(x=>x.Amp is not null && x.Amp.Area>0d)
            .OrderBy(x=>Math.Abs(x.Amp!.Area-expectedGeomArea)).ToArray();
        if(ranked.Length==0){reason="net region areas could not be measured";return false;}
        var chosen=ranked[0];
        var rel=Math.Abs(chosen.Amp!.Area-expectedGeomArea)/Math.Max(expectedGeomArea,1e-12);
        if(rel>0.05){reason=$"net geometry area closure failed: expected geometric area {expectedGeomArea:R}, Rhino region {chosen.Amp.Area:R}, relative error {rel:R}";return false;}
        net=chosen.Brep;return true;
    }
#endif

    private static void CollectFixedShading(object value, List<object> context, HashSet<string> ids, List<string> diagnostics)
    {
        var unwrapped = Unwrap(value);
        if (unwrapped is null) return;
        value = unwrapped;
        switch (value)
        {
            case EawWindowOverride windowOverride when windowOverride.FixedShading is not null:
                CollectFixedShading(windowOverride.FixedShading, context, ids, diagnostics);
                return;
            case EawFixedShading fixedShading when fixedShading.Data is not null:
                CollectFixedShading(fixedShading.Data, context, ids, diagnostics);
                return;
            case EawFixedShadingData data:
                foreach (var element in data.PhysicalElements) CollectFixedShading(element, context, ids, diagnostics);
                return;
            case EawFixedShadingElementData element:
                if (element.PreviewGeometry is null)
                {
                    diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_GEOMETRY_MISSING:{element.ElementId}:{element.Kind}");
                    return;
                }
                if (element.PreviewGeometry is ShadingPreviewDescriptor)
                {
                    diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_UNPLACED_PARAMETRIC:{element.ElementId}:{element.Kind}:assign the Fixed Shading through Window Override / Construction Set and connect Construction Context; local-frame descriptors are placed only after opening ownership is known");
                    return;
                }
                var placed=Unwrap(element.PreviewGeometry) ?? element.PreviewGeometry;
                context.Add(placed);
                ids.Add(element.ElementId);
                return;
            default:
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_UNSUPPORTED:{value.GetType().FullName}");
                return;
        }
    }

    private static void CollectConstructionFixedShading(BuildingModelSnapshot model,EawConstructionAssignment construction,List<object> context,HashSet<string> ids,List<string> diagnostics)
    {
        if(construction.BuildingModel is not null && !string.Equals(construction.BuildingModel.ModelId,model.ModelId,StringComparison.Ordinal))
        {
            diagnostics.Add($"ERROR:EXTERNAL_SOLAR_CONSTRUCTION_MODEL_MISMATCH:{construction.BuildingModel.ModelId}:{model.ModelId}");
            return;
        }
        foreach(var (openingId,ov) in construction.ResolvedWindowOverridesByOpeningId.OrderBy(x=>x.Key,StringComparer.Ordinal))
        {
            if(ov.FixedShadingGeometry.Count==0)continue;
            var opening=model.Openings.FirstOrDefault(x=>string.Equals(x.OpeningId,openingId,StringComparison.Ordinal));
            if(opening is null){diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_OPENING_MISSING:{openingId}");continue;}
#if !GRASSHOPPER_STUBS
            if(!TryPlaceFixedShading(model,opening,ov.FixedShadingGeometry,context,ids,diagnostics))
                diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_PLACEMENT_FAILED:{openingId}");
#else
            diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_PLACEMENT_NATIVE_REQUIRED:{openingId}:Rhino geometry placement is unavailable in the strict-stub build.");
#endif
        }
    }

#if !GRASSHOPPER_STUBS
    private static bool TryPlaceFixedShading(BuildingModelSnapshot model,OpeningRecord opening,IReadOnlyList<EawWindowFixedShadingGeometry> geometry,List<object> context,HashSet<string> ids,List<string> diagnostics)
    {
        if(string.IsNullOrWhiteSpace(opening.SurfaceElementId)||!EawModelGeometryRegistry.TryGet(model.ModelId,out var geo)||!geo.Surfaces.TryGetValue(opening.SurfaceElementId,out var windowBrep))
        {diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_PLACEMENT_GEOMETRY_UNAVAILABLE:{opening.OpeningId}:{opening.SurfaceElementId}");return false;}
        var w=EnvelopeAssignmentComponentHelpers.AttachNativeOpeningDimensions(EawWindowReference.From(model,opening));
        if(!TryWindowFrame(w,windowBrep,out var origin,out var x,out var y,out var n,out var x0,out var x1,out var y0,out var y1))
        {diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_WINDOW_FRAME_UNRESOLVED:{opening.OpeningId}");return false;}
        var any=false;
        foreach(var g in geometry)
        {
            if(string.Equals(g.Kind,"Geometry",StringComparison.OrdinalIgnoreCase))
            {diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_ARBITRARY_GEOMETRY_NOT_SERIALIZED:{opening.OpeningId}:{g.ElementId}");continue;}
            var local=new List<Brep>();
            void Quad(Point3d a,Point3d b,Point3d c,Point3d d){var q=Brep.CreateFromCornerPoints(a,b,c,d,1e-7);if(q is not null&&q.IsValid)local.Add(q);}
            var kind=(g.Kind??string.Empty).Trim();
            if(string.Equals(kind,"Overhang",StringComparison.OrdinalIgnoreCase))
            {
                var depth=g.ProjectionMetres??0d;if(depth<=1e-9)continue;var yy=y1+(g.OffsetMetres??0d);var a=x0-(g.Extension1Metres??0d);var b=x1+(g.Extension2Metres??0d);
                Quad(origin+x*a+y*yy,origin+x*b+y*yy,origin+x*b+y*yy+n*depth,origin+x*a+y*yy+n*depth);
            }
            else if(string.Equals(kind,"SideFin",StringComparison.OrdinalIgnoreCase))
            {
                var depth=g.ProjectionMetres??0d;if(depth<=1e-9)continue;var side=(g.Side??"LEFT").Trim().ToUpperInvariant();var lo=y0-(g.Extension2Metres??0d);var hi=y1+(g.Extension1Metres??0d);
                void Fin(bool right){var xx=right?x1+(g.OffsetMetres??0d):x0-(g.OffsetMetres??0d);Quad(origin+x*xx+y*lo,origin+x*xx+y*hi,origin+x*xx+y*hi+n*depth,origin+x*xx+y*lo+n*depth);}
                if(side is "LEFT+RIGHT" or "BOTH"){Fin(false);Fin(true);}else Fin(side=="RIGHT");
            }
            else if(string.Equals(kind,"Obstacle",StringComparison.OrdinalIgnoreCase))
            {
                var dist=g.ProjectionMetres??0d;var width=g.WidthMetres??0d;var height=g.HeightMetres??0d;if(dist<=1e-9||width<=1e-9||height<=1e-9)continue;
                var bottom=g.OffsetMetres??0d;var horizontal=g.Extension1Metres??0d;var cx=(x0+x1)*0.5+horizontal;var lo=x*(cx-width*0.5)+y*(y0+bottom)+n*dist;
                Quad(origin+lo,origin+lo+x*width,origin+lo+x*width+y*height,origin+lo+y*height);
            }
            else {diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_UNSUPPORTED_SERIALIZED:{opening.OpeningId}:{g.ElementId}:{g.Kind}");continue;}
            if(local.Count==0){diagnostics.Add($"ERROR:EXTERNAL_SOLAR_FIXED_SHADING_EMPTY_PLACEMENT:{opening.OpeningId}:{g.ElementId}:{g.Kind}");continue;}
            foreach(var b in local)context.Add(b);
            ids.Add(g.ElementId);any=true;
            diagnostics.Add($"EXTERNAL_SOLAR_FIXED_SHADING_PLACED:{opening.OpeningId}:{g.ElementId}:{g.Kind}:geometry={local.Count}");
        }
        return any;
    }

    private static bool TryWindowFrame(EawWindowReference w,Brep brep,out Point3d origin,out Vector3d xAxis,out Vector3d yAxis,out Vector3d normal,out double minX,out double maxX,out double minY,out double maxY)
    {
        var box=brep.GetBoundingBox(true);origin=box.Center;var a=Rhino.RhinoMath.ToRadians(w.AzimuthDegrees);var t=Rhino.RhinoMath.ToRadians(w.TiltDegrees);normal=new Vector3d(Math.Sin(t)*Math.Sin(a),Math.Sin(t)*Math.Cos(a),Math.Cos(t));if(!normal.Unitize())normal=Vector3d.ZAxis;
        yAxis=Vector3d.ZAxis-normal*Vector3d.Multiply(Vector3d.ZAxis,normal);if(!yAxis.Unitize()){yAxis=Vector3d.YAxis-normal*Vector3d.Multiply(Vector3d.YAxis,normal);if(!yAxis.Unitize())yAxis=Vector3d.XAxis;}xAxis=Vector3d.CrossProduct(yAxis,normal);if(!xAxis.Unitize()){minX=maxX=minY=maxY=0;return false;}
        var pts=brep.Vertices.Select(v=>v.Location).ToArray();if(pts.Length<3)pts=box.GetCorners();if(pts.Length<3){minX=maxX=minY=maxY=0;return false;}var o=origin;var xx=xAxis;var yy=yAxis;
        var px=pts.Select(p=>Vector3d.Multiply(p-o,xx)).ToArray();var py=pts.Select(p=>Vector3d.Multiply(p-o,yy)).ToArray();minX=px.Min();maxX=px.Max();minY=py.Min();maxY=py.Max();return maxX-minX>1e-6&&maxY-minY>1e-6;
    }
#endif

    private static string BuildReport(EawSolarExchangeManifest manifest, int explicitContextCount)
    {
        var gross = manifest.Targets.Count(x => x.RequiresNetOpaqueReconstruction);
        var transparent = manifest.Targets.Count(x => x.IsTransparent);
        return string.Join("\n", new[]
        {
            "Solar Geometry Exchange",
            $"Status: {(manifest.IsReady ? "READY" : "INVALID")}",
            $"ModelId: {manifest.ModelId}",
            $"Geometry fingerprint: {manifest.GeometryFingerprint}",
            $"Targets: {manifest.Targets.Count} ({transparent} opening, {manifest.Targets.Count-transparent} opaque)",
            $"Gross→net opaque reconstruction targets: {gross}",
            $"Fixed shading geometry: {(manifest.FixedShadingGeometryIncluded ? manifest.FixedShadingElementIds.Count.ToString() : "NONE")}",
            $"Additional context objects: {explicitContextCount}",
            "Parametric fixed shading: placed from Window Override / Construction Context when available; standalone local descriptors fail closed.",
            "Target order: deterministic SurfaceElementId order; do not reorder between this component and external solver.",
            "Solar protection / adaptive blinds: NOT exported as fixed context; ISO 52022 / ISO 52016-3 remain downstream owners.",
        }.Concat(manifest.Diagnostics));
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 6 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }
}

public sealed class EawSolarIrradiationComponent : GH_Component
{
    public EawSolarIrradiationComponent() : base(
        "Solar Irradiation",
        "Solar Irradiation",
        "Selects the incident-solar source for hourly ISO 52016: internal ISO 52010 or an externally raytraced, manifest-mapped field. The external solver itself is not referenced or executed here.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("17B1C430-D42F-5DC8-BD33-8FC9CD030345");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Model", "Model", "Canonical EPB Model containing the resolved hourly climate/time basis.", GH_ParamAccess.item);
        p.AddTextParameter("Method", "Method", "ISO 52010 or External Raytracing.", GH_ParamAccess.item);
        p.AddGenericParameter("Manifest", "Manifest", "Solar Geometry Exchange manifest. Required only for External Raytracing.", GH_ParamAccess.item);
        p.AddGenericParameter("External Results", "Results", "External Solar Radiation results package/dictionary. Required only for External Raytracing.", GH_ParamAccess.item);
        p[2].Optional = true;
        p[3].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Method", new[]
        {
            new EawValueListItemSpec("ISO 52010", "\"ISO 52010\"", true),
            new EawValueListItemSpec("External Raytracing", "\"External Raytracing\"", false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Solar Irradiation", "Solar", "Typed solar-source selection. Connect to Calculate → Solar Irradiation.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Method, mapping/time-basis and physics-ownership diagnostics.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var model = Unwrap(EawDataAccess.Object(da, 0)) as EawModel
            ?? throw new ArgumentException("Model must be the canonical EAW EPB Model.");
        var method = NormalizeMethod(EawDataAccess.Text(da, 1, "ISO 52010"));

        if (method == EawSolarIrradianceMethod.Iso52010)
        {
            var selection = EawSolarIrradiationSelection.Iso52010();
            da.SetData(0, selection);
            da.SetData(1, "Solar Irradiation\nMethod: ISO 52010\nExternal field: NONE\nISO 52016 materializer will calculate orientation-based incident irradiation internally.");
            return;
        }

        var resolved = model.ResolvedEpbModel
            ?? throw new InvalidOperationException("External Raytracing requires a resolved generic EPB Model with hourly climate.");
        var manifest = Unwrap(EawDataAccess.Object(da, 2)) as EawSolarExchangeManifest
            ?? throw new ArgumentException("External Raytracing requires a Solar Geometry Exchange manifest.");
        var results = Unwrap(EawDataAccess.Object(da, 3))
            ?? throw new ArgumentException("External Raytracing requires External Results.");
        if (!string.Equals(manifest.ModelId, resolved.ModelId, StringComparison.Ordinal))
            throw new InvalidOperationException($"Solar manifest ModelId '{manifest.ModelId}' does not match resolved EPB ModelId '{resolved.ModelId}'.");

        var field = EawExternalSolarIrradianceImporter.Import(results, manifest, resolved.Climate);
        var external = EawSolarIrradiationSelection.External(field);
        da.SetData(0, external);
        da.SetData(1, string.Join("\n", new[]
        {
            "Solar Irradiation",
            "Method: External Raytracing",
            $"Status: {(external.IsReady ? "READY" : "INVALID")}",
            $"Mapped EPB surfaces: {field.BySurfaceElementId.Count}",
            $"Time basis: {field.AnnualSampleCount} × {field.IntervalHours:0.######} h",
            $"Fixed shading owner: {(field.FixedShadingGeometryIncluded ? "RAYTRACING GEOMETRY" : "NONE DECLARED")}",
            "Downstream owners retained: opaque αsol; window g(t); ISO 52022; ISO 52016-3.",
        }.Concat(field.Diagnostics)));
    }

    private static EawSolarIrradianceMethod NormalizeMethod(string? value)
    {
        var token = (value ?? string.Empty).Trim().Replace("_", " ", StringComparison.Ordinal).ToUpperInvariant();
        return token switch
        {
            "ISO 52010" or "ISO52010" => EawSolarIrradianceMethod.Iso52010,
            "EXTERNAL RAYTRACING" or "EXTERNAL" or "RAYTRACING" => EawSolarIrradianceMethod.ExternalRaytracing,
            _ => throw new ArgumentException("Method must be ISO 52010 or External Raytracing."),
        };
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 6 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }
}
