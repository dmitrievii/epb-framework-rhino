namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Actual single-generator, indirect-cylinder service rating P_TW,KN. The caller must supply
/// independent equipment evidence, not the combined nominal power or a validation result by inference.
/// SourceId records provenance; its physical truth is not established by this structural validator.</summary>
public sealed record H5056ActualDhwServiceRating(string GeneratorPhysicalId, string StoragePhysicalId,
    double Kilowatts, string SourceId)
{
    public H5056ActualDhwServiceRating Validate(H5056HeatingDhwDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!double.IsFinite(Kilowatts) || Kilowatts <= 0 || string.IsNullOrWhiteSpace(SourceId) ||
            string.IsNullOrWhiteSpace(GeneratorPhysicalId) || string.IsNullOrWhiteSpace(StoragePhysicalId))
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-001: finite positive declared P_TW,KN and physical source identifiers required.");
        if (definition.DhwTopology is not { GeneratorConnection: H5056DhwGeneratorConnection.SharedHeatingGenerator } topology ||
            topology.GeneratorPhysicalId != GeneratorPhysicalId ||
            topology.LossInput is not { SystemUnitCount: 1, StorageType: H5056DhwStorageType.IndirectPost1994, ProjectDeclaredAndValidated: true } ||
            topology.LossInput.LocalStorageUnitCount.HasValue || definition.StorageTopology.Count != 1 ||
            definition.StorageTopology[0] is not { ServiceRole: H5056StorageServiceRole.DomesticHotWater } cylinder ||
            cylinder.PhysicalStorageId != StoragePhysicalId || cylinder.VolumeLitres is not double volume ||
            !double.IsFinite(volume) || volume <= 0 || cylinder.LocationId != topology.LossInput.StorageLocation.ToString() ||
            topology.LossInput.StorageVolumeLitres != volume)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-002: one declared shared generator and explicitly identified indirect DHW cylinder required.");
        if (definition.NativeGeneratorIdentity is { } generator &&
            (generator.GeneratorId != GeneratorPhysicalId || generator.ZoneId != definition.ZoneId || !generator.ServesHeating || !generator.ServesDhw))
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-003: actual generator identity mismatch.");
        if (definition.Overrides?.NominalDhwPowerKilowatts is double other && other != Kilowatts)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-004: competing declared DHW power values.");
        if (definition.UseOibReferenceBoilerCoefficients)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-005: installed service rating cannot be applied to an independent reference generator.");
        return this;
    }

    public double ResolveForBoiler(H5056HeatingGenerationInput row, double combinedPower)
    {
        if (row.Route != H5056HeatingGenerationRoute.CombinedBoiler || !row.HasDhwStorage || row.SystemUnitCount != 1 ||
            !double.IsFinite(combinedPower) || combinedPower <= 0 || !double.IsFinite(Kilowatts) || Kilowatts <= 0 || Kilowatts > combinedPower)
            throw new InvalidOperationException("EAW-H5056-DHW-RATING-006: declared P_TW,KN must belong to a single resolved stored combined boiler and not exceed its nominal power.");
        return Kilowatts;
    }
}

/// <summary>Preserve the unallocatable loss instead of silently assigning both service shares,
/// discarding the loss, or inventing a shutdown schedule when Eq.(10) and Eq.(12) collide.</summary>
public sealed class H5056UnallocatedCombinedGenerationLossException : InvalidOperationException
{
    public double UnallocatedLossKilowattHours { get; }
    public int? Month { get; }
    public H5056UnallocatedCombinedGenerationLossException(double loss, string message, int? month = null) : base(message)
    { UnallocatedLossKilowattHours = loss; Month = month; }
}
