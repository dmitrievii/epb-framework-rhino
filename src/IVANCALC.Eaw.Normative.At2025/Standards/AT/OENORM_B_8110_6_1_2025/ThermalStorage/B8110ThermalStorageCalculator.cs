using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;

/// <summary>
/// ÖNORM B 8110-6-1:2025 equations (77) and (78). Heat capacity is resolved independently for every
/// temperature zone and time constants are evaluated separately for heating/cooling and every month.
/// </summary>
public sealed class B8110ThermalStorageCalculator : IThermalStorageCalculator
{
    private const double KiloJoulesPerWattHour = 3.6;

    public ThermalStorageCalculation Calculate(
        PreparedEawProject preparedProject,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        ThermalStorageCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(ventilation);
        options ??= ThermalStorageCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-TSTORE-001", "Prepared project validation contains errors; thermal storage was not calculated.", null, null, B8110ThermalStorageReferences.Section1011));
            return new ThermalStorageCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        if (ventilation.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-TSTORE-002", "Ventilation building category does not match the prepared project.", null, "ventilation.buildingCategory", B8110ThermalStorageReferences.Equation77));

        var transmissionByZone = IndexUnique(
            transmission.Zones,
            x => x.ZoneId.Value,
            "EAW-TSTORE-003",
            "transmission.Zones",
            diagnostics);
        var ventilationByZone = IndexUnique(
            ventilation.Zones,
            x => x.ZoneId.Value,
            "EAW-TSTORE-004",
            "ventilation.Zones",
            diagnostics);

        var trace = new List<CalculationTraceEntry>();
        var zoneResults = new List<ZoneThermalStorageResult>();
        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!transmissionByZone.TryGetValue(zone.Id.Value, out var zoneTransmission) ||
                !ventilationByZone.TryGetValue(zone.Id.Value, out var zoneVentilation))
            {
                diagnostics.Add(Error(
                    "EAW-TSTORE-005",
                    $"Zone '{zone.Id.Value}' is missing a transmission or ventilation upstream result.",
                    zone.Id.Value,
                    "upstreamResults",
                    B8110ThermalStorageReferences.Equation77));
                continue;
            }

            var resolvedCapacity = ResolveHeatCapacity(zone, diagnostics);
            if (resolvedCapacity is null)
                continue;

            var tauHeating = new double[12];
            var tauCooling = new double[12];
            var denominatorError = false;
            for (var month = 0; month < 12; month++)
            {
                var denominatorHeating = zoneTransmission.TotalTransmissionConductanceHeatingWattsPerKelvin
                    + zoneVentilation.TotalConductanceHeating[month];
                var denominatorCooling = zoneTransmission.TotalTransmissionConductanceCoolingWattsPerKelvin
                    + zoneVentilation.TotalConductanceCooling[month];

                if (!double.IsFinite(denominatorHeating) || denominatorHeating <= 0.0)
                {
                    diagnostics.Add(Error(
                        "EAW-TSTORE-007",
                        $"Zone '{zone.Id.Value}' heating conductance denominator must be positive in month {month + 1}.",
                        zone.Id.Value,
                        "upstreamResults.heatingConductance",
                        B8110ThermalStorageReferences.Equation77));
                    denominatorError = true;
                }
                else
                {
                    tauHeating[month] = resolvedCapacity.Value.CapacityWhPerK / denominatorHeating;
                }

                if (!double.IsFinite(denominatorCooling) || denominatorCooling <= 0.0)
                {
                    diagnostics.Add(Error(
                        "EAW-TSTORE-008",
                        $"Zone '{zone.Id.Value}' cooling conductance denominator must be positive in month {month + 1}.",
                        zone.Id.Value,
                        "upstreamResults.coolingConductance",
                        B8110ThermalStorageReferences.Equation77));
                    denominatorError = true;
                }
                else
                {
                    tauCooling[month] = resolvedCapacity.Value.CapacityWhPerK / denominatorCooling;
                }
            }

            if (denominatorError)
                continue;

            var heatingVector = new MonthlyValues<TimeConstantHours>(tauHeating);
            var coolingVector = new MonthlyValues<TimeConstantHours>(tauCooling);
            trace.Add(new CalculationTraceEntry(
                $"B8110-TSTORE-{zone.Id.Value}",
                resolvedCapacity.Value.Method == EffectiveHeatCapacityMethod.SimplifiedConstructionMassClass
                    ? B8110ThermalStorageReferences.Equation78
                    : B8110ThermalStorageReferences.Equation77,
                new Dictionary<string, double>
                {
                    ["V_m3"] = zone.ConditionedGrossVolumeCubicMetres,
                    ["f_BW_Wh_per_m3K"] = resolvedCapacity.Value.FactorWhPerM3K ?? 0.0,
                    ["C_explicit_kJ_per_K"] = zone.EffectiveHeatCapacityKiloJoulesPerKelvin ?? 0.0,
                    ["C_Wh_per_K"] = resolvedCapacity.Value.CapacityWhPerK,
                    ["L_T_h_W_per_K"] = zoneTransmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                    ["L_V_h_January_W_per_K"] = zoneVentilation.TotalConductanceHeating.January,
                    ["L_T_c_W_per_K"] = zoneTransmission.TotalTransmissionConductanceCoolingWattsPerKelvin,
                    ["L_V_c_January_W_per_K"] = zoneVentilation.TotalConductanceCooling.January,
                },
                new Dictionary<string, string>
                {
                    ["zoneId"] = zone.Id.Value,
                    ["constructionMassClass"] = zone.ConstructionMassClass.ToString(),
                    ["capacityMethod"] = resolvedCapacity.Value.Method.ToString(),
                    ["appliedEquations"] = resolvedCapacity.Value.Method == EffectiveHeatCapacityMethod.SimplifiedConstructionMassClass
                        ? "(78),(77)"
                        : "explicit C from B 8110-3/prepared input, then (77)",
                },
                new Dictionary<string, double>
                {
                    ["tau_h_January_h"] = heatingVector.January,
                    ["tau_c_January_h"] = coolingVector.January,
                },
                "SI",
                "C in Wh/K divided by L_T + L_V in W/K yields hours. No intermediate rounding."));

            zoneResults.Add(new ZoneThermalStorageResult(
                zone.Id,
                zone.ConstructionMassClass,
                resolvedCapacity.Value.Method,
                zone.ConditionedGrossVolumeCubicMetres,
                resolvedCapacity.Value.FactorWhPerM3K,
                zone.EffectiveHeatCapacityKiloJoulesPerKelvin,
                resolvedCapacity.Value.CapacityWhPerK,
                zoneTransmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                zoneTransmission.TotalTransmissionConductanceCoolingWattsPerKelvin,
                zoneVentilation.TotalConductanceHeating,
                zoneVentilation.TotalConductanceCooling,
                heatingVector,
                coolingVector));
        }

