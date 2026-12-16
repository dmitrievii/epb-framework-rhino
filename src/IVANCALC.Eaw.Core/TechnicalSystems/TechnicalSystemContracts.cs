using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>
/// Provider-neutral technical-building-system services.  Flags are used because one physical
/// plant/generator/circuit may serve more than one service.
/// </summary>
[Flags]
public enum EawTechnicalService
{
    None = 0,
    SpaceHeating = 1 << 0,
    SpaceCooling = 1 << 1,
    DomesticHotWater = 1 << 2,
    Ventilation = 1 << 3,
    AirHeating = 1 << 4,
    AirCooling = 1 << 5,
    Humidification = 1 << 6,
    ElectricityProduction = 1 << 7,
    StorageCharging = 1 << 8,
}

public enum EawEnergyDomain
{
    Thermal,
    Electrical,
    Fuel,
    EnvironmentalThermal,
    DistrictThermal,
    Other,
}

public enum EawEnergyPortDirection { Input, Output }

public enum EawEnergyPortRole
{
    Unspecified,
    UsefulService,
    SourceEnergy,
    DrivingEnergy,
    AuxiliaryEnergy,
    StorageCharge,
    StorageDischarge,
    RecoveredEnergy,
    RejectedEnergy,
    Export,
}

public enum EawTransferMedium
{
    Unspecified,
    Water,
    Air,
    Refrigerant,
    Steam,
    Electricity,
    Fuel,
    DistrictFluid,
    DirectLocal,
    Other,
}

public enum EawThermalQualityClass
{
    Unspecified,
    LowTemperature,
    HighTemperature,
    ChilledLowTemperature,
    ChilledHighTemperature,
    DomesticHotWater,
    AirSide,
    Other,
}

public enum EawEmissionSupplyMode
{
    Circuit,
    DirectLocal,
    AirSystem,
    RefrigerantCircuit,
    Other,
}

public enum EawEmissionAllocationMode
{
    Unspecified,
    FullService,
    Fraction,
    Priority,
    Parallel,
}

public enum EawDispatchMode
{
    Unspecified,
    SingleGenerator,
    AlternatePriority,
    ParallelProportionalCapacity,
    ParallelDeclaredShare,
    BivalentAlternative,
    BivalentParallel,
    Other,
}

public enum EawDispatchConstraintKind
{
    Unspecified,
    OutdoorTemperatureMinimum,
    OutdoorTemperatureMaximum,
    BalancePointTemperature,
    MinimumLoadFraction,
    MaximumLoadFraction,
    AvailabilitySignal,
    Other,
}

/// <summary>
/// A typed physical energy interface. CarrierId deliberately remains an extensible stable ID so
/// later EPB/national carrier catalogues can be layered on without changing this contract.
/// </summary>
public sealed record EawEnergyPort(
    string Id,
    string OwnerId,
    EawEnergyPortDirection Direction,
    EawEnergyDomain Domain,
    EawEnergyPortRole Role,
    EawTechnicalService Services,
    EawTransferMedium Medium,
    string? CarrierId = null,
    EawThermalQualityClass ThermalQuality = EawThermalQualityClass.Unspecified,
    string SourceId = "")
{
    public EawEnergyPort Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Energy port ID is required.", nameof(Id));
        if (string.IsNullOrWhiteSpace(OwnerId)) throw new ArgumentException("Energy port owner ID is required.", nameof(OwnerId));
        if (Services == EawTechnicalService.None && Role == EawEnergyPortRole.UsefulService)
            throw new InvalidOperationException($"Useful-service port '{Id}' must declare at least one service.");
        return this;
    }
}

