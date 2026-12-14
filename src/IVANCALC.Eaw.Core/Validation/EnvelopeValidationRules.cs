using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Validation;

internal static class EnvelopeValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        if (c.Project.OpaqueElements.Count == 0 && c.Project.TransparentElements.Count == 0)
            c.Error("EAW-ENV-000", "At least one opaque or transparent envelope element is required.", null, "opaqueElements");

        var allElementIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in c.Project.OpaqueElements) ValidateOpaque(c, e, allElementIds);
        foreach (var e in c.Project.TransparentElements) ValidateTransparent(c, e, allElementIds);
        foreach (var e in c.Project.LinearThermalBridges) ValidateLinearBridge(c, e, allElementIds);
        foreach (var e in c.Project.PointThermalBridges) ValidatePointBridge(c, e, allElementIds);
        ValidateEnvelopeAreaClosure(c);
    }

    private static void RegisterElementId(ProjectValidationContext c, HashSet<string> ids, ElementId id, string kind)
    {
        c.RequireText(id.Value, "EAW-ENV-010", $"{kind} identifier is required.", id.Value, $"{kind}.id");
        if (!string.IsNullOrWhiteSpace(id.Value) && !ids.Add(id.Value))
            c.Error("EAW-ENV-011", $"Element identifier '{id.Value}' is duplicated across the envelope and thermal-bridge collections.", id.Value, $"{kind}.id");
    }

    private static void ValidateOpaque(ProjectValidationContext c, OpaqueEnvelopeElement e, HashSet<string> ids)
    {
        var id = e.Id.Value;
        RegisterElementId(c, ids, e.Id, "opaqueElements[]");
        c.RequireKnownZone(e.ZoneId.Value, id, $"opaqueElements[{id}].zoneId");
        c.RequireText(e.Name, "EAW-ENV-012", $"Opaque element '{id}' name is required.", id, $"opaqueElements[{id}].name");
        c.RequirePositive(e.AreaSquareMetres, "EAW-ENV-013", $"Opaque element '{id}' area must be positive.", id, $"opaqueElements[{id}].areaSquareMetres");
        c.RequirePositive(e.ThermalTransmittanceWattsPerSquareMetreKelvin, "EAW-ENV-014", $"Opaque element '{id}' U-value must be positive.", id, $"opaqueElements[{id}].thermalTransmittanceWattsPerSquareMetreKelvin");
        if (double.IsFinite(e.ThermalTransmittanceWattsPerSquareMetreKelvin) && e.ThermalTransmittanceWattsPerSquareMetreKelvin > 10.0)
            c.Warning("EAW-ENV-015", $"Opaque element '{id}' U-value exceeds 10 W/(m²·K); verify units and input preparation.", id, $"opaqueElements[{id}].thermalTransmittanceWattsPerSquareMetreKelvin");
        ValidateCorrectionFactors(c, id, e.TemperatureCorrectionFactorHeating, e.TemperatureCorrectionFactorCooling, "opaqueElements");
        if (e.MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin.HasValue)
            c.RequirePositive(e.MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin.Value, "EAW-ENV-017", $"Opaque element '{id}' heating U·f cap must be positive.", id, $"opaqueElements[{id}].maximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin");
        if (e.MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin.HasValue)
            c.RequirePositive(e.MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin.Value, "EAW-ENV-018", $"Opaque element '{id}' cooling U·f cap must be positive.", id, $"opaqueElements[{id}].maximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin");
        ValidateOrientation(c, id, e.AzimuthDegrees, e.TiltDegrees, "opaqueElements");
        if (e.BoundaryType is BoundaryType.ConditionedAdjacentZone or BoundaryType.ConditionedAdjacentBuilding)
            c.Warning("EAW-ENV-016", $"Opaque element '{id}' borders a conditioned space and normally should not contribute to the external thermal envelope; retain only when required by the selected zoning method.", id, $"opaqueElements[{id}].boundaryType");
        ProvenanceValidationRules.Validate(c, e.Provenance, id, $"opaqueElements[{id}].provenance", null);
    }

    private static void ValidateTransparent(ProjectValidationContext c, TransparentEnvelopeElement e, HashSet<string> ids)
    {
        var id = e.Id.Value;
        RegisterElementId(c, ids, e.Id, "transparentElements[]");
        c.RequireKnownZone(e.ZoneId.Value, id, $"transparentElements[{id}].zoneId");
        c.RequireText(e.Name, "EAW-WIN-001", $"Transparent element '{id}' name is required.", id, $"transparentElements[{id}].name");
        c.RequirePositive(e.GrossAreaSquareMetres, "EAW-WIN-002", $"Transparent element '{id}' gross area must be positive.", id, $"transparentElements[{id}].grossAreaSquareMetres");
        c.RequireRange(e.EffectiveGlazingFraction, 0.0, 1.0, "EAW-WIN-003", $"Transparent element '{id}' effective glazing fraction must be within 0..1.", id, $"transparentElements[{id}].effectiveGlazingFraction");
        if (e.EffectiveGlazingFraction == 0.0)
            c.Error("EAW-WIN-004", $"Transparent element '{id}' effective glazing fraction must be greater than zero.", id, $"transparentElements[{id}].effectiveGlazingFraction");
        c.RequirePositive(e.ThermalTransmittanceWattsPerSquareMetreKelvin, "EAW-WIN-005", $"Transparent element '{id}' U-value must be positive.", id, $"transparentElements[{id}].thermalTransmittanceWattsPerSquareMetreKelvin");
        c.RequireRange(e.SolarEnergyTransmittance, 0.0, 1.0, "EAW-WIN-006", $"Transparent element '{id}' g-value must be within 0..1.", id, $"transparentElements[{id}].solarEnergyTransmittance");
        if (e.SolarEnergyTransmittance == 0.0)
            c.Warning("EAW-WIN-007", $"Transparent element '{id}' has zero solar transmittance; verify whether it should instead be modeled as opaque.", id, $"transparentElements[{id}].solarEnergyTransmittance");
        ValidateCorrectionFactors(c, id, e.TemperatureCorrectionFactorHeating, e.TemperatureCorrectionFactorCooling, "transparentElements");
        ValidateOrientation(c, id, e.AzimuthDegrees, e.TiltDegrees, "transparentElements");
        if (e.BoundaryType == BoundaryType.Ground)
            c.Error("EAW-WIN-008", $"Transparent element '{id}' cannot use the ground boundary type.", id, $"transparentElements[{id}].boundaryType");
        ValidateShading(c, e);
        ProvenanceValidationRules.Validate(c, e.Provenance, id, $"transparentElements[{id}].provenance", null);
    }

    private static void ValidateShading(ProjectValidationContext c, TransparentEnvelopeElement e)
    {
        var id = e.Id.Value;
        var s = e.Shading;
        if (s is null)
        {
            c.Error("EAW-SHADE-001", $"Transparent element '{id}' requires a shading definition.", id, $"transparentElements[{id}].shading");
            return;
        }
        c.RequireRange(s.FixedShadingFactorHeating, 0.0, 1.0, "EAW-SHADE-002", $"Transparent element '{id}' heating shading factor must be within 0..1.", id, $"transparentElements[{id}].shading.fixedShadingFactorHeating");
        c.RequireRange(s.FixedShadingFactorCooling, 0.0, 1.0, "EAW-SHADE-003", $"Transparent element '{id}' cooling shading factor must be within 0..1.", id, $"transparentElements[{id}].shading.fixedShadingFactorCooling");
        if (s.TotalSolarEnergyTransmittanceActivated is { } activated)
        {
            c.RequireRange(activated, 0.0, 1.0, "EAW-SHADE-004", $"Transparent element '{id}' activated total solar transmittance must be within 0..1.0.", id, $"transparentElements[{id}].shading.totalSolarEnergyTransmittanceActivated");
            if (double.IsFinite(activated) && activated < 0.1 && string.IsNullOrWhiteSpace(s.LowTotalSolarEnergyTransmittanceJustification))
                c.Error("EAW-SHADE-011", $"Transparent element '{id}' uses g_tot below 0.10 without the justification required by B 8110-6-1 section 9.4.2.", id, $"transparentElements[{id}].shading.lowTotalSolarEnergyTransmittanceJustification");
            else if (double.IsFinite(activated) && activated < 0.1)
                c.Warning("EAW-SHADE-012", $"Transparent element '{id}' uses justified g_tot below the normative default minimum of 0.10.", id, $"transparentElements[{id}].shading.totalSolarEnergyTransmittanceActivated");
            if (double.IsFinite(activated) && activated > e.SolarEnergyTransmittance)
                c.Error("EAW-SHADE-005", $"Transparent element '{id}' activated total solar transmittance cannot exceed the unshaded g-value.", id, $"transparentElements[{id}].shading.totalSolarEnergyTransmittanceActivated");
        }
        else if (!string.IsNullOrWhiteSpace(s.LowTotalSolarEnergyTransmittanceJustification))
        {
            c.Warning("EAW-SHADE-013", $"Transparent element '{id}' supplies a low-g_tot justification although no activated g_tot is present.", id, $"transparentElements[{id}].shading.lowTotalSolarEnergyTransmittanceJustification");
        }
        if (s.ControlMode == ShadingControlMode.UserDefinedSchedule && s.UserDefinedActivationFraction is null)
            c.Error("EAW-SHADE-006", $"Transparent element '{id}' user-defined shading control requires a 12-month activation vector.", id, $"transparentElements[{id}].shading.userDefinedActivationFraction");
        if (c.Project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding &&
            s.ControlMode != ShadingControlMode.None && s.TotalSolarEnergyTransmittanceActivated is null)
            c.Error("EAW-SHADE-010", $"Transparent element '{id}' active movable-shading control requires g_tot for the non-residential cooling calculation.", id, $"transparentElements[{id}].shading.totalSolarEnergyTransmittanceActivated");
        if (s.ControlMode != ShadingControlMode.UserDefinedSchedule && s.UserDefinedActivationFraction is not null)
            c.Warning("EAW-SHADE-007", $"Transparent element '{id}' supplies a user-defined activation vector that is not used by control mode '{s.ControlMode}'.", id, $"transparentElements[{id}].shading.userDefinedActivationFraction");
        if (s.UserDefinedActivationFraction is { } schedule)
        {
            for (var i = 0; i < schedule.Count; i++)
                if (schedule[i] is < 0.0 or > 1.0)
                    c.Error("EAW-SHADE-008", $"Transparent element '{id}' shading activation fraction for month {i + 1} must be within 0..1.", id, $"transparentElements[{id}].shading.userDefinedActivationFraction[{i}]");
        }
        // Permanent geometric shading (Fs,H / Fs,C) is independent of movable-shading control.
        // ControlMode.None therefore remains valid with permanent obstructions. Only movable-control data are inconsistent here.
        if (s.ControlMode == ShadingControlMode.None &&
            (s.TotalSolarEnergyTransmittanceActivated.HasValue || s.UserDefinedActivationFraction is not null))
            c.Warning("EAW-SHADE-009", $"Transparent element '{id}' uses movable-shading control mode None but also supplies movable-control data.", id, $"transparentElements[{id}].shading");
    }

    private static void ValidateLinearBridge(ProjectValidationContext c, LinearThermalBridge e, HashSet<string> ids)
    {
        var id = e.Id.Value;
        RegisterElementId(c, ids, e.Id, "linearThermalBridges[]");
        c.RequireKnownZone(e.ZoneId.Value, id, $"linearThermalBridges[{id}].zoneId");
        c.RequireText(e.Name, "EAW-TB-001", $"Linear thermal bridge '{id}' name is required.", id, $"linearThermalBridges[{id}].name");
        c.RequireNonNegative(e.LengthMetres, "EAW-TB-002", $"Linear thermal bridge '{id}' length must be non-negative.", id, $"linearThermalBridges[{id}].lengthMetres");
        c.RequireFinite(e.LinearThermalTransmittanceWattsPerMetreKelvin, "EAW-TB-003", $"Linear thermal bridge '{id}' psi-value must be finite.", id, $"linearThermalBridges[{id}].linearThermalTransmittanceWattsPerMetreKelvin");
        if (double.IsFinite(e.LinearThermalTransmittanceWattsPerMetreKelvin) && Math.Abs(e.LinearThermalTransmittanceWattsPerMetreKelvin) > 5.0)
            c.Warning("EAW-TB-004", $"Linear thermal bridge '{id}' absolute psi-value exceeds 5 W/(m·K); verify units and reference dimensions.", id, $"linearThermalBridges[{id}].linearThermalTransmittanceWattsPerMetreKelvin");
        if (e.LengthMetres == 0.0)
            c.Warning("EAW-TB-005", $"Linear thermal bridge '{id}' has zero length and contributes no heat transfer.", id, $"linearThermalBridges[{id}].lengthMetres");
        ProvenanceValidationRules.Validate(c, e.Provenance, id, $"linearThermalBridges[{id}].provenance", null);
    }

    private static void ValidatePointBridge(ProjectValidationContext c, PointThermalBridge e, HashSet<string> ids)
    {
        var id = e.Id.Value;
        RegisterElementId(c, ids, e.Id, "pointThermalBridges[]");
        c.RequireKnownZone(e.ZoneId.Value, id, $"pointThermalBridges[{id}].zoneId");
        c.RequireText(e.Name, "EAW-TB-010", $"Point thermal bridge '{id}' name is required.", id, $"pointThermalBridges[{id}].name");
        if (e.Count < 0)
            c.Error("EAW-TB-011", $"Point thermal bridge '{id}' count must be non-negative.", id, $"pointThermalBridges[{id}].count");
        c.RequireFinite(e.PointThermalTransmittanceWattsPerKelvin, "EAW-TB-012", $"Point thermal bridge '{id}' chi-value must be finite.", id, $"pointThermalBridges[{id}].pointThermalTransmittanceWattsPerKelvin");
        if (double.IsFinite(e.PointThermalTransmittanceWattsPerKelvin) && Math.Abs(e.PointThermalTransmittanceWattsPerKelvin) > 20.0)
            c.Warning("EAW-TB-013", $"Point thermal bridge '{id}' absolute chi-value exceeds 20 W/K; verify units and reference dimensions.", id, $"pointThermalBridges[{id}].pointThermalTransmittanceWattsPerKelvin");
        if (e.Count == 0)
            c.Warning("EAW-TB-014", $"Point thermal bridge '{id}' has zero count and contributes no heat transfer.", id, $"pointThermalBridges[{id}].count");
        ProvenanceValidationRules.Validate(c, e.Provenance, id, $"pointThermalBridges[{id}].provenance", null);
    }

    private static void ValidateCorrectionFactors(ProjectValidationContext c, string id, double heating, double cooling, string collection)
    {
        c.RequireRange(heating, 0.0, 1.0, "EAW-ENV-020", $"Element '{id}' heating temperature-correction factor must be within 0..1.", id, $"{collection}[{id}].temperatureCorrectionFactorHeating");
        c.RequireRange(cooling, 0.0, 1.0, "EAW-ENV-021", $"Element '{id}' cooling temperature-correction factor must be within 0..1.", id, $"{collection}[{id}].temperatureCorrectionFactorCooling");
    }

    private static void ValidateOrientation(ProjectValidationContext c, string id, double azimuth, double tilt, string collection)
    {
        if (!double.IsFinite(azimuth))
            c.Error("EAW-GEO-010", $"Element '{id}' azimuth must be finite.", id, $"{collection}[{id}].azimuthDegrees");
        else if (azimuth < 0.0 || azimuth >= 360.0)
            c.Warning("EAW-GEO-012", $"Element '{id}' azimuth will be normalized to the interval [0,360).", id, $"{collection}[{id}].azimuthDegrees");
        c.RequireRange(tilt, 0.0, 90.0, "EAW-GEO-011", $"Element '{id}' tilt must be within 0..90 degrees from horizontal.", id, $"{collection}[{id}].tiltDegrees");
    }

    private static void ValidateEnvelopeAreaClosure(ProjectValidationContext c)
    {
        if (c.Project.Building is null) return;
        var countedArea = c.Project.OpaqueElements
            .Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding)
            .Sum(x => x.AreaSquareMetres)
            + c.Project.TransparentElements
                .Where(x => x.BoundaryType is not BoundaryType.ConditionedAdjacentZone and not BoundaryType.ConditionedAdjacentBuilding)
                .Sum(x => x.GrossAreaSquareMetres);
        var expected = c.Project.Building.ThermalEnvelopeAreaSquareMetres;
        if (c.ApproximatelyEqual(countedArea, expected, c.Options.AggregateAreaAbsoluteToleranceSquareMetres)) return;
        var message = $"Sum of external opaque and transparent areas ({countedArea:G17} m²) does not match declared thermal-envelope area ({expected:G17} m²).";
        if (c.Options.TreatEnvelopeAreaMismatchAsError) c.Error("EAW-GEO-022", message, null, "building.thermalEnvelopeAreaSquareMetres");
        else c.Warning("EAW-GEO-022", message, null, "building.thermalEnvelopeAreaSquareMetres");
    }
}
