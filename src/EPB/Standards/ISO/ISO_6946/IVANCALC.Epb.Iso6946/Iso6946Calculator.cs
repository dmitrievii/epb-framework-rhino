using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Iso6946;

public enum Iso6946CorrectionApplicationPolicy
{
    ApplyAllCalculatedCorrections,
    OmitTotalCorrectionWhenStrictlyBelowThreePercent,
}

public sealed record Iso6946AirGapCorrectionInput(int LayerIndex, int CorrectionLevel);

public sealed record Iso6946MechanicalFastenerInput(
    int InsulationLayerIndex,
    double FastenerConductivityWattsPerMetreKelvin,
    double FastenerCrossSectionSquareMetres,
    double FastenersPerSquareMetre,
    double InsulationThicknessMetresD0,
    bool FullPenetration,
    double? PenetrationDepthMetresD1 = null,
    double? PointThermalTransmittanceWattsPerKelvin = null,
    bool MasonryTieAcrossAirLayer = false,
    bool BothEndsDirectlyContactMetalSheets = false);

public sealed record Iso6946InvertedRoofCorrectionInput(
    int InsulationLayerIndex,
    double PrecipitationMillimetresPerDay,
    double DrainageFactor,
    double RainHeatLossFactorWattsDayPerSquareMetreKelvinMillimetre,
    bool HeatingCalculation,
    bool IsExtrudedPolystyreneInsulation);

public sealed record Iso6946CorrectionInput(
    Iso6946AirGapCorrectionInput? AirGap = null,
    Iso6946MechanicalFastenerInput? MechanicalFastener = null,
    Iso6946InvertedRoofCorrectionInput? InvertedRoof = null,
    Iso6946CorrectionApplicationPolicy ApplicationPolicy = Iso6946CorrectionApplicationPolicy.OmitTotalCorrectionWhenStrictlyBelowThreePercent);

public sealed record Iso6946CorrectionBreakdown(
    double AirGapCorrection,
    double MechanicalFastenerCorrection,
    double InvertedRoofCorrection,
    double TotalCalculatedCorrection,
    double AppliedCorrection,
    bool OmittedByThreePercentRule);

public sealed record Iso6946InhomogeneousResult(
    double UpperLimitResistance,
    double LowerLimitResistance,
    double TotalResistance,
    double ThermalTransmittance,
    double MaximumRelativeErrorPercent,
    double UpperToLowerRatio);

public sealed record Iso6946DetailedAirspaceResult(
    double ConvectiveCoefficient,
    double BlackBodyRadiativeCoefficient,
    double RadiativeCoefficient,
    double Resistance,
    double? RadiationExchangeFactor = null);

/// <summary>
/// Explicit surface resistances for a selected heat-flow direction, e.g. values obtained from Annex C
/// for specified boundary conditions. They are not inferred from weather or surface tilt by ISO 6946 itself.
/// </summary>
public sealed record Iso6946SurfaceResistancePair(
    double InternalResistanceSquareMetreKelvinPerWatt,
    double ExternalResistanceSquareMetreKelvinPerWatt)
{
    public void Validate()
    {
        Iso6946Equations.RequireNonNegative(InternalResistanceSquareMetreKelvinPerWatt, nameof(InternalResistanceSquareMetreKelvinPerWatt));
        Iso6946Equations.RequireNonNegative(ExternalResistanceSquareMetreKelvinPerWatt, nameof(ExternalResistanceSquareMetreKelvinPerWatt));
    }
}

/// <summary>Directional Annex-C/national boundary-condition result supplied explicitly to the construction calculation.</summary>
public sealed record Iso6946BoundaryConditionSet(
    Iso6946SurfaceResistancePair Upward,
    Iso6946SurfaceResistancePair Horizontal,
    Iso6946SurfaceResistancePair Downward)
{
    public Iso6946SurfaceResistancePair For(EpbHeatFlowDirection direction) => direction switch
    {
        EpbHeatFlowDirection.Upward => Upward,
        EpbHeatFlowDirection.Horizontal => Horizontal,
        EpbHeatFlowDirection.Downward => Downward,
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null),
    };

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Upward);
        ArgumentNullException.ThrowIfNull(Horizontal);
        ArgumentNullException.ThrowIfNull(Downward);
        Upward.Validate();
        Horizontal.Validate();
        Downward.Validate();
    }
}

