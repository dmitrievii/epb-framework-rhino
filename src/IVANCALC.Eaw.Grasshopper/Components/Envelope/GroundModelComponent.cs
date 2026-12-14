using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso13370;
using IVANCALC.Epb.Iso14683;
using System.Globalization;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>
/// Authoring payload for the country-neutral EN ISO 13370 ground route. Area, exposed perimeter and
/// basement depth are intentionally not user sliders: BuildingCreator supplies them from analytical geometry.
/// The payload is not injected into the current AT2025 B 8110 ground path, preventing double counting.
/// </summary>
public sealed class GroundModelComponent : GH_Component
{
    public GroundModelComponent() : base(
        "Ground Model", "Ground Model",
        "Creates a generic EN ISO 13370 M2-5 ground model. Building area/perimeter/depth come from BuildingCreator analytical ground-contact regions; this component supplies construction, soil and edge/thermal-bridge choices.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("D3C78BD6-5178-48DC-86F3-0B8EA5395DD3");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Ground Type", "Type", "SLAB_ON_GROUND, SUSPENDED_FLOOR, HEATED_BASEMENT, UNHEATED_BASEMENT or PARTLY_HEATED_BASEMENT.", GH_ParamAccess.item);
        p.AddGenericParameter("Floor Construction", "Floor C", "Optional EN ISO 6946-calculated floor construction. ISO 13370 consumes the component resistance, not the already-ground-coupled U-value.", GH_ParamAccess.item);
        p.AddGenericParameter("Basement Wall Construction", "Wall C", "Optional EN ISO 6946-calculated basement wall construction for basement routes.", GH_ParamAccess.item);
        p.AddTextParameter("Soil", "Soil", "ISO 13370 Table 7 soil category: UNKNOWN, CLAY_OR_SILT, SAND_OR_GRAVEL, HOMOGENEOUS_ROCK or CUSTOM.", GH_ParamAccess.item);
        p.AddNumberParameter("Ground Lambda", "λg", "Optional custom ground thermal conductivity [W/(m·K)]. Required with heat capacity for CUSTOM soil.", GH_ParamAccess.item);
        p.AddNumberParameter("Ground Heat Capacity", "ρc", "Optional custom ground volumetric heat capacity [J/(m³·K)]. Required with λg for CUSTOM soil.", GH_ParamAccess.item);
        p.AddNumberParameter("Wall Thickness", "dw", "Full external-wall thickness at ground level [m].", GH_ParamAccess.item);
        p.AddGenericParameter("Wall/Floor Thermal Bridge", "Ψwf", "Optional EN ISO 14683 GroundFloorExternalWall bridge or numeric Ψwf [W/(m·K)]. If unconnected, the model remains explicitly PENDING_ISO_14683; zero is never assumed.", GH_ParamAccess.item);
        p.AddTextParameter("Edge Insulation", "Edge", "NONE, HORIZONTAL or VERTICAL (ISO 13370 Annex D).", GH_ParamAccess.item);
        p.AddNumberParameter("Edge Width/Depth", "D", "Horizontal width or vertical depth of edge insulation [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Edge Thickness", "dn", "Edge-insulation thickness [m].", GH_ParamAccess.item);
        p.AddNumberParameter("Edge Resistance", "Rn", "Thermal resistance of edge insulation [m²K/W].", GH_ParamAccess.item);
        foreach (var index in new[] { 1, 2, 4, 5, 7, 9, 10, 11 }) p[index].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 0, "Ground Type", new[]
        {
            new EawValueListItemSpec("Slab on ground", "\"SLAB_ON_GROUND\"", true),
            new EawValueListItemSpec("Suspended floor", "\"SUSPENDED_FLOOR\"", false),
            new EawValueListItemSpec("Heated basement", "\"HEATED_BASEMENT\"", false),
            new EawValueListItemSpec("Unheated basement", "\"UNHEATED_BASEMENT\"", false),
            new EawValueListItemSpec("Partly heated basement", "\"PARTLY_HEATED_BASEMENT\"", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 3, "Soil", new[]
        {
            new EawValueListItemSpec("Unknown", "\"UNKNOWN\"", true),
            new EawValueListItemSpec("Clay or silt", "\"CLAY_OR_SILT\"", false),
            new EawValueListItemSpec("Sand or gravel", "\"SAND_OR_GRAVEL\"", false),
            new EawValueListItemSpec("Homogeneous rock", "\"HOMOGENEOUS_ROCK\"", false),
            new EawValueListItemSpec("Custom", "\"CUSTOM\"", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 8, "Edge Insulation", new[]
        {
            new EawValueListItemSpec("None", "\"NONE\"", true),
            new EawValueListItemSpec("Horizontal", "\"HORIZONTAL\"", false),
            new EawValueListItemSpec("Vertical", "\"VERTICAL\"", false),
        });
        UiNormalization.ApplyGroundVisibility(this, "SLAB_ON_GROUND", "UNKNOWN", "NONE");
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Ground Model", "Ground", "Typed generic EPB ground model for EN ISO 13370. It is intentionally separate from the current AT2025 ground-U fallback path.", GH_ParamAccess.item);
        p.AddTextParameter("Report", "Report", "Resolved ISO 13370 authoring choices and pending dependencies.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        var typeText = EawDataAccess.Text(da, 0, "SLAB_ON_GROUND").Trim().ToUpperInvariant();
        var type = ParseType(typeText);
        var floor = Construction(EawDataAccess.Object(da, 1), "Floor Construction");
        var wall = Construction(EawDataAccess.Object(da, 2), "Basement Wall Construction");
        var soilText = EawDataAccess.Text(da, 3, "UNKNOWN").Trim().ToUpperInvariant();
        var lambdaOverride = EawDataAccess.NullableNumber(da, 4);
        var capacityOverride = EawDataAccess.NullableNumber(da, 5);
        var wallThickness = EawDataAccess.Number(da, 6, 0.30);
        var bridgeInput = Unwrap(EawDataAccess.Object(da, 7));
        var edgeText = EawDataAccess.Text(da, 8, "NONE").Trim().ToUpperInvariant();
        UiNormalization.ApplyGroundVisibility(this, typeText, soilText, edgeText);
        var edgeD = EawDataAccess.NullableNumber(da, 9);
        var edgeThickness = EawDataAccess.NullableNumber(da, 10);
        var edgeR = EawDataAccess.NullableNumber(da, 11);

        if (!(wallThickness >= 0) || !double.IsFinite(wallThickness)) throw new ArgumentOutOfRangeException("Wall Thickness");
        

        EpbGroundProperties ground;
        if (soilText == "CUSTOM" || lambdaOverride.HasValue || capacityOverride.HasValue)
        {
            if (!(lambdaOverride is > 0) || !(capacityOverride is > 0) || !double.IsFinite(lambdaOverride.Value) || !double.IsFinite(capacityOverride.Value))
                throw new ArgumentException("CUSTOM ground requires finite positive λg and volumetric heat capacity ρc.");
            ground = new EpbGroundProperties(lambdaOverride.Value, capacityOverride.Value,
                new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Project ground-property override"), EpbGroundSoilCategory.Custom);
        }
        else
        {
            var category = soilText switch
            {
                "UNKNOWN" => EpbGroundSoilCategory.SandOrGravel,
                "CLAY_OR_SILT" => EpbGroundSoilCategory.ClayOrSilt,
                "SAND_OR_GRAVEL" => EpbGroundSoilCategory.SandOrGravel,
                "HOMOGENEOUS_ROCK" => EpbGroundSoilCategory.HomogeneousRock,
                _ => throw new ArgumentOutOfRangeException("Soil", soilText, "Unknown ISO 13370 soil category."),
            };
            ground = Iso13370Calculator.GroundPropertiesFromTable(category);
        }

        EpbGroundThermalBridge bridge;
        bool hasResolvedBridge = false;
        if (bridgeInput is EpbLinearThermalBridgePerformance isoBridge)
        {
            bridge = Iso14683Calculator.ToIso13370GroundThermalBridge(isoBridge);
            hasResolvedBridge = true;
        }
        else if (TryNumeric(bridgeInput, out double psi))
        {
            if (!double.IsFinite(psi)) throw new ArgumentOutOfRangeException("Wall/Floor Thermal Bridge");
            bridge = new EpbGroundThermalBridge(psi, EpbGroundThermalBridgeSourceKind.Explicit,
                new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Explicit wall/floor Psi override"));
            hasResolvedBridge = true;
        }
        else
        {
            bridge = new EpbGroundThermalBridge(null, EpbGroundThermalBridgeSourceKind.PendingIso14683, null);
        }

        EpbGroundEdgeInsulation? edge = edgeText switch
        {
            "NONE" => null,
            "HORIZONTAL" => BuildEdge(EpbGroundEdgeInsulationKind.Horizontal, edgeD, edgeThickness, edgeR),
            "VERTICAL" => BuildEdge(EpbGroundEdgeInsulationKind.Vertical, edgeD, edgeThickness, edgeR),
            _ => throw new ArgumentOutOfRangeException("Edge Insulation", edgeText, "Use NONE, HORIZONTAL or VERTICAL."),
        };

        var diagnostics = new List<string>();
        if (!hasResolvedBridge) diagnostics.Add("Wall/floor Ψwf pending EN ISO 14683 or explicit input; ISO 13370 area U remains calculable but bridge-complete Hg is intentionally unresolved.");
        if (floor is null) diagnostics.Add("Floor Construction not connected: connect an EN ISO 6946 construction before executing a ground U calculation.");
        if ((type is EpbGroundContactType.HeatedBasement or EpbGroundContactType.UnheatedBasement or EpbGroundContactType.PartlyHeatedBasement) && wall is null)
            diagnostics.Add("Basement Wall Construction not connected for basement route.");
        diagnostics.Add("A, exposed P and basement depth are resolved from BuildingCreator GroundContactRegions; no geometric sliders are stored in this authoring object.");
        diagnostics.Add("This generic model is not substituted into the existing AT2025 B 8110 ground-U/correction path; Phase 7.4 only closes the generic ISO 14683 → ISO 13370 Ψwf route.");

        var model = new EpbGroundModelDefinition(type, ground, wallThickness, floor, wall, bridge, edge,
            Iso13370Standard.Source("Annex A/B", note: "Grasshopper generic ground authoring payload"), diagnostics);
        da.SetData(0, model);

        var rows = new List<string>
        {
            "Ground Model — EN ISO 13370 M2-5",
            $"- type: {type}",
            $"- soil: {ground.SoilCategory}; λg={F(ground.ThermalConductivityWattsPerMetreKelvin)} W/(m·K); ρc={F(ground.VolumetricHeatCapacityJoulesPerCubicMetreKelvin)} J/(m³·K)",
            $"- wall thickness: {F(wallThickness)} m",
            hasResolvedBridge ? $"- Ψwf: {F(bridge.LinearThermalTransmittanceWattsPerMetreKelvin!.Value)} W/(m·K) [{bridge.SourceKind}]" : "- Ψwf: PENDING EN ISO 14683 / explicit input",
            floor is null ? "- floor construction: not connected" : $"- floor construction: {floor.StandardId}; Rc={F(floor.Downward.ComponentResistanceSquareMetreKelvinPerWatt)} m²K/W",
            edge is null ? "- edge insulation: none" : $"- edge insulation: {edge.Kind}; D={F(edge.WidthOrDepthMetres)} m; dn={F(edge.InsulationThicknessMetres)} m; Rn={F(edge.ThermalResistanceSquareMetreKelvinPerWatt)} m²K/W",
        };
        rows.AddRange(diagnostics.Select(x => "- note: " + x));
        da.SetData(1, string.Join(Environment.NewLine, rows));
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (int i = 0; i < 5 && current != null; i++)
        {
            if (current is IGH_Goo goo) { object? next = null; try { next = goo.ScriptVariable(); } catch { } if (next != null && !ReferenceEquals(next, current)) { current = next; continue; } }
            break;
        }
        return current;
    }

    private static bool TryNumeric(object? value, out double result)
    {
        switch (value)
        {
            case double d: result = d; return true;
            case float f: result = f; return true;
            case int i: result = i; return true;
            case long l: result = l; return true;
            default: result = 0.0; return false;
        }
    }

    private static EpbGroundContactType ParseType(string raw) => raw.Trim().ToUpperInvariant() switch
    {
        "SLAB_ON_GROUND" => EpbGroundContactType.SlabOnGround,
        "SUSPENDED_FLOOR" => EpbGroundContactType.SuspendedFloor,
        "HEATED_BASEMENT" => EpbGroundContactType.HeatedBasement,
        "UNHEATED_BASEMENT" => EpbGroundContactType.UnheatedBasement,
        "PARTLY_HEATED_BASEMENT" => EpbGroundContactType.PartlyHeatedBasement,
        _ => throw new ArgumentOutOfRangeException("Ground Type", raw, "Unknown EN ISO 13370 ground-contact type."),
    };

    private static EpbGroundEdgeInsulation BuildEdge(EpbGroundEdgeInsulationKind kind, double? d, double? thickness, double? resistance)
    {
        if (!(d is > 0) || !(thickness is > 0) || !(resistance is > 0)) throw new ArgumentException("Annex-D edge insulation requires positive D, dn and Rn.");
        return new EpbGroundEdgeInsulation(kind, d.Value, thickness.Value, resistance.Value, Iso13370Standard.Source("Annex D"));
    }

    private static EpbConstructionThermalPerformance? Construction(object? raw, string inputName)
    {
        if (raw is null) return null;
        var result = raw switch
        {
            EpbConstructionThermalPerformance direct => direct,
            EawOpaqueConstructionGoo goo => goo.Value.Data?.EpbThermalPerformance,
            EawOpaqueConstruction value => value.Data?.EpbThermalPerformance,
            _ => throw new ArgumentException($"{inputName} expects an EN ISO 6946-calculated Opaque Construction; received {raw.GetType().Name}.")
        };
        if (result is null) throw new InvalidOperationException($"{inputName} has no calculated EN ISO 6946 performance. Use a layer-based Opaque Construction.");
        return result;
    }

    private static string F(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);
}
