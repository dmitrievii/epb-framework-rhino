using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso10077;
using IVANCALC.Epb.Iso13370;
using IVANCALC.Epb.Iso6946;

namespace IVANCALC.Epb.Iso13789;

public static class Iso13789Calculator
{
    public static Iso13789PlaneElementInput FromIso6946(string elementId, double areaSquareMetres, EpbConstructionThermalPerformance performance, EpbHeatFlowDirection direction, EpbDimensionSystem dimensionSystem)
    {
        ArgumentNullException.ThrowIfNull(performance);
        if (!string.Equals(performance.StandardId, "EN_ISO_6946", StringComparison.Ordinal)) throw new ArgumentException("ISO 13789 opaque-element adapter expects EN ISO 6946 performance.", nameof(performance));
        var p = performance.For(direction);
        return new Iso13789PlaneElementInput(elementId, Iso13789ElementKind.Opaque, areaSquareMetres, p.ThermalTransmittanceWattsPerSquareMetreKelvin, p.ComponentResistanceSquareMetreKelvinPerWatt, dimensionSystem, performance.Source);
    }

    public static Iso13789PlaneElementInput FromIso10077(string elementId, double apertureAreaSquareMetres, EpbFenestrationThermalPerformance performance, EpbDimensionSystem dimensionSystem, bool shutterClosed = false)
    {
        ArgumentNullException.ThrowIfNull(performance);
        if (!string.Equals(performance.StandardId, "EN_ISO_10077_1", StringComparison.Ordinal)) throw new ArgumentException("ISO 13789 fenestration adapter expects EN ISO 10077-1 performance.", nameof(performance));
        var u = shutterClosed
            ? performance.ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin ?? throw new InvalidOperationException("Closed-shutter U-value requested but not supplied by ISO 10077-1 result.")
            : performance.ThermalTransmittanceWattsPerSquareMetreKelvin;
        var kind = performance.ProductKind == EpbFenestrationProductKind.Window ? Iso13789ElementKind.Window : Iso13789ElementKind.Door;
        return new Iso13789PlaneElementInput(elementId, kind, apertureAreaSquareMetres, u, null, dimensionSystem, performance.Source);
    }

    public static double GroundCoefficientFromIso13370(EpbGroundThermalPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        return performance.SteadyStateGroundHeatTransferCoefficientWattsPerKelvin
            ?? throw new InvalidOperationException("ISO 13789 requires a resolved ISO 13370 steady-state ground heat-transfer coefficient; pending Ψwf/ground details must be resolved first.");
    }

    public static IReadOnlyList<double> GroundMonthlyAdjustmentFactors(EpbGroundThermalPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        var annual = GroundCoefficientFromIso13370(performance);
        var monthly = performance.MonthlyGroundHeatTransferCoefficientsWattsPerKelvin
            ?? throw new InvalidOperationException("Monthly ISO 13789 ground adjustment factors require ISO 13370 monthly ground coefficients.");
        if (monthly.Count != 12) throw new InvalidOperationException("ISO 13370 monthly ground performance must contain 12 values.");
        return monthly.Select(x => Iso13789Equations.Eq4MonthlyGroundAdjustmentFactor(x, annual)).ToArray();
    }

    public static double ResolveVolumetricHeatCapacity(Iso13789AirHeatCapacityPolicy policy, double? explicitValue = null) => policy switch
    {
        Iso13789AirHeatCapacityPolicy.Clause8Conventional => Iso13789Tables.Clause8VolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
        Iso13789AirHeatCapacityPolicy.Table6LiteralDiagnostic => Iso13789Tables.Table6LiteralVolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
        Iso13789AirHeatCapacityPolicy.ExplicitVolumetric => explicitValue is { } x && x > 0 && double.IsFinite(x) ? x : throw new ArgumentOutOfRangeException(nameof(explicitValue)),
        _ => throw new ArgumentOutOfRangeException(nameof(policy)),
    };

