using IVANCALC.Eaw.Normative.At2025.H5056_1;

// The validation equipment tables specify both unit count and mean unit area.
// This context is local to the validation fixture, not a change to building occupancy,
// and must never be inferred from generic equipment multiplicity.
internal static class H5056FixtureEquipment
{
    internal static H5056HeatingDhwDefinition Materialize(H5056HeatingDhwDefinition definition, bool legacyGasCount = false)
    {
        var table = definition.Preset switch
        {
            H5056HeatingDhwPreset.MfhGasCombinationPost1994 when !legacyGasCount => 15,
            H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler => 14,
            H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler => 16,
            H5056HeatingDhwPreset.MfhDistrictHeatingTertiary => 17,
            H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe => 18,
            _ => 0
        };
        if (table == 0) return definition;
        return definition with { DwellingUnitContext = new H5056DwellingUnitContext(36),
            SourceId = definition.SourceId + $"; H5056-2:2025 Table {table} WW/RH 36 equipment units, 81.79 m2/unit; validation mean-unit context" };
    }
}
