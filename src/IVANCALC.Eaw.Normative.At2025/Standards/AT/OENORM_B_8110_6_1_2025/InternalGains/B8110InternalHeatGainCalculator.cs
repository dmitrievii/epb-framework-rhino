using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 9.2 internal-gain kernel. Equations (63) to (65) are evaluated
/// without intermediate rounding. Solar gains and equations (61)/(62) remain outside this kernel.
/// </summary>
public sealed class B8110InternalHeatGainCalculator : IInternalHeatGainCalculator
{
    private readonly IUsageProfileService _usageProfiles;

    public B8110InternalHeatGainCalculator(IUsageProfileService usageProfiles) =>
        _usageProfiles = usageProfiles ?? throw new ArgumentNullException(nameof(usageProfiles));

    public InternalHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        IReadOnlyList<ZoneAnnualLightingEnergyInput>? annualLightingInputs = null,
        InternalHeatGainCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        options ??= InternalHeatGainCalculationOptions.Default;
        annualLightingInputs ??= Array.Empty<ZoneAnnualLightingEnergyInput>();

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(new Diagnostic(
                "EAW-IGAIN-001", DiagnosticSeverity.Error,
                "Prepared project validation contains errors; internal heat gains were not calculated.",
                NormReference: B8110InternalHeatGainReferences.Section92));
            return new InternalHeatGainCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        var knownZones = project.UseZones.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        var annualByZone = new Dictionary<string, ZoneAnnualLightingEnergyInput>(StringComparer.Ordinal);
        foreach (var input in annualLightingInputs)
        {
            var zoneId = input.ZoneId.Value;
            if (!knownZones.Contains(zoneId))
            {
                diagnostics.Add(Error("EAW-IGAIN-002", $"Annual lighting input references unknown zone '{zoneId}'.", zoneId, "annualLightingInputs.zoneId"));
                continue;
            }
            if (!annualByZone.TryAdd(zoneId, input))
            {
                diagnostics.Add(Error("EAW-IGAIN-003", $"Duplicate annual lighting input exists for zone '{zoneId}'.", zoneId, "annualLightingInputs"));
                continue;
            }
            if (!double.IsFinite(input.AnnualLightingEnergyDemandKilowattHoursPerSquareMetre) || input.AnnualLightingEnergyDemandKilowattHoursPerSquareMetre < 0.0)
                diagnostics.Add(Error("EAW-IGAIN-004", $"Zone '{zoneId}' has invalid BelEB.", zoneId, "annualLightingInputs.annualLightingEnergyDemandKilowattHoursPerSquareMetre"));
            if (!double.IsFinite(input.RoomLoadFactor) || input.RoomLoadFactor is <= 0.0 or > 1.0)
                diagnostics.Add(Error("EAW-IGAIN-005", $"Zone '{zoneId}' room-load factor must be within (0,1].", zoneId, "annualLightingInputs.roomLoadFactor"));
            if (string.IsNullOrWhiteSpace(input.SourceId))
                diagnostics.Add(Error("EAW-IGAIN-006", $"Zone '{zoneId}' annual lighting input requires a source identifier.", zoneId, "annualLightingInputs.sourceId"));
        }

        var transfersByZone = project.ExternalBalanceTransfers.ZoneTransfers
            .GroupBy(x => x.ZoneId.Value, StringComparer.Ordinal)
            .Where(x => x.Count() == 1)
            .ToDictionary(x => x.Key, x => x.Single(), StringComparer.Ordinal);

        var trace = new List<CalculationTraceEntry>();
        var zoneResults = new List<ZoneInternalHeatGainResult>();
        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            ResolvedUsageProfile profile;
            try
            {
                profile = zone.ResolveUsageProfile(_usageProfiles);
            }
            catch (Exception ex)
            {
                diagnostics.Add(Error("EAW-IGAIN-007", $"Usage profile '{zone.UsageProfileId.Value}' cannot be resolved: {ex.Message}", zone.Id.Value, "useZones.usageProfileId"));
                continue;
            }

            var expectedGroup = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                ? UsageProfileGroup.NonResidential
                : UsageProfileGroup.Residential;
            if (profile.Group != expectedGroup)
            {
                diagnostics.Add(Error("EAW-IGAIN-008", $"Zone '{zone.Id.Value}' usage profile group does not match the building category.", zone.Id.Value, "useZones.usageProfileId"));
                continue;
            }

