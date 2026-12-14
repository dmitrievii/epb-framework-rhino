using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Normative;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// Pure H 5050-1:2025 §7.1 / Eq.(9) state transform. It deliberately replaces real infiltration,
/// mechanical-airflow and heat-recovery properties by the residential reference ventilation state.
/// The effective volume is BGF × 2.6 × 0.8, not the physical conditioned gross volume.
/// </summary>
public static class H5050ReferenceVentilationCalculator
{
    public const string InterpretationId = H5050ReferenceVentilationConventions.InterpretationId;

    public static VentilationConductanceResult Resolve(
        VentilationConductanceResult structuralTemplate,
        EawProject physicalProject,
        IUsageProfileService profiles,
        BuildingCategory? calculationCategory = null)
    {
        ArgumentNullException.ThrowIfNull(structuralTemplate);
        ArgumentNullException.ThrowIfNull(physicalProject);
        ArgumentNullException.ThrowIfNull(profiles);

        var referenceProfileId = H5050ReferenceVentilationConventions.ResolveReferenceUsageProfile(physicalProject);
        var referenceProfile = profiles.Resolve(referenceProfileId);
        var nLRef = referenceProfile.HygienicAirChangePerHour;
        if (!double.IsFinite(nLRef) || nLRef <= 0.0)
            throw new InvalidOperationException($"H 5050 Eq.(9) reference profile '{referenceProfileId.Value}' has no valid natural air-change rate.");

        var projectZones = physicalProject.UseZones.ToDictionary(x => x.Id);
        var zones = structuralTemplate.Zones.Select(z =>
        {
            if (!projectZones.TryGetValue(z.ZoneId, out var projectZone))
                throw new InvalidOperationException($"Reference ventilation cannot resolve zone '{z.ZoneId.Value}' in the physical project model.");

            var referenceVolume = H5050ReferenceVentilationConventions.ReferenceEffectiveAirVolumeCubicMetres(
                projectZone.ConditionedGrossFloorAreaSquareMetres);
            var l = H5050EquationKernel.ReferenceVentilationConductance(nLRef, projectZone.ConditionedGrossFloorAreaSquareMetres);
            var ach = new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(nLRef, 12));
            var cond = new MonthlyValues<ThermalConductanceWattsPerKelvin>(Enumerable.Repeat(l, 12));
            return z with
            {
                Mode = VentilationMode.Natural,
                EffectiveAirVolumeCubicMetres = referenceVolume,
                MechanicallyVentilatedVolumeCubicMetres = 0.0,
                NaturallyVentilatedVolumeCubicMetres = referenceVolume,
                InfiltrationAirChangeRatePerHour = 0.0,
                HeatRecoveryTemperatureEfficiencyBeforeDuctCorrection = 0.0,
                EffectiveHeatRecoveryTemperatureEfficiency = 0.0,
                TotalSystemTemperatureEfficiencyHeating = 0.0,
                TotalSystemTemperatureEfficiencyCooling = 0.0,
                NaturalAirChangeRatesHeating = ach,
                NaturalAirChangeRatesCooling = ach,
                MechanicalAirChangeRatesHeating = MonthlyValues<AirChangeRatePerHour>.Zero,
                MechanicalAirChangeRatesCooling = MonthlyValues<AirChangeRatePerHour>.Zero,
                NaturalConductanceHeating = cond,
                NaturalConductanceCooling = cond,
                MechanicalConductanceHeating = MonthlyValues<ThermalConductanceWattsPerKelvin>.Zero,
                MechanicalConductanceCooling = MonthlyValues<ThermalConductanceWattsPerKelvin>.Zero,
                InfiltrationConductance = MonthlyValues<ThermalConductanceWattsPerKelvin>.Zero,
                TotalConductanceHeating = cond,
                TotalConductanceCooling = cond
            };
        }).ToArray();

        var total = new MonthlyValues<ThermalConductanceWattsPerKelvin>(
            Enumerable.Range(0, 12).Select(m => zones.Sum(z => z.TotalConductanceHeating[m])));

        var traceEntries = structuralTemplate.Trace.Entries.ToList();
        traceEntries.Add(new CalculationTraceEntry(
            "H5050_EQ9_REFERENCE_VENTILATION",
            new NormReference("OENORM_H_5050-1", "2025-10", "7.1", Equation: "9", Note: InterpretationId),
            new Dictionary<string, double>
            {
                ["nLRef_1_per_h"] = nLRef,
                ["BGF_m2"] = physicalProject.Building.ConditionedGrossFloorAreaSquareMetres,
                ["referenceRoomHeight_m"] = H5050ReferenceVentilationConventions.ReferenceRoomHeightMetres,
                ["effectiveVolumeFactor"] = H5050ReferenceVentilationConventions.EffectiveVolumeFactor,
                ["LVRef_total_W_per_K"] = total[0]
            },
            new Dictionary<string, string>
            {
                ["referenceProfile"] = referenceProfileId.Value,
                ["interpretationId"] = InterpretationId
            },
            new Dictionary<string, double>
            {
                ["referenceEffectiveVolume_m3"] = zones.Sum(x => x.EffectiveAirVolumeCubicMetres),
                ["referenceConductance_W_per_K"] = total[0]
            },
            "SI",
            "Reference ventilation is an H 5050 state transform; real-system heat recovery and infiltration are not retained."));

        return structuralTemplate with
        {
            BuildingCategory = calculationCategory ?? structuralTemplate.BuildingCategory,
            EffectiveAirVolumeCubicMetres = zones.Sum(x => x.EffectiveAirVolumeCubicMetres),
            TotalConductanceHeating = total,
            TotalConductanceCooling = total,
            Zones = zones,
            Definitions = Array.Empty<VentilationDefinitionConductanceResult>(),
            Trace = new CalculationTrace(traceEntries)
        };
    }
}