/// <summary>Installed service terminal/emission system, including domestic hot water draw-off. Zone ownership is represented by a separate assignment; DHW does not imply space conditioning.</summary>
public sealed record EawEmissionSystem(
    string Id,
    string TechnologyId,
    EawTechnicalService Services,
    EawEmissionSupplyMode SupplyMode,
    IReadOnlyList<EawEnergyPort> Ports,
    string SourceId,
    string SourceNote = "")
{
    public EawEmissionSystem Validate()
    {
        EawTechnicalSystemValidator.ValidateIdentity(Id, TechnologyId, SourceId, "emission");
        if ((Services & (EawTechnicalService.SpaceHeating | EawTechnicalService.SpaceCooling | EawTechnicalService.AirHeating | EawTechnicalService.AirCooling | EawTechnicalService.DomesticHotWater)) == 0)
            throw new InvalidOperationException($"Emission '{Id}' does not expose a supported terminal service.");
        EawTechnicalSystemValidator.ValidateOwnedPorts(Id, Ports);
        return this;
    }


}

/// <summary>Explicit ID-based terminal assignment. Generator presence never determines conditioning state.</summary>
public sealed record EawZoneEmissionAssignment(
    ZoneId ZoneId,
    string EmissionId,
    EawTechnicalService Service,
    EawEmissionAllocationMode AllocationMode,
    double? LoadFraction,
    int? Priority,
    string SourceId)
{
    public EawZoneEmissionAssignment Validate()
    {
        if (string.IsNullOrWhiteSpace(ZoneId.Value)) throw new ArgumentException("Zone ID is required.", nameof(ZoneId));
        if (string.IsNullOrWhiteSpace(EmissionId)) throw new ArgumentException("Emission ID is required.", nameof(EmissionId));
        if (Service is not (EawTechnicalService.SpaceHeating or EawTechnicalService.SpaceCooling or EawTechnicalService.AirHeating or EawTechnicalService.AirCooling or EawTechnicalService.DomesticHotWater))
            throw new InvalidOperationException("Zone emission assignments must bind one supported terminal service (space conditioning or DHW).");
        if (LoadFraction.HasValue && (!double.IsFinite(LoadFraction.Value) || LoadFraction.Value < 0.0 || LoadFraction.Value > 1.0))
            throw new ArgumentOutOfRangeException(nameof(LoadFraction));
        if (AllocationMode == EawEmissionAllocationMode.Fraction && !LoadFraction.HasValue)
            throw new InvalidOperationException("Fractional emission allocation requires LoadFraction.");
        if (AllocationMode == EawEmissionAllocationMode.Priority && !Priority.HasValue)
            throw new InvalidOperationException("Priority emission allocation requires Priority.");
        if (string.IsNullOrWhiteSpace(SourceId)) throw new ArgumentException("Assignment source ID is required.", nameof(SourceId));
        return this;
    }
}

/// <summary>
/// Physical service/distribution circuit. Detailed hydronic/air/refrigerant submodels are attached by
/// stable reference IDs; this contract does not encode any normative calculation order.
/// </summary>
public sealed record EawDistributionCircuit(
    string Id,
    string TechnologyId,
    EawTechnicalService Services,
    EawTransferMedium Medium,
    IReadOnlyList<EawEnergyPort> Ports,
    double? DesignSupplyTemperatureCelsius,
    double? DesignReturnTemperatureCelsius,
    EawThermalQualityClass ThermalQuality,
    string? DetailedModelId,
    string? ScopeReferenceId,
    string SourceId,
    string SourceNote = "")
{
    public EawDistributionCircuit Validate()
    {
        EawTechnicalSystemValidator.ValidateIdentity(Id, TechnologyId, SourceId, "circuit");
        EawTechnicalSystemValidator.ValidateOwnedPorts(Id, Ports);
        if (DesignSupplyTemperatureCelsius.HasValue && !double.IsFinite(DesignSupplyTemperatureCelsius.Value))
            throw new ArgumentOutOfRangeException(nameof(DesignSupplyTemperatureCelsius));
        if (DesignReturnTemperatureCelsius.HasValue && !double.IsFinite(DesignReturnTemperatureCelsius.Value))
            throw new ArgumentOutOfRangeException(nameof(DesignReturnTemperatureCelsius));
        return this;
    }
}

