namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Single source-input convention for comparison with the published/reference software
/// results. This is not a claim that the full-active-month or shared-cycling interpretations
/// supersede the printed H5056 equations. Never use a validation case ID or an output target.
/// The scope covers catalog modulating boilers and storage-free secondary district heating.</summary>
public sealed record H5056ActualReferenceMethod(string SourceId, double? DesignOutdoorTemperatureCelsius = null, H5056ComparisonClimateClasses? ClimateClasses = null)
{
    public H5056LocalHeatPumpEquipment? LocalHeatPumpEquipment { get; init; }
    public const string ProfileId = "AT2025-H5056-ActualReferenceCompatible-v1";
    public const string PeriodMapping = "REFERENCE_COMPATIBLE_ACTUAL";
    public static bool IsRoom(H5056HeatingDhwPreset preset) => H5056HeatingGenerationCatalog.TryResolve(preset,out var row) && row.Route==H5056HeatingGenerationRoute.RoomHeaterOrStove;
    public static bool IsInfrared(H5056HeatingDhwPreset preset) => H5056HeatingDhwCatalog.Metadata(preset).GeneratorKind==H5056GeneratorKind.DirectElectric;
    public static bool IsGasAbsorption(H5056HeatingDhwPreset preset) => H5056HeatingDhwCatalog.Metadata(preset).GeneratorKind==H5056GeneratorKind.GasHeatPump;
    public static bool IsTertiary(H5056HeatingDhwPreset preset) => H5056HeatingGenerationCatalog.TryResolve(preset,out var row) && row.Route is H5056HeatingGenerationRoute.CombinedDistrictTertiary or H5056HeatingGenerationRoute.SeparateDistrictTertiary;
    public static bool IsTwoPipe(H5056HeatingDhwPreset preset) => IsTertiary(preset) && H5056HeatingDhwCatalog.Metadata(preset).Features.HasFlag(H5056SystemFeature.TwoPipe);
    public static bool UsesIndependentBaseCalendar(H5056HeatingDhwPreset preset) => IsGasAbsorption(preset) || IsTertiary(preset);
    public static bool IsElectricalHeatPump(H5056HeatingDhwPreset preset) =>
        H5056HeatingDhwCatalog.Metadata(preset).GeneratorKind is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump;
    public static bool IsSolarWoodchip(H5056HeatingDhwPreset preset)
    {
        var m=H5056HeatingDhwCatalog.Metadata(preset);
        return m.EnergyCarrier==H5056EnergyCarrier.WoodChips&&m.Features.HasFlag(H5056SystemFeature.SolarThermal);
    }
    public static bool UsesLocalServiceCalendar(H5056HeatingDhwPreset preset) => IsElectricalHeatPump(preset) || IsSolarWoodchip(preset);
    public static bool Supports(H5056HeatingDhwPreset preset) => IsElectricalHeatPump(preset) || IsSolarWoodchip(preset) || IsRoom(preset) || IsInfrared(preset) || IsGasAbsorption(preset) || IsTertiary(preset) ||
        H5056HeatingGenerationCatalog.TryResolve(preset, out var row) &&
        ((H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(preset) &&
          row.Route == H5056HeatingGenerationRoute.CombinedBoiler && row.Modulating && row.Fuel != H5056BoilerFuel.Oil) ||
         (row.Route == H5056HeatingGenerationRoute.CombinedDistrictSecondary && !row.HasDhwStorage));

