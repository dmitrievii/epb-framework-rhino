using Grasshopper.Kernel;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Phase 7.22 Stage-D canonical photovoltaic authoring component.
/// H 5056-1 Table 52 owns default module efficiency, Table 53 owns the installation
/// system-performance factor, and Eq.(204) owns the area/peak-power relation.
/// </summary>
public sealed class PhotovoltaicComponent : GH_Component
{
    private sealed record ModuleRow(string Id, string Label, double Eta);
    private sealed record InstallationRow(string Id, string Label, double Factor, string FactorSource = "ÖNORM H 5056-1:2025 Table 53");

    private static readonly ModuleRow[] Modules =
    {
        new("MONOCRYSTALLINE_SILICON", "Monocrystalline silicon", 0.150),
        new("MULTICRYSTALLINE_SILICON", "Multicrystalline silicon", 0.120),
        new("AMORPHOUS_SILICON_THIN_FILM", "Amorphous silicon thin-film", 0.040),
        new("OTHER_THIN_FILM", "Other thin-film", 0.035),
        new("CIGS_THIN_FILM", "CIGS thin-film", 0.105),
        new("CDTE_THIN_FILM", "CdTe thin-film", 0.095),
    };

    private static readonly InstallationRow[] Installations =
    {
        new("UNVENTILATED_BUILDING_ENVELOPE", "Unventilated · building envelope", 0.76),
        new("INTEGRATED", "Integrated", 0.76),
        new("MODERATELY_VENTILATED_LT_0_5M", "Moderately ventilated < 0.5 m", 0.80),
        new("ROOF_MOUNTED", "Roof-mounted", 0.80),
        new("STRONGLY_VENTILATED", "Strongly ventilated", 0.82),
        new("SUCTION_VENTILATED", "Suction ventilated", 0.82),
        new("FREE_STANDING", "Free-standing · H 5056 (fPVA = 0.82)", 0.82),
        new("REAR_FREE_EN15316_METHOD6", "Rear surface free · EN 15316-4-3 Method 6 (fperf = 1.00)", 1.00, "EN 15316-4-3:2017 §6.2.4.7.2 Method 6"),
    };

#if !GRASSHOPPER_STUBS
    private string _lastReferencedOrientationToken = string.Empty;
    private bool _rhinoCommandWatcherAttached;
#endif

    public PhotovoltaicComponent() : base(
        "Photovoltaic", "PV",
        "Stage-D physical PV authoring. Geometry or numeric area owns the module plane. Installation explicitly selects either an ÖNORM H 5056-1 Table 53 performance factor or the EN 15316-4-3 Method 6 rear-free factor fperf=1.00; this choice is never inferred. Optional declared peak power overrides Eq.(204) without changing legal SolG/Komp/Opt classification.",
        "EAW", "05 Renewables") { }

    public override Guid ComponentGuid => new("646e42bd-8b8e-5b14-80e0-cd15a17e9a32");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("PV Surfaces", "PV Surfaces", "Actual PV module surface geometry. Area, tilt and azimuth are derived from geometry. Use either surfaces or numeric area.", GH_ParamAccess.list);
        p.AddNumberParameter("PV Area", "PV Area", "Active PV module area [m²]. Use only when geometry is absent.", GH_ParamAccess.item);
        p.AddTextParameter("Module Type", "Module", "H 5056-1 Table 52 module family.", GH_ParamAccess.item);
        p.AddTextParameter("Installation", "Installation", "Explicit PV performance choice: ÖNORM H 5056-1 Table 53 (including free-standing fPVA=0.82) OR EN 15316-4-3 Method 6 rear-free fperf=1.00. The two are distinct choices; no automatic switching.", GH_ParamAccess.item);
        p.AddNumberParameter("Tilt", "Tilt", "Manual module tilt from horizontal [°], required for numeric-area authoring.", GH_ParamAccess.item);
        p.AddNumberParameter("Azimuth", "Azimuth", "Manual geographical azimuth [°], North=0, East=90, South=180, West=270; required for numeric-area authoring.", GH_ParamAccess.item);
        p.AddNumberParameter("Peak Power Override", "Ppeak", "Optional declared total peak power [kWp]. If absent, Eq.(204) is inverted using the selected Table-52 efficiency and Iref=1 kW/m².", GH_ParamAccess.item);
        for (var i = 0; i < 7; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Photovoltaic", "Photovoltaic", "Canonical typed PV subsystem.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Source provenance and authoring diagnostics.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Module Type",
            Modules.Select((x, i) => V(x.Label, x.Id, i == 0)).ToArray());
        EawCanvasControlFactory.ScheduleValueList(document, this, 3, "Installation",
            Installations.Select((x, i) => V(x.Label, x.Id, i == 3)).ToArray());
        // Existing Grasshopper definitions retain their selected installation; only the missing
        // Method-6 choice is added to an existing Installation Value List.
        EawCanvasControlFactory.ScheduleAppendValueListItems(document, this, 3, "Installation", new[]
        {
            V(Installations[^1].Label, Installations[^1].Id)
        });
#if !GRASSHOPPER_STUBS
        AttachRhinoOrientationWatcher();
#endif
    }