public sealed record EawGeneratorCapability(
    EawTechnicalService Services,
    string OutputPortId,
    double? NominalOutputKilowatts = null,
    double? MinimumSupplyTemperatureCelsius = null,
    double? MaximumSupplyTemperatureCelsius = null)
{
    public EawGeneratorCapability Validate()
    {
        if (Services == EawTechnicalService.None) throw new InvalidOperationException("Generator capability requires a service.");
        if (string.IsNullOrWhiteSpace(OutputPortId)) throw new ArgumentException("Generator capability output port is required.", nameof(OutputPortId));
        if (NominalOutputKilowatts.HasValue && (!double.IsFinite(NominalOutputKilowatts.Value) || NominalOutputKilowatts.Value < 0.0))
            throw new ArgumentOutOfRangeException(nameof(NominalOutputKilowatts));
        return this;
    }
}

/// <summary>Physical energy converter/source device. Technology-specific evidence is layered later.</summary>
public sealed record EawGeneratorUnit(
    string Id,
    string TechnologyId,
    EawTechnicalService Services,
    IReadOnlyList<EawEnergyPort> Ports,
    IReadOnlyList<EawGeneratorCapability> Capabilities,
    string SourceId,
    string SourceNote = "")
{
    /// <summary>Homogeneous group represented by this node. Null for individual devices.
    /// This count is never a virtual dwelling weight or an interval capacity multiplier.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EquipmentMultiplicity {get;init;}

    public EawGeneratorUnit Validate()
    {
        if(EquipmentMultiplicity is <=1)throw new InvalidOperationException("A grouped equipment node requires more than one unit.");
        EawTechnicalSystemValidator.ValidateIdentity(Id, TechnologyId, SourceId, "generator");
        EawTechnicalSystemValidator.ValidateOwnedPorts(Id, Ports);
        foreach (var capability in Capabilities) capability.Validate();
        var outputIds = Ports.Where(x => x.Direction == EawEnergyPortDirection.Output).Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var capability in Capabilities)
            if (!outputIds.Contains(capability.OutputPortId))
                throw new InvalidOperationException($"Generator '{Id}' capability references non-output port '{capability.OutputPortId}'.");
        return this;
    }
}

/// <summary>Storage is present in the graph from the bootstrap phase so later EN 15316-5 does not change topology.</summary>
public sealed record EawStorageUnit(
    string Id,
    string TechnologyId,
    EawTechnicalService Services,
    IReadOnlyList<EawEnergyPort> Ports,
    double? VolumeLitres,
    string SourceId,
    string SourceNote = "")
{
    /// <summary>Homogeneous group represented by this node. Null for individual devices.
    /// This count is never a virtual dwelling weight or an interval capacity multiplier.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EquipmentMultiplicity {get;init;}

    public EawStorageUnit Validate()
    {
        if(EquipmentMultiplicity is <=1)throw new InvalidOperationException("A grouped equipment node requires more than one unit.");
        EawTechnicalSystemValidator.ValidateIdentity(Id, TechnologyId, SourceId, "storage");
        EawTechnicalSystemValidator.ValidateOwnedPorts(Id, Ports);
        if (VolumeLitres.HasValue && (!double.IsFinite(VolumeLitres.Value) || VolumeLitres.Value <= 0.0))
            throw new ArgumentOutOfRangeException(nameof(VolumeLitres));
        return this;
    }
}

/// <summary>Physical assembly / plant boundary. A plant is not itself an energy converter.</summary>
public sealed record EawPlant(
    string Id,
    string TechnologyId,
    EawTechnicalService Services,
    IReadOnlyList<string> GeneratorUnitIds,
    IReadOnlyList<string> StorageUnitIds,
    IReadOnlyList<string> CircuitIds,
    string? DispatchPolicyId,
    string SourceId,
    string SourceNote = "")
{
    public EawPlant Validate()
    {
        EawTechnicalSystemValidator.ValidateIdentity(Id, TechnologyId, SourceId, "plant");
        return this;
    }
}

