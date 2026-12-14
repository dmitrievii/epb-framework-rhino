using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Trace;
using IVANCALC.Eaw.Core.Calculation.Geometry;

namespace IVANCALC.Eaw.Core.Calculation.Transmission;

/// <summary>Available B 8110-6-1 transmission assembly paths.</summary>
public enum TransmissionCalculationPath
{
    /// <summary>Equations (10) and (11) using prepared temperature-correction factors on every element.</summary>
    SimplifiedTemperatureCorrectionFactors,

    /// <summary>
    /// Equation (2) assembled from direct-exterior area/U products, prepared ground conductance and
    /// explicit detailed unconditioned-space subcalculations according to equations (4) to (7).
    /// </summary>
    DetailedPreparedComponents,
}

/// <summary>Permitted methods for the combined linear and point thermal-bridge conductance.</summary>
public enum ThermalBridgeCalculationMethod
{
    /// <summary>Equations (8) and (9), using the signed prepared psi and chi inputs.</summary>
    ExplicitValues,

    /// <summary>Equations (12) and (13), using the temporary 0.75 coefficient.</summary>
    TemporaryPercentageDefault,

    /// <summary>Equations (14) and (15), using the post-catalogue 1.25 coefficient.</summary>
    CataloguePercentageDefault,
}

/// <summary>Application policy for negative linear thermal-transmittance values.</summary>
public enum NegativeLinearThermalBridgePolicy
{
    /// <summary>Preserve signed psi-values, as required for a detailed reference-dimension-consistent input.</summary>
    PreserveSignedValues,

    /// <summary>
    /// Exclude negative psi-values from the applied sum. This supports the simplified selected-bridge
    /// rule in section 6.3.2(b); the original signed value remains visible in the audit result.
    /// </summary>
    ExcludeNegativeValues,
}

/// <summary>
/// Prepared aggregate inputs for one unconditioned space. The six conductive inputs are produced
/// upstream by summing area/U, length/psi and chi terms on the conditioned and exterior sides.
/// </summary>
public sealed record DetailedUnconditionedSpaceInput(
    string SpaceId,
    double ConditionedSideAreaConductanceWattsPerKelvin,
    double ConditionedSideLinearBridgeConductanceWattsPerKelvin,
    double ConditionedSidePointBridgeConductanceWattsPerKelvin,
    double ExteriorSideAreaConductanceWattsPerKelvin,
    double ExteriorSideLinearBridgeConductanceWattsPerKelvin,
    double ExteriorSidePointBridgeConductanceWattsPerKelvin,
    double FreeAirVolumeCubicMetres,
    double AirChangeRatePerHour,
    double AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin = 0.34);

/// <summary>Detailed equation (4) to (7) output for one unconditioned space.</summary>
public sealed record DetailedUnconditionedSpaceResult(
    string SpaceId,
    double ConditionedSideConductanceWattsPerKelvin,
    double ExteriorSideConductanceWattsPerKelvin,
    double ExteriorVentilationConductanceWattsPerKelvin,
    double EffectiveUnconditionedSpaceConductanceWattsPerKelvin);

/// <summary>
/// Components that are not derivable from the prepared EawProject when the detailed path is used.
/// Ground conductance must already be determined by the applicable detailed ground-coupling method.
/// </summary>
public sealed class DetailedPreparedTransmissionComponents
{
    public double GroundConductanceWattsPerKelvin { get; }
    public IReadOnlyList<DetailedUnconditionedSpaceInput> UnconditionedSpaces { get; }

    public DetailedPreparedTransmissionComponents(
        double groundConductanceWattsPerKelvin,
        IReadOnlyList<DetailedUnconditionedSpaceInput>? unconditionedSpaces = null)
    {
        GroundConductanceWattsPerKelvin = groundConductanceWattsPerKelvin;
        UnconditionedSpaces = (unconditionedSpaces ?? Array.Empty<DetailedUnconditionedSpaceInput>()).ToArray();
    }
}

/// <summary>Explicit and reproducible options for the transmission-conductance calculation.</summary>
public sealed record TransmissionCalculationOptions(
    TransmissionCalculationPath CalculationPath,
    ThermalBridgeCalculationMethod ThermalBridgeMethod,
    NegativeLinearThermalBridgePolicy NegativeLinearBridgePolicy,
    DetailedPreparedTransmissionComponents? DetailedComponents = null)
{
    public static TransmissionCalculationOptions SimplifiedExplicit { get; } = new(
        TransmissionCalculationPath.SimplifiedTemperatureCorrectionFactors,
        ThermalBridgeCalculationMethod.ExplicitValues,
        NegativeLinearThermalBridgePolicy.PreserveSignedValues);
}