#if !GRASSHOPPER_STUBS
    public override void RemovedFromDocument(GH_Document document)
    {
        DetachRhinoOrientationWatcher();
        base.RemovedFromDocument(document);
    }

    private void AttachRhinoOrientationWatcher()
    {
        if (_rhinoCommandWatcherAttached) return;
        Rhino.Commands.Command.EndCommand += OnRhinoCommandEnded;
        _rhinoCommandWatcherAttached = true;
        _lastReferencedOrientationToken = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
    }

    private void DetachRhinoOrientationWatcher()
    {
        if (!_rhinoCommandWatcherAttached) return;
        Rhino.Commands.Command.EndCommand -= OnRhinoCommandEnded;
        _rhinoCommandWatcherAttached = false;
    }

    private void OnRhinoCommandEnded(object? sender, Rhino.Commands.CommandEventArgs e)
    {
        var current = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
        if (string.Equals(current, _lastReferencedOrientationToken, StringComparison.Ordinal)) return;

        _lastReferencedOrientationToken = current;
        var ghDocument = OnPingDocument();
        if (ghDocument is null) return;

        // Dir/Flip can change only BrepFace orientation. Grasshopper may not consider that a normal
        // geometry change, so explicitly invalidate this component after the Rhino command finishes.
        ghDocument.ScheduleSolution(1, _ => ExpireSolution(false));
    }
#endif

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        var volatileRead = EawRawGrasshopperInput.ReadVolatileObjectsDetailed(Params.Input[0]);
        var volatileSurfaces = volatileRead.Values;
        var fallbackSurfaces = EawDataAccess.ObjectList(da, 0);
        var rawSurfaces = volatileSurfaces.Count > 0 ? volatileSurfaces : fallbackSurfaces;
        if (volatileSurfaces.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.PhotovoltaicRawGeometryRead,
                $"PV geometry is read from raw Grasshopper volatile data ({volatileSurfaces.Count} item(s)) before IGH_DataAccess object casting, preserving GH_Surface/GH_Brep active-face orientation."));
        if (volatileRead.LiveReferencedGeometryCount > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.PhotovoltaicLiveGeometryReloaded,
                $"Reloaded {volatileRead.LiveReferencedGeometryCount} referenced PV geometry item(s) from RhinoDoc by ReferenceID during this Grasshopper solution. Referenced GH_Surface items are snapshotted from live ObjRef.Face() while the ObjRef is alive (parent-Brep face lookup is compatibility fallback only); UnderlyingSurface().NormalAt plus OrientationIsReversed is preserved in an immutable PV geometry proxy before any Grasshopper cast or ObjRef disposal."));
        foreach(var proxy in volatileSurfaces.OfType<EawRawGrasshopperInput.EawLiveReferencedSurfaceProxy>())
        {
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicLiveOrientation,$"Live Rhino face orientation: {proxy.OrientationTrace}."));
            if(proxy.OrientationTrace.Contains("ObjRef.Brep/FacesFallback",StringComparison.Ordinal))
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.PhotovoltaicLiveFaceFallback,"Rhino live-face resolution fell back from ObjRef.Face() to ObjRef.Brep().Faces. Dir/Flip acceptance is not considered closed on this fallback path; reconnect/re-reference the Rhino Surface and inspect PV-108."));
            if(proxy.OrientationTrace.Contains("basis=BrepFaceProxyFallback",StringComparison.Ordinal))
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.PhotovoltaicSurfaceNormalFallback,"Rhino live-face orientation could not evaluate BrepFace.UnderlyingSurface(); PV fell back to BrepFace proxy NormalAt(). Dir/Flip acceptance is not considered closed on this fallback path."));
        }
