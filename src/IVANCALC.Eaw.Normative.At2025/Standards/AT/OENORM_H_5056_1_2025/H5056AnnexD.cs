using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Normative H 5056-1 Annex-D context. For decentralised systems with multiple dwelling units,
/// HWB and WWWB are divided by the actual dwelling-unit count when known, otherwise by the
/// normative virtual count n = BGF/125 m². The complete HEB route is calculated for the mean
/// unit and every extensive result is multiplied by n. Equipment multiplicity remains topology
/// metadata and is never used as the Annex-D dwelling-unit count.
/// </summary>
public sealed record H5056AnnexDAggregationDiagnostics(
    double UnitCount,
    string UnitCountBasis,
    double WholeBuildingGrossFloorAreaSquareMetres,
    double MeanUnitGrossFloorAreaSquareMetres,
    double WholeBuildingReferenceFloorAreaSquareMetres,
    double MeanUnitReferenceFloorAreaSquareMetres,
    MonthlyValues<EnergyKWh> WholeBuildingHeatingDemand,
    MonthlyValues<EnergyKWh> MeanUnitHeatingDemand,
    MonthlyValues<EnergyKWh> WholeBuildingDhwDemand,
    MonthlyValues<EnergyKWh> MeanUnitDhwDemand,
    MonthlyValues<EnergyKWh> MeanUnitHeatingEnergyDemand,
    MonthlyValues<EnergyKWh> AggregatedHeatingEnergyDemand,
    double MaxAggregationIdentityDeltaKilowattHours,
    string Source)
{
    public int EquipmentMultiplicity { get; init; } = 1;
}

public static class H5056AnnexDProfiles
{
    public const string MeanUnitFullHeb = "AT2025-H5056-ANNEX-D-MEAN-UNIT-FULL-HEB-v1";
    public const string ExactMeanAreaFromWholeBuilding = "AT2025-H5056-ANNEX-D-EXACT-MEAN-AREA-FROM-WHOLE-BUILDING-v1";
    public const string ActualOrVirtualDwellingUnitCount = "AT2025-H5056-ANNEX-D-ACTUAL-OR-VIRTUAL-DWELLING-UNIT-COUNT-v2";
    public const string LocalRoomHeaterNoHydronicDistribution = "AT2025-H5056-DECENTRAL-ROOM-HEATER-NO-HYDRONIC-DISTRIBUTION-v1";
    public const string PointOfUseDhwBranchOnly = "AT2025-H5056-DECENTRAL-DHW-POINT-OF-USE-BRANCH-ONLY-v1";
}

public static class H5056AnnexD
{
    public const string InterpretationId = H5056AnnexDProfiles.MeanUnitFullHeb;

    public sealed record Resolution(bool Applies, double UnitCount, string UnitCountBasis, int EquipmentMultiplicity);

    public static Resolution ResolveUnitCount(
        H5056HeatingDhwPreset preset,
        BuildingDefinition building,
        H5056DwellingUnitContext? context,
        double wholeBuildingGrossFloorAreaSquareMetres)
        => ResolveUnits(ResolveEquipmentMultiplicity(preset),building,context,wholeBuildingGrossFloorAreaSquareMetres);

