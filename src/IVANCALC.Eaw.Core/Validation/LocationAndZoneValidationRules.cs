using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

internal static class LocationAndZoneValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        ValidateLocation(c);
        ValidateBuilding(c);
        ValidateZones(c);
        ValidateAggregateClosure(c);
    }

    private static void ValidateLocation(ProjectValidationContext c)
    {
        var l = c.Project.Location;
        if (l is null)
        {
            c.Error("EAW-CLIM-001", "Climate location is required.", null, "location");
            return;
        }
        c.RequireText(l.Municipality, "EAW-CLIM-002", "Municipality is required.", null, "location.municipality");
        c.RequireRange(l.ElevationMetres, -500.0, 5000.0, "EAW-CLIM-003", "Elevation must be finite and within -500..5000 m.", null, "location.elevationMetres");
        if (l.CadastralCommunityNumber.HasValue && l.CadastralCommunityNumber <= 0)
            c.Error("EAW-CLIM-004", "Cadastral community number must be positive.", null, "location.cadastralCommunityNumber");
        if (l.LatitudeDegrees.HasValue != l.LongitudeDegrees.HasValue)
            c.Error("EAW-CLIM-005", "Latitude and longitude must either both be specified or both be omitted.", null, "location");
        if (l.LatitudeDegrees is { } lat)
            c.RequireRange(lat, -90.0, 90.0, "EAW-CLIM-006", "Latitude must be within -90..90 degrees.", null, "location.latitudeDegrees");
        if (l.LongitudeDegrees is { } lon)
            c.RequireRange(lon, -180.0, 180.0, "EAW-CLIM-007", "Longitude must be within -180..180 degrees.", null, "location.longitudeDegrees");
        if (!l.CadastralCommunityNumber.HasValue)
            c.Warning("EAW-CLIM-008", "No cadastral community number is supplied; site-climate lookup cannot be reproduced until a KGNR is assigned.", null, "location.cadastralCommunityNumber");
    }

    private static void ValidateBuilding(ProjectValidationContext c)
    {
        var b = c.Project.Building;
        if (b is null)
        {
            c.Error("EAW-GEO-000", "Building definition is required.", null, "building");
            return;
        }
        c.RequireText(b.Name, "EAW-GEO-004", "Building name is required.", null, "building.name");
        c.RequirePositive(b.ConditionedGrossFloorAreaSquareMetres, "EAW-GEO-001", "Conditioned gross floor area must be positive.", null, "building.conditionedGrossFloorAreaSquareMetres");
        c.RequirePositive(b.ConditionedGrossVolumeCubicMetres, "EAW-GEO-002", "Conditioned gross volume must be positive.", null, "building.conditionedGrossVolumeCubicMetres");
        c.RequirePositive(b.ThermalEnvelopeAreaSquareMetres, "EAW-GEO-003", "Thermal envelope area must be positive.", null, "building.thermalEnvelopeAreaSquareMetres");
        if (b.NumberOfConditionedStoreys <= 0)
            c.Error("EAW-GEO-005", "Number of conditioned storeys must be positive.", null, "building.numberOfConditionedStoreys");
        if (b.NumberOfDwellingUnits is <= 0)
            c.Error("EAW-GEO-023", "Number of dwelling units must be positive when supplied.", null, "building.numberOfDwellingUnits");
        if (c.Project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && b.NumberOfDwellingUnits.HasValue)
            c.Warning("EAW-GEO-024", "Dwelling-unit count is supplied for a non-residential building and will not be used.", null, "building.numberOfDwellingUnits");
        ProvenanceValidationRules.Validate(c, b.Provenance, null, "building.provenance", null);
    }

    private static void ValidateZones(ProjectValidationContext c)
    {
        if (c.Project.UseZones.Count == 0)
        {
            c.Error("EAW-ZONE-001", "At least one use zone is required.", null, "useZones");
            return;
        }

        foreach (var z in c.Project.UseZones)
        {
            var id = z.Id.Value;
            c.RequireText(id, "EAW-ZONE-002", "Zone identifier is required.", id, "useZones[].id");
            if (!string.IsNullOrWhiteSpace(id) && !c.ZoneIds.Add(id))
                c.Error("EAW-ZONE-003", $"Duplicate zone identifier '{id}'.", id, "useZones[].id");
            c.RequireText(z.Name, "EAW-ZONE-004", $"Zone '{id}' name is required.", id, $"useZones[{id}].name");
            c.RequireText(z.UsageProfileId.Value, "EAW-ZONE-005", $"Zone '{id}' usage profile identifier is required.", id, $"useZones[{id}].usageProfileId");
            c.RequirePositive(z.ConditionedGrossFloorAreaSquareMetres, "EAW-ZONE-006", $"Zone '{id}' floor area must be positive.", id, $"useZones[{id}].conditionedGrossFloorAreaSquareMetres");
            c.RequirePositive(z.ConditionedGrossVolumeCubicMetres, "EAW-ZONE-007", $"Zone '{id}' volume must be positive.", id, $"useZones[{id}].conditionedGrossVolumeCubicMetres");
            if (!z.IsConditioned)
                c.Error("EAW-ZONE-008", $"Zone '{id}' must be heated, cooled, or both.", id, $"useZones[{id}]");
            if (z.ConstructionMassClass == ConstructionMassClass.ExplicitHeatCapacity)
            {
                if (!z.EffectiveHeatCapacityKiloJoulesPerKelvin.HasValue || !double.IsFinite(z.EffectiveHeatCapacityKiloJoulesPerKelvin.Value) || z.EffectiveHeatCapacityKiloJoulesPerKelvin.Value <= 0.0)
                    c.Error("EAW-ZONE-009", $"Zone '{id}' requires a positive explicit heat capacity.", id, $"useZones[{id}].effectiveHeatCapacityKiloJoulesPerKelvin");
            }
            else if (z.EffectiveHeatCapacityKiloJoulesPerKelvin.HasValue)
            {
                c.Warning("EAW-ZONE-011", $"Zone '{id}' supplies explicit heat capacity although its mass class is '{z.ConstructionMassClass}'; the later solver must ignore the explicit value.", id, $"useZones[{id}].effectiveHeatCapacityKiloJoulesPerKelvin");
            }
            ProvenanceValidationRules.Validate(c, z.Provenance, id, $"useZones[{id}].provenance", null);
        }
    }

    private static void ValidateAggregateClosure(ProjectValidationContext c)
    {
        if (c.Project.Building is null || c.Project.UseZones.Count == 0) return;
        var area = c.Project.UseZones.Sum(x => x.ConditionedGrossFloorAreaSquareMetres);
        var volume = c.Project.UseZones.Sum(x => x.ConditionedGrossVolumeCubicMetres);
        var b = c.Project.Building;
        if (!c.ApproximatelyEqual(area, b.ConditionedGrossFloorAreaSquareMetres, c.Options.AggregateAreaAbsoluteToleranceSquareMetres))
            c.Error("EAW-GEO-020", $"Sum of zone floor areas ({area:G17} m²) does not match building floor area ({b.ConditionedGrossFloorAreaSquareMetres:G17} m²).", null, "building.conditionedGrossFloorAreaSquareMetres");
        if (!c.ApproximatelyEqual(volume, b.ConditionedGrossVolumeCubicMetres, c.Options.AggregateVolumeAbsoluteToleranceCubicMetres))
            c.Error("EAW-GEO-021", $"Sum of zone volumes ({volume:G17} m³) does not match building volume ({b.ConditionedGrossVolumeCubicMetres:G17} m³).", null, "building.conditionedGrossVolumeCubicMetres");
    }
}