            transfersByZone.TryGetValue(zone.Id.Value, out var transfer);
            annualByZone.TryGetValue(zone.Id.Value, out var annualLighting);
            var preparedLighting = transfer?.LightingHeatGains ?? MonthlyValues<EnergyKWh>.Zero;
            var recoverableDhw = transfer?.RecoverableDomesticHotWaterLosses ?? MonthlyValues<EnergyKWh>.Zero;

            if (project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding)
            {
                if (annualLighting is not null)
                    diagnostics.Add(Error("EAW-IGAIN-009", $"Residential zone '{zone.Id.Value}' must not receive a separate BelEB input because equation (63) already includes lighting.", zone.Id.Value, "annualLightingInputs"));
                if (HasPositive(preparedLighting))
                    diagnostics.Add(Error("EAW-IGAIN-010", $"Residential zone '{zone.Id.Value}' contains a separate lighting-gain transfer and would double count lighting in equation (63).", zone.Id.Value, "externalBalanceTransfers.lightingHeatGains"));
            }
            else if (annualLighting is not null && HasPositive(preparedLighting))
            {
                diagnostics.Add(Error("EAW-IGAIN-011", $"Zone '{zone.Id.Value}' provides both annual BelEB and prepared monthly lighting gains.", zone.Id.Value, "annualLightingInputs"));
            }
            else if (options.RequireLightingSourceForNonResidentialZones && annualLighting is null && transfer is null)
            {
                diagnostics.Add(Error("EAW-IGAIN-012", $"Non-residential zone '{zone.Id.Value}' has no lighting-gain source.", zone.Id.Value, "externalBalanceTransfers"));
            }

            if (profile.AnnualUsageDays <= 0.0 && project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
                diagnostics.Add(Error("EAW-IGAIN-013", $"Zone '{zone.Id.Value}' annual usage days must be positive for equations (64) and (65).", zone.Id.Value, "usageProfile.monthlyUsageDays"));
            if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && !profile.InternalGainsCoolingWattsPerSquareMetre.HasValue)
                diagnostics.Add(Error("EAW-IGAIN-016", $"Zone '{zone.Id.Value}' non-residential profile has no applicable q_i,c value.", zone.Id.Value, "usageProfile.internalGainsCoolingWattsPerSquareMetre"));
            if (zone.ResidentialCoolingInternalGainsWattsPerSquareMetre is { } projectQiC)
            {
                if (!double.IsFinite(projectQiC) || projectQiC < 0d)
                    diagnostics.Add(Error("EAW-IGAIN-017", $"Zone '{zone.Id.Value}' residential cooling internal-gain override must be finite and >= 0 W/m².", zone.Id.Value, "useZones.residentialCoolingInternalGainsWattsPerSquareMetre"));
                else if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
                    diagnostics.Add(Error("EAW-IGAIN-018", $"Zone '{zone.Id.Value}' uses a residential cooling internal-gain override in a non-residential building. Non-residential q_i,c remains source profile data.", zone.Id.Value, "useZones.residentialCoolingInternalGainsWattsPerSquareMetre"));
                else
                    diagnostics.Add(new Diagnostic("EAW-IGAIN-117", DiagnosticSeverity.Information,
                        $"Residential cooling internal-gain PROJECT OVERRIDE is active for zone '{zone.Id.Value}': {projectQiC:0.###} W/m². Normative equation (63) remains unchanged; the value enters only the scenario-adjusted cooling branch.",
                        zone.Id.Value, "useZones.residentialCoolingInternalGainsWattsPerSquareMetre", B8110InternalHeatGainReferences.Section92));
            }

