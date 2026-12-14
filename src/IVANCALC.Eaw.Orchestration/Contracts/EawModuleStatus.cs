namespace IVANCALC.Eaw.Orchestration;

public enum EawNormativeModule
{
    B8110BuildingDemand,
    H5059Lighting,
    H5056HeatingAndDhw,
    H5057Rlt,
    H5058Cooling,
    H5050FinalEnergy,
}

public enum EawModuleExecutionState
{
    NotIntegrated,
    Pending,
    Partial,
    Completed,
    Failed,
}

public enum EawOrchestrationPhase
{
    H5059LightingPreBalance,
    H5056DhwPreBalance,
    H5057RltPreBalance,
    B8110BuildingDemand,
    H5057RltPostBalance,
    H5056HeatingAndDhwSystems,
    H5058CoolingSystems,
    H5050FinalAggregation,
}

public sealed record EawModuleStatus(
    EawNormativeModule Module,
    EawModuleExecutionState State,
    string Detail);

/// <summary>
/// Fixed topological execution order for the OIB RL6:2025 energy graph. B 8110, H 5059, H 5056 and the internal H 5050 carrier aggregation execute in the current graph. H 5057/H 5058 remain typed upstream slots, never public transport components.
/// </summary>
public static class EawOrchestrationPlan
{
    public static IReadOnlyList<EawOrchestrationPhase> OrderedPhases { get; } = new[]
    {
        EawOrchestrationPhase.H5059LightingPreBalance,
        EawOrchestrationPhase.H5056DhwPreBalance,
        EawOrchestrationPhase.H5057RltPreBalance,
        EawOrchestrationPhase.B8110BuildingDemand,
        EawOrchestrationPhase.H5057RltPostBalance,
        EawOrchestrationPhase.H5056HeatingAndDhwSystems,
        EawOrchestrationPhase.H5058CoolingSystems,
        EawOrchestrationPhase.H5050FinalAggregation,
    };
}
