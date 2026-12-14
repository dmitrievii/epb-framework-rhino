using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

internal static class AirAndVentilationValidationRules
{
    public static void Evaluate(ProjectValidationContext c)
    {
        ValidateAirTightness(c);
        ValidateVentilation(c);
    }

    private static void ValidateAirTightness(ProjectValidationContext c)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var zoneAssignmentCounts = c.ZoneIds.ToDictionary(x => x, _ => 0, StringComparer.Ordinal);
        foreach (var a in c.Project.AirTightnessDefinitions)
        {
            var id = a.Id.Value;
            c.RequireText(id, "EAW-AIR-001", "Air-tightness definition identifier is required.", id, "airTightnessDefinitions[].id");
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                c.Error("EAW-AIR-002", $"Duplicate air-tightness definition identifier '{id}'.", id, "airTightnessDefinitions[].id");
            ValidateZoneList(c, a.ZoneIds, id, "airTightnessDefinitions", zoneAssignmentCounts);
            c.RequirePositive(a.AirChangeRateAt50PascalPerHour, "EAW-AIR-003", $"Air-tightness definition '{id}' n50 must be positive.", id, $"airTightnessDefinitions[{id}].airChangeRateAt50PascalPerHour");
            if (double.IsFinite(a.AirChangeRateAt50PascalPerHour) && a.AirChangeRateAt50PascalPerHour > 20.0)
                c.Warning("EAW-AIR-004", $"Air-tightness definition '{id}' n50 exceeds 20 1/h; verify the input and units.", id, $"airTightnessDefinitions[{id}].airChangeRateAt50PascalPerHour");
            c.RequirePositive(a.ReferenceVolumeCubicMetres, "EAW-AIR-005", $"Air-tightness definition '{id}' reference volume must be positive.", id, $"airTightnessDefinitions[{id}].referenceVolumeCubicMetres");
            var airZoneIds = a.ZoneIds ?? Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>();
            var expectedVolume = c.Project.UseZones.Where(z => airZoneIds.Contains(z.Id)).Sum(z => z.ConditionedGrossVolumeCubicMetres);
            if (expectedVolume > 0.0 && !c.ApproximatelyEqual(a.ReferenceVolumeCubicMetres, expectedVolume, c.Options.AggregateVolumeAbsoluteToleranceCubicMetres))
            {
                var message = $"Air-tightness definition '{id}' reference volume ({a.ReferenceVolumeCubicMetres:G17} m³) does not match the sum of assigned zone volumes ({expectedVolume:G17} m³).";
                if (c.Options.TreatAirTightnessVolumeMismatchAsError) c.Error("EAW-AIR-006", message, id, $"airTightnessDefinitions[{id}].referenceVolumeCubicMetres");
                else c.Warning("EAW-AIR-006", message, id, $"airTightnessDefinitions[{id}].referenceVolumeCubicMetres");
            }
            ProvenanceValidationRules.Validate(c, a.Provenance, id, $"airTightnessDefinitions[{id}].provenance", a.EvidenceType);
        }
        CheckCoverage(c, zoneAssignmentCounts, c.Options.RequireEveryZoneToHaveAirTightnessDefinition, "EAW-AIR-010", "EAW-AIR-011", "air-tightness");
    }

    private static void ValidateVentilation(ProjectValidationContext c)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var zoneAssignmentCounts = c.ZoneIds.ToDictionary(x => x, _ => 0, StringComparer.Ordinal);
        foreach (var v in c.Project.VentilationDefinitions)
        {
            var id = v.Id.Value;
            var path = $"ventilationDefinitions[{id}]";
            c.RequireText(id, "EAW-VENT-001", "Ventilation definition identifier is required.", id, "ventilationDefinitions[].id");
            if (!string.IsNullOrWhiteSpace(id) && !ids.Add(id))
                c.Error("EAW-VENT-002", $"Duplicate ventilation definition identifier '{id}'.", id, "ventilationDefinitions[].id");
            ValidateZoneList(c, v.ZoneIds, id, "ventilationDefinitions", zoneAssignmentCounts);
            c.RequirePositive(v.HygienicAirChangeRatePerHour, "EAW-VENT-003", $"Ventilation definition '{id}' hygienic air-change rate must be positive.", id, $"{path}.hygienicAirChangeRatePerHour");
            c.RequireRange(v.MechanicalVentilatedVolumeFraction, 0.0, 1.0, "EAW-VENT-013", $"Ventilation definition '{id}' mechanical volume fraction must be within 0..1.", id, $"{path}.mechanicalVentilatedVolumeFraction");
            c.RequireRange(v.HeatRecoveryDuctCorrectionFactor, 0.0, 1.0, "EAW-VENT-014", $"Ventilation definition '{id}' heat-recovery duct correction factor must be within 0..1.", id, $"{path}.heatRecoveryDuctCorrectionFactor");
            c.RequireRange(v.GroundHeatExchangerEfficiencyHeating, 0.0, 1.0, "EAW-VENT-015", $"Ventilation definition '{id}' heating ground-heat-exchanger efficiency must be within 0..1.", id, $"{path}.groundHeatExchangerEfficiencyHeating");
            c.RequireRange(v.GroundHeatExchangerEfficiencyCooling, -1.0, 1.0, "EAW-VENT-016", $"Ventilation definition '{id}' cooling ground-heat-exchanger efficiency must be within -1..1.", id, $"{path}.groundHeatExchangerEfficiencyCooling");

            if (v.HeatRecoveryTemperatureEfficiency is { } eta)
                c.RequireRange(eta, 0.0, 1.0, "EAW-VENT-008", $"Ventilation definition '{id}' heat-recovery temperature efficiency must be within 0..1.", id, $"{path}.heatRecoveryTemperatureEfficiency");
            if (v.HeatRecoveryMoistureEfficiency is { } etaX)
                c.RequireRange(etaX, 0.0, 1.0, "EAW-VENT-017", $"Ventilation definition '{id}' heat-recovery moisture efficiency must be within 0..1.", id, $"{path}.heatRecoveryMoistureEfficiency");

            if (v.Mode == VentilationMode.Natural)
            {
                if (v.MechanicalAirFlowCubicMetresPerHour is { } flow && Math.Abs(flow) > 1e-12)
                    c.Error("EAW-VENT-004", $"Natural ventilation definition '{id}' must not specify mechanical airflow.", id, $"{path}.mechanicalAirFlowCubicMetresPerHour");
                if (v.HeatRecoveryTemperatureEfficiency is { } efficiency && Math.Abs(efficiency) > 1e-12)
                    c.Error("EAW-VENT-005", $"Natural ventilation definition '{id}' must not specify heat-recovery efficiency.", id, $"{path}.heatRecoveryTemperatureEfficiency");
                if (v.HeatRecoveryMoistureEfficiency is { } moisture && Math.Abs(moisture) > 1e-12)
                    c.Error("EAW-VENT-018", $"Natural ventilation definition '{id}' must not specify moisture-recovery efficiency.", id, $"{path}.heatRecoveryMoistureEfficiency");
                if (Math.Abs(v.MechanicalVentilatedVolumeFraction) > 1e-12)
                    c.Error("EAW-VENT-019", $"Natural ventilation definition '{id}' must have zero mechanically ventilated volume fraction.", id, $"{path}.mechanicalVentilatedVolumeFraction");
                if (v.SummerBypassAvailable)
                    c.Error("EAW-VENT-006", $"Natural ventilation definition '{id}' cannot provide a mechanical summer bypass.", id, $"{path}.summerBypassAvailable");
            }
            else
            {
                var airflowMayBeResolvedByH5057 =
                    c.Project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                    && c.Options.AllowNonResidentialMechanicalAirflowToBeResolvedByH5057;
                if ((!v.MechanicalAirFlowCubicMetresPerHour.HasValue
                     || !double.IsFinite(v.MechanicalAirFlowCubicMetresPerHour.Value)
                     || v.MechanicalAirFlowCubicMetresPerHour.Value <= 0.0)
                    && !airflowMayBeResolvedByH5057)
                    c.Error("EAW-VENT-007", $"Mechanical or mixed ventilation definition '{id}' requires positive mechanical airflow unless a non-residential H 5057 RLT route resolves the airflow.", id, $"{path}.mechanicalAirFlowCubicMetresPerHour");
                if (v.Mode == VentilationMode.Mechanical && Math.Abs(v.MechanicalVentilatedVolumeFraction - 1.0) > 1e-12)
                    c.Error("EAW-VENT-020", $"Fully mechanical ventilation definition '{id}' must have mechanically ventilated volume fraction 1.0; use Mixed for partial coverage.", id, $"{path}.mechanicalVentilatedVolumeFraction");
                if (v.Mode == VentilationMode.Mixed && (v.MechanicalVentilatedVolumeFraction <= 0.0 || v.MechanicalVentilatedVolumeFraction >= 1.0))
                    c.Error("EAW-VENT-021", $"Mixed ventilation definition '{id}' requires a mechanical volume fraction strictly between zero and one.", id, $"{path}.mechanicalVentilatedVolumeFraction");
                if (v.SummerBypassAvailable && !v.HeatRecoveryTemperatureEfficiency.HasValue)
                    c.Warning("EAW-VENT-009", $"Ventilation definition '{id}' declares a summer bypass but no heat-recovery efficiency.", id, $"{path}.summerBypassAvailable");
                if (!v.HeatRecoveryTemperatureEfficiency.HasValue &&
                    (v.HeatRecoveryMoistureEfficiency.HasValue || Math.Abs(v.GroundHeatExchangerEfficiencyHeating) > 1e-12 || Math.Abs(v.GroundHeatExchangerEfficiencyCooling) > 1e-12))
                    c.Error("EAW-VENT-022", $"Ventilation definition '{id}' cannot combine moisture recovery or a ground heat exchanger with a missing heat-recovery temperature efficiency.", id, path);
            }

            if (v.NightVentilationAvailable)
            {
                var ventilationZoneIds = v.ZoneIds ?? Array.Empty<IVANCALC.Eaw.Core.Primitives.ZoneId>();
                var assignedZones = c.Project.UseZones.Where(z => ventilationZoneIds.Contains(z.Id)).ToArray();
                if (assignedZones.Length > 0 && assignedZones.All(z => !z.IsCooled))
                    c.Warning("EAW-VENT-012", $"Ventilation definition '{id}' provides night ventilation but none of its assigned zones is marked as cooled.", id, $"{path}.nightVentilationAvailable");
            }
            ProvenanceValidationRules.Validate(c, v.Provenance, id, $"{path}.provenance", v.EvidenceType);
        }
        CheckCoverage(c, zoneAssignmentCounts, c.Options.RequireEveryZoneToHaveVentilationDefinition, "EAW-VENT-010", "EAW-VENT-011", "ventilation");
    }

    private static void ValidateZoneList(
        ProjectValidationContext c,
        IReadOnlyList<IVANCALC.Eaw.Core.Primitives.ZoneId>? zoneIds,
        string objectId,
        string collection,
        Dictionary<string, int> assignmentCounts)
    {
        if (zoneIds is null || zoneIds.Count == 0)
        {
            c.Error("EAW-ZONE-020", $"Definition '{objectId}' must reference at least one zone.", objectId, $"{collection}[{objectId}].zoneIds");
            return;
        }
        var local = new HashSet<string>(StringComparer.Ordinal);
        foreach (var zone in zoneIds)
        {
            if (!local.Add(zone.Value))
                c.Error("EAW-ZONE-021", $"Definition '{objectId}' repeats zone '{zone.Value}'.", objectId, $"{collection}[{objectId}].zoneIds");
            if (c.RequireKnownZone(zone.Value, objectId, $"{collection}[{objectId}].zoneIds") && assignmentCounts.ContainsKey(zone.Value))
                assignmentCounts[zone.Value]++;
        }
    }

    private static void CheckCoverage(
        ProjectValidationContext c,
        Dictionary<string, int> counts,
        bool requireEveryZone,
        string missingCode,
        string overlapCode,
        string label)
    {
        foreach (var pair in counts)
        {
            if (pair.Value == 0 && requireEveryZone)
                c.Error(missingCode, $"Zone '{pair.Key}' has no {label} definition.", pair.Key, $"useZones[{pair.Key}]");
            if (pair.Value > 1)
                c.Error(overlapCode, $"Zone '{pair.Key}' is assigned to {pair.Value} {label} definitions; coverage must be non-overlapping in the B 8110 input model.", pair.Key, $"useZones[{pair.Key}]");
        }
    }
}