#if !GRASSHOPPER_STUBS
        var referencedOrientationToken = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
        _lastReferencedOrientationToken = referencedOrientationToken;
        if (!string.IsNullOrWhiteSpace(referencedOrientationToken))
            diagnostics.Add(EawDiagnosticsFactory.Info(
                DiagnosticCodes.PhotovoltaicOrientationRefresh,
                $"Rhino command-end orientation watcher is active for referenced PV geometry; live orientation token={referencedOrientationToken[..Math.Min(16, referencedOrientationToken.Length)]}. The token is computed from the same immutable active-normal snapshot used by PV; Dir/Flip must change it when Rhino changes the document-face direction. PV-108 reports both BrepFace proxy and underlying-surface normals so compensating proxy parameterisation changes are visible."));
#endif
        if (volatileRead.UnresolvedReferencedGeometryCount > 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.PhotovoltaicReferenceUnresolved,
                $"{volatileRead.UnresolvedReferencedGeometryCount} referenced PV geometry item(s) could not be refreshed from RhinoDoc; cached Grasshopper geometry is being used and Rhino Dir/Flip may not be observable until the reference is refreshed."));
        // Repair5: DataAccess is queried as a fallback candidate on every solve. A non-empty
        // fallback list therefore does not mean fallback was actually used. Report PV-013 only
        // if the raw volatile path produced no geometry; otherwise PV-105/PV-106 are authoritative.
        if (volatileSurfaces.Count == 0 && fallbackSurfaces.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Warning(
                DiagnosticCodes.PhotovoltaicGeometryFallback,
                "PV geometry fell back to IGH_DataAccess object casting because raw Grasshopper volatile geometry was unavailable. If Dir/Flip does not alter EAW-STAGED-PV-104 active normal, reconnect the geometry through a Surface/Brep parameter so the original GH goo can be preserved."));
        var areaInput = EawDataAccess.NullableNumber(da, 1);
        var moduleToken = EawDataAccess.Text(da, 2) ?? Modules[0].Id;
        var installationToken = EawDataAccess.Text(da, 3) ?? Installations[3].Id;
        var tilt = EawDataAccess.NullableNumber(da, 4);
        var azimuth = EawDataAccess.NullableNumber(da, 5);
        var peakOverride = EawDataAccess.NullableNumber(da, 6);

        var module = Modules.FirstOrDefault(x => SameToken(x.Id, moduleToken));
        var installation = Installations.FirstOrDefault(x => SameToken(x.Id, installationToken));
        if (module is null) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicModuleUnknown, $"Unknown Module Type '{moduleToken}'."));
        if (installation is null) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicInstallationUnknown, $"Unknown Installation '{installationToken}'."));
        if (areaInput.HasValue && (!double.IsFinite(areaInput.Value) || areaInput.Value < 0.0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicAreaInvalid, "PV Area must be finite and >= 0 m²."));
        if (peakOverride.HasValue && (!double.IsFinite(peakOverride.Value) || peakOverride.Value <= 0.0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicPeakPowerInvalid, "Peak Power Override must be finite and > 0 kWp."));

        var hasGeometry = rawSurfaces.Count > 0;
        var hasArea = areaInput.GetValueOrDefault() > 1e-12;
        if (hasGeometry && hasArea)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicGeometryAreaConflict, "Use either PV Surfaces or PV Area, not both."));

        IReadOnlyList<EawSurfaceGeometryDescriptor> surfaces;
        if (hasGeometry)
        {
            var list = new List<EawSurfaceGeometryDescriptor>();
            foreach (var raw in rawSurfaces)
            {
                try { list.Add(EawGeometryAdapter.ResolveSurface(raw)); }
                catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicSurfaceUnresolved, $"PV surface could not be resolved: {ex.Message}")); }
            }
            surfaces = list;
            if (tilt.HasValue || azimuth.HasValue)
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicGeometryOwnsOrientation, "Manual Tilt/Azimuth are ignored because PV geometry is connected; geometry owns orientation."));
        }
        else if (hasArea)
        {
            if (!tilt.HasValue || !double.IsFinite(tilt.Value) || tilt.Value is < 0.0 or > 180.0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicTiltInvalid, "Numeric-area PV requires finite Tilt within 0..180°."));
            if (!azimuth.HasValue || !double.IsFinite(azimuth.Value))
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicAzimuthInvalid, "Numeric-area PV requires finite Azimuth."));
            var t = tilt.GetValueOrDefault();
            var a = NormalizeAzimuth(azimuth.GetValueOrDefault());
            surfaces = new[]
            {
                new EawSurfaceGeometryDescriptor(
                    areaInput!.Value, a, t,
                    $"STAGED_PV_AREA_{areaInput.Value:G17}_T{t:G17}_A{a:G17}",
                    new EawGeometryUnitContext("m", 1.0, "Stage D explicit numeric PV area/orientation"))
            };
        }
        else
        {
            var disabled = new EawPhotovoltaicSystem("PV not installed", EawFingerprint.Of(new { FingerprintRenewableDisabledStatus = "PV_NOT_INSTALLED" }), false);
            da.SetData(0, new EawPhotovoltaicSystemGoo(disabled));
            da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Photovoltaic", new[]
            {
                EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicNotInstalled, "Photovoltaic is NOT INSTALLED because neither geometry nor positive area is supplied.")
            })));
            return;
        }

        if (surfaces.Count == 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicNoValidSurface, "No valid PV surface could be resolved."));

        if (hasGeometry && surfaces.Count > 0)
        {
            foreach (var (surface, index) in surfaces.Select((surface, index) => (surface, index)))
            {
                diagnostics.Add(EawDiagnosticsFactory.Info(
                    DiagnosticCodes.PhotovoltaicSurfaceOrientation,
                    $"Surface {index + 1}: tilt={surface.TiltDegrees:0.###}°, azimuth={surface.AzimuthDegrees:0.###}°, active normal=({surface.ActiveNormalX?.ToString("0.######") ?? "?"}, {surface.ActiveNormalY?.ToString("0.######") ?? "?"}, {surface.ActiveNormalZ?.ToString("0.######") ?? "?"}), direction={surface.ActiveFaceDirection}."));

                if (surface.TiltDegrees > 90.0 + 1e-9 || surface.ActiveNormalZ is < -1e-9)
                    diagnostics.Add(EawDiagnosticsFactory.Error(
                        DiagnosticCodes.PhotovoltaicDownwardSurface,
                        $"Surface {index + 1} active face points downward (tilt={surface.TiltDegrees:0.###}°, normalZ={surface.ActiveNormalZ?.ToString("0.######") ?? "unknown"}). Use Rhino Dir → Flip or Grasshopper Flip Surface to reverse the active face; the calculation will not silently fold it upward."));
            }
        }

        var totalArea = surfaces.Sum(x => x.AreaSquareMetres);
        if (!double.IsFinite(totalArea) || totalArea <= 0.0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicActiveAreaInvalid, "Resolved active PV area must be finite and > 0 m²."));

        var defaultEta = module?.Eta ?? 0.0;
        var effectiveEta = defaultEta;
        var totalPeak = totalArea > 0.0 ? totalArea * defaultEta : 0.0; // Eq.(204), Iref = 1 kW/m²
        var peakOwner = "H5056_TABLE52_EQ204_DEFAULT";
        if (peakOverride.HasValue && totalArea > 0.0)
        {
            totalPeak = peakOverride.Value;
            effectiveEta = totalPeak / totalArea; // Iref = 1 kW/m²
            peakOwner = "DECLARED_PEAK_POWER_EQ204";
            if (!double.IsFinite(effectiveEta) || effectiveEta is <= 0.0 or > 1.0)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.PhotovoltaicEfficiencyInvalid, "Declared peak power and active area imply ηPVM outside (0,1] via Eq.(204)."));
            else
                diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicPeakPowerOverride, $"Declared peak power overrides the Table-52 default for Eq.(204): PPK={totalPeak:0.###} kWp, implied ηPVM={effectiveEta:0.###}."));
        }

        var factor = installation?.Factor ?? 0.0;
        var invalid = diagnostics.Any(IsError) || module is null || installation is null;
        var zeroLegalPartition = new H5056PhotovoltaicPeakPowerPartition(0.0, 0.0, 0.0);
        var factorSource = installation?.FactorSource ?? "UNRESOLVED";
        var sourceNote = $"Stage D physical PV; ÖNORM H 5056-1:2025-10 Eq.(204)/Table 52 module={module?.Id ?? moduleToken}, ηPVM={effectiveEta:G17}; performance choice={installation?.Id ?? installationToken}, factor={factor:G17}, provenance={factorSource}; peak owner={peakOwner}. EN Method 6 rear-free fperf=1.00 is explicit engineering selection, not an automatic H5056 default. Legal SolG/Komp/Opt partition is not inferred.";
        var data = new EawPhotovoltaicData(
            surfaces,
            installation?.Id ?? installationToken,
            totalArea,
            zeroLegalPartition,
            !invalid,
            sourceNote,
            totalPeak,
            effectiveEta,
            factor,
            module?.Id ?? moduleToken,
            true);
        var value = new EawPhotovoltaicSystem(
            $"PV {module?.Label ?? moduleToken}; {installation?.Label ?? installationToken}; A={totalArea:0.###} m²; Ppeak={totalPeak:0.###} kWp",
            EawFingerprint.Of(data), invalid) { Data = data };

        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicResolved, $"Resolved PV: A={totalArea:0.###} m²; Ppeak={totalPeak:0.###} kWp; performance factor={factor:0.###}; source={factorSource}; surfaces={surfaces.Count}."));
        if (installation?.Id == "REAR_FREE_EN15316_METHOD6")
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicRearFreePerformanceFactor,
                "Explicit EN 15316-4-3 Method 6 rear-free PV fperf=1.00 selected. This differs from the ÖNORM H 5056 Table-53 free-standing default of 0.82; the choice is preserved without automatic override."));
        if (surfaces.Count > 1 && peakOverride.HasValue)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.PhotovoltaicPeakPowerAllocated, "One homogeneous PV component with declared total peak power is allocated across differently oriented surfaces in proportion to active module area; the declared total PPK is conserved."));

        da.SetData(0, new EawPhotovoltaicSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Photovoltaic", diagnostics)));
        if (invalid) AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Photovoltaic is fail-closed. Inspect Diagnostics.");
    }

    private static bool SameToken(string a, string b) => Normalize(a) == Normalize(b);
    private static string Normalize(string? s) => new((s ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static double NormalizeAzimuth(double value) { var a = value % 360.0; return a < 0 ? a + 360.0 : a; }
    private static bool IsError(EawDiagnosticEntry x) => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);
    private static EawValueListItemSpec V(string label, string token, bool selected = false) => new(label, $"\"{token}\"", selected);
}

