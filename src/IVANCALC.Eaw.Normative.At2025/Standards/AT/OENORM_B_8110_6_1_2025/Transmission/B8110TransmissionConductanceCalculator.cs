using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Transmission;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 6 transmission-conductance kernel. It consumes prepared U, psi,
/// chi, areas and correction factors and never derives construction properties from material layers.
/// </summary>
public sealed class B8110TransmissionConductanceCalculator : ITransmissionConductanceCalculator
{
    private const double TemporaryDefaultCoefficient = 0.75;
    private const double CatalogueDefaultCoefficient = 1.25;
    private const double DefaultMultiplier = 0.2;
    private const double MinimumBridgeFraction = 0.1;

    public TransmissionConductanceCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        TransmissionCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(geometry);
        options ??= TransmissionCalculationOptions.SimplifiedExplicit;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-001",
                DiagnosticSeverity.Error,
                "Transmission calculation was not executed because prepared-project validation contains errors.",
                PropertyPath: "project",
                NormReference: B8110TransmissionReferences.Section6));
            return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));
        }

        if (!double.IsFinite(geometry.DeclaredThermalEnvelopeAreaSquareMetres) ||
            geometry.DeclaredThermalEnvelopeAreaSquareMetres <= 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-002",
                DiagnosticSeverity.Error,
                "A positive geometry envelope area is required for transmission indicators.",
                PropertyPath: "geometry.declaredThermalEnvelopeAreaSquareMetres",
                NormReference: B8110TransmissionReferences.Equation104));
            return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        var elements = BuildElementContributions(project);
        var linear = BuildLinearBridgeContributions(project, options, diagnostics);
        var point = BuildPointBridgeContributions(project);

        var explicitLinear = linear.Sum(x => x.AppliedConductanceWattsPerKelvin);
        var explicitPoint = point.Sum(x => x.AppliedConductanceWattsPerKelvin);
        var detailedSpaces = Array.Empty<DetailedUnconditionedSpaceResult>();
        IReadOnlyList<DetailedUnconditionedSpaceInput> detailedInputs = Array.Empty<DetailedUnconditionedSpaceInput>();

        double directHeating;
        double directCooling;
        double unconditionedHeating;
        double unconditionedCooling;
        double groundHeating;
        double groundCooling;

        if (options.CalculationPath == TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors)
        {
            directHeating = SumBoundary(elements, BoundaryType.OutdoorAir, heating: true);
            directCooling = SumBoundary(elements, BoundaryType.OutdoorAir, heating: false);
            unconditionedHeating = SumBoundary(elements, BoundaryType.UnconditionedSpace, heating: true);
            unconditionedCooling = SumBoundary(elements, BoundaryType.UnconditionedSpace, heating: false);
            groundHeating = SumBoundary(elements, BoundaryType.Ground, heating: true);
            groundCooling = SumBoundary(elements, BoundaryType.Ground, heating: false);
        }
        else
        {
            if (options.ThermalBridgeMethod != ThermalBridgeCalculationMethod.ExplicitValues)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-003",
                    DiagnosticSeverity.Error,
                    "Percentage-default thermal bridges are only available with the simplified temperature-correction-factor path.",
                    PropertyPath: "options.thermalBridgeMethod",
                    NormReference: B8110TransmissionReferences.Section6));
            }

            if (options.DetailedComponents is null)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-004",
                    DiagnosticSeverity.Error,
                    "The detailed transmission path requires prepared ground and unconditioned-space components.",
                    PropertyPath: "options.detailedComponents",
                    NormReference: B8110TransmissionReferences.Equation2));
                return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));
            }

            if (project.OpaqueElements.Any(x => x.BoundaryType == BoundaryType.Ground) &&
                options.DetailedComponents.GroundConductanceWattsPerKelvin <= 0.0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-015",
                    DiagnosticSeverity.Error,
                    "The detailed path requires a positive prepared ground conductance when ground-contact elements exist.",
                    PropertyPath: "options.detailedComponents.groundConductanceWattsPerKelvin",
                    NormReference: B8110TransmissionReferences.Equation2));
            }

            var detail = ResolveDetailedComponents(options.DetailedComponents, diagnostics);
            if (detail is null)
                return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));

            detailedSpaces = detail.Value.Spaces;
            detailedInputs = options.DetailedComponents.UnconditionedSpaces;
            directHeating = elements
                .Where(x => x.IncludedInExternalTransmission && x.BoundaryType == BoundaryType.OutdoorAir)
                .Sum(x => x.UncorrectedConductanceWattsPerKelvin);
            directCooling = directHeating;
            unconditionedHeating = detailedSpaces.Sum(x => x.EffectiveUnconditionedSpaceConductanceWattsPerKelvin);
            unconditionedCooling = unconditionedHeating;
            groundHeating = detail.Value.GroundConductance;
            groundCooling = groundHeating;

            if (project.OpaqueElements.Any(x => x.BoundaryType == BoundaryType.UnconditionedSpace) && detailedSpaces.Length == 0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-014",
                    DiagnosticSeverity.Error,
                    "The project contains conditioned-to-unconditioned elements but no detailed unconditioned-space component.",
                    PropertyPath: "options.detailedComponents.unconditionedSpaces",
                    NormReference: B8110TransmissionReferences.Equation4));
            }
        }

        var baseHeating = directHeating + unconditionedHeating + groundHeating;
        var baseCooling = directCooling + unconditionedCooling + groundCooling;

        var (bridgeHeating, bridgeCooling) = ResolveThermalBridgeConductance(
            options,
            geometry,
            elements,
            baseHeating,
            baseCooling,
            explicitLinear,
            explicitPoint,
            diagnostics);

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));

        var totalHeating = baseHeating + bridgeHeating;
        var totalCooling = baseCooling + bridgeCooling;
        if (totalHeating < 0.0 || totalCooling < 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-008",
                DiagnosticSeverity.Error,
                "Signed thermal-bridge inputs produce a negative total transmission conductance.",
                PropertyPath: "linearThermalBridges;pointThermalBridges",
                NormReference: B8110TransmissionReferences.Equation2));
            return new TransmissionConductanceCalculation(null, OrderDiagnostics(diagnostics));
        }

        var boundaries = options.CalculationPath == TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors
            ? ResolveBoundaries(elements)
            : ResolveDetailedBoundaries(elements, directHeating, unconditionedHeating, groundHeating);
        var zones = ResolveZones(project, elements, linear, point, bridgeHeating, bridgeCooling, options);
        var trace = BuildTrace(
            project,
            geometry,
            options,
            elements,
            linear,
            point,
            detailedSpaces,
            detailedInputs,
            directHeating,
            directCooling,
            unconditionedHeating,
            unconditionedCooling,
            groundHeating,
            groundCooling,
            baseHeating,
            baseCooling,
            explicitLinear,
            explicitPoint,
            bridgeHeating,
            bridgeCooling,
            totalHeating,
            totalCooling);

        var area = geometry.DeclaredThermalEnvelopeAreaSquareMetres;
        var result = new TransmissionConductanceResult(
            options.CalculationPath,
            options.ThermalBridgeMethod,
            options.NegativeLinearBridgePolicy,
            directHeating,
            directCooling,
            unconditionedHeating,
            unconditionedCooling,
            groundHeating,
            groundCooling,
            baseHeating,
            baseCooling,
            explicitLinear,
            explicitPoint,
            bridgeHeating,
            bridgeCooling,
            totalHeating,
            totalCooling,
            totalHeating / area,
            totalCooling / area,
            elements,
            linear,
            point,
            detailedSpaces,
            boundaries,
            zones,
            trace);

        return new TransmissionConductanceCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static IReadOnlyList<TransmissionElementContribution> BuildElementContributions(EawProject project)
    {
        var result = new List<TransmissionElementContribution>();
        result.AddRange(project.OpaqueElements.Select(x => BuildElement(
            x.Id, x.ZoneId, x.Name, false, x.BoundaryType, x.AreaSquareMetres,
            x.ThermalTransmittanceWattsPerSquareMetreKelvin,
            x.TemperatureCorrectionFactorHeating, x.TemperatureCorrectionFactorCooling,
            x.MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin,
            x.MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin)));
        result.AddRange(project.TransparentElements.Select(x => BuildElement(
            x.Id, x.ZoneId, x.Name, true, x.BoundaryType, x.GrossAreaSquareMetres,
            x.ThermalTransmittanceWattsPerSquareMetreKelvin,
            x.TemperatureCorrectionFactorHeating, x.TemperatureCorrectionFactorCooling,
            null, null)));

        return result
            .OrderBy(x => x.ElementId.Value, StringComparer.Ordinal)
            .ToArray();
    }

    private static TransmissionElementContribution BuildElement(
        IVANCALC.Eaw.Core.Primitives.ElementId id,
        IVANCALC.Eaw.Core.Primitives.ZoneId zoneId,
        string name,
        bool isTransparent,
        BoundaryType boundary,
        double area,
        double uValue,
        double factorHeating,
        double factorCooling,
        double? maximumCorrectedTransmittanceHeating,
        double? maximumCorrectedTransmittanceCooling)
    {
        var included = IsExternalTransmissionBoundary(boundary);
        var uncorrected = included ? area * uValue : 0.0;
        var correctedUH = factorHeating * uValue;
        var correctedUC = factorCooling * uValue;
        var heatingCapApplied = included && maximumCorrectedTransmittanceHeating.HasValue && correctedUH > maximumCorrectedTransmittanceHeating.Value + 1e-12;
        var coolingCapApplied = included && maximumCorrectedTransmittanceCooling.HasValue && correctedUC > maximumCorrectedTransmittanceCooling.Value + 1e-12;
        if (maximumCorrectedTransmittanceHeating.HasValue)
            correctedUH = Math.Min(correctedUH, maximumCorrectedTransmittanceHeating.Value);
        if (maximumCorrectedTransmittanceCooling.HasValue)
            correctedUC = Math.Min(correctedUC, maximumCorrectedTransmittanceCooling.Value);
        return new TransmissionElementContribution(
            id,
            zoneId,
            name,
            isTransparent,
            boundary,
            included,
            area,
            uValue,
            uncorrected,
            factorHeating,
            factorCooling,
            included ? correctedUH * area : 0.0,
            included ? correctedUC * area : 0.0,
            maximumCorrectedTransmittanceHeating,
            maximumCorrectedTransmittanceCooling,
            heatingCapApplied,
            coolingCapApplied);
    }

    private static IReadOnlyList<LinearThermalBridgeContribution> BuildLinearBridgeContributions(
        EawProject project,
        TransmissionCalculationOptions options,
        ICollection<Diagnostic> diagnostics)
    {
        var result = project.LinearThermalBridges
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(x =>
            {
                var excluded = options.NegativeLinearBridgePolicy == NegativeLinearThermalBridgePolicy.ExcludeNegativeValues &&
                               x.LinearThermalTransmittanceWattsPerMetreKelvin < 0.0;
                var appliedPsi = excluded ? 0.0 : x.LinearThermalTransmittanceWattsPerMetreKelvin;
                return new LinearThermalBridgeContribution(
                    x.Id,
                    x.ZoneId,
                    x.Name,
                    x.LengthMetres,
                    x.LinearThermalTransmittanceWattsPerMetreKelvin,
                    appliedPsi,
                    x.LengthMetres * appliedPsi,
                    excluded);
            })
            .ToArray();

        if (result.Any(x => x.ExcludedByPolicy))
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-010",
                DiagnosticSeverity.Information,
                "One or more negative psi-values were excluded by the selected simplified-bridge policy.",
                PropertyPath: "linearThermalBridges",
                NormReference: B8110TransmissionReferences.Section6));
        }

        return result;
    }

    private static IReadOnlyList<PointThermalBridgeContribution> BuildPointBridgeContributions(EawProject project) =>
        project.PointThermalBridges
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(x => new PointThermalBridgeContribution(
                x.Id,
                x.ZoneId,
                x.Name,
                x.Count,
                x.PointThermalTransmittanceWattsPerKelvin,
                x.Count * x.PointThermalTransmittanceWattsPerKelvin))
            .ToArray();

    private static (double GroundConductance, DetailedUnconditionedSpaceResult[] Spaces)? ResolveDetailedComponents(
        DetailedPreparedTransmissionComponents components,
        ICollection<Diagnostic> diagnostics)
    {
        if (!double.IsFinite(components.GroundConductanceWattsPerKelvin) || components.GroundConductanceWattsPerKelvin < 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-007",
                DiagnosticSeverity.Error,
                "Prepared detailed ground conductance must be finite and non-negative.",
                PropertyPath: "options.detailedComponents.groundConductanceWattsPerKelvin",
                NormReference: B8110TransmissionReferences.Equation2));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<DetailedUnconditionedSpaceResult>();
        foreach (var input in components.UnconditionedSpaces.OrderBy(x => x.SpaceId, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(input.SpaceId) || !seen.Add(input.SpaceId))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-005",
                    DiagnosticSeverity.Error,
                    "Detailed unconditioned-space identifiers must be non-empty and unique.",
                    input.SpaceId,
                    "options.detailedComponents.unconditionedSpaces",
                    B8110TransmissionReferences.Equation4));
                continue;
            }

            if (!ValidateDetailedInput(input))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-006",
                    DiagnosticSeverity.Error,
                    $"Detailed unconditioned-space input '{input.SpaceId}' contains a non-finite or physically invalid value.",
                    input.SpaceId,
                    $"options.detailedComponents.unconditionedSpaces[{input.SpaceId}]",
                    B8110TransmissionReferences.Equation4));
                continue;
            }

            var liu = input.ConditionedSideAreaConductanceWattsPerKelvin
                      + input.ConditionedSideLinearBridgeConductanceWattsPerKelvin
                      + input.ConditionedSidePointBridgeConductanceWattsPerKelvin;
            var lue = input.ExteriorSideAreaConductanceWattsPerKelvin
                      + input.ExteriorSideLinearBridgeConductanceWattsPerKelvin
                      + input.ExteriorSidePointBridgeConductanceWattsPerKelvin;
            var volumetricCapacity = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin;
            var lvue = volumetricCapacity * input.AirChangeRatePerHour * input.FreeAirVolumeCubicMetres;
            if (liu < 0.0 || lue + lvue < 0.0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-006",
                    DiagnosticSeverity.Error,
                    $"Detailed unconditioned-space input '{input.SpaceId}' yields a negative side conductance after signed bridge terms are included.",
                    input.SpaceId,
                    $"options.detailedComponents.unconditionedSpaces[{input.SpaceId}]",
                    B8110TransmissionReferences.Equation4));
                continue;
            }

            var denominator = liu + lue + lvue;
            if (denominator <= 0.0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TRN-CALC-016",
                    DiagnosticSeverity.Error,
                    $"Detailed unconditioned-space input '{input.SpaceId}' has a non-positive equation (4) denominator.",
                    input.SpaceId,
                    $"options.detailedComponents.unconditionedSpaces[{input.SpaceId}]",
                    B8110TransmissionReferences.Equation4));
                continue;
            }

            var lu = liu * (lue + lvue) / denominator;
            results.Add(new DetailedUnconditionedSpaceResult(input.SpaceId, liu, lue, lvue, lu));
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return null;
        return (components.GroundConductanceWattsPerKelvin, results.ToArray());
    }

    private static bool ValidateDetailedInput(DetailedUnconditionedSpaceInput input)
    {
        var finite = new[]
        {
            input.ConditionedSideAreaConductanceWattsPerKelvin,
            input.ConditionedSideLinearBridgeConductanceWattsPerKelvin,
            input.ConditionedSidePointBridgeConductanceWattsPerKelvin,
            input.ExteriorSideAreaConductanceWattsPerKelvin,
            input.ExteriorSideLinearBridgeConductanceWattsPerKelvin,
            input.ExteriorSidePointBridgeConductanceWattsPerKelvin,
            input.FreeAirVolumeCubicMetres,
            input.AirChangeRatePerHour,
            input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
        }.All(double.IsFinite);

        return finite
               && input.FreeAirVolumeCubicMetres >= 0.0
               && input.AirChangeRatePerHour >= 0.0
               && input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin > 0.0;
    }

    private static (double Heating, double Cooling) ResolveThermalBridgeConductance(
        TransmissionCalculationOptions options,
        BuildingGeometryResult geometry,
        IReadOnlyList<TransmissionElementContribution> elements,
        double baseHeating,
        double baseCooling,
        double explicitLinear,
        double explicitPoint,
        ICollection<Diagnostic> diagnostics)
    {
        if (options.ThermalBridgeMethod == ThermalBridgeCalculationMethod.ExplicitValues)
            return (explicitLinear + explicitPoint, explicitLinear + explicitPoint);

        if (options.CalculationPath != TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors)
            return (0.0, 0.0);

        if (Math.Abs(explicitLinear) > 1e-12 || Math.Abs(explicitPoint) > 1e-12)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-009",
                DiagnosticSeverity.Warning,
                "Explicit psi and chi inputs are present but ignored because a percentage-default thermal-bridge method is selected.",
                PropertyPath: "linearThermalBridges;pointThermalBridges",
                NormReference: B8110TransmissionReferences.Section6));
        }

        diagnostics.Add(new Diagnostic(
            "EAW-TRN-CALC-018",
            DiagnosticSeverity.Information,
            "Percentage-default thermal bridges are evaluated at whole-building level; any zone allocation is reporting-only.",
            PropertyPath: "zones",
            NormReference: B8110TransmissionReferences.Section6));

        var totalArea = elements.Where(x => x.IncludedInExternalTransmission).Sum(x => x.AreaSquareMetres);
        if (totalArea <= 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-TRN-CALC-017",
                DiagnosticSeverity.Error,
                "Percentage-default thermal bridges require a positive sum of envelope-element areas.",
                PropertyPath: "opaqueElements;transparentElements",
                NormReference: B8110TransmissionReferences.Equation12));
            return (0.0, 0.0);
        }

        var coefficient = options.ThermalBridgeMethod == ThermalBridgeCalculationMethod.TemporaryPercentageDefault
            ? TemporaryDefaultCoefficient
            : CatalogueDefaultCoefficient;
        return (
            PercentageDefault(baseHeating, totalArea, coefficient),
            PercentageDefault(baseCooling, totalArea, coefficient));
    }

    private static double PercentageDefault(double baseConductance, double area, double coefficient)
    {
        var candidate = DefaultMultiplier * (coefficient - baseConductance / area) * baseConductance;
        var minimum = MinimumBridgeFraction * baseConductance;
        return Math.Max(candidate, minimum);
    }

    private static double SumBoundary(
        IEnumerable<TransmissionElementContribution> elements,
        BoundaryType boundary,
        bool heating) =>
        elements
            .Where(x => x.IncludedInExternalTransmission && x.BoundaryType == boundary)
            .Sum(x => heating ? x.CorrectedConductanceHeatingWattsPerKelvin : x.CorrectedConductanceCoolingWattsPerKelvin);

    private static IReadOnlyList<BoundaryTransmissionResult> ResolveBoundaries(
        IReadOnlyList<TransmissionElementContribution> elements) =>
        Enum.GetValues<BoundaryType>()
            .OrderBy(x => x)
            .Select(boundary =>
            {
                var selected = elements.Where(x => x.BoundaryType == boundary).ToArray();
                return new BoundaryTransmissionResult(
                    boundary,
                    IsExternalTransmissionBoundary(boundary),
                    selected.Sum(x => x.AreaSquareMetres),
                    selected.Sum(x => x.UncorrectedConductanceWattsPerKelvin),
                    selected.Sum(x => x.CorrectedConductanceHeatingWattsPerKelvin),
                    selected.Sum(x => x.CorrectedConductanceCoolingWattsPerKelvin));
            })
            .ToArray();

    private static IReadOnlyList<BoundaryTransmissionResult> ResolveDetailedBoundaries(
        IReadOnlyList<TransmissionElementContribution> elements,
        double directExteriorConductance,
        double unconditionedSpaceConductance,
        double groundConductance) =>
        Enum.GetValues<BoundaryType>()
            .OrderBy(x => x)
            .Select(boundary =>
            {
                var selected = elements.Where(x => x.BoundaryType == boundary).ToArray();
                var actual = boundary switch
                {
                    BoundaryType.OutdoorAir => directExteriorConductance,
                    BoundaryType.UnconditionedSpace => unconditionedSpaceConductance,
                    BoundaryType.Ground => groundConductance,
                    _ => 0.0,
                };
                return new BoundaryTransmissionResult(
                    boundary,
                    IsExternalTransmissionBoundary(boundary),
                    selected.Sum(x => x.AreaSquareMetres),
                    selected.Sum(x => x.UncorrectedConductanceWattsPerKelvin),
                    actual,
                    actual);
            })
            .ToArray();

    private static IReadOnlyList<ZoneTransmissionResult> ResolveZones(
        EawProject project,
        IReadOnlyList<TransmissionElementContribution> elements,
        IReadOnlyList<LinearThermalBridgeContribution> linear,
        IReadOnlyList<PointThermalBridgeContribution> point,
        double buildingBridgeHeating,
        double buildingBridgeCooling,
        TransmissionCalculationOptions options)
    {
        if (options.CalculationPath == TransmissionCalculationPath.DetailedPreparedComponents)
            return Array.Empty<ZoneTransmissionResult>();

        var method = options.ThermalBridgeMethod;
        var zoneBaseHeating = project.UseZones.ToDictionary(
            x => x.Id,
            x => elements.Where(e => e.ZoneId == x.Id).Sum(e => e.CorrectedConductanceHeatingWattsPerKelvin));
        var zoneBaseCooling = project.UseZones.ToDictionary(
            x => x.Id,
            x => elements.Where(e => e.ZoneId == x.Id).Sum(e => e.CorrectedConductanceCoolingWattsPerKelvin));
        var buildingBaseHeating = zoneBaseHeating.Values.Sum();
        var buildingBaseCooling = zoneBaseCooling.Values.Sum();

        return project.UseZones
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(zone =>
            {
                var explicitLinear = linear.Where(x => x.ZoneId == zone.Id).Sum(x => x.AppliedConductanceWattsPerKelvin);
                var explicitPoint = point.Where(x => x.ZoneId == zone.Id).Sum(x => x.AppliedConductanceWattsPerKelvin);
                double allocatedHeating;
                double allocatedCooling;
                string allocation;
                if (method == ThermalBridgeCalculationMethod.ExplicitValues)
                {
                    allocatedHeating = explicitLinear + explicitPoint;
                    allocatedCooling = allocatedHeating;
                    allocation = "ExplicitByZone";
                }
                else
                {
                    allocatedHeating = buildingBaseHeating > 0.0
                        ? buildingBridgeHeating * zoneBaseHeating[zone.Id] / buildingBaseHeating
                        : 0.0;
                    allocatedCooling = buildingBaseCooling > 0.0
                        ? buildingBridgeCooling * zoneBaseCooling[zone.Id] / buildingBaseCooling
                        : 0.0;
                    allocation = "ProportionalToBaseConductanceForReportingOnly";
                }

                return new ZoneTransmissionResult(
                    zone.Id,
                    zoneBaseHeating[zone.Id],
                    zoneBaseCooling[zone.Id],
                    explicitLinear,
                    explicitPoint,
                    allocatedHeating,
                    allocatedCooling,
                    zoneBaseHeating[zone.Id] + allocatedHeating,
                    zoneBaseCooling[zone.Id] + allocatedCooling,
                    allocation);
            })
            .ToArray();
    }

    private static CalculationTrace BuildTrace(
        EawProject project,
        BuildingGeometryResult geometry,
        TransmissionCalculationOptions options,
        IReadOnlyList<TransmissionElementContribution> elements,
        IReadOnlyList<LinearThermalBridgeContribution> linear,
        IReadOnlyList<PointThermalBridgeContribution> point,
        IReadOnlyList<DetailedUnconditionedSpaceResult> detailedSpaces,
        IReadOnlyList<DetailedUnconditionedSpaceInput> detailedInputs,
        double directHeating,
        double directCooling,
        double unconditionedHeating,
        double unconditionedCooling,
        double groundHeating,
        double groundCooling,
        double baseHeating,
        double baseCooling,
        double explicitLinear,
        double explicitPoint,
        double bridgeHeating,
        double bridgeCooling,
        double totalHeating,
        double totalCooling)
    {
        var entries = new List<CalculationTraceEntry>();
        var outdoor = elements.Where(x => x.BoundaryType == BoundaryType.OutdoorAir && x.IncludedInExternalTransmission).ToArray();
        entries.Add(new CalculationTraceEntry(
            "B8110-TRN-EQ-003",
            B8110TransmissionReferences.Equation3,
            new Dictionary<string, double>
            {
                ["sumAreaU_W_per_K"] = outdoor.Sum(x => x.UncorrectedConductanceWattsPerKelvin),
                ["elementCount"] = outdoor.Length,
            },
            new Dictionary<string, string>(),
            new Dictionary<string, double>
            {
                ["L_e_W_per_K"] = outdoor.Sum(x => x.UncorrectedConductanceWattsPerKelvin),
            },
            "SI",
            "Equation (3) is the uncorrected direct-exterior sum. Case-specific corrected contributions are traced by equations (10) and (11)."));

        foreach (var space in detailedSpaces)
        {
            var input = detailedInputs.Single(x => x.SpaceId == space.SpaceId);
            entries.Add(new CalculationTraceEntry(
                $"B8110-TRN-EQ-006-{space.SpaceId}",
                B8110TransmissionReferences.Equation6,
                new Dictionary<string, double>
                {
                    ["sum_AU_W_per_K"] = input.ConditionedSideAreaConductanceWattsPerKelvin,
                    ["sum_lpsi_W_per_K"] = input.ConditionedSideLinearBridgeConductanceWattsPerKelvin,
                    ["sum_chi_W_per_K"] = input.ConditionedSidePointBridgeConductanceWattsPerKelvin,
                },
                new Dictionary<string, string> { ["spaceId"] = space.SpaceId },
                new Dictionary<string, double> { ["L_i_u_W_per_K"] = space.ConditionedSideConductanceWattsPerKelvin },
                "SI"));
            entries.Add(new CalculationTraceEntry(
                $"B8110-TRN-EQ-007-{space.SpaceId}",
                B8110TransmissionReferences.Equation7,
                new Dictionary<string, double>
                {
                    ["sum_AU_W_per_K"] = input.ExteriorSideAreaConductanceWattsPerKelvin,
                    ["sum_lpsi_W_per_K"] = input.ExteriorSideLinearBridgeConductanceWattsPerKelvin,
                    ["sum_chi_W_per_K"] = input.ExteriorSidePointBridgeConductanceWattsPerKelvin,
                },
                new Dictionary<string, string> { ["spaceId"] = space.SpaceId },
                new Dictionary<string, double> { ["L_u_e_W_per_K"] = space.ExteriorSideConductanceWattsPerKelvin },
                "SI"));
            entries.Add(new CalculationTraceEntry(
                $"B8110-TRN-EQ-005-{space.SpaceId}",
                B8110TransmissionReferences.Equation5,
                new Dictionary<string, double>
                {
                    ["cp_rho_Wh_per_m3K"] = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
                    ["n_L_u_per_h"] = input.AirChangeRatePerHour,
                    ["V_f_u_m3"] = input.FreeAirVolumeCubicMetres,
                },
                new Dictionary<string, string> { ["spaceId"] = space.SpaceId },
                new Dictionary<string, double> { ["L_V_u_e_W_per_K"] = space.ExteriorVentilationConductanceWattsPerKelvin },
                "SI"));
            entries.Add(new CalculationTraceEntry(
                $"B8110-TRN-EQ-004-{space.SpaceId}",
                B8110TransmissionReferences.Equation4,
                new Dictionary<string, double>
                {
                    ["L_i_u_W_per_K"] = space.ConditionedSideConductanceWattsPerKelvin,
                    ["L_u_e_W_per_K"] = space.ExteriorSideConductanceWattsPerKelvin,
                    ["L_V_u_e_W_per_K"] = space.ExteriorVentilationConductanceWattsPerKelvin,
                },
                new Dictionary<string, string> { ["spaceId"] = space.SpaceId },
                new Dictionary<string, double>
                {
                    ["L_u_W_per_K"] = space.EffectiveUnconditionedSpaceConductanceWattsPerKelvin,
                },
                "SI"));
        }

        entries.Add(new CalculationTraceEntry(
            "B8110-TRN-EQ-008",
            B8110TransmissionReferences.Equation8,
            new Dictionary<string, double>
            {
                ["linearBridgeCount"] = linear.Count,
            },
            new Dictionary<string, string>
            {
                ["negativePsiPolicy"] = options.NegativeLinearBridgePolicy.ToString(),
            },
            new Dictionary<string, double>
            {
                ["L_psi_W_per_K"] = explicitLinear,
            },
            "SI"));

        entries.Add(new CalculationTraceEntry(
            "B8110-TRN-EQ-009",
            B8110TransmissionReferences.Equation9,
            new Dictionary<string, double>
            {
                ["pointBridgeDefinitionCount"] = point.Count,
                ["pointBridgeInstanceCount"] = point.Sum(x => x.Count),
            },
            new Dictionary<string, string>(),
            new Dictionary<string, double>
            {
                ["L_chi_W_per_K"] = explicitPoint,
            },
            "SI"));

        if (options.ThermalBridgeMethod != ThermalBridgeCalculationMethod.ExplicitValues)
        {
            var refHeating = options.ThermalBridgeMethod == ThermalBridgeCalculationMethod.TemporaryPercentageDefault
                ? B8110TransmissionReferences.Equation12
                : B8110TransmissionReferences.Equation14;
            var refCooling = options.ThermalBridgeMethod == ThermalBridgeCalculationMethod.TemporaryPercentageDefault
                ? B8110TransmissionReferences.Equation13
                : B8110TransmissionReferences.Equation15;
            var totalArea = elements.Where(x => x.IncludedInExternalTransmission).Sum(x => x.AreaSquareMetres);
            entries.Add(DefaultBridgeTrace("B8110-TRN-BRIDGE-HEATING", refHeating, baseHeating, totalArea, bridgeHeating));
            entries.Add(DefaultBridgeTrace("B8110-TRN-BRIDGE-COOLING", refCooling, baseCooling, totalArea, bridgeCooling));
        }

        if (options.CalculationPath == TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors)
        {
            entries.Add(new CalculationTraceEntry(
                "B8110-TRN-EQ-010",
                B8110TransmissionReferences.Equation10,
                new Dictionary<string, double>
                {
                    ["sum_fAU_W_per_K"] = baseHeating,
                    ["L_bridge_W_per_K"] = bridgeHeating,
                },
                new Dictionary<string, string>
                {
                    ["thermalBridgeMethod"] = options.ThermalBridgeMethod.ToString(),
                    ["projectId"] = project.ProjectId.Value,
                },
                new Dictionary<string, double> { ["L_T_h_W_per_K"] = totalHeating },
                "SI"));
            entries.Add(new CalculationTraceEntry(
                "B8110-TRN-EQ-011",
                B8110TransmissionReferences.Equation11,
                new Dictionary<string, double>
                {
                    ["sum_fAU_W_per_K"] = baseCooling,
                    ["L_bridge_W_per_K"] = bridgeCooling,
                },
                new Dictionary<string, string>
                {
                    ["thermalBridgeMethod"] = options.ThermalBridgeMethod.ToString(),
                    ["projectId"] = project.ProjectId.Value,
                },
                new Dictionary<string, double> { ["L_T_c_W_per_K"] = totalCooling },
                "SI"));
        }
        else
        {
            entries.Add(new CalculationTraceEntry(
                "B8110-TRN-EQ-002",
                B8110TransmissionReferences.Equation2,
                new Dictionary<string, double>
                {
                    ["L_e_W_per_K"] = directHeating,
                    ["L_u_W_per_K"] = unconditionedHeating,
                    ["L_g_W_per_K"] = groundHeating,
                    ["L_psi_W_per_K"] = explicitLinear,
                    ["L_chi_W_per_K"] = explicitPoint,
                },
                new Dictionary<string, string> { ["projectId"] = project.ProjectId.Value },
                new Dictionary<string, double> { ["L_T_W_per_K"] = totalHeating },
                "SI"));
        }

        entries.Add(new CalculationTraceEntry(
            "B8110-TRN-EQ-104",
            B8110TransmissionReferences.Equation104,
            new Dictionary<string, double>
            {
                ["L_T_h_W_per_K"] = totalHeating,
                ["L_T_c_W_per_K"] = totalCooling,
                ["A_m2"] = geometry.DeclaredThermalEnvelopeAreaSquareMetres,
            },
            new Dictionary<string, string>(),
            new Dictionary<string, double>
            {
                ["U_m_h_W_per_m2K"] = totalHeating / geometry.DeclaredThermalEnvelopeAreaSquareMetres,
                ["U_m_c_W_per_m2K"] = totalCooling / geometry.DeclaredThermalEnvelopeAreaSquareMetres,
            },
            "SI",
            "The release exposes both heating and cooling normalizations for audit; final OIB indicator selection is deferred to the scenario orchestrator."));

        return new CalculationTrace(entries);
    }

    private static CalculationTraceEntry DefaultBridgeTrace(
        string stepId,
        IVANCALC.Eaw.Core.Normative.NormReference reference,
        double baseConductance,
        double area,
        double result)
    {
        var coefficient = reference.Equation is "(12)" or "(13)"
            ? TemporaryDefaultCoefficient
            : CatalogueDefaultCoefficient;
        var candidate = DefaultMultiplier * (coefficient - baseConductance / area) * baseConductance;
        var minimum = MinimumBridgeFraction * baseConductance;
        return new CalculationTraceEntry(
            stepId,
            reference,
            new Dictionary<string, double>
            {
                ["baseConductance_W_per_K"] = baseConductance,
                ["sumArea_m2"] = area,
                ["coefficient_W_per_m2K"] = coefficient,
                ["candidate_W_per_K"] = candidate,
                ["minimum_W_per_K"] = minimum,
            },
            new Dictionary<string, string>(),
            new Dictionary<string, double>
            {
                ["L_psi_plus_L_chi_W_per_K"] = result,
            },
            "SI");
    }

    private static bool IsExternalTransmissionBoundary(BoundaryType boundary) =>
        boundary is BoundaryType.OutdoorAir or BoundaryType.Ground or BoundaryType.UnconditionedSpace;

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
