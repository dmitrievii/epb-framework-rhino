using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

/// <summary>
/// Validation of the B 8110-6-1 reference-floor-area choice. Residential buildings always use
/// BF = 0.8 × BGF. A non-residential building may use either the same rule or a prepared
/// conditioned net floor area, in which case every use zone must provide its net area and the
/// zonal values must close to the building value.
/// </summary>
internal static class GeometryReferenceAreaValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        var building = c.Project.Building;
        var regulatory = c.Project.RegulatoryContext;
        if (building is null || regulatory is null)
            return;

        if (!Enum.IsDefined(building.ReferenceFloorAreaBasis))
        {
            c.Error(
                "EAW-GEO-038",
                $"Unsupported reference-floor-area basis value '{building.ReferenceFloorAreaBasis}'.",
                null,
                "building.referenceFloorAreaBasis");
            return;
        }

        var isNonResidential = regulatory.BuildingCategory == BuildingCategory.NonResidentialBuilding;
        if (!isNonResidential && building.ReferenceFloorAreaBasis != ReferenceFloorAreaBasis.GrossFloorAreaFactor)
        {
            c.Error(
                "EAW-GEO-030",
                "Residential buildings must use the normative gross-floor-area factor BF = 0.8 × BGF.",
                null,
                "building.referenceFloorAreaBasis");
        }

        if (building.ReferenceFloorAreaBasis == ReferenceFloorAreaBasis.ConditionedNetFloorArea)
        {
            if (!isNonResidential)
                return;

            if (!building.ConditionedNetFloorAreaSquareMetres.HasValue ||
                !double.IsFinite(building.ConditionedNetFloorAreaSquareMetres.Value) ||
                building.ConditionedNetFloorAreaSquareMetres.Value <= 0.0)
            {
                c.Error(
                    "EAW-GEO-031",
                    "The conditioned-net-floor-area method requires a positive building NGF.",
                    null,
                    "building.conditionedNetFloorAreaSquareMetres");
                return;
            }

            if (building.ConditionedNetFloorAreaSquareMetres.Value > building.ConditionedGrossFloorAreaSquareMetres)
            {
                c.Error(
                    "EAW-GEO-032",
                    "Conditioned net floor area cannot exceed conditioned gross floor area.",
                    null,
                    "building.conditionedNetFloorAreaSquareMetres");
            }

            ValidateZoneNetAreas(c, building.ConditionedNetFloorAreaSquareMetres.Value);
            return;
        }

        if (building.ConditionedNetFloorAreaSquareMetres.HasValue)
        {
            c.Warning(
                "EAW-GEO-033",
                "A conditioned net floor area is supplied but the selected BF basis uses 0.8 × BGF; the NGF value is not used.",
                null,
                "building.conditionedNetFloorAreaSquareMetres");
        }

        foreach (var zone in c.Project.UseZones.Where(x => x.ConditionedNetFloorAreaSquareMetres.HasValue))
        {
            c.Warning(
                "EAW-GEO-034",
                $"Zone '{zone.Id.Value}' supplies a conditioned net floor area that is not used by the selected BF basis.",
                zone.Id.Value,
                $"useZones[{zone.Id.Value}].conditionedNetFloorAreaSquareMetres");
        }
    }

    private static void ValidateZoneNetAreas(ProjectValidationContext c, double buildingNetArea)
    {
        var complete = true;
        foreach (var zone in c.Project.UseZones)
        {
            var value = zone.ConditionedNetFloorAreaSquareMetres;
            if (!value.HasValue || !double.IsFinite(value.Value) || value.Value <= 0.0)
            {
                complete = false;
                c.Error(
                    "EAW-GEO-035",
                    $"Zone '{zone.Id.Value}' requires a positive conditioned net floor area for the selected BF basis.",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}].conditionedNetFloorAreaSquareMetres");
                continue;
            }

            if (value.Value > zone.ConditionedGrossFloorAreaSquareMetres)
            {
                c.Error(
                    "EAW-GEO-036",
                    $"Zone '{zone.Id.Value}' net floor area cannot exceed its gross floor area.",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}].conditionedNetFloorAreaSquareMetres");
            }
        }

        if (!complete)
            return;

        var zoneSum = c.Project.UseZones.Sum(x => x.ConditionedNetFloorAreaSquareMetres!.Value);
        if (!c.ApproximatelyEqual(zoneSum, buildingNetArea, c.Options.AggregateAreaAbsoluteToleranceSquareMetres))
        {
            c.Error(
                "EAW-GEO-037",
                $"Sum of zone conditioned net floor areas ({zoneSum:G17} m²) does not match the building value ({buildingNetArea:G17} m²).",
                null,
                "building.conditionedNetFloorAreaSquareMetres");
        }
    }
}
