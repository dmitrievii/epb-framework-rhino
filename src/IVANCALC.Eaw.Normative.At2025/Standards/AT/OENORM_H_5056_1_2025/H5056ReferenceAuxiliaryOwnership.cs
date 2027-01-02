namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Conditional reference-only equipment ownership. OIB RL6 §8.1 and §8.2.3–5
/// prescribe a central combined plant, indirect store, gas/solid burner fan and pellet blower.
/// The district charging loop is a single-pump topology candidate, not an OIB pump-count rule.
/// Component age is inherited only from the same-technology actual fixture in this scope.</summary>
public static class H5056ReferenceAuxiliaryOwnership
{
    public static bool IsPellet(H5056HeatingDhwPreset p) => p is H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 or H5056HeatingDhwPreset.MfhPelletCondensing70_55;
    public static bool IsDistrict(H5056HeatingDhwPreset p) => p is H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating or H5056HeatingDhwPreset.NwgDistrictHeating60_35;
    public static bool IsGas(H5056HeatingDhwPreset p) => p is H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999;
    public static bool IsEfh(H5056HeatingDhwPreset p) => p is H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.EfhPelletLowTemperature70_55;
    public static bool Supports(H5056HeatingDhwPreset p) => IsPellet(p) || IsDistrict(p) || IsGas(p);
    public static bool CanMaterializeFrom(H5056HeatingDhwPreset actual,H5056HeatingDhwPreset reference) => Supports(reference) &&
        (actual==reference || (actual==H5056HeatingDhwPreset.MfhGasCombinationPost1994 && reference==H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999) ||
        (actual is H5056HeatingDhwPreset.MfhDistrictHeatingTertiary or H5056HeatingDhwPreset.MfhDistrictHeatingTertiaryTwoPipe && reference==H5056HeatingDhwPreset.MfhDistrictHeating));
    /// <summary>Runtime-only inheritance of a source-defined auxiliary age,
    /// not of actual equipment, its capacities or its energy. Created only
    /// after verifying released source rows and compatible hydronic technology.</summary>
    public sealed class AttributeAuthority
    {
        private AttributeAuthority(H5056HeatingDhwDefinition actual,H5056HeatingDhwPreset reference,H5056AuxiliaryEnergyInput row)
        {
            ZoneId=actual.ZoneId.Value;ActualSourceId=actual.SourceId;Reference=reference;
            ComponentAge=row.ComponentAge;Source=row.Source;
        }
        public string ZoneId {get;}
        public string ActualSourceId {get;}
        public H5056HeatingDhwPreset Reference {get;}
        public H5056AuxiliaryComponentAge ComponentAge {get;}
        public string Source {get;}
        public bool ReplacementDrive {get;private init;}

        // OIB §8.2.3/4 replaces a local heater with a central boiler. No
        // installed fan or pump exists to inherit. Use the same comparative
        // drive specification as the independently stored boiler operator.
        public static AttributeAuthority? ForReplacement(H5056HeatingDhwDefinition actual,H5056HeatingDhwPreset reference)
        {
            if(!IsGas(reference)&&!IsPellet(reference)||string.IsNullOrWhiteSpace(actual.SourceId)||
               actual.DirectEquipmentRows is not {Auxiliaries:{SourceTranscribed:true,HasHydronicHeatingDistributionPump:false},
                   Generation:{Route:H5056HeatingGenerationRoute.RoomHeaterOrStove}}||
               actual.NativeGeneratorIdentity is not null||actual.GeneratorClassification is not null||
               actual.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric} water||
               water.LossInput.SingleFamilyHouse!=IsEfh(reference))return null;
            var fuel=H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(actual);
            if(IsGas(reference)?fuel!=H5056EnergyCarrier.NaturalGas:
               fuel is not (H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips))return null;
            var row=H5056SharedReferenceEquipment.StoredBoilerAuxiliary(IsPellet(reference),!IsEfh(reference),
                "Central replacement gas reference drive, Table 19 comparative equipment only");
            return new AttributeAuthority(actual,reference,row){ReplacementDrive=true};
        }

