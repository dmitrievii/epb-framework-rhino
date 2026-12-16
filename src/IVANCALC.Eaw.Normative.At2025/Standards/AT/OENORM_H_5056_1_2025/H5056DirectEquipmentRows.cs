namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Frozen actual equipment rows. Family is a temporary routing guard, not a row lookup.
/// Source admission is not established by this contract. No row fallback for an absent declared device.
/// </summary>
public sealed record H5056DirectEquipmentRows(H5056HeatingDhwPreset Family,
    H5056SystemDefaultSet Defaults, H5056HeatingGenerationInput? Generation,
    H5056HeatingEmissionInput Emission, H5056HeatingDistributionInput? Distribution,
    H5056DhwLossInput? Dhw, H5056AuxiliaryEnergyInput? Auxiliaries,
    H5056HeatingStorageInput? HeatingStorage)
{
    public H5056GeneratorKind? GeneratorKind { get; init; }
    public H5056EnergyCarrier? Carrier { get; init; }
    public H5056SystemFeature? Services { get; init; }
    /// <summary>Ordinary calculation may consume a lossless materialization
    /// of the already released source tables. This is input identity, not
    /// normative closure or acceptance of a comparison convention. A changed
    /// row or forged provenance requires a separate source qualification.</summary>
    public void RequireProductionSourceRows(H5056HeatingDhwDefinition definition)
    {
        RequireFamily(definition);
        var metadata=H5056HeatingDhwCatalog.Metadata(definition.Preset);
        H5056HeatingGenerationCatalog.TryResolve(definition.Preset,out var generation);
        H5056HeatingDistributionCatalog.TryResolve(definition.Preset,out var distribution);
        H5056DhwLossCatalog.TryResolve(definition.Preset,out var dhw);
        H5056AuxiliaryEnergyCatalog.TryResolve(definition.Preset,out var auxiliaries);
        H5056HeatingStorageCatalog.TryResolve(definition.Preset,null,out var storage);
        var released=new H5056DirectEquipmentRows(definition.Preset,H5056NormativeDefaults.Resolve(metadata),
            generation,H5056HeatingEmissionCatalog.Resolve(definition.Preset),distribution,dhw,auxiliaries,storage)
            {GeneratorKind=metadata.GeneratorKind,Carrier=metadata.EnergyCarrier,Services=metadata.Features};
        if(this!=released)
            throw new InvalidOperationException("REF9E: direct equipment rows differ from released source rows; require the existing nonstatutory execution contract or independent source qualification.");
    }

    public H5056DirectEquipmentRows RequireFamily(H5056HeatingDhwDefinition definition)
    {
        if (Family != definition.Preset || Defaults is null || Emission is null || GeneratorKind is null || Carrier is null || Services is null)
            throw new InvalidOperationException("REF9F: direct equipment owner/family or technology mismatch. Rematerialize older direct-row contracts.");
        return this;
    }
}
