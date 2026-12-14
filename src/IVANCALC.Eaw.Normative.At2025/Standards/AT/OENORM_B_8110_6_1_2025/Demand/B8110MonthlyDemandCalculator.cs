using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Normative;
using IVANCALC.Epb.Iso52016;
using ModelClimateBasis = IVANCALC.Eaw.Core.Model.ClimateBasis;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;

/// <summary>
/// ÖNORM B 8110-6-1:2025 equations (79) to (103). The calculator consumes authoritative zone
/// results from the monthly heat-transfer, total-gain and thermal-storage kernels. It does not repeat
/// upstream calculations and performs no intermediate rounding.
/// </summary>
public sealed class B8110MonthlyDemandCalculator : IMonthlyDemandCalculator
{
    private const double HeatingReferenceParameter = 1.0;
    private const double CoolingReferenceParameter = 1.0;
    private const double HeatingReferenceTimeConstantHours = 15.0;
    private const double CoolingReferenceTimeConstantHours = 15.0;

    public MonthlyDemandCalculation Calculate(
        PreparedEawProject preparedProject,
        MonthlyHeatLossResult heatLosses,
        TotalHeatGainResult totalGains,
        ThermalStorageResult thermalStorage,
        MonthlyDemandCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(heatLosses);
        ArgumentNullException.ThrowIfNull(totalGains);
        ArgumentNullException.ThrowIfNull(thermalStorage);
        options ??= MonthlyDemandCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-DEMAND-001", "Prepared project validation contains errors; monthly demand was not calculated.", null, null, B8110MonthlyDemandReferences.Section102));
            return new MonthlyDemandCalculation(null, OrderDiagnostics(diagnostics));
        }

        if (!double.IsFinite(options.EqualityTolerance) || options.EqualityTolerance <= 0.0)
            diagnostics.Add(Error("EAW-DEMAND-002", "Equality tolerance must be finite and positive.", null, "options.equalityTolerance", B8110MonthlyDemandReferences.Section104));

        var project = preparedProject.Project;
        if (heatLosses.BuildingCategory != project.RegulatoryContext.BuildingCategory ||
            totalGains.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-DEMAND-003", "Upstream building category does not match the prepared project.", null, "upstreamResults.buildingCategory", B8110MonthlyDemandReferences.Section102));

        if (heatLosses.ClimateBasis != totalGains.ClimateBasis)
            diagnostics.Add(Error("EAW-DEMAND-004", "Heat-transfer and total-gain climate bases do not match.", null, "upstreamResults.climateBasis", B8110MonthlyDemandReferences.Section102));

        var heatByZone = IndexUnique(heatLosses.Zones, x => x.ZoneId.Value, "EAW-DEMAND-005", "heatLosses.zones", diagnostics);
        var gainByZone = IndexUnique(totalGains.Zones, x => x.ZoneId.Value, "EAW-DEMAND-006", "totalGains.zones", diagnostics);
        var storageByZone = IndexUnique(thermalStorage.Zones, x => x.ZoneId.Value, "EAW-DEMAND-007", "thermalStorage.zones", diagnostics);

        if (options.CoolingBalancePolicy == CoolingDemandBalancePolicy.PrintedLossMinusUtilizedGains)
            diagnostics.Add(Warning("EAW-DEMAND-013", "Cooling demand uses the literal term order printed in equations (88) and (91). This branch is retained only as explicit publication-defect audit evidence and is not an AT2025 production default.", null, "options.coolingBalancePolicy", CoolingBalanceReference(heatLosses.ClimateBasis)));
        else if (options.CoolingBalancePolicy == CoolingDemandBalancePolicy.Iso52016Reconciled)
            diagnostics.Add(Info("EAW-DEMAND-014", "Cooling demand uses the EN ISO 52016-1 Eq. (101)-reconciled gain-minus-utilized-loss expression. B 8110-6-1 f_corr remains a distinct Austrian calibration multiplier.", null, "options.coolingBalancePolicy", CoolingBalanceReference(heatLosses.ClimateBasis)));
        else
            diagnostics.Add(Info("EAW-DEMAND-015", "Cooling demand uses the audit-only absolute magnitude of the printed expression.", null, "options.coolingBalancePolicy", CoolingBalanceReference(heatLosses.ClimateBasis)));

        var trace = new List<CalculationTraceEntry>();
        var zones = new List<ZoneMonthlyDemandResult>();

        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!heatByZone.TryGetValue(zone.Id.Value, out var zoneHeat) ||
                !gainByZone.TryGetValue(zone.Id.Value, out var zoneGain) ||
                !storageByZone.TryGetValue(zone.Id.Value, out var zoneStorage))
            {
                diagnostics.Add(Error("EAW-DEMAND-008", $"Zone '{zone.Id.Value}' is missing a heat-transfer, gain or thermal-storage upstream result.", zone.Id.Value, "upstreamResults", B8110MonthlyDemandReferences.Section102));
                continue;
            }