/// <summary>
/// Phase 7.22 Stage-D canonical solar-thermal authoring component.
/// The product catalogue is source-backed by H 5056-1 Table 50.  This authoring component
/// deliberately does not pretend that every Table-50 product is already executable through the
/// existing H 5056-2 Table-49 validation topology.
/// </summary>
public sealed class SolarThermalComponent : GH_Component
{
    private sealed record CollectorRow(string Id, string Label, double Eta0, double A1);
    private static readonly CollectorRow[] Collectors =
    {
        new("SIMPLE", "Simple", 0.80, 4.1),
        new("HIGH_SELECTIVE", "High-selective", 0.80, 3.5),
        new("VACUUM_TUBE", "Vacuum tube", 0.77, 1.9),
    };

#if !GRASSHOPPER_STUBS
    private string _lastReferencedOrientationToken = string.Empty;
    private bool _rhinoCommandWatcherAttached;
#endif

    public SolarThermalComponent() : base(
        "Solar Thermal", "Solar Thermal",
        "Stage-D solar-thermal authoring. Collector defaults are taken from ÖNORM H 5056-1 Table 50. Served service belongs to the solar subsystem itself; no Heating input is exposed. Unsupported H 5056 execution combinations fail closed instead of being converted to the Table-49 validation fixture.",
        "EAW", "05 Renewables") { }