    // Actual physical generator identity is independent of the service-template generator.
    // Scoped to one instantaneous gas appliance without a storage or circulation circuit.
    // Explicit, source-authored branch-only instantaneous boiler. The existing
    // B8D operator forces mains/risers to zero, so accept only when the physical
    // source explicitly declares those zero lengths. Never discard an installed pipe.
    // This is numerical operator admission, not statutory source certification.
    public static bool IsDeclaredLocalInstantaneousGas(H5056HeatingDhwDefinition d)
    {
        if (d.DirectEquipmentRows is null ||
            !H5056ResolvedHeatingEquipment.TryGeneration(d,out var g) ||
            g is not { Route:H5056HeatingGenerationRoute.CombinedBoiler, Fuel:H5056BoilerFuel.Gas, HasDhwStorage:false, SystemUnitCount:1, Modulating:true, NominalPowerPerSystemKilowatts:24 } ||
            d.HeatingDistributionAuthoring is not { DistributionLengthMetres:0, RiserLengthMetres:0, BranchLengthMetres:>0 } heating ||
            heating.SharedTwoPipeDistribution==true || string.IsNullOrWhiteSpace(heating.SourceId) ||
            d.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
                LossInput:{ SingleFamilyHouse:true, SystemUnitCount:1, StorageType:H5056DhwStorageType.None,
                StorageVolumeLitres:null, HasCirculation:false, DistributionAndRiserApplicable:false,
                DistributionLengthMetres:0, RiserLengthMetres:0, BranchLengthMetres:>0,
                LocalStorageUnitCount:null, StorageHasElectricImmersionHeater:false, StorageHasSolarRegister:false } } water ||
            water.LossInput.CirculationDistributionLengthMetres is not (null or 0) ||
            water.LossInput.CirculationRiserLengthMetres is not (null or 0)) return false;
        heating.Validate(); water.Validate();
        return double.IsFinite(heating.BranchLengthMetres!.Value) && double.IsFinite(water.LossInput.BranchLengthMetres!.Value);
    }

    // Insulation changes do not replace the installed service topology. Keep the
    // same catalog operator; no explicit geometry may be discarded by B8D.
    public static bool IsCatalogBoilerInsulationOverride(H5056HeatingDhwDefinition d)
    {
        if (d.DirectEquipmentRows is null || d.DhwTopology is not null ||
            !H5056ResolvedHeatingEquipment.TryGeneration(d, out var g) ||
            g is not { Route: H5056HeatingGenerationRoute.CombinedBoiler, Modulating: true } ||
            d.HeatingDistributionAuthoring is not { } h || string.IsNullOrWhiteSpace(h.SourceId)) return false;
        // Preserve the actual physical network. The local instantaneous operator
        // forces mains/risers to zero; only its branch is an applicable length.
        if ((!g.HasDhwStorage || d.DirectEquipmentRows.Distribution?.SharedTwoPipeDistribution==true) &&
            (h.DistributionLengthMetres is >0 || h.RiserLengthMetres is >0)) return false;
        h.Validate();
        return h == new H5056HeatingDistributionAuthoringDefinition(
            DistributionInsulation: h.DistributionInsulation, RiserInsulation: h.RiserInsulation,
            BranchInsulation: h.BranchInsulation, DistributionLengthMetres:h.DistributionLengthMetres,
            RiserLengthMetres:h.RiserLengthMetres, BranchLengthMetres:h.BranchLengthMetres, SourceId: h.SourceId) &&
            (h.DistributionInsulation is not null || h.RiserInsulation is not null || h.BranchInsulation is not null ||
             h.DistributionLengthMetres is not null || h.RiserLengthMetres is not null || h.BranchLengthMetres is not null) &&
            (h.DistributionInsulation is null || Enum.IsDefined(h.DistributionInsulation.Value)) &&
            (h.RiserInsulation is null || Enum.IsDefined(h.RiserInsulation.Value)) &&
            (h.BranchInsulation is null || Enum.IsDefined(h.BranchInsulation.Value));
    }

    public static bool IsPhysicalInstantaneousGas(H5056HeatingDhwDefinition d)
    {
        var g=d.GeneratorClassification;
        if (g is not {IndependentProductionGenerator:true, GeneratorKind:H5056GeneratorKind.CombinationBoiler,
            Fuel:H5056EnergyCarrier.NaturalGas, Section18BoilerFamily:H5056Section18BoilerFamily.CombinationInstantaneous,
            ConstructionYear:>=1994 and <=2200, Section18BoilerSelector:null} || string.IsNullOrWhiteSpace(g.GeneratorTypeId)) return false;
        return HasPhysicalBoilerServiceInputs(d,g) && d.DhwTopology!.LossInput is {StorageType:H5056DhwStorageType.None,StorageVolumeLitres:null} &&
            d.StorageTopology.Count==0 && d.HeatingStorageAuthoring is null && d.NativeGeneratorIdentity is null;
    }
    private static bool HasPhysicalBoilerServiceInputs(H5056HeatingDhwDefinition d,H5056GeneratorClassification g)
    {
        if (g.DistrictSupplyClass is not null || g.NominalPowerKilowatts is double p && (!double.IsFinite(p) || p<=0) ||
            !g.AutomaticNominalPower && g.NominalPowerKilowatts is null && d.Overrides?.NominalHeatingPowerKilowatts is null ||
            d.Overrides?.NominalHeatingPowerKilowatts is double q && (!double.IsFinite(q) || q<=0 || g.NominalPowerKilowatts is double r && q!=r)) return false;
        var required=H5056SystemFeature.DomesticHotWater|H5056SystemFeature.SpaceHeating|H5056SystemFeature.CombinedGeneration;
        if(H5056HeatingDhwCatalog.Metadata(d.Preset).Features!=required || H5056HeatingDhwCatalog.Metadata(d.Preset).IntendedUsageProfileId.Value!="WG_1_2" ||
            !H5056ResolvedHeatingEquipment.TryDistribution(d,out _) || !H5056ResolvedHeatingEquipment.TryAuxiliaries(d,out _)) return false;
        if(d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
            LossInput:{SingleFamilyHouse:true,SystemUnitCount:1,LocalStorageUnitCount:null,HasCirculation:false}} ||
            d.UseOibReferenceBoilerCoefficients || d.ActualDhwServiceRating is not null || d.SolarStorageLossOwnership is not null ||
            d.PhotovoltaicPeakPowerPartition is not null || d.SurfaceHeatingEnvelopeAssociations.Count!=0 || d.ReconcilePositiveH5050DemandWithZeroHeatingFraction ||
            d.ActualAuxiliaryPreset is not null || d.DistrictHeatingExchangerRatingKw is not null) return false;
        return d.Overrides is null || d.Overrides==new H5056SystemOverrides(NominalHeatingPowerKilowatts:d.Overrides.NominalHeatingPowerKilowatts,
            HeatingFlowTemperatureCelsius:d.Overrides.HeatingFlowTemperatureCelsius,HeatingReturnTemperatureCelsius:d.Overrides.HeatingReturnTemperatureCelsius);
    }
    // Explicitly owned single indirect cylinder, no circulation/space-heating storage.
    // The declared combined rating is needed before generation for Eq.228 auxiliary ownership.
    public static bool IsPhysicalStoredGas(H5056HeatingDhwDefinition d) => IsPhysicalStoredBoiler(d) && d.GeneratorClassification!.Fuel==H5056EnergyCarrier.NaturalGas;
    public static bool IsPhysicalPellet(H5056HeatingDhwDefinition d) => IsPhysicalStoredBoiler(d) && d.GeneratorClassification!.Fuel==H5056EnergyCarrier.Biomass;
    // Shared physical cylinder contract; the actual generator family and fuel are checked separately.
    public static bool IsPhysicalStoredBoiler(H5056HeatingDhwDefinition d)
    {
        var g=d.GeneratorClassification;
        if(g is not {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler,
            ConstructionYear:>=1994 and <=2200,Section18BoilerSelector:null,AutomaticNominalPower:false,NominalPowerKilowatts:>0} ||
            !double.IsFinite(g.NominalPowerKilowatts.Value) || string.IsNullOrWhiteSpace(g.GeneratorTypeId)) return false;
        var gas=g.Fuel==H5056EnergyCarrier.NaturalGas && g.Section18BoilerFamily is H5056Section18BoilerFamily.Standard or H5056Section18BoilerFamily.LowTemperature or H5056Section18BoilerFamily.Condensing;
        var pellet=g.Fuel==H5056EnergyCarrier.Biomass && (g.Section18BoilerFamily==H5056Section18BoilerFamily.PelletAutomatic && g.ConstructionYear>=1995 || g.Section18BoilerFamily==H5056Section18BoilerFamily.PelletCondensing && g.ConstructionYear>=2015);
        if(!(gas || pellet) || (g.GeneratorKind==H5056GeneratorKind.CondensingBoiler)!=(g.Section18BoilerFamily is H5056Section18BoilerFamily.Condensing or H5056Section18BoilerFamily.PelletCondensing) ||
            d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{SingleFamilyHouse:true,SystemUnitCount:1,
                StorageType:H5056DhwStorageType.IndirectPost1994,StorageVolumeLitres:>0,LocalStorageUnitCount:null,HasCirculation:false,StorageHasElectricImmersionHeater:false,StorageHasSolarRegister:false}} topology ||
            d.NativeGeneratorIdentity is not {ServesHeating:true,ServesDhw:true} owner || owner.ZoneId!=d.ZoneId || owner.Kind!=g.GeneratorKind || owner.Carrier!=g.Fuel ||
            owner.GeneratorId!=topology.GeneratorPhysicalId || !owner.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) || string.IsNullOrWhiteSpace(owner.SystemId) || string.IsNullOrWhiteSpace(owner.GeneratorId) ||
            d.StorageTopology.Count!=(d.HeatingStorageAuthoring is null?1:2) || d.StorageTopology.Count(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater)!=1 || d.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater) is not {VolumeLitres:>0} tank ||
            string.IsNullOrWhiteSpace(tank.PhysicalStorageId) || string.IsNullOrWhiteSpace(tank.StorageTypeId) || tank.VolumeLitres!=topology.LossInput.StorageVolumeLitres ||
            tank.LocationId!=topology.LossInput.StorageLocation.ToString() || !double.IsFinite(tank.VolumeLitres.Value)) return false;
        return HasPhysicalBoilerServiceInputs(d,g) && (d.HeatingStorageAuthoring is null || HasOwnedHeatingBuffer(d));
    }
    public static bool HasOwnedHeatingBuffer(H5056HeatingDhwDefinition d)
    {
        if(d.HeatingStorageAuthoring is not {ExplicitVolumeLitres:>0, Location:H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned,
            ConnectionsInsulated:not null, AgeClass:not null, SizingRoute:H5056HeatingStorageSizingRoute.ExplicitVolume,
            TemperatureRoute:H5056HeatingStorageTemperatureRoute.Explicit, ExplicitMeanStorageTemperatureCelsius:>0 and <=100,
            HasElectricImmersionHeater:false, HasSolarRegister:false} b || !double.IsFinite(b.ExplicitVolumeLitres.Value) ||
            !double.IsFinite(b.ExplicitMeanStorageTemperatureCelsius.Value) || !Enum.IsDefined(b.AgeClass.Value) ||
            string.IsNullOrWhiteSpace(b.PhysicalStorageId) || string.IsNullOrWhiteSpace(b.SourceId) || d.StorageTopology.Count!=2 ||
            d.StorageTopology.Count(x=>x.ServiceRole==H5056StorageServiceRole.SpaceHeating)!=1 ||
            d.StorageTopology.Count(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater)!=1) return false;
        var buffer=d.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.SpaceHeating);
        var dhw=d.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater);
        return buffer.PhysicalStorageId==b.PhysicalStorageId && buffer.PhysicalStorageId!=dhw.PhysicalStorageId &&
            buffer.VolumeLitres==b.ExplicitVolumeLitres && buffer.LocationId==b.Location.ToString() && !string.IsNullOrWhiteSpace(buffer.StorageTypeId);
    }
    // Secondary district heat, one storage-free exchanger, explicitly declared supply class.
    // The existing EFH service row still supplies pipe/pump/placement defaults.
    public static bool IsPhysicalDistrict(H5056HeatingDhwDefinition d)
    {
        var g=d.GeneratorClassification;
        return g is {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.DistrictHeating,Fuel:H5056EnergyCarrier.DistrictHeat,
            DistrictSupplyClass:H5056DistrictSupplyClass.NonRenewable,AutomaticNominalPower:true,NominalPowerKilowatts:null,
            Section18BoilerFamily:null,Section18BoilerSelector:null,ConstructionYear:null,HeatPumpSourceSinkFamily:null} &&
            !string.IsNullOrWhiteSpace(g.GeneratorTypeId) && d.Preset==H5056HeatingDhwPreset.EfhDistrictHeating70_55 &&
            d.NativeGeneratorIdentity is {ServesHeating:true,ServesDhw:true,Kind:H5056GeneratorKind.DistrictHeating,Carrier:H5056EnergyCarrier.DistrictHeat} owner &&
            owner.ZoneId==d.ZoneId && !string.IsNullOrWhiteSpace(owner.SystemId) && !string.IsNullOrWhiteSpace(owner.GeneratorId) && owner.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) &&
            d.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{SingleFamilyHouse:true,SystemUnitCount:1,
                StorageType:H5056DhwStorageType.None,StorageVolumeLitres:null,HasCirculation:false,LocalStorageUnitCount:null,StorageHasElectricImmersionHeater:false,StorageHasSolarRegister:false}} topology &&
            topology.GeneratorPhysicalId==owner.GeneratorId && d.HeatingDistributionAuthoring is not null && d.StorageTopology.Count==0 && d.HeatingStorageAuthoring is null &&
            d.Overrides is null && !d.UseOibReferenceBoilerCoefficients && d.ActualDhwServiceRating is null && d.SolarStorageLossOwnership is null &&
            d.PhotovoltaicPeakPowerPartition is null && d.SurfaceHeatingEnvelopeAssociations.Count==0 && !d.ReconcilePositiveH5050DemandWithZeroHeatingFraction &&
            d.ActualAuxiliaryPreset is null && d.DistrictHeatingExchangerRatingKw is null;
    }
    public static bool IsPhysicalHeatPump(H5056HeatingDhwDefinition d)
    {
        if(d.PhysicalHeatPumpServices is not {} services || d.GeneratorClassification is not {IndependentProductionGenerator:true,GeneratorKind:H5056GeneratorKind.HeatPump,Fuel:H5056EnergyCarrier.Electricity,AutomaticNominalPower:false,NominalPowerKilowatts:>0,ConstructionYear:>=1994 and <=2100,HeatPumpSourceSinkFamily:not null,Section18BoilerFamily:null,Section18BoilerSelector:null,DistrictSupplyClass:null} g ||
            !double.IsFinite(g.NominalPowerKilowatts.Value) || string.IsNullOrWhiteSpace(g.GeneratorTypeId) ||
            d.NativeGeneratorIdentity is not {Kind:H5056GeneratorKind.HeatPump,Carrier:H5056EnergyCarrier.Electricity,ServesHeating:true,ServesDhw:true} owner || owner.ZoneId!=d.ZoneId ||
            d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{SingleFamilyHouse:true,SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,StorageVolumeLitres:>0,LocalStorageUnitCount:null,HasCirculation:false,StorageHasElectricImmersionHeater:false,StorageHasSolarRegister:false}} topology ||
            owner.GeneratorId!=topology.GeneratorPhysicalId || !owner.Source.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal) || string.IsNullOrWhiteSpace(owner.SystemId) || string.IsNullOrWhiteSpace(owner.GeneratorId) ||
            d.StorageTopology.Count!=(d.HeatingStorageAuthoring is null?1:2) || d.StorageTopology.Count(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater)!=1 ||
            d.StorageTopology.Single(x=>x.ServiceRole==H5056StorageServiceRole.DomesticHotWater) is not {VolumeLitres:>0} tank ||
            !double.IsFinite(tank.VolumeLitres.Value) || tank.VolumeLitres!=topology.LossInput.StorageVolumeLitres || tank.LocationId!=topology.LossInput.StorageLocation.ToString() ||
            string.IsNullOrWhiteSpace(tank.PhysicalStorageId) || string.IsNullOrWhiteSpace(tank.StorageTypeId) ||
            d.HeatingDistributionAuthoring is not {DesignFlowTemperatureCelsius:>0,DesignReturnTemperatureCelsius:>0} circuit || circuit.DesignFlowTemperatureCelsius<=circuit.DesignReturnTemperatureCelsius ||
            d.Overrides is not {NominalHeatingPowerKilowatts:>0} overrides || overrides.NominalHeatingPowerKilowatts!=g.NominalPowerKilowatts ||
            overrides!=new H5056SystemOverrides(NominalHeatingPowerKilowatts:g.NominalPowerKilowatts,HeatingFlowTemperatureCelsius:circuit.DesignFlowTemperatureCelsius,HeatingReturnTemperatureCelsius:circuit.DesignReturnTemperatureCelsius,DhwMeanTemperatureCelsius:overrides.DhwMeanTemperatureCelsius) ||
            d.UseOibReferenceBoilerCoefficients || d.ActualDhwServiceRating is not null || d.SolarStorageLossOwnership is not null || d.PhotovoltaicPeakPowerPartition is not null ||
            d.SurfaceHeatingEnvelopeAssociations.Count!=0 || d.ReconcilePositiveH5050DemandWithZeroHeatingFraction || d.ActualAuxiliaryPreset is not null || d.DistrictHeatingExchangerRatingKw is not null ||
            H5056HeatingDhwCatalog.Metadata(d.Preset).IntendedUsageProfileId.Value!="WG_1_2" || !H5056ResolvedHeatingEquipment.TryDistribution(d,out _) || !H5056ResolvedHeatingEquipment.TryAuxiliaries(d,out _)) return false;
        services.Validate(g.HeatPumpSourceSinkFamily.Value);
        if(services.EffectiveBackup is {} backup && (backup.SystemId!=owner.SystemId || backup.GeneratorId==owner.GeneratorId ||
            backup.GeneratorId==services.SourceId || d.StorageTopology.Any(x=>x.PhysicalStorageId==backup.GeneratorId)))
            throw new InvalidOperationException("REF7O: backup must be a distinct generator in the same physical system.");
        if(services.SecondaryBoiler is {} secondary && (secondary.SharedBufferId!=d.HeatingStorageAuthoring?.PhysicalStorageId ||
            secondary.SharedBufferId is not null && (!HasOwnedHeatingBuffer(d) || secondary.SharedBufferId==owner.GeneratorId || secondary.SharedBufferId==services.SourceId)))
            throw new InvalidOperationException("REF7P: shared heating buffer must be the one independently owned physical heating store.");
        return d.HeatingStorageAuthoring is null || HasOwnedHeatingBuffer(d);
    }
    public static bool IsPhysicalActualPlant(H5056HeatingDhwDefinition d)=>IsPhysicalComparisonPlant(d)||IsPhysicalHeatPump(d);
    public static bool IsPhysicalComparisonPlant(H5056HeatingDhwDefinition d)=>IsPhysicalBoiler(d)||IsPhysicalDistrict(d);
    public static bool IsPhysicalGas(H5056HeatingDhwDefinition d)=>IsPhysicalInstantaneousGas(d)||IsPhysicalStoredGas(d);
    public static bool IsPhysicalBoiler(H5056HeatingDhwDefinition d)=>IsPhysicalInstantaneousGas(d)||IsPhysicalStoredBoiler(d);
    public static bool Supports(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null ? Supports(d.Preset) : IsPhysicalActualPlant(d);
    // Resolve physical characteristics once through the common equipment-row
    // authority; no separate catalog versus direct numerical classification.
    public static bool IsRoom(H5056HeatingDhwDefinition d) =>
        H5056ResolvedHeatingEquipment.TryGeneration(d,out var g)&&g.Route==H5056HeatingGenerationRoute.RoomHeaterOrStove;
    public static bool IsElectricalHeatPump(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null &&
        H5056ResolvedHeatingEquipment.GeneratorKind(d) is H5056GeneratorKind.HeatPump or H5056GeneratorKind.BivalentHeatPump;
    public static bool IsInfrared(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null &&
        H5056ResolvedHeatingEquipment.GeneratorKind(d)==H5056GeneratorKind.DirectElectric;
    public static bool IsGasAbsorption(H5056HeatingDhwDefinition d) =>
        H5056ResolvedHeatingEquipment.GeneratorKind(d)==H5056GeneratorKind.GasHeatPump;
    public static bool IsTertiary(H5056HeatingDhwDefinition d) =>
        H5056ResolvedHeatingEquipment.TryGeneration(d,out var g)&&
        g.Route is H5056HeatingGenerationRoute.CombinedDistrictTertiary or H5056HeatingGenerationRoute.SeparateDistrictTertiary;
    public static bool IsTwoPipe(H5056HeatingDhwDefinition d) =>
        IsTertiary(d)&&H5056ResolvedHeatingEquipment.Services(d).HasFlag(H5056SystemFeature.TwoPipe);
    public static bool IsSolarWoodchip(H5056HeatingDhwDefinition d) =>
        H5056ResolvedHeatingEquipment.Carrier(d)==H5056EnergyCarrier.WoodChips&&
        H5056ResolvedHeatingEquipment.Services(d).HasFlag(H5056SystemFeature.SolarThermal);
    public static bool UsesLocalServiceCalendar(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null && (IsElectricalHeatPump(d)||IsSolarWoodchip(d));
    public static bool UsesIndependentBaseCalendar(H5056HeatingDhwDefinition d) => d.GeneratorClassification is null && (IsGasAbsorption(d)||IsTertiary(d));

    // REF12H20: installed storage-free secondary-exchanger topology only.
    // Non-independent Zone Manager classification annotates the service template.
    public static bool IsCoupledNwgSecondary(H5056HeatingDhwDefinition d) =>
        H5056ResolvedHeatingEquipment.IsOfficeSecondaryExchanger(d) &&
        d.DirectEquipmentRows is null && d.AnnexCProjectPlant is null &&
        (d.GeneratorClassification is null || d.GeneratorClassification is
            { GeneratorKind:H5056GeneratorKind.DistrictHeating, Fuel:H5056EnergyCarrier.DistrictHeat,
              IndependentProductionGenerator:false, AutomaticNominalPower:false, NominalPowerKilowatts:null,
              DistrictSupplyClass:null, BoilerInstallation:null, Section18BoilerFamily:null,
              Section18BoilerSelector:null, HeatPumpSourceSinkFamily:null }) &&
        (d.Overrides is null || d.Overrides == new H5056SystemOverrides()) &&
        d.NativeGeneratorIdentity is null && d.ActualHeatingServiceRating is null && d.ActualDhwServiceRating is null &&
        d.PhysicalHeatPumpServices is null && d.HeatingStorageAuthoring is null && d.StorageTopology.Count == 0 &&
        d.SolarStorageLossOwnership is null && d.PhotovoltaicPeakPowerPartition is null &&
        d.SurfaceHeatingEnvelopeAssociations.Count == 0 && !d.UseOibReferenceBoilerCoefficients &&
        d.ActualAuxiliaryPreset is null && d.DistrictHeatingExchangerRatingKw is null &&
        !d.ReconcilePositiveH5050DemandWithZeroHeatingFraction &&
        H5056ResolvedHeatingEquipment.TryDistribution(d,out var dist) &&
        !H5056ResolvedHeatingEquipment.Distribution(d,dist).SharedTwoPipeDistribution &&
        d.DhwTopology is { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,
            LossInput:{ StorageType:H5056DhwStorageType.None, SystemUnitCount:1,
                StorageVolumeLitres:null, LocalStorageUnitCount:null,
                StorageHasElectricImmersionHeater:false, StorageHasSolarRegister:false } } &&
        H5056ResolvedHeatingEquipment.TryGeneration(d,out var g) &&
        g is { Route:H5056HeatingGenerationRoute.CombinedDistrictSecondary, HasDhwStorage:false, SystemUnitCount:1 };

    private static H5056ExecutionContext SecondaryExchangerContext(string source, bool office) =>
        new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,source) {
            DiagnosticCombinedSecondaryExchangerRuntime=true, DiagnosticSharedSecondaryExchangerPump=true,
            DiagnosticOfficeMaximumExchangerRating=office
        };

    public static H5056ExecutionContext ResolveCoupledNwgSecondary(H5056HeatingDhwDefinition definition)
    {
        if(!IsCoupledNwgSecondary(definition))
            throw new InvalidOperationException("REF12H20: compatible storage-free shared NWG secondary exchanger required.");
        return (SecondaryExchangerContext(ProfileId+"; REF12H20 existing office secondary exchanger, coupled air-service comparison",true)
            with {ApEquivalentAirHeatingComparison=true}).Validate();
    }

    public H5056ExecutionContext Resolve(H5056HeatingDhwDefinition definition, bool office = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(SourceId) || DesignOutdoorTemperatureCelsius is double t &&
            (!double.IsFinite(t) || t < -80 || t > 20)) throw new ArgumentException("REF7: invalid declared method provenance/design temperature.");
        if (IsPhysicalHeatPump(definition))
        {
            if(office || ClimateClasses is not null || LocalHeatPumpEquipment is not null || DesignOutdoorTemperatureCelsius is not null)
                throw new InvalidOperationException("REF7K: physical HP actual comparison requires EFH and native climate; no historical ratings or climate replay.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId+"; REF7K shared HP physical source and service-specific Table44 comparison; auxiliary authority open").Validate();
        }
        if (definition.PhysicalHeatPumpServices is not null) throw new InvalidOperationException("REF7K: incomplete physical heat-pump topology.");
        if (IsPhysicalDistrict(definition))
        {
            if(office || ClimateClasses is not null || LocalHeatPumpEquipment is not null || DesignOutdoorTemperatureCelsius is not null)
                throw new InvalidOperationException("REF7J physical district comparison requires EFH and native climate.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId+"; declared secondary exchanger, nonrenewable district supply; AP parity unqualified") {
                DiagnosticCombinedSecondaryExchangerRuntime=true, DiagnosticSharedSecondaryExchangerPump=true }.Validate();
        }
        if (IsPhysicalBoiler(definition))
        {
            if(office || ClimateClasses is not null || LocalHeatPumpEquipment is not null)
                throw new InvalidOperationException("REF7G: physical boiler comparison requires residential service topology and no HP inputs.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,
                ProfileId+"; "+SourceId+"; REF7I physical boiler generator, shared auxiliary comparison, declared service topology (not AP-qualified)")
                {DiagnosticCombinedBoilerAuxiliaryOwnership=true,DiagnosticStoredCombinedBoilerSharedCycling=IsPhysicalStoredBoiler(definition),DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime=IsPhysicalStoredBoiler(definition)}.Validate();
        }
        if (!Supports(definition.Preset) || definition.UseOibReferenceBoilerCoefficients || definition.GeneratorClassification is not null ||
            definition.ActualDhwServiceRating is not null || (definition.Overrides is not null && !IsGasAbsorption(definition) && !(IsElectricalHeatPump(definition) && LocalHeatPumpEquipment is not null && definition.Overrides==new H5056SystemOverrides(NominalHeatingPowerKilowatts:LocalHeatPumpEquipment.NominalHeatPumpKilowatts))) || 
            definition.NativeGeneratorIdentity is not null || (definition.HeatingStorageAuthoring is not null && !UsesLocalServiceCalendar(definition)) || definition.StorageTopology.Count != 0 ||
            definition.HeatingEmissionAuthoring is not null || 
            definition.SurfaceHeatingEnvelopeAssociations.Count != 0 || definition.SolarStorageLossOwnership is not null ||
            (definition.PhotovoltaicPeakPowerPartition is not null && !(IsInfrared(definition) && H5056HeatingDhwCatalog.Metadata(definition.Preset).Features.HasFlag(H5056SystemFeature.Photovoltaics))) || (definition.ReconcilePositiveH5050DemandWithZeroHeatingFraction && !IsRoom(definition)))
            throw new InvalidOperationException("REF7: reference-compatible combined-boiler method does not cover this authored equipment topology.");
        if (IsElectricalHeatPump(definition)!=(LocalHeatPumpEquipment is not null)) throw new InvalidOperationException("REF7E: explicit local HP ratings are required for electrical HP and inapplicable otherwise.");
        if (ClimateClasses is not null && !IsElectricalHeatPump(definition)) throw new InvalidOperationException("Climate class input is inapplicable to this route.");
        if (UsesLocalServiceCalendar(definition))
        {
            var gw=H5056ResolvedHeatingEquipment.GeneratorKind(definition)==H5056GeneratorKind.HeatPump;
            var solar=IsSolarWoodchip(definition);
            var localEquipment=LocalHeatPumpEquipment?.Validate(gw);
            if(localEquipment is not null && (definition.Overrides?.NominalHeatingPowerKilowatts!=localEquipment.NominalHeatPumpKilowatts ||
                (!gw && (definition.HeatingStorageAuthoring?.ExplicitVolumeLitres!=localEquipment.HeatingBufferLitres || definition.DhwTopology?.LossInput.StorageVolumeLitres!=localEquipment.DhwStorageLitres))))
                throw new InvalidOperationException("REF7D: explicit equipment ratings must match the installed generator and storage definitions.");
            if(office || definition.HeatingDistributionAuthoring is not {DistributionLengthMetres:0,RiserLengthMetres:0} || definition.DhwTopology is not {LossInput:{DistributionAndRiserApplicable:false}} ||
               definition.DhwTopology.GeneratorConnection!=(gw?H5056DhwGeneratorConnection.IndependentDirectElectric:H5056DhwGeneratorConnection.SharedHeatingGenerator) ||
               (!gw && definition.HeatingDistributionAuthoring.BranchInsulation!=H5056PipeInsulationRatio.EqualDiameterPre2025) ||
               (gw && definition.HeatingStorageAuthoring is not null) ||
               (!gw && !solar && definition.HeatingStorageAuthoring is not {TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,ExplicitVolumeLitres:>0,Location:H5056PipeLocation.Conditioned}) ||
               (solar && definition.HeatingStorageAuthoring is not {HasSolarRegister:true,SolarRegisterConnectionsInsulated:true}))
                throw new InvalidOperationException("REF7C: local service topology, pipe insulation and storage boundary must be declared.");
            if(solar) return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId) {HourlyDiagnosticSolar=true,DiagnosticSolarZeroDemandShutdown=true,DiagnosticSolarAllocationBoundary=true}.Validate();
            var classes=ClimateClasses?.CopyHours() ?? throw new InvalidOperationException("REF7C: explicit hourly temperature classes required; no implicit AP import.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId+"; "+ClimateClasses!.SourceId) {
                HourlyDiagnosticMode="replay",HourlyDiagnosticReplayHours=classes,LocalHeatPumpEquipment=localEquipment,DiagnosticGroundwaterGeneratorSink=gw,DiagnosticBivalentJointTimebase=!gw,DiagnosticBivalentDeclaredDhwChargingRating=!gw,
                GeneratorSinkPolicy=gw?H5056GeneratorSinkPolicy.IntervalGeneratorLinear:H5056GeneratorSinkPolicy.LegacyMonthlyCircuit}.Validate();
        }
        if(IsGasAbsorption(definition))
        {
            if(office || definition.Overrides is not {NominalHeatingPowerKilowatts:>0} || definition.Overrides != new H5056SystemOverrides(NominalHeatingPowerKilowatts:definition.Overrides.NominalHeatingPowerKilowatts) ||
               definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{DistributionAndRiserApplicable:false,LocalStorageUnitCount:>0,StorageType:H5056DhwStorageType.IndirectHeatPumpPost1994,StorageLocation:H5056PipeLocation.Unconditioned}} ||
               definition.HeatingDistributionAuthoring is not {DistributionLengthMetres:0,RiserLengthMetres:0})
                throw new InvalidOperationException("REF7B: gas absorption requires declared central rating and local storage topology.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId) {DiagnosticGasAbsorptionDirectInput=true,DiagnosticSharedRating=true}.Validate();
        }
        if(IsTertiary(definition))
        {
            var two=IsTwoPipe(definition);
            if(office || definition.DwellingUnitContext is null || (two ? definition.DhwTopology is not null || definition.HeatingDistributionAuthoring is not null : definition.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator,LossInput:{DistributionAndRiserApplicable:false}} || definition.HeatingDistributionAuthoring is not {DistributionLengthMetres:0,RiserLengthMetres:0}))
                throw new InvalidOperationException("REF7B: explicit local or catalog shared two-pipe tertiary topology required.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId) {
                DiagnosticSharedRating=true,DiagnosticTertiaryOnly=true,DiagnosticContinuousTwoPipe=two,
                DiagnosticTertiaryAuxiliaryPolicy=H5056B12GAuxiliaryPolicy.LocalStorageOnly,DiagnosticSharedNetworkGeometry=two,DiagnosticTwoPipeBaseQh=two}.Validate();
        }
        if(IsRoom(definition) || IsInfrared(definition))
        {
            if(office || definition.HeatingDistributionAuthoring is not null ||
               (IsInfrared(definition) && definition.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric, LossInput:{DistributionAndRiserApplicable:false,HasCirculation:false}}) ||
               (definition.DhwTopology is not null && definition.DhwTopology.GeneratorConnection!=H5056DhwGeneratorConnection.IndependentDirectElectric))
                throw new InvalidOperationException("REF7B: local room/direct electric service topology required.");
            return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,ProfileId+"; "+SourceId).Validate();
        }
        var row = H5056ResolvedHeatingEquipment.Generation(definition);
        if(row.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary)
        {
            if(definition.DhwTopology?.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator ||
               definition.HeatingDistributionAuthoring is null)
                throw new InvalidOperationException("REF7: district heating requires explicit pipe topology and insulation inputs.");
            return SecondaryExchangerContext(ProfileId+"; "+SourceId,office).Validate();
        }
        if(office || ((definition.DhwTopology is not null || definition.HeatingDistributionAuthoring is not null) && !IsDeclaredLocalInstantaneousGas(definition) && !IsCatalogBoilerInsulationOverride(definition)))
            throw new InvalidOperationException("REF7: unsupported authored boiler topology.");
        // Existing tested numerical operators, selected from the physical service topology.
        // The source-open context is intentionally retained until normative authority is resolved.
        return new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance, true,
            ProfileId + "; " + SourceId) {
            DiagnosticCombinedBoilerAuxiliaryOwnership = true,
            DiagnosticStoredCombinedBoilerSharedCycling = row.HasDhwStorage,
            DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime = row.HasDhwStorage,
            DiagnosticInstantaneousCombinedBoilerLocalTopology = !row.HasDhwStorage
        }.Validate();
    }

    public static H5056HeatingPeriodMonthResult[] FullActiveMonth(IReadOnlyList<H5056HeatingPeriodMonthResult> months,string branch)
    {
        if(months.Count!=12 || string.IsNullOrWhiteSpace(branch)) throw new ArgumentException("Incomplete heating-period input.");
        return months.Select(m=>m with {HeatingFraction=m.HeatingDays>0?1d:0d,HeatingFractionBranch=branch}).ToArray();
    }
    internal static H5056HeatingPeriodMonthResult[] ServiceMonths(H5056ZoneHeatingPeriodResult z,
        bool local,bool independent,string source)
    {
        double BaseQh(H5056HeatingPeriodMonthResult m) {
            var loss=m.HeatTransferHeatingKilowattHours;var gain=m.BaseHeatGainsHeatingKilowattHours;
            if(loss<=0)return 0;if(gain<=0)return loss;var gamma=gain/loss;
            return gamma>2?0:Math.Max(0,loss-gain*H5056NormativeEquationKernel.Eq17To18UtilizationFactor(gamma,m.NumericalParameterHeating!.Value));
        }
        if(local)
            return FullActiveMonth(z.Months.Select(m=>m with {
                HeatingDays=m.HeatTransferHeatingKilowattHours>0 &&
                    m.BaseHeatGainsHeatingKilowattHours/m.HeatTransferHeatingKilowattHours<=2 ? m.CalendarDays : 0
            }).ToArray(),source);
        if(!independent)return FullActiveMonth(z.Months,source);
        return FullActiveMonth(z.Months.Select(m=>{
            var heat=BaseQh(m);
            var active=heat>1e-12;
            return m with {HeatingDays=active?m.CalendarDays:0,
                CrossStandardHeatingMonthContradiction=active!=(m.HeatingFraction>1e-12),
                UsefulHeatingProxyPositive=active,UsefulHeatingDemandForMonthStateKilowattHours=heat,
                UsefulHeatingDemandBranch="REF7B independent base calendar"};
        }).ToArray(),source);
    }

    // Table 38 first band only. No factor is inferred outside the verified domain.
    public static double? LightInfraredFactor(bool light,double length,double? demand)
        =>light && double.IsFinite(length) && length>0 && demand is double specificDemand && double.IsFinite(specificDemand) &&
          specificDemand>=0 && specificDemand<=10*(1+3/length) ? 0.93 : null;

    public H5056HeatingPeriodResult ApplyPeriod(H5056HeatingPeriodResult periods,H5056HeatingDhwDefinition definition)
    {
        if (periods.Zones.Count != 1 || !periods.ExecutableHeatingPeriodClosed || periods.Zones.Any(z=>z.Months.Select((m,i)=>
            m.MonthNumber!=i+1 || m.HeatingDays is null || (m.HeatingDays!=0 && m.HeatingDays!=m.CalendarDays)).Any(x=>x)))
            throw new InvalidOperationException("REF7: binary full-calendar day input required.");
        var independent=UsesIndependentBaseCalendar(definition);
        var local=UsesLocalServiceCalendar(definition);
        return periods with {Zones=periods.Zones.Select(z=>z with {
            Months=ServiceMonths(z,local,independent,ProfileId), HeatingDaysSourceClosed=!independent && !local, HeatingFractionSourceClosed=false, MappingState=PeriodMapping,
            SourceNote="Reference-compatible fH; printed Eq.(62)-(63) not claimed; "+SourceId}).ToArray()};
    }
}