public static class Iso6946Calculator
{
    /// <summary>
    /// Calculates a country-neutral construction property for all three conventional heat-flow directions.
    /// The exported horizontal value is appropriate when a single direction-independent declared construction U is required.
    /// </summary>
    public static EpbConstructionThermalPerformance CalculateOpaqueConstruction(
        EpbOpaqueConstruction construction,
        Iso6946ChoiceSet choices,
        Iso6946CorrectionInput? corrections = null,
        Iso6946BoundaryConditionSet? boundaryConditions = null)
    {
        ArgumentNullException.ThrowIfNull(construction);
        ArgumentNullException.ThrowIfNull(choices);
        construction.Validate();
        choices.Validate();
        if (construction.ScopeKind != EpbConstructionScopeKind.OpaqueBuildingComponent)
        {
            var dependency = construction.ScopeKind switch
            {
                EpbConstructionScopeKind.Door or EpbConstructionScopeKind.WindowOrOtherGlazedUnit => "EN_ISO_10077",
                EpbConstructionScopeKind.CurtainWall => "EN_ISO_12631",
                EpbConstructionScopeKind.GroundContact => "EN_ISO_13370",
                EpbConstructionScopeKind.IntentionallyAirPermeable => "OUTSIDE_ISO_6946_SCOPE",
                _ => "OUTSIDE_ISO_6946_SCOPE",
            };
            throw new Iso6946DependencyRequiredException(dependency, $"Construction scope '{construction.ScopeKind}' is excluded from EN ISO 6946 Clause 1.");
        }
        if (choices.UseAnnexCForSpecificBoundaryConditions)
        {
            if (boundaryConditions is null)
                throw new InvalidOperationException("The selected ISO 6946 Annex-A choice requires Annex-C specific boundary conditions, but no explicit directional surface-resistance set was supplied.");
            boundaryConditions.Validate();
        }

        var diagnostics = new List<string>
        {
            "EN ISO 6946 M2-5 steady-state simplified construction-property calculation.",
            $"ChoiceSet: {choices.ChoiceSource}",
        };

        var upward = CalculateDirection(construction, EpbHeatFlowDirection.Upward, corrections, boundaryConditions, choices, diagnostics);
        var horizontal = CalculateDirection(construction, EpbHeatFlowDirection.Horizontal, corrections, boundaryConditions, choices, diagnostics);
        var downward = CalculateDirection(construction, EpbHeatFlowDirection.Downward, corrections, boundaryConditions, choices, diagnostics);

        return new EpbConstructionThermalPerformance(
            Iso6946Standard.StandardId,
            upward,
            horizontal,
            downward,
            EpbThermalTransmittanceSourceKind.CalculatedByStandard,
            Iso6946Standard.Source("6", note: "Simplified method with directional conventional surface resistances; raw double-precision results."),
            diagnostics.ToArray());
    }

