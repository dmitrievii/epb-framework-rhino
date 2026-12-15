namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Shared national equipment resolution. No new equipment registry, runtime assumption or posting.</summary>
public static class H5056ResolvedHeatingEquipment
{
    private static H5056DirectEquipmentRows? Direct(H5056HeatingDhwDefinition d) => d.DirectEquipmentRows?.RequireFamily(d);
    // Technology and carrier properties are resolved from the same authoritative
    // physical rows as the numerical equipment data. Catalog metadata supplies
    // defaults only when the imported definition has no direct-row owner.
    public static H5056GeneratorKind GeneratorKind(H5056HeatingDhwDefinition d) =>
        Direct(d)?.GeneratorKind ?? H5056HeatingDhwCatalog.Metadata(d.Preset).GeneratorKind;
    public static H5056EnergyCarrier Carrier(H5056HeatingDhwDefinition d) =>
        Direct(d)?.Carrier ?? H5056HeatingDhwCatalog.Metadata(d.Preset).EnergyCarrier;
    public static H5056SystemFeature Services(H5056HeatingDhwDefinition d) =>
        Direct(d)?.Services ?? H5056HeatingDhwCatalog.Metadata(d.Preset).Features;

    // Source profile distinguishes the qualified office secondary-exchanger
    // convention from the residential exchanger, not an arbitrary template ID.
    // The full service/ownership applicability guards remain with its callers.
    public static bool IsOfficeSecondaryExchanger(H5056HeatingDhwDefinition d) =>
        H5056HeatingDhwCatalog.Metadata(d.Preset).IntendedUsageProfileId.Value=="OFFICE" &&
        GeneratorKind(d)==H5056GeneratorKind.DistrictHeating &&
        Carrier(d)==H5056EnergyCarrier.DistrictHeat &&
        TryGeneration(d,out var g) &&
        g is {Route:H5056HeatingGenerationRoute.CombinedDistrictSecondary,HasDhwStorage:false,SystemUnitCount:1};

    public static bool IsHydrogenFuelCell(H5056HeatingDhwDefinition d) =>
        GeneratorKind(d)==H5056GeneratorKind.FuelCell &&
        Carrier(d)==H5056EnergyCarrier.Hydrogen;

