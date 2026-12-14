using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Indicators;

/// <summary>
/// ÖNORM B 8110-6-1:2025 section 11, equations (104) to (108). The calculator consumes annual
/// values from the ordinary and external-cooling monthly-demand calculations and performs no rounding.
/// </summary>
public sealed class B8110EnergyIndicatorCalculator : IB8110EnergyIndicatorCalculator
{
    public B8110EnergyIndicatorCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        TransmissionConductanceResult transmission,
        MonthlyDemandResult monthlyDemand,
        ExternalCoolingDemandResult externalCoolingDemand,
        EnergyIndicatorCalculationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(preparedProject);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(monthlyDemand);
        ArgumentNullException.ThrowIfNull(externalCoolingDemand);
        options ??= EnergyIndicatorCalculationOptions.Default;

        var diagnostics = preparedProject.Validation.Diagnostics.ToList();
        if (!preparedProject.IsReadyForCalculation)
            diagnostics.Add(Error("EAW-IND-001", "Prepared project validation contains errors; energy indicators were not calculated.", "project", B8110EnergyIndicatorReferences.Section11));

        var project = preparedProject.Project;
        if (monthlyDemand.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-IND-002", "Monthly-demand building category does not match the prepared project.", "monthlyDemand.buildingCategory", B8110EnergyIndicatorReferences.Section11));
        if (externalCoolingDemand.BuildingCategory != project.RegulatoryContext.BuildingCategory)
            diagnostics.Add(Error("EAW-IND-003", "External-cooling building category does not match the prepared project.", "externalCoolingDemand.buildingCategory", B8110EnergyIndicatorReferences.Equation108));
        if (monthlyDemand.ClimateBasis != externalCoolingDemand.ClimateBasis)
            diagnostics.Add(Error("EAW-IND-004", "Ordinary and external-cooling demand must use the same climate basis.", "externalCoolingDemand.climateBasis", B8110EnergyIndicatorReferences.Equation108));

        RequirePositiveFinite(geometry.ResolvedThermalEnvelopeAreaSquareMetres, "EAW-IND-005", "geometry.resolvedThermalEnvelopeAreaSquareMetres", B8110EnergyIndicatorReferences.Equation104, diagnostics);
        RequirePositiveFinite(geometry.ConditionedGrossFloorAreaSquareMetres, "EAW-IND-006", "geometry.conditionedGrossFloorAreaSquareMetres", B8110EnergyIndicatorReferences.Equation105, diagnostics);
        RequirePositiveFinite(geometry.ConditionedGrossVolumeCubicMetres, "EAW-IND-007", "geometry.conditionedGrossVolumeCubicMetres", B8110EnergyIndicatorReferences.Equation108, diagnostics);
        RequireFinite(monthlyDemand.AnnualHeatingDemandKilowattHours, "EAW-IND-008", "monthlyDemand.annualHeatingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation105, diagnostics);
        RequireFinite(monthlyDemand.AnnualCoolingDemandKilowattHours, "EAW-IND-009", "monthlyDemand.annualCoolingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation107, diagnostics);
        RequireFinite(externalCoolingDemand.AnnualCoolingDemandKilowattHours, "EAW-IND-010", "externalCoolingDemand.annualCoolingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation108, diagnostics);

        if (options.RejectNegativeAnnualHeatingDemand && monthlyDemand.AnnualHeatingDemandKilowattHours < -options.EqualityTolerance)
            diagnostics.Add(Error("EAW-IND-011", "Annual heating demand is negative and cannot be used for an EAW indicator.", "monthlyDemand.annualHeatingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation105));
        if (options.RejectNegativeAnnualCoolingDemand && monthlyDemand.AnnualCoolingDemandKilowattHours < -options.EqualityTolerance)
            diagnostics.Add(Error("EAW-IND-012", "Annual cooling demand is negative and cannot be used for an EAW indicator.", "monthlyDemand.annualCoolingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation107));
        if (options.RejectNegativeAnnualCoolingDemand && externalCoolingDemand.AnnualCoolingDemandKilowattHours < -options.EqualityTolerance)
            diagnostics.Add(Error("EAW-IND-013", "Annual external cooling demand is negative and cannot be used for an EAW indicator.", "externalCoolingDemand.annualCoolingDemandKilowattHours", B8110EnergyIndicatorReferences.Equation108));

        var meanU = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin / geometry.ResolvedThermalEnvelopeAreaSquareMetres;
        if (!double.IsFinite(meanU))
            diagnostics.Add(Error("EAW-IND-014", "Equation (104) produced a non-finite mean thermal transmittance.", "transmission.totalTransmissionConductanceHeatingWattsPerKelvin", B8110EnergyIndicatorReferences.Equation104));

        if (options.RequireTransmissionMeanClosure &&
            !Nearly(meanU, transmission.MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin, options.EqualityTolerance))
            diagnostics.Add(Error("EAW-IND-015", "Recomputed equation (104) does not close to the transmission-kernel mean U-value.", "transmission.meanThermalTransmittanceHeatingWattsPerSquareMetreKelvin", B8110EnergyIndicatorReferences.Equation104));

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new B8110EnergyIndicatorCalculation(null, OrderDiagnostics(diagnostics));

        var hwbBgf = monthlyDemand.AnnualHeatingDemandKilowattHours / geometry.ConditionedGrossFloorAreaSquareMetres;
        double? hwbBgfNwg = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
            ? monthlyDemand.AnnualHeatingDemandKilowattHours / (geometry.ConditionedGrossVolumeCubicMetres / 3.0)
            : null;
        var kbBgf = monthlyDemand.AnnualCoolingDemandKilowattHours / geometry.ConditionedGrossFloorAreaSquareMetres;
        var kbStarV = externalCoolingDemand.AnnualCoolingDemandKilowattHours / geometry.ConditionedGrossVolumeCubicMetres;

        IReadOnlyDictionary<string, double> equation106Outputs = hwbBgfNwg.HasValue
            ? new Dictionary<string, double> { ["HWB_BGF_NWG_kWh_per_m2a"] = hwbBgfNwg.Value }
            : new Dictionary<string, double>();

        var trace = new CalculationTrace(new[]
        {
            Entry("B8110-IND-EQ-104", B8110EnergyIndicatorReferences.Equation104,
                new Dictionary<string, double>
                {
                    ["L_T_W_per_K"] = transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
                    ["A_m2"] = geometry.ResolvedThermalEnvelopeAreaSquareMetres,
                },
                new Dictionary<string, double> { ["U_m_W_per_m2K"] = meanU }),
            Entry("B8110-IND-EQ-105", B8110EnergyIndicatorReferences.Equation105,
                new Dictionary<string, double>
                {
                    ["Q_h_a_kWh"] = monthlyDemand.AnnualHeatingDemandKilowattHours,
                    ["BGF_m2"] = geometry.ConditionedGrossFloorAreaSquareMetres,
                },
                new Dictionary<string, double> { ["HWB_BGF_kWh_per_m2a"] = hwbBgf }),
            Entry("B8110-IND-EQ-106", B8110EnergyIndicatorReferences.Equation106,
                new Dictionary<string, double>
                {
                    ["Q_h_a_kWh"] = monthlyDemand.AnnualHeatingDemandKilowattHours,
                    ["V_m3"] = geometry.ConditionedGrossVolumeCubicMetres,
                    ["referenceStoreyHeight_m"] = 3.0,
                },
                equation106Outputs,
                hwbBgfNwg.HasValue ? null : "Equation (106) is not applicable to residential buildings."),
            Entry("B8110-IND-EQ-107", B8110EnergyIndicatorReferences.Equation107,
                new Dictionary<string, double>
                {
                    ["Q_c_a_kWh"] = monthlyDemand.AnnualCoolingDemandKilowattHours,
                    ["BGF_m2"] = geometry.ConditionedGrossFloorAreaSquareMetres,
                },
                new Dictionary<string, double> { ["KB_BGF_kWh_per_m2a"] = kbBgf }),
            Entry("B8110-IND-EQ-108", B8110EnergyIndicatorReferences.Equation108,
                new Dictionary<string, double>
                {
                    ["Q_c_a_star_kWh"] = externalCoolingDemand.AnnualCoolingDemandKilowattHours,
                    ["V_m3"] = geometry.ConditionedGrossVolumeCubicMetres,
                    ["n_Inf_star_per_h"] = externalCoolingDemand.Scenario.InfiltrationAirChangeRatePerHour,
                },
                new Dictionary<string, double> { ["KB_star_V_kWh_per_m3a"] = kbStarV })
        });

        var result = new B8110EnergyIndicatorResult(
            project.RegulatoryContext.BuildingCategory,
            monthlyDemand.ClimateBasis,
            transmission.TotalTransmissionConductanceHeatingWattsPerKelvin,
            geometry.ResolvedThermalEnvelopeAreaSquareMetres,
            meanU,
            geometry.ConditionedGrossFloorAreaSquareMetres,
            geometry.ConditionedGrossVolumeCubicMetres,
            monthlyDemand.AnnualHeatingDemandKilowattHours,
            monthlyDemand.AnnualCoolingDemandKilowattHours,
            externalCoolingDemand.AnnualCoolingDemandKilowattHours,
            hwbBgf,
            hwbBgfNwg,
            kbBgf,
            kbStarV,
            trace);
        return new B8110EnergyIndicatorCalculation(result, OrderDiagnostics(diagnostics));
    }

    private static CalculationTraceEntry Entry(
        string stepId,
        IVANCALC.Eaw.Core.Normative.NormReference reference,
        IReadOnlyDictionary<string, double> inputs,
        IReadOnlyDictionary<string, double> outputs,
        string? comment = null) =>
        new(stepId, reference, inputs, new Dictionary<string, string>(), outputs, "SI", comment ?? "No intermediate rounding.");

    private static void RequirePositiveFinite(
        double value,
        string code,
        string path,
        IVANCALC.Eaw.Core.Normative.NormReference reference,
        List<Diagnostic> diagnostics)
    {
        if (!double.IsFinite(value) || value <= 0.0)
            diagnostics.Add(Error(code, "A positive finite denominator is required.", path, reference));
    }

    private static void RequireFinite(
        double value,
        string code,
        string path,
        IVANCALC.Eaw.Core.Normative.NormReference reference,
        List<Diagnostic> diagnostics)
    {
        if (!double.IsFinite(value))
            diagnostics.Add(Error(code, "A finite annual demand is required.", path, reference));
    }

    private static bool Nearly(double left, double right, double tolerance) =>
        Math.Abs(left - right) <= tolerance * Math.Max(1.0, Math.Max(Math.Abs(left), Math.Abs(right)));

    private static Diagnostic Error(
        string code,
        string message,
        string path,
        IVANCALC.Eaw.Core.Normative.NormReference reference) =>
        new(code, DiagnosticSeverity.Error, message, PropertyPath: path, NormReference: reference);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.Distinct().OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
