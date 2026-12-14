using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.ThermalStorage;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.HeatLosses;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.ThermalStorage;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;

/// <summary>
/// Orchestrates the special external-cooling scenario required by equation (108). The service reuses
/// the same heat-loss, total-gain, storage and demand kernels as the ordinary B 8110 calculation.
/// </summary>
public sealed class B8110ExternalCoolingDemandCalculator : IExternalCoolingDemandCalculator
{
    private readonly IMonthlyHeatLossCalculator _heatLossCalculator;
    private readonly ITotalHeatGainCalculator _totalGainCalculator;
    private readonly IThermalStorageCalculator _thermalStorageCalculator;
    private readonly IMonthlyDemandCalculator _monthlyDemandCalculator;

    public B8110ExternalCoolingDemandCalculator(IUsageProfileService usageProfiles)
        : this(
            new B8110MonthlyHeatLossCalculator(usageProfiles),
            new B8110TotalHeatGainCalculator(usageProfiles),
            new B8110ThermalStorageCalculator(),
            new B8110MonthlyDemandCalculator())
    {
    }

    public B8110ExternalCoolingDemandCalculator(
        IMonthlyHeatLossCalculator heatLossCalculator,
        ITotalHeatGainCalculator totalGainCalculator,
        IThermalStorageCalculator thermalStorageCalculator,
        IMonthlyDemandCalculator monthlyDemandCalculator)
    {
        _heatLossCalculator = heatLossCalculator ?? throw new ArgumentNullException(nameof(heatLossCalculator));
        _totalGainCalculator = totalGainCalculator ?? throw new ArgumentNullException(nameof(totalGainCalculator));
        _thermalStorageCalculator = thermalStorageCalculator ?? throw new ArgumentNullException(nameof(thermalStorageCalculator));
        _monthlyDemandCalculator = monthlyDemandCalculator ?? throw new ArgumentNullException(nameof(monthlyDemandCalculator));
    }

