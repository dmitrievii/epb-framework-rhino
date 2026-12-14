using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Core.Validation;

/// <summary>
/// Deterministic orchestration of structural, referential, physical-range and aggregate-closure
/// checks. Validation never modifies the supplied project and never executes B 8110 equations.
/// </summary>
public static class EawProjectValidator
{
    public static ValidationResult Validate(EawProject project, EawProjectValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var context = new ProjectValidationContext(project, options ?? new EawProjectValidationOptions());
        ProjectRootValidationRules.Evaluate(context);
        LocationAndZoneValidationRules.Evaluate(context);
        GeometryReferenceAreaValidationRules.Evaluate(context);
        EnvelopeValidationRules.Evaluate(context);
        AirAndVentilationValidationRules.Evaluate(context);
        ExternalTransferValidationRules.Evaluate(context);
        return new ValidationResult(context.Diagnostics);
    }
}
