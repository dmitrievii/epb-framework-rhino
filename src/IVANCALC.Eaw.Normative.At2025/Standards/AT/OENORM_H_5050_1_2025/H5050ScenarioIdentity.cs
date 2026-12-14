using IVANCALC.Eaw.Core.Calculation;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>Explicit state decomposition for the legacy six H 5050 scenario identities.</summary>
public static class H5050ScenarioIdentity
{
    public static At2025CalculationStateIdentity Describe(H5050ScenarioKind scenario) => scenario switch
    {
        H5050ScenarioKind.RealReferenceClimate => new("REAL_RK", At2025ClimateState.ReferenceClimate, At2025TransmissionState.Real, At2025VentilationState.Real, At2025GainState.Real, true, null),
        H5050ScenarioKind.ReferenceVentilationReferenceClimate => new("REFVENT_RK", At2025ClimateState.ReferenceClimate, At2025TransmissionState.Real, At2025VentilationState.Reference, At2025GainState.Reference, false, "AT25-H50-001"),
        H5050ScenarioKind.AllowableReferenceClimate => new("ALLOWABLE_RK", At2025ClimateState.ReferenceClimate, At2025TransmissionState.Allowable, At2025VentilationState.Reference, At2025GainState.Allowable, false, "AT25-H50-002"),
        H5050ScenarioKind.RealSiteClimate => new("REAL_SK", At2025ClimateState.SiteClimate, At2025TransmissionState.Real, At2025VentilationState.Real, At2025GainState.Real, true, null),
        H5050ScenarioKind.ReferenceVentilationSiteClimate => new("REFVENT_SK", At2025ClimateState.SiteClimate, At2025TransmissionState.Real, At2025VentilationState.Reference, At2025GainState.Reference, false, "AT25-H50-001"),
        H5050ScenarioKind.AllowableSiteClimate => new("ALLOWABLE_SK", At2025ClimateState.SiteClimate, At2025TransmissionState.Allowable, At2025VentilationState.Reference, At2025GainState.Allowable, false, "AT25-H50-002"),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown H 5050 scenario state.")
    };
}