    public static Resolution ResolveInstalledUnits(H5056HeatingDhwDefinition definition,BuildingDefinition building,
        double wholeBuildingGrossFloorAreaSquareMetres)
    {
        var count=InstalledMultiplicity(definition);
        if(count>1&&definition.DirectEquipmentRows is not null)
        {
            // Group ownership must agree on both service paths before scaling
            // the mean-unit result. Never multiply one generator by path count.
            var network=H505xTechnicalSystemBootstrap.Materialize(new[]{definition});
            var topology=EawTechnicalSystemTopologyResolver.Resolve(network.Model);
            var heating=EawCanonicalGeneratorDispatch.Bind(topology,topology.Paths.Single(p=>p.Service==EawTechnicalService.SpaceHeating));
            var water=EawCanonicalGeneratorDispatch.Bind(topology,topology.Paths.Single(p=>p.Service==EawTechnicalService.DomesticHotWater));
            var heatId=heating.RequireSingleGenerator();
            var waterId=water.RequireSingleGenerator();
            var owners=new[]{heatId,waterId}.Distinct().ToArray();
            if(!network.IsValid||owners.Length!=network.Model.GeneratorUnits.Count||
               H5056ActualReferenceMethod.IsRoom(definition)!=(heatId!=waterId)||
               network.Model.GeneratorUnits.Any(g=>!owners.Contains(g.Id)||g.EquipmentMultiplicity!=count)||
               network.Model.StorageUnits.Any(s=>s.Services.HasFlag(EawTechnicalService.DomesticHotWater)&&s.EquipmentMultiplicity!=count))
                throw new InvalidOperationException("Annex D physical ownership or equipment count differs between services.");
            count=network.Model.GeneratorUnits.Single(g=>g.Id==heatId).EquipmentMultiplicity!.Value;
        }
        return ResolveUnits(count,building,definition.DwellingUnitContext,wholeBuildingGrossFloorAreaSquareMetres);
    }

    // Equipment inventory is integral. Annex D actual or virtual dwelling
    // weighting is applied separately, once per mean-unit calculation.
    public static int InstalledMultiplicity(H5056HeatingDhwDefinition definition)
    {
        if(definition.DirectEquipmentRows is not {} rows)return ResolveEquipmentMultiplicity(definition.Preset);
        rows.RequireFamily(definition);
        var counts=new[]{rows.Generation?.SystemUnitCount,rows.Distribution?.SystemUnitCount,
            rows.Dhw?.SystemUnitCount,rows.Auxiliaries?.SystemUnitCount}.OfType<int>().Distinct().ToArray();
        if(counts.Length>1||counts.Any(count=>count<=0))
            throw new InvalidOperationException("Inconsistent installed H5056 equipment multiplicities.");
        return counts.Length==0?1:counts[0];
    }

    private static Resolution ResolveUnits(int equipmentMultiplicity,BuildingDefinition building,
        H5056DwellingUnitContext? context,double wholeBuildingGrossFloorAreaSquareMetres)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (!double.IsFinite(wholeBuildingGrossFloorAreaSquareMetres) || wholeBuildingGrossFloorAreaSquareMetres <= 0.0)
            throw new ArgumentOutOfRangeException(nameof(wholeBuildingGrossFloorAreaSquareMetres));

        var applies = equipmentMultiplicity > 1;
        if (!applies) return new(false, 1.0, "Annex D not applicable to centralized/single-unit topology", equipmentMultiplicity);

        context = (context ?? new H5056DwellingUnitContext(null)).Validate();
        if (context.ActualDwellingUnits is { } explicitActual)
            return new(true, explicitActual, "Explicit H 5056 dwelling-unit context", equipmentMultiplicity);
        if (building.NumberOfDwellingUnits is { } projectActual)
            return new(true, projectActual, "BuildingDefinition.NumberOfDwellingUnits", equipmentMultiplicity);
        if (!context.AllowVirtualUnitCountWhenActualMissing)
            throw new InvalidOperationException("EAW-H5056-ANNEXD-002: Annex D applies but no actual dwelling-unit count is available and virtual BGF/125 resolution is disabled.");

