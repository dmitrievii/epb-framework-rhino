namespace IVANCALC.Eaw.Core.Validation;

/// <summary>
/// Explicit policy for checks that depend on project-authoring strictness rather than a physical
/// equation. Default values are suitable for validation fixtures and prepared university inputs.
/// </summary>
public sealed record EawProjectValidationOptions(
    double AggregateRelativeTolerance = 0.005,
    double AggregateAreaAbsoluteToleranceSquareMetres = 0.05,
    double AggregateVolumeAbsoluteToleranceCubicMetres = 0.05,
    bool TreatEnvelopeAreaMismatchAsError = false,
    bool TreatAirTightnessVolumeMismatchAsError = true,
    bool RequireEveryZoneToHaveAirTightnessDefinition = true,
    bool RequireEveryZoneToHaveVentilationDefinition = true,
    bool AllowNonResidentialMechanicalAirflowToBeResolvedByH5057 = false,
    bool RequireProvenanceForMeasuredValues = true,
    bool RequireProvenanceForAllPreparedValues = false)
{
    public static EawProjectValidationOptions Strict { get; } = new(
        TreatEnvelopeAreaMismatchAsError: true,
        RequireProvenanceForAllPreparedValues: true);
}
