using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;

/// <summary>
/// Shared B 8110/H 5057 reference-geometry conventions. The ventilation reference volume is the
/// zone reference floor area multiplied by the standard 2.6 m room height, not the conditioned gross volume.
/// </summary>
public static class B8110ReferenceGeometryConventions
{
    public const double GrossFloorAreaReferenceFactor = 0.8;
    public const double StandardRoomHeightMetres = 2.6;

    public static double ReferenceFloorAreaFromGrossFloorArea(double grossFloorAreaSquareMetres)
    {
        if (!double.IsFinite(grossFloorAreaSquareMetres) || grossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(grossFloorAreaSquareMetres));
        return GrossFloorAreaReferenceFactor * grossFloorAreaSquareMetres;
    }

    public static double VentilationReferenceVolumeFromReferenceFloorArea(double referenceFloorAreaSquareMetres)
    {
        if (!double.IsFinite(referenceFloorAreaSquareMetres) || referenceFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(referenceFloorAreaSquareMetres));
        return referenceFloorAreaSquareMetres * StandardRoomHeightMetres;
    }

    public static double ResolveZoneReferenceFloorAreaSquareMetres(EawProject project, EawUseZone zone)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(zone);
        return project.Building.ReferenceFloorAreaBasis switch
        {
            ReferenceFloorAreaBasis.GrossFloorAreaFactor =>
                ReferenceFloorAreaFromGrossFloorArea(zone.ConditionedGrossFloorAreaSquareMetres),
            ReferenceFloorAreaBasis.ConditionedNetFloorArea =>
                zone.ConditionedNetFloorAreaSquareMetres
                ?? throw new InvalidOperationException($"Validated zone '{zone.Id.Value}' is missing conditioned net floor area."),
            _ => throw new ArgumentOutOfRangeException(
                nameof(project.Building.ReferenceFloorAreaBasis),
                project.Building.ReferenceFloorAreaBasis,
                "Unsupported reference-floor-area basis."),
        };
    }

    public static double ResolveZoneVentilationReferenceVolumeCubicMetres(EawProject project, EawUseZone zone) =>
        VentilationReferenceVolumeFromReferenceFloorArea(ResolveZoneReferenceFloorAreaSquareMetres(project, zone));
}
