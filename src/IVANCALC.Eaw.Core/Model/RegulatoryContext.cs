using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Model;

public sealed record RegulatoryContext(
    string CountryCode,
    string BundeslandCode,
    NormativeProfileId NormativeProfileId,
    string NormPackageEdition,
    DateOnly AssessmentDate,
    AssessmentType AssessmentType,
    BuildingCategory BuildingCategory);

/// <summary>
/// Prepared climate-location identity. CadastralCommunityNumber is the preferred lookup key for
/// Austrian site climate; coordinates are retained for evidence and future spatial lookup services.
/// </summary>
public sealed record ClimateLocation(
    string Municipality,
    string? PostalCode,
    double ElevationMetres,
    ClimateRegion ClimateRegion,
    int? CadastralCommunityNumber = null,
    double? LatitudeDegrees = null,
    double? LongitudeDegrees = null);

/// <summary>Aggregate building dimensions used as independent closure checks against zone and envelope inputs.</summary>
public sealed record BuildingDefinition(
    string Name,
    double ConditionedGrossFloorAreaSquareMetres,
    double ConditionedGrossVolumeCubicMetres,
    double ThermalEnvelopeAreaSquareMetres,
    int NumberOfConditionedStoreys,
    ValueProvenance? Provenance = null,
    ReferenceFloorAreaBasis ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.GrossFloorAreaFactor,
    double? ConditionedNetFloorAreaSquareMetres = null,
    int? NumberOfDwellingUnits = null);
