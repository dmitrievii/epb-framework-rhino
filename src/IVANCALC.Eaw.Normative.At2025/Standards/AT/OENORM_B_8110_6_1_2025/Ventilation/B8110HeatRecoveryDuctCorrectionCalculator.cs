using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Normative.At2025.B8110_6_1.Ventilation;

/// <summary>Pure implementation of B 8110-6-1 equations (28) to (35).</summary>
public sealed class B8110HeatRecoveryDuctCorrectionCalculator : IHeatRecoveryDuctCorrectionCalculator
{
    public HeatRecoveryDuctCorrectionCalculation CalculateInternal(InternalHeatRecoveryDuctCorrectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var diagnostics = new List<Diagnostic>();
        var outdoor = CalculateDuct(input.OutdoorAirDuct, diagnostics);
        var exhaust = CalculateDuct(input.ExhaustAirDuct, diagnostics);
        ValidateCommon(input.EffectiveAirVolumeCubicMetres, input.MechanicalAirChangeRatePerHour,
            input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin, diagnostics);
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error) || outdoor is null || exhaust is null)
            return new HeatRecoveryDuctCorrectionCalculation(null, OrderDiagnostics(diagnostics));

        var denominator = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin
                          * input.EffectiveAirVolumeCubicMetres
                          * input.MechanicalAirChangeRatePerHour;
        var factor = Math.Exp(-outdoor.TotalConductanceWattsPerKelvin / denominator)
                     * Math.Exp(-exhaust.TotalConductanceWattsPerKelvin / denominator);
        var trace = new CalculationTrace(new[]
        {
            DuctTrace(outdoor),
            DuctTrace(exhaust),
            new CalculationTraceEntry(
                "B8110-VNT-DUCT-EQ-031",
                B8110VentilationReferences.Equation31,
                new Dictionary<string, double>
                {
                    ["L_AU_l_AU_W_per_K"] = outdoor.TotalConductanceWattsPerKelvin,
                    ["L_FO_l_FO_W_per_K"] = exhaust.TotalConductanceWattsPerKelvin,
                    ["V_V_m3"] = input.EffectiveAirVolumeCubicMetres,
                    ["n_L_m_h_per_h"] = input.MechanicalAirChangeRatePerHour,
                    ["rho_cp_Wh_per_m3K"] = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin,
                },
                new Dictionary<string, string>(),
                new Dictionary<string, double> { ["f_WRG"] = factor },
                "SI")
        });
        return new HeatRecoveryDuctCorrectionCalculation(
            new HeatRecoveryDuctCorrectionResult(factor, null, null, null, new[] { outdoor, exhaust }, trace),
            OrderDiagnostics(diagnostics));
    }

    public HeatRecoveryDuctCorrectionCalculation CalculateExternal(ExternalHeatRecoveryDuctCorrectionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var diagnostics = new List<Diagnostic>();
        var extract = CalculateDuct(input.ExtractAirDuct, diagnostics);
        var supply = CalculateDuct(input.SupplyAirDuct, diagnostics);
        ValidateCommon(input.EffectiveAirVolumeCubicMetres, input.MechanicalAirChangeRatePerHour,
            input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin, diagnostics);
        if (!double.IsFinite(input.SupplyDuctDenominatorAirChangeRatePerHour) || input.SupplyDuctDenominatorAirChangeRatePerHour <= 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-009", "Supply-duct denominator air-change rate must be positive.", "input.supplyDuctDenominatorAirChangeRatePerHour", B8110VentilationReferences.Equation34));
        if (!double.IsFinite(input.HeatRecoveryTemperatureEfficiency) || input.HeatRecoveryTemperatureEfficiency <= 0.0 || input.HeatRecoveryTemperatureEfficiency > 1.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-010", "Heat-recovery efficiency must be within (0,1].", "input.heatRecoveryTemperatureEfficiency", B8110VentilationReferences.Equation33));
        foreach (var pair in new[]
        {
            (input.IndoorAirTemperatureCelsius, "input.indoorAirTemperatureCelsius"),
            (input.OutdoorAirTemperatureCelsius, "input.outdoorAirTemperatureCelsius"),
            (input.InstallationLocationTemperatureCelsius, "input.installationLocationTemperatureCelsius"),
        })
        {
            if (!double.IsFinite(pair.Item1))
                diagnostics.Add(Error("EAW-VNT-DUCT-011", "All temperatures must be finite.", pair.Item2, B8110VentilationReferences.Equation32));
        }
        if (Math.Abs(input.IndoorAirTemperatureCelsius - input.OutdoorAirTemperatureCelsius) < 1e-12)
            diagnostics.Add(Error("EAW-VNT-DUCT-012", "Indoor and outdoor temperatures must differ for equation (35).", "input", B8110VentilationReferences.Equation35));

        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error) || extract is null || supply is null)
            return new HeatRecoveryDuctCorrectionCalculation(null, OrderDiagnostics(diagnostics));

        var extractDenominator = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin
                                 * input.EffectiveAirVolumeCubicMetres
                                 * input.MechanicalAirChangeRatePerHour;
        var extractBeforeHex = input.InstallationLocationTemperatureCelsius
            + (input.IndoorAirTemperatureCelsius - input.InstallationLocationTemperatureCelsius)
            * Math.Exp(-extract.TotalConductanceWattsPerKelvin / extractDenominator);
        var supplyAfterHex = input.HeatRecoveryTemperatureEfficiency
            * (extractBeforeHex - input.OutdoorAirTemperatureCelsius)
            + input.OutdoorAirTemperatureCelsius;
        var supplyDenominator = input.AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin
                                * input.EffectiveAirVolumeCubicMetres
                                * input.SupplyDuctDenominatorAirChangeRatePerHour;
        var supplyAtEnvelope = input.InstallationLocationTemperatureCelsius
            + (supplyAfterHex - input.InstallationLocationTemperatureCelsius)
            * Math.Exp(-supply.TotalConductanceWattsPerKelvin / supplyDenominator);
        var factor = ((supplyAtEnvelope - input.OutdoorAirTemperatureCelsius)
                      / (input.IndoorAirTemperatureCelsius - input.OutdoorAirTemperatureCelsius))
                     / input.HeatRecoveryTemperatureEfficiency;

        if (!double.IsFinite(factor) || factor < 0.0 || factor > 1.0 + 1e-9)
            diagnostics.Add(Error("EAW-VNT-DUCT-013", $"Detailed external duct correction produced implausible f_WRG={factor:G17}.", "result.correctionFactor", B8110VentilationReferences.Equation35));
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new HeatRecoveryDuctCorrectionCalculation(null, OrderDiagnostics(diagnostics));

        factor = Math.Min(1.0, factor);
        var trace = new CalculationTrace(new[]
        {
            DuctTrace(extract),
            DuctTrace(supply),
            new CalculationTraceEntry(
                "B8110-VNT-DUCT-EQ-032",
                B8110VentilationReferences.Equation32,
                new Dictionary<string, double>
                {
                    ["T_AUF_degC"] = input.InstallationLocationTemperatureCelsius,
                    ["T_IR_degC"] = input.IndoorAirTemperatureCelsius,
                    ["L_AB_l_AB_W_per_K"] = extract.TotalConductanceWattsPerKelvin,
                    ["denominator_W_per_K"] = extractDenominator,
                },
                new Dictionary<string, string>(),
                new Dictionary<string, double> { ["T_AB_degC"] = extractBeforeHex },
                "SI"),
            new CalculationTraceEntry(
                "B8110-VNT-DUCT-EQ-033",
                B8110VentilationReferences.Equation33,
                new Dictionary<string, double>
                {
                    ["eta_WRG"] = input.HeatRecoveryTemperatureEfficiency,
                    ["T_AB_degC"] = extractBeforeHex,
                    ["T_AU_degC"] = input.OutdoorAirTemperatureCelsius,
                },
                new Dictionary<string, string>(),
                new Dictionary<string, double> { ["T_ZU_degC"] = supplyAfterHex },
                "SI"),
            new CalculationTraceEntry(
                "B8110-VNT-DUCT-EQ-034-035",
                B8110VentilationReferences.Equation34,
                new Dictionary<string, double>
                {
                    ["T_AUF_degC"] = input.InstallationLocationTemperatureCelsius,
                    ["T_ZU_degC"] = supplyAfterHex,
                    ["L_ZU_l_ZU_W_per_K"] = supply.TotalConductanceWattsPerKelvin,
                    ["supplyDenominatorAirChange_per_h"] = input.SupplyDuctDenominatorAirChangeRatePerHour,
                    ["T_AU_degC"] = input.OutdoorAirTemperatureCelsius,
                    ["T_IR_degC"] = input.IndoorAirTemperatureCelsius,
                    ["eta_WRG"] = input.HeatRecoveryTemperatureEfficiency,
                },
                new Dictionary<string, string>
                {
                    ["equation34DenominatorPolicy"] = "ExplicitCallerSuppliedBecausePrintedEquationUses_n_L_nL_h",
                    ["appliedEquations"] = "(34),(35)",
                },
                new Dictionary<string, double>
                {
                    ["T_ZU_prime_degC"] = supplyAtEnvelope,
                    ["f_WRG"] = factor,
                },
                "SI")
        });

        return new HeatRecoveryDuctCorrectionCalculation(
            new HeatRecoveryDuctCorrectionResult(factor, extractBeforeHex, supplyAfterHex, supplyAtEnvelope, new[] { extract, supply }, trace),
            OrderDiagnostics(diagnostics));
    }

    private static VentilationDuctThermalResult? CalculateDuct(VentilationDuctSection input, List<Diagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(input.Id))
            diagnostics.Add(Error("EAW-VNT-DUCT-001", "Duct ID is required.", "duct.id", B8110VentilationReferences.Equation28));
        if (!double.IsFinite(input.LengthMetres) || input.LengthMetres < 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-002", $"Duct '{input.Id}' length must be finite and non-negative.", "duct.lengthMetres", B8110VentilationReferences.Equation31));
        if (!double.IsFinite(input.InsulationConductivityWattsPerMetreKelvin) || input.InsulationConductivityWattsPerMetreKelvin <= 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-003", $"Duct '{input.Id}' insulation conductivity must be positive.", "duct.insulationConductivityWattsPerMetreKelvin", B8110VentilationReferences.Equation28));
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error)) return null;

        double resistance;
        if (input.Shape == VentilationDuctShape.Round)
        {
            if (input.InnerDiameterMetres is not { } di || input.OuterInsulationDiameterMetres is not { } da ||
                !double.IsFinite(di) || !double.IsFinite(da) || di <= 0.0 || da <= di)
            {
                diagnostics.Add(Error("EAW-VNT-DUCT-004", $"Round duct '{input.Id}' requires 0 < inner diameter < outer insulation diameter.", "duct", B8110VentilationReferences.Equation28));
                return null;
            }
            resistance = Math.Log(da / di) / (2.0 * Math.PI * input.InsulationConductivityWattsPerMetreKelvin);
        }
        else
        {
            if (input.InnerWidthMetres is not { } b || input.InnerHeightMetres is not { } h || input.InsulationThicknessMetres is not { } d ||
                !double.IsFinite(b) || !double.IsFinite(h) || !double.IsFinite(d) || b <= 0.0 || h <= 0.0 || d <= 0.0)
            {
                diagnostics.Add(Error("EAW-VNT-DUCT-005", $"Rectangular duct '{input.Id}' requires positive width, height and insulation thickness.", "duct", B8110VentilationReferences.Equation29));
                return null;
            }
            resistance = d / (input.InsulationConductivityWattsPerMetreKelvin * (2.0 * h + 2.0 * b + 8.0 * d));
        }

        if (!double.IsFinite(resistance) || resistance <= 0.0)
        {
            diagnostics.Add(Error("EAW-VNT-DUCT-006", $"Duct '{input.Id}' produced invalid linear resistance.", "duct", B8110VentilationReferences.Equation30));
            return null;
        }
        var linearConductance = 1.0 / resistance;
        return new VentilationDuctThermalResult(
            input.Id,
            input.Shape,
            input.LengthMetres,
            resistance,
            linearConductance,
            linearConductance * input.LengthMetres);
    }

    private static void ValidateCommon(double volume, double airChange, double heatCapacity, List<Diagnostic> diagnostics)
    {
        if (!double.IsFinite(volume) || volume <= 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-007", "Effective air volume must be positive.", "input.effectiveAirVolumeCubicMetres", B8110VentilationReferences.Equation31));
        if (!double.IsFinite(airChange) || airChange <= 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-008", "Mechanical air-change rate must be positive.", "input.mechanicalAirChangeRatePerHour", B8110VentilationReferences.Equation31));
        if (!double.IsFinite(heatCapacity) || heatCapacity <= 0.0)
            diagnostics.Add(Error("EAW-VNT-DUCT-014", "Air volumetric heat capacity must be positive.", "input.airVolumetricHeatCapacityWattHoursPerCubicMetreKelvin", B8110VentilationReferences.Equation31));
    }

    private static CalculationTraceEntry DuctTrace(VentilationDuctThermalResult duct) =>
        new(
            $"B8110-VNT-DUCT-{duct.Id}-EQ-028-030",
            duct.Shape == VentilationDuctShape.Round ? B8110VentilationReferences.Equation28 : B8110VentilationReferences.Equation29,
            new Dictionary<string, double>
            {
                ["length_m"] = duct.LengthMetres,
                ["R_linear_mK_per_W"] = duct.LinearThermalResistanceMetreKelvinPerWatt,
            },
            new Dictionary<string, string>
            {
                ["shape"] = duct.Shape.ToString(),
                ["appliedEquations"] = duct.Shape == VentilationDuctShape.Round ? "(28),(30)" : "(29),(30)",
            },
            new Dictionary<string, double>
            {
                ["L_linear_W_per_mK"] = duct.LinearThermalConductanceWattsPerMetreKelvin,
                ["L_times_length_W_per_K"] = duct.TotalConductanceWattsPerKelvin,
            },
            "SI");

    private static Diagnostic Error(string code, string message, string path, IVANCALC.Eaw.Core.Normative.NormReference reference) =>
        new(code, DiagnosticSeverity.Error, message, PropertyPath: path, NormReference: reference);

    private static IReadOnlyList<Diagnostic> OrderDiagnostics(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics
            .OrderBy(x => x.Severity)
            .ThenBy(x => x.Code, StringComparer.Ordinal)
            .ThenBy(x => x.ObjectId, StringComparer.Ordinal)
            .ThenBy(x => x.PropertyPath, StringComparer.Ordinal)
            .ToArray();
}
