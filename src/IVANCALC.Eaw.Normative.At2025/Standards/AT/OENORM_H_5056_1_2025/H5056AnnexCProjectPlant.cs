namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Independently declared constant electrical input and calendar hours. No fitted defaults.</summary>
public sealed record H5056AnnexCProjectPump(string PhysicalId, double ElectricalKw,
    IReadOnlyList<double> MonthlyHours, string EvidenceId)
{
    internal void Validate(bool continuous = false)
    {
        if (string.IsNullOrWhiteSpace(PhysicalId) || string.IsNullOrWhiteSpace(EvidenceId) ||
            !double.IsFinite(ElectricalKw) || ElectricalKw <= 0 || MonthlyHours is null || MonthlyHours.Count != 12 ||
            MonthlyHours.Select((h,i) => !double.IsFinite(h) || h < 0 || h > 24*DateTime.DaysInMonth(2025,i+1) ||
                continuous && h != 24*DateTime.DaysInMonth(2025,i+1)).Any(x=>x))
            throw new InvalidOperationException("REF8D: declared constant-power pump and calendar required.");
    }
    public double EnergyKWh(int m) => H5056NormativeEquationKernel.Eq243HydronicHeatingPumpAuxiliary(ElectricalKw,MonthlyHours[m]);
}

/// <summary>Opt-in one central secondary exchanger, one indirect DHW store, three distinct pumps.
/// Installed ratings are capacity evidence, NOT replacements for normative Pkom,WT.
/// This project route is comparative until independent whole-system qualification.</summary>
public sealed record H5056AnnexCProjectPlant(string ExchangerId, double InstalledExchangerKw,
    string StoreId, double InstalledDhwChargingKw, H5056AnnexCProjectPump HeatingPump,
    H5056AnnexCProjectPump CirculationPump, H5056AnnexCProjectPump StorageChargingPump,
    string EquipmentEvidenceId)
{
    // The delivered heat class is a project input, not a property inferred from the preset.
    // No national conversion is performed without this declaration and its provenance.
    public H5056DistrictSupplyClass? NationalSupplyClass { get; init; }
    public string? NationalSupplyEvidenceId { get; init; }
    public const string ProfileId="REF8D_ANNEXC_PROJECT_COMPARISON_ONLY";
    public void Validate(H5056HeatingDhwDefinition d)
    {
        ArgumentNullException.ThrowIfNull(d);ArgumentNullException.ThrowIfNull(HeatingPump);
        ArgumentNullException.ThrowIfNull(CirculationPump);ArgumentNullException.ThrowIfNull(StorageChargingPump);
        HeatingPump.Validate();CirculationPump.Validate(true);StorageChargingPump.Validate();
        if (NationalSupplyClass.HasValue != !string.IsNullOrWhiteSpace(NationalSupplyEvidenceId) ||
            (NationalSupplyClass is { } supply && !Enum.IsDefined(supply)))
            throw new InvalidOperationException("REF8E: national district supply classification and provenance must be declared together.");
        var ids=new[]{ExchangerId,StoreId,HeatingPump.PhysicalId,CirculationPump.PhysicalId,StorageChargingPump.PhysicalId};
        if(ids.Any(string.IsNullOrWhiteSpace)||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length||
            string.IsNullOrWhiteSpace(EquipmentEvidenceId)||!double.IsFinite(InstalledExchangerKw)||InstalledExchangerKw<=0||
            !double.IsFinite(InstalledDhwChargingKw)||InstalledDhwChargingKw<=0||InstalledDhwChargingKw>InstalledExchangerKw||
            d.Preset!=H5056HeatingDhwPreset.MfhDistrictHeating||d.DhwTopology is not {GeneratorConnection:H5056DhwGeneratorConnection.SharedHeatingGenerator} tw||
            tw.GeneratorPhysicalId!=ExchangerId||d.StorageTopology.Count!=1||d.StorageTopology[0].PhysicalStorageId!=StoreId||
            d.StorageTopology[0].ServiceRole!=H5056StorageServiceRole.DomesticHotWater||d.StorageTopology[0].VolumeLitres!=tw.LossInput.StorageVolumeLitres||
            d.StorageTopology[0].LocationId!=tw.LossInput.StorageLocation.ToString()||
            string.IsNullOrWhiteSpace(d.StorageTopology[0].StorageTypeId)||
            d.HeatingDistributionAuthoring is not {SharedTwoPipeDistribution:true,DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:>0,
                BranchInsulation:not null,BranchFittingsInsulated:not null,DesignFlowTemperatureCelsius:>0,DesignReturnTemperatureCelsius:>0}||
            d.HeatingEmissionAuthoring is not {RoomControlType:not null,EmitterType:H5056EmitterType.RadiatorOrIndividualHeater,HeatingCostAccountingType:not null}||
            string.IsNullOrWhiteSpace(d.HeatingEmissionAuthoring.SourceId)||
            d.HeatingEmissionAuthoring.RoomControlType==H5056RoomControlType.NotApplicable||
            d.HeatingEmissionAuthoring.HeatingCostAccountingType==H5056HeatingCostAccountingType.NotApplicable||
            d.HeatingDistributionAuthoring.DesignFlowTemperatureCelsius<=d.HeatingDistributionAuthoring.DesignReturnTemperatureCelsius||
            d.DwellingUnitContext is not null||d.HeatingStorageAuthoring is not null||d.GeneratorClassification is not null||d.NativeGeneratorIdentity is not null||
            d.Overrides is not null||d.ActualDhwServiceRating is not null||d.PhysicalHeatPumpServices is not null||d.UseOibReferenceBoilerCoefficients||
            d.ActualAuxiliaryPreset.HasValue||d.DistrictHeatingExchangerRatingKw.HasValue||d.SolarStorageLossOwnership is not null||
            d.SurfaceHeatingEnvelopeAssociations.Count!=0||d.PhotovoltaicPeakPowerPartition is not null||d.ReconcilePositiveH5050DemandWithZeroHeatingFraction)
            throw new InvalidOperationException("REF8D: one declared secondary exchanger, indirect store, three exclusive pumps and explicit heating circuit required.");
    }
    public void RequireCapacity(int m,double heatingKWh,double dhwKWh)
    {
        // Necessary monthly energy-capacity screening only; not an hourly peak-power proof.
        var h=24*DateTime.DaysInMonth(2025,m+1);
        if(!double.IsFinite(heatingKWh)||!double.IsFinite(dhwKWh)||heatingKWh<0||dhwKWh<0||
            heatingKWh>InstalledExchangerKw*HeatingPump.MonthlyHours[m]+1e-8||
            dhwKWh>InstalledDhwChargingKw*StorageChargingPump.MonthlyHours[m]+1e-8||
            heatingKWh+dhwKWh>InstalledExchangerKw*h+1e-8)
            throw new InvalidOperationException($"REF8D: installed exchanger or declared service calendar insufficient in month {m+1}.");
    }
}
