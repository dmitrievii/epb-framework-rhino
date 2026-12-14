using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 5 geometry kernel. It consumes prepared areas and volumes; it does
/// not derive them from Rhino geometry or reinterpret B 1800 measurement rules.
/// </summary>
public sealed class B8110GeometryCalculator : IBuildingGeometryCalculator
{
    public BuildingGeometryCalculation Calculate(PreparedEawProject preparedProject)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-GEO-CALC-001",
                DiagnosticSeverity.Error,
                "B 8110 geometry calculation was not executed because prepared-project validation contains errors.",
                PropertyPath: "project",
                NormReference: B8110GeometryReferences.GeometrySection));
            return new BuildingGeometryCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        var building = project.Building;
        var referenceArea = ResolveBuildingReferenceArea(project);
        var boundaryAreas = ResolveBoundaryAreas(project);
        var resolvedEnvelopeArea = boundaryAreas
            .Where(x => x.ContributesToThermalEnvelope)
            .Sum(x => x.TotalAreaSquareMetres);

        var characteristicLength = building.ConditionedGrossVolumeCubicMetres /
                                   building.ThermalEnvelopeAreaSquareMetres;
        var compactness = building.ThermalEnvelopeAreaSquareMetres /
                          building.ConditionedGrossVolumeCubicMetres;

        var zones = project.UseZones
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(zone => ResolveZone(project, zone))
            .ToArray();

        foreach (var zone in zones.Where(x => x.ResolvedThermalEnvelopeAreaSquareMetres == 0.0))
        {
            diagnostics.Add(new Diagnostic(
                "EAW-GEO-CALC-002",
                DiagnosticSeverity.Information,
                $"Zone '{zone.ZoneId.Value}' has no directly assigned external thermal-envelope area; this is permitted for an internal zone but must be intentional.",
                zone.ZoneId.Value,
                $"useZones[{zone.ZoneId.Value}]",
                B8110GeometryReferences.GeometrySection));
        }

        var envelopeResidual = resolvedEnvelopeArea - building.ThermalEnvelopeAreaSquareMetres;
        var trace = BuildTrace(project, referenceArea, resolvedEnvelopeArea, characteristicLength, compactness);
        var result = new BuildingGeometryResult(
            building.ReferenceFloorAreaBasis,
            building.ConditionedGrossFloorAreaSquareMetres,
            building.ConditionedGrossVolumeCubicMetres,
            referenceArea,
            building.ThermalEnvelopeAreaSquareMetres,
            resolvedEnvelopeArea,
            envelopeResidual,
            characteristicLength,
            compactness,
            building.ThermalEnvelopeAreaSquareMetres / referenceArea,
            zones,
            boundaryAreas,
            trace);

        return new BuildingGeometryCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static double ResolveBuildingReferenceArea(EawProject project) =>
        project.Building.ReferenceFloorAreaBasis switch
        {
            ReferenceFloorAreaBasis.GrossFloorAreaFactor =>
                B8110ReferenceGeometryConventions.GrossFloorAreaReferenceFactor * project.Building.ConditionedGrossFloorAreaSquareMetres,
            ReferenceFloorAreaBasis.ConditionedNetFloorArea =>
                project.Building.ConditionedNetFloorAreaSquareMetres
                ?? throw new InvalidOperationException("Validated project is missing conditioned net floor area."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(project.Building.ReferenceFloorAreaBasis),
                project.Building.ReferenceFloorAreaBasis,
                "Unsupported reference-floor-area basis."),
        };

    private static double ResolveZoneReferenceArea(EawProject project, EawUseZone zone) =>
        project.Building.ReferenceFloorAreaBasis switch
        {
            ReferenceFloorAreaBasis.GrossFloorAreaFactor =>
                B8110ReferenceGeometryConventions.GrossFloorAreaReferenceFactor * zone.ConditionedGrossFloorAreaSquareMetres,
            ReferenceFloorAreaBasis.ConditionedNetFloorArea =>
                zone.ConditionedNetFloorAreaSquareMetres
                ?? throw new InvalidOperationException($"Validated zone '{zone.Id.Value}' is missing conditioned net floor area."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(project.Building.ReferenceFloorAreaBasis),
                project.Building.ReferenceFloorAreaBasis,
                "Unsupported reference-floor-area basis."),
        };

    private static ZoneGeometryResult ResolveZone(EawProject project, EawUseZone zone)
    {
        var envelopeArea = project.OpaqueElements
            .Where(x => x.ZoneId == zone.Id && IsThermalEnvelopeBoundary(x.BoundaryType))
            .Sum(x => x.AreaSquareMetres)
            + project.TransparentElements
                .Where(x => x.ZoneId == zone.Id && IsThermalEnvelopeBoundary(x.BoundaryType))
                .Sum(x => x.GrossAreaSquareMetres);

        double? characteristicLength = envelopeArea > 0.0
            ? zone.ConditionedGrossVolumeCubicMetres / envelopeArea
            : null;
        double? compactness = envelopeArea > 0.0
            ? envelopeArea / zone.ConditionedGrossVolumeCubicMetres
            : null;

        return new ZoneGeometryResult(
            zone.Id,
            zone.ConditionedGrossFloorAreaSquareMetres,
            zone.ConditionedGrossVolumeCubicMetres,
            ResolveZoneReferenceArea(project, zone),
            envelopeArea,
            characteristicLength,
            compactness);
    }

    private static IReadOnlyList<BoundaryAreaBreakdown> ResolveBoundaryAreas(EawProject project) =>
        Enum.GetValues<BoundaryType>()
            .OrderBy(x => x)
            .Select(boundary => new BoundaryAreaBreakdown(
                boundary,
                IsThermalEnvelopeBoundary(boundary),
                project.OpaqueElements.Where(x => x.BoundaryType == boundary).Sum(x => x.AreaSquareMetres),
                project.TransparentElements.Where(x => x.BoundaryType == boundary).Sum(x => x.GrossAreaSquareMetres)))
            .ToArray();

    private static bool IsThermalEnvelopeBoundary(BoundaryType boundaryType) =>
        boundaryType is BoundaryType.OutdoorAir or BoundaryType.Ground or BoundaryType.UnconditionedSpace;

    private static CalculationTrace BuildTrace(
        EawProject project,
        double referenceArea,
        double resolvedEnvelopeArea,
        double characteristicLength,
        double compactness)
    {
        var building = project.Building;
        var referenceAreaInputs = new Dictionary<string, double>
        {
            ["conditionedGrossFloorArea_m2"] = building.ConditionedGrossFloorAreaSquareMetres,
            ["grossFloorAreaFactor"] = B8110ReferenceGeometryConventions.GrossFloorAreaReferenceFactor,
        };
        if (building.ConditionedNetFloorAreaSquareMetres is { } conditionedNetFloorArea)
            referenceAreaInputs["conditionedNetFloorArea_m2"] = conditionedNetFloorArea;

        return new CalculationTrace(new CalculationTraceEntry[]
        {
            new(
                "B8110-GEO-REFERENCE-AREA",
                B8110GeometryReferences.GeometrySection,
                referenceAreaInputs,
                new Dictionary<string, string>
                {
                    ["buildingCategory"] = project.RegulatoryContext.BuildingCategory.ToString(),
                    ["referenceFloorAreaBasis"] = building.ReferenceFloorAreaBasis.ToString(),
                },
                new Dictionary<string, double>
                {
                    ["referenceFloorArea_m2"] = referenceArea,
                },
                "SI",
                "BF uses 0.8 × BGF for residential buildings and, by explicit project choice, either 0.8 × BGF or conditioned NGF for non-residential buildings."),
            new(
                "B8110-GEO-ENVELOPE-RESOLUTION",
                B8110GeometryReferences.GeometrySection,
                new Dictionary<string, double>
                {
                    ["declaredThermalEnvelopeArea_m2"] = building.ThermalEnvelopeAreaSquareMetres,
                },
                new Dictionary<string, string>
                {
                    ["includedBoundaries"] = "OutdoorAir;Ground;UnconditionedSpace",
                    ["excludedBoundaries"] = "ConditionedAdjacentZone;ConditionedAdjacentBuilding",
                },
                new Dictionary<string, double>
                {
                    ["resolvedThermalEnvelopeArea_m2"] = resolvedEnvelopeArea,
                    ["areaResidual_m2"] = resolvedEnvelopeArea - building.ThermalEnvelopeAreaSquareMetres,
                },
                "SI",
                "Opaque areas are net prepared areas; transparent openings are included with gross opening area."),
            new(
                "B8110-GEO-EQ-001",
                B8110GeometryReferences.CharacteristicLength,
                new Dictionary<string, double>
                {
                    ["V_m3"] = building.ConditionedGrossVolumeCubicMetres,
                    ["A_m2"] = building.ThermalEnvelopeAreaSquareMetres,
                },
                new Dictionary<string, string>(),
                new Dictionary<string, double>
                {
                    ["l_c_m"] = characteristicLength,
                    ["A_over_V_per_m"] = compactness,
                },
                "SI")
        });
    }

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