    public override Guid ComponentGuid => new("2300ca7b-9c52-5cb0-8932-0ef18bf9fc3b");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Collector Surfaces", "Collectors", "Actual collector surfaces. Area, tilt and azimuth are derived from geometry.", GH_ParamAccess.list);
        p.AddTextParameter("Collector Type", "Collector Type", "H 5056-1 Table 50 collector family.", GH_ParamAccess.item);
        p.AddTextParameter("Served Service", "Service", "Collector priority: DHW_ONLY, DHW_FIRST_HEATING_SURPLUS, HEATING_ONLY or HEATING_FIRST_DHW_SURPLUS. Legacy COMBINED is accepted as the heating-first validation route.", GH_ParamAccess.item);
        p.AddNumberParameter("Horizon Angle", "Horizon", "Terrain/horizon angle [°].", GH_ParamAccess.item);
        p.AddNumberParameter("Pipe Length", "Pipe Length", "Optional declared collector-circuit pipe length [m].", GH_ParamAccess.item);
        p.AddTextParameter("Served Zone ID", "Zone ID", "Optional explicit single zone served by this solar-thermal installation. Required when multiple Heating/DHW zone definitions or mixed regulatory use would otherwise make owner ambiguous. Solar thermal remains a standalone GH component; no collector area is duplicated.", GH_ParamAccess.item);
        p.AddGenericParameter("DHW Charging Loop", "DHW Loop", "Optional typed solar DHW circuit and connected cylinder declaration.", GH_ParamAccess.item);
        for (var i = 0; i < 7; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Solar Thermal", "Solar Thermal", "Canonical typed solar-thermal subsystem.", GH_ParamAccess.item);
        p.AddGenericParameter("Diagnostics", "Diagnostics", "Source provenance and H 5056 execution-capability diagnostics.", GH_ParamAccess.item);
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Collector Type",
            Collectors.Select((x, i) => V(x.Label, x.Id, i == 2)).ToArray());
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Served Service", new[]
        {
            V("DHW only", "DHW_ONLY"),
            V("DHW first → heating surplus", "DHW_FIRST_HEATING_SURPLUS"),
            V("Space heating only", "HEATING_ONLY"),
            V("Heating first → DHW surplus", "HEATING_FIRST_DHW_SURPLUS", true),
        });
