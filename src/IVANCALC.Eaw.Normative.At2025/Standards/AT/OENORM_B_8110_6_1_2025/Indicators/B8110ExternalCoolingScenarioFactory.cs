using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;

/// <summary>
/// Creates the immutable special inputs prescribed by equation (108): internal gains and ventilation
/// air-change rate are zero, while infiltration is fixed at 0.15 1/h. The original EAW project is not modified.
/// </summary>
public static class B8110ExternalCoolingScenarioFactory
{
    private static readonly MonthlyValues<DurationHours> StandardMonthHours = new(new[]
    {
        744.0, 672.0, 744.0, 720.0, 744.0, 720.0,
        744.0, 744.0, 720.0, 744.0, 720.0, 744.0,
    });

    public static ExternalCoolingScenarioInputs Create(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        ExternalCoolingScenarioDefinition? scenario = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(geometry);
        scenario ??= ExternalCoolingScenarioDefinition.Normative;

        if (!preparedProject.IsReadyForCalculation)
            throw new InvalidOperationException("A calculation-ready prepared project is required.");
        ValidateScenario(scenario);

        var project = preparedProject.Project;
        var zoneGeometry = geometry.Zones.ToDictionary(x => x.ZoneId);
        var ventilationByZone = BuildAssignmentMap(project.VentilationDefinitions, x => x.ZoneIds, x => x.Id, "ventilation");
        var airtightnessByZone = BuildAssignmentMap(project.AirTightnessDefinitions, x => x.ZoneIds, x => x.Id, "air-tightness");
        var zeroRate = MonthlyValues<AirChangeRatePerHour>.Zero;
        var zeroConductance = MonthlyValues<ThermalConductanceWattsPerKelvin>.Zero;
        var zoneVentilation = new List<ZoneVentilationConductanceResult>();
        var trace = new List<CalculationTraceEntry>();

        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!zoneGeometry.TryGetValue(zone.Id, out var zg))
                throw new InvalidOperationException($"Geometry result is missing zone '{zone.Id.Value}'.");
            if (!ventilationByZone.TryGetValue(zone.Id, out var ventilationId))
                throw new InvalidOperationException($"Zone '{zone.Id.Value}' has no ventilation assignment.");
            if (!airtightnessByZone.TryGetValue(zone.Id, out var airtightnessId))
                throw new InvalidOperationException($"Zone '{zone.Id.Value}' has no air-tightness assignment.");

            var definition = project.VentilationDefinitions.Single(x => x.Id == ventilationId);
            var effectiveVolume = B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(zg.ReferenceFloorAreaSquareMetres);
            var infiltrationConductance = scenario.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin
                * effectiveVolume
                * scenario.InfiltrationAirChangeRatePerHour;
            var infiltration = RepeatConductance(infiltrationConductance);

            zoneVentilation.Add(new ZoneVentilationConductanceResult(
                zone.Id,
                ventilationId,
                airtightnessId,
                definition.Mode,
                effectiveVolume,
                0.0,
                0.0,
                scenario.InfiltrationAirChangeRatePerHour,
                0.0,
                0.0,
                0.0,
                0.0,
                zeroRate,
                zeroRate,
                zeroRate,
                zeroRate,
                zeroConductance,
                zeroConductance,
                zeroConductance,
                zeroConductance,
                infiltration,
                infiltration,
                infiltration));

