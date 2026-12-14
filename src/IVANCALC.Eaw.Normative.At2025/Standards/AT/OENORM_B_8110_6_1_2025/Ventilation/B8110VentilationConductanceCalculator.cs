using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 7 ventilation-conductance kernel. Residential calculations use
/// equations (16) to (27). Non-residential natural ventilation uses equations (36) to (41), while
/// mechanical monthly air-change rates enter through the explicit H 5057 transfer boundary required
/// by equations (42) and (43). Infiltration is evaluated by equations (22) to (24) and (46).
/// </summary>
public sealed class B8110VentilationConductanceCalculator : IVentilationConductanceCalculator
{
    private readonly IUsageProfileService _usageProfiles;

    public B8110VentilationConductanceCalculator(IUsageProfileService usageProfiles) =>
        _usageProfiles = usageProfiles ?? throw new ArgumentNullException(nameof(usageProfiles));

    public VentilationConductanceCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        VentilationCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(geometry);
        options ??= VentilationCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-VNT-CALC-001",
                DiagnosticSeverity.Error,
                "Ventilation calculation was not executed because prepared-project validation contains errors.",
                PropertyPath: "project",
                NormReference: B8110VentilationReferences.Section7));
            return new VentilationConductanceCalculation(null, OrderDiagnostics(diagnostics));
        }

        if (!double.IsFinite(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin) ||
            options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin <= 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-VNT-CALC-002",
                DiagnosticSeverity.Error,
                "A positive finite volumetric heat capacity of air is required.",
                PropertyPath: "options.airVolumetricHeatCapacityWattHoursPerCubicMetreKelvin",
                NormReference: B8110VentilationReferences.Equation17));
            return new VentilationConductanceCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        var transferLookup = BuildTransferLookup(options, diagnostics);
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new VentilationConductanceCalculation(null, OrderDiagnostics(diagnostics));

        var ventilationByZone = BuildUniqueZoneMap(
            project.VentilationDefinitions,
            x => x.ZoneIds,
            x => x.Id.Value,
            "EAW-VNT-CALC-003",
            "ventilation",
            diagnostics);
        var airTightnessByZone = BuildUniqueZoneMap(
            project.AirTightnessDefinitions,
            x => x.ZoneIds,
            x => x.Id.Value,
            "EAW-VNT-CALC-004",
            "air-tightness",
            diagnostics);

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new VentilationConductanceCalculation(null, OrderDiagnostics(diagnostics));

        var zoneGeometry = geometry.Zones.ToDictionary(x => x.ZoneId);
        var zoneResults = new List<ZoneVentilationConductanceResult>();
        var traceEntries = new List<CalculationTraceEntry>();

        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!zoneGeometry.TryGetValue(zone.Id, out var zg))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-005",
                    DiagnosticSeverity.Error,
                    $"Geometry result is missing zone '{zone.Id.Value}'.",
                    zone.Id.Value,
                    $"geometry.zones[{zone.Id.Value}]",
                    B8110VentilationReferences.Equation16));
                continue;
            }
            if (!ventilationByZone.TryGetValue(zone.Id, out var ventilation))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-006",
                    DiagnosticSeverity.Error,
                    $"Zone '{zone.Id.Value}' has no ventilation definition.",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}]",
                    B8110VentilationReferences.Section7));
                continue;
            }
            if (!airTightnessByZone.TryGetValue(zone.Id, out var airTightness))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-007",
                    DiagnosticSeverity.Error,
                    $"Zone '{zone.Id.Value}' has no air-tightness definition.",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}]",
                    B8110VentilationReferences.Equation22));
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
                    "EAW-VNT-CALC-008",
                    DiagnosticSeverity.Error,
                    $"Usage profile '{zone.UsageProfileId.Value}' could not be resolved: {ex.Message}",
                    zone.Id.Value,
                    $"useZones[{zone.Id.Value}].usageProfileId",
                    B8110VentilationReferences.Section7));
                continue;
            }

            var effectiveVolume = B8110ReferenceGeometryConventions.VentilationReferenceVolumeFromReferenceFloorArea(zg.ReferenceFloorAreaSquareMetres);
            var isResidential = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding;
            var hasResidentialHeatRecovery = ventilation.HeatRecoveryTemperatureEfficiency.HasValue;
            var mechanicalFraction = isResidential && !hasResidentialHeatRecovery
                ? 0.0
                : ventilation.MechanicalVentilatedVolumeFraction;
            var mechanicalVolume = effectiveVolume * mechanicalFraction;
            var naturalVolume = effectiveVolume - mechanicalVolume;
            var infiltration = ResolveInfiltrationRate(airTightness.AirChangeRateAt50PascalPerHour);
            var etaBeforeDuct = ResolveHeatRecoveryTemperatureEfficiency(project.RegulatoryContext.BuildingCategory, ventilation);
            var etaEffective = etaBeforeDuct * ventilation.HeatRecoveryDuctCorrectionFactor;
            var etaSystemHeating = 1.0 - (1.0 - etaEffective) * (1.0 - ventilation.GroundHeatExchangerEfficiencyHeating);
            var coolingHeatRecoveryEfficiency = ventilation.SummerBypassAvailable ? 0.0 : etaEffective;
            var etaSystemCooling = 1.0 - (1.0 - coolingHeatRecoveryEfficiency) * (1.0 - ventilation.GroundHeatExchangerEfficiencyCooling);

            if (etaSystemHeating is < 0.0 or > 1.0 || etaSystemCooling is < -1.0 or > 1.0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-009",
                    DiagnosticSeverity.Error,
                    $"Ventilation definition '{ventilation.Id.Value}' produces an invalid total-system temperature efficiency.",
                    ventilation.Id.Value,
                    $"ventilationDefinitions[{ventilation.Id.Value}]",
                    B8110VentilationReferences.Equation25));
                continue;
            }

            ZoneVentilationConductanceResult? result = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                ? CalculateNonResidentialZone(zone, profile, ventilation, airTightness, effectiveVolume, mechanicalVolume, naturalVolume, infiltration, etaBeforeDuct, etaEffective, etaSystemHeating, etaSystemCooling, transferLookup, options, diagnostics, traceEntries)
                : CalculateResidentialZone(zone, ventilation, airTightness, effectiveVolume, mechanicalVolume, naturalVolume, infiltration, etaBeforeDuct, etaEffective, etaSystemHeating, etaSystemCooling, options, diagnostics, traceEntries);

            if (result is not null)
                zoneResults.Add(result);
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new VentilationConductanceCalculation(null, OrderDiagnostics(diagnostics));

        var totalHeating = SumMonthly(zoneResults.Select(x => x.TotalConductanceHeating));
        var totalCooling = SumMonthly(zoneResults.Select(x => x.TotalConductanceCooling));
        var definitionResults = project.VentilationDefinitions
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .Select(definition =>
            {
                var assigned = zoneResults.Where(x => x.VentilationId == definition.Id).ToArray();
                return new VentilationDefinitionConductanceResult(
                    definition.Id,
                    assigned.Select(x => x.ZoneId).OrderBy(x => x.Value, StringComparer.Ordinal).ToArray(),
                    definition.Mode,
                    SumMonthly(assigned.Select(x => x.TotalConductanceHeating)),
                    SumMonthly(assigned.Select(x => x.TotalConductanceCooling)));
            })
            .ToArray();

        traceEntries.Insert(0, new CalculationTraceEntry(
            "B8110-VNT-EQ-016",
            B8110VentilationReferences.Equation16,
            new Dictionary<string, double>
            {
                ["BF_m2"] = geometry.ReferenceFloorAreaSquareMetres,
                ["standardRoomHeight_m"] = B8110ReferenceGeometryConventions.StandardRoomHeightMetres,
            },
            new Dictionary<string, string>
            {
                ["referenceFloorAreaBasis"] = geometry.ReferenceFloorAreaBasis.ToString(),
            },
            new Dictionary<string, double>
            {
                ["V_V_m3"] = zoneResults.Sum(x => x.EffectiveAirVolumeCubicMetres),
            },
            "SI",
            "The effective air volume is resolved per use zone as BF_zone × 2.6 m and then summed."));

        var resultPackage = new VentilationConductanceResult(
            project.RegulatoryContext.BuildingCategory,
            zoneResults.Sum(x => x.EffectiveAirVolumeCubicMetres),
            totalHeating,
            totalCooling,
            zoneResults.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray(),
            definitionResults,
            new CalculationTrace(traceEntries.ToArray()));

        return new VentilationConductanceCalculation(resultPackage, OrderDiagnostics(diagnostics));
    }

    private static ZoneVentilationConductanceResult? CalculateResidentialZone(
        EawUseZone zone,
        VentilationDefinition ventilation,
        AirTightnessDefinition airTightness,
        double effectiveVolume,
        double mechanicalVolume,
        double naturalVolume,
        double infiltration,
        double etaBeforeDuct,
        double etaEffective,
        double etaSystemHeating,
        double etaSystemCooling,
        VentilationCalculationOptions options,
        List<Diagnostic> diagnostics,
        List<CalculationTraceEntry> trace)
    {
        var nHyg = ventilation.HygienicAirChangeRatePerHour;
        var flowHeating = ((nHyg - infiltration) * (1.0 - etaSystemHeating) + infiltration) * mechanicalVolume
                          + nHyg * naturalVolume;
        var flowCooling = ((nHyg - infiltration) * (1.0 - etaSystemCooling) + infiltration) * mechanicalVolume
                          + nHyg * naturalVolume;

        if (flowHeating < 0.0 || flowCooling < 0.0)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-VNT-CALC-010",
                DiagnosticSeverity.Error,
                $"Residential ventilation definition '{ventilation.Id.Value}' produces a negative effective airflow.",
                ventilation.Id.Value,
                $"ventilationDefinitions[{ventilation.Id.Value}]",
                B8110VentilationReferences.Equation20));
            return null;
        }

        if (ventilation.Mode != VentilationMode.Natural && ventilation.MechanicalAirFlowCubicMetresPerHour is { } availableFlow)
        {
            var requiredFlow = nHyg * mechanicalVolume;
            if (availableFlow + 1e-9 < requiredFlow)
            {
                var message = $"Mechanical airflow {availableFlow:G17} m³/h is below the hygienic requirement {requiredFlow:G17} m³/h for the mechanically served volume.";
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-011",
                    options.TreatInsufficientResidentialMechanicalAirflowAsError ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning,
                    message,
                    ventilation.Id.Value,
                    $"ventilationDefinitions[{ventilation.Id.Value}].mechanicalAirFlowCubicMetresPerHour",
                    B8110VentilationReferences.Equation20));
            }
        }

        var conductanceHeating = Repeat(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * flowHeating);
        var conductanceCooling = Repeat(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * flowCooling);
        var zerosRate = RepeatRate(0.0);
        var naturalRate = RepeatRate(nHyg);
        var mechanicalRate = mechanicalVolume > 0.0 ? RepeatRate(nHyg) : zerosRate;
        var naturalConductanceHeating = Repeat(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * nHyg * naturalVolume);
        var naturalConductanceCooling = naturalConductanceHeating;
        var mechanicalConductanceHeating = Repeat(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin *
            (((nHyg - infiltration) * (1.0 - etaSystemHeating) + infiltration) * mechanicalVolume));
        var mechanicalConductanceCooling = Repeat(options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin *
            (((nHyg - infiltration) * (1.0 - etaSystemCooling) + infiltration) * mechanicalVolume));

        trace.Add(new CalculationTraceEntry(
            $"B8110-VNT-{zone.Id.Value}-EQ-020",
            B8110VentilationReferences.Equation20,
            new Dictionary<string, double>
            {
                ["n_L_hyg_per_h"] = nHyg,
                ["n_Inf_per_h"] = infiltration,
                ["eta_Vges_h"] = etaSystemHeating,
                ["eta_Vges_c"] = etaSystemCooling,
                ["V_V_mL_m3"] = mechanicalVolume,
                ["V_V_nL_m3"] = naturalVolume,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zone.Id.Value,
                ["mode"] = ventilation.Mode.ToString(),
            },
            new Dictionary<string, double>
            {
                ["v_V_h_m3_per_h"] = flowHeating,
                ["v_V_c_m3_per_h"] = flowCooling,
                ["L_V_h_W_per_K"] = conductanceHeating.January,
                ["L_V_c_W_per_K"] = conductanceCooling.January,
            },
            "SI"));

        AddEfficiencyTrace(zone.Id, ventilation, etaBeforeDuct, etaEffective, etaSystemHeating, etaSystemCooling, trace);
        AddInfiltrationTrace(zone.Id, airTightness.AirChangeRateAt50PascalPerHour, infiltration, trace);

        return new ZoneVentilationConductanceResult(
            zone.Id,
            ventilation.Id,
            airTightness.Id,
            ventilation.Mode,
            effectiveVolume,
            mechanicalVolume,
            naturalVolume,
            infiltration,
            etaBeforeDuct,
            etaEffective,
            etaSystemHeating,
            etaSystemCooling,
            naturalRate,
            naturalRate,
            mechanicalRate,
            mechanicalRate,
            naturalConductanceHeating,
            naturalConductanceCooling,
            mechanicalConductanceHeating,
            mechanicalConductanceCooling,
            Repeat(0.0),
            conductanceHeating,
            conductanceCooling);
    }

    private static ZoneVentilationConductanceResult? CalculateNonResidentialZone(
        EawUseZone zone,
        ResolvedUsageProfile profile,
        VentilationDefinition ventilation,
        AirTightnessDefinition airTightness,
        double effectiveVolume,
        double mechanicalVolume,
        double naturalVolume,
        double infiltration,
        double etaBeforeDuct,
        double etaEffective,
        double etaSystemHeating,
        double etaSystemCooling,
        IReadOnlyDictionary<VentilationId, NonResidentialRltAirChangeTransfer> transferLookup,
        VentilationCalculationOptions options,
        List<Diagnostic> diagnostics,
        List<CalculationTraceEntry> trace)
    {
        var nNaturalHeating = new double[12];
        var nNaturalCooling = new double[12];
        var nMechanicalHeating = new double[12];
        var nMechanicalCooling = new double[12];
        var naturalHeating = new double[12];
        var naturalCooling = new double[12];
        var mechanicalHeating = new double[12];
        var mechanicalCooling = new double[12];
        var infiltrationConductance = new double[12];
        var totalHeating = new double[12];
        var totalCooling = new double[12];

        NonResidentialRltAirChangeTransfer? transfer = null;
        if (ventilation.Mode != VentilationMode.Natural)
        {
            if (!transferLookup.TryGetValue(ventilation.Id, out var resolvedTransfer))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-012",
                    DiagnosticSeverity.Error,
                    $"Non-residential mechanical or mixed ventilation definition '{ventilation.Id.Value}' requires a monthly H 5057 RLT air-change transfer.",
                    ventilation.Id.Value,
                    "options.nonResidentialRltTransfers",
                    B8110VentilationReferences.Equation42));
                return null;
            }
            transfer = resolvedTransfer;
        }

        var dailyUsageHours = profile.DailyUsageHours;
        var dailyNightHours = ventilation.NightVentilationAvailable
            ? Math.Min(8.0, profile.DailyNightVentilationHours ?? 8.0)
            : 0.0;
        var nightRate = ventilation.NightVentilationAvailable
            ? Math.Max(ventilation.HygienicAirChangeRatePerHour, profile.NightAirChangePerHour ?? 0.0)
            : 0.0;
        var dailyUsageNightOverlapHours = Math.Max(0.0, dailyUsageHours + dailyNightHours - 24.0);

        for (var month = 0; month < 12; month++)
        {
            var usageDays = profile.MonthlyUsageDays[month];
            var hours = At2025MonthlyTime.ResolveHours(profile, month, options.MonthlyTimeBasisPolicy);
            if (hours <= 0.0)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-016",
                    DiagnosticSeverity.Error,
                    $"Monthly time basis produced a non-positive duration for zone '{zone.Id.Value}', month {month + 1}.",
                    zone.Id.Value,
                    "options.monthlyTimeBasisPolicy",
                    B8110VentilationReferences.Equation36));
                return null;
            }
            nNaturalHeating[month] = ventilation.HygienicAirChangeRatePerHour * dailyUsageHours * usageDays / hours;
            nNaturalCooling[month] =
                (ventilation.HygienicAirChangeRatePerHour * dailyUsageHours * usageDays
                 + nightRate * dailyNightHours * usageDays
                 - ventilation.HygienicAirChangeRatePerHour * dailyUsageNightOverlapHours * usageDays) / hours;

            if (transfer is not null)
            {
                nMechanicalHeating[month] = transfer.HeatingAirChangeRates[month];
                nMechanicalCooling[month] = transfer.CoolingAirChangeRates[month];
                if (nMechanicalHeating[month] < 0.0 || nMechanicalCooling[month] < 0.0)
                {
                    diagnostics.Add(new Diagnostic(
                        "EAW-VNT-CALC-013",
                        DiagnosticSeverity.Error,
                        $"RLT transfer '{transfer.SourceId}' contains a negative monthly air-change rate.",
                        ventilation.Id.Value,
                        "options.nonResidentialRltTransfers",
                        B8110VentilationReferences.Equation42));
                    return null;
                }
            }

            naturalHeating[month] = options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * naturalVolume * nNaturalHeating[month];
            naturalCooling[month] = options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * naturalVolume * nNaturalCooling[month];
            mechanicalHeating[month] = options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * mechanicalVolume * nMechanicalHeating[month] * (1.0 - etaSystemHeating);
            mechanicalCooling[month] = options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * mechanicalVolume * nMechanicalCooling[month] * (1.0 - etaSystemCooling);
            infiltrationConductance[month] = options.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin * mechanicalVolume * infiltration;
            totalHeating[month] = naturalHeating[month] + mechanicalHeating[month] + infiltrationConductance[month];
            totalCooling[month] = naturalCooling[month] + mechanicalCooling[month] + infiltrationConductance[month];
        }

        trace.Add(new CalculationTraceEntry(
            $"B8110-VNT-{zone.Id.Value}-EQ-036-046",
            B8110VentilationReferences.Equation36,
            new Dictionary<string, double>
            {
                ["V_V_m3"] = effectiveVolume,
                ["V_V_nL_m3"] = naturalVolume,
                ["V_V_RLT_m3"] = mechanicalVolume,
                ["n_L_hyg_per_h"] = ventilation.HygienicAirChangeRatePerHour,
                ["n_Inf_per_h"] = infiltration,
                ["t_Nutz_d_h"] = dailyUsageHours,
                ["t_NL_d_h"] = dailyNightHours,
                ["t_overlap_d_h"] = dailyUsageNightOverlapHours,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zone.Id.Value,
                ["usageProfileId"] = profile.Id.Value,
                ["rltTransferSource"] = transfer?.SourceId ?? "not-applicable",
                ["appliedEquations"] = "(36),(37),(38),(39),(40),(41),(42),(43),(44),(45),(46)",
            },
            new Dictionary<string, double>
            {
                ["L_Vh_January_W_per_K"] = totalHeating[0],
                ["L_Vc_January_W_per_K"] = totalCooling[0],
            },
            "SI",
            "Natural and mechanical branches are evaluated separately and summed. Night-ventilation overlap is subtracted once so the larger rate governs overlapping hours. In mixed systems, infiltration is assigned to the mechanically served volume."));

        AddEfficiencyTrace(zone.Id, ventilation, etaBeforeDuct, etaEffective, etaSystemHeating, etaSystemCooling, trace);
        AddInfiltrationTrace(zone.Id, airTightness.AirChangeRateAt50PascalPerHour, infiltration, trace);

        return new ZoneVentilationConductanceResult(
            zone.Id,
            ventilation.Id,
            airTightness.Id,
            ventilation.Mode,
            effectiveVolume,
            mechanicalVolume,
            naturalVolume,
            infiltration,
            etaBeforeDuct,
            etaEffective,
            etaSystemHeating,
            etaSystemCooling,
            new MonthlyValues<AirChangeRatePerHour>(nNaturalHeating),
            new MonthlyValues<AirChangeRatePerHour>(nNaturalCooling),
            new MonthlyValues<AirChangeRatePerHour>(nMechanicalHeating),
            new MonthlyValues<AirChangeRatePerHour>(nMechanicalCooling),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(naturalHeating),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(naturalCooling),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(mechanicalHeating),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(mechanicalCooling),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(infiltrationConductance),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(totalHeating),
            new MonthlyValues<ThermalConductanceWattsPerKelvin>(totalCooling));
    }

    private static IReadOnlyDictionary<VentilationId, NonResidentialRltAirChangeTransfer> BuildTransferLookup(
        VentilationCalculationOptions options,
        List<Diagnostic> diagnostics)
    {
        var result = new Dictionary<VentilationId, NonResidentialRltAirChangeTransfer>();
        foreach (var transfer in options.NonResidentialRltTransfers)
        {
            if (string.IsNullOrWhiteSpace(transfer.VentilationId.Value) || string.IsNullOrWhiteSpace(transfer.SourceId))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-014",
                    DiagnosticSeverity.Error,
                    "Every RLT transfer requires a ventilation definition ID and source ID.",
                    PropertyPath: "options.nonResidentialRltTransfers",
                    NormReference: B8110VentilationReferences.Equation42));
                continue;
            }
            if (!result.TryAdd(transfer.VentilationId, transfer))
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-VNT-CALC-015",
                    DiagnosticSeverity.Error,
                    $"Duplicate RLT transfer for ventilation definition '{transfer.VentilationId.Value}'.",
                    transfer.VentilationId.Value,
                    "options.nonResidentialRltTransfers",
                    B8110VentilationReferences.Equation42));
            }
        }
        return result;
    }

    private static Dictionary<ZoneId, T> BuildUniqueZoneMap<T>(
        IReadOnlyList<T> definitions,
        Func<T, IReadOnlyList<ZoneId>> zones,
        Func<T, string> id,
        string diagnosticCode,
        string label,
        List<Diagnostic> diagnostics)
    {
        var result = new Dictionary<ZoneId, T>();
        foreach (var definition in definitions)
        {
            foreach (var zone in zones(definition))
            {
                if (!result.TryAdd(zone, definition))
                {
                    diagnostics.Add(new Diagnostic(
                        diagnosticCode,
                        DiagnosticSeverity.Error,
                        $"Zone '{zone.Value}' has more than one {label} definition at calculation time.",
                        id(definition),
                        $"useZones[{zone.Value}]",
                        B8110VentilationReferences.Section7));
                }
            }
        }
        return result;
    }

    private static double ResolveInfiltrationRate(double n50) =>
        n50 > 1.50 ? 0.11 : n50 >= 0.60 ? 0.07 * n50 : 0.04;

    private static double ResolveHeatRecoveryTemperatureEfficiency(BuildingCategory category, VentilationDefinition ventilation)
    {
        if (ventilation.Mode == VentilationMode.Natural || !ventilation.HeatRecoveryTemperatureEfficiency.HasValue)
            return 0.0;
        var baseEfficiency = ventilation.HeatRecoveryTemperatureEfficiency.Value;
        if (category == BuildingCategory.NonResidentialBuilding)
            return baseEfficiency;
        return Math.Min(1.0, baseEfficiency + 0.16 * (ventilation.HeatRecoveryMoistureEfficiency ?? 0.0));
    }

    private static void AddEfficiencyTrace(
        ZoneId zoneId,
        VentilationDefinition ventilation,
        double etaBeforeDuct,
        double etaEffective,
        double etaSystemHeating,
        double etaSystemCooling,
        List<CalculationTraceEntry> trace)
    {
        trace.Add(new CalculationTraceEntry(
            $"B8110-VNT-{zoneId.Value}-EQ-025-027",
            B8110VentilationReferences.Equation25,
            new Dictionary<string, double>
            {
                ["eta_5_or_Phi_WRG"] = ventilation.HeatRecoveryTemperatureEfficiency ?? 0.0,
                ["eta_x"] = ventilation.HeatRecoveryMoistureEfficiency ?? 0.0,
                ["f_WRG"] = ventilation.HeatRecoveryDuctCorrectionFactor,
                ["eta_EWT_h"] = ventilation.GroundHeatExchangerEfficiencyHeating,
                ["eta_EWT_c"] = ventilation.GroundHeatExchangerEfficiencyCooling,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zoneId.Value,
                ["appliedEquations"] = "(25),(26),(27),(44),(45)",
            },
            new Dictionary<string, double>
            {
                ["eta_WRG"] = etaBeforeDuct,
                ["eta_WRG_eff"] = etaEffective,
                ["eta_Vges_h"] = etaSystemHeating,
                ["eta_Vges_c"] = etaSystemCooling,
            },
            "SI"));
    }

    private static void AddInfiltrationTrace(ZoneId zoneId, double n50, double infiltration, List<CalculationTraceEntry> trace)
    {
        var reference = n50 > 1.50
            ? B8110VentilationReferences.Equation22
            : n50 >= 0.60
                ? B8110VentilationReferences.Equation23
                : B8110VentilationReferences.Equation24;
        trace.Add(new CalculationTraceEntry(
            $"B8110-VNT-{zoneId.Value}-INFILTRATION",
            reference,
            new Dictionary<string, double> { ["n50_per_h"] = n50 },
            new Dictionary<string, string> { ["zoneId"] = zoneId.Value },
            new Dictionary<string, double> { ["n_Inf_per_h"] = infiltration },
            "SI"));
    }

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> Repeat(double value) =>
        new(Enumerable.Repeat(value, 12));

    private static MonthlyValues<AirChangeRatePerHour> RepeatRate(double value) =>
        new(Enumerable.Repeat(value, 12));

    private static MonthlyValues<ThermalConductanceWattsPerKelvin> SumMonthly(
        IEnumerable<MonthlyValues<ThermalConductanceWattsPerKelvin>> values)
    {
        var sum = new double[12];
        foreach (var value in values)
            for (var i = 0; i < 12; i++)
                sum[i] += value[i];
        return new MonthlyValues<ThermalConductanceWattsPerKelvin>(sum);
    }

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