    public static Iso13789UnconditionedSpaceResult CalculateUnconditionedSpace(
        Iso13789UnconditionedSpaceInput input,
        double? thetaInternalCelsius = null,
        double? thetaExternalCelsius = null,
        Iso13789AirHeatCapacityPolicy airPolicy = Iso13789AirHeatCapacityPolicy.Clause8Conventional,
        double? explicitVolumetricHeatCapacityWhPerM3K = null)
    {
        ArgumentNullException.ThrowIfNull(input); input.Validate();
        var cap = ResolveVolumetricHeatCapacity(airPolicy, explicitVolumetricHeatCapacityWhPerM3K);
        var (hveIu, hveUe) = Iso13789Equations.Eq7UnconditionedVentilationCoefficients(cap, input.ConditionedToUnconditionedAirflow.FlowRateCubicMetresPerHour, input.UnconditionedToExteriorAirflow.FlowRateCubicMetresPerHour);
        var (hiu, hue) = Iso13789Equations.Eq6SpaceCouplingCoefficients(input.TransmissionConditionedToUnconditionedWattsPerKelvin, hveIu, input.TransmissionUnconditionedToExteriorWattsPerKelvin, hveUe);
        var (hu, b) = Iso13789Equations.Eq5UnconditionedSpaceHeatTransferCoefficient(hiu, hue);
        double? theta = null;
        if (thetaInternalCelsius.HasValue || thetaExternalCelsius.HasValue)
        {
            if (!thetaInternalCelsius.HasValue || !thetaExternalCelsius.HasValue) throw new ArgumentException("Both θint and θe are required to calculate Annex C unconditioned-space temperature.");
            theta = Iso13789Equations.C1UnconditionedSpaceTemperature(input.GeneratedHeatFlowWatts, thetaInternalCelsius.Value, hiu, thetaExternalCelsius.Value, hue);
        }
        var diagnostics = new List<string>();
        if (airPolicy == Iso13789AirHeatCapacityPolicy.Clause8Conventional)
            diagnostics.Add($"{Iso13789Standard.SourceIssueAirHeatCapacity}: Clause 8 conventional 0.33 Wh/(m³·K) used for q in m³/h; Table-6 literal product retained as diagnostic only.");
        if (airPolicy == Iso13789AirHeatCapacityPolicy.Table6LiteralDiagnostic)
            diagnostics.Add($"{Iso13789Standard.SourceIssueAirHeatCapacity}: TABLE6_LITERAL_DIAGNOSTIC selected; not the production default.");
        return new Iso13789UnconditionedSpaceResult(input.SpaceId, hveIu, hveUe, hiu, hue, b, hu, theta, Iso13789Standard.Source("7.5", equation: "(5)-(7) / Annex C (C.1)"), diagnostics);
    }

    public static Iso13789UnconditionedSpaceInput CreateConventionalUnconditionedSpaceInput(
        string spaceId,
        double htrIuWattsPerKelvin,
        double htrUeWattsPerKelvin,
        double unconditionedVolumeCubicMetres,
        int conventionalAirTightnessType,
        double generatedHeatFlowWatts = 0.0)
    {
        var qiu = Iso13789Equations.Eq11ConventionalConditionedToUnconditionedAirflow();
        var nue = Iso13789Tables.ConventionalAirChangeRate(conventionalAirTightnessType);
        var que = Iso13789Equations.Eq12UnconditionedToExteriorAirflow(unconditionedVolumeCubicMetres, nue);
        var src = Iso13789Standard.Source("9.4", equation: "(11)-(12)", table: "Table 7", evidence: EpbSourceEvidenceStatus.Normative);
        return new Iso13789UnconditionedSpaceInput(
            spaceId,
            htrIuWattsPerKelvin,
            htrUeWattsPerKelvin,
            new EpbAirflowRate(spaceId + ":qiu", qiu, EpbAirflowQuantityKind.ActualAirflow, src),
            new EpbAirflowRate(spaceId + ":que", que, EpbAirflowQuantityKind.ActualAirflow, src),
            generatedHeatFlowWatts);
    }

