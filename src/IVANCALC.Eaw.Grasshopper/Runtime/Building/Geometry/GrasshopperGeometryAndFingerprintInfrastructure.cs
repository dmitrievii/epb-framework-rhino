using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class EawDataAccess
{
    public static string Text(IGH_DataAccess da, int index, string fallback = "")
    {
        var value = fallback;
        return da.GetData(index, ref value) ? value?.Trim() ?? fallback : fallback;
    }

    public static int Integer(IGH_DataAccess da, int index, int fallback = 0)
    {
        var value = fallback;
        return da.GetData(index, ref value) ? value : fallback;
    }

    public static int? NullableInteger(IGH_DataAccess da, int index)
    {
        var value = 0;
        return da.GetData(index, ref value) ? value : null;
    }

    public static double Number(IGH_DataAccess da, int index, double fallback = 0.0)
    {
        var value = fallback;
        return da.GetData(index, ref value) ? value : fallback;
    }

    public static double? NullableNumber(IGH_DataAccess da, int index)
    {
        var value = 0.0;
        return da.GetData(index, ref value) ? value : null;
    }

    public static IReadOnlyList<double> NumberList(IGH_DataAccess da, int index)
    {
        var values = new List<double>();
        return da.GetDataList(index, values) ? values : Array.Empty<double>();
    }

    public static IReadOnlyList<string> TextList(IGH_DataAccess da, int index)
    {
        var values = new List<string>();
        return da.GetDataList(index, values) ? values : Array.Empty<string>();
    }

    public static IReadOnlyList<double>? OptionalNumberSequence(IGH_DataAccess da, int index)
    {
        var raw = Object(da, index);
        if (raw is null) return null;
        if (raw is IEnumerable<double> direct) return direct.ToArray();
        if (raw is IEnumerable<object> objects)
        {
            var values = new List<double>();
            foreach (var item in objects)
                if (double.TryParse(Convert.ToString(item, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                    values.Add(parsed);
            return values;
        }
        var list = new List<double>();
        if (da.GetDataList(index, list) && list.Count > 0) return list;
        return null;
    }

    public static bool Boolean(IGH_DataAccess da, int index, bool fallback = false)
    {
        var value = fallback;
        return da.GetData(index, ref value) ? value : fallback;
    }

    public static bool TryEnumValue<TEnum>(IGH_DataAccess da, int index, out TEnum value) where TEnum : struct, Enum
    {
        var raw = string.Empty;
        if (da.GetData(index, ref raw) && Enum.TryParse<TEnum>(raw, true, out var parsed) && Enum.IsDefined(typeof(TEnum), parsed))
        {
            value = parsed;
            return true;
        }
        var ordinal = 0;
        if (da.GetData(index, ref ordinal) && Enum.IsDefined(typeof(TEnum), ordinal))
        {
            value = (TEnum)Enum.ToObject(typeof(TEnum), ordinal);
            return true;
        }
        value = default;
        return false;
    }

    public static TEnum EnumValue<TEnum>(IGH_DataAccess da, int index, TEnum fallback) where TEnum : struct, Enum
    {
        return TryEnumValue<TEnum>(da, index, out var value) ? value : fallback;
    }

    public static bool Contract<TValue>(IGH_DataAccess da, int index, out TValue value) where TValue : EawContractValue
    {
        object? raw = null;
        if (!da.GetData(index, ref raw) || raw is null)
        {
            value = default!;
            return false;
        }
        if (raw is TValue direct)
        {
            value = direct;
            return true;
        }
        if (raw is IGH_Goo goo && goo.ScriptVariable() is TValue scripted)
        {
            value = scripted;
            return true;
        }
        value = default!;
        return false;
    }

    public static IReadOnlyList<TValue> ContractList<TValue>(IGH_DataAccess da, int index) where TValue : EawContractValue
    {
        var raw = new List<object>();
        if (!da.GetDataList(index, raw)) return Array.Empty<TValue>();
        var values = new List<TValue>();
        foreach (var item in raw)
        {
            if (item is TValue direct) values.Add(direct);
            else if (item is IGH_Goo goo && goo.ScriptVariable() is TValue scripted) values.Add(scripted);
        }
        return values;
    }

    public static IReadOnlyList<object> ObjectList(IGH_DataAccess da, int index)
    {
        var result = new List<object>();
        da.GetDataList(index, result);
        return result;
    }

    public static object? Object(IGH_DataAccess da, int index)
    {
        object? value = null;
        return da.GetData(index, ref value) ? value : null;
    }
}


/// <summary>
/// Reads Grasshopper volatile input data without asking IGH_DataAccess to cast it to object first.
/// Geometry goos (especially GH_Surface/GH_Brep) may carry Brep-face orientation metadata that is
/// lost when Grasshopper converts them to plain Rhino Surface/object values.
/// </summary>
public sealed record EawRawGrasshopperInputResult(
    IReadOnlyList<object> Values,
    int LiveReferencedGeometryCount,
    int UnresolvedReferencedGeometryCount);

public static class EawRawGrasshopperInput
{
    public static IReadOnlyList<object> ReadVolatileObjects(object? inputParameter) =>
        ReadVolatileObjectsDetailed(inputParameter).Values;

    /// <summary>
    /// Computes a lightweight but orientation-sensitive token for Rhino-referenced geometry currently
    /// connected to a Grasshopper input.  This is used by Stage-D PV to detect Rhino Dir/Flip changes
    /// that may alter BrepFace orientation without changing the shape/bounding box and therefore may
    /// not invalidate Grasshopper's cached solution by themselves.
    /// </summary>
    public static string ComputeReferencedOrientationToken(object? inputParameter)
    {
        if (inputParameter is null) return string.Empty;

        var sourceParameters = ReadEnumerableProperty(inputParameter, "Sources").ToArray();
        var owners = sourceParameters.Length > 0 ? sourceParameters : new[] { inputParameter };
        var tokens = new List<string>();
        foreach (var owner in owners)
            ReadReferencedOrientationTokens(owner, tokens);

        if (tokens.Count == 0 && sourceParameters.Length > 0)
            ReadReferencedOrientationTokens(inputParameter, tokens);

        return tokens.Count == 0
            ? string.Empty
            : EawFingerprint.Of(tokens.OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    private static void ReadReferencedOrientationTokens(object parameter, List<string> target)
    {
        object? volatileData = null;
        try
        {
            volatileData = parameter.GetType()
                .GetProperty("VolatileData", BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(parameter);
        }
        catch { }
        if (volatileData is null) return;

        object? allData = null;
        try
        {
            var methods = volatileData.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(x => string.Equals(x.Name, "AllData", StringComparison.Ordinal))
                .ToArray();
            var withFlag = methods.FirstOrDefault(x =>
            {
                var ps = x.GetParameters();
                return ps.Length == 1 && ps[0].ParameterType == typeof(bool);
            });
            var withoutFlag = methods.FirstOrDefault(x => x.GetParameters().Length == 0);
            allData = withFlag is not null
                ? withFlag.Invoke(volatileData, new object[] { true })
                : withoutFlag?.Invoke(volatileData, null);
        }
        catch { }

        if (allData is not System.Collections.IEnumerable enumerable) return;
        foreach (var item in enumerable)
        {
            if (item is null) continue;
            var token = TryResolveReferencedOrientationToken(item);
            if (!string.IsNullOrWhiteSpace(token)) target.Add(token!);
        }
    }

    private static string? TryResolveReferencedOrientationToken(object source)
    {
        try
        {
            var type = source.GetType();
            var referencedValue = type.GetProperty("IsReferencedGeometry", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
            if (referencedValue is not bool isReferenced || !isReferenced) return null;

            var referenceValue = type.GetProperty("ReferenceID", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
            if (referenceValue is not Guid referenceId || referenceId == Guid.Empty)
                return $"UNRESOLVED:{type.FullName}";

            var resolved = ResolveLiveReferencedGeometry(source, out _, out var wasReloaded);
            if (!wasReloaded) return $"UNRESOLVED:{referenceId:D}:{type.FullName}";

            // Use the same signed active-face resolver as the actual PV calculation.  This catches
            // OrientationIsReversed as well as U/V direction changes made through Rhino Dir.
            var descriptor = EawGeometryAdapter.ResolveSurface(resolved);
            return string.Create(CultureInfo.InvariantCulture,
                $"{referenceId:D}|{type.FullName}|{descriptor.GeometrySignature}|" +
                $"{descriptor.ActiveNormalX:0.############}|{descriptor.ActiveNormalY:0.############}|{descriptor.ActiveNormalZ:0.############}|" +
                $"{descriptor.AzimuthDegrees:0.############}|{descriptor.TiltDegrees:0.############}");
        }
        catch
        {
            return null;
        }
    }

    public static EawRawGrasshopperInputResult ReadVolatileObjectsDetailed(object? inputParameter)
    {
        if (inputParameter is null)
            return new EawRawGrasshopperInputResult(Array.Empty<object>(), 0, 0);

        var sourceParameters = ReadEnumerableProperty(inputParameter, "Sources").ToArray();
        var owners = sourceParameters.Length > 0 ? sourceParameters : new[] { inputParameter };
        var values = new List<object>();
        var liveReferenced = 0;
        var unresolvedReferenced = 0;
        foreach (var owner in owners)
            ReadVolatileData(owner, values, ref liveReferenced, ref unresolvedReferenced);

        // A source may exist but not have populated volatile data yet. In that case the input
        // parameter itself is the only honest secondary place to inspect before DataAccess casts.
        if (values.Count == 0 && sourceParameters.Length > 0)
            ReadVolatileData(inputParameter, values, ref liveReferenced, ref unresolvedReferenced);

        return new EawRawGrasshopperInputResult(values, liveReferenced, unresolvedReferenced);
    }

    private static void ReadVolatileData(
        object parameter,
        List<object> target,
        ref int liveReferenced,
        ref int unresolvedReferenced)
    {
        object? volatileData = null;
        try
        {
            volatileData = parameter.GetType()
                .GetProperty("VolatileData", BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(parameter);
        }
        catch { }
        if (volatileData is null) return;

        object? allData = null;
        try
        {
            var methods = volatileData.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(x => string.Equals(x.Name, "AllData", StringComparison.Ordinal))
                .ToArray();
            var withFlag = methods.FirstOrDefault(x =>
            {
                var ps = x.GetParameters();
                return ps.Length == 1 && ps[0].ParameterType == typeof(bool);
            });
            var withoutFlag = methods.FirstOrDefault(x => x.GetParameters().Length == 0);
            allData = withFlag is not null
                ? withFlag.Invoke(volatileData, new object[] { true })
                : withoutFlag?.Invoke(volatileData, null);
        }
        catch { }

        if (allData is not System.Collections.IEnumerable enumerable) return;
        foreach (var item in enumerable)
        {
            if (item is null) continue;
            var resolved = ResolveLiveReferencedGeometry(item, out var wasReferenced, out var wasReloaded);
            if (wasReloaded) liveReferenced++;
            else if (wasReferenced) unresolvedReferenced++;
            target.Add(resolved);
        }
    }

    private static object ResolveLiveReferencedGeometry(
        object source,
        out bool wasReferenced,
        out bool wasReloaded)
    {
        wasReferenced = false;
        wasReloaded = false;

        try
        {
            var type = source.GetType();
            var referencedValue = type.GetProperty("IsReferencedGeometry", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
            if (referencedValue is not bool isReferenced || !isReferenced)
                return source;

            wasReferenced = true;
            var referenceValue = type.GetProperty("ReferenceID", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
            if (referenceValue is not Guid referenceId || referenceId == Guid.Empty)
                return source;

            // Phase 7.23.11 Repair4: do not trust GH_GeometricGoo.Value for referenced Rhino geometry.
            // It is a cached copy. Rhino Dir/Flip changes the BrepFace orientation flag in the
            // document object without changing the geometric shape. Resolve the current document
            // geometry by persistent ReferenceID on every PV solve.
            var docType = Type.GetType("Rhino.RhinoDoc, RhinoCommon", throwOnError: false);
            var activeDoc = docType?.GetProperty("ActiveDoc", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (activeDoc is null) return source;

            // Repair8: snapshot the live document face while ObjRef is still alive. Repair7 returned
            // a BrepFace and disposed the ObjRef before EawGeometryAdapter evaluated it; that left an
            // avoidable lifetime/cache seam between Rhino's document orientation and PV evaluation.
            // The immutable proxy below carries only area + the already-signed active normal, so no
            // Grasshopper cast, BrepFace wrapper, or disposed ObjRef can erase Dir/Flip semantics.
            if (string.Equals(type.Name, "GH_Surface", StringComparison.Ordinal))
            {
                var cachedFace = type.GetProperty("Face", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
                var faceIndexValue = cachedFace?.GetType().GetProperty("FaceIndex", BindingFlags.Public | BindingFlags.Instance)?.GetValue(cachedFace);
                var faceIndex = faceIndexValue is null ? (int?)null : Convert.ToInt32(faceIndexValue, CultureInfo.InvariantCulture);
                var liveDocumentProxy = TryResolveDocumentSurfaceProxy(activeDoc, referenceId, faceIndex);
                if (liveDocumentProxy is not null)
                {
                    wasReloaded = true;
                    return liveDocumentProxy;
                }
            }

            var objects = activeDoc.GetType().GetProperty("Objects", BindingFlags.Public | BindingFlags.Instance)?.GetValue(activeDoc);
            if (objects is null) return source;

            var findGeometry = objects.GetType().GetMethod("FindGeometry", new[] { typeof(Guid) });
            var liveGeometry = findGeometry?.Invoke(objects, new object[] { referenceId });
            if (liveGeometry is null) return source;

            // Fallback for a GH_Surface whose document object cannot be represented by ObjRef.Face()
            // (for example a compatibility/sub-face edge case). Retain the cached face index while
            // replacing the cached parent geometry with the current RhinoDoc Brep.
            if (string.Equals(type.Name, "GH_Surface", StringComparison.Ordinal))
            {
                var cachedFace = type.GetProperty("Face", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
                var faceIndexValue = cachedFace?.GetType().GetProperty("FaceIndex", BindingFlags.Public | BindingFlags.Instance)?.GetValue(cachedFace);
                var faceIndex = faceIndexValue is null ? 0 : Convert.ToInt32(faceIndexValue, CultureInfo.InvariantCulture);
                var faces = liveGeometry.GetType().GetProperty("Faces", BindingFlags.Public | BindingFlags.Instance)?.GetValue(liveGeometry);
                if (faces is not null)
                {
                    var count = Convert.ToInt32(faces.GetType().GetProperty("Count")?.GetValue(faces) ?? 0, CultureInfo.InvariantCulture);
                    var itemProperty = faces.GetType().GetProperty("Item", new[] { typeof(int) });
                    if (itemProperty is not null && faceIndex >= 0 && faceIndex < count)
                    {
                        var liveFace = itemProperty.GetValue(faces, new object[] { faceIndex });
                        if (liveFace is not null)
                        {
                            var fallbackProxy = TryCreateSurfaceProxy(liveFace, referenceId, faceIndex, "FindGeometry/Brep.Faces");
                            if (fallbackProxy is not null)
                            {
                                wasReloaded = true;
                                return fallbackProxy;
                            }
                        }
                    }
                }
            }

            wasReloaded = true;
            return liveGeometry;
        }
        catch
        {
            return source;
        }
    }


    public sealed class EawLiveReferencedSurfaceProxy : IEawSurfaceGeometryProxy
    {
        public EawLiveReferencedSurfaceProxy(double areaDocumentUnitsSquared,double normalX,double normalY,double normalZ,string geometrySignature,string orientationTrace,Guid referenceId,int faceIndex)
        {
            AreaDocumentUnitsSquared=areaDocumentUnitsSquared;NormalX=normalX;NormalY=normalY;NormalZ=normalZ;GeometrySignature=geometrySignature;OrientationTrace=orientationTrace;
            // Physical identity is invariant under Dir/Flip; geometric fingerprints are not.
            PhysicalReferenceId=$"{referenceId:D}/face:{faceIndex}";
        }
        public double AreaDocumentUnitsSquared { get; }
        public double NormalX { get; }
        public double NormalY { get; }
        public double NormalZ { get; }
        public string GeometrySignature { get; }
        public string OrientationTrace { get; }
        public string PhysicalReferenceId { get; }
    }

    private static EawLiveReferencedSurfaceProxy? TryResolveDocumentSurfaceProxy(object activeDoc, Guid referenceId, int? faceIndex)
    {
        object? wholeObjectRef = null;
        object? componentRef = null;
        try
        {
            var docType = activeDoc.GetType();
            var objRefType = Type.GetType("Rhino.DocObjects.ObjRef, RhinoCommon", throwOnError: false);
            if (objRefType is null) return null;

            // Repair9 primary path: reproduce McNeel's documented surface-direction access as
            // closely as possible. For a normal Rhino Surface reference, create a whole-object
            // ObjRef and ask that reference for its Face() directly. Do not first materialize a
            // Brep and re-index Faces: that representation was observed to change both the raw
            // NormalAt vector and OrientationIsReversed together, cancelling Dir/Flip downstream.
            var wholeCtor = objRefType.GetConstructor(new[] { docType, typeof(Guid) })
                ?? objRefType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(x =>
                    {
                        var ps = x.GetParameters();
                        return ps.Length == 2 && ps[1].ParameterType == typeof(Guid) && ps[0].ParameterType.IsInstanceOfType(activeDoc);
                    });
            if (wholeCtor is not null)
            {
                wholeObjectRef = wholeCtor.Invoke(new object[] { activeDoc, referenceId });
                var wholeFace = objRefType.GetMethod("Face", BindingFlags.Public | BindingFlags.Instance, binder: null, Type.EmptyTypes, modifiers: null)?.Invoke(wholeObjectRef, null);
                if (wholeFace is not null)
                {
                    var wholeFaceIndexValue = wholeFace.GetType().GetProperty("FaceIndex", BindingFlags.Public | BindingFlags.Instance)?.GetValue(wholeFace);
                    var resolvedIndex = wholeFaceIndexValue is null ? (faceIndex ?? 0) : Convert.ToInt32(wholeFaceIndexValue, CultureInfo.InvariantCulture);
                    var proxy = TryCreateSurfaceProxy(wholeFace, referenceId, resolvedIndex, "ObjRef.Face/WholeObject");
                    if (proxy is not null) return proxy;
                }
            }

            // A referenced GH_Surface may represent a face sub-object of a polysurface. If the
            // whole-object ObjRef cannot expose a face, target the exact BrepFace component and
            // again use ObjRef.Face() directly.
            if (faceIndex is >= 0)
            {
                var componentIndexType = Type.GetType("Rhino.Geometry.ComponentIndex, RhinoCommon", throwOnError: false);
                var componentIndexEnumType = Type.GetType("Rhino.Geometry.ComponentIndexType, RhinoCommon", throwOnError: false);
                if (componentIndexType is not null && componentIndexEnumType is not null)
                {
                    var brepFaceEnum = Enum.Parse(componentIndexEnumType, "BrepFace", ignoreCase: false);
                    var ciCtor = componentIndexType.GetConstructor(new[] { componentIndexEnumType, typeof(int) });
                    var componentIndex = ciCtor?.Invoke(new[] { brepFaceEnum, (object)faceIndex.Value });
                    if (componentIndex is not null)
                    {
                        var componentCtor = objRefType.GetConstructor(new[] { docType, typeof(Guid), componentIndexType })
                            ?? objRefType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                                .FirstOrDefault(x =>
                                {
                                    var ps = x.GetParameters();
                                    return ps.Length == 3
                                        && ps[1].ParameterType == typeof(Guid)
                                        && ps[0].ParameterType.IsInstanceOfType(activeDoc)
                                        && ps[2].ParameterType == componentIndexType;
                                });
                        if (componentCtor is not null)
                        {
                            componentRef = componentCtor.Invoke(new[] { activeDoc, (object)referenceId, componentIndex });
                            var componentFace = objRefType.GetMethod("Face", BindingFlags.Public | BindingFlags.Instance, binder: null, Type.EmptyTypes, modifiers: null)?.Invoke(componentRef, null);
                            if (componentFace is not null)
                            {
                                var proxy = TryCreateSurfaceProxy(componentFace, referenceId, faceIndex.Value, "ObjRef.Face/Component");
                                if (proxy is not null) return proxy;
                            }
                        }
                    }
                }
            }

            // Last-resort compatibility fallback only. Keep this path visible in PV-108 so a Rhino
            // smoke test can immediately tell that the official ObjRef.Face() route was unavailable.
            var fallbackRef = componentRef ?? wholeObjectRef;
            if (fallbackRef is not null)
            {
                var brep = objRefType.GetMethod("Brep", BindingFlags.Public | BindingFlags.Instance, binder: null, Type.EmptyTypes, modifiers: null)?.Invoke(fallbackRef, null);
                if (brep is not null)
                {
                    var faces = brep.GetType().GetProperty("Faces", BindingFlags.Public | BindingFlags.Instance)?.GetValue(brep);
                    if (faces is not null)
                    {
                        var count = Convert.ToInt32(faces.GetType().GetProperty("Count")?.GetValue(faces) ?? 0, CultureInfo.InvariantCulture);
                        var resolvedFaceIndex = faceIndex ?? 0;
                        var item = faces.GetType().GetProperty("Item", new[] { typeof(int) });
                        if (item is not null && resolvedFaceIndex >= 0 && resolvedFaceIndex < count)
                        {
                            var fallbackFace = item.GetValue(faces, new object[] { resolvedFaceIndex });
                            if (fallbackFace is not null)
                                return TryCreateSurfaceProxy(fallbackFace, referenceId, resolvedFaceIndex, "ObjRef.Brep/FacesFallback");
                        }
                    }
                }
            }
            return null;
        }
        catch
        {
            return null;
        }
        finally
        {
            try { (componentRef as IDisposable)?.Dispose(); } catch { }
            try { (wholeObjectRef as IDisposable)?.Dispose(); } catch { }
        }
    }

    private static EawLiveReferencedSurfaceProxy? TryCreateSurfaceProxy(object face, Guid referenceId, int faceIndex, string source)
    {
        try
        {
            var type=face.GetType();
            var domainMethod=type.GetMethod("Domain",new[]{typeof(int)});
            if(domainMethod is null)return null;
            var u=MidInterval(domainMethod.Invoke(face,new object[]{0}));
            var v=MidInterval(domainMethod.Invoke(face,new object[]{1}));

            // Repair10: BrepFace is a SurfaceProxy.  Its NormalAt() is not a stable definition of
            // the underlying natural surface direction across Rhino Dir operations: the proxy
            // parameterisation can change at the same time as OrientationIsReversed.  Resolve the
            // untrimmed base Surface explicitly, evaluate its natural normal at the corresponding
            // 3D point, and only then apply OrientationIsReversed.  This matches the documented
            // meaning of OrientationIsReversed: relation between the BrepFace and its underlying
            // natural Surface orientation.
            var proxyNormal=type.GetMethod("NormalAt",new[]{typeof(double),typeof(double)})?.Invoke(face,new object[]{u,v});
            var proxyX=proxyNormal is null?double.NaN:ReadCoordinate(proxyNormal,"X");
            var proxyY=proxyNormal is null?double.NaN:ReadCoordinate(proxyNormal,"Y");
            var proxyZ=proxyNormal is null?double.NaN:ReadCoordinate(proxyNormal,"Z");

            var natural=TryResolveUnderlyingNaturalNormal(face,u,v);
            var basis="UnderlyingSurface";
            double naturalX,naturalY,naturalZ;
            if(natural.HasValue)
            {
                naturalX=natural.Value.Nx;naturalY=natural.Value.Ny;naturalZ=natural.Value.Nz;
            }
            else
            {
                if(proxyNormal is null)return null;
                basis="BrepFaceProxyFallback";
                naturalX=proxyX;naturalY=proxyY;naturalZ=proxyZ;
            }

            var nx=naturalX;var ny=naturalY;var nz=naturalZ;
            var reversedValue=type.GetProperty("OrientationIsReversed",BindingFlags.Public|BindingFlags.Instance)?.GetValue(face);
            var reversed=reversedValue is bool b&&b;
            if(reversed){nx=-nx;ny=-ny;nz=-nz;}
            var len=Math.Sqrt(nx*nx+ny*ny+nz*nz);if(!(len>0.0))return null;
            nx/=len;ny/=len;nz/=len;

            var duplicate=type.GetMethod("DuplicateFace",new[]{typeof(bool)})?.Invoke(face,new object[]{false});
            if(duplicate is null)return null;
            var ampType=Type.GetType("Rhino.Geometry.AreaMassProperties, RhinoCommon",throwOnError:false);
            if(ampType is null)return null;
            var compute=ampType.GetMethods(BindingFlags.Public|BindingFlags.Static)
                .FirstOrDefault(x=>x.Name=="Compute"&&x.GetParameters().Length==1&&x.GetParameters()[0].ParameterType.IsAssignableFrom(duplicate.GetType()))
                ??ampType.GetMethods(BindingFlags.Public|BindingFlags.Static).FirstOrDefault(x=>x.Name=="Compute"&&x.GetParameters().Length==1);
            var amp=compute?.Invoke(null,new[]{duplicate});
            var area=Convert.ToDouble(amp?.GetType().GetProperty("Area")?.GetValue(amp)??0.0,CultureInfo.InvariantCulture);
            if(!(area>0.0)||!double.IsFinite(area))return null;

            var signature=EawFingerprint.Of(new{ReferenceId=referenceId,FaceIndex=faceIndex,Area=area,U=u,V=v,Basis=basis,FaceProxy=new[]{proxyX,proxyY,proxyZ},Natural=new[]{naturalX,naturalY,naturalZ},OrientationIsReversed=reversed,Signed=new[]{nx,ny,nz}});
            var trace=string.Create(CultureInfo.InvariantCulture,$"source={source}; basis={basis}; id={referenceId:D}; face={faceIndex}; reversed={reversed}; proxy=({proxyX:0.######},{proxyY:0.######},{proxyZ:0.######}); natural=({naturalX:0.######},{naturalY:0.######},{naturalZ:0.######}); signed=({nx:0.######},{ny:0.######},{nz:0.######})");
            return new EawLiveReferencedSurfaceProxy(area,nx,ny,nz,signature,trace,referenceId,faceIndex);
        }
        catch{return null;}
    }

    private static (double Nx,double Ny,double Nz)? TryResolveUnderlyingNaturalNormal(object face,double faceU,double faceV)
    {
        try
        {
            var faceType=face.GetType();
            var underlying=faceType.GetMethod("UnderlyingSurface",BindingFlags.Public|BindingFlags.Instance,binder:null,Type.EmptyTypes,modifiers:null)?.Invoke(face,null);
            if(underlying is null)return null;
            var underlyingType=underlying.GetType();

            double u=MidInterval(underlyingType.GetMethod("Domain",new[]{typeof(int)})?.Invoke(underlying,new object[]{0}));
            double v=MidInterval(underlyingType.GetMethod("Domain",new[]{typeof(int)})?.Invoke(underlying,new object[]{1}));

            // Preserve the representative spatial location of the BrepFace when possible.  This is
            // important for trimmed/curved PV faces whose underlying surface extends beyond trims.
            var point=faceType.GetMethod("PointAt",new[]{typeof(double),typeof(double)})?.Invoke(face,new object[]{faceU,faceV});
            if(point is not null)
            {
                var closest=underlyingType.GetMethods(BindingFlags.Public|BindingFlags.Instance)
                    .FirstOrDefault(m=>
                    {
                        if(!string.Equals(m.Name,"ClosestPoint",StringComparison.Ordinal))return false;
                        var ps=m.GetParameters();
                        return ps.Length==3
                            && ps[0].ParameterType.IsInstanceOfType(point)
                            && ps[1].ParameterType.IsByRef
                            && ps[2].ParameterType.IsByRef;
                    });
                if(closest is not null)
                {
                    var args=new object?[]{point,0.0,0.0};
                    var ok=closest.Invoke(underlying,args);
                    if(ok is bool success&&success)
                    {
                        u=Convert.ToDouble(args[1]??u,CultureInfo.InvariantCulture);
                        v=Convert.ToDouble(args[2]??v,CultureInfo.InvariantCulture);
                    }
                }
            }

            var normal=underlyingType.GetMethod("NormalAt",new[]{typeof(double),typeof(double)})?.Invoke(underlying,new object[]{u,v});
            if(normal is null)return null;
            var nx=ReadCoordinate(normal,"X");var ny=ReadCoordinate(normal,"Y");var nz=ReadCoordinate(normal,"Z");
            var len=Math.Sqrt(nx*nx+ny*ny+nz*nz);
            return len>0.0&&double.IsFinite(len)?(nx/len,ny/len,nz/len):null;
        }
        catch{return null;}
    }

    private static double MidInterval(object? interval)
    {
        if(interval is null)return 0.5;
        var t0=Convert.ToDouble(interval.GetType().GetProperty("T0")?.GetValue(interval)??0.0,CultureInfo.InvariantCulture);
        var t1=Convert.ToDouble(interval.GetType().GetProperty("T1")?.GetValue(interval)??1.0,CultureInfo.InvariantCulture);
        return 0.5*(t0+t1);
    }

    private static double ReadCoordinate(object vector,string name)=>
        Convert.ToDouble(vector.GetType().GetProperty(name)?.GetValue(vector)??0.0,CultureInfo.InvariantCulture);


    private static IEnumerable<object> ReadEnumerableProperty(object source, string propertyName)
    {
        object? value = null;
        try
        {
            value = source.GetType()
                .GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance)
                ?.GetValue(source);
        }
        catch { }
        if (value is not System.Collections.IEnumerable enumerable) yield break;
        foreach (var item in enumerable)
            if (item is not null)
                yield return item;
    }
}

public interface IEawZoneGeometryProxy
{
    double GrossFloorAreaDocumentUnitsSquared { get; }
    double VolumeDocumentUnitsCubed { get; }
    double BoundaryAreaDocumentUnitsSquared { get; }
    int ConditionedStoreys { get; }
    string GeometrySignature { get; }
}

public interface IEawSurfaceGeometryProxy
{
    double AreaDocumentUnitsSquared { get; }
    double NormalX { get; }
    double NormalY { get; }
    double NormalZ { get; }
    string GeometrySignature { get; }
}

public static class EawRhinoUnitContext
{
    private static double? _testScale;
    private static string? _testUnit;

    public static void SetTestOverride(double? scaleToMetres, string? unitName = null)
    {
        _testScale = scaleToMetres;
        _testUnit = unitName;
    }

    public static EawGeometryUnitContext Resolve()
    {
        if (_testScale.HasValue)
            return new EawGeometryUnitContext(_testUnit ?? "TestUnits", _testScale.Value, "TestOverride");

        try
        {
            var docType = Type.GetType("Rhino.RhinoDoc, RhinoCommon", throwOnError: false);
            var activeDoc = docType?.GetProperty("ActiveDoc", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            var unitValue = activeDoc?.GetType().GetProperty("ModelUnitSystem")?.GetValue(activeDoc)?.ToString() ?? "Meters";
            return new EawGeometryUnitContext(unitValue, Scale(unitValue), "RhinoDoc.ActiveDoc.ModelUnitSystem");
        }
        catch
        {
            return new EawGeometryUnitContext("Meters", 1.0, "FallbackMeters");
        }
    }

    private static double Scale(string unit) => unit.ToLowerInvariant() switch
    {
        "meters" or "meter" or "metres" or "metre" => 1.0,
        "millimeters" or "millimeter" or "millimetres" or "millimetre" => 0.001,
        "centimeters" or "centimeter" or "centimetres" or "centimetre" => 0.01,
        "decimeters" or "decimeter" => 0.1,
        "kilometers" or "kilometer" => 1000.0,
        "inches" or "inch" => 0.0254,
        "feet" or "foot" => 0.3048,
        "yards" or "yard" => 0.9144,
        _ => 1.0,
    };
}

public static class EawGeometryAdapter
{
    public static EawZoneGeometryDescriptor ResolveZone(IReadOnlyList<object> geometries)
    {
        if (geometries.Count == 0) throw new ArgumentException("At least one closed zone geometry is required.", nameof(geometries));
        var units = EawRhinoUnitContext.Resolve();
        var scale2 = units.LengthScaleToMetres * units.LengthScaleToMetres;
        var scale3 = scale2 * units.LengthScaleToMetres;
        double area = 0, volume = 0, floor = 0;
        var storeys = 0;
        var signatures = new List<string>();
        var methods = new List<string>();
        foreach (var source in geometries)
        {
            var obj = Unwrap(source);
            if (obj is IEawZoneGeometryProxy proxy)
            {
                floor += proxy.GrossFloorAreaDocumentUnitsSquared * scale2;
                volume += proxy.VolumeDocumentUnitsCubed * scale3;
                area += proxy.BoundaryAreaDocumentUnitsSquared * scale2;
                storeys += Math.Max(1, proxy.ConditionedStoreys);
                signatures.Add(proxy.GeometrySignature);
                methods.Add("DeclaredProxyMetrics");
                continue;
            }
            var metrics = ResolveRhinoBrepMetrics(obj, units.LengthScaleToMetres);
            floor += metrics.FloorAreaSquareMetres;
            volume += metrics.VolumeCubicMetres;
            area += metrics.BoundaryAreaSquareMetres;
            storeys += 1;
            signatures.Add(metrics.Signature);
            methods.Add("VolumeOverBoundingBoxHeight");
        }
        if (!(floor > 0) || !(volume > 0) || !(area > 0))
            throw new InvalidOperationException("Zone geometry must resolve to positive floor area, volume and closed-boundary area.");
        var signature = EawFingerprint.Of(signatures.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        return new EawZoneGeometryDescriptor(
            geometries.Count, floor, volume, area, Math.Max(1, storeys), signature,
            string.Join("+", methods.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal)),
            units);
    }

    public static EawSurfaceGeometryDescriptor ResolveSurface(object source)
    {
        var units = EawRhinoUnitContext.Resolve();
        var obj = Unwrap(source);
        double area, nx, ny, nz;
        string signature;
        if (obj is IEawSurfaceGeometryProxy proxy)
        {
            area = proxy.AreaDocumentUnitsSquared * units.LengthScaleToMetres * units.LengthScaleToMetres;
            nx = proxy.NormalX; ny = proxy.NormalY; nz = proxy.NormalZ;
            signature = proxy.GeometrySignature;
        }
        else
        {
            (area, nx, ny, nz, signature) = ResolveRhinoSurfaceMetrics(obj, units.LengthScaleToMetres);
        }
        if (!(area > 0) || !double.IsFinite(area)) throw new InvalidOperationException("Surface area must be positive and finite.");
        var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (!(length > 0)) throw new InvalidOperationException("Surface normal could not be resolved.");
        nx /= length; ny /= length; nz /= length;
        // Phase 7.23.11: the signed active-face normal is semantic PV geometry.  Never fold -Z to +Z.
        // A flipped face therefore changes both azimuth/tilt and the geometry fingerprint.
        var tilt = Math.Acos(Math.Clamp(nz, -1.0, 1.0)) * 180.0 / Math.PI;
        var azimuth = Math.Atan2(nx, ny) * 180.0 / Math.PI;
        if (azimuth < 0) azimuth += 360.0;
        var activeFaceSignature = EawFingerprint.Of(new { SourceGeometry = signature, ActiveNormal = new[] { nx, ny, nz } });
        var physicalRef = (obj as EawRawGrasshopperInput.EawLiveReferencedSurfaceProxy)?.PhysicalReferenceId;
        return new EawSurfaceGeometryDescriptor(area, azimuth, tilt, activeFaceSignature, units, nx, ny, nz, physicalRef);
    }

    private static object Unwrap(object source)
    {
        // Phase 7.23.11 Repair2: preserve Grasshopper geometric-goo orientation metadata.
        // GH_Surface wraps a single-face Rhino Brep; its BrepFace.OrientationIsReversed flag is
        // exactly the state changed by Rhino Dir/Flip.  ScriptVariable() may expose/cast the
        // underlying Surface and thereby discard that Brep-face reversal flag, so inspect the
        // goo Value first and keep the Brep/proxy representation whenever it is available.
        if (source is IGH_Goo)
        {
            var sourceType = source.GetType();
            // Phase 7.23.11 Repair4: GH_Surface.Face is the orientation-aware BrepFace.
            // Prefer it to Value so Grasshopper Flip Surface cannot be flattened to the
            // underlying natural Surface orientation before we read OrientationIsReversed.
            if (string.Equals(sourceType.Name, "GH_Surface", StringComparison.Ordinal))
            {
                object? face = null;
                try { face = sourceType.GetProperty("Face", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source); } catch { }
                if (face is not null && !ReferenceEquals(face, source))
                    return face;
            }

            var valueProperty = sourceType.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance);
            object? preserved = null;
            try { preserved = valueProperty?.GetValue(source); } catch { }
            if (preserved is not null && !ReferenceEquals(preserved, source))
                return preserved;
        }

        if (source is IGH_Goo goo && goo.ScriptVariable() is { } scripted) return scripted;
        var value = source.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
        return value ?? source;
    }

    private static (double FloorAreaSquareMetres, double VolumeCubicMetres, double BoundaryAreaSquareMetres, string Signature) ResolveRhinoBrepMetrics(object brep, double scale)
    {
        var type = brep.GetType();
        var volume = ComputeMassProperty("Rhino.Geometry.VolumeMassProperties, RhinoCommon", brep, "Volume");
        var area = ComputeMassProperty("Rhino.Geometry.AreaMassProperties, RhinoCommon", brep, "Area");
        var bbox = type.GetMethod("GetBoundingBox", new[] { typeof(bool) })?.Invoke(brep, new object[] { true });
        var min = bbox?.GetType().GetProperty("Min")?.GetValue(bbox);
        var max = bbox?.GetType().GetProperty("Max")?.GetValue(bbox);
        var minZ = Convert.ToDouble(min?.GetType().GetProperty("Z")?.GetValue(min) ?? 0.0, CultureInfo.InvariantCulture);
        var maxZ = Convert.ToDouble(max?.GetType().GetProperty("Z")?.GetValue(max) ?? 0.0, CultureInfo.InvariantCulture);
        var height = Math.Abs(maxZ - minZ);
        var floor = height > 1e-12 ? volume / height : 0.0;
        var scale2 = scale * scale;
        var scale3 = scale2 * scale;
        var signature = EawFingerprint.Of(new { type = type.FullName, floor, volume, area, minZ, maxZ });
        return (floor * scale2, volume * scale3, area * scale2, signature);
    }

    private static (double AreaSquareMetres, double Nx, double Ny, double Nz, string Signature) ResolveRhinoSurfaceMetrics(object surface, double scale)
    {
        var type = surface.GetType();
        var facesProperty = type.GetProperty("Faces", BindingFlags.Public | BindingFlags.Instance);
        var faces = facesProperty?.GetValue(surface);
        if (faces is not null)
        {
            var facesType = faces.GetType();
            var count = Convert.ToInt32(facesType.GetProperty("Count")?.GetValue(faces) ?? 0, CultureInfo.InvariantCulture);
            var item = facesType.GetProperty("Item", new[] { typeof(int) });
            if (count > 0 && item is not null)
            {
                // Zone Generator exposes surface elements as Breps. The former adapter calculated
                // their area successfully and then called Surface.Domain/NormalAt on the Brep,
                // which made every PV-surface connection fail. Resolve each BrepFace explicitly
                // and area-weight its representative normal instead.
                double totalDocumentArea = 0.0;
                double wx = 0.0, wy = 0.0, wz = 0.0;
                var faceSignatures = new List<object>();
                for (var i = 0; i < count; i++)
                {
                    var face = item.GetValue(faces, new object[] { i });
                    if (face is null) continue;
                    var duplicate = face.GetType().GetMethod("DuplicateFace", new[] { typeof(bool) })?.Invoke(face, new object[] { false });
                    if (duplicate is null) continue;
                    var faceArea = ComputeMassProperty("Rhino.Geometry.AreaMassProperties, RhinoCommon", duplicate, "Area");
                    if (!(faceArea > 0.0) || !double.IsFinite(faceArea)) continue;
                    var (nx, ny, nz, u, v) = ResolveRepresentativeNormal(face);
                    var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (!(length > 0.0)) continue;
                    nx /= length; ny /= length; nz /= length;
                    totalDocumentArea += faceArea;
                    wx += faceArea * nx; wy += faceArea * ny; wz += faceArea * nz;
                    faceSignatures.Add(new { i, faceArea, nx, ny, nz, u, v });
                }
                if (!(totalDocumentArea > 0.0))
                    throw new InvalidOperationException("Brep surface contains no measurable faces.");
                var weightedLength = Math.Sqrt(wx * wx + wy * wy + wz * wz);
                if (!(weightedLength > 0.0))
                    throw new InvalidOperationException("Brep surface area-weighted normal could not be resolved.");
                var signature = EawFingerprint.Of(new { type = type.FullName, faces = faceSignatures });
                return (totalDocumentArea * scale * scale, wx / weightedLength, wy / weightedLength, wz / weightedLength, signature);
            }
        }

        var area = ComputeMassProperty("Rhino.Geometry.AreaMassProperties, RhinoCommon", surface, "Area") * scale * scale;
        var normalMetrics = ResolveRepresentativeNormal(surface);
        var signatureSurface = EawFingerprint.Of(new
        {
            type = type.FullName,
            area,
            nx = normalMetrics.Nx,
            ny = normalMetrics.Ny,
            nz = normalMetrics.Nz,
            normalMetrics.U,
            normalMetrics.V
        });
        return (area, normalMetrics.Nx, normalMetrics.Ny, normalMetrics.Nz, signatureSurface);
    }

    private static (double Nx, double Ny, double Nz, double U, double V) ResolveRepresentativeNormal(object surfaceOrFace)
    {
        var type = surfaceOrFace.GetType();
        var domainMethod = type.GetMethod("Domain", new[] { typeof(int) });
        if (domainMethod is null)
            throw new InvalidOperationException($"{type.FullName}.Domain(direction) is unavailable.");
        var domain0 = domainMethod.Invoke(surfaceOrFace, new object[] { 0 });
        var domain1 = domainMethod.Invoke(surfaceOrFace, new object[] { 1 });
        var u = Mid(domain0); var v = Mid(domain1);

        // Repair10: when this object is a BrepFace, evaluate the base Surface rather than the
        // BrepFace SurfaceProxy. Rhino Dir/Flip can alter the proxy parameterisation while also
        // toggling OrientationIsReversed. Applying that flag to proxy.NormalAt() can therefore
        // cancel the user-visible normal flip. The underlying Surface plus the reversal flag is
        // the stable representation of the face's active direction.
        object? normal = null;
        var underlying = type.GetMethod("UnderlyingSurface", BindingFlags.Public | BindingFlags.Instance, binder: null, Type.EmptyTypes, modifiers: null)?.Invoke(surfaceOrFace, null);
        if (underlying is not null)
        {
            var underlyingType = underlying.GetType();
            var uu = Mid(underlyingType.GetMethod("Domain", new[] { typeof(int) })?.Invoke(underlying, new object[] { 0 }));
            var vv = Mid(underlyingType.GetMethod("Domain", new[] { typeof(int) })?.Invoke(underlying, new object[] { 1 }));

            var point = type.GetMethod("PointAt", new[] { typeof(double), typeof(double) })?.Invoke(surfaceOrFace, new object[] { u, v });
            if (point is not null)
            {
                var closest = underlyingType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .FirstOrDefault(m =>
                    {
                        if (!string.Equals(m.Name, "ClosestPoint", StringComparison.Ordinal)) return false;
                        var ps = m.GetParameters();
                        return ps.Length == 3
                            && ps[0].ParameterType.IsInstanceOfType(point)
                            && ps[1].ParameterType.IsByRef
                            && ps[2].ParameterType.IsByRef;
                    });
                if (closest is not null)
                {
                    var args = new object?[] { point, 0.0, 0.0 };
                    var ok = closest.Invoke(underlying, args);
                    if (ok is bool success && success)
                    {
                        uu = Convert.ToDouble(args[1] ?? uu, CultureInfo.InvariantCulture);
                        vv = Convert.ToDouble(args[2] ?? vv, CultureInfo.InvariantCulture);
                    }
                }
            }
            normal = underlyingType.GetMethod("NormalAt", new[] { typeof(double), typeof(double) })?.Invoke(underlying, new object[] { uu, vv });
        }

        normal ??= type.GetMethod("NormalAt", new[] { typeof(double), typeof(double) })?.Invoke(surfaceOrFace, new object[] { u, v });
        if (normal is null)
            throw new InvalidOperationException($"{type.FullName}.NormalAt(u,v) is unavailable.");
        var nx = Coordinate(normal, "X"); var ny = Coordinate(normal, "Y"); var nz = Coordinate(normal, "Z");
        var reversedValue = type.GetProperty("OrientationIsReversed", BindingFlags.Public | BindingFlags.Instance)?.GetValue(surfaceOrFace);
        if (reversedValue is bool reversed && reversed) { nx = -nx; ny = -ny; nz = -nz; }
        return (nx, ny, nz, u, v);
    }

    private static double ComputeMassProperty(string typeName, object geometry, string property)
    {
        var t = Type.GetType(typeName, throwOnError: false) ?? throw new InvalidOperationException($"{typeName} is unavailable.");
        var compute = t.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(x => x.Name == "Compute" && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType.IsAssignableFrom(geometry.GetType()))
            ?? t.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(x => x.Name == "Compute" && x.GetParameters().Length == 1)
            ?? throw new InvalidOperationException($"{typeName}.Compute is unavailable.");
        var result = compute.Invoke(null, new[] { geometry }) ?? throw new InvalidOperationException($"{typeName}.Compute returned null.");
        return Convert.ToDouble(result.GetType().GetProperty(property)?.GetValue(result) ?? 0.0, CultureInfo.InvariantCulture);
    }

    private static double Mid(object? interval)
    {
        if (interval is null) return 0.5;
        var t0 = Convert.ToDouble(interval.GetType().GetProperty("T0")?.GetValue(interval) ?? 0.0, CultureInfo.InvariantCulture);
        var t1 = Convert.ToDouble(interval.GetType().GetProperty("T1")?.GetValue(interval) ?? 1.0, CultureInfo.InvariantCulture);
        return 0.5 * (t0 + t1);
    }

    private static double Coordinate(object vector, string name) =>
        Convert.ToDouble(vector.GetType().GetProperty(name)?.GetValue(vector) ?? 0.0, CultureInfo.InvariantCulture);
}