        public static AttributeAuthority? Resolve(H5056HeatingDhwDefinition actual,H5056HeatingDhwPreset reference)
        {
            if(!Supports(reference)||actual.NativeGeneratorIdentity is not null||
               string.IsNullOrWhiteSpace(actual.SourceId))return null;
            // Only metadata describing the installed conversion may accompany
            // an inherited pump row. A new generator owns its own attributes.
            if(actual.GeneratorClassification is {} label&&
               (label.IndependentProductionGenerator||string.IsNullOrWhiteSpace(label.GeneratorTypeId)||
                label.GeneratorKind!=H5056ResolvedHeatingEquipment.GeneratorKind(actual)||
                label.Fuel!=H5056ResolvedHeatingEquipment.Carrier(actual)||
                label.BoilerInstallation is not null||label.Section18BoilerSelector is not null||
                label.Section18BoilerFamily is not null||label.HeatPumpSourceSinkFamily is not null))
                return null;
            if(actual.DirectEquipmentRows is {} rows)rows.RequireProductionSourceRows(actual);
            else if(!CanMaterializeFrom(actual.Preset,reference))return null;
            // Use the very same released auxiliary row as the live H5056
            // conversion. A partially supplied direct row never falls back.
            if(!H5056ResolvedHeatingEquipment.TryAuxiliaries(actual,out var auxiliary)||
               auxiliary is not {SourceTranscribed:true,HasHydronicHeatingDistributionPump:true}||
               string.IsNullOrWhiteSpace(auxiliary.Source)||!Enum.IsDefined(auxiliary.ComponentAge)||
               !H5056ResolvedHeatingEquipment.TryGeneration(actual,out _)||
               !H5056ResolvedHeatingEquipment.TryDistribution(actual,out _)||
               (actual.DhwTopology?.LossInput??(H5056ResolvedHeatingEquipment.TryDhw(actual,out var stored)?stored:null)) is not {} water||
               water.SingleFamilyHouse!=IsEfh(reference)||
               !H5056ResolvedHeatingEquipment.Services(actual).HasFlag(H5056SystemFeature.SpaceHeating)||
               !H5056ResolvedHeatingEquipment.Services(actual).HasFlag(H5056SystemFeature.DomesticHotWater))
                return null;
            // Do not infer the age of an absent hydronic plant from a local
            // stove, direct-electric heater or a different technology.
            if(actual.DhwTopology is {GeneratorConnection:not H5056DhwGeneratorConnection.SharedHeatingGenerator})return null;
            var kind=H5056ResolvedHeatingEquipment.GeneratorKind(actual);
            var carrier=H5056ResolvedHeatingEquipment.Carrier(actual);
            bool boiler=kind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler;
            bool compatible=IsGas(reference)?boiler&&carrier==H5056EnergyCarrier.NaturalGas:
                IsPellet(reference)?boiler&&(carrier is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips):
                kind==H5056GeneratorKind.DistrictHeating&&carrier==H5056EnergyCarrier.DistrictHeat;
            return compatible?new AttributeAuthority(actual,reference,auxiliary):null;
        }
    }

    // A non-hydronic room appliance supplies fuel identity, never an age
    // for a hypothetical central pump. Evaluate the whole age domain.
    public sealed class AgeStudy
    {
        private AgeStudy(H5056HeatingDhwDefinition actual,H5056HeatingDhwPreset reference,H5056AuxiliaryComponentAge age)
        {
            Zone=actual.ZoneId.Value;Reference=reference;Age=age;
        }
        public string Zone {get;}
        public H5056HeatingDhwPreset Reference {get;}
        public H5056AuxiliaryComponentAge Age {get;}
        public static AgeStudy? Create(H5056HeatingDhwDefinition actual,H5056HeatingDhwPreset reference,H5056AuxiliaryComponentAge age)
        {
            if(!Enum.IsDefined(age)||actual.GeneratorClassification is not null||actual.NativeGeneratorIdentity is not null||
               actual.DirectEquipmentRows is not {Auxiliaries:{HasHydronicHeatingDistributionPump:false},
                   Generation:{Route:H5056HeatingGenerationRoute.RoomHeaterOrStove}}||
               actual.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric} water||
               water.LossInput.SingleFamilyHouse!=IsEfh(reference))return null;
            var fuel=H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(actual);
            if(!(IsGas(reference)&&fuel==H5056EnergyCarrier.NaturalGas||
                 IsPellet(reference)&&fuel is (H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips)))
                return null;
            return new(actual,reference,age);
        }
    }

    private static bool HasAttributeAuthority(H5056HeatingDhwDefinition d,bool mixedPellet)
        =>d.ReferenceAgeStudy is {} study
            ?!mixedPellet&&d.ReferenceAuxiliaryAuthority is null&&!d.ActualAuxiliaryPreset.HasValue&&
                study.Reference==d.Preset&&study.Zone==d.ZoneId.Value&&Enum.IsDefined(study.Age)
            :d.ReferenceAuxiliaryAuthority is {} proof
            ?!mixedPellet&&!d.ActualAuxiliaryPreset.HasValue&&proof.Reference==d.Preset&&proof.ZoneId==d.ZoneId.Value&&
                !string.IsNullOrWhiteSpace(proof.ActualSourceId)&&proof.ActualSourceId!=d.SourceId&&Enum.IsDefined(proof.ComponentAge)
            :d.ActualAuxiliaryPreset is {} actual&&(mixedPellet
                ?actual==H5056HeatingDhwPreset.EfhWorstCase&&d.Preset==H5056HeatingDhwPreset.EfhPelletLowTemperature70_55
                :CanMaterializeFrom(actual,d.Preset));

    internal static void RequireDefinition(H5056HeatingDhwDefinition d, double? annexDUnits, bool mixedPellet=false)
    {
        var efh=IsEfh(d.Preset);
        if (!Supports(d.Preset) || !HasAttributeAuthority(d,mixedPellet) || annexDUnits.HasValue || !d.SourceId.StartsWith("REF6E:STORED_REFERENCE:",StringComparison.Ordinal) ||
            d.GeneratorClassification is not null || d.NativeGeneratorIdentity is not null || d.StorageTopology.Count!=0 ||
            d.DhwTopology is not { GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator, LossInput:{SystemUnitCount:1,StorageType:H5056DhwStorageType.IndirectPost1994,StorageLocation:H5056PipeLocation.Unconditioned,StorageConnectionsInsulated:true} } ||
            d.DhwTopology.LossInput.SingleFamilyHouse!=efh || d.DhwTopology.LossInput.LocalStorageUnitCount.HasValue ||
            d.Overrides is not { NominalHeatingPowerKilowatts:>0,NominalDhwPowerKilowatts:>0 } ||
            d.Overrides.HeatingFlowTemperatureCelsius!=(efh?55:60) || d.Overrides.HeatingReturnTemperatureCelsius!=(efh?45:35) ||
            d.HeatingEmissionAuthoring?.EmitterType!=H5056EmitterType.RadiatorOrIndividualHeater || d.HeatingDistributionAuthoring is null ||
            d.UseOibReferenceBoilerCoefficients!=!IsDistrict(d.Preset) || (d.HeatingStorageAuthoring is not null)!=IsPellet(d.Preset))
            throw new InvalidOperationException("REF6E requires an explicit central single-zone stored reference definition.");
    }
    public static H5056AuxiliaryEnergyInput Resolve(H5056HeatingDhwPreset p, bool circulation, H5056AuxiliaryComponentAge age, bool historicalEq236=false, bool districtDesignRuntime=false, bool districtSeparateExchangerPump=false, H5056DistrictDhwPumpTopology referenceTopology=H5056DistrictDhwPumpTopology.None, double? referenceHeatingRatingKw=null)
    {
        if (!Supports(p) || !Enum.IsDefined(age) || historicalEq236 && !IsPellet(p) || (districtDesignRuntime || districtSeparateExchangerPump) && !IsDistrict(p) || districtDesignRuntime && districtSeparateExchangerPump) throw new ArgumentException("Unsupported REF6E auxiliary topology.");
        var pellet=IsPellet(p); var district=IsDistrict(p);
        if ((referenceTopology!=H5056DistrictDhwPumpTopology.None)!=referenceHeatingRatingKw.HasValue || (referenceHeatingRatingKw is double rating && (!district || !double.IsFinite(rating) || rating<=0 || districtDesignRuntime || districtSeparateExchangerPump || historicalEq236)))
            throw new ArgumentException("REF6F isolated independent heating exchanger rating and topology required.");
        var charging=referenceTopology==H5056DistrictDhwPumpTopology.None?(Storage:true,Exchanger:districtSeparateExchangerPump):H5056DistrictReferenceHydraulics.ResolveChargingTopology(referenceTopology);
        return new H5056AuxiliaryEnergyInput(1,true,false,pellet,circulation,charging.Storage,charging.Exchanger,false,
            district?H5056AuxiliaryBurnerFanType.None:pellet?H5056AuxiliaryBurnerFanType.SolidFuel:H5056AuxiliaryBurnerFanType.GasOrOil,
            pellet?H5056AuxiliaryBiomassFeedType.Blower:H5056AuxiliaryBiomassFeedType.None,age,false,
            "")
            {SharedBlower=pellet&&!historicalEq236,HistoricalEq236=historicalEq236,DistrictDesignRuntime=districtDesignRuntime,DistrictHeatingExchangerRatingKw=referenceHeatingRatingKw,
             Source=referenceTopology==H5056DistrictDhwPumpTopology.None ? "REF6E OIB central reference: explicit hydronic, indirect-storage charge, circulation and buffer topology; district charging loop candidate; auxiliary age inherited from actual; " +
                (district?(districtSeparateExchangerPump?"separate exchanger pump witness; ":districtDesignRuntime?"design heating rating hydronic timebase witness; ":"integrated single charging loop; "):"") +
                (pellet?(historicalEq236?"historical 2024 Eq172 nominal-DHW binding + literal split (not 2025 authority)":"one shared blower Eq253, heating ledger owner; no duplicate Eq236") : "no biomass feed") : $"REF6F Eq80 independent PH,WT candidate={referenceHeatingRatingKw:R} kW; DHW charge topology={referenceTopology}; source admission HOLD"};
    }
}
