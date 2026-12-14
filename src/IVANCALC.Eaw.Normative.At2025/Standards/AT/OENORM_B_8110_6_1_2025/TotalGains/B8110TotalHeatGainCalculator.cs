using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 9.1 total-heat-gain kernel. Equations (61) and (62) are evaluated
/// without intermediate rounding. ANOM-001 remains an explicit executable policy pending complete
/// B 8110-6-2 validation.
/// </summary>
public sealed class B8110TotalHeatGainCalculator : ITotalHeatGainCalculator
{
    private readonly IUsageProfileService _usageProfiles;

    public B8110TotalHeatGainCalculator(IUsageProfileService usageProfiles) =>
        _usageProfiles = usageProfiles ?? throw new ArgumentNullException(nameof(usageProfiles));

    public TotalHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        TransmissionConductanceResult transmission,
        InternalHeatGainResult internalGains,
        SolarHeatGainResult solarGains,
        TotalHeatGainCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(internalGains);
        ArgumentNullException.ThrowIfNull(solarGains);
        options ??= TotalHeatGainCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-TGAIN-001", "Prepared project validation contains errors; total heat gains were not calculated.", null, null));
            return new TotalHeatGainCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        if (internalGains.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-TGAIN-002", "Internal-gain building category does not match the prepared project.", null, "internalGains.buildingCategory"));
        if (solarGains.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-TGAIN-003", "Solar-gain building category does not match the prepared project.", null, "solarGains.buildingCategory"));
        if (solarGains.ClimateBasis != climate.Basis)
            diagnostics.Add(Error("EAW-TGAIN-004", "Solar-gain climate basis does not match the climate result.", null, "solarGains.climateBasis"));

        var transmissionByZone = IndexUnique(
            transmission.Zones,
            x => x.ZoneId.Value,
            "EAW-TGAIN-005",
            "transmission.Zones",
            diagnostics);
        var internalByZone = IndexUnique(
            internalGains.Zones,
            x => x.ZoneId.Value,
            "EAW-TGAIN-006",
            "internalGains.Zones",
            diagnostics);
        var solarByZone = IndexUnique(
            solarGains.Zones,
            x => x.ZoneId.Value,
            "EAW-TGAIN-007",
            "solarGains.Zones",
            diagnostics);

        var trace = new List<CalculationTraceEntry>();
        var zoneResults = new List<ZoneTotalHeatGainResult>();
        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!transmissionByZone.TryGetValue(zone.Id.Value, out var zoneTransmission) ||
                !internalByZone.TryGetValue(zone.Id.Value, out var zoneInternal) ||
                !solarByZone.TryGetValue(zone.Id.Value, out var zoneSolar))
            {
                diagnostics.Add(Error(
                    "EAW-TGAIN-008",
                    $"Zone '{zone.Id.Value}' is missing a transmission, internal-gain, or solar-gain upstream result.",
                    zone.Id.Value,
                    "upstreamResults"));
                continue;
            }

            ResolvedUsageProfile profile;
            try
            {
                profile = zone.ResolveUsageProfile(_usageProfiles);
            }
            catch (Exception ex)
            {
                diagnostics.Add(Error(
                    "EAW-TGAIN-009",
                    $"Usage profile '{zone.UsageProfileId.Value}' cannot be resolved: {ex.Message}",
                    zone.Id.Value,
                    "useZones.usageProfileId"));
                continue;
            }

            zoneResults.Add(CalculateZone(
                zone,
                profile,
                climate,
                zoneTransmission,
                zoneInternal,
                zoneSolar,
                internalGains.MonthDurationHours,
                options,
                diagnostics,
                trace));
        }

        if (options.RequireUpstreamClosure)
            ValidateClosure(project, transmission, internalGains, solarGains, diagnostics);

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new TotalHeatGainCalculation(null, OrderDiagnostics(diagnostics));

