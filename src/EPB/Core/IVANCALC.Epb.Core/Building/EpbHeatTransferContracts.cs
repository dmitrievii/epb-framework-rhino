using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

/// <summary>Semantic class of an airflow quantity. Design/IAQ requirements are not actual building airflow.</summary>
public enum EpbAirflowQuantityKind
{
    ActualAirflow,
    DesignRequirement,
}

/// <summary>Country-neutral airflow handoff with explicit semantics and provenance.</summary>
public sealed record EpbAirflowRate(
    string Id,
    double FlowRateCubicMetresPerHour,
    EpbAirflowQuantityKind QuantityKind,
    EpbSourceReference Source)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Airflow id is required.", nameof(Id));
        if (!double.IsFinite(FlowRateCubicMetresPerHour) || FlowRateCubicMetresPerHour < 0.0)
            throw new ArgumentOutOfRangeException(nameof(FlowRateCubicMetresPerHour), FlowRateCubicMetresPerHour, "Airflow must be finite and >= 0 m³/h.");
    }
}
