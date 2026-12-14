namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Independent installed heating service rating for one combined gas boiler with
/// one indirect DHW cylinder and no heating buffer. No inversion of Eq.103 or validation target.
/// SourceId is declared provenance, not proof of the underlying equipment evidence.</summary>
public sealed record H5056ActualHeatingServiceRating(string GeneratorPhysicalId, double Kilowatts, string SourceId)
{
    public H5056ActualHeatingServiceRating Validate(H5056HeatingDhwDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!double.IsFinite(Kilowatts) || Kilowatts <= 0 || string.IsNullOrWhiteSpace(SourceId) || string.IsNullOrWhiteSpace(GeneratorPhysicalId))
            throw new InvalidOperationException("EAW-H5056-RH-RATING-001: positive finite service rating and evidence required.");
        if (definition.GeneratorClassification is not { IndependentProductionGenerator: true, Fuel: H5056EnergyCarrier.NaturalGas, NominalPowerKilowatts: double combined, BoilerInstallation: not null } generator ||
            generator.GeneratorKind is not (H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler) || !double.IsFinite(combined) || combined <= 0 || Kilowatts > combined ||
            definition.NativeGeneratorIdentity is not { ServesHeating: true, ServesDhw: true } owner || owner.GeneratorId != GeneratorPhysicalId || owner.ZoneId != definition.ZoneId || owner.Carrier != H5056EnergyCarrier.NaturalGas || owner.Kind != generator.GeneratorKind ||
            definition.DhwTopology is not { GeneratorConnection: H5056DhwGeneratorConnection.SharedHeatingGenerator, LossInput: { SystemUnitCount: 1, StorageType: H5056DhwStorageType.IndirectPost1994, LocalStorageUnitCount: null } } topology || topology.GeneratorPhysicalId != GeneratorPhysicalId ||
            definition.StorageTopology.Count != 1 || definition.StorageTopology[0].ServiceRole != H5056StorageServiceRole.DomesticHotWater || definition.HeatingStorageAuthoring is not null ||
            definition.HeatingDistributionAuthoring is null || definition.UseOibReferenceBoilerCoefficients || definition.AnnexCProjectPlant is not null || definition.PhysicalHeatPumpServices is not null ||
            (definition.Overrides?.NominalHeatingPowerKilowatts is double other && other != combined))
            throw new InvalidOperationException("EAW-H5056-RH-RATING-002: independently owned single combined gas boiler, indirect DHW cylinder, hydronic circuit and consistent installed capacity required.");
        return this;
    }

    internal double Resolve(H5056HeatingGenerationInput? row, double combinedPower, int units, bool hydronic)
    {
        if (row is not { Route: H5056HeatingGenerationRoute.CombinedBoiler, Fuel: H5056BoilerFuel.Gas, HasDhwStorage: true } || units != 1 || !hydronic || !double.IsFinite(combinedPower) || combinedPower <= 0 || Kilowatts > combinedPower)
            throw new InvalidOperationException("EAW-H5056-RH-RATING-003: actual rating conflicts with resolved generation/auxiliary topology.");
        return Kilowatts;
    }
}
