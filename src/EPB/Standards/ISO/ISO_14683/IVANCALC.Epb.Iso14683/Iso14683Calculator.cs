using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Epb.Iso14683;

public sealed record Iso14683LinearBridgeInput(
    string BridgeId,
    string DetailId,
    EpbThermalBridgeTopology Topology,
    double LengthMetres,
    EpbDimensionSystem DimensionSystem);

public static class Iso14683Calculator
{
    public static EpbLinearThermalBridgePerformance CalculateAnnexC(Iso14683LinearBridgeInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.BridgeId)) throw new ArgumentException("Bridge id is required.", nameof(input));
        if (!(input.LengthMetres > 0.0) || !double.IsFinite(input.LengthMetres))
            throw new ArgumentOutOfRangeException(nameof(input.LengthMetres), input.LengthMetres, "Bridge length must be finite and > 0 m.");
        var row = Iso14683Tables.Detail(input.DetailId);
        if (row.Topology != input.Topology)
            throw new ArgumentException($"Annex C detail {row.DetailId} belongs to topology {row.Topology}, not {input.Topology}.");
        double psi = row.Psi(input.DimensionSystem);
        return new EpbLinearThermalBridgePerformance(
            input.BridgeId,
            input.Topology,
            row.DetailId,
            input.LengthMetres,
            psi,
            input.DimensionSystem,
            EpbThermalBridgeMethodKind.AnnexCDefault,
            Iso14683Standard.Source("Annex C", table: "Table C.2", note: $"Default detail {row.DetailId}; source pages {row.SourcePages}; dimension system {input.DimensionSystem}."),
            new[] { "Annex C values are conservative defaults for heat-transfer assessment and are not surface-temperature/condensation calculations." });
    }

    public static double DirectHeatTransferCoefficient(
        IEnumerable<(double AreaSquareMetres, double UValueWattsPerSquareMetreKelvin)> planeElements,
        IEnumerable<EpbLinearThermalBridgePerformance> linearBridges,
        IEnumerable<EpbPointThermalBridgePerformance>? pointBridges = null,
        bool excludeGroundHandledBridges = true)
    {
        ArgumentNullException.ThrowIfNull(linearBridges);
        var bridges = excludeGroundHandledBridges
            ? linearBridges.Where(x => x.Topology != EpbThermalBridgeTopology.GroundFloorExternalWall)
            : linearBridges;
        return Iso14683Equations.Eq3DirectHeatTransferCoefficient(
            planeElements,
            bridges.Select(x => (x.LengthMetres, x.LinearThermalTransmittanceWattsPerMetreKelvin)),
            pointBridges?.Select(x => x.PointThermalTransmittanceWattsPerKelvin));
    }

    public static EpbGroundThermalBridge ToIso13370GroundThermalBridge(EpbLinearThermalBridgePerformance bridge)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        if (bridge.Topology != EpbThermalBridgeTopology.GroundFloorExternalWall)
            throw new ArgumentException("Only a ground-floor/external-wall junction can supply ISO 13370 Ψwf.", nameof(bridge));
        return new EpbGroundThermalBridge(
            bridge.LinearThermalTransmittanceWattsPerMetreKelvin,
            EpbGroundThermalBridgeSourceKind.Iso14683,
            bridge.Source);
    }
}