    public static Iso6946InhomogeneousResult CalculateInhomogeneousComponent(
        IReadOnlyList<double> areaFractions,
        IReadOnlyList<IReadOnlyList<double>> sectionLayerResistances,
        double rSi,
        double rSe,
        Iso6946ChoiceSet choices)
    {
        ArgumentNullException.ThrowIfNull(areaFractions);
        ArgumentNullException.ThrowIfNull(sectionLayerResistances);
        ArgumentNullException.ThrowIfNull(choices);
        choices.Validate();
        if (!choices.AllowSimplifiedInhomogeneousMethod)
            throw new Iso6946DetailedMethodRequiredException("Selected Annex-A/national choice does not allow the ISO 6946 simplified inhomogeneous-layer method.");
        if (areaFractions.Count == 0 || sectionLayerResistances.Count == 0)
            throw new ArgumentException("Area fractions and section/layer matrix must be non-empty.");
        if (sectionLayerResistances.Count != areaFractions.Count)
            throw new ArgumentException("The outer section/layer matrix dimension must equal the number of area fractions. Each outer row is one section; the inner row follows layer order.");
        var layerCount = sectionLayerResistances[0].Count;
        if (layerCount == 0) throw new ArgumentException("Each section must contain at least one layer resistance.");
        foreach (var section in sectionLayerResistances)
            if (section.Count != layerCount) throw new ArgumentException("The section/layer matrix must be rectangular: all sections must contain the same number of layer resistances.");

        // Upper limit: each outer matrix row is one complete one-dimensional section heat path.
        var sectionTotals = sectionLayerResistances
            .Select(section => Iso6946Equations.Eq4TotalResistance(rSi, section, rSe))
            .ToArray();
        var upper = Iso6946Equations.Eq6UpperLimit(areaFractions, sectionTotals);

        // Lower limit: for each layer plane, gather the corresponding part from every section and
        // replace that inhomogeneous layer by the Eq. (7) equivalent resistance.
        var equivalentLayers = new double[layerCount];
        for (var j = 0; j < layerCount; j++)
        {
            var layerParts = new double[sectionLayerResistances.Count];
            for (var m = 0; m < sectionLayerResistances.Count; m++) layerParts[m] = sectionLayerResistances[m][j];
            equivalentLayers[j] = Iso6946Equations.Eq7EquivalentLayerResistance(areaFractions, layerParts);
        }
        var lower = Iso6946Equations.Eq4TotalResistance(rSi, equivalentLayers, rSe);
        if (upper + 1e-12 < lower)
            throw new InvalidOperationException($"Computed ISO 6946 limiting values are reversed (upper={upper:R}, lower={lower:R}); inspect the section/layer decomposition.");
        var ratio = upper / lower;
        if (ratio > 1.5 + 1e-12)
            throw new Iso6946DetailedMethodRequiredException($"ISO 6946 6.7.2.1 simplified method is not applicable because Rtot,upper/Rtot,lower={ratio:R} > 1.5; ISO 10211 detailed calculation is required.");
        var total = Iso6946Equations.Eq5InhomogeneousMean(upper, lower);
        var error = Iso6946Equations.Eq10MaximumRelativeErrorPercent(upper, lower, total);
        if (choices.RequireMaximumErrorEstimate && choices.MaximumPermittedErrorPercent is { } maximum && error > maximum + 1e-12)
            throw new Iso6946DetailedMethodRequiredException($"ISO 6946 simplified-method maximum error {error:R}% exceeds the selected maximum {maximum:R}%.");
        return new Iso6946InhomogeneousResult(upper, lower, total, Iso6946Equations.Eq1UValue(total), error, ratio);
    }

    /// <summary>ISO 6946 6.9.3 / Eq. (11) whole-component approximation for a slightly ventilated air layer.</summary>
    public static double CalculateSlightlyVentilatedTotalResistance(
        double openingAreaSquareMillimetres,
        double totalResistanceNonVentilated,
        double totalResistanceWellVentilated,
        Iso6946ChoiceSet choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        choices.Validate();
        if (!choices.AllowSlightlyVentilatedApproximation)
            throw new Iso6946DependencyRequiredException("DETAILED_COMPONENT_ROUTE", "The selected ISO 6946 Annex-A/national choice does not permit the 6.9.3 slightly-ventilated approximation.");
        return Iso6946Equations.Eq11SlightlyVentilated(openingAreaSquareMillimetres, totalResistanceNonVentilated, totalResistanceWellVentilated);
    }