            if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error && x.ObjectId == zone.Id.Value))
                continue;

            zoneResults.Add(CalculateZone(
                project.RegulatoryContext.BuildingCategory,
                zone,
                profile,
                transfer,
                annualLighting,
                options,
                diagnostics,
                trace));
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new InternalHeatGainCalculation(null, OrderDiagnostics(diagnostics));

        var baseHeating = SumMonthly(zoneResults.Select(x => x.OccupancyEquipmentAndBaseGainsHeating));
        var baseCooling = SumMonthly(zoneResults.Select(x => x.OccupancyEquipmentAndBaseGainsCooling));
        var lightingHeating = SumMonthly(zoneResults.Select(x => x.LightingGainsHeating));
        var lightingCooling = SumMonthly(zoneResults.Select(x => x.LightingGainsCooling));
        var dhw = SumMonthly(zoneResults.Select(x => x.RecoverableDomesticHotWaterGains));
        var normativeHeating = SumMonthly(zoneResults.Select(x => x.NormativeInternalGainsHeating));
        var normativeCooling = SumMonthly(zoneResults.Select(x => x.NormativeInternalGainsCooling));
        var adjustedHeating = SumMonthly(zoneResults.Select(x => x.AdjustedInternalGainsHeating));
        var adjustedCooling = SumMonthly(zoneResults.Select(x => x.AdjustedInternalGainsCooling));
        var residentialCoolingOverrides = SumMonthly(zoneResults.Select(x => x.ResidentialCoolingInternalGainsOverride));

        trace.Add(new CalculationTraceEntry(
            "B8110-IGAIN-BUILDING-CLOSURE",
            project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                ? B8110InternalHeatGainReferences.Equation64
                : B8110InternalHeatGainReferences.Equation63,
            new Dictionary<string, double>
            {
                ["zoneCount"] = zoneResults.Count,
                ["baseHeatingJanuary_kWh"] = baseHeating.January,
                ["lightingHeatingJanuary_kWh"] = lightingHeating.January,
                ["recoverableDhwJanuary_kWh"] = dhw.January,
            },
            new Dictionary<string, string>
            {
                ["buildingCategory"] = project.RegulatoryContext.BuildingCategory.ToString(),
                ["lightingRoomLoadFactorPolicy"] = options.LightingRoomLoadFactorPolicy.ToString(),
            },
            new Dictionary<string, double>
            {
                ["normativeHeatingJanuary_kWh"] = normativeHeating.January,
                ["adjustedHeatingJanuary_kWh"] = adjustedHeating.January,
                ["normativeCoolingJanuary_kWh"] = normativeCooling.January,
                ["adjustedCoolingJanuary_kWh"] = adjustedCooling.January,
                ["residentialCoolingOverrideJanuary_kWh"] = residentialCoolingOverrides.January,
            },
            "SI",
            "Building totals are sums of unrounded zone vectors; recoverable DHW gains remain separately identifiable."));

        var result = new InternalHeatGainResult(
            project.RegulatoryContext.BuildingCategory,
            options.LightingRoomLoadFactorPolicy,
            options.IncludeRecoverableDomesticHotWaterLosses,
            zoneResults.Count == 0 ? MonthlyValues<DurationHours>.Zero : zoneResults[0].MonthDurationHours,
            baseHeating,
            baseCooling,
            lightingHeating,
            lightingCooling,
            dhw,
            normativeHeating,
            normativeCooling,
            adjustedHeating,
            adjustedCooling,
            normativeHeating.AnnualSum,
            normativeCooling.AnnualSum,
            adjustedHeating.AnnualSum,
            adjustedCooling.AnnualSum,
            zoneResults.OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal).ToArray(),
            new CalculationTrace(trace.ToArray()))
        {
            ResidentialCoolingInternalGainsOverrides = residentialCoolingOverrides,
        };

        return new InternalHeatGainCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static ZoneInternalHeatGainResult CalculateZone(
        BuildingCategory category,
        EawUseZone zone,
        ResolvedUsageProfile profile,
        ZoneExternalBalanceTransfer? transfer,
        ZoneAnnualLightingEnergyInput? annualLighting,
        InternalHeatGainCalculationOptions options,
        List<Diagnostic> diagnostics,
        List<CalculationTraceEntry> trace)
    {
        var equationArea = zone.ConditionedGrossFloorAreaSquareMetres * 0.8;
        var baseHeating = new double[12];
        var baseCooling = new double[12];
        var lightingHeating = new double[12];
        var lightingCooling = new double[12];
        var residentialCoolingOverride = new double[12];
        var dhw = transfer?.RecoverableDomesticHotWaterLosses.ToArray() ?? new double[12];
        var lightingMethod = "ResidentialEquation63IntegratedLighting";
        var monthHours = ResolveMonthHours(profile, options.MonthlyTimeBasisPolicy);
        var coolingGainDensity = profile.InternalGainsCoolingWattsPerSquareMetre ?? 0.0;

        for (var month = 0; month < 12; month++)
        {
            var hours = monthHours[month];
            baseHeating[month] = profile.InternalGainsHeatingWattsPerSquareMetre * equationArea * hours / 1000.0;
            if (category != BuildingCategory.NonResidentialBuilding && zone.ResidentialCoolingInternalGainsWattsPerSquareMetre is { } projectQiC)
                residentialCoolingOverride[month] = projectQiC * equationArea * hours / 1000.0;
            if (category == BuildingCategory.NonResidentialBuilding)
            {
                baseCooling[month] = coolingGainDensity * equationArea * hours / 1000.0;
                if (annualLighting is not null)
                {
                    var usageFraction = profile.MonthlyUsageDays[month] / profile.AnnualUsageDays;
                    var factor = options.LightingRoomLoadFactorPolicy == LightingRoomLoadFactorPolicy.PrintedDenominator
                        ? usageFraction / annualLighting.RoomLoadFactor
                        : usageFraction * annualLighting.RoomLoadFactor;
                    lightingCooling[month] = annualLighting.AnnualLightingEnergyDemandKilowattHoursPerSquareMetre
                        * zone.ConditionedGrossFloorAreaSquareMetres * factor;
                    lightingMethod = options.LightingRoomLoadFactorPolicy == LightingRoomLoadFactorPolicy.PrintedDenominator
                        ? "AnnualBelEBEquation65PrintedDenominator"
                        : "AnnualBelEBAuditMultiplier";
                }
                else
                {
                    lightingCooling[month] = transfer is null ? 0.0 : transfer.LightingHeatGains[month];
                    lightingMethod = "PreparedMonthlyCoolingCaseLightingTransfer";
                }
                lightingHeating[month] = 0.5 * lightingCooling[month];
            }
        }

        if (annualLighting is not null && annualLighting.RoomLoadFactor < 1.0)
        {
            diagnostics.Add(new Diagnostic(
                options.LightingRoomLoadFactorPolicy == LightingRoomLoadFactorPolicy.PrintedDenominator ? "EAW-IGAIN-014" : "EAW-IGAIN-015",
                options.LightingRoomLoadFactorPolicy == LightingRoomLoadFactorPolicy.PrintedDenominator ? DiagnosticSeverity.Warning : DiagnosticSeverity.Information,
                options.LightingRoomLoadFactorPolicy == LightingRoomLoadFactorPolicy.PrintedDenominator
                    ? "Equation (64)/(65) printed denominator policy increases lighting gains when mu_L is below one; ANOM-008 remains validation-pending."
                    : "Audit-only room-load-factor multiplier policy is active; this is not the printed equation.",
                zone.Id.Value,
                "annualLightingInputs.roomLoadFactor",
                B8110InternalHeatGainReferences.Table11));
        }

        var baseHeatingVector = new MonthlyValues<EnergyKWh>(baseHeating);
        var baseCoolingVector = new MonthlyValues<EnergyKWh>(baseCooling);
        var lightingHeatingVector = new MonthlyValues<EnergyKWh>(lightingHeating);
        var lightingCoolingVector = new MonthlyValues<EnergyKWh>(lightingCooling);
        var dhwVector = new MonthlyValues<EnergyKWh>(dhw);
        var residentialCoolingOverrideVector = new MonthlyValues<EnergyKWh>(residentialCoolingOverride);
        var normativeHeating = Add(baseHeatingVector, lightingHeatingVector);
        var normativeCooling = Add(baseCoolingVector, lightingCoolingVector);
        var adjustedHeating = options.IncludeRecoverableDomesticHotWaterLosses
            ? Add(normativeHeating, dhwVector)
            : normativeHeating;
        var adjustedCooling = Add(normativeCooling, residentialCoolingOverrideVector);

        var reference = category == BuildingCategory.NonResidentialBuilding
            ? B8110InternalHeatGainReferences.Equation64
            : B8110InternalHeatGainReferences.Equation63;
        trace.Add(new CalculationTraceEntry(
            $"B8110-IGAIN-{zone.Id.Value}",
            reference,
            new Dictionary<string, double>
            {
                ["BGF_m2"] = zone.ConditionedGrossFloorAreaSquareMetres,
                ["equationArea_0_8_BGF_m2"] = equationArea,
                ["q_i_h_W_per_m2"] = profile.InternalGainsHeatingWattsPerSquareMetre,
                ["q_i_c_W_per_m2"] = coolingGainDensity,
                ["q_i_c_project_override_W_per_m2"] = zone.ResidentialCoolingInternalGainsWattsPerSquareMetre ?? 0.0,
                ["t_January_h"] = monthHours.January,
                ["d_Nutz_January"] = profile.MonthlyUsageDays.January,
                ["d_Nutz_annual"] = profile.AnnualUsageDays,
                ["BelEB_kWh_per_m2_a"] = annualLighting?.AnnualLightingEnergyDemandKilowattHoursPerSquareMetre ?? 0.0,
                ["mu_L"] = annualLighting?.RoomLoadFactor ?? 1.0,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zone.Id.Value,
                ["usageProfileId"] = profile.Id.Value,
                ["lightingInputMethod"] = lightingMethod,
                ["roomLoadFactorPolicy"] = options.LightingRoomLoadFactorPolicy.ToString(),
                ["monthlyTimeBasisPolicy"] = options.MonthlyTimeBasisPolicy.ToString(),
                ["appliedEquations"] = category == BuildingCategory.NonResidentialBuilding ? "(64),(65)" : "(63)",
            },
            new Dictionary<string, double>
            {
                ["Q_i_norm_h_January_kWh"] = normativeHeating.January,
                ["Q_i_norm_c_January_kWh"] = normativeCooling.January,
                ["Q_i_adjusted_h_January_kWh"] = adjustedHeating.January,
                ["Q_i_adjusted_c_January_kWh"] = adjustedCooling.January,
                ["Q_i_project_res_c_January_kWh"] = residentialCoolingOverrideVector.January,
            },
            "SI",
            "No intermediate rounding. Prepared monthly lighting transfer represents the cooling-case lighting term; the heating branch uses factor 0.5. Residential project q_i,c, when supplied, is separate from the normative equation (63) result and enters only adjusted cooling."));

        return new ZoneInternalHeatGainResult(
            zone.Id,
            zone.UsageProfileId,
            category,
            zone.ConditionedGrossFloorAreaSquareMetres,
            equationArea,
            profile.InternalGainsHeatingWattsPerSquareMetre,
            coolingGainDensity,
            monthHours,
            profile.MonthlyUsageDays,
            baseHeatingVector,
            baseCoolingVector,
            lightingHeatingVector,
            lightingCoolingVector,
            dhwVector,
            normativeHeating,
            normativeCooling,
            adjustedHeating,
            adjustedCooling,
            lightingMethod,
            annualLighting?.AnnualLightingEnergyDemandKilowattHoursPerSquareMetre,
            annualLighting?.RoomLoadFactor)
        {
            ResidentialCoolingInternalGainsOverrideWattsPerSquareMetre = zone.ResidentialCoolingInternalGainsWattsPerSquareMetre,
            ResidentialCoolingInternalGainsOverride = residentialCoolingOverrideVector,
        };
    }


    private static MonthlyValues<DurationHours> ResolveMonthHours(
        ResolvedUsageProfile profile,
        MonthlyTimeBasisPolicy policy) =>
        new(At2025MonthlyTime.ResolveHours(profile, policy));

    private static bool HasPositive(MonthlyValues<EnergyKWh> values) => values.ToArray().Any(x => x > 0.0);

    private static MonthlyValues<EnergyKWh> Add(MonthlyValues<EnergyKWh> left, MonthlyValues<EnergyKWh> right) =>
        new(Enumerable.Range(0, 12).Select(i => left[i] + right[i]));

    private static MonthlyValues<EnergyKWh> SumMonthly(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var sum = new double[12];
        foreach (var vector in vectors)
            for (var i = 0; i < 12; i++) sum[i] += vector[i];
        return new MonthlyValues<EnergyKWh>(sum);
    }

    private static Diagnostic Error(string code, string message, string? objectId, string? path) =>
        new(code, DiagnosticSeverity.Error, message, objectId, path, B8110InternalHeatGainReferences.Section92);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
