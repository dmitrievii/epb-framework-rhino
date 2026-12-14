using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 8 monthly heat-transfer kernel. It consumes the already validated
/// transmission and ventilation conductances and evaluates equations (47) to (60) without rounding.
/// </summary>
public sealed class B8110MonthlyHeatLossCalculator : IMonthlyHeatLossCalculator
{
    private readonly IUsageProfileService _usageProfiles;

    public B8110MonthlyHeatLossCalculator(IUsageProfileService usageProfiles) =>
        _usageProfiles = usageProfiles ?? throw new ArgumentNullException(nameof(usageProfiles));

    public MonthlyHeatLossCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        TransmissionConductanceResult transmission,
        VentilationConductanceResult ventilation,
        MonthlyHeatLossCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(ventilation);
        options ??= MonthlyHeatLossCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-001",
                DiagnosticSeverity.Error,
                "Monthly heat-loss calculation was not executed because prepared-project validation contains errors.",
                PropertyPath: "project",
                NormReference: B8110MonthlyHeatLossReferences.Section8));
            return new MonthlyHeatLossCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        if (ventilation.BuildingCategory != project.RegulatoryContext.BuildingCategory)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-002",
                DiagnosticSeverity.Error,
                "Ventilation result building category does not match the prepared project.",
                PropertyPath: "ventilation.buildingCategory",
                NormReference: B8110MonthlyHeatLossReferences.Section8));
        }

        var transmissionByZone = BuildUniqueMap(
            transmission.Zones,
            x => x.ZoneId,
            "EAW-HLOSS-003",
            "transmission",
            diagnostics);
        var ventilationByZone = BuildUniqueMap(
            ventilation.Zones,
            x => x.ZoneId,
            "EAW-HLOSS-004",
            "ventilation",
            diagnostics);

        var projectZoneIds = project.UseZones.Select(x => x.Id).ToHashSet();
        foreach (var extra in transmissionByZone.Keys.Where(x => !projectZoneIds.Contains(x)))
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-005",
                DiagnosticSeverity.Error,
                $"Transmission result contains unknown zone '{extra.Value}'.",
                extra.Value,
                "transmission.zones",
                B8110MonthlyHeatLossReferences.Equation48));
        }
        foreach (var extra in ventilationByZone.Keys.Where(x => !projectZoneIds.Contains(x)))
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-006",
                DiagnosticSeverity.Error,
                $"Ventilation result contains unknown zone '{extra.Value}'.",
                extra.Value,
                "ventilation.zones",
                B8110MonthlyHeatLossReferences.Equation50));
        }

        if (options.RequireUpstreamClosure)
        {
            ValidateTransmissionClosure(transmission, diagnostics);
            ValidateVentilationClosure(ventilation, diagnostics);
        }

        if (options.HeatingTransmissionPolicy == HeatingTransmissionBranchPolicy.LiteralPrintedCondition)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-012",
                DiagnosticSeverity.Warning,
                "The literal printed equation (48) applicability condition is active. Negative transmission values can result; ANOM-001 remains open until complete B 8110-6-2 validation.",
                PropertyPath: "options.heatingTransmissionPolicy",
                NormReference: B8110MonthlyHeatLossReferences.Equation48));
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new MonthlyHeatLossCalculation(null, OrderDiagnostics(diagnostics));

        var zoneResults = new List<ZoneMonthlyHeatLossResult>();
        var trace = new List<CalculationTraceEntry>();

        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!transmissionByZone.TryGetValue(zone.Id, out var zoneTransmission))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-007",
                    DiagnosticSeverity.Error,
                    $"Transmission result is missing zone '{zone.Id.Value}'.",
                    zone.Id.Value,
                    $"transmission.zones[{zone.Id.Value}]",
                    B8110MonthlyHeatLossReferences.Equation48));
                continue;
            }
            if (!ventilationByZone.TryGetValue(zone.Id, out var zoneVentilation))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-008",
                    DiagnosticSeverity.Error,
                    $"Ventilation result is missing zone '{zone.Id.Value}'.",
                    zone.Id.Value,
                    $"ventilation.zones[{zone.Id.Value}]",
                    B8110MonthlyHeatLossReferences.Equation50));
                continue;
            }

            ResolvedUsageProfile profile;
            try
            {
                profile = zone.ResolveUsageProfile(_usageProfiles);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException or KeyNotFoundException)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-009",
                    DiagnosticSeverity.Error,
                    $"Usage profile '{zone.UsageProfileId.Value}' could not be resolved: {ex.Message}",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}].usageProfileId",
                    B8110MonthlyHeatLossReferences.Section8));
                continue;
            }

            if (zone.IsCooled && !profile.CoolingSetpointCelsius.HasValue)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-010",
                    DiagnosticSeverity.Error,
                    $"Cooled zone '{zone.Id.Value}' requires a cooling setpoint in its usage profile.",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}].usageProfileId",
                    B8110MonthlyHeatLossReferences.Equation49));
                continue;
            }

            var zoneResult = CalculateZone(
                project.RegulatoryContext.BuildingCategory,
                zone,
                profile,
                climate,
                zoneTransmission,
                zoneVentilation,
                options,
                trace);
            zoneResults.Add(zoneResult);

            if (zoneResult.TotalHeatTransferHeating.ToArray().Any(x => x < 0.0))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-013",
                    DiagnosticSeverity.Information,
                    $"Zone '{zone.Id.Value}' contains negative signed heating heat-transfer values. These are retained for the later monthly balance.",
                    zone.Id.Value,
                    $"result.zones[{zone.Id.Value}].totalHeatTransferHeating",
                    B8110MonthlyHeatLossReferences.Equation47));
            }
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new MonthlyHeatLossCalculation(null, OrderDiagnostics(diagnostics));

        var transmissionHeating = SumMonthly(zoneResults.Select(x => x.TransmissionHeatTransferHeating));
        var transmissionCooling = SumMonthly(zoneResults.Select(x => x.TransmissionHeatTransferCooling));
        var ventilationHeating = SumMonthly(zoneResults.Select(x => x.VentilationHeatTransferHeating));
        var ventilationCooling = SumMonthly(zoneResults.Select(x => x.VentilationHeatTransferCooling));
        var totalHeating = Add(transmissionHeating, ventilationHeating);
        var totalCooling = Add(transmissionCooling, ventilationCooling);

        trace.Add(new CalculationTraceEntry(
            "B8110-HLOSS-BUILDING-EQ-047",
            B8110MonthlyHeatLossReferences.Equation47,
            new Dictionary<string, double>
            {
                ["Q_T_h_January_kWh"] = transmissionHeating.January,
                ["Q_V_h_January_kWh"] = ventilationHeating.January,
                ["Q_T_c_January_kWh"] = transmissionCooling.January,
                ["Q_V_c_January_kWh"] = ventilationCooling.January,
            },
            new Dictionary<string, string>
            {
                ["heatingTransmissionPolicy"] = options.HeatingTransmissionPolicy.ToString(),
                ["climateBasis"] = climate.Basis.ToString(),
                ["anomalyRegister"] = "ANOM-001",
            },
            new Dictionary<string, double>
            {
                ["Q_l_h_January_kWh"] = totalHeating.January,
                ["Q_l_c_January_kWh"] = totalCooling.January,
            },
            "SI",
            "Monthly vectors are summed from unrounded zone values. Equation (47) is applied separately to the heating and cooling balance branches."));

        var result = new MonthlyHeatLossResult(
            project.RegulatoryContext.BuildingCategory,
            climate.Basis,
            options.HeatingTransmissionPolicy,
            zoneResults.Count == 0 ? MonthlyValues<DurationHours>.Zero : zoneResults[0].MonthDurationHours,
            transmissionHeating,
            transmissionCooling,
            ventilationHeating,
            ventilationCooling,
            totalHeating,
            totalCooling,
            transmissionHeating.AnnualSum,
            transmissionCooling.AnnualSum,
            ventilationHeating.AnnualSum,
            ventilationCooling.AnnualSum,
            totalHeating.AnnualSum,
            totalCooling.AnnualSum,
            zoneResults.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray(),
            new CalculationTrace(trace.ToArray()));

        return new MonthlyHeatLossCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static ZoneMonthlyHeatLossResult CalculateZone(
        BuildingCategory category,
        EawUseZone zone,
        ResolvedUsageProfile profile,
        ClimateResult climate,
        ZoneTransmissionResult transmission,
        ZoneVentilationConductanceResult ventilation,
        MonthlyHeatLossCalculationOptions options,
        List<CalculationTraceEntry> trace)
    {
        var transmissionHeating = new double[12];
        var transmissionCooling = new double[12];
        var naturalHeating = new double[12];
        var naturalCooling = new double[12];
        var mechanicalHeating = new double[12];
        var mechanicalCooling = new double[12];
        var infiltrationHeating = new double[12];
        var infiltrationCooling = new double[12];
        var ventilationHeating = new double[12];
        var ventilationCooling = new double[12];
        var totalHeating = new double[12];
        var totalCooling = new double[12];

        var coolingSetpoint = profile.CoolingSetpointCelsius;
        var monthHours = ResolveMonthHours(profile, options.MonthlyTimeBasisPolicy);
        for (var month = 0; month < 12; month++)
        {
            var hours = monthHours[month];
            var outdoor = climate.MonthlyOutdoorTemperatureCelsius[month];
            var heatingDelta = profile.HeatingSetpointCelsius - outdoor;
            var coolingDelta = zone.IsCooled && coolingSetpoint.HasValue
                ? coolingSetpoint.Value - outdoor
                : 0.0;

            transmissionHeating[month] = EvaluateHeatingTransmission(
                transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                heatingDelta,
                hours,
                options.HeatingTransmissionPolicy);
            transmissionCooling[month] = zone.IsCooled
                ? EnergyFromConductance(transmission.TotalTransmissionConductanceCoolingWattsPerKelvin, coolingDelta, hours)
                : 0.0;

            if (category == BuildingCategory.NonResidentialBuilding)
            {
                naturalHeating[month] = EnergyFromConductance(ventilation.NaturalConductanceHeating[month], heatingDelta, hours);
                naturalCooling[month] = zone.IsCooled
                    ? EnergyFromConductance(ventilation.NaturalConductanceCooling[month], coolingDelta, hours)
                    : 0.0;
                mechanicalHeating[month] = EnergyFromConductance(ventilation.MechanicalConductanceHeating[month], heatingDelta, hours);
                mechanicalCooling[month] = zone.IsCooled
                    ? EnergyFromConductance(ventilation.MechanicalConductanceCooling[month], coolingDelta, hours)
                    : 0.0;
                infiltrationHeating[month] = EnergyFromConductance(ventilation.InfiltrationConductance[month], heatingDelta, hours);
                infiltrationCooling[month] = zone.IsCooled
                    ? EnergyFromConductance(ventilation.InfiltrationConductance[month], coolingDelta, hours)
                    : 0.0;

                var explicitNaturalInfiltration = options.NaturalModeInfiltrationPolicy == NaturalModeInfiltrationPolicy.AddExplicitInfiltration;
                ventilationHeating[month] = ventilation.Mode switch
                {
                    VentilationMode.Natural => naturalHeating[month] + (explicitNaturalInfiltration ? infiltrationHeating[month] : 0.0),
                    VentilationMode.Mechanical => mechanicalHeating[month] + infiltrationHeating[month],
                    VentilationMode.Mixed => naturalHeating[month] + mechanicalHeating[month] + infiltrationHeating[month],
                    _ => throw new InvalidOperationException($"Unsupported ventilation mode '{ventilation.Mode}'."),
                };
                ventilationCooling[month] = ventilation.Mode switch
                {
                    VentilationMode.Natural => naturalCooling[month] + (explicitNaturalInfiltration ? infiltrationCooling[month] : 0.0),
                    VentilationMode.Mechanical => mechanicalCooling[month] + infiltrationCooling[month],
                    VentilationMode.Mixed => naturalCooling[month] + mechanicalCooling[month] + infiltrationCooling[month],
                    _ => throw new InvalidOperationException($"Unsupported ventilation mode '{ventilation.Mode}'."),
                };
            }
            else
            {
                ventilationHeating[month] = EnergyFromConductance(ventilation.TotalConductanceHeating[month], heatingDelta, hours);
                ventilationCooling[month] = 0.0;
            }

            totalHeating[month] = transmissionHeating[month] + ventilationHeating[month];
            totalCooling[month] = transmissionCooling[month] + ventilationCooling[month];
        }

        var aggregation = category != BuildingCategory.NonResidentialBuilding
            ? "Residential equation (50): total ventilation conductance"
            : ventilation.Mode switch
            {
                VentilationMode.Natural when options.NaturalModeInfiltrationPolicy == NaturalModeInfiltrationPolicy.AddExplicitInfiltration
                    => "Equation (108) special state: natural ventilation rate zero plus explicitly prescribed infiltration",
                VentilationMode.Natural => "Equations (51),(52),(57),(58): natural ventilation",
                VentilationMode.Mechanical => "Equations (53)-(56),(59),(60): RLT plus infiltration",
                VentilationMode.Mixed => "Combined natural plus RLT plus infiltration decomposition",
                _ => "Unsupported",
            };

        trace.Add(new CalculationTraceEntry(
            $"B8110-HLOSS-{zone.Id.Value}-EQ-047-060",
            B8110MonthlyHeatLossReferences.Equation47,
            new Dictionary<string, double>
            {
                ["theta_i_h_degC"] = profile.HeatingSetpointCelsius,
                ["theta_i_c_degC"] = coolingSetpoint ?? 0.0,
                ["theta_e_January_degC"] = climate.MonthlyOutdoorTemperatureCelsius.January,
                ["t_January_h"] = monthHours.January,
                ["L_T_h_W_per_K"] = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                ["L_T_c_W_per_K"] = transmission.TotalTransmissionConductanceCoolingWattsPerKelvin,
                ["L_V_h_January_W_per_K"] = ventilation.TotalConductanceHeating.January,
                ["L_V_c_January_W_per_K"] = ventilation.TotalConductanceCooling.January,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zone.Id.Value,
                ["ventilationMode"] = ventilation.Mode.ToString(),
                ["ventilationAggregation"] = aggregation,
                ["heatingTransmissionPolicy"] = options.HeatingTransmissionPolicy.ToString(),
                ["monthlyTimeBasisPolicy"] = options.MonthlyTimeBasisPolicy.ToString(),
                ["naturalModeInfiltrationPolicy"] = options.NaturalModeInfiltrationPolicy.ToString(),
                ["appliedEquations"] = category == BuildingCategory.NonResidentialBuilding
                    ? "(47),(48),(49),(51),(52),(53),(54),(55),(56),(57),(58),(59),(60) as applicable"
                    : "(47),(48),(49),(50)",
            },
            new Dictionary<string, double>
            {
                ["Q_T_h_January_kWh"] = transmissionHeating[0],
                ["Q_T_c_January_kWh"] = transmissionCooling[0],
                ["Q_V_h_January_kWh"] = ventilationHeating[0],
                ["Q_V_c_January_kWh"] = ventilationCooling[0],
                ["Q_l_h_January_kWh"] = totalHeating[0],
                ["Q_l_c_January_kWh"] = totalCooling[0],
            },
            "SI",
            "Energy is conductance times signed temperature difference times standard month duration divided by 1000. No normative rounding is applied."));

        return new ZoneMonthlyHeatLossResult(
            zone.Id,
            ventilation.Mode,
            profile.HeatingSetpointCelsius,
            coolingSetpoint,
            zone.IsCooled,
            monthHours,
            climate.MonthlyOutdoorTemperatureCelsius,
            new MonthlyValues<EnergyKWh>(transmissionHeating),
            new MonthlyValues<EnergyKWh>(transmissionCooling),
            new MonthlyValues<EnergyKWh>(naturalHeating),
            new MonthlyValues<EnergyKWh>(naturalCooling),
            new MonthlyValues<EnergyKWh>(mechanicalHeating),
            new MonthlyValues<EnergyKWh>(mechanicalCooling),
            new MonthlyValues<EnergyKWh>(infiltrationHeating),
            new MonthlyValues<EnergyKWh>(infiltrationCooling),
            new MonthlyValues<EnergyKWh>(ventilationHeating),
            new MonthlyValues<EnergyKWh>(ventilationCooling),
            new MonthlyValues<EnergyKWh>(totalHeating),
            new MonthlyValues<EnergyKWh>(totalCooling),
            aggregation);
    }

    private static double EvaluateHeatingTransmission(
        double conductanceWattsPerKelvin,
        double temperatureDifferenceKelvin,
        double durationHours,
        HeatingTransmissionBranchPolicy policy) => policy switch
        {
            HeatingTransmissionBranchPolicy.SignedEquationAllMonths =>
                EnergyFromConductance(conductanceWattsPerKelvin, temperatureDifferenceKelvin, durationHours),
            HeatingTransmissionBranchPolicy.PositiveLossOnly =>
                EnergyFromConductance(conductanceWattsPerKelvin, Math.Max(0.0, temperatureDifferenceKelvin), durationHours),
            HeatingTransmissionBranchPolicy.LiteralPrintedCondition =>
                temperatureDifferenceKelvin <= 0.0
                    ? EnergyFromConductance(conductanceWattsPerKelvin, temperatureDifferenceKelvin, durationHours)
                    : 0.0,
            _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unknown equation (48) branch policy."),
        };


    private static MonthlyValues<DurationHours> ResolveMonthHours(
        ResolvedUsageProfile profile,
        MonthlyTimeBasisPolicy policy) =>
        new(At2025MonthlyTime.ResolveHours(profile, policy));

    private static double EnergyFromConductance(
        double conductanceWattsPerKelvin,
        double temperatureDifferenceKelvin,
        double durationHours) =>
        conductanceWattsPerKelvin * temperatureDifferenceKelvin * durationHours / 1000.0;

    private static Dictionary<ZoneId, T> BuildUniqueMap<T>(
        IReadOnlyList<T> values,
        Func<T, ZoneId> key,
        string diagnosticCode,
        string label,
        List<Diagnostic> diagnostics)
    {
        var result = new Dictionary<ZoneId, T>();
        foreach (var value in values)
        {
            var id = key(value);
            if (!result.TryAdd(id, value))
            {
                diagnostics.Add(new Diagnostic(
                    diagnosticCode,
                    DiagnosticSeverity.Error,
                    $"Duplicate {label} result for zone '{id.Value}'.",
                    id.Value,
                    $"{label}.zones",
                    B8110MonthlyHeatLossReferences.Section8));
            }
        }
        return result;
    }

    private static void ValidateTransmissionClosure(
        TransmissionConductanceResult transmission,
        List<Diagnostic> diagnostics)
    {
        var zoneHeating = transmission.Zones.Sum(x => x.TotalTransmissionConductanceHeatingWattsPerKelvin);
        var zoneCooling = transmission.Zones.Sum(x => x.TotalTransmissionConductanceCoolingWattsPerKelvin);
        if (!NearlyEqual(zoneHeating, transmission.TotalTransmissionConductanceHeatingWattsPerKelvin) ||
            !NearlyEqual(zoneCooling, transmission.TotalTransmissionConductanceCoolingWattsPerKelvin))
        {
            diagnostics.Add(new Diagnostic(
                "EAW-HLOSS-011",
                DiagnosticSeverity.Error,
                "Zone transmission conductances do not close to the building transmission result.",
                PropertyPath: "transmission.zones",
                NormReference: B8110MonthlyHeatLossReferences.Equation48));
        }
    }

    private static void ValidateVentilationClosure(
        VentilationConductanceResult ventilation,
        List<Diagnostic> diagnostics)
    {
        var zoneHeating = SumMonthly(ventilation.Zones.Select(x => x.TotalConductanceHeating));
        var zoneCooling = SumMonthly(ventilation.Zones.Select(x => x.TotalConductanceCooling));
        for (var month = 0; month < 12; month++)
        {
            if (!NearlyEqual(zoneHeating[month], ventilation.TotalConductanceHeating[month]) ||
                !NearlyEqual(zoneCooling[month], ventilation.TotalConductanceCooling[month]))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-HLOSS-014",
                    DiagnosticSeverity.Error,
                    $"Zone ventilation conductances do not close to the building ventilation result in month index {month}.",
                    PropertyPath: "ventilation.zones",
                    NormReference: B8110MonthlyHeatLossReferences.Equation50));
                return;
            }
        }
    }

    private static MonthlyValues<EnergyKWh> Add(
        MonthlyValues<EnergyKWh> left,
        MonthlyValues<EnergyKWh> right) =>
        new(Enumerable.Range(0, 12).Select(i => left[i] + right[i]));

    private static MonthlyValues<EnergyKWh> SumMonthly(
        IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var values = new double[12];
        foreach (var vector in vectors)
            for (var i = 0; i < 12; i++)
                values[i] += vector[i];
        return new MonthlyValues<EnergyKWh>(values);
    }

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> SumMonthly(
        IEnumerable<MonthlyValues<ThermalConductanceWattsPerKelvin>> vectors)
    {
        var values = new double[12];
        foreach (var vector in vectors)
            for (var i = 0; i < 12; i++)
                values[i] += vector[i];
        return new MonthlyValues<ThermalConductanceWattsPerKelvin>(values);
    }

    private static bool NearlyEqual(double left, double right)
    {
        var scale = Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));
        return Math.Abs(left - right) <= 1e-9 * scale;
    }

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
