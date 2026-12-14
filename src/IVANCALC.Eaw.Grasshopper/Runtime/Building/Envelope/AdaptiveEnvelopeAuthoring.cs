using IVANCALC.Epb.Iso52016Part3;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage-E product-facing authoring contract. It deliberately separates a physical product identity
/// from the low-level Annex-C reference-state mapping retained in Advanced/validation components.
/// </summary>
public sealed record AdaptiveProductDefinition(
    string ElementId,
    string ProductId,
    string ElementFamily,
    Iso52016Part3AdaptiveElementModel ElementModel,
    object? PhysicalStateSource,
    string Provenance)
{
    public bool HasExecutableStateSource => PhysicalStateSource is not null;

    public object ResolveExecutableStateSource()
    {
        if(PhysicalStateSource is null)
            throw new InvalidOperationException("Adaptive Product has no executable Physical States. Supply a source-backed product-state catalog or use the Advanced state-catalog override; Stage E does not invent U/g/tau-v or reference-state mappings.");

        object result = (ElementModel, PhysicalStateSource) switch
        {
            (Iso52016Part3AdaptiveElementModel.Simplified, Iso52016Part3AdaptiveStateCatalog c) => c,
            (Iso52016Part3AdaptiveElementModel.Simplified, Iso52016Part3AutomatedProductStateCatalogResult { SimplifiedCatalog: not null } r) => r.SimplifiedCatalog!,
            (Iso52016Part3AdaptiveElementModel.Detailed, Iso52016Part3DetailedAdaptiveStateCatalog c) => c,
            (Iso52016Part3AdaptiveElementModel.Detailed, Iso52016Part3AutomatedProductStateCatalogResult { DetailedCatalog: not null } r) => r.DetailedCatalog!,
            _ => throw new ArgumentException($"Physical States type '{PhysicalStateSource.GetType().Name}' is incompatible with Element Model {ElementModel}.")
        };

        var elementIds = result switch
        {
            Iso52016Part3AdaptiveStateCatalog c => c.ElementIds,
            Iso52016Part3DetailedAdaptiveStateCatalog c => c.ElementIds,
            _ => Array.Empty<string>()
        };
        if(!elementIds.Contains(ElementId, StringComparer.Ordinal))
            throw new InvalidOperationException($"Physical States do not contain adaptive element '{ElementId}'.");
        return result;
    }

    public void Validate()
    {
        if(string.IsNullOrWhiteSpace(ElementId) || string.IsNullOrWhiteSpace(ProductId) || string.IsNullOrWhiteSpace(Provenance))
            throw new ArgumentException("Adaptive Product requires Element Id, Product Id and provenance.");
        _ = Iso52016Part3AdaptiveScenarioResolver.CanonicalFamily(ElementFamily);
        if(PhysicalStateSource is not null) _ = ResolveExecutableStateSource();
    }
}