        // Annex D (2019, 2024, 2025) fixes the virtual dwelling area at 125 m².
        // Retain the serialized field for compatibility, but never silently use another divisor.
        const double referenceArea = 125.0;
        if (context.VirtualUnitReferenceAreaSquareMetres != referenceArea)
            throw new InvalidOperationException("EAW-H5056-ANNEXD-003: normative virtual dwelling area must be exactly 125 m².");
        var virtualN = wholeBuildingGrossFloorAreaSquareMetres / referenceArea;
        ValidateN(virtualN);
        return new(true, virtualN, $"Virtual dwelling-unit count BGF/{referenceArea:G17} m²", equipmentMultiplicity);
    }

    public static int ResolveEquipmentMultiplicity(H5056HeatingDhwPreset preset)
    {
        var counts = new List<int>();
        if (H5056HeatingGenerationCatalog.TryResolve(preset, out var generation)) counts.Add(generation.SystemUnitCount);
        if (H5056HeatingDistributionCatalog.TryResolve(preset, out var distribution)) counts.Add(distribution.SystemUnitCount);
        if (H5056DhwLossCatalog.TryResolve(preset, out var dhw)) counts.Add(dhw.SystemUnitCount);
        if (H5056AuxiliaryEnergyCatalog.TryResolve(preset, out var auxiliary)) counts.Add(auxiliary.SystemUnitCount);
        var distinct = counts.Where(x => x > 0).Distinct().ToArray();
        if (distinct.Length > 1)
            throw new InvalidOperationException($"EAW-H5056-ANNEXD-001: inconsistent H 5056 equipment multiplicities for {preset}: {string.Join(",", distinct)}.");
        return distinct.Length == 1 ? distinct[0] : 1;
    }

    public static H5056ZonePreBalanceResult ToMeanUnit(H5056ZonePreBalanceResult pre, double n)
    {
        ValidateN(n);
        if (n == 1) return pre;
        var b = pre.RecoverableDhwBreakdown;
        return pre with
        {
            GrossFloorAreaSquareMetres = pre.GrossFloorAreaSquareMetres / n,
            ReferenceFloorAreaSquareMetres = pre.ReferenceFloorAreaSquareMetres / n,
            UsefulDhwHeatDemandKilowattHours = Scale(pre.UsefulDhwHeatDemandKilowattHours, 1.0 / n),
            RecoverableDhwLossesKilowattHours = Scale(pre.RecoverableDhwLossesKilowattHours, 1.0 / n),
            RecoverableDhwBreakdown = b with
            {
                ReferenceFloorAreaSquareMetres = b.ReferenceFloorAreaSquareMetres / n,
                EmissionControlEquivalentPowerWatts = b.EmissionControlEquivalentPowerWatts / n,
                BranchLineEquivalentPowerWatts = b.BranchLineEquivalentPowerWatts / n,
                ConditionedDistributionAndRiserEquivalentPowerWatts = b.ConditionedDistributionAndRiserEquivalentPowerWatts / n,
                StorageRecoverableAnnualKilowattHours = b.StorageRecoverableAnnualKilowattHours / n,
                TotalRecoverableEquivalentPowerWatts = b.TotalRecoverableEquivalentPowerWatts / n,
            },
            SourceId = pre.SourceId + $"; {InterpretationId}; mean unit 1/{n}"
        };
    }

    public static ZoneMonthlyDemandResult ToMeanUnit(ZoneMonthlyDemandResult b, double n)
    {
        ValidateN(n);
        if (n == 1) return b;
        var f = 1.0 / n;
        return b with
        {
            HeatTransferHeating = Scale(b.HeatTransferHeating, f),
            HeatTransferCooling = Scale(b.HeatTransferCooling, f),
            HeatGainsHeating = Scale(b.HeatGainsHeating, f),
            HeatGainsCooling = Scale(b.HeatGainsCooling, f),
            HeatingDemand = Scale(b.HeatingDemand, f),
            CoolingDemand = Scale(b.CoolingDemand, f),
            AnnualHeatingDemandKilowattHours = b.AnnualHeatingDemandKilowattHours * f,
            AnnualCoolingDemandKilowattHours = b.AnnualCoolingDemandKilowattHours * f,
        };
    }

    internal static H5056FullSystemCalculation Aggregate(H5056FullSystemCalculation unit, double n, int equipmentMultiplicity)
    {
        ValidateN(n);
        if (n == 1) return unit;
        var ledger = unit.Ledger;
        var scaledLedger = new H5056MonthlySystemLedger(
            Scale(ledger.DhwEmissionLosses,n), Scale(ledger.DhwDistributionLosses,n), Scale(ledger.DhwStorageLosses,n), Scale(ledger.DhwGenerationLosses,n),
            Scale(ledger.HeatingEmissionLosses,n), Scale(ledger.HeatingDistributionLosses,n), Scale(ledger.HeatingStorageLosses,n), Scale(ledger.HeatingGenerationLosses,n),
            Scale(ledger.HeatPumpEnvironmentalYieldHeating,n), Scale(ledger.HeatPumpEnvironmentalYieldDhw,n),
            Scale(ledger.GenerationFinalEnergyElectricityHeating,n), Scale(ledger.GenerationFinalEnergyElectricityDhw,n),
            Scale(ledger.GenerationFinalEnergyGaseousHeating,n), Scale(ledger.GenerationFinalEnergyGaseousDhw,n),
            Scale(ledger.GenerationFinalEnergySolidBiogenicHeating,n), Scale(ledger.GenerationFinalEnergySolidBiogenicDhw,n),
            Scale(ledger.SolarThermalYieldHeating,n), Scale(ledger.SolarThermalYieldDhw,n),
            Scale(ledger.AuxiliaryEnergyHeating,n), Scale(ledger.AuxiliaryEnergyDhw,n),
            Scale(ledger.PhotovoltaicGrossYield,n), ledger.PhotovoltaicUsableYield is null ? null : Scale(ledger.PhotovoltaicUsableYield,n), Scale(ledger.ChpElectricalYield,n), Scale(ledger.HumidificationFinalEnergy,n))
        {
            AirHeatingLosses = Scale(ledger.AirHeatingLosses, n),
            AirHeatingRecoverableLosses = Scale(ledger.AirHeatingRecoverableLosses, n),
            AirHeatingDirectSupply = Scale(ledger.AirHeatingDirectSupply, n),
            AirHeatingIndirectSupply = Scale(ledger.AirHeatingIndirectSupply, n),
            FrostProtectionFinalEnergyElectricity = Scale(ledger.FrostProtectionFinalEnergyElectricity, n),
            AirHeatingSourceClosed = ledger.AirHeatingSourceClosed,
            AirHeatingSourceNote = ledger.AirHeatingSourceNote,
            HumidificationFinalEnergyElectricity = Scale(ledger.HumidificationFinalEnergyElectricity, n),
            HumidificationFinalEnergyGaseousFossil = Scale(ledger.HumidificationFinalEnergyGaseousFossil, n),
            HumidificationFinalEnergyLiquidFossil = Scale(ledger.HumidificationFinalEnergyLiquidFossil, n),
            HumidificationFinalEnergyDistrictSteam = Scale(ledger.HumidificationFinalEnergyDistrictSteam, n),
            HumidificationSourceClosed = ledger.HumidificationSourceClosed,
            HumidificationSourceNote = ledger.HumidificationSourceNote,
            GenerationFinalEnergyHydrogenHeating = Scale(ledger.GenerationFinalEnergyHydrogenHeating, n),
            GenerationFinalEnergyHydrogenDhw = Scale(ledger.GenerationFinalEnergyHydrogenDhw, n),
            GenerationFinalEnergyLiquidFossilHeating = Scale(ledger.GenerationFinalEnergyLiquidFossilHeating, n),
            GenerationFinalEnergyLiquidFossilDhw = Scale(ledger.GenerationFinalEnergyLiquidFossilDhw, n),
            PhotovoltaicDirectUse = Scale(ledger.PhotovoltaicDirectUse, n),
            PhotovoltaicStorageDischarge = Scale(ledger.PhotovoltaicStorageDischarge, n),
            PhotovoltaicExport = Scale(ledger.PhotovoltaicExport, n),
            ElectricalStoragePresent = ledger.ElectricalStoragePresent,
            ElectricalStorageParametersSourceClosed = ledger.ElectricalStorageParametersSourceClosed,
            RenewableRouteProfileId = ledger.RenewableRouteProfileId,
            RenewableRouteSourceNote = ledger.RenewableRouteSourceNote,
            PhotovoltaicAllocation = Scale(ledger.PhotovoltaicAllocation, n),
        };

        return unit with
        {
            HeatingEnergyDemand = Scale(unit.HeatingEnergyDemand,n),
            HeatingTechnologyEnergyDemand = Scale(unit.HeatingTechnologyEnergyDemand,n),
            Ledger = scaledLedger,
            CoverageNote = unit.CoverageNote + $" Annex D: complete mean-unit HEB multiplied by n={n}.",
            HeatingGeneration = Scale(unit.HeatingGeneration,n,equipmentMultiplicity),
            RequiredHeatingGeneratorInletKilowattHours = unit.RequiredHeatingGeneratorInletKilowattHours is null
                ? null : Scale(unit.RequiredHeatingGeneratorInletKilowattHours,n),
            DhwLosses = Scale(unit.DhwLosses,n,equipmentMultiplicity),
            AuxiliaryEnergy = Scale(unit.AuxiliaryEnergy,n),
            FinalBalance = Scale(unit.FinalBalance,n),
            HeatingDistribution = unit.HeatingDistribution is null ? null : unit.HeatingDistribution with
            {
                Months = unit.HeatingDistribution.Months.Select(m => m with {
                    TotalDistributionLossKilowattHours = m.TotalDistributionLossKilowattHours*n,
                    ConditionedDistributionLossKilowattHours = m.ConditionedDistributionLossKilowattHours*n,
                    PipeAudit = m.PipeAudit is { } p ? p with {
                        ConditionedConductanceWattsPerKelvin=p.ConditionedConductanceWattsPerKelvin*n,
                        UnconditionedConductanceWattsPerKelvin=p.UnconditionedConductanceWattsPerKelvin*n,
                        ConditionedPipePowerWatts=p.ConditionedPipePowerWatts*n,
                        UnconditionedPipePowerWatts=p.UnconditionedPipePowerWatts*n } : null }).ToArray(),
                Source = unit.HeatingDistribution.Source + $"; Annex D aggregate n={n} (intensive circuit states unchanged)"
            },
            AirHeating = unit.AirHeating is null ? null : H5056AirHeatingCalculator.Scale(unit.AirHeating, n),
            HeatingStorage = unit.HeatingStorage is null ? null : unit.HeatingStorage with
            {
                TotalMonthlyLosses = Scale(unit.HeatingStorage.TotalMonthlyLosses, n),
                ConditionedMonthlyLosses = Scale(unit.HeatingStorage.ConditionedMonthlyLosses, n),
                UnconditionedMonthlyLosses = Scale(unit.HeatingStorage.UnconditionedMonthlyLosses, n),
                Source = unit.HeatingStorage.Source + $"; Annex D aggregate n={n} (storage volume and coefficients remain mean-unit intensive state)"
            },
        };
    }

    private static H5056PhotovoltaicAllocationLedger? Scale(H5056PhotovoltaicAllocationLedger? source, double factor)
    {
        if (source is null) return null;
        return source with
        {
            GrossSolargebot = Scale(source.GrossSolargebot, factor),
            GrossCompensation = Scale(source.GrossCompensation, factor),
            GrossOptimization = Scale(source.GrossOptimization, factor),
            AdmissibleDirectUse = Scale(source.AdmissibleDirectUse, factor),
            StorageCharge = Scale(source.StorageCharge, factor),
            StorageDischarge = Scale(source.StorageDischarge, factor),
            Export = Scale(source.Export, factor),
        };
    }

    public static MonthlyValues<T> Scale<T>(MonthlyValues<T> v, double factor) where T : struct, IMonthlyUnit =>
        new(v.ToArray().Select(x => x * factor));

    private static H5056HeatingGenerationDiagnostics? Scale(H5056HeatingGenerationDiagnostics? d, double n, int equipmentMultiplicity)
    {
        if (d is null) return null;
        return d with
        {
            SystemUnitCount = equipmentMultiplicity,
            Source = d.Source + $"; Annex D aggregate n={n}",
            RequiredHeatingEnergy = Scale(d.RequiredHeatingEnergy,n),
            RequiredDhwEnergy = Scale(d.RequiredDhwEnergy,n),
            Months = d.Months.Select(m => m with
            {
                RequiredHeatingKilowattHours = m.RequiredHeatingKilowattHours*n,
                RequiredDhwKilowattHours = m.RequiredDhwKilowattHours*n,
                RoomHeaterBasisQhStarKilowattHours = m.RoomHeaterBasisQhStarKilowattHours*n,
                RequiredCombinedKilowattHours = m.RequiredCombinedKilowattHours*n,
                BoilerOrHeatExchangerLossKilowattHours = m.BoilerOrHeatExchangerLossKilowattHours*n,
                SecondaryHeatExchangerLossKilowattHours = m.SecondaryHeatExchangerLossKilowattHours*n,
                TertiaryHeatExchangerLossKilowattHours = m.TertiaryHeatExchangerLossKilowattHours*n,
                HeatingCyclingLossKilowattHours = m.HeatingCyclingLossKilowattHours*n,
                DhwCyclingLossKilowattHours = m.DhwCyclingLossKilowattHours*n,
                CombinedCyclingLossKilowattHours = m.CombinedCyclingLossKilowattHours*n,
                HeatingGenerationLossKilowattHours = m.HeatingGenerationLossKilowattHours*n,
                DhwGenerationLossKilowattHours = m.DhwGenerationLossKilowattHours*n,
                CombinedGenerationLossBeforeAllocationKilowattHours = m.CombinedGenerationLossBeforeAllocationKilowattHours*n,
                EffectiveUnitMultiplier = m.EffectiveUnitMultiplier*n,
                CombinedLossAllocationIdentityDeltaKilowattHours = m.CombinedLossAllocationIdentityDeltaKilowattHours*n,
            }).ToArray()
        };
    }

    private static H5056DhwLossDiagnostics? Scale(H5056DhwLossDiagnostics? d, double n, int equipmentMultiplicity)
    {
        if (d is null) return null;
        return d with
        {
            PipeLedger = d.PipeLedger?.Select(m => m.Scale(n)).ToArray(),
            SystemUnitCount = equipmentMultiplicity,
            TotalReferenceFloorAreaSquareMetres = d.TotalReferenceFloorAreaSquareMetres*n,
            EmissionLosses = Scale(d.EmissionLosses,n),
            ConditionedDistributionLosses = Scale(d.ConditionedDistributionLosses,n),
            UnconditionedDistributionLosses = Scale(d.UnconditionedDistributionLosses,n),
            BranchTemperatureChangeLosses = Scale(d.BranchTemperatureChangeLosses,n),
            DistributionLosses = Scale(d.DistributionLosses,n),
            ConditionedStorageLosses = Scale(d.ConditionedStorageLosses,n),
            UnconditionedStorageLosses = Scale(d.UnconditionedStorageLosses,n),
            StorageLosses = Scale(d.StorageLosses,n),
            RecoverableLosses = Scale(d.RecoverableLosses,n),
            TwoPipe = d.TwoPipe is null ? null : d.TwoPipe with
            {
                GrossServiceMonths = d.TwoPipe.GrossServiceMonths?.Select(m=>m.Scale(n)).ToArray(),
                FullTimeConditionedSharedLosses = Scale(d.TwoPipe.FullTimeConditionedSharedLosses,n),
                FullTimeUnconditionedSharedLosses = Scale(d.TwoPipe.FullTimeUnconditionedSharedLosses,n),
                WeightedConditionedSharedLosses = Scale(d.TwoPipe.WeightedConditionedSharedLosses,n),
                WeightedUnconditionedSharedLosses = Scale(d.TwoPipe.WeightedUnconditionedSharedLosses,n),
                Source = d.TwoPipe.Source + $"; Annex D aggregate n={n}"
            },
            Source = d.Source + $"; Annex D aggregate n={n}"
        };
    }

    private static H5056AuxiliaryEnergyDiagnostics? Scale(H5056AuxiliaryEnergyDiagnostics? d, double n)
    {
        if (d is null) return null;
        return d with
        {
            Source = d.Source + $"; Annex D aggregate n={n}",
            DhwDistributionAuxiliary = Scale(d.DhwDistributionAuxiliary,n),
            DhwStorageAuxiliary = Scale(d.DhwStorageAuxiliary,n),
            DhwHeatExchangerAuxiliary = Scale(d.DhwHeatExchangerAuxiliary,n),
            DhwGenerationAuxiliary = Scale(d.DhwGenerationAuxiliary,n),
            DhwTotalAuxiliary = Scale(d.DhwTotalAuxiliary,n),
            HeatingEmissionAuxiliary = Scale(d.HeatingEmissionAuxiliary,n),
            HeatingHydronicDistributionAuxiliary = Scale(d.HeatingHydronicDistributionAuxiliary,n),
            HeatingAirDistributionAuxiliary = Scale(d.HeatingAirDistributionAuxiliary,n),
            HeatingStorageAuxiliary = Scale(d.HeatingStorageAuxiliary,n),
            HeatingGenerationAuxiliary = Scale(d.HeatingGenerationAuxiliary,n),
            HeatingTotalAuxiliary = Scale(d.HeatingTotalAuxiliary,n),
            HeatPumpAuxiliary = Scale(d.HeatPumpAuxiliary,n),
            SolarAuxiliary = Scale(d.SolarAuxiliary,n),
            TotalSection13Auxiliary = Scale(d.TotalSection13Auxiliary,n),
            DhwDistributionRecoveryCredit = Scale(d.DhwDistributionRecoveryCredit,n),
            DhwHeatExchangerRecoveryCredit = Scale(d.DhwHeatExchangerRecoveryCredit,n),
            HeatingPumpRecoveredHeat = Scale(d.HeatingPumpRecoveredHeat,n),
            DhwPumpRecoveredHeat = Scale(d.DhwPumpRecoveredHeat,n),
            Months = d.Months.Select(m => m with
            {
                DhwDistributionAuxiliaryKilowattHours=m.DhwDistributionAuxiliaryKilowattHours*n,
                DhwStorageAuxiliaryKilowattHours=m.DhwStorageAuxiliaryKilowattHours*n,
                DhwHeatExchangerAuxiliaryKilowattHours=m.DhwHeatExchangerAuxiliaryKilowattHours*n,
                DhwBoilerAuxiliaryKilowattHours=m.DhwBoilerAuxiliaryKilowattHours*n,
                DhwOilPreheatingAuxiliaryKilowattHours=m.DhwOilPreheatingAuxiliaryKilowattHours*n,
                DhwBiomassFeedAuxiliaryKilowattHours=m.DhwBiomassFeedAuxiliaryKilowattHours*n,
                DhwTotalAuxiliaryKilowattHours=m.DhwTotalAuxiliaryKilowattHours*n,
                HeatingEmissionAuxiliaryKilowattHours=m.HeatingEmissionAuxiliaryKilowattHours*n,
                HeatingHydronicDistributionAuxiliaryKilowattHours=m.HeatingHydronicDistributionAuxiliaryKilowattHours*n,
                HeatingAirDistributionAuxiliaryKilowattHours=m.HeatingAirDistributionAuxiliaryKilowattHours*n,
                HeatingStorageAuxiliaryKilowattHours=m.HeatingStorageAuxiliaryKilowattHours*n,
                HeatingBoilerAuxiliaryKilowattHours=m.HeatingBoilerAuxiliaryKilowattHours*n,
                HeatingOilPreheatingAuxiliaryKilowattHours=m.HeatingOilPreheatingAuxiliaryKilowattHours*n,
                HeatingBiomassFeedAuxiliaryKilowattHours=m.HeatingBiomassFeedAuxiliaryKilowattHours*n,
                HeatingTotalAuxiliaryKilowattHours=m.HeatingTotalAuxiliaryKilowattHours*n,
                HeatPumpAuxiliaryKilowattHours=m.HeatPumpAuxiliaryKilowattHours*n,
                SolarAuxiliaryKilowattHours=m.SolarAuxiliaryKilowattHours*n,
                TotalSection13AuxiliaryKilowattHours=m.TotalSection13AuxiliaryKilowattHours*n,
                DhwDistributionRecoveryCreditKilowattHours=m.DhwDistributionRecoveryCreditKilowattHours*n,
                DhwHeatExchangerRecoveryCreditKilowattHours=m.DhwHeatExchangerRecoveryCreditKilowattHours*n,
                HeatingPumpRecoveredHeatKilowattHours=m.HeatingPumpRecoveredHeatKilowattHours*n,
                DhwPumpRecoveredHeatKilowattHours=m.DhwPumpRecoveredHeatKilowattHours*n,
                DhwHeatingPeriodPumpRecoveryMinimumKilowattHours=m.DhwHeatingPeriodPumpRecoveryMinimumKilowattHours*n,
                DhwHeatingPeriodPumpRecoveryMaximumKilowattHours=m.DhwHeatingPeriodPumpRecoveryMaximumKilowattHours*n,
                HeatingPumpPowerKilowatts=m.HeatingPumpPowerKilowatts*n,
                DhwChargingPowerKilowatts=m.DhwChargingPowerKilowatts*n,
            }).ToArray()
        };
    }

    private static H5056FinalBalanceDiagnostics? Scale(H5056FinalBalanceDiagnostics? d, double n)
    {
        if (d is null) return null;
        return d with
        {
            HeatingComponentKilowattHours=Scale(d.HeatingComponentKilowattHours,n),
            DhwComponentKilowattHours=Scale(d.DhwComponentKilowattHours,n),
            BaseBuildingGainsKilowattHours=Scale(d.BaseBuildingGainsKilowattHours,n),
            RecoverableHeatingLossesKilowattHours=Scale(d.RecoverableHeatingLossesKilowattHours,n),
            DhwDistributionAuxiliaryRecoveryKilowattHours=Scale(d.DhwDistributionAuxiliaryRecoveryKilowattHours,n),
            DhwHeatExchangerAuxiliaryRecoveryKilowattHours=Scale(d.DhwHeatExchangerAuxiliaryRecoveryKilowattHours,n),
            RecoverableSolarPipeLossesKilowattHours=Scale(d.RecoverableSolarPipeLossesKilowattHours,n),
            AirHeatingLossesKilowattHours=Scale(d.AirHeatingLossesKilowattHours,n),
            RecoverableAirHeatingLossesKilowattHours=Scale(d.RecoverableAirHeatingLossesKilowattHours,n),
            UsefulAirHeatingKilowattHours=Scale(d.UsefulAirHeatingKilowattHours,n),
            AirHeatingCorrectionKilowattHours=Scale(d.AirHeatingCorrectionKilowattHours,n),
            ServiceBalanceMonths=d.ServiceBalanceMonths?.Select(m=>m with {
                SignedHeatTransfer=m.SignedHeatTransfer*n, BaseGains=m.BaseGains*n,
                PreBalanceDhwRecovery=m.PreBalanceDhwRecovery*n, FinalDhwRecovery=m.FinalDhwRecovery*n,
                UsefulDhw=m.UsefulDhw*n, RequiredHeating=m.RequiredHeating*n, RequiredDhw=m.RequiredDhw*n,
                DirectAirHeatingSupply=m.DirectAirHeatingSupply*n,
                DhwDistributionAuxiliaryBeforeGeneration=m.DhwDistributionAuxiliaryBeforeGeneration*n,
                DhwExchangerAuxiliaryBeforeGeneration=m.DhwExchangerAuxiliaryBeforeGeneration*n,
                AnnexBAdditionalGenerationHeat=m.AnnexBAdditionalGenerationHeat*n }).ToArray(),
            Source=d.Source+$"; Annex D aggregate n={n}"
        };
    }

    private static void ValidateN(double n)
    {
        if (!double.IsFinite(n) || n <= 0.0) throw new ArgumentOutOfRangeException(nameof(n));
    }
}
