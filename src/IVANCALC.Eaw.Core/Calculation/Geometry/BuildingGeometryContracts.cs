using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.Geometry;

/// <summary>Opaque and transparent areas assigned to one geometric boundary class.</summary>
public sealed record BoundaryAreaBreakdown(
    BoundaryType BoundaryType,
    bool ContributesToThermalEnvelope,
    double OpaqueAreaSquareMetres,
    double TransparentAreaSquareMetres)
{
    public double TotalAreaSquareMetres => OpaqueAreaSquareMetres + TransparentAreaSquareMetres;
}

/// <summary>Resolved B 8110 geometry for one use zone.</summary>
public sealed record ZoneGeometryResult(
    ZoneId ZoneId,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    double ReferenceFloorAreaSquareMetres,
    double ResolvedThermalEnvelopeAreaSquareMetres,
    double? CharacteristicLengthMetres,
    double? CompactnessPerMetre);

/// <summary>
/// Immutable geometry output used by all later B 8110-6-1 kernels. The characteristic length uses
/// the declared, strictly validated building volume and thermal-envelope area. Resolved element area
/// and its residual are retained as independent audit quantities.
/// </summary>
public sealed record BuildingGeometryResult(
    ReferenceFloorAreaBasis ReferenceFloorAreaBasis,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    double ReferenceFloorAreaSquareMetres,
    double DeclaredThermalEnvelopeAreaSquareMetres,
    double ResolvedThermalEnvelopeAreaSquareMetres,
    double EnvelopeAreaResidualSquareMetres,
    double CharacteristicLengthMetres,
    double CompactnessPerMetre,
    double EnvelopeToReferenceFloorAreaRatio,
    IReadOnlyList<ZoneGeometryResult> Zones,
    IReadOnlyList<BoundaryAreaBreakdown> BoundaryAreas,
    CalculationTrace Trace);

/// <summary>
/// Non-throwing calculation envelope suitable for CLI and Grasshopper. Result is null when prepared
/// project validation contains an error.
/// </summary>
public sealed record BuildingGeometryCalculation(
    BuildingGeometryResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Normative geometry service contract independent of a specific user interface.</summary>
public interface IBuildingGeometryCalculator
{
    BuildingGeometryCalculation Calculate(PreparedEawProject preparedProject);
}
