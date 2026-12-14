using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.SolarGains;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 9.3 solar-gain kernel. Equations (66) to (76) are evaluated
/// without intermediate rounding. Transparent insulation and complex glazed porches enter through
/// explicit prepared transfers; equation (71) is exposed as a pure utility.
/// </summary>
public sealed class B8110SolarHeatGainCalculator : ISolarHeatGainCalculator
{
    private readonly B8110SolarFactorCatalog _catalog;

    public B8110SolarHeatGainCalculator(B8110SolarFactorCatalog? catalog = null) =>
        _catalog = catalog ?? new B8110SolarFactorCatalog();

    public SolarHeatGainCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        IReadOnlyList<DetailedPermanentShadingInput>? detailedShadingInputs = null,
        IReadOnlyList<OpaqueSolarGainInput>? opaqueSolarInputs = null,
        IReadOnlyList<ZoneAdditionalSolarGainTransfer>? additionalTransfers = null,
        SolarHeatGainCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(climate);
        detailedShadingInputs ??= Array.Empty<DetailedPermanentShadingInput>();
        opaqueSolarInputs ??= Array.Empty<OpaqueSolarGainInput>();
        additionalTransfers ??= Array.Empty<ZoneAdditionalSolarGainTransfer>();
        options ??= SolarHeatGainCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-SGAIN-001", "Prepared project validation contains errors; solar gains were not calculated."));
            return new SolarHeatGainCalculation(null, OrderDiagnostics(diagnostics));
        }

        var project = preparedProject.Project;
        var knownZones = project.UseZones.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        var detailedByElement = IndexDetailed(detailedShadingInputs, project, diagnostics);
        var opaqueByElement = IndexOpaque(opaqueSolarInputs, project, diagnostics);
        var additionalByZone = IndexAdditional(additionalTransfers, knownZones, diagnostics);
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new SolarHeatGainCalculation(null, OrderDiagnostics(diagnostics));

        var climateByElement = climate.SurfaceIrradiation.ToDictionary(x => x.Orientation.SurfaceId.Value, StringComparer.Ordinal);
        var transparentResults = new List<TransparentSolarElementResult>();
        var opaqueResults = new List<OpaqueSolarElementResult>();
        var trace = new List<CalculationTraceEntry>();

        foreach (var element in project.TransparentElements.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (element.BoundaryType is BoundaryType.ConditionedAdjacentZone or BoundaryType.ConditionedAdjacentBuilding) continue;
            if (element.BoundaryType == BoundaryType.UnconditionedSpace)
            {
                diagnostics.Add(new Diagnostic("EAW-SGAIN-018", DiagnosticSeverity.Warning,
                    $"Transparent element '{element.Id.Value}' borders an unconditioned space and is excluded from the direct collector path; use a prepared glazed-porch/additional transfer when applicable.",
                    element.Id.Value, $"transparentElements[{element.Id.Value}]", B8110SolarHeatGainReferences.Equation71));
                continue;
            }
            if (!climateByElement.TryGetValue(element.Id.Value, out var irradiation))
            {
                var severity = options.RequireClimateSurfaceForEveryOutdoorTransparentElement ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning;
                diagnostics.Add(new Diagnostic("EAW-SGAIN-004", severity,
                    $"No surface irradiation exists for transparent element '{element.Id.Value}'.",
                    element.Id.Value, "climate.surfaceIrradiation", B8110SolarHeatGainReferences.Section93));
                continue;
            }

            var factors = ResolvePermanentFactors(project, element, detailedByElement, options.PermanentShadingFactorMethod, diagnostics);
            if (factors is null) continue;
            var transparentResult = CalculateTransparent(project.RegulatoryContext.BuildingCategory, element, irradiation,
                factors.Heating, factors.Cooling, factors.SourceId, options, trace, diagnostics);
            if (transparentResult is not null) transparentResults.Add(transparentResult);
        }

        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && options.IncludeOpaqueCoolingGains)
        {
            foreach (var input in opaqueByElement.Values.OrderBy(x => x.ElementId.Value, StringComparer.Ordinal))
            {
                var element = project.OpaqueElements.Single(x => x.Id.Value == input.ElementId.Value);
                if (element.BoundaryType != BoundaryType.OutdoorAir)
                {
                    diagnostics.Add(new Diagnostic("EAW-SGAIN-013", DiagnosticSeverity.Error,
                        $"Opaque solar input '{input.ElementId.Value}' requires an OutdoorAir element.", input.ElementId.Value,
                        "opaqueSolarInputs.elementId", B8110SolarHeatGainReferences.Equation76));
                    continue;
                }
                var value = element.ThermalTransmittanceWattsPerSquareMetreKelvin * element.AreaSquareMetres
                    * input.OrientationTiltFactor * input.IrradiationCorrectionKiloKelvinHoursPerMonth;
                var monthly = ConstantEnergy(value);
                opaqueResults.Add(new OpaqueSolarElementResult(element.Id, element.ZoneId,
                    element.ThermalTransmittanceWattsPerSquareMetreKelvin, element.AreaSquareMetres,
                    input.OrientationTiltFactor, input.IrradiationCorrectionKiloKelvinHoursPerMonth, monthly, input.SourceId));
                trace.Add(new CalculationTraceEntry(
                    $"B8110-SGAIN-OPAQ-{element.Id.Value}", B8110SolarHeatGainReferences.Equation76,
                    new Dictionary<string, double>
                    {
                        ["U_W_per_m2K"] = element.ThermalTransmittanceWattsPerSquareMetreKelvin,
                        ["A_op_m2"] = element.AreaSquareMetres,
                        ["Z_ON"] = input.OrientationTiltFactor,
                        ["f_op_kKh_per_month"] = input.IrradiationCorrectionKiloKelvinHoursPerMonth,
                    },
                    new Dictionary<string, string> { ["elementId"] = element.Id.Value, ["sourceId"] = input.SourceId },
                    new Dictionary<string, double> { ["Q_opak_January_kWh"] = monthly.January },
                    "SI", "Equation (76) produces the same prepared monthly value for each month; no intermediate rounding."));
            }
        }

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new SolarHeatGainCalculation(null, OrderDiagnostics(diagnostics));

        var zoneResults = new List<ZoneSolarHeatGainResult>();
        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            var transH = SumMonthly(transparentResults.Where(x => x.ZoneId == zone.Id).Select(x => x.SolarGainsHeating));
            var transC = SumMonthly(transparentResults.Where(x => x.ZoneId == zone.Id).Select(x => x.SolarGainsCooling));
            var opaqueC = SumMonthly(opaqueResults.Where(x => x.ZoneId == zone.Id).Select(x => x.SolarGainsCooling));
            additionalByZone.TryGetValue(zone.Id.Value, out var transfer);
            var addH = options.IncludeAdditionalTransfers && transfer is not null ? transfer.HeatingGains : ZeroEnergy();
            var addC = options.IncludeAdditionalTransfers && transfer is not null ? transfer.CoolingGains : ZeroEnergy();
            if (options.IncludeAdditionalTransfers && transfer is not null)
            {
                trace.Add(new CalculationTraceEntry(
                    $"B8110-SGAIN-ADD-{zone.Id.Value}", B8110SolarHeatGainReferences.Section93,
                    new Dictionary<string, double>
                    {
                        ["Q_add_h_January_kWh"] = addH.January,
                        ["Q_add_c_January_kWh"] = addC.January,
                    },
                    new Dictionary<string, string>
                    {
                        ["zoneId"] = zone.Id.Value,
                        ["sourceId"] = transfer.SourceId,
                        ["transferType"] = "PreparedAdditionalSolarGain",
                    },
                    new Dictionary<string, double>
                    {
                        ["Q_add_h_annual_kWh"] = addH.AnnualSum,
                        ["Q_add_c_annual_kWh"] = addC.AnnualSum,
                    },
                    "kWh", "Prepared transparent-insulation or separately modelled solar transfer; no intermediate rounding."));
            }
            zoneResults.Add(new ZoneSolarHeatGainResult(zone.Id, transH, transC, opaqueC, addH, addC,
                options.IncludeAdditionalTransfers ? transfer?.SourceId : null, Add(transH, addH), Add(Add(transC, opaqueC), addC)));
        }

        var totalTransH = SumMonthly(zoneResults.Select(x => x.TransparentSolarGainsHeating));
        var totalTransC = SumMonthly(zoneResults.Select(x => x.TransparentSolarGainsCooling));
        var totalOpaqueC = SumMonthly(zoneResults.Select(x => x.OpaqueSolarGainsCooling));
        var totalAddH = SumMonthly(zoneResults.Select(x => x.AdditionalSolarGainsHeating));
        var totalAddC = SumMonthly(zoneResults.Select(x => x.AdditionalSolarGainsCooling));
        var totalH = Add(totalTransH, totalAddH);
        var totalC = Add(Add(totalTransC, totalOpaqueC), totalAddC);

        trace.Add(new CalculationTraceEntry(
            "B8110-SGAIN-TOTAL", B8110SolarHeatGainReferences.Section93,
            new Dictionary<string, double>
            {
                ["transparentElementCount"] = transparentResults.Count,
                ["opaqueElementCount"] = opaqueResults.Count,
                ["F_g"] = _catalog.GlazingSolarYieldReductionFactor,
            },
            new Dictionary<string, string>
            {
                ["buildingCategory"] = project.RegulatoryContext.BuildingCategory.ToString(),
                ["climateBasis"] = climate.Basis.ToString(),
                ["permanentShadingMethod"] = options.PermanentShadingFactorMethod.ToString(),
            },
            new Dictionary<string, double>
            {
                ["Q_s_h_January_kWh"] = totalH.January,
                ["Q_s_c_January_kWh"] = totalC.January,
                ["Q_s_h_annual_kWh"] = totalH.AnnualSum,
                ["Q_s_c_annual_kWh"] = totalC.AnnualSum,
            },
            "SI", "Building totals are sums of unrounded element and prepared-transfer vectors."));

        var result = new SolarHeatGainResult(
            project.RegulatoryContext.BuildingCategory, climate.Basis, options.PermanentShadingFactorMethod,
            _catalog.GlazingSolarYieldReductionFactor, totalTransH, totalTransC, totalOpaqueC, totalAddH, totalAddC,
            totalH, totalC, totalH.AnnualSum, totalC.AnnualSum,
            transparentResults.ToArray(), opaqueResults.ToArray(), zoneResults.ToArray(), new CalculationTrace(trace.ToArray()));
        return new SolarHeatGainCalculation(result, OrderDiagnostics(diagnostics));
    }

    public double CalculateGlazedPorchCombinedSolarEnergyTransmittance(double outerG, double innerG, double constructionReductionFactor)
    {
        RequireFraction(outerG, nameof(outerG));
        RequireFraction(innerG, nameof(innerG));
        RequireFraction(constructionReductionFactor, nameof(constructionReductionFactor));
        return outerG * innerG * _catalog.GlazingSolarYieldReductionFactor * constructionReductionFactor;
    }

    private TransparentSolarElementResult? CalculateTransparent(
        BuildingCategory category,
        TransparentEnvelopeElement element,
        SurfaceIrradiationResult irradiation,
        double fsHeating,
        double fsCooling,
        string permanentShadingSourceId,
        SolarHeatGainCalculationOptions options,
        List<CalculationTraceEntry> trace,
        List<Diagnostic> diagnostics)
    {
        var glazingArea = element.GrossAreaSquareMetres * element.EffectiveGlazingFraction;
        var heatingCollector = glazingArea * fsHeating * element.SolarEnergyTransmittance * _catalog.GlazingSolarYieldReductionFactor;
        var activation = ResolveActivation(element, diagnostics);
        if (activation is null) return null;
        var effectiveG = new double[12];
        var collectorC = new double[12];
        var gainsH = new double[12];
        var gainsC = new double[12];
        for (var month = 0; month < 12; month++)
        {
            var a = activation[month];
            var gTot = element.Shading.TotalSolarEnergyTransmittanceActivated ?? element.SolarEnergyTransmittance;
            effectiveG[month] = gTot * a + element.SolarEnergyTransmittance * (1.0 - a);
            collectorC[month] = glazingArea * fsCooling * effectiveG[month] * _catalog.GlazingSolarYieldReductionFactor;
            gainsH[month] = irradiation.MonthlyIrradiationKWhPerSquareMetre[month] * heatingCollector;
            gainsC[month] = category == BuildingCategory.NonResidentialBuilding
                ? irradiation.MonthlyIrradiationKWhPerSquareMetre[month] * collectorC[month]
                : 0.0;
        }
        var result = new TransparentSolarElementResult(
            element.Id, element.ZoneId, element.GrossAreaSquareMetres, element.EffectiveGlazingFraction, glazingArea,
            fsHeating, fsCooling, element.SolarEnergyTransmittance, element.Shading.TotalSolarEnergyTransmittanceActivated,
            activation, new MonthlyValues<DimensionlessFraction>(effectiveG), heatingCollector,
            new MonthlyValues<AreaSquareMetres>(collectorC), irradiation.MonthlyIrradiationKWhPerSquareMetre,
            new MonthlyValues<EnergyKWh>(gainsH), new MonthlyValues<EnergyKWh>(gainsC),
            options.PermanentShadingFactorMethod.ToString(), permanentShadingSourceId,
            element.Shading.ControlMode.ToString(), irradiation.InterpolationTrace);
        trace.Add(new CalculationTraceEntry(
            $"B8110-SGAIN-TRANS-{element.Id.Value}",
            category == BuildingCategory.NonResidentialBuilding ? B8110SolarHeatGainReferences.Equation75 : B8110SolarHeatGainReferences.Equation70,
            new Dictionary<string, double>
            {
                ["A_W_m2"] = element.GrossAreaSquareMetres,
                ["f_g"] = element.EffectiveGlazingFraction,
                ["A_g_m2"] = glazingArea,
                ["F_s_h"] = fsHeating,
                ["F_s_c"] = fsCooling,
                ["g"] = element.SolarEnergyTransmittance,
                ["g_tot"] = element.Shading.TotalSolarEnergyTransmittanceActivated ?? element.SolarEnergyTransmittance,
                ["a_m_S_c_January"] = activation.January,
                ["F_g"] = _catalog.GlazingSolarYieldReductionFactor,
                ["I_January_kWh_per_m2"] = irradiation.MonthlyIrradiationKWhPerSquareMetre.January,
            },
            new Dictionary<string, string>
            {
                ["elementId"] = element.Id.Value,
                ["permanentShadingMethod"] = options.PermanentShadingFactorMethod.ToString(),
                ["controlMode"] = element.Shading.ControlMode.ToString(),
                ["permanentShadingSourceId"] = permanentShadingSourceId,
                ["appliedEquations"] = category == BuildingCategory.NonResidentialBuilding ? "(66),(72)-(75)" : "(66),(69),(70)",
            },
            new Dictionary<string, double>
            {
                ["A_trans_h_m2"] = heatingCollector,
                ["A_trans_c_January_m2"] = collectorC[0],
                ["Q_s_h_January_kWh"] = gainsH[0],
                ["Q_s_c_January_kWh"] = gainsC[0],
            },
            "SI", "No intermediate rounding; residential cooling collector gains are not evaluated by section 9.3.2."));
        return result;
    }

    private ResolvedPermanentFactors? ResolvePermanentFactors(
        EawProject project,
        TransparentEnvelopeElement element,
        IReadOnlyDictionary<string, DetailedPermanentShadingInput> detailed,
        PermanentShadingFactorMethod method,
        List<Diagnostic> diagnostics)
    {
        if (method == PermanentShadingFactorMethod.PreparedProjectFactors)
            return new ResolvedPermanentFactors(
                element.Shading.FixedShadingFactorHeating,
                element.Shading.FixedShadingFactorCooling,
                element.Provenance?.SourceId ?? "PreparedProjectFactors");
        if (method == PermanentShadingFactorMethod.SimplifiedSection93122)
        {
            try
            {
                return new ResolvedPermanentFactors(
                    _catalog.ResolveSimplifiedHeatingShadingFactor(project.Building, project.RegulatoryContext.BuildingCategory),
                    1.0,
                    "ONORM_B_8110_6_1_2025_10:9.3.1.2.2");
            }
            catch (ArgumentException ex)
            {
                diagnostics.Add(new Diagnostic("EAW-SGAIN-008", DiagnosticSeverity.Error, ex.Message, element.Id.Value,
                    "building.numberOfDwellingUnits", B8110SolarHeatGainReferences.Section93));
                return null;
            }
        }
        if (!detailed.TryGetValue(element.Id.Value, out var input))
        {
            diagnostics.Add(new Diagnostic("EAW-SGAIN-005", DiagnosticSeverity.Error,
                $"Detailed permanent shading is selected but element '{element.Id.Value}' has no detailed input.",
                element.Id.Value, "detailedShadingInputs", B8110SolarHeatGainReferences.Table12));
            return null;
        }
        try
        {
            var horizonH = _catalog.ResolveDetailed(SolarShadingComponent.Horizon, SolarShadingSeason.Winter, element.TiltDegrees, input.HorizonAngleDegrees, element.AzimuthDegrees);
            var horizonC = _catalog.ResolveDetailed(SolarShadingComponent.Horizon, SolarShadingSeason.Summer, element.TiltDegrees, input.HorizonAngleDegrees, element.AzimuthDegrees);
            var overhangAngle = input.OverhangAngleDegrees > 30.0 ? input.OverhangAngleDegrees : 0.0;
            var sideAngle = input.SideFinAngleDegrees > 30.0 ? input.SideFinAngleDegrees : 0.0;
            var overhangH = _catalog.ResolveDetailed(SolarShadingComponent.Overhang, SolarShadingSeason.Winter, element.TiltDegrees, overhangAngle, element.AzimuthDegrees);
            var overhangC = _catalog.ResolveDetailed(SolarShadingComponent.Overhang, SolarShadingSeason.Summer, element.TiltDegrees, overhangAngle, element.AzimuthDegrees);
            var sideH = _catalog.ResolveDetailed(SolarShadingComponent.SideFin, SolarShadingSeason.Winter, element.TiltDegrees, sideAngle, element.AzimuthDegrees);
            var sideC = _catalog.ResolveDetailed(SolarShadingComponent.SideFin, SolarShadingSeason.Summer, element.TiltDegrees, sideAngle, element.AzimuthDegrees);
            return new ResolvedPermanentFactors(
                horizonH * overhangH * sideH,
                horizonC * overhangC * sideC,
                input.SourceId);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            diagnostics.Add(new Diagnostic("EAW-SGAIN-006", DiagnosticSeverity.Error, ex.Message, element.Id.Value,
                "detailedShadingInputs", B8110SolarHeatGainReferences.Table12));
            return null;
        }
    }

    private MonthlyValues<DimensionlessFraction>? ResolveActivation(TransparentEnvelopeElement element, List<Diagnostic> diagnostics)
    {
        var shading = element.Shading;
        if (shading.ControlMode == ShadingControlMode.UserDefinedSchedule)
            return shading.UserDefinedActivationFraction;
        double fraction;
        try { fraction = _catalog.ResolveActivationFraction(shading.ControlMode); }
        catch (Exception ex) when (ex is ArgumentException or ArgumentOutOfRangeException)
        {
            diagnostics.Add(new Diagnostic("EAW-SGAIN-009", DiagnosticSeverity.Error, ex.Message, element.Id.Value,
                "shading.controlMode", B8110SolarHeatGainReferences.Table18));
            return null;
        }
        return new MonthlyValues<DimensionlessFraction>(Enumerable.Repeat(fraction, 12));
    }

    private static Dictionary<string, DetailedPermanentShadingInput> IndexDetailed(
        IEnumerable<DetailedPermanentShadingInput> inputs, EawProject project, List<Diagnostic> diagnostics)
    {
        var known = project.TransparentElements.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, DetailedPermanentShadingInput>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            if (!known.Contains(input.ElementId.Value)) diagnostics.Add(Error("EAW-SGAIN-002", $"Detailed shading references unknown transparent element '{input.ElementId.Value}'.", input.ElementId.Value));
            else if (!result.TryAdd(input.ElementId.Value, input)) diagnostics.Add(Error("EAW-SGAIN-003", $"Duplicate detailed shading input for '{input.ElementId.Value}'.", input.ElementId.Value));
            if (string.IsNullOrWhiteSpace(input.SourceId)) diagnostics.Add(Error("EAW-SGAIN-007", $"Detailed shading input '{input.ElementId.Value}' requires a source identifier.", input.ElementId.Value));
        }
        return result;
    }

    private static Dictionary<string, OpaqueSolarGainInput> IndexOpaque(
        IEnumerable<OpaqueSolarGainInput> inputs, EawProject project, List<Diagnostic> diagnostics)
    {
        var known = project.OpaqueElements.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, OpaqueSolarGainInput>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            if (!known.Contains(input.ElementId.Value)) diagnostics.Add(Error("EAW-SGAIN-010", $"Opaque solar input references unknown element '{input.ElementId.Value}'.", input.ElementId.Value));
            else if (!result.TryAdd(input.ElementId.Value, input)) diagnostics.Add(Error("EAW-SGAIN-011", $"Duplicate opaque solar input for '{input.ElementId.Value}'.", input.ElementId.Value));
            if (!double.IsFinite(input.OrientationTiltFactor) || input.OrientationTiltFactor < 0.0 ||
                !double.IsFinite(input.IrradiationCorrectionKiloKelvinHoursPerMonth) || input.IrradiationCorrectionKiloKelvinHoursPerMonth < 0.0 ||
                string.IsNullOrWhiteSpace(input.SourceId))
                diagnostics.Add(Error("EAW-SGAIN-012", $"Opaque solar input '{input.ElementId.Value}' has invalid factors or source identifier.", input.ElementId.Value));
        }
        return result;
    }

    private static Dictionary<string, ZoneAdditionalSolarGainTransfer> IndexAdditional(
        IEnumerable<ZoneAdditionalSolarGainTransfer> inputs, HashSet<string> knownZones, List<Diagnostic> diagnostics)
    {
        var result = new Dictionary<string, ZoneAdditionalSolarGainTransfer>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            if (!knownZones.Contains(input.ZoneId.Value)) diagnostics.Add(Error("EAW-SGAIN-014", $"Additional solar transfer references unknown zone '{input.ZoneId.Value}'.", input.ZoneId.Value));
            else if (!result.TryAdd(input.ZoneId.Value, input)) diagnostics.Add(Error("EAW-SGAIN-015", $"Duplicate additional solar transfer for zone '{input.ZoneId.Value}'.", input.ZoneId.Value));
            if (string.IsNullOrWhiteSpace(input.SourceId)) diagnostics.Add(Error("EAW-SGAIN-016", $"Additional solar transfer '{input.ZoneId.Value}' requires a source identifier.", input.ZoneId.Value));
            if (input.HeatingGains.ToArray().Any(x => !double.IsFinite(x) || x < 0.0) ||
                input.CoolingGains.ToArray().Any(x => !double.IsFinite(x) || x < 0.0))
                diagnostics.Add(Error("EAW-SGAIN-017", $"Additional solar transfer '{input.ZoneId.Value}' contains non-finite or negative values.", input.ZoneId.Value));
        }
        return result;
    }

    private sealed record ResolvedPermanentFactors(double Heating, double Cooling, string SourceId);

    private static void RequireFraction(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.0 || value > 1.0) throw new ArgumentOutOfRangeException(name, value, "Value must be within 0..1.");
    }
    private static MonthlyValues<EnergyKWh> ZeroEnergy() => new(Enumerable.Repeat(0.0, 12));
    private static MonthlyValues<EnergyKWh> ConstantEnergy(double value) => new(Enumerable.Repeat(value, 12));
    private static MonthlyValues<EnergyKWh> Add(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b) => new(Enumerable.Range(0, 12).Select(i => a[i] + b[i]));
    private static MonthlyValues<EnergyKWh> SumMonthly(IEnumerable<MonthlyValues<EnergyKWh>> vectors)
    {
        var sum = new double[12];
        foreach (var vector in vectors) for (var i = 0; i < 12; i++) sum[i] += vector[i];
        return new MonthlyValues<EnergyKWh>(sum);
    }
    private static Diagnostic Error(string code, string message, string? objectId = null) =>
        new(code, DiagnosticSeverity.Error, message, objectId, null, B8110SolarHeatGainReferences.Section93);
    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.OrderBy(x => x.Severity).ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal).ThenBy(x => x.PropertyPath, StringComparer.Ordinal).ToArray();
}
