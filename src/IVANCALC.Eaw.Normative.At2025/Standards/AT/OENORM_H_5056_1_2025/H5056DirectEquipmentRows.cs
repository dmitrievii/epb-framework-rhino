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
    public H5056DirectEquipmentRows RequireFamily(H5056HeatingDhwDefinition definition)
    {
        if (Family != definition.Preset || Defaults is null || Emission is null || GeneratorKind is null || Carrier is null || Services is null)
            throw new InvalidOperationException("REF9F: direct equipment owner/family or technology mismatch. Rematerialize older direct-row contracts.");
        return this;
    }
}