        var internalHeating = SumMonthly(zoneResults.Select(x => x.InternalGainsHeating));
        var internalCooling = SumMonthly(zoneResults.Select(x => x.InternalGainsCooling));
        var solarHeating = SumMonthly(zoneResults.Select(x => x.SolarGainsHeating));
        var solarCooling = SumMonthly(zoneResults.Select(x => x.SolarGainsCooling));
        var signedTransmission = SumMonthly(zoneResults.Select(x => x.Equation62SignedTransmissionTerm));
        var appliedTransmission = SumMonthly(zoneResults.Select(x => x.AppliedTransmissionGainHeating));
        var totalHeating = SumMonthly(zoneResults.Select(x => x.TotalGainsHeating));
        var totalCooling = SumMonthly(zoneResults.Select(x => x.TotalGainsCooling));

        trace.Add(new CalculationTraceEntry(
            "B8110-TGAIN-BUILDING-CLOSURE",
            B8110TotalHeatGainReferences.Section91,
            new Dictionary<string, double>
            {
                ["zoneCount"] = zoneResults.Count,
                ["Q_i_h_January_kWh"] = internalHeating.January,
                ["Q_s_h_January_kWh"] = solarHeating.January,
                ["Q_T_h_eq62_January_kWh"] = signedTransmission.January,
            },
            new Dictionary<string, string>
            {
                ["internalGainBasis"] = options.InternalGainBasis.ToString(),
                ["transmissionGainPolicy"] = options.HeatingTransmissionGainPolicy.ToString(),
            },
            new Dictionary<string, double>
            {
                ["Q_g_h_January_kWh"] = totalHeating.January,
                ["Q_g_c_January_kWh"] = totalCooling.January,
                ["Q_g_h_annual_kWh"] = totalHeating.AnnualSum,
            },
            "SI",
            "Building vectors are sums of unrounded temperature-zone vectors."));

        var result = new TotalHeatGainResult(
            project.RegulatoryContext.BuildingCategory,
            climate.Basis,
            options.HeatingTransmissionGainPolicy,
            options.InternalGainBasis,
            internalHeating,
            internalCooling,
            solarHeating,
            solarCooling,
            signedTransmission,
            appliedTransmission,
            totalHeating,
            totalCooling,
            totalHeating.AnnualSum,
            totalCooling.AnnualSum,
            zoneResults.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray(),
            new CalculationTrace(trace.ToArray()));