            var gammaH = new double[12];
            var gammaC = new double[12];
            var parameterH = new double[12];
            var parameterC = new double[12];
            var etaH = new double[12];
            var etaC = new double[12];
            var correction = new double[12];
            var demandH = new double[12];
            var demandC = new double[12];
            var heatingBranches = new string[12];
            var coolingBranches = new string[12];
            var zoneFailed = false;

            if (!zone.IsCooled)
                diagnostics.Add(Info("EAW-DEMAND-022", $"Zone '{zone.Id.Value}' is not configured for active cooling; its useful cooling demand is fixed to zero.", zone.Id.Value, "zone.isCooled", B8110MonthlyDemandReferences.Section102));

            for (var month = 0; month < 12; month++)
            {
                var qLossH = zoneHeat.TotalHeatTransferHeating[month];
                var qLossC = zoneHeat.TotalHeatTransferCooling[month];
                var qGainH = zoneGain.TotalGainsHeating[month];
                var qGainC = zoneGain.TotalGainsCooling[month];
                var tauH = zoneStorage.TimeConstantHeatingHours[month];
                var tauC = zoneStorage.TimeConstantCoolingHours[month];

                if (!AllFinite(qLossH, qLossC, qGainH, qGainC, tauH, tauC) || tauH < 0.0 || tauC < 0.0)
                {
                    diagnostics.Add(Error("EAW-DEMAND-009", $"Zone '{zone.Id.Value}' contains a non-finite value or negative time constant in month {month + 1}.", zone.Id.Value, $"upstreamResults.month[{month + 1}]", B8110MonthlyDemandReferences.Section104));
                    zoneFailed = true;
                    continue;
                }

                parameterH[month] = Iso52016MonthlyBalanceKernel.NumericalParameter(HeatingReferenceParameter, tauH, HeatingReferenceTimeConstantHours);
                parameterC[month] = Iso52016MonthlyBalanceKernel.NumericalParameter(CoolingReferenceParameter, tauC, CoolingReferenceTimeConstantHours);
                gammaH[month] = SafeRatio(qGainH, qLossH, options.EqualityTolerance, diagnostics, zone.Id.Value, month, "heating");
                gammaC[month] = SafeRatio(qGainC, qLossC, options.EqualityTolerance, diagnostics, zone.Id.Value, month, "cooling");

                var heating = CalculateHeatingMonth(
                    qLossH,
                    qGainH,
                    gammaH[month],
                    parameterH[month],
                    options,
                    diagnostics,
                    zone.Id.Value,
                    month);
                etaH[month] = heating.UtilizationFactor;
                demandH[month] = heating.Demand;
                heatingBranches[month] = heating.Branch;

                if (!zone.IsCooled)
                {
                    // A non-cooled zone has no useful cooling demand. Upstream cooling heat-transfer
                    // vectors are intentionally zero for such zones, but internal/solar gains may be
                    // non-zero. Passing those vectors through the cooling balance would incorrectly
                    // convert every gain into cooling demand, including in winter.
                    gammaC[month] = 0.0;
                    // Keep the cooling numerical parameter as a physical building/time-constant
                    // descriptor. Downstream H 5058 audit routes may require it even when the
                    // current H 5050 scenario disables useful room-cooling demand.
                    etaC[month] = 0.0;
                    correction[month] = 1.0;
                    demandC[month] = 0.0;
                    coolingBranches[month] = "CoolingDisabledByZoneContract";
                }
                else
                {
                    var cooling = CalculateCoolingMonth(
                        qLossC,
                        qGainC,
                        gammaC[month],
                        parameterC[month],
                        tauC,
                        options,
                        diagnostics,
                        zone.Id.Value,
                        month,
                        heatLosses.ClimateBasis);
                    etaC[month] = cooling.UtilizationFactor;
                    correction[month] = cooling.CorrectionFactor;
                    demandC[month] = cooling.Demand;
                    coolingBranches[month] = cooling.Branch;
                }

                if (!AllFinite(etaH[month], etaC[month], correction[month], demandH[month], demandC[month]))
                {
                    diagnostics.Add(Error("EAW-DEMAND-011", $"Zone '{zone.Id.Value}' produced a non-finite utilization factor or demand in month {month + 1}.", zone.Id.Value, $"result.month[{month + 1}]", B8110MonthlyDemandReferences.Section104));
                    zoneFailed = true;
                    continue;
                }

                if (demandC[month] < -options.EqualityTolerance)
                    diagnostics.Add(Warning("EAW-DEMAND-016", $"Zone '{zone.Id.Value}' produced negative cooling demand in month {month + 1}; the signed printed result is retained.", zone.Id.Value, $"coolingDemand[{month + 1}]", CoolingBalanceReference(heatLosses.ClimateBasis)));

                trace.Add(BuildMonthTrace(
                    zone.Id,
                    month,
                    heatLosses.ClimateBasis,
                    qLossH,
                    qGainH,
                    tauH,
                    gammaH[month],
                    parameterH[month],
                    etaH[month],
                    demandH[month],
                    heatingBranches[month],
                    true,
                    1.0,
                    options));
                trace.Add(BuildMonthTrace(
                    zone.Id,
                    month,
                    heatLosses.ClimateBasis,
                    qLossC,
                    qGainC,
                    tauC,
                    gammaC[month],
                    parameterC[month],
                    etaC[month],
                    demandC[month],
                    coolingBranches[month],
                    false,
                    correction[month],
                    options));
            }