            trace.Add(new CalculationTraceEntry(
                $"B8110-KBSTAR-{zone.Id.Value}-EQ-016-046",
                B8110EnergyIndicatorReferences.Equation46,
                new Dictionary<string, double>
                {
                    ["BF_zone_m2"] = zg.ReferenceFloorAreaSquareMetres,
                    ["standardRoomHeight_m"] = B8110ReferenceGeometryConventions.StandardRoomHeightMetres,
                    ["n_vent_per_h"] = scenario.VentilationAirChangeRatePerHour,
                    ["n_Inf_per_h"] = scenario.InfiltrationAirChangeRatePerHour,
                    ["rhoCp_Wh_per_m3K"] = scenario.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
                },
                new Dictionary<string, string>
                {
                    ["zoneId"] = zone.Id.Value,
                    ["scenario"] = "B8110 equation (108) external-cooling demand",
                },
                new Dictionary<string, double>
                {
                    ["V_V_m3"] = effectiveVolume,
                    ["L_V_Inf_W_per_K"] = infiltrationConductance,
                },
                "SI",
                "Ventilation air-change rate is zero. Only the prescribed infiltration nInf=0.15 1/h remains."));
        }

        var definitions = project.VentilationDefinitions
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(definition =>
            {
                var assigned = zoneVentilation.Where(x => x.VentilationId == definition.Id).ToArray();
                return new VentilationDefinitionConductanceResult(
                    definition.Id,
                    assigned.Select(x => x.ZoneId).OrderBy(x => x.Value, StringComparer.Ordinal).ToArray(),
                    definition.Mode,
                    SumConductance(assigned.Select(x => x.TotalConductanceHeating)),
                    SumConductance(assigned.Select(x => x.TotalConductanceCooling)));
            })
            .ToArray();

        var ventilation = new VentilationConductanceResult(
            project.RegulatoryContext.BuildingCategory,
            zoneVentilation.Sum(x => x.EffectiveAirVolumeCubicMetres),
            SumConductance(zoneVentilation.Select(x => x.TotalConductanceHeating)),
            SumConductance(zoneVentilation.Select(x => x.TotalConductanceCooling)),
            zoneVentilation.ToArray(),
            definitions,
            new CalculationTrace(trace.ToArray()));

        var zeroEnergy = MonthlyValues<EnergyKWh>.Zero;
        var zeroDays = MonthlyValues<DaysPerMonth>.Zero;
        var zoneInternal = project.UseZones
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(zone => new ZoneInternalHeatGainResult(
                zone.Id,
                zone.UsageProfileId,
                project.RegulatoryContext.BuildingCategory,
                zone.ConditionedGrossFloorAreaSquareMetres,
                0.8 * zone.ConditionedGrossFloorAreaSquareMetres,
                0.0,
                0.0,
                StandardMonthHours,
                zeroDays,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                zeroEnergy,
                "Equation108ZeroInternalGains",
                null,
                null))
            .ToArray();

        var internalGains = new InternalHeatGainResult(
            project.RegulatoryContext.BuildingCategory,
            LightingRoomLoadFactorPolicy.PrintedDenominator,
            false,
            StandardMonthHours,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            zeroEnergy,
            0.0,
            0.0,
            0.0,
            0.0,
            zoneInternal,
            new CalculationTrace(new[]
            {
                new CalculationTraceEntry(
                    "B8110-KBSTAR-INTERNAL-GAINS-ZERO",
                    B8110EnergyIndicatorReferences.Equation108,
                    new Dictionary<string, double> { ["Q_i_kWh"] = 0.0 },
                    new Dictionary<string, string> { ["rule"] = "internal heat gains are set to zero" },
                    new Dictionary<string, double> { ["Q_i_star_kWh"] = 0.0 },
                    "SI")
            }));

        return new ExternalCoolingScenarioInputs(ventilation, internalGains, new CalculationTrace(trace.ToArray()));
    }

    private static Dictionary<ZoneId, TId> BuildAssignmentMap<TDefinition, TId>(
        IEnumerable<TDefinition> definitions,
        Func<TDefinition, IReadOnlyList<ZoneId>> zones,
        Func<TDefinition, TId> id,
        string label)
        where TId : notnull
    {
        var result = new Dictionary<ZoneId, TId>();
        foreach (var definition in definitions)
            foreach (var zone in zones(definition))
                if (!result.TryAdd(zone, id(definition)))
                    throw new InvalidOperationException($"Zone '{zone.Value}' has multiple {label} assignments.");
        return result;
    }

    private static void ValidateScenario(ExternalCoolingScenarioDefinition scenario)
    {
        if (!double.IsFinite(scenario.InternalHeatGainsKilowattHours) || scenario.InternalHeatGainsKilowattHours != 0.0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Equation (108) requires internal heat gains equal to zero.");
        if (!double.IsFinite(scenario.VentilationAirChangeRatePerHour) || scenario.VentilationAirChangeRatePerHour != 0.0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Equation (108) requires ventilation air-change rate equal to zero.");
        if (!double.IsFinite(scenario.InfiltrationAirChangeRatePerHour) || Math.Abs(scenario.InfiltrationAirChangeRatePerHour - 0.15) > 1e-12)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Equation (108) requires infiltration nInf=0.15 1/h.");
        if (!double.IsFinite(scenario.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin) || scenario.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "A positive finite volumetric heat capacity of air is required.");
    }

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> RepeatConductance(double value) =>
        new(Enumerable.Repeat(value, 12));

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> SumConductance(
        IEnumerable<MonthlyValues<ThermalConductanceWattsPerKelvin>> vectors)
    {
        var result = new double[12];
        foreach (var vector in vectors)
            for (var month = 0; month < 12; month++) result[month] += vector[month];
        return new MonthlyValues<ThermalConductanceWattsPerKelvin>(result);
    }
}