#if !GRASSHOPPER_STUBS
        AttachRhinoOrientationWatcher();
#endif
    }

#if !GRASSHOPPER_STUBS
    public override void RemovedFromDocument(GH_Document document)
    {
        DetachRhinoOrientationWatcher();
        base.RemovedFromDocument(document);
    }

    private void AttachRhinoOrientationWatcher()
    {
        if (_rhinoCommandWatcherAttached) return;
        Rhino.Commands.Command.EndCommand += OnRhinoCommandEnded;
        _rhinoCommandWatcherAttached = true;
        _lastReferencedOrientationToken = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
    }

    private void DetachRhinoOrientationWatcher()
    {
        if (!_rhinoCommandWatcherAttached) return;
        Rhino.Commands.Command.EndCommand -= OnRhinoCommandEnded;
        _rhinoCommandWatcherAttached = false;
    }

    private void OnRhinoCommandEnded(object? sender, Rhino.Commands.CommandEventArgs e)
    {
        var current = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
        if (string.Equals(current, _lastReferencedOrientationToken, StringComparison.Ordinal)) return;
        _lastReferencedOrientationToken = current;
        var ghDocument = OnPingDocument();
        if (ghDocument is null) return;
        ghDocument.ScheduleSolution(1, _ => ExpireSolution(false));
    }
#endif

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var diagnostics = new List<EawDiagnosticEntry>();
        // The same geometry resolver used by PV is authoritative for collectors.
        // Rhino Dir/Flip can change active BrepFace orientation without invalidating
        // Grasshopper's cached geometry. Resolve immutable live-face snapshots first.
        var volatileRead = EawRawGrasshopperInput.ReadVolatileObjectsDetailed(Params.Input[0]);
        var fallback = EawDataAccess.ObjectList(da, 0);
        var raw = volatileRead.Values.Count > 0 ? volatileRead.Values : fallback;
        if (volatileRead.Values.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalVolatileGeometryResolved,
                $"Collector geometry resolved from {volatileRead.Values.Count} raw Grasshopper volatile item(s), preserving active-face orientation."));
        if (volatileRead.LiveReferencedGeometryCount > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalLiveGeometryRefreshed,
                $"{volatileRead.LiveReferencedGeometryCount} referenced collector surface(s) reloaded from live Rhino document and snapshotted before ObjRef disposal."));
        foreach (var proxy in volatileRead.Values.OfType<EawRawGrasshopperInput.EawLiveReferencedSurfaceProxy>())
        {
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalLiveOrientation, $"Collector live-face orientation: {proxy.OrientationTrace}."));
            if (proxy.OrientationTrace.Contains("ObjRef.Brep/FacesFallback", StringComparison.Ordinal) ||
                proxy.OrientationTrace.Contains("basis=BrepFaceProxyFallback", StringComparison.Ordinal))
                diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.SolarThermalLiveFaceFallback,
                    "Collector face resolution used a Rhino compatibility fallback; Dir/Flip is not validated on this reference path."));
        }
#if !GRASSHOPPER_STUBS
        _lastReferencedOrientationToken = EawRawGrasshopperInput.ComputeReferencedOrientationToken(Params.Input[0]);
        if (!string.IsNullOrWhiteSpace(_lastReferencedOrientationToken))
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalOrientationInvalidation,
                $"Live Rhino command-end orientation invalidation is active; token={_lastReferencedOrientationToken[..Math.Min(16, _lastReferencedOrientationToken.Length)]}."));