    /// <summary>
    /// ISO 6946 6.9.4 alternative route using the corresponding Table-7 Rsi value as the exterior
    /// still-air surface resistance. The air layer and all layers exterior to it must already be omitted.
    /// </summary>
    public static double CalculateWellVentilatedTotalResistanceUsingTable7Alternative(
        IReadOnlyList<double> retainedLayerResistancesInteriorToAirLayer,
        EpbHeatFlowDirection direction)
    {
        ArgumentNullException.ThrowIfNull(retainedLayerResistancesInteriorToAirLayer);
        foreach (var r in retainedLayerResistancesInteriorToAirLayer) Iso6946Equations.RequireNonNegative(r, nameof(retainedLayerResistancesInteriorToAirLayer));
        var rSi = Iso6946Tables.SurfaceResistancesTable7(direction).Internal;
        // 6.9.4 explicitly permits the corresponding Table-7 Rsi as the exterior still-air alternative.
        return Iso6946Equations.Eq4TotalResistance(rSi, retainedLayerResistancesInteriorToAirLayer, rSi);
    }

    /// <summary>ISO 6946 6.9.4 route with an explicit still-air exterior surface resistance obtained from Annex C.</summary>
    public static double CalculateWellVentilatedTotalResistanceWithExplicitStillAirExteriorResistance(
        IReadOnlyList<double> retainedLayerResistancesInteriorToAirLayer,
        EpbHeatFlowDirection direction,
        double exteriorStillAirSurfaceResistance)
    {
        ArgumentNullException.ThrowIfNull(retainedLayerResistancesInteriorToAirLayer);
        foreach (var r in retainedLayerResistancesInteriorToAirLayer) Iso6946Equations.RequireNonNegative(r, nameof(retainedLayerResistancesInteriorToAirLayer));
        Iso6946Equations.RequireNonNegative(exteriorStillAirSurfaceResistance, nameof(exteriorStillAirSurfaceResistance));
        var rSi = Iso6946Tables.SurfaceResistancesTable7(direction).Internal;
        return Iso6946Equations.Eq4TotalResistance(rSi, retainedLayerResistancesInteriorToAirLayer, exteriorStillAirSurfaceResistance);
    }