    public static H5056SystemDefaultSet Defaults(H5056HeatingDhwDefinition d, H5056PresetMetadata metadata) =>
        Direct(d)?.Defaults ?? H5056NormativeDefaults.Resolve(metadata);
    public static bool TryGeneration(H5056HeatingDhwDefinition d,out H5056HeatingGenerationInput row)
    {
        if(Direct(d) is not {} rows)return H5056HeatingGenerationCatalog.TryResolve(d.Preset,out row);
        row=rows.Generation!;return row is not null;
    }
    public static H5056HeatingGenerationInput Generation(H5056HeatingDhwDefinition d) =>
        TryGeneration(d,out var row)?row:throw new InvalidOperationException("REF9E: no generation row for installed service.");
    public static bool TryDistribution(H5056HeatingDhwDefinition d,out H5056HeatingDistributionInput row)
    {
        if(Direct(d) is not {} rows)return H5056HeatingDistributionCatalog.TryResolve(d.Preset,out row);
        row=rows.Distribution!;return row is not null;
    }
    public static bool TryDhw(H5056HeatingDhwDefinition d,out H5056DhwLossInput row)
    {
        if(Direct(d) is not {} rows)return H5056DhwLossCatalog.TryResolve(d.Preset,out row);
        row=rows.Dhw!;return row is not null;
    }
    public static bool TryAuxiliaries(H5056HeatingDhwDefinition d,out H5056AuxiliaryEnergyInput row)
    {
        if(Direct(d) is not {} rows)return H5056AuxiliaryEnergyCatalog.TryResolve(d.Preset,out row);
        row=rows.Auxiliaries!;return row is not null;
    }
    public static bool TryStorage(H5056HeatingDhwDefinition d,out H5056HeatingStorageInput row) =>
        Direct(d) is {} rows ? H5056HeatingStorageCatalog.TryApplyAuthoring(rows.HeatingStorage,d.HeatingStorageAuthoring,out row)
            : H5056HeatingStorageCatalog.TryResolve(d.Preset,d.HeatingStorageAuthoring,out row);
    internal static H5056DhwLossInput Dhw(H5056HeatingDhwDefinition definition, bool diagnosticLocalInstantaneousBoiler)
    {
        var row=definition.DhwTopology?.Validate().LossInput ?? (TryDhw(definition,out var declared)?declared:throw new InvalidOperationException("REF9E: no DHW row for installed service."));
        return diagnosticLocalInstantaneousBoiler ? H5056InstantaneousBoilerDiagnostic.LocalDhw(row) : row;
    }
    public static H5056HeatingEmissionInput Emission(H5056HeatingDhwDefinition definition)
    {
        var source = Direct(definition)?.Emission ?? H5056HeatingEmissionCatalog.Resolve(definition.Preset);
        return definition.HeatingEmissionAuthoring?.Apply(source) ?? source;
    }
    public static H5056HeatingDistributionInput Distribution(H5056HeatingDhwDefinition definition) =>
        Distribution(definition, TryDistribution(definition,out var row)?row:throw new InvalidOperationException("REF9E: no distribution row for installed service."));
    public static H5056HeatingDistributionInput Distribution(H5056HeatingDhwDefinition definition, H5056HeatingDistributionInput source)
    {
        var row = definition.HeatingDistributionAuthoring?.Apply(source) ?? source;
        if (definition.HeatingEmissionAuthoring?.EmitterType is { } emitter)
            row = row with { EmitterType = emitter, Source = row.Source + "; Zone Manager authored emitter class" };
        // Preserve the established monthly thermal operator precedence.
        // Explicit control authority is resolved by Apply; do not infer it from boiler family.
        return row with {
            DesignFlowTemperatureCelsius = definition.Overrides?.HeatingFlowTemperatureCelsius ?? row.DesignFlowTemperatureCelsius,
            DesignReturnTemperatureCelsius = definition.Overrides?.HeatingReturnTemperatureCelsius ?? row.DesignReturnTemperatureCelsius
        };
    }
    public sealed record Pipe(double LengthMetres,double DiameterMillimetres,double LinearConductanceWattsPerMetreKelvin,
        double EquivalentLengthFactor,H5056PipeInsulationRatio Insulation,H5056PipeLocation Location,bool ExplicitLength)
    {
        public double UaWattsPerKelvin => LengthMetres * LinearConductanceWattsPerMetreKelvin * EquivalentLengthFactor;
    }
    /// <summary>Tables 25–28; branch location is a national assumption, not a physical passport.</summary>
    public static Pipe ResolvePipe(H5056HeatingDhwDefinition definition,H5056HeatingDistributionInput row,
        double bf,double bgf,int units,H5056PipeSection section)
    {
        if (units <= 0) throw new InvalidOperationException("H5056 distribution requires positive system-unit count.");
        var p = definition.HeatingDistributionAuthoring;
        var (length, insulation, fittings, location) = section switch {
            H5056PipeSection.Distribution => (p?.DistributionLengthMetres,row.DistributionInsulation,row.DistributionFittingsInsulated,row.DistributionLocation),
            H5056PipeSection.Riser => (p?.RiserLengthMetres,row.RiserInsulation,row.RiserFittingsInsulated,row.RiserLocation),
            H5056PipeSection.Branch => (p?.BranchLengthMetres,row.BranchInsulation,row.BranchFittingsInsulated,H5056PipeLocation.Conditioned),
            _ => throw new ArgumentOutOfRangeException(nameof(section))
        };
        var diameter = H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bgf/units,section);
        return new(length ?? H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,units,row.EmitterType,section,row.SharedTwoPipeDistribution),
            diameter,H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(insulation,diameter),
            H5056HeatingDistributionCatalog.EquivalentLengthFactor(section,insulation,fittings),insulation,location,length.HasValue);
    }
}