            if (zoneFailed)
                continue;

            var h = new MonthlyValues<EnergyKWh>(demandH);
            var c = new MonthlyValues<EnergyKWh>(demandC);
            zones.Add(new ZoneMonthlyDemandResult(
                zone.Id,
                heatLosses.ClimateBasis,
                zoneHeat.TotalHeatTransferHeating,
                zoneHeat.TotalHeatTransferCooling,
                zoneGain.TotalGainsHeating,
                zoneGain.TotalGainsCooling,
                zoneStorage.TimeConstantHeatingHours,
                zoneStorage.TimeConstantCoolingHours,
                new MonthlyValues<DimensionlessFraction>(gammaH),
                new MonthlyValues<DimensionlessFraction>(gammaC),
                new MonthlyValues<DimensionlessFraction>(parameterH),
                new MonthlyValues<DimensionlessFraction>(parameterC),
                new MonthlyValues<DimensionlessFraction>(etaH),
                new MonthlyValues<DimensionlessFraction>(etaC),
                new MonthlyValues<DimensionlessFraction>(correction),
                h,
                c,
                h.AnnualSum,
                c.AnnualSum,
                heatingBranches,
                coolingBranches));
        }

        if (options.RequireUpstreamClosure)
            ValidateUpstreamClosure(heatLosses, totalGains, thermalStorage, diagnostics);

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new MonthlyDemandCalculation(null, OrderDiagnostics(diagnostics));

        var heatingTotal = SumMonthly(zones.Select(x => x.HeatingDemand));
        var coolingTotal = SumMonthly(zones.Select(x => x.CoolingDemand));
        trace.Add(BuildAnnualTrace(heatingTotal, true));
        trace.Add(BuildAnnualTrace(coolingTotal, false));
        var result = new MonthlyDemandResult(
            project.RegulatoryContext.BuildingCategory,
            heatLosses.ClimateBasis,
            options.CoolingBalancePolicy,
            options.Equation95ZeroPolicy,
            heatingTotal,
            coolingTotal,
            heatingTotal.AnnualSum,
            coolingTotal.AnnualSum,
            zones,
            new CalculationTrace(trace));

        return new MonthlyDemandCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static MonthDemand CalculateHeatingMonth(
        double qLoss,
        double qGain,
        double gamma,
        double parameter,
        MonthlyDemandCalculationOptions options,
        List<Diagnostic> diagnostics,
        string zoneId,
        int month)
    {
        var zeroPolicy = options.Equation95ZeroPolicy == Equation95ZeroPolicy.ZeroDemandLimitAuditOnly
            ? Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.ZeroDemandLimitAuditOnly
            : Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.RejectUndefined;

        try
        {
            var balance = Iso52016MonthlyBalanceKernel.CalculateHeating(
                qLoss, qGain, gamma, parameter, zeroPolicy, options.EqualityTolerance);
            var etaBranch = balance.UtilizationBranch switch
            {
                Iso52016MonthlyBalanceKernel.HeatingUtilizationBranch.General => "Equation93",
                Iso52016MonthlyBalanceKernel.HeatingUtilizationBranch.GammaOne => "Equation94",
                Iso52016MonthlyBalanceKernel.HeatingUtilizationBranch.NonPositiveGammaReciprocal => "Equation95",
                Iso52016MonthlyBalanceKernel.HeatingUtilizationBranch.GammaZeroLimitAuditOnly => "Equation95ZeroLimitAuditOnly",
                _ => "Equation96",
            };
            if (balance.UtilizationBranch == Iso52016MonthlyBalanceKernel.HeatingUtilizationBranch.GammaZeroLimitAuditOnly)
                diagnostics.Add(Info("EAW-DEMAND-017", $"Zone '{zoneId}' uses the audit-only zero-demand limit for equation (95) in month {month + 1}.", zoneId, $"etaHeating[{month + 1}]", B8110MonthlyDemandReferences.Equation95));

            var suffix = balance.IsZeroDemandBranch
                ? (gamma > 2.0 ? "HeatingZeroGammaAbove2" : "HeatingZeroGammaNonPositive")
                : "HeatingBalance";
            return new MonthDemand(balance.UtilizationFactor, balance.NeedKilowattHours, $"{etaBranch}+{suffix}");
        }
        catch (InvalidOperationException) when (gamma <= 0.0 && qGain > 0.0 && Math.Abs(gamma) <= options.EqualityTolerance)
        {
            diagnostics.Add(Error("EAW-DEMAND-012", $"Zone '{zoneId}' reaches the undefined gamma_h = 0 branch of equation (95) in month {month + 1}.", zoneId, $"etaHeating[{month + 1}]", B8110MonthlyDemandReferences.Equation95));
            return new MonthDemand(0.0, 0.0, "Equation95Undefined");
        }
        catch (InvalidOperationException exception)
        {
            diagnostics.Add(Error("EAW-DEMAND-010", $"Zone '{zoneId}' equation (93) utilization calculation is invalid in month {month + 1}: {exception.Message}", zoneId, $"etaHeating[{month + 1}]", B8110MonthlyDemandReferences.Equation93));
            return new MonthDemand(0.0, 0.0, "Equation93Invalid");
        }
    }

    private static MonthDemand CalculateCoolingMonth(
        double qLoss,
        double qGain,
        double gamma,
        double parameter,
        double timeConstantHours,
        MonthlyDemandCalculationOptions options,
        List<Diagnostic> diagnostics,
        string zoneId,
        int month,
        ModelClimateBasis climateBasis)
    {
        Iso52016MonthlyBalanceKernel.CoolingBalanceResult balance;
        try
        {
            balance = Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(
                qLoss, qGain, gamma, parameter, options.EqualityTolerance);
        }
        catch (InvalidOperationException exception)
        {
            diagnostics.Add(Error("EAW-DEMAND-010", $"Zone '{zoneId}' equation (99) utilization calculation is invalid in month {month + 1}: {exception.Message}", zoneId, $"etaCooling[{month + 1}]", B8110MonthlyDemandReferences.Equation99));
            return new MonthDemand(0.0, 0.0, 1.0, "Equation99Invalid");
        }

        var etaBranch = balance.UtilizationBranch switch
        {
            Iso52016MonthlyBalanceKernel.CoolingUtilizationBranch.General => "Equation99",
            Iso52016MonthlyBalanceKernel.CoolingUtilizationBranch.GammaOne => "Equation100",
            _ => "Equation101",
        };
        var correction = CoolingCorrection(timeConstantHours);
        if (balance.IsZeroDemandBranch)
            return new MonthDemand(balance.UtilizationFactor, 0.0, correction, $"{etaBranch}+CoolingZeroInverseGammaAbove2");

        // The country-neutral ISO owner supplies the common utilization/balance mathematics.
        // B 8110-6-1 owns f_corr as a national monthly cooling calibration multiplier. It is
        // intentionally not mapped to ISO 52016 a_C,red (an intermittency reduction factor).
        var printed = correction * (qLoss - balance.UtilizationFactor * qGain);
        var demand = options.CoolingBalancePolicy switch
        {
            CoolingDemandBalancePolicy.PrintedLossMinusUtilizedGains => printed,
            CoolingDemandBalancePolicy.Iso52016Reconciled => correction * balance.UnadjustedNeedKilowattHours,
            CoolingDemandBalancePolicy.AbsolutePrintedMagnitudeAuditOnly => Math.Abs(printed),
            _ => throw new ArgumentOutOfRangeException(nameof(options.CoolingBalancePolicy)),
        };
        var equation = climateBasis == ModelClimateBasis.Reference ? "Equation88" : "Equation91";
        return new MonthDemand(balance.UtilizationFactor, demand, correction, $"{etaBranch}+{equation}+{options.CoolingBalancePolicy}");
    }

    private static double CoolingCorrection(double timeConstantHours)
    {
        if (timeConstantHours <= 90.0) return 1.4;
        if (timeConstantHours <= 130.0) return -0.01 * timeConstantHours + 2.3;
        return 1.0;
    }

    private static double SafeRatio(
        double numerator,
        double denominator,
        double tolerance,
        List<Diagnostic> diagnostics,
        string zoneId,
        int month,
        string branch)
    {
        if (Math.Abs(denominator) > tolerance)
            return numerator / denominator;
        if (Math.Abs(numerator) <= tolerance)
            return 0.0;
        diagnostics.Add(Info("EAW-DEMAND-018", $"Zone '{zoneId}' uses the finite analytic ratio limit for {branch} in month {month + 1} because heat transfer is zero.", zoneId, $"gainLossRatio.{branch}[{month + 1}]", branch == "heating" ? B8110MonthlyDemandReferences.Equation97 : B8110MonthlyDemandReferences.Equation102));
        return numerator > 0.0 ? double.MaxValue : -double.MaxValue;
    }

    private static CalculationTraceEntry BuildMonthTrace(
        ZoneId zoneId,
        int month,
        ModelClimateBasis climateBasis,
        double qLoss,
        double qGain,
        double tau,
        double gamma,
        double parameter,
        double eta,
        double demand,
        string branch,
        bool heating,
        double correction,
        MonthlyDemandCalculationOptions options)
    {
        var demandReference = heating
            ? HeatingDemandReference(climateBasis, branch)
            : CoolingDemandReference(climateBasis, branch);
        return new CalculationTraceEntry(
            $"B8110-DEMAND-{zoneId.Value}-{(heating ? "H" : "C")}-{month + 1:00}",
            demandReference,
            new Dictionary<string, double>
            {
                ["Q_l_kWh"] = qLoss,
                ["Q_g_kWh"] = qGain,
                ["tau_h"] = tau,
                ["gamma"] = gamma,
                ["a"] = parameter,
                ["eta"] = eta,
                ["f_corr"] = correction,
            },
            new Dictionary<string, string>
            {
                ["zoneId"] = zoneId.Value,
                ["month"] = (month + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["case"] = heating ? "heating" : "cooling",
                ["branch"] = branch,
                ["climateBasis"] = climateBasis.ToString(),
                ["coolingBalancePolicy"] = options.CoolingBalancePolicy.ToString(),
                ["equation95ZeroPolicy"] = options.Equation95ZeroPolicy.ToString(),
                ["appliedEquations"] = heating ? "(79),(80)-(85),(93)-(98)" : "(86)-(92),(99)-(103)",
            },
            new Dictionary<string, double> { [heating ? "Q_h_kWh" : "Q_c_kWh"] = demand },
            "SI",
            "All monthly values are unrounded; annual demand is the sum of unrounded monthly zone results.");
    }

    private static NormReference HeatingDemandReference(ModelClimateBasis climateBasis, string branch)
    {
        if (branch.Contains("HeatingZeroGammaNonPositive", StringComparison.Ordinal))
            return climateBasis == ModelClimateBasis.Reference
                ? B8110MonthlyDemandReferences.Equation80
                : B8110MonthlyDemandReferences.Equation83;
        if (branch.Contains("HeatingZeroGammaAbove2", StringComparison.Ordinal))
            return climateBasis == ModelClimateBasis.Reference
                ? B8110MonthlyDemandReferences.Equation81
                : B8110MonthlyDemandReferences.Equation84;
        return climateBasis == ModelClimateBasis.Reference
            ? B8110MonthlyDemandReferences.Equation82
            : B8110MonthlyDemandReferences.Equation85;
    }

    private static NormReference CoolingDemandReference(ModelClimateBasis climateBasis, string branch)
    {
        if (branch.Contains("CoolingZeroInverseGammaAbove2", StringComparison.Ordinal))
            return climateBasis == ModelClimateBasis.Reference
                ? B8110MonthlyDemandReferences.Equation87
                : B8110MonthlyDemandReferences.Equation90;
        return CoolingBalanceReference(climateBasis);
    }

    private static NormReference CoolingBalanceReference(ModelClimateBasis climateBasis) =>
        climateBasis == ModelClimateBasis.Reference
            ? B8110MonthlyDemandReferences.Equation88
            : B8110MonthlyDemandReferences.Equation91;

    private static CalculationTraceEntry BuildAnnualTrace(MonthlyValues<EnergyKWh> monthlyDemand, bool heating)
    {
        var inputs = Enumerable.Range(0, 12).ToDictionary(
            month => $"Q_{(heating ? "h" : "c")}_{month + 1:00}_kWh",
            month => monthlyDemand[month],
            StringComparer.Ordinal);
        return new CalculationTraceEntry(
            heating ? "B8110-DEMAND-ANNUAL-H" : "B8110-DEMAND-ANNUAL-C",
            heating ? B8110MonthlyDemandReferences.Equation79 : B8110MonthlyDemandReferences.Equation86,
            inputs,
            new Dictionary<string, string>
            {
                ["aggregation"] = "sum of unrounded monthly zone results",
            },
            new Dictionary<string, double>
            {
                [heating ? "Q_h_a_kWh" : "Q_c_a_kWh"] = monthlyDemand.AnnualSum,
            },
            "SI",
            "No monthly value is rounded before annual aggregation.");
    }

    private static void ValidateUpstreamClosure(
        MonthlyHeatLossResult heatLosses,
        TotalHeatGainResult totalGains,
        ThermalStorageResult thermalStorage,
        List<Diagnostic> diagnostics)
    {
        if (!MonthlyNearly(SumMonthly(heatLosses.Zones.Select(x => x.TotalHeatTransferHeating)), heatLosses.TotalHeatTransferHeating) ||
            !MonthlyNearly(SumMonthly(heatLosses.Zones.Select(x => x.TotalHeatTransferCooling)), heatLosses.TotalHeatTransferCooling))
            diagnostics.Add(Error("EAW-DEMAND-019", "Heat-transfer zone vectors do not close to the building result.", null, "heatLosses.zones", B8110MonthlyDemandReferences.Section102));

        if (!MonthlyNearly(SumMonthly(totalGains.Zones.Select(x => x.TotalGainsHeating)), totalGains.TotalGainsHeating) ||
            !MonthlyNearly(SumMonthly(totalGains.Zones.Select(x => x.TotalGainsCooling)), totalGains.TotalGainsCooling))
            diagnostics.Add(Error("EAW-DEMAND-020", "Total-gain zone vectors do not close to the building result.", null, "totalGains.zones", B8110MonthlyDemandReferences.Section102));

        if (!Nearly(thermalStorage.Zones.Sum(x => x.EffectiveHeatCapacityWattHoursPerKelvin), thermalStorage.EffectiveHeatCapacityWattHoursPerKelvin, 1e-9))
            diagnostics.Add(Error("EAW-DEMAND-021", "Thermal-storage zone capacities do not close to the building result.", null, "thermalStorage.zones", B8110MonthlyDemandReferences.Section104));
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
                diagnostics.Add(Error(diagnosticCode, $"Duplicate upstream result exists for zone '{key}'.", key, propertyPath, B8110MonthlyDemandReferences.Section102));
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
        Enumerable.Range(0, 12).All(month => Nearly(left[month], right[month], 1e-9));

    private static bool Nearly(double left, double right, double tolerance) =>
        Math.Abs(left - right) <= tolerance * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));

    private static bool AllFinite(params double[] values) => values.All(double.IsFinite);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();

    private static Diagnostic Error(string code, string message, string? objectId, string? path, NormReference reference) =>
        new(code, DiagnosticSeverity.Error, message, objectId, path, reference);

    private static Diagnostic Warning(string code, string message, string? objectId, string? path, NormReference reference) =>
        new(code, DiagnosticSeverity.Warning, message, objectId, path, reference);

    private static Diagnostic Info(string code, string message, string? objectId, string? path, NormReference reference) =>
        new(code, DiagnosticSeverity.Information, message, objectId, path, reference);

    private readonly record struct MonthDemand(double UtilizationFactor, double Demand, double CorrectionFactor, string Branch)
    {
        public MonthDemand(double utilizationFactor, double demand, string branch)
            : this(utilizationFactor, demand, 1.0, branch) { }
    }
}