    public ExternalCoolingDemandCalculation Calculate(
        PreparedEawProject preparedProject,
        ClimateResult climate,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult transmission,
        SolarHeatGainResult solarGains,
        ExternalCoolingDemandCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(climate);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(solarGains);
        options ??= ExternalCoolingDemandCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-KBSTAR-001", "Prepared project validation contains errors; external cooling demand was not calculated.", "project"));
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));
        }
        if (solarGains.ClimateBasis != climate.Basis)
            diagnostics.Add(Error("EAW-KBSTAR-002", "Solar-gain climate basis does not match the climate result.", "solarGains.climateBasis"));
        if (solarGains.BuildingCategory != preparedProject.Project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-KBSTAR-003", "Solar-gain building category does not match the prepared project.", "solarGains.buildingCategory"));
        if (options.CoolingBalancePolicy == CoolingDemandBalancePolicy.PrintedLossMinusUtilizedGains)
            diagnostics.Add(new Diagnostic(
                "EAW-KBSTAR-004",
                DiagnosticSeverity.Warning,
                "The printed cooling-balance order is retained only for audit. Production uses the EN ISO 52016-1 Eq. (101)-reconciled order, consistent with the B 8110-6-1 prose and B 8110-6-2 results.",
                PropertyPath: "options.coolingBalancePolicy",
                NormReference: B8110EnergyIndicatorReferences.Equation108));
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));

        var scenarioProject = preparedProject.Project with
        {
            UseZones = preparedProject.Project.UseZones
                .Select(zone => zone with { IsCooled = true })
                .ToArray(),
        };
        var scenarioValidationOptions = options.AllowNonResidentialMechanicalAirflowToBeResolvedByH5057
            ? new EawProjectValidationOptions(AllowNonResidentialMechanicalAirflowToBeResolvedByH5057: true)
            : EawProjectValidationOptions.Strict;
        var scenarioPrepared = EawProjectPreparationService.Prepare(scenarioProject, scenarioValidationOptions);
        diagnostics.AddRange(scenarioPrepared.Validation.Diagnostics);
        if (!scenarioPrepared.IsReadyForCalculation)
        {
            diagnostics.Add(Error("EAW-KBSTAR-008", "The derived equation (108) project could not activate cooling calculation for every zone.", "useZones.isCooled"));
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));
        }

        ExternalCoolingScenarioInputs scenarioInputs;
        try
        {
            scenarioInputs = B8110ExternalCoolingScenarioFactory.Create(scenarioPrepared, geometry, options.Scenario);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            diagnostics.Add(Error("EAW-KBSTAR-005", exception.Message, "scenario"));
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));
        }

        var heatLosses = _heatLossCalculator.Calculate(
            scenarioPrepared,
            climate,
            transmission,
            scenarioInputs.Ventilation,
            new MonthlyHeatLossCalculationOptions(
                HeatingTransmissionBranchPolicy.SignedEquationAllMonths,
                options.RequireUpstreamClosure,
                options.MonthlyTimeBasisPolicy,
                NaturalModeInfiltrationPolicy.AddExplicitInfiltration));
        diagnostics.AddRange(heatLosses.Diagnostics);
        if (heatLosses.Result is null)
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));

        var totalGains = _totalGainCalculator.Calculate(
            scenarioPrepared,
            climate,
            transmission,
            scenarioInputs.InternalGains,
            solarGains,
            new TotalHeatGainCalculationOptions(
                HeatingTransmissionGainPolicy.PrintedSignedEquationTerm,
                InternalGainScenarioBasis.NormativeOnly,
                options.RequireUpstreamClosure));
        diagnostics.AddRange(totalGains.Diagnostics);
        if (totalGains.Result is null)
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));

        var storage = _thermalStorageCalculator.Calculate(
            scenarioPrepared,
            transmission,
            scenarioInputs.Ventilation,
            new ThermalStorageCalculationOptions(options.RequireUpstreamClosure));
        diagnostics.AddRange(storage.Diagnostics);
        if (storage.Result is null)
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));

        var demand = _monthlyDemandCalculator.Calculate(
            scenarioPrepared,
            heatLosses.Result,
            totalGains.Result,
            storage.Result,
            new MonthlyDemandCalculationOptions(
                options.CoolingBalancePolicy,
                options.Equation95ZeroPolicy,
                options.RequireUpstreamClosure,
                options.EqualityTolerance));
        diagnostics.AddRange(demand.Diagnostics);
        if (demand.Result is null)
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));

        if (demand.Result.CoolingDemand.ToArray().Any(x => x < -options.EqualityTolerance))
        {
            diagnostics.Add(Error(
                "EAW-KBSTAR-006",
                "Equation (108) scenario produced negative monthly cooling demand. Use the ISO 52016-reconciled cooling balance or resolve the upstream anomaly.",
                "monthlyDemand.coolingDemand"));
            return new ExternalCoolingDemandCalculation(null, OrderDiagnostics(diagnostics));
        }

        var zones = demand.Result.Zones
            .OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal)
            .Select(x => new ZoneExternalCoolingDemandResult(
                x.ZoneId,
                x.CoolingDemand,
                x.AnnualCoolingDemandKilowattHours))
            .ToArray();

        var traceEntries = new List<CalculationTraceEntry>();
        traceEntries.AddRange(scenarioInputs.Trace.Entries);
        traceEntries.AddRange(heatLosses.Result.Trace.Entries);
        traceEntries.AddRange(totalGains.Result.Trace.Entries);
        traceEntries.AddRange(storage.Result.Trace.Entries);
        traceEntries.AddRange(demand.Result.Trace.Entries);
        traceEntries.Add(new CalculationTraceEntry(
            "B8110-KBSTAR-EQ-108-SCENARIO",
            B8110EnergyIndicatorReferences.Equation108,
            new Dictionary<string, double>
            {
                ["Q_i_star_kWh"] = options.Scenario.InternalHeatGainsKilowattHours,
                ["n_vent_star_per_h"] = options.Scenario.VentilationAirChangeRatePerHour,
                ["n_Inf_star_per_h"] = options.Scenario.InfiltrationAirChangeRatePerHour,
            },
            new Dictionary<string, string>
            {
                ["climateBasis"] = climate.Basis.ToString(),
                ["coolingBalancePolicy"] = options.CoolingBalancePolicy.ToString(),
                ["monthlyTimeBasisPolicy"] = options.MonthlyTimeBasisPolicy.ToString(),
            },
            new Dictionary<string, double>
            {
                ["Q_c_a_star_kWh"] = demand.Result.AnnualCoolingDemandKilowattHours,
            },
            "SI",
            "Annual value is the sum of unrounded monthly Q*c values."));

        var result = new ExternalCoolingDemandResult(
            preparedProject.Project.RegulatoryContext.BuildingCategory,
            climate.Basis,
            options.Scenario,
            options.CoolingBalancePolicy,
            demand.Result.CoolingDemand,
            demand.Result.AnnualCoolingDemandKilowattHours,
            zones,
            new CalculationTrace(traceEntries.ToArray()));
        return new ExternalCoolingDemandCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static Diagnostic Error(string code, string message, string path) =>
        new(code, DiagnosticSeverity.Error, message, PropertyPath: path, NormReference: B8110EnergyIndicatorReferences.Equation108);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.Distinct().OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
