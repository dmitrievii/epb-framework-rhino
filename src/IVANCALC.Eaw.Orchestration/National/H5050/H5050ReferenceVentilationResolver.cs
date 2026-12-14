using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Orchestration compatibility wrapper around the normative H 5050 Eq.(9) state transform.</summary>
internal static class H5050ReferenceVentilationResolver
{
    public const string InterpretationId = H5050ReferenceVentilationConventions.InterpretationId;

    public static VentilationConductanceResult Resolve(
        VentilationConductanceResult fallback,
        EawProject project,
        IUsageProfileService profiles) =>
        H5050ReferenceVentilationCalculator.Resolve(fallback, project, profiles);
}
