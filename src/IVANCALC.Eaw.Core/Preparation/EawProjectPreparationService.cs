using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Validation;

namespace IVANCALC.Eaw.Core.Preparation;

public sealed record PreparedEawProject(EawProject Project, ValidationResult Validation)
{
    public bool IsReadyForCalculation => Validation.IsValid;
}

/// <summary>Single public entry point for normalization followed by deterministic input validation.</summary>
public static class EawProjectPreparationService
{
    public static PreparedEawProject Prepare(EawProject project, EawProjectValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        var normalized = EawProjectNormalizer.Normalize(project);
        var validation = EawProjectValidator.Validate(normalized, options);
        return new PreparedEawProject(normalized, validation);
    }
}
