using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso14683;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>EN ISO 14683 simplified/default bridge authoring. Geometry supplies topology/length; the standard owns Annex-C matching and Ψ.</summary>
public sealed class ThermalBridgeModelComponent : GH_Component
{
    public ThermalBridgeModelComponent() : base(
        "Thermal Bridge Model", "Thermal Bridges",
        "Maps BuildingCreator analytical junctions to EN ISO 14683 Annex C defaults. Geometry resolves family/length; exact Annex-C detail remains explicit/reviewable. ISO 10211 is an external detailed route.",
        "EAW", "03 Building Physics") { }

    public override Guid ComponentGuid => new("BEA72729-AC10-4C0E-9E6B-9B08F313A5B7");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage B compatibility shim

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Analytical Junction", "Junction", "BuildingCreator Phase 7.4 AnalyticalJunctionRecord.", GH_ParamAccess.item);
        p.AddTextParameter("Dimension Basis", "Basis", "EXTERNAL, OVERALL_INTERNAL or INTERNAL. The same basis must be used consistently for envelope areas/lengths.", GH_ParamAccess.item);
        p.AddTextParameter("Annex C Detail", "Detail", "Optional explicit Table C.2 detail, e.g. R2, C2, GF6, W8. If omitted, candidates are returned and no exact detail is guessed.", GH_ParamAccess.item);
        p.AddNumberParameter("Psi Override", "Ψ", "Optional explicit project/catalogue/detailed Ψ [W/(m·K)]. Overrides Annex C for this junction.", GH_ParamAccess.item);
        p.AddNumberParameter("Length Override", "L", "Optional bridge length [m] in the selected dimension basis. Required if Dimension Basis differs from the analytical junction reference basis.", GH_ParamAccess.item);
        p[2].Optional = true; p[3].Optional = true; p[4].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Dimension Basis", new[]
        {
            new EawValueListItemSpec("External", "\"EXTERNAL\"", true),
            new EawValueListItemSpec("Overall internal", "\"OVERALL_INTERNAL\"", false),
            new EawValueListItemSpec("Internal", "\"INTERNAL\"", false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Thermal Bridge", "Bridge", "Resolved typed linear thermal bridge; null until a detail or explicit Ψ is supplied.", GH_ParamAccess.item);
        p.AddTextParameter("Candidates", "Candidates", "Applicable Annex C detail IDs for the analytical junction family.", GH_ParamAccess.list);
        p.AddTextParameter("Report", "Report", "Mapping/provenance report.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Thermal Bridge Model", "Thermal Bridges / EPB Model"));
        var junction = Unwrap(EawDataAccess.Object(da, 0)) as AnalyticalJunctionRecord
            ?? throw new ArgumentException("Analytical Junction must be a BuildingCreator AnalyticalJunctionRecord.");
        var basis = ParseBasis(EawDataAccess.Text(da, 1, "EXTERNAL"));
        string detail = EawDataAccess.Text(da, 2, string.Empty).Trim();
        double? psiOverride = EawDataAccess.NullableNumber(da, 3);
        double? lengthOverride = EawDataAccess.NullableNumber(da, 4);
        if (psiOverride is { } po && !double.IsFinite(po)) throw new ArgumentOutOfRangeException("Psi Override");
        if (lengthOverride is { } lo && (!(lo > 0.0) || !double.IsFinite(lo))) throw new ArgumentOutOfRangeException("Length Override");
        var junctionBasis = MapBasis(junction.ReferenceDimensionBasis);
        double length = lengthOverride ?? junction.LengthM;
        if (!lengthOverride.HasValue && basis != junctionBasis)
            throw new InvalidOperationException($"Analytical junction length is in {junctionBasis} dimensions. Select that basis or provide Length Override in {basis} dimensions; dimensions and Ψ basis must be consistent under ISO 14683 Clause 5.3.3.");

        var topology = MapTopology(junction.Topology);
        var candidates = Iso14683Mapping.Candidates(topology, string.IsNullOrWhiteSpace(detail) ? null : detail);
        da.SetDataList(1, candidates.CandidateDetailIds);

        EpbLinearThermalBridgePerformance? bridge = null;
        if (psiOverride.HasValue)
        {
            bridge = new EpbLinearThermalBridgePerformance(
                junction.JunctionId, topology, string.IsNullOrWhiteSpace(detail) ? null : detail,
                length, psiOverride.Value, basis, EpbThermalBridgeMethodKind.ExplicitProjectValue,
                new EpbSourceReference("PROJECT", null, EvidenceStatus: EpbSourceEvidenceStatus.DeclaredProductData, Note: "Explicit thermal-bridge Ψ override"),
                new[] { "Analytical junction length retained; Ψ supplied explicitly." });
        }
        else if (!string.IsNullOrWhiteSpace(detail))
        {
            bridge = Iso14683Calculator.CalculateAnnexC(new Iso14683LinearBridgeInput(junction.JunctionId, detail, topology, length, basis));
        }
        if (bridge != null) da.SetData(0, bridge);

        string report = "Thermal Bridge Model — EN ISO 14683\n" +
                        $"Junction: {junction.JunctionId}\nTopology: {topology}\nLength: {length:0.###} m ({(lengthOverride.HasValue ? "override" : "analytical")})\n" +
                        $"Dimension basis: {basis}\nStatus: {(bridge is null ? candidates.Status : EpbThermalBridgeResolutionStatus.Resolved)}\n" +
                        $"Candidates: {string.Join(", ", candidates.CandidateDetailIds)}\n" +
                        (bridge is null ? "Exact Annex C sketch is intentionally not inferred from geometry alone." : $"Ψ: {bridge.LinearThermalTransmittanceWattsPerMetreKelvin:0.###} W/(m·K)\nHψ: {bridge.ConductanceWattsPerKelvin:0.###} W/K");
        da.SetData(2, report);
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (int i=0;i<5 && current != null;i++)
        {
            if (current is IGH_Goo goo) { var next=goo.ScriptVariable(); if (next != null && !ReferenceEquals(next,current)) { current=next; continue; } }
            break;
        }
        return current;
    }

