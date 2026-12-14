using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Trace;

namespace IVANCALC.Eaw.Core.Calculation.Ventilation;

public enum VentilationDuctShape { Round, Rectangular }

/// <summary>Prepared single-layer insulated ventilation duct used by equations (28) to (30).</summary>
public sealed record VentilationDuctSection(
    string Id,
    VentilationDuctShape Shape,
    double LengthMetres,
    double InsulationConductivityWattsPerMetreKelvin,
    double? InnerDiameterMetres = null,
    double? OuterInsulationDiameterMetres = null,
    double? InnerWidthMetres = null,
    double? InnerHeightMetres = null,
    double? InsulationThicknessMetres = null);

public sealed record VentilationDuctThermalResult(
    string Id,
    VentilationDuctShape Shape,
    double LengthMetres,
    double LinearThermalResistanceMetreKelvinPerWatt,
    double LinearThermalConductanceWattsPerMetreKelvin,
    double TotalConductanceWattsPerKelvin);

/// <summary>Equation (31) correction for a unit installed inside the warm envelope.</summary>
public sealed record InternalHeatRecoveryDuctCorrectionInput(
    double EffectiveAirVolumeCubicMetres,
    double MechanicalAirChangeRatePerHour,
    VentilationDuctSection OutdoorAirDuct,
    VentilationDuctSection ExhaustAirDuct,
    double AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin = 0.34);

/// <summary>
/// Equations (32) to (35) for a unit outside the warm envelope. The supply-duct denominator air-change
/// rate is explicit because the printed equation (34) uses n_L,nL,h and must not be silently rewritten.
/// </summary>
public sealed record ExternalHeatRecoveryDuctCorrectionInput(
    double EffectiveAirVolumeCubicMetres,
    double MechanicalAirChangeRatePerHour,
    double SupplyDuctDenominatorAirChangeRatePerHour,
    double IndoorAirTemperatureCelsius,
    double OutdoorAirTemperatureCelsius,
    double InstallationLocationTemperatureCelsius,
    double HeatRecoveryTemperatureEfficiency,
    VentilationDuctSection ExtractAirDuct,
    VentilationDuctSection SupplyAirDuct,
    double AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin = 0.34);

public sealed record HeatRecoveryDuctCorrectionResult(
    double CorrectionFactor,
    double? ExtractAirTemperatureBeforeHeatExchangerCelsius,
    double? SupplyAirTemperatureAfterHeatExchangerCelsius,
    double? SupplyAirTemperatureAtWarmEnvelopeCelsius,
    IReadOnlyList<VentilationDuctThermalResult> Ducts,
    CalculationTrace Trace);

public sealed record HeatRecoveryDuctCorrectionCalculation(
    HeatRecoveryDuctCorrectionResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

public interface IHeatRecoveryDuctCorrectionCalculator
{
    HeatRecoveryDuctCorrectionCalculation CalculateInternal(InternalHeatRecoveryDuctCorrectionInput input);
    HeatRecoveryDuctCorrectionCalculation CalculateExternal(ExternalHeatRecoveryDuctCorrectionInput input);
}