    public static double EstimateConventionalUnconditionedAirChangeFromN50(double n50PerHour)
        => Iso13789Tables.ClosestConventionalAirChangeRate(Iso13789Equations.Eq13EstimatedAirChangeRateFromN50(n50PerHour));

    public static double EstimateConventionalUnconditionedAirChangeFromLeakageArea(double leakageAreaSquareCentimetres, double volumeCubicMetres)
        => Iso13789Tables.ClosestConventionalAirChangeRate(Iso13789Equations.Eq13EstimatedAirChangeRateFromLeakageArea(leakageAreaSquareCentimetres, volumeCubicMetres));

    public static Iso13789AdjacentBuildingResult CalculateAdjacentBuilding(Iso13789AdjacentBuildingInput input)
    {
        ArgumentNullException.ThrowIfNull(input); input.Validate();
        var b = Iso13789Equations.Eq9AdjacentBuildingAdjustmentFactor(input.InternalTemperatureCelsius, input.AdjacentTemperatureCelsius, input.ExternalTemperatureCelsius);
        var ha = Iso13789Equations.Eq8AdjacentBuildingHeatTransferCoefficient(b, input.DirectHeatTransferCoefficientWattsPerKelvin);
        return new Iso13789AdjacentBuildingResult(input.AdjacentId, b, ha, Iso13789Standard.Source("7.6", equation: "(8)-(9)"));
    }

    public static Iso13789BuildingHeatTransferResult CalculateBuilding(Iso13789BuildingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.DirectExteriorElements is null || input.LinearThermalBridges is null || input.PointThermalBridges is null || input.UnconditionedSpaces is null || input.AdjacentBuildings is null) throw new ArgumentException("ISO 13789 building input collections must not be null.", nameof(input));
        if (input.Choices.DimensionSystem != input.DimensionSystem) throw new InvalidOperationException("ISO 13789 choice-set dimension system must match the building input dimension system.");
        if (!(input.TotalExposedEnvelopeAreaSquareMetres > 0) || !double.IsFinite(input.TotalExposedEnvelopeAreaSquareMetres)) throw new ArgumentOutOfRangeException(nameof(input.TotalExposedEnvelopeAreaSquareMetres));
        if (!(input.ThermalEnvelopeAreaSquareMetres > 0) || !double.IsFinite(input.ThermalEnvelopeAreaSquareMetres)) throw new ArgumentOutOfRangeException(nameof(input.ThermalEnvelopeAreaSquareMetres));
        foreach (var e in input.DirectExteriorElements) { e.Validate(); if (e.DimensionSystem != input.DimensionSystem) throw new InvalidOperationException($"Dimension-system mismatch for element {e.ElementId}."); }
        foreach (var b in input.LinearThermalBridges) if (b.DimensionSystem != input.DimensionSystem) throw new InvalidOperationException($"Dimension-system mismatch for thermal bridge {b.BridgeId}.");
        input.BuildingActualAirflow.Validate();
        if (input.BuildingActualAirflow.QuantityKind != EpbAirflowQuantityKind.ActualAirflow) throw new InvalidOperationException("ISO 13789 Hve requires actual airflow. EN 16798-1 IAQ/design requirement must not be used as actual airflow.");