    private static EpbDimensionSystem ParseBasis(string value) => value.Trim().ToUpperInvariant() switch
    {
        "EXTERNAL" => EpbDimensionSystem.External,
        "OVERALL_INTERNAL" => EpbDimensionSystem.OverallInternal,
        "INTERNAL" => EpbDimensionSystem.Internal,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Use EXTERNAL, OVERALL_INTERNAL or INTERNAL."),
    };

    private static EpbDimensionSystem MapBasis(AnalyticalDimensionBasisKind value) => value switch
    {
        AnalyticalDimensionBasisKind.External => EpbDimensionSystem.External,
        AnalyticalDimensionBasisKind.OverallInternal => EpbDimensionSystem.OverallInternal,
        AnalyticalDimensionBasisKind.Internal => EpbDimensionSystem.Internal,
        _ => throw new InvalidOperationException("Analytical junction has no declared dimension basis; provide a dimension-basis-specific length through an explicit/manual route."),
    };

    private static EpbThermalBridgeTopology MapTopology(AnalyticalJunctionTopologyKind value) => value switch
    {
        AnalyticalJunctionTopologyKind.RoofWall => EpbThermalBridgeTopology.RoofWall,
        AnalyticalJunctionTopologyKind.ExternalCorner => EpbThermalBridgeTopology.ExternalCorner,
        AnalyticalJunctionTopologyKind.IntermediateFloorExternalWall => EpbThermalBridgeTopology.IntermediateFloorExternalWall,
        AnalyticalJunctionTopologyKind.InternalWallExternalEnvelope => EpbThermalBridgeTopology.InternalWallExternalEnvelope,
        AnalyticalJunctionTopologyKind.GroundFloorExternalWall => EpbThermalBridgeTopology.GroundFloorExternalWall,
        AnalyticalJunctionTopologyKind.OpeningExternalWall => EpbThermalBridgeTopology.OpeningExternalWall,
        AnalyticalJunctionTopologyKind.Balcony => EpbThermalBridgeTopology.Balcony,
        AnalyticalJunctionTopologyKind.PillarInExternalWall => EpbThermalBridgeTopology.PillarInExternalWall,
        _ => EpbThermalBridgeTopology.Other,
    };
}
