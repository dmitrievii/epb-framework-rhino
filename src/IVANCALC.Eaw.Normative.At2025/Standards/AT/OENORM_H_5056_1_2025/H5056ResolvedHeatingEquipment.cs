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

    /// <summary>Resolve the separate Eq.54 electric water heater and the
    /// space-heating carrier from physical equipment. The caller must still
    /// execute the ordinary loss, period and source-closure contracts.
    /// No mixed/ambiguous solid fuel is silently assigned to an energy carrier.</summary>
    public static H5056EnergyCarrier? IndependentElectricDhwHeatingCarrier(H5056HeatingDhwDefinition d)
    {
        if(d.DirectEquipmentRows is not {} rows ||
           d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric} water ||
           string.IsNullOrWhiteSpace(water.GeneratorPhysicalId) ||
           water.LossInput is not {HasCirculation:false,
               StorageType:H5056DhwStorageType.DirectElectricPre1989 or H5056DhwStorageType.DirectElectric1989To1993 or H5056DhwStorageType.DirectElectricPost1994} ||
           !Services(d).HasFlag(H5056SystemFeature.DomesticHotWater) ||
           !Services(d).HasFlag(H5056SystemFeature.SpaceHeating))
            return null;
        rows.RequireProductionSourceRows(d);
        water.Validate();
        if(d.NativeGeneratorIdentity is {} heating &&
           (heating.GeneratorId==water.GeneratorPhysicalId || heating.ServesDhw || !heating.ServesHeating))
            return null;
        if(rows.GeneratorKind==H5056GeneratorKind.DirectElectric &&
           rows.Carrier==H5056EnergyCarrier.Electricity && rows.Generation is null)
            return d.NativeGeneratorIdentity is null ||
                (d.NativeGeneratorIdentity.Kind==H5056GeneratorKind.DirectElectric &&
                 d.NativeGeneratorIdentity.Carrier==H5056EnergyCarrier.Electricity)
                ? H5056EnergyCarrier.Electricity : null;
        // Eq.94 is selected by the released physical conversion row, not
        // the legacy family label (which may describe the aggregate service
        // rather than the local appliance). An explicit device must still
        // declare a compatible local technology and fuel.
        if(rows.Generation is not {Route:H5056HeatingGenerationRoute.RoomHeaterOrStove} local)
            return null;
        var sourceCarrier=H5056HeatingGenerationCatalog.ReleasedLocalHeatingCarrier(local);
        if(d.NativeGeneratorIdentity is not {} declared)return sourceCarrier;
        if(declared.Kind is not (H5056GeneratorKind.RoomHeater or H5056GeneratorKind.IndividualStove))
            return null;
        if(local.Fuel==H5056BoilerFuel.Gas)
            return declared.Carrier==H5056EnergyCarrier.NaturalGas?declared.Carrier:null;
        if(local.Fuel==H5056BoilerFuel.Solid &&
           declared.Carrier is H5056EnergyCarrier.LogWood or H5056EnergyCarrier.Biomass or H5056EnergyCarrier.WoodChips)
            return declared.Carrier;
        return null;
    }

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
        if(definition.OperatingBranches is {} local)
        {
            local.RequireOwner(definition);
            return local.Water;
        }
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
    /// <summary>One zone's hydronic design. No operating hours, ambient
    /// assumptions or energy are carried between calculation methods.</summary>
    public sealed record Circuit(H5056HeatingDistributionInput Design,Pipe Main,Pipe Riser,Pipe Branch)
    {
        public double EmitterExponent=>H5056HeatingDistributionCatalog.EmitterExponent(Design.EmitterType);
        public double ExternalPowerWatts(double differenceKelvin,double? mainLength=null,double? riserLength=null) =>
            H5056NormativeEquationKernel.Eq68UnconditionedHeatingPipeEquivalentPower(differenceKelvin,
                Main.Location==H5056PipeLocation.Unconditioned?(mainLength??Main.LengthMetres):0,
                Main.LinearConductanceWattsPerMetreKelvin,Main.EquivalentLengthFactor,
                Riser.Location==H5056PipeLocation.Unconditioned?(riserLength??Riser.LengthMetres):0,
                Riser.LinearConductanceWattsPerMetreKelvin,Riser.EquivalentLengthFactor);
        public double ExternalUaWattsPerKelvin=>ExternalPowerWatts(1);
    }

    public static Circuit ResolveCircuit(H5056HeatingDhwDefinition definition,double referenceArea,
        double grossArea,int? unitsOverride=null)
    {
        return PrepareCircuit(definition,Distribution(definition),referenceArea,grossArea,unitsOverride);
    }

    internal static Circuit PrepareCircuit(H5056HeatingDhwDefinition definition,H5056HeatingDistributionInput row,
        double referenceArea,double grossArea,int? unitsOverride)
    {
        var count=unitsOverride??row.SystemUnitCount;
        Pipe Section(H5056PipeSection section)=>ResolvePipe(definition,row,referenceArea,grossArea,count,section);
        return new(row,Section(H5056PipeSection.Distribution),Section(H5056PipeSection.Riser),Section(H5056PipeSection.Branch));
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
        if(definition.OperatingBranches is {} local)
        {
            local.RequireOwner(definition);
            if(section!=H5056PipeSection.Branch)length=0;
        }
        var diameter = H5056HeatingDistributionCatalog.PipeOutsideDiameterMillimetres(bgf/units,section);
        return new(H5056PhysicalPipeLengths.ResolveHeating(length,bf,units,row.EmitterType,section,row.SharedTwoPipeDistribution),
            diameter,H5056HeatingDistributionCatalog.PipeHeatEmissionWattsPerMetreKelvin(insulation,diameter),
            H5056HeatingDistributionCatalog.EquivalentLengthFactor(section,insulation,fittings),insulation,location,length.HasValue);
    }
}