/// <summary>Audit contribution of one opaque or transparent element.</summary>
public sealed record TransmissionElementContribution(
    ElementId ElementId,
    ZoneId ZoneId,
    string Name,
    bool IsTransparent,
    BoundaryType BoundaryType,
    bool IncludedInExternalTransmission,
    double AreaSquareMetres,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double UncorrectedConductanceWattsPerKelvin,
    double TemperatureCorrectionFactorHeating,
    double TemperatureCorrectionFactorCooling,
    double CorrectedConductanceHeatingWattsPerKelvin,
    double CorrectedConductanceCoolingWattsPerKelvin,
    double? MaximumCorrectedTransmittanceHeatingWattsPerSquareMetreKelvin = null,
    double? MaximumCorrectedTransmittanceCoolingWattsPerSquareMetreKelvin = null,
    bool HeatingCapApplied = false,
    bool CoolingCapApplied = false);

/// <summary>Audit contribution of one linear thermal bridge.</summary>
public sealed record LinearThermalBridgeContribution(
    ElementId ElementId,
    ZoneId ZoneId,
    string Name,
    double LengthMetres,
    double OriginalPsiWattsPerMetreKelvin,
    double AppliedPsiWattsPerMetreKelvin,
    double AppliedConductanceWattsPerKelvin,
    bool ExcludedByPolicy);

/// <summary>Audit contribution of one repeated point thermal bridge.</summary>
public sealed record PointThermalBridgeContribution(
    ElementId ElementId,
    ZoneId ZoneId,
    string Name,
    int Count,
    double ChiWattsPerKelvin,
    double AppliedConductanceWattsPerKelvin);

/// <summary>Transmission conductance grouped by one geometric boundary class.</summary>
public sealed record BoundaryTransmissionResult(
    BoundaryType BoundaryType,
    bool IncludedInExternalTransmission,
    double AreaSquareMetres,
    double UncorrectedAreaConductanceWattsPerKelvin,
    double HeatingConductanceWattsPerKelvin,
    double CoolingConductanceWattsPerKelvin);

/// <summary>
/// Zone-level decomposition. Default thermal-bridge results are allocated in proportion to the
/// zone base conductance only for deterministic reporting; the normative default is evaluated at
/// whole-building level.
/// </summary>
public sealed record ZoneTransmissionResult(
    ZoneId ZoneId,
    double BaseEnvelopeConductanceHeatingWattsPerKelvin,
    double BaseEnvelopeConductanceCoolingWattsPerKelvin,
    double ExplicitLinearBridgeConductanceWattsPerKelvin,
    double ExplicitPointBridgeConductanceWattsPerKelvin,
    double AllocatedThermalBridgeConductanceHeatingWattsPerKelvin,
    double AllocatedThermalBridgeConductanceCoolingWattsPerKelvin,
    double TotalTransmissionConductanceHeatingWattsPerKelvin,
    double TotalTransmissionConductanceCoolingWattsPerKelvin,
    string ThermalBridgeAllocationMethod);

/// <summary>Immutable output of the B 8110-6-1 transmission-conductance kernel.</summary>
public sealed record TransmissionConductanceResult(
    TransmissionCalculationPath CalculationPath,
    ThermalBridgeCalculationMethod ThermalBridgeMethod,
    NegativeLinearThermalBridgePolicy NegativeLinearBridgePolicy,
    double DirectExteriorConductanceHeatingWattsPerKelvin,
    double DirectExteriorConductanceCoolingWattsPerKelvin,
    double UnconditionedSpaceConductanceHeatingWattsPerKelvin,
    double UnconditionedSpaceConductanceCoolingWattsPerKelvin,
    double GroundConductanceHeatingWattsPerKelvin,
    double GroundConductanceCoolingWattsPerKelvin,
    double BaseEnvelopeConductanceHeatingWattsPerKelvin,
    double BaseEnvelopeConductanceCoolingWattsPerKelvin,
    double ExplicitLinearBridgeConductanceWattsPerKelvin,
    double ExplicitPointBridgeConductanceWattsPerKelvin,
    double ThermalBridgeConductanceHeatingWattsPerKelvin,
    double ThermalBridgeConductanceCoolingWattsPerKelvin,
    double TotalTransmissionConductanceHeatingWattsPerKelvin,
    double TotalTransmissionConductanceCoolingWattsPerKelvin,
    double MeanThermalTransmittanceHeatingWattsPerSquareMetreKelvin,
    double MeanThermalTransmittanceCoolingWattsPerSquareMetreKelvin,
    IReadOnlyList<TransmissionElementContribution> Elements,
    IReadOnlyList<LinearThermalBridgeContribution> LinearThermalBridges,
    IReadOnlyList<PointThermalBridgeContribution> PointThermalBridges,
    IReadOnlyList<DetailedUnconditionedSpaceResult> DetailedUnconditionedSpaces,
    IReadOnlyList<BoundaryTransmissionResult> Boundaries,
    IReadOnlyList<ZoneTransmissionResult> Zones,
    CalculationTrace Trace);

/// <summary>Non-throwing calculation envelope for CLI, tests and future Grasshopper adapters.</summary>
public sealed record TransmissionConductanceCalculation(
    TransmissionConductanceResult? Result,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCalculated => Result is not null && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}

/// <summary>Normative transmission service contract independent of any user interface.</summary>
public interface ITransmissionConductanceCalculator
{
    TransmissionConductanceCalculation Calculate(
        PreparedEawProject preparedProject,
        BuildingGeometryResult geometry,
        TransmissionCalculationOptions? options = null);
}