        var elements = input.DirectExteriorElements.Where(e => !e.IsPartyWall || input.Choices.IncludePartyWallHeatTransfer).ToArray();
        IEnumerable<(double LengthMetres, double PsiWattsPerMetreKelvin)> linear;
        IEnumerable<double> point;
        double htb;
        switch (input.ThermalBridgeMode)
        {
            case Iso13789ThermalBridgeAggregationMode.Detailed:
                var groundIncludesPsi = input.Ground?.IncludesWallFloorThermalBridge == true;
                linear = input.LinearThermalBridges
                    .Where(x => !(groundIncludesPsi && x.Topology == EpbThermalBridgeTopology.GroundFloorExternalWall))
                    .Select(x => (x.LengthMetres, x.LinearThermalTransmittanceWattsPerMetreKelvin));
                point = input.PointThermalBridges.Select(x => x.PointThermalTransmittanceWattsPerKelvin);
                htb = linear.Sum(x => x.LengthMetres * x.PsiWattsPerMetreKelvin) + point.Sum();
                break;
            case Iso13789ThermalBridgeAggregationMode.AnnexBDefaultAllowance:
                if (input.LinearThermalBridges.Count != 0 || input.PointThermalBridges.Count != 0) throw new InvalidOperationException("Annex-B default Htb replaces detailed linear/point bridge terms; do not supply both.");
                linear = Array.Empty<(double,double)>(); point = Array.Empty<double>();
                htb = Iso13789Equations.AnnexB6DefaultThermalBridgeAllowance(input.TotalExposedEnvelopeAreaSquareMetres, input.Choices.DefaultThermalBridgeAllowanceWattsPerSquareMetreKelvin);
                break;
            case Iso13789ThermalBridgeAggregationMode.ExplicitlyNoApplicableBridges:
                if (input.LinearThermalBridges.Count != 0 || input.PointThermalBridges.Count != 0) throw new InvalidOperationException("ExplicitlyNoApplicableBridges cannot be combined with supplied bridge values.");
                linear = Array.Empty<(double,double)>(); point = Array.Empty<double>(); htb = 0.0;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(input.ThermalBridgeMode));
        }

        var hdPlane = elements.Sum(x => x.AreaSquareMetres * x.ThermalTransmittanceWattsPerSquareMetreKelvin);
        var hd = hdPlane + htb;
        var hg = input.Ground is null ? 0.0 : GroundCoefficientFromIso13370(input.Ground);
        var hu = input.UnconditionedSpaces.Sum(x => x.EffectiveTransmissionWattsPerKelvin);
        var ha = input.AdjacentBuildings.Sum(x => x.AdjustedHeatTransferCoefficientWattsPerKelvin);
        var htr = Iso13789Equations.Eq1TransmissionHeatTransferCoefficient(hd, hg, hu, ha);
        if (htr < -1e-12) throw new InvalidOperationException("ISO 13789 output Htr is outside its non-negative validity interval.");
        var htrNoAdjacent = hd + hg + hu;
        var umn = Iso13789Equations.Eq2MeanThermalTransmittance(htrNoAdjacent, new[] { input.ThermalEnvelopeAreaSquareMetres });
        var hve = Iso13789Equations.Eq10VentilationHeatTransferCoefficientFromCubicMetresPerHour(input.BuildingActualAirflow.FlowRateCubicMetresPerHour);
        var diagnostics = new List<string>(Iso13789Standard.SourceIssues);
        if (input.ThermalBridgeMode == Iso13789ThermalBridgeAggregationMode.AnnexBDefaultAllowance) diagnostics.Add("Annex B Table B.6 informative default Htb allowance used; detailed bridge values were not combined with it.");
        if (input.Ground?.IncludesWallFloorThermalBridge == true && input.LinearThermalBridges.Any(x => x.Topology == EpbThermalBridgeTopology.GroundFloorExternalWall)) diagnostics.Add("Ground-floor/external-wall Ψ omitted from Hd because ISO 13370 ground result already includes Ψwf; double counting prevented.");
        return new Iso13789BuildingHeatTransferResult(hd, hg, hu, ha, htb, Math.Max(0.0, htr), hve, umn, input.ThermalEnvelopeAreaSquareMetres, input.DimensionSystem, Iso13789Standard.Source("7-8", equation: "(1)-(13)"), diagnostics);
    }

    public static Iso13789M22Handoff CreateM22Handoff(Iso13789BuildingInput input, Iso13789BuildingHeatTransferResult result, EpbHeatFlowDirection surfaceHeatFlowDirection)
    {
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(result);
        return new Iso13789M22Handoff(result, input.DirectExteriorElements, input.Ground, input.LinearThermalBridges, input.PointThermalBridges, Iso13789Tables.SurfaceCoefficients(surfaceHeatFlowDirection), Iso13789Standard.Source("6.1", table: "Table 2", note: "M2-2 handoff retaining per-element Rc/U, ISO 13370 ground quantities, bridge data and Table-8 surface coefficients."));
    }
}
