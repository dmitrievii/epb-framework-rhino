using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>EN 15316-4-1:2017 Clause 5 route, selected at Zone Manager.
/// This is static source evidence, not an independent generator or numerical solver.</summary>
public enum EawEn15316Part4BoilerDataRoute
{
    DefaultValues,
    ProductValues,
    MeasuredValues
}

/// <summary>Frozen-eligible Zone Manager boiler input. Strings preserve the selected EN Table 5
/// classifications without guessing national Annex A categories. All IDs must be authored.</summary>
public sealed record EawEn15316Part4BoilerAuthoring(
    EawEn15316Part4BoilerDataRoute Route,
    string GeneratorFuelId,
    string GeneratorTypeId,
    string BurnerTypeId,
    string GenerationControlTypeId,
    string GenerationCircuitTypologyId,
    string ThermalLocationId,
    string EvidenceReference,
    bool AnnexBDefaultsExplicitlySelected,
    IReadOnlyList<string> GenerationOnlyAuxiliaryDeviceIds,
    IReadOnlyList<string> DistributionPumpDeviceIds,
    string Source)
{
    /// <summary>Optional, explicitly authored physical/normative loss data. Null means Stage6A.2 cannot execute.</summary>
    public EawEn15316Part4NumericalParameters? Numerical { get; init; }
}


/// <summary>Immutable, generator-ID-attached EN 15316-4-1 authoring contract. No runtime
/// defaults, generator lookups, duplicated fuel/heat/auxiliary postings or second plant.</summary>
public sealed record EawEn15316Part4FrozenBoiler(
    string GeneratorId,
    H5056GeneratorKind GeneratorKind,
    H5056EnergyCarrier Carrier,
    double RatedThermalPowerKilowatts,
    EawEn15316Part4BoilerDataRoute Route,
    string GeneratorFuelId,
    string GeneratorTypeId,
    string BurnerTypeId,
    string GenerationControlTypeId,
    string GenerationCircuitTypologyId,
    string ThermalLocationId,
    string EvidenceReference,
    bool AnnexBDefaultsExplicitlySelected,
    IReadOnlyList<string> GenerationOnlyAuxiliaryDeviceIds,
    IReadOnlyList<string> DistributionPumpDeviceIds,
    string AuthoringSource)
{
    public EawEn15316Part4NumericalParameters? Numerical { get; init; }
    public const string Standard = "EN 15316-4-1:2017";
    public const string Boundary = "GENERATION_BOILER_ONLY__EMITTER_FLOW_PUMPS_DISTRIBUTION__NO_EN4_NUMERICAL_POSTING";
}

/// <summary>EN15316-4-1 2017 Eqs (37)-(39), (55)-(57), (34), (49)-(53).
/// Corrected loss and auxiliary powers are explicit inputs resolved at Zone Manager, in kW.
/// No implicit Annex B selection, no runtime interpolation of equipment classes.</summary>
public sealed record EawEn15316Part4NumericalParameters(
    double IntermediateLoadFraction,
    double CorrectedLossPowerAtZeroKilowatts,
    double CorrectedLossPowerAtIntermediateKilowatts,
    double CorrectedLossPowerAtFullKilowatts,
    double AuxiliaryPowerAtZeroKilowatts,
    double AuxiliaryPowerAtIntermediateKilowatts,
    double AuxiliaryPowerAtFullKilowatts,
    double AuxiliaryToMediumFraction,
    double AuxiliaryToConditionedRoomFraction,
    double ThermalLossRecoverableToConditionedRoomFraction,
    string FiringOperationMode,
    string SourceReference)
{
    /// <summary>Frozen Zone Manager operating schedule. Not inferred from the hourly heat demand.</summary>
    public IReadOnlyList<EawEn15316Part4BoilerOperationHour> OperationHours { get; init; } =
        Array.Empty<EawEn15316Part4BoilerOperationHour>();
    /// <summary>Measured/product/nationally-authorized OFF state; null disallows cycling or standby calculation.</summary>
    public EawEn15316Part4BoilerOffState? OffState { get; init; }
}

/// <summary>Explicit OFF state: thermal loss, electrical draw and fate of OFF electricity.
/// OFF heat comes from boiler internal storage (or standby auxiliary), never invented fuel.</summary>
public sealed record EawEn15316Part4BoilerOffState(
    double ThermalLossPowerKilowatts,
    double AuxiliaryElectricPowerKilowatts,
    double AuxiliaryHeatToMediumFraction,
    double AuxiliaryHeatToConditionedRoomFraction,
    double ThermalLossRecoverableToConditionedRoomFraction,
    string SourceReference);

/// <summary>One committed clock interval. Storage energies at boundaries refer to the same
/// physical boiler, NOT a distribution tank. No default for the ON/OFF controller.</summary>
public sealed record EawEn15316Part4BoilerOperationHour(
    int HourIndex,
    double BurnerOnHours,
    double BurnerOffHours,
    double StoredHeatAtStartKilowattHours,
    double StoredHeatAtEndKilowattHours,
    string SourceReference);


/// <summary>Zone Manager-exclusive assertion that ONE native H5050 carrier row equals ONE
/// generator fuel or generation auxiliary component. It does not authorize reposting.</summary>
public sealed record EawEn15316Part4NationalRowBinding(
    string ScenarioId,string SystemId,string GeneratorId,string Kind,
    string CarrierRowPath,string NormativeSourceId,string Source)
{
    public void Validate()
    {
        if(new[]{ScenarioId,SystemId,GeneratorId,CarrierRowPath,NormativeSourceId,Source}
               .Any(string.IsNullOrWhiteSpace) ||
           Kind is not ("GENERATOR_FUEL" or "GENERATOR_AUXILIARY") ||
           !Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) ||
           NormativeSourceId!=$"GENERATOR:{SystemId}/{GeneratorId}:{Kind}")
            throw new InvalidOperationException("EN4-6A3-115: native mapping must be explicit frozen Zone Manager provenance");
    }
}