        return new TotalHeatGainCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static ZoneTotalHeatGainResult CalculateZone(
        EawUseZone zone,
        ResolvedUsageProfile profile,
        ClimateResult climate,
        ZoneTransmissionResult transmission,
        ZoneInternalHeatGainResult internalGains,
        ZoneSolarHeatGainResult solarGains,
        MonthlyValues<DurationHours> monthDurationHours,
        TotalHeatGainCalculationOptions options,
        List<Diagnostic> diagnostics,
        List<CalculationTraceEntry> trace)
    {
        var internalHeating = options.InternalGainBasis == InternalGainScenarioBasis.ScenarioAdjusted
            ? internalGains.AdjustedInternalGainsHeating
            : internalGains.NormativeInternalGainsHeating;
        var internalCooling = options.InternalGainBasis == InternalGainScenarioBasis.ScenarioAdjusted
            ? internalGains.AdjustedInternalGainsCooling
            : internalGains.NormativeInternalGainsCooling;

        var signedTransmission = new double[12];
        var appliedTransmission = new double[12];
        var totalHeating = new double[12];
        var totalCooling = new double[12];
        var branches = new string[12];
        var printedAnomalyBranchUsed = false;

        for (var month = 0; month < 12; month++)
        {
            var outside = climate.MonthlyOutdoorTemperatureCelsius[month];
            if (profile.HeatingSetpointCelsius >= outside)
            {
                branches[month] = "Equation61";
            }
            else
            {
                branches[month] = "Equation62";
                signedTransmission[month] = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin
                    * (profile.HeatingSetpointCelsius - outside)
                    * monthDurationHours[month]
                    / 1000.0;
                appliedTransmission[month] = options.HeatingTransmissionGainPolicy switch
                {
                    HeatingTransmissionGainPolicy.PrintedSignedEquationTerm => signedTransmission[month],
                    HeatingTransmissionGainPolicy.PositiveMagnitudeAuditOnly => Math.Max(0.0, -signedTransmission[month]),
                    HeatingTransmissionGainPolicy.ExcludeTransmissionGainAuditOnly => 0.0,
                    _ => throw new ArgumentOutOfRangeException(nameof(options.HeatingTransmissionGainPolicy)),
                };
                printedAnomalyBranchUsed |= options.HeatingTransmissionGainPolicy == HeatingTransmissionGainPolicy.PrintedSignedEquationTerm;
            }

            totalHeating[month] = internalHeating[month] + solarGains.TotalSolarGainsHeating[month] + appliedTransmission[month];
            totalCooling[month] = internalCooling[month] + solarGains.TotalSolarGainsCooling[month];
        }

        if (branches.Contains("Equation62", StringComparer.Ordinal))
        {
            if (printedAnomalyBranchUsed)
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TGAIN-012",
                    DiagnosticSeverity.Warning,
                    "Equation (62) printed signed-term policy is active. The added transmission term is negative when the outdoor temperature exceeds the heating setpoint; ANOM-001 remains validation-pending.",
                    zone.Id.Value,
                    "options.heatingTransmissionGainPolicy",
                    B8110TotalHeatGainReferences.Equation62));
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    "EAW-TGAIN-013",
                    DiagnosticSeverity.Information,
                    "An audit-only alternative to the printed equation (62) transmission term is active.",
                    zone.Id.Value,
                    "options.heatingTransmissionGainPolicy",
                    B8110TotalHeatGainReferences.Equation62));
            }
        }

        var signedVector = new MonthlyValues<EnergyKWh>(signedTransmission);
        var appliedVector = new MonthlyValues<EnergyKWh>(appliedTransmission);
        var totalHeatingVector = new MonthlyValues<EnergyKWh>(totalHeating);
        var totalCoolingVector = new MonthlyValues<EnergyKWh>(totalCooling);

        trace.Add(new CalculationTraceEntry(
            $"B8110-TGAIN-{zone.Id.Value}",
            branches.Contains("Equation62", StringComparer.Ordinal)
                ? B8110TotalHeatGainReferences.Equation62
                : B8110TotalHeatGainReferences.Equation61,
            new Dictionary<string, double>
            {
                ["theta_i_h_degC"] = profile.HeatingSetpointCelsius,
                ["theta_e_January_degC"] = climate.MonthlyOutdoorTemperatureCelsius.January,
                ["L_T_h_W_per_K"] = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                ["t_January_h"] = monthDurationHours.January,
                ["Q_i_h_January_kWh"] = internalHeating.January,
                ["Q_s_h_January_kWh"] = solarGains.TotalSolarGainsHeating.January,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zone.Id.Value,
                ["usageProfileId"] = zone.UsageProfileId.Value,
                ["JanuaryBranch"] = branches[0],
                ["transmissionGainPolicy"] = options.HeatingTransmissionGainPolicy.ToString(),
                ["internalGainBasis"] = options.InternalGainBasis.ToString(),
            },
            new Dictionary<string, double>
            {
                ["Q_T_h_eq62_January_kWh"] = signedVector.January,
                ["Q_T_h_applied_January_kWh"] = appliedVector.January,
                ["Q_g_h_January_kWh"] = totalHeatingVector.January,
                ["Q_g_c_January_kWh"] = totalCoolingVector.January,
            },
            "SI",
            "Equation (61)/(62) branch is selected month by month. Cooling total gains contain cooling-case internal and solar gains only."));

        return new ZoneTotalHeatGainResult(
            zone.Id,
            zone.UsageProfileId,
            profile.HeatingSetpointCelsius,
            climate.MonthlyOutdoorTemperatureCelsius,
            internalHeating,
            internalCooling,
            solarGains.TotalSolarGainsHeating,
            solarGains.TotalSolarGainsCooling,
            signedVector,
            appliedVector,
            totalHeatingVector,
            totalCoolingVector,
            branches);
    }

    private static void ValidateClosure(
        EawProject project,
        TransmissionConductanceResult transmission,
        InternalHeatGainResult internalGains,
        SolarHeatGainResult solarGains,
        List<Diagnostic> diagnostics)
    {
        var zoneTransmissionH = transmission.Zones.Sum(x => x.TotalTransmissionConductanceHeatingWattsPerKelvin);
        var zoneTransmissionC = transmission.Zones.Sum(x => x.TotalTransmissionConductanceCoolingWattsPerKelvin);
        if (!Nearly(zoneTransmissionH, transmission.TotalTransmissionConductanceHeatingWattsPerKelvin) ||
            !Nearly(zoneTransmissionC, transmission.TotalTransmissionConductanceCoolingWattsPerKelvin))
            diagnostics.Add(Error("EAW-TGAIN-010", "Transmission zone totals do not close to the building result.", null, "transmission.Zones"));

        var internalCloses =
            MonthlyNearly(SumMonthly(internalGains.Zones.Select(x => x.NormativeInternalGainsHeating)), internalGains.NormativeInternalGainsHeating) &&
            MonthlyNearly(SumMonthly(internalGains.Zones.Select(x => x.NormativeInternalGainsCooling)), internalGains.NormativeInternalGainsCooling) &&
            MonthlyNearly(SumMonthly(internalGains.Zones.Select(x => x.AdjustedInternalGainsHeating)), internalGains.AdjustedInternalGainsHeating) &&
            MonthlyNearly(SumMonthly(internalGains.Zones.Select(x => x.AdjustedInternalGainsCooling)), internalGains.AdjustedInternalGainsCooling);
        var solarCloses =
            MonthlyNearly(SumMonthly(solarGains.Zones.Select(x => x.TotalSolarGainsHeating)), solarGains.TotalSolarGainsHeating) &&
            MonthlyNearly(SumMonthly(solarGains.Zones.Select(x => x.TotalSolarGainsCooling)), solarGains.TotalSolarGainsCooling);
        if (!internalCloses || !solarCloses)
            diagnostics.Add(Error("EAW-TGAIN-011", "Internal or solar zone vectors do not close to their building result.", null, "upstreamResults.Zones"));

        var projectZones = project.UseZones.Select(x => x.Id.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var resultZones = internalGains.Zones.Select(x => x.ZoneId.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        if (!projectZones.SequenceEqual(resultZones, StringComparer.Ordinal))
            diagnostics.Add(Error("EAW-TGAIN-014", "Internal-gain zone set does not equal the prepared-project zone set.", null, "internalGains.Zones"));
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
                diagnostics.Add(Error(diagnosticCode, $"Duplicate upstream result exists for zone '{key}'.", key, propertyPath));
        }
        return result;
    }

    private static MonthlyValues<EnergyKWh> SumMonthly(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var sum = new double[12];
        foreach (var vector in vectors)
            for (var month = 0; month < 12; month++) sum[month] += vector[month];
        return new MonthlyValues<EnergyKWh>(sum);
    }

    private static bool MonthlyNearly(MonthlyValues<EnergyKWh> left, MonthlyValues<EnergyKWh> right) =>
        Enumerable.Range(0, 12).All(month => Nearly(left[month], right[month]));

    private static bool Nearly(double left, double right) =>
        Math.Abs(left - right) <= 1e-9 * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));

    private static Diagnostic Error(string code, string message, string? objectId, string? path) =>
        new(code, DiagnosticSeverity.Error, message, objectId, path, B8110TotalHeatGainReferences.Section91);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
