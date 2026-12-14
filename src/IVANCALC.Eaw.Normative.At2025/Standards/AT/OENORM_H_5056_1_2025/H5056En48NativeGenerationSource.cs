using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Explicit, audited hour-to-month EN15316-4-8 generation input to the
/// H5056 national engine. Never a second dispatch or an inferred tank allocation.</summary>
public sealed record H5056En48NativeGenerationSource(
    ZoneId ZoneId, string SystemId, string GeneratorId, H5056EnergyCarrier Fuel,
    MonthlyValues<EnergyKWh> DirectRoomHeat,
    MonthlyValues<EnergyKWh> FuelInput,
    MonthlyValues<EnergyKWh> IndependentGeneratorAuxiliary,
    string FrozenAuthoringReceipt, string HourlyCalculationReceipt)
{
    public const string Boundary = "EN15316-4-8:HOURLY_TO_H5056:HEATING_ONLY:2026-10-31";
    public H5056En48NativeGenerationSource Validate(H5056HeatingDhwDefinition definition,
        H5056ZonePreBalanceResult pre)
    {
        void Need(bool valid, string code)
        { if (!valid) throw new InvalidOperationException("EN48-6F4R2-"+code); }
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(pre);
        Need(ZoneId==definition.ZoneId && ZoneId==pre.ZoneId, "ZONE_OWNER");
        Need(!string.IsNullOrWhiteSpace(SystemId) && !string.IsNullOrWhiteSpace(GeneratorId) &&
            FrozenAuthoringReceipt.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
            HourlyCalculationReceipt.StartsWith("EN15316-4-8:HOURLY_VERIFIED:",StringComparison.Ordinal),
            "FROZEN_PROVENANCE");
        var identity=definition.NativeGeneratorIdentity;
        Need(identity is not null && identity.SystemId==SystemId && identity.GeneratorId==GeneratorId &&
            identity.ServesHeating && !identity.ServesDhw, "NATIVE_IDENTITY");
        Need(Fuel is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.HeatingOil or
            H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips,
            "FUEL_CARRIER");
        Need(identity!.Kind is H5056GeneratorKind.RoomHeater or H5056GeneratorKind.IndividualStove &&
            identity.Carrier==Fuel &&
            (definition.GeneratorClassification is null ||
                definition.GeneratorClassification.Fuel==Fuel &&
                definition.GeneratorClassification.GeneratorKind==identity.Kind),
            "GENERATOR_TYPE_AND_FUEL");
        Need(pre.UsefulDhwHeatDemandKilowattHours.AnnualSum<=1e-9,
            "MIXED_HEATING_DHW_FUEL_ALLOCATION_HOLD");
        ArgumentNullException.ThrowIfNull(DirectRoomHeat);
        ArgumentNullException.ThrowIfNull(FuelInput);
        ArgumentNullException.ThrowIfNull(IndependentGeneratorAuxiliary);
        for(var i=0;i<12;i++)
            Need(new[]{DirectRoomHeat[i],FuelInput[i],IndependentGeneratorAuxiliary[i]}
                .All(v=>double.IsFinite(v)&&v>=0), "FINITE_ENERGY");
        return this;
    }
}
