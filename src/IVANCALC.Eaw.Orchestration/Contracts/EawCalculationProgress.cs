namespace IVANCALC.Eaw.Orchestration;

/// <summary>Progress notification emitted by the complete AT2025 calculation orchestration.</summary>
public sealed record EawCalculationProgress(
    string Stage,
    int CompletedStages,
    int TotalStages,
    double Fraction)
{
    public static EawCalculationProgress Create(string stage, int completedStages, int totalStages) =>
        new(stage, completedStages, totalStages, totalStages <= 0 ? 0.0 : Math.Clamp((double)completedStages / totalStages, 0.0, 1.0));
}