#endif
        if (volatileRead.UnresolvedReferencedGeometryCount > 0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalReferencedGeometryUnresolved,
                $"{volatileRead.UnresolvedReferencedGeometryCount} referenced collector surface(s) could not be refreshed from RhinoDoc. Cached geometry is not accepted for normative solar thermal calculations."));
        if (volatileRead.Values.Count == 0 && fallback.Count > 0)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalGeometryFallback,
                "Collector geometry uses DataAccess fallback; if the input is Rhino-referenced, connect it through a Surface/Brep parameter for live Dir/Flip updates."));
        var collectorToken = EawDataAccess.Text(da, 1) ?? "VACUUM_TUBE";
        var serviceToken = EawDataAccess.Text(da, 2) ?? "HEATING_FIRST_DHW_SURPLUS";
        var horizon = EawDataAccess.NullableNumber(da, 3) ?? 0.0;
        var pipe = EawDataAccess.NullableNumber(da, 4);
        var servedZoneId = EawDataAccess.Text(da, 5)?.Trim();
        if (string.IsNullOrWhiteSpace(servedZoneId)) servedZoneId = null;

        if (raw.Count == 0)
        {
            var disabled = new EawSolarThermalSystem("Solar thermal not installed", EawFingerprint.Of(new { FingerprintRenewableDisabledStatus = "SOLAR_THERMAL_NOT_INSTALLED" }), false);
            da.SetData(0, new EawSolarThermalSystemGoo(disabled));
            da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Solar Thermal", new[]
            {
                EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalNotInstalled, "Solar Thermal is NOT INSTALLED because no collector surface is supplied.")
            })));
            return;
        }

        var collector = Collectors.FirstOrDefault(x => Normalize(x.Id) == Normalize(collectorToken));
        if (collector is null) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalCollectorUnknown, $"Unknown Collector Type '{collectorToken}'."));
        var service = NormalizeService(serviceToken);
        if (service is null) diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalServiceUnknown, $"Unknown Served Service '{serviceToken}'."));
        if (!double.IsFinite(horizon) || horizon is < 0.0 or > 90.0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalHorizonInvalid, "Horizon Angle must be finite within 0..90°."));
        if (pipe.HasValue && (!double.IsFinite(pipe.Value) || pipe.Value < 0.0))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalPipeLengthInvalid, "Pipe Length must be finite and >= 0 m."));

        var surfaces = new List<EawSurfaceGeometryDescriptor>();
        foreach (var item in raw)
        {
            try { surfaces.Add(EawGeometryAdapter.ResolveSurface(item)); }
            catch (Exception ex) { diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalSurfaceUnresolved, $"Collector surface could not be resolved: {ex.Message}")); }
        }
        foreach (var (surface, index) in surfaces.Select((item, index) => (item, index)))
        {
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalSurfaceResolved,
                $"Collector {index + 1}: area={surface.AreaSquareMetres:0.###} m²; tilt={surface.TiltDegrees:0.###}°; azimuth={surface.AzimuthDegrees:0.###}°; active normal=({surface.ActiveNormalX:0.######}, {surface.ActiveNormalY:0.######}, {surface.ActiveNormalZ:0.######}); direction={surface.ActiveFaceDirection}."));
            if (surface.TiltDegrees > 90.0 + 1e-9 || surface.ActiveNormalZ is < -1e-9)
                diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalDownwardActiveFace,
                    $"Collector {index + 1} active face points downward; reverse it using Rhino Dir/Flip. No orientation folding is permitted."));
        }
        var area = surfaces.Sum(x => x.AreaSquareMetres);
        if (surfaces.Count == 0 || !double.IsFinite(area) || area <= 0.0)
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalNoValidCollector, "At least one valid positive-area collector surface is required."));

        // Existing H5056 executable core is the H5056-2 Table-49 validation topology only.
        // Do not promote the wider source-backed Table-50 product catalogue to executable status.
        var executionSupported = collector?.Id == "VACUUM_TUBE"
            && service == "HEATING_FIRST_DHW_SURPLUS"
            && Math.Abs(area - 6.25) <= 0.05
            && surfaces.All(x => Math.Abs(x.TiltDegrees - 45.0) <= 1.0 && AngularDelta(x.AzimuthDegrees, 180.0) <= 5.0)
            && Math.Abs(horizon - 10.0) <= 0.5;

        var loopInput = EawDataAccess.Object(da, 6);
        var loop = loopInput as EawSolarDhwLoop;
        if (loopInput is not null && (loop is null || service != "DHW_ONLY" || servedZoneId is null ||
            loop.ZoneId != servedZoneId || string.IsNullOrWhiteSpace(loop.CylinderId) ||
            string.IsNullOrWhiteSpace(loop.RegisterId) || loop.RegisterId != loop.CollectorReturnRegisterId ||
            new[] { loop.CylinderLitres, loop.RegisterConductanceWattsPerKelvin, loop.DesignFlowLitresPerHour,
                loop.PumpWatts, loop.PumpStartDifferenceKelvin, loop.PipeHeatLossWattsPerMetreKelvin }
                .Any(x => !double.IsFinite(x) || x <= 0) ||
            new[] { loop.ConditionedPipeMetres, loop.UnconditionedPipeMetres, loop.PumpStopDifferenceKelvin }
                .Any(x => !double.IsFinite(x) || x < 0) ||
            loop.PumpStopDifferenceKelvin >= loop.PumpStartDifferenceKelvin ||
            pipe != loop.ConditionedPipeMetres + loop.UnconditionedPipeMetres))
            diagnostics.Add(EawDiagnosticsFactory.Error(DiagnosticCodes.SolarThermalExecutionHold,
                "Solar DHW loop requires matching zone and register connections, complete positive equipment data and pipe segments matching the declared total length."));

        var invalid = diagnostics.Any(IsError) || collector is null || service is null;
        var note = $"Stage D solar thermal; ÖNORM H 5056-1:2025-10 Table 50 collector={collector?.Id ?? collectorToken}, η0,Ap={collector?.Eta0 ?? 0:G17}, a1,Ap={collector?.A1 ?? 0:G17}; service={service ?? serviceToken}. H5056 executable Table-49 validation route supported={executionSupported}.";
        var data = new EawSolarThermalData(
            surfaces,
            collector?.Id ?? collectorToken,
            service ?? serviceToken,
            area,
            horizon,
            pipe,
            null,
            !invalid,
            note,
            collector?.Eta0 ?? 0.0,
            collector?.A1 ?? 0.0,
            executionSupported,
            servedZoneId) { DhwChargingLoop = loop };
        var value = new EawSolarThermalSystem(
            $"Solar thermal {collector?.Label ?? collectorToken}; {area:0.###} m²; {service ?? serviceToken}; execution-supported={executionSupported}",
            EawFingerprint.Of(data), invalid) { Data = data };

        diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalProductResolved, $"Table-50 product resolved: η0,Ap={collector?.Eta0:0.###}; a1,Ap={collector?.A1:0.###} W/(m²K); service={service}."));
        if (servedZoneId is not null)
            diagnostics.Add(EawDiagnosticsFactory.Info(DiagnosticCodes.SolarThermalServedZoneDeclared, $"Explicit served zone: '{servedZoneId}'. This does not change collector area or allocate energy to other zones."));
        if (!executionSupported)
            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.SolarThermalCertifiedCoreHold, "This physical collector is source-backed for authoring, but the current certified H 5056 execution core only supports the 6.25 m² vacuum-tube S45° / 10° horizon / HEATING_FIRST_DHW_SURPLUS Table-49 validation route. EPB Model will fail closed rather than substitute that fixture."));

        da.SetData(0, new EawSolarThermalSystemGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("Solar Thermal", diagnostics)));
        if (invalid) AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Solar Thermal is fail-closed. Inspect Diagnostics.");
    }

    private static string? NormalizeService(string? token)
    {
        var n = Normalize(token);
        if (n is "dhw" or "dhwonly" or "domestichotwater" or "warmwater") return "DHW_ONLY";
        if (n is "dhwfirstheatingsurplus" or "dhwfirst" or "warmwasserzuerst") return "DHW_FIRST_HEATING_SURPLUS";
        if (n is "spaceheating" or "heating" or "heatingonly" or "raumheizung") return "HEATING_ONLY";
        // Historic COMBINED is the registered Table-49 heating-first allocation,
        // not a promise that the DHW-first priority is also numerically supported.
        if (n is "combined" or "both" or "heatingfirstdhwsurplus" or "heatingfirst") return "HEATING_FIRST_DHW_SURPLUS";
        return null;
    }
    private static string Normalize(string? s) => new((s ?? string.Empty).Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    private static double AngularDelta(double a, double b) { var d = Math.Abs(a - b) % 360.0; return d > 180.0 ? 360.0 - d : d; }
    private static bool IsError(EawDiagnosticEntry x) => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase);
    private static EawValueListItemSpec V(string label, string token, bool selected = false) => new(label, $"\"{token}\"", selected);
}
