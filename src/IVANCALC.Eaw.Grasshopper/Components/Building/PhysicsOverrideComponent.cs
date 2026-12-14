using Grasshopper.Kernel;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.PublicResources;
using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Optional building-physics override payload. Unconnected fields remain null and therefore preserve
/// the selected source-backed OIB/B 8110 preset values in Building Physics Preset.
/// </summary>
public sealed class PhysicsOverrideComponent : GH_Component
{
    public PhysicsOverrideComponent() : base(
        "Physics Override", "Physics Override",
        "Optional project/product overrides for Building Physics Preset. Leave an input unconnected to retain the source-backed preset/catalog value.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("B7ABAC33-92F4-45FA-9F19-8F9888446575");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Legacy companion to hidden Building Physics Preset; keep GUID for existing GH documents.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddNumberParameter("Wall U", "Uwall", "Optional exterior-wall U-value [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Roof U", "Uroof", "Optional roof / exterior-ceiling U-value [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Ground Wall U", "Ugw", "Optional ground-wall U-value [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Ground Floor U", "Ugf", "Optional ground-floor U-value [W/(m²K)].", GH_ParamAccess.item);
        p.AddNumberParameter("Exterior Floor U", "Uext", "Optional floor-over-outdoor-air U-value [W/(m²K)].", GH_ParamAccess.item);
        p.AddTextParameter("Glazing Type", "Glass", "Optional ÖNORM B 8110-6-1 Table-15 glazing typology. Resolves Ug, g and Tv. Ug is glazing-only and is not substituted for whole-window Uw.", GH_ParamAccess.item);
        p.AddNumberParameter("Window Uw", "Uw", "Optional whole-window thermal transmittance Uw [W/(m²K)]. If unconnected, the selected OIB envelope preset supplies its legal design seed.", GH_ParamAccess.item);
        p.AddNumberParameter("Window g", "g", "Optional g-value override [-]. If unconnected, the selected glazing type supplies the Table-15 value.", GH_ParamAccess.item);
        p.AddNumberParameter("Window Tv", "Tv", "Optional visible-transmittance override [-]. If unconnected, the selected glazing type supplies the Table-15 value.", GH_ParamAccess.item);
        p.AddNumberParameter("Effective Glazing Fraction", "fg", "Optional effective glazing fraction of gross opening area [-].", GH_ParamAccess.item);
        p.AddGenericParameter("Wall Construction", "Wall C", "Optional EN ISO 6946-calculated opaque construction. Used as physical wall U when scalar Wall U is unconnected; the OIB preset remains the legal maximum/reference limit.", GH_ParamAccess.item);
        p.AddGenericParameter("Roof Construction", "Roof C", "Optional EN ISO 6946-calculated opaque construction. Used as physical roof U when scalar Roof U is unconnected.", GH_ParamAccess.item);
        p.AddGenericParameter("Exterior Floor Construction", "Floor C", "Optional EN ISO 6946-calculated opaque construction for a floor over outdoor air. Ground-contact constructions are intentionally not routed through ISO 6946.", GH_ParamAccess.item);
        p.AddGenericParameter("Window Construction", "Window C", "Optional EN ISO 10077-1-calculated Window Construction. Used as physical Uw when scalar Window Uw is unconnected; OIB preset remains the fallback physical U and legal/reference limit.", GH_ParamAccess.item);
        for (var i = 0; i < 14; i++) p[i].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        var glazing = new[] { new EawValueListItemSpec("(use default B01 seed)", "\"\"", true) }
            .Concat(B8110PublicWindowCatalog.All.Select(x =>
                new EawValueListItemSpec($"{x.Id} — {x.DisplayName} | Ug={x.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin:0.##}, g={x.SolarEnergyTransmittance:0.##}, Tv={x.VisibleTransmittance:0.##}", $"\"{x.Id}\"", false)))
            .ToArray();
        EawCanvasControlFactory.ScheduleValueList(document, this, 5, "Glazing Type", glazing);
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Overrides", "Overrides", "Typed building-physics override payload. Connect to Building Physics Preset → Physics Override.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Readable list of connected overrides. Unlisted properties continue to use preset/catalog values.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var glazingType = EawDataAccess.Text(da, 5, string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(glazingType) && !B8110PublicWindowCatalog.TryResolve(glazingType, out _))
            throw new ArgumentOutOfRangeException(nameof(glazingType), glazingType, "Unknown ÖNORM B 8110-6-1 Table-15 glazing type.");
        var value = new BuildingPhysicsOverrides(
            EawDataAccess.NullableNumber(da, 0), EawDataAccess.NullableNumber(da, 1),
            EawDataAccess.NullableNumber(da, 2), EawDataAccess.NullableNumber(da, 3),
            EawDataAccess.NullableNumber(da, 4), EawDataAccess.NullableNumber(da, 6),
            EawDataAccess.NullableNumber(da, 7), EawDataAccess.NullableNumber(da, 8),
            EawDataAccess.NullableNumber(da, 9), string.IsNullOrWhiteSpace(glazingType) ? null : glazingType)
        {
            OutdoorWallConstruction = ConstructionPerformance(EawDataAccess.Object(da, 10), "Wall Construction"),
            RoofConstruction = ConstructionPerformance(EawDataAccess.Object(da, 11), "Roof Construction"),
            ExteriorFloorConstruction = ConstructionPerformance(EawDataAccess.Object(da, 12), "Exterior Floor Construction"),
            WindowConstruction = WindowPerformance(EawDataAccess.Object(da, 13), "Window Construction"),
        };
        Validate(value);
        da.SetData(0, value);
        var rows = new List<string> { "Physics Override" };
        Add(rows, "U wall", value.OutdoorWallU, "W/(m²K)");
        Add(rows, "U roof", value.RoofU, "W/(m²K)");
        Add(rows, "U ground wall", value.GroundWallU, "W/(m²K)");
        Add(rows, "U ground floor", value.GroundFloorU, "W/(m²K)");
        Add(rows, "U exterior floor", value.ExteriorFloorU, "W/(m²K)");
        AddConstruction(rows, "wall construction", value.OutdoorWallConstruction);
        AddConstruction(rows, "roof construction", value.RoofConstruction);
        AddConstruction(rows, "exterior-floor construction", value.ExteriorFloorConstruction);
        AddWindowConstruction(rows, value.WindowConstruction);
        if (!string.IsNullOrWhiteSpace(value.GlazingTypeId) && B8110PublicWindowCatalog.TryResolve(value.GlazingTypeId, out var glass))
        {
            rows.Add($"- glazing type: {glass.Id} — {glass.DisplayName}");
            rows.Add($"  Ug={F(glass.GlazingThermalTransmittanceUgWattsPerSquareMetreKelvin)} W/(m²K); g={F(glass.SolarEnergyTransmittance)}; Tv={F(glass.VisibleTransmittance)} [B 8110-6-1 Table 15]");
        }
        Add(rows, "Uw whole window", value.WindowU, "W/(m²K)");
        Add(rows, "g window", value.WindowG, "-");
        Add(rows, "Tv window", value.WindowVisibleTransmittance, "-");
        Add(rows, "fg", value.EffectiveGlazingFraction, "-");
        if (rows.Count == 1) rows.Add("No overrides connected — Building Physics Preset will use source-backed defaults.");
        da.SetData(1, string.Join(Environment.NewLine, rows));
    }

    private static void Validate(BuildingPhysicsOverrides o)
    {
        foreach (var (name, value) in new[]
        {
            ("Wall U", o.OutdoorWallU), ("Roof U", o.RoofU), ("Ground Wall U", o.GroundWallU),
            ("Ground Floor U", o.GroundFloorU), ("Exterior Floor U", o.ExteriorFloorU), ("Window U", o.WindowU),
        })
            if (value is { } v && (!(v > 0) || !double.IsFinite(v)))
                throw new ArgumentOutOfRangeException(name, $"{name} must be finite and > 0 when connected.");
        foreach (var (name, value) in new[] { ("Window g", o.WindowG), ("Window Tv", o.WindowVisibleTransmittance) })
            if (value is { } v && (!(v >= 0 && v <= 1) || !double.IsFinite(v)))
                throw new ArgumentOutOfRangeException(name, $"{name} must be within [0,1] when connected.");
        if (o.EffectiveGlazingFraction is { } fg && (!(fg > 0 && fg <= 1) || !double.IsFinite(fg)))
            throw new ArgumentOutOfRangeException(nameof(o.EffectiveGlazingFraction), "Effective glazing fraction must be within (0,1].");
    }

    private static EpbConstructionThermalPerformance? ConstructionPerformance(object? raw, string inputName)
    {
        if (raw is null) return null;
        EpbConstructionThermalPerformance? performance = raw switch
        {
            EpbConstructionThermalPerformance direct => direct,
            EawOpaqueConstructionGoo goo => goo.Value.Data?.EpbThermalPerformance,
            EawOpaqueConstruction value => value.Data?.EpbThermalPerformance,
            _ => throw new ArgumentException($"{inputName} expects an Opaque Construction with a standard-calculated thermal performance; received {raw.GetType().Name}.")
        };
        if (performance is null)
            throw new InvalidOperationException($"{inputName} has no calculated EPB thermal performance. If the construction uses an explicit U, connect that U to the scalar override instead.");
        if (!(performance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin > 0.0) || !double.IsFinite(performance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin))
            throw new InvalidOperationException($"{inputName} contains an invalid horizontal thermal transmittance.");
        return performance;
    }

    private static EpbFenestrationThermalPerformance? WindowPerformance(object? raw, string inputName)
    {
        if (raw is null) return null;
        EpbFenestrationThermalPerformance? performance = raw switch
        {
            EpbFenestrationThermalPerformance direct => direct,
            EawWindowConstructionGoo goo => goo.Value.Data?.EpbThermalPerformance,
            EawWindowConstruction value => value.Data?.EpbThermalPerformance,
            _ => throw new ArgumentException($"{inputName} expects a Window Construction with an EN ISO 10077-1 thermal performance; received {raw.GetType().Name}.")
        };
        if (performance is null)
            throw new InvalidOperationException($"{inputName} has no calculated EPB window thermal performance. Use scalar Window Uw for a declared whole-product value.");
        performance.Validate();
        if (performance.ProductKind != EpbFenestrationProductKind.Window)
            throw new InvalidOperationException($"{inputName} contains {performance.ProductKind}, not a window.");
        return performance;
    }

    private static void AddWindowConstruction(List<string> rows, EpbFenestrationThermalPerformance? performance)
    {
        if (performance is null) return;
        rows.Add($"- window construction: Uw={F(performance.ThermalTransmittanceWattsPerSquareMetreKelvin)} W/(m²K) [{performance.StandardId}]");
        if (performance.GlazingThermalTransmittanceWattsPerSquareMetreKelvin is { } ug) rows.Add($"  Ug={F(ug)} W/(m²K)");
        if (performance.FrameThermalTransmittanceWattsPerSquareMetreKelvin is { } uf) rows.Add($"  Uf={F(uf)} W/(m²K)");
        if (performance.GlassFrameLinearThermalTransmittanceWattsPerMetreKelvin is { } psi) rows.Add($"  Ψg={F(psi)} W/(mK)");
    }

    private static void AddConstruction(List<string> rows, string name, EpbConstructionThermalPerformance? performance)
    {
        if (performance is null) return;
        rows.Add($"- {name}: U={F(performance.Horizontal.ThermalTransmittanceWattsPerSquareMetreKelvin)} W/(m²K) [{performance.StandardId}; horizontal component value]");
    }

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static void Add(List<string> rows, string name, double? value, string unit)
    {
        if (value.HasValue) rows.Add($"- {name}: {F(value.Value)} {unit}");
    }
}