    /// <summary>ISO 6946 6.10.2 simplified naturally ventilated roof-space resistance.</summary>
    public static double CalculateNaturallyVentilatedRoofSpaceResistance(
        int roofSpaceType,
        bool isNaturallyVentilatedAboveHeatedBuilding,
        Iso6946ChoiceSet choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        choices.Validate();
        if (!choices.AllowSimplifiedUnheatedSpaceTreatment)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "The selected ISO 6946 Annex-A/national choice does not allow the 6.10 simplified unheated-space treatment.");
        if (!isNaturallyVentilatedAboveHeatedBuilding)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "ISO 6946 Table 9 applies to naturally ventilated roof spaces above heated buildings; forced/mechanically ventilated roof spaces require ISO 13789.");
        return Iso6946Tables.RoofSpaceResistanceTable9(roofSpaceType);
    }

    /// <summary>ISO 6946 6.10.3 / Eq. (12) simplified resistance of another unheated space.</summary>
    public static double CalculateOtherUnheatedSpaceResistance(
        double totalAreaBetweenInteriorAndUnheatedSpaceSquareMetres,
        IReadOnlyList<double> exteriorAreasSquareMetres,
        IReadOnlyList<double> exteriorUValuesWattsPerSquareMetreKelvin,
        double airChangeRatePerHour,
        double unheatedVolumeCubicMetres,
        bool exteriorEnclosureIsUninsulated,
        bool allSeparatingComponentsHaveSameUValue,
        Iso6946ChoiceSet choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        choices.Validate();
        if (!choices.AllowSimplifiedUnheatedSpaceTreatment)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "The selected ISO 6946 Annex-A/national choice does not allow the 6.10 simplified unheated-space treatment.");
        if (!exteriorEnclosureIsUninsulated)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "ISO 6946 6.10 simplified treatment is the alternative for an uninsulated external enclosure; otherwise use ISO 13789.");
        if (!allSeparatingComponentsHaveSameUValue)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "ISO 6946 Eq. (12) requires the components between the interior and unheated space to have the same U-value; otherwise use ISO 13789.");
        return Iso6946Equations.Eq12UnheatedSpaceResistance(totalAreaBetweenInteriorAndUnheatedSpaceSquareMetres, exteriorAreasSquareMetres, exteriorUValuesWattsPerSquareMetreKelvin, airChangeRatePerHour, unheatedVolumeCubicMetres);
    }

    public static Iso6946DetailedAirspaceResult CalculateDetailedLargeAirspace(
        double thicknessMetres,
        double deltaTemperatureKelvin,
        EpbHeatFlowDirection direction,
        double emissivity1,
        double emissivity2,
        double meanTemperatureKelvin,
        double? inclinationDegrees = null)
    {
        Iso6946Equations.RequirePositive(thicknessMetres, nameof(thicknessMetres));
        if (thicknessMetres > 0.3 + 1e-12)
            throw new Iso6946DependencyRequiredException("EN_ISO_13789", "ISO 6946 air-layer model is limited to 0.3 m thickness; thicker spaces require an explicit heat-balance route.");
        Iso6946Equations.RequirePositive(deltaTemperatureKelvin, nameof(deltaTemperatureKelvin));
        double hA;
        if (inclinationDegrees.HasValue)
        {
            var h0 = deltaTemperatureKelvin <= 5.0
                ? Iso6946Equations.TableD1ConvectiveCoefficient(thicknessMetres, EpbHeatFlowDirection.Upward)
                : Iso6946Equations.TableD2ConvectiveCoefficient(thicknessMetres, deltaTemperatureKelvin, EpbHeatFlowDirection.Upward);
            var h90 = deltaTemperatureKelvin <= 5.0
                ? Iso6946Equations.TableD1ConvectiveCoefficient(thicknessMetres, EpbHeatFlowDirection.Horizontal)
                : Iso6946Equations.TableD2ConvectiveCoefficient(thicknessMetres, deltaTemperatureKelvin, EpbHeatFlowDirection.Horizontal);
            hA = Iso6946Equations.D2InclinedAirspaceConvectiveCoefficient(h0, h90, inclinationDegrees.Value);
        }
        else
        {
            hA = deltaTemperatureKelvin <= 5.0
                ? Iso6946Equations.TableD1ConvectiveCoefficient(thicknessMetres, direction)
                : Iso6946Equations.TableD2ConvectiveCoefficient(thicknessMetres, deltaTemperatureKelvin, direction);
        }
        var hR0 = Iso6946Equations.C3BlackBodyRadiativeCoefficient(meanTemperatureKelvin);
        var e = Iso6946Equations.D4RadiationExchangeFactor(emissivity1, emissivity2);
        var hR = Iso6946Equations.D3AirspaceRadiativeCoefficient(e, hR0);
        return new Iso6946DetailedAirspaceResult(hA, hR0, hR, Iso6946Equations.D1AirspaceResistance(hA, hR), e);
    }

    public static Iso6946DetailedAirspaceResult CalculateDetailedSmallAirVoid(
        double thicknessMetres,
        double widthMetres,
        double deltaTemperatureKelvin,
        EpbHeatFlowDirection direction,
        double emissivity1,
        double emissivity2,
        double meanTemperatureKelvin)
    {
        Iso6946Equations.RequirePositive(deltaTemperatureKelvin, nameof(deltaTemperatureKelvin));
        var hA = deltaTemperatureKelvin <= 5.0
            ? Iso6946Equations.TableD1ConvectiveCoefficient(thicknessMetres, direction)
            : Iso6946Equations.TableD2ConvectiveCoefficient(thicknessMetres, deltaTemperatureKelvin, direction);
        var hR0 = Iso6946Equations.C3BlackBodyRadiativeCoefficient(meanTemperatureKelvin);
        var hR = Iso6946Equations.D6SmallAirVoidRadiativeCoefficient(hR0, emissivity1, emissivity2, thicknessMetres, widthMetres);
        return new Iso6946DetailedAirspaceResult(hA, hR0, hR, Iso6946Equations.D5SmallAirVoidResistance(hA, hR));
    }

    public static Iso6946CorrectionBreakdown CalculateCorrections(
        double baseU,
        double rTot,
        IReadOnlyList<double> layerResistances,
        Iso6946CorrectionInput input)
    {
        ArgumentNullException.ThrowIfNull(layerResistances);
        ArgumentNullException.ThrowIfNull(input);
        Iso6946Equations.RequirePositive(baseU, nameof(baseU));
        Iso6946Equations.RequirePositive(rTot, nameof(rTot));

        double g = 0, f = 0, r = 0;
        if (input.AirGap is { } airGap)
        {
            var r1 = LayerR(layerResistances, airGap.LayerIndex);
            g = Iso6946Equations.F3AirGapCorrection(Iso6946Tables.AirGapCorrectionLevelTableF1(airGap.CorrectionLevel), r1, rTot);
        }
        if (input.MechanicalFastener is { } fastener)
        {
            if (!fastener.MasonryTieAcrossAirLayer && fastener.FastenerConductivityWattsPerMetreKelvin >= 1.0)
            {
                if (fastener.BothEndsDirectlyContactMetalSheets)
                    throw new Iso6946DetailedMethodRequiredException("ISO 6946 F.3.2 approximate mechanical-fastener method is not applicable when both fastener ends directly contact metal sheets; ISO 10211 detailed calculation is required.");
                if (fastener.PointThermalTransmittanceWattsPerKelvin is { } chi)
                {
                    f = Iso6946Equations.F4MechanicalFastenerDetailed(fastener.FastenersPerSquareMetre, chi);
                }
                else
                {
                    var r1 = LayerR(layerResistances, fastener.InsulationLayerIndex);
                    var alpha = fastener.FullPenetration
                        ? Iso6946Equations.FullPenetrationFastenerAlpha()
                        : Iso6946Equations.RecessedFastenerAlpha(fastener.PenetrationDepthMetresD1 ?? throw new ArgumentException("Recessed fastener requires d1 penetration depth."), fastener.InsulationThicknessMetresD0);
                    f = Iso6946Equations.F5MechanicalFastenerApproximate(alpha, fastener.FastenerConductivityWattsPerMetreKelvin, fastener.FastenerCrossSectionSquareMetres, fastener.FastenersPerSquareMetre, fastener.InsulationThicknessMetresD0, r1, rTot);
                }
            }
        }
        if (input.InvertedRoof is { } roof)
        {
            if (!roof.HeatingCalculation)
                throw new InvalidOperationException("ISO 6946 F.4 inverted-roof rainwater correction is a heating-period correction; the request is not a heating calculation.");
            if (!roof.IsExtrudedPolystyreneInsulation)
                throw new InvalidOperationException("ISO 6946 F.4 route implemented here is restricted to its specified inverted-roof insulation applicability; XPS confirmation is required.");
            var r1 = LayerR(layerResistances, roof.InsulationLayerIndex);
            r = Iso6946Equations.F6InvertedRoofRainwaterCorrection(roof.PrecipitationMillimetresPerDay, roof.DrainageFactor, roof.RainHeatLossFactorWattsDayPerSquareMetreKelvinMillimetre, r1, rTot);
        }
        var total = Iso6946Equations.F2TotalCorrection(g, f, r);
        var omit = input.ApplicationPolicy == Iso6946CorrectionApplicationPolicy.OmitTotalCorrectionWhenStrictlyBelowThreePercent
            && Iso6946Equations.CorrectionIsBelowThreePercent(baseU, total);
        return new Iso6946CorrectionBreakdown(g, f, r, total, omit ? 0.0 : total, omit);
    }

    private static EpbDirectionalThermalPerformance CalculateDirection(
        EpbOpaqueConstruction construction,
        EpbHeatFlowDirection direction,
        Iso6946CorrectionInput? corrections,
        Iso6946BoundaryConditionSet? boundaryConditions,
        Iso6946ChoiceSet choices,
        List<string> diagnostics)
    {
        var conventional = Iso6946Tables.SurfaceResistancesTable7(direction);
        var selected = choices.UseAnnexCForSpecificBoundaryConditions
            ? boundaryConditions!.For(direction)
            : new Iso6946SurfaceResistancePair(conventional.Internal, conventional.External);
        var rSi = selected.InternalResistanceSquareMetreKelvinPerWatt;
        var rSe = selected.ExternalResistanceSquareMetreKelvinPerWatt;
        var layerRs = construction.Layers.Select(layer => LayerResistance(layer, direction)).ToArray();
        var total = Iso6946Equations.Eq4TotalResistance(rSi, layerRs, rSe);
        var uncorrectedU = Iso6946Equations.Eq1UValue(total);
        var correction = corrections is null
            ? new Iso6946CorrectionBreakdown(0, 0, 0, 0, 0, false)
            : CalculateCorrections(uncorrectedU, total, layerRs, corrections);
        if (correction.OmittedByThreePercentRule)
            diagnostics.Add($"{direction}: Annex-F total correction {correction.TotalCalculatedCorrection:R} W/(m²·K) omitted because it is strictly below 3% of uncorrected U={uncorrectedU:R}.");
        var u = Iso6946Equations.F1CorrectedU(uncorrectedU, correction.AppliedCorrection);
        // 6.6 refers to U determined in 6.5; therefore the reported Rc uses the final corrected U where Annex-F corrections apply.
        var componentR = Iso6946Equations.Eq2ComponentResistance(u, rSi, rSe);
        return new EpbDirectionalThermalPerformance(direction, rSi, rSe, componentR, total, uncorrectedU, correction.AppliedCorrection, u);
    }

    private static double LayerResistance(IEpbConstructionLayer layer, EpbHeatFlowDirection direction)
    {
        switch (layer)
        {
            case EpbMaterialLayer material:
                material.Validate();
                if (material.ThermalProperty.DesignThermalResistanceSquareMetreKelvinPerWatt is { } r) return r;
                return Iso6946Equations.Eq3LayerResistance(material.ThicknessMetres, material.ThermalProperty.DesignThermalConductivityWattsPerMetreKelvin!.Value);

            case EpbAirLayer air:
                air.Validate();
                if (air.VentilationKind == EpbAirLayerVentilationKind.WellVentilated)
                    throw new InvalidOperationException("A well-ventilated air layer is not a serial material resistance. Use the ISO 6946 6.9.4 component route that removes the air layer and all layers between it and the external environment.");
                if (air.VentilationKind == EpbAirLayerVentilationKind.SlightlyVentilated)
                    throw new InvalidOperationException("A slightly ventilated air layer requires whole-component interpolation by ISO 6946 Eq. (11), not a local serial layer resistance.");
                if (!air.SimplifiedTableApplicabilityConfirmed)
                    throw new InvalidOperationException("ISO 6946 6.9/Table 8 simplified air-layer applicability has not been confirmed (parallel surfaces, both lateral dimensions > 10× thickness, no indoor-air exchange). Use an Annex-D detailed route or provide explicit upstream applicability evidence.");
                if (air.SurfaceEmissivity1 < 0.8 || air.SurfaceEmissivity2 < 0.8)
                    throw new InvalidOperationException("Table 8 is for unventilated air layers with high-emissivity surfaces. Use Annex D detailed airspace calculation for lower emissivity surfaces.");
                return Iso6946Tables.StillAirLayerResistanceTable8(air.ThicknessMetres * 1000.0, direction);

            default:
                throw new NotSupportedException($"Unsupported EPB construction layer '{layer.GetType().FullName}'.");
        }
    }

    private static double LayerR(IReadOnlyList<double> layerResistances, int index)
    {
        if (index < 0 || index >= layerResistances.Count) throw new ArgumentOutOfRangeException(nameof(index), index, "Correction layer index is outside the construction layer list.");
        return layerResistances[index];
    }
}