        if (options.RequireUpstreamClosure)
            ValidateClosure(transmission, ventilation, diagnostics);

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new ThermalStorageCalculation(null, OrderDiagnostics(diagnostics));

        var totalCapacity = zoneResults.Sum(x => x.EffectiveHeatCapacityWattHoursPerKelvin);
        var aggregateHeating = new double[12];
        var aggregateCooling = new double[12];
        for (var month = 0; month < 12; month++)
        {
            var denominatorHeating = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin
                + ventilation.TotalConductanceHeating[month];
            var denominatorCooling = transmission.TotalTransmissionConductanceCoolingWattsPerKelvin
                + ventilation.TotalConductanceCooling[month];
            if (!double.IsFinite(denominatorHeating) || denominatorHeating <= 0.0)
                diagnostics.Add(Error("EAW-TSTORE-011", $"Aggregate heating conductance denominator must be positive in month {month + 1}.", null, "upstreamResults.heatingConductance", B8110ThermalStorageReferences.Equation77));
            else
                aggregateHeating[month] = totalCapacity / denominatorHeating;
            if (!double.IsFinite(denominatorCooling) || denominatorCooling <= 0.0)
                diagnostics.Add(Error("EAW-TSTORE-012", $"Aggregate cooling conductance denominator must be positive in month {month + 1}.", null, "upstreamResults.coolingConductance", B8110ThermalStorageReferences.Equation77));
            else
                aggregateCooling[month] = totalCapacity / denominatorCooling;
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new ThermalStorageCalculation(null, OrderDiagnostics(diagnostics));

        var aggregateHeatingVector = new MonthlyValues<TimeConstantHours>(aggregateHeating);
        var aggregateCoolingVector = new MonthlyValues<TimeConstantHours>(aggregateCooling);
        trace.Add(new CalculationTraceEntry(
            "B8110-TSTORE-BUILDING-AGGREGATE",
            B8110ThermalStorageReferences.Equation77,
            new Dictionary<string, double>
            {
                ["C_total_Wh_per_K"] = totalCapacity,
                ["L_T_h_total_W_per_K"] = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                ["L_V_h_January_total_W_per_K"] = ventilation.TotalConductanceHeating.January,
            },
            new Dictionary<string, string>
            {
                ["zoneCount"] = zoneResults.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["role"] = "aggregate audit quantity; later demand calculation uses zone time constants",
            },
            new Dictionary<string, double>
            {
                ["tau_h_January_aggregate_h"] = aggregateHeatingVector.January,
                ["tau_c_January_aggregate_h"] = aggregateCoolingVector.January,
            },
            "SI"));

        var result = new ThermalStorageResult(
            totalCapacity,
            aggregateHeatingVector,
            aggregateCoolingVector,
            zoneResults.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray(),
            new CalculationTrace(trace.ToArray()));
        return new ThermalStorageCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static ResolvedCapacity? ResolveHeatCapacity(EawUseZone zone, List<Diagnostic> diagnostics)
    {
        if (zone.ConstructionMassClass == ConstructionMassClass.ExplicitHeatCapacity)
        {
            if (!zone.EffectiveHeatCapacityKiloJoulesPerKelvin.HasValue ||
                !double.IsFinite(zone.EffectiveHeatCapacityKiloJoulesPerKelvin.Value) ||
                zone.EffectiveHeatCapacityKiloJoulesPerKelvin.Value <= 0.0)
            {
                diagnostics.Add(Error(
                    "EAW-TSTORE-006",
                    $"Zone '{zone.Id.Value}' requires a positive explicit effective heat capacity.",
                    zone.Id.Value,
                    "useZones.effectiveHeatCapacityKiloJoulesPerKelvin",
                    B8110ThermalStorageReferences.Section1012));
                return null;
            }

            return new ResolvedCapacity(
                EffectiveHeatCapacityMethod.ExplicitPreparedValue,
                null,
                zone.EffectiveHeatCapacityKiloJoulesPerKelvin.Value / KiloJoulesPerWattHour);
        }

        var factor = zone.ConstructionMassClass switch
        {
            ConstructionMassClass.Light => 10.0,
            ConstructionMassClass.Medium => 20.0,
            ConstructionMassClass.Heavy => 30.0,
            _ => throw new ArgumentOutOfRangeException(nameof(zone.ConstructionMassClass)),
        };
        return new ResolvedCapacity(
            EffectiveHeatCapacityMethod.SimplifiedConstructionMassClass,
            factor,
            factor * zone.ConditionedGrossVolumeCubicMetres);
    }

    private static void ValidateClosure(
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        List<Diagnostic> diagnostics)
    {
        if (!Nearly(transmission.Zones.Sum(x => x.TotalTransmissionConductanceHeatingWattsPerKelvin), transmission.TotalTransmissionConductanceHeatingWattsPerKelvin) ||
            !Nearly(transmission.Zones.Sum(x => x.TotalTransmissionConductanceCoolingWattsPerKelvin), transmission.TotalTransmissionConductanceCoolingWattsPerKelvin))
            diagnostics.Add(Error("EAW-TSTORE-009", "Transmission zone totals do not close to the building result.", null, "transmission.Zones", B8110ThermalStorageReferences.Equation77));

        var zoneHeating = SumMonthly(ventilation.Zones.Select(x => x.TotalConductanceHeating));
        var zoneCooling = SumMonthly(ventilation.Zones.Select(x => x.TotalConductanceCooling));
        if (!MonthlyNearly(zoneHeating, ventilation.TotalConductanceHeating) || !MonthlyNearly(zoneCooling, ventilation.TotalConductanceCooling))
            diagnostics.Add(Error("EAW-TSTORE-010", "Ventilation zone vectors do not close to the building result.", null, "ventilation.Zones", B8110ThermalStorageReferences.Equation77));
    }

    private static Dictionary<string, T> IndexUnique<T>(
        IEnumerable<T> values,
        Func<T, string> keySelector,
        string diagnosticCode,
        string propertyPath,
        List<Diagnostic> diagnostics)
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            var key = keySelector(value);
            if (!result.TryAdd(key, value))
                diagnostics.Add(Error(diagnosticCode, $"Duplicate upstream result exists for zone '{key}'.", key, propertyPath, B8110ThermalStorageReferences.Equation77));
        }
        return result;
    }

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> SumMonthly(
        IEnumerable<MonthlyValues<ThermalConductanceWattsPerKelvin>> vectors)
    {
        var sum = new double[12];
        foreach (var vector in vectors)
            for (var month = 0; month < 12; month++) sum[month] += vector[month];
        return new MonthlyValues<ThermalConductanceWattsPerKelvin>(sum);
    }

    private static bool MonthlyNearly(
        MonthlyValues<ThermalConductanceWattsPerKelvin> left,
        MonthlyValues<ThermalConductanceWattsPerKelvin> right) =>
        Enumerable.Range(0, 12).All(month => Nearly(left[month], right[month]));

    private static bool Nearly(double left, double right) =>
        Math.Abs(left - right) <= 1e-9 * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));

    private static Diagnostic Error(
        string code,
        string message,
        string? objectId,
        string? path,
        IVANCALC.Eaw.Core.Normative.NormReference reference) =>
        new(code, DiagnosticSeverity.Error, message, objectId, path, reference);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();

    private readonly record struct ResolvedCapacity(
        EffectiveHeatCapacityMethod Method,
        double? FactorWhPerM3K,
        double CapacityWhPerK);
}