public sealed record EawSystemConnection(
    string Id,
    string FromPortId,
    string ToPortId,
    EawTechnicalService Services,
    string SourceId,
    string SourceNote = "")
{
    public EawSystemConnection Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Connection ID is required.", nameof(Id));
        if (string.IsNullOrWhiteSpace(FromPortId) || string.IsNullOrWhiteSpace(ToPortId))
            throw new ArgumentException("Connection requires source and target ports.");
        if (string.Equals(FromPortId, ToPortId, StringComparison.Ordinal))
            throw new InvalidOperationException($"Connection '{Id}' cannot connect a port to itself.");
        if (string.IsNullOrWhiteSpace(SourceId)) throw new ArgumentException("Connection source ID is required.", nameof(SourceId));
        return this;
    }
}

public sealed record EawDispatchServicePriority(EawTechnicalService Service, int Priority);
public sealed record EawGeneratorDispatchPriority(string GeneratorUnitId, EawTechnicalService Services, int Priority, double? DeclaredShare = null);
public sealed record EawDispatchConstraint(EawDispatchConstraintKind Kind, double? Value, string? Unit, string SourceId, string Note = "")
{
    /// <summary>Null preserves plant-wide control on existing declarations.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EawTechnicalService? AppliesToServices {get;init;}
}

/// <summary>Control/dispatch policy is deliberately separated from physical connections.</summary>
public sealed record EawDispatchPolicy(
    string Id,
    EawDispatchMode Mode,
    IReadOnlyList<EawDispatchServicePriority> ServicePriorities,
    IReadOnlyList<EawGeneratorDispatchPriority> GeneratorPriorities,
    IReadOnlyList<EawDispatchConstraint> Constraints,
    string SourceId,
    string SourceNote = "")
{
    public EawDispatchPolicy Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Dispatch policy ID is required.", nameof(Id));
        if (string.IsNullOrWhiteSpace(SourceId)) throw new ArgumentException("Dispatch source ID is required.", nameof(SourceId));
        foreach(var constraint in Constraints)
            if(constraint.AppliesToServices is {} scope)
            {
                var services=GeneratorPriorities.Aggregate(EawTechnicalService.None,(mask,row)=>mask|row.Services);
                if(scope==EawTechnicalService.None||(scope & services)!=scope)
                    throw new InvalidOperationException($"Dispatch '{Id}' has a constraint outside its declared services.");
            }
        foreach (var item in GeneratorPriorities)
        {
            if (string.IsNullOrWhiteSpace(item.GeneratorUnitId)) throw new InvalidOperationException($"Dispatch '{Id}' contains an empty generator ID.");
            if (item.DeclaredShare.HasValue && (!double.IsFinite(item.DeclaredShare.Value) || item.DeclaredShare.Value < 0.0 || item.DeclaredShare.Value > 1.0))
                throw new InvalidOperationException($"Dispatch '{Id}' has an invalid declared generator share.");
        }
        return this;
    }
}

/// <summary>
/// Canonical physical technical-system graph. Normative solvers/materializers consume this model through
/// adapters; no calculation sequence or standard-specific equation identity is encoded here.
/// </summary>
public sealed record EawTechnicalSystemModel(
    string SchemaVersion,
    IReadOnlyList<EawEmissionSystem> Emissions,
    IReadOnlyList<EawZoneEmissionAssignment> ZoneEmissionAssignments,
    IReadOnlyList<EawDistributionCircuit> Circuits,
    IReadOnlyList<EawGeneratorUnit> GeneratorUnits,
    IReadOnlyList<EawStorageUnit> StorageUnits,
    IReadOnlyList<EawPlant> Plants,
    IReadOnlyList<EawSystemConnection> Connections,
    IReadOnlyList<EawDispatchPolicy> DispatchPolicies,
    string SourceId)
{
    public bool IsHeated(ZoneId zoneId) => ZoneEmissionAssignments.Any(x => x.ZoneId == zoneId && x.Service is EawTechnicalService.SpaceHeating or EawTechnicalService.AirHeating);
    public bool IsCooled(ZoneId zoneId) => ZoneEmissionAssignments.Any(x => x.ZoneId == zoneId && x.Service is EawTechnicalService.SpaceCooling or EawTechnicalService.AirCooling);
}
