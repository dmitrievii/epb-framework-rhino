using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

public enum H5050ReferenceGenerator { GasCondensing, OilCondensing, Pellet, DistrictExchanger, AirWaterHeatPump, GasHeatPumpSameTechnology, ChpSameTechnology }
public enum H5050ReferenceHeatingStorage { None, LoadBalancing }

/// <summary>Source-defined equipment attributes only. Never an executable physical definition.
/// Actual values may be inherited only for attributes not specified by OIB §8. No fixture ratings,
/// lengths, storage volumes, component IDs or environmental/replay overrides are copied.</summary>
public sealed record H5050ReferenceEquipmentPlan(
    H5056HeatingDhwPreset ActualPreset, H5050ReferenceGenerator? ReferenceGenerator,
    string Clause, bool DirectHeatingExpenditure, bool DirectDhwExpenditure,
    double? FlowCelsius, double? ReturnCelsius, H5056EmitterType? Emitter,
    H5056RoomControlType? RoomControl, H5056DhwStorageType? DhwStorage,
    H5050ReferenceHeatingStorage? HeatingStorage, bool? Modulating, double? HeatPumpQuality,
    bool? DhwCirculation, H5056PipeInsulationRatio? MainAndRiserInsulation,
    H5056PipeInsulationRatio? BranchInsulation, string? HoldReason)
{
    public string ZoneId { get; init; } = "";
    public H5050DirectElectricReferencePlan? DirectElectricBenchmark { get; init; }
    public bool CentralCombined => ReferenceGenerator.HasValue;
    public bool ReplaceTwoPipeByFourPipe => ReferenceGenerator.HasValue;
    public H5056PipeLocation? GeneratorPlacement => ReferenceGenerator.HasValue ? H5056PipeLocation.Unconditioned : null;
    public H5056PipeLocation? DhwStoragePlacement => ReferenceGenerator.HasValue ? H5056PipeLocation.Unconditioned : null;
    public H5056PipeLocation? DistributionPlacement => ReferenceGenerator.HasValue ? H5056PipeLocation.Unconditioned : null;
    public H5056PipeLocation? RiserPlacement => ReferenceGenerator.HasValue ? H5056PipeLocation.Conditioned : null;
    public H5056DhwBranchMaterial? BranchMaterial => ReferenceGenerator.HasValue ? H5056DhwBranchMaterial.Plastic : null;
    public H5056DhwFittingType? DhwFitting => ReferenceGenerator.HasValue ? H5056DhwFittingType.TwoHandle : null;
    public bool? InsulatedFittings => ReferenceGenerator.HasValue ? true : null;
    // This stage is intentionally not an executable plant materializer. In particular no
    // normative sizing, multi-zone ownership, inherited input or climate admission is implied.
    public bool Executable => false;
}

/// <summary>Separate §8.3 combined reference for the expenditure of either electric-direct service.
/// Does not imply that actual heating and DHW share equipment.</summary>
public sealed record H5050DirectElectricReferencePlan(bool HeatingApplies, bool DhwApplies, bool Circulation,
    H5056PipeInsulationRatio? MainAndRiserInsulation, H5056PipeInsulationRatio? BranchInsulation)
{
    public double FlowCelsius => 40;
    public double ReturnCelsius => 30;
    public double Quality => .36;
    public bool Modulating => false;
    public bool CentralCombined => true;
    public H5056DhwStorageType DhwStorage => H5056DhwStorageType.IndirectHeatPumpPost1994;
    public H5050ReferenceHeatingStorage HeatingStorage => H5050ReferenceHeatingStorage.None;
    public H5056PipeLocation Placement => H5056PipeLocation.Unconditioned;
    public H5056EmitterType Emitter => H5056EmitterType.SurfaceHeating;
    public H5056RoomControlType RoomControl => H5056RoomControlType.ElectronicRoomControlWithOptimization;
    public bool Executable => false;
}

public static class H5050ReferenceEquipmentPlanner
{
    public static H5050ReferenceEquipmentPlan Resolve(H5056HeatingDhwDefinition actual, BuildingCategory category, int? pipeInstallationYear = null) =>
        ResolveCore(actual,category,pipeInstallationYear,false);

    /// <summary>Resolve the conventional RH plan and the independent OIB
    /// 8.3 direct TW expenditure plan together. This does not execute either
    /// plant or infer that the installed services share equipment. The retained
    /// combined-plan projection remains available for historical receipts.</summary>
    public static H5050ReferenceEquipmentPlan ResolveServicePlans(H5056HeatingDhwDefinition actual, BuildingCategory category,
        int? pipeInstallationYear = null) => ResolveCore(actual,category,pipeInstallationYear,true);

    // A verified alternative plant may have one primary compressor serving
    // both branches. Its heating-only backup does not own the reference DHW.
    public static H5050ReferenceEquipmentPlan ResolveAlternativePrimary(H5056HeatingDhwDefinition actual,
        BuildingCategory category, H5056LocalHeatPumpEquipment equipment)
    {
        equipment.Validate(false);
        if (category != BuildingCategory.SingleFamilyHouse ||
            H5056ResolvedHeatingEquipment.GeneratorKind(actual) != H5056GeneratorKind.BivalentHeatPump ||
            actual.DhwTopology?.GeneratorConnection != H5056DhwGeneratorConnection.SharedHeatingGenerator)
            throw new InvalidOperationException("Alternative HP reference requires a shared compressor and cylinder.");
        return ResolveCore(actual,category,null,true,true);
    }

    private static H5050ReferenceEquipmentPlan ResolveCore(H5056HeatingDhwDefinition actual, BuildingCategory category,
        int? pipeInstallationYear,bool resolveSeparateServices,bool alternativePrimary=false)
    {
        ArgumentNullException.ThrowIfNull(actual);
        if (!Enum.IsDefined(category) || !Enum.IsDefined(actual.Preset)) throw new ArgumentOutOfRangeException(nameof(category));
        if (pipeInstallationYear is <= 0) throw new ArgumentOutOfRangeException(nameof(pipeInstallationYear));
        var kind = actual.GeneratorClassification is { IndependentProductionGenerator: true } g ? g.GeneratorKind : H5056ResolvedHeatingEquipment.GeneratorKind(actual);
        var fuel = actual.GeneratorClassification is { IndependentProductionGenerator: true } c ? c.Fuel : H5056ResolvedHeatingEquipment.Carrier(actual);
        // Where direct water heating and local combustion have separate
        // physical owners, select the heating technology from the released
        // conversion row. The electric benchmark applies to water only.
        var directH = kind == H5056GeneratorKind.DirectElectric;
        var directW = actual.DhwTopology?.GeneratorConnection == H5056DhwGeneratorConnection.IndependentDirectElectric ||
            (directH && (actual.DhwTopology is null || actual.DhwTopology.GeneratorConnection == H5056DhwGeneratorConnection.SharedHeatingGenerator)) || (actual.GeneratorClassification?.IndependentProductionGenerator != true && actual.Preset is H5056HeatingDhwPreset.EfhWorstCase or H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler or H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler);
        H5050ReferenceGenerator? generator = null; string clause = "8"; string? hold = null;
        var localFuel=resolveSeparateServices&&actual.GeneratorClassification is null&&directW&&!directH
            ?H5056ResolvedHeatingEquipment.IndependentElectricDhwHeatingCarrier(actual):null;
        if (alternativePrimary)
            (generator,clause,hold)=(H5050ReferenceGenerator.AirWaterHeatPump,"8.2.6–10",
                "Primary compressor comparison only. Bivalent allocation and statutory authority remain open.");
        else if(localFuel==H5056EnergyCarrier.NaturalGas)
            (generator,clause)=(H5050ReferenceGenerator.GasCondensing,"8.2.3");
        else if(localFuel is H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips)
            (generator,clause)=(H5050ReferenceGenerator.Pellet,"8.2.4");
        else if ((directH && fuel != H5056EnergyCarrier.Electricity) || (kind == H5056GeneratorKind.HeatPump && fuel != H5056EnergyCarrier.Electricity) || kind is H5056GeneratorKind.BivalentHeatPump or H5056GeneratorKind.IndividualStove or H5056GeneratorKind.RoomHeater || fuel == H5056EnergyCarrier.Mixed || (directH != directW && !(resolveSeparateServices && directW && !directH)))
            hold = "Mixed service/technology allocation must be explicitly resolved; no combined reference generator inferred.";
        else if (directH) { generator = H5050ReferenceGenerator.AirWaterHeatPump; clause = "8.3"; }
        else if (kind == H5056GeneratorKind.HeatPump) { generator = H5050ReferenceGenerator.AirWaterHeatPump; clause = "8.2.6–10"; }
        else if (kind == H5056GeneratorKind.GasHeatPump) { generator = H5050ReferenceGenerator.GasHeatPumpSameTechnology; clause = "8.2.11"; hold = "Resolve exact gas heat pump subtype and rating."; }
        else if (kind == H5056GeneratorKind.FuelCell) { generator = H5050ReferenceGenerator.ChpSameTechnology; clause = "8.2.12"; hold = "CHP technology and part-load authority remain open."; }
        else if (kind == H5056GeneratorKind.DistrictHeating) { generator = H5050ReferenceGenerator.DistrictExchanger; clause = "8.2.5"; }
        else if (kind is H5056GeneratorKind.Boiler or H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.CombinationBoiler)
        {
            (generator,clause) = fuel switch {
                H5056EnergyCarrier.NaturalGas => (H5050ReferenceGenerator.GasCondensing,"8.2.3"),
                H5056EnergyCarrier.HeatingOil => (H5050ReferenceGenerator.OilCondensing,"8.2.2"),
                H5056EnergyCarrier.Biomass or H5056EnergyCarrier.LogWood or H5056EnergyCarrier.WoodChips => (H5050ReferenceGenerator.Pellet,"8.2.4"),
                _ => ((H5050ReferenceGenerator?)null,"8") };
        }
        bool efh = category == BuildingCategory.SingleFamilyHouse;
        bool pre2025 = pipeInstallationYear is < 2025;
        var main = pre2025 ? H5056PipeInsulationRatio.ThreeThirds : (H5056PipeInsulationRatio?)null;
        var branch = pre2025 ? H5056PipeInsulationRatio.OneThird : (H5056PipeInsulationRatio?)null;
        var benchmark = directH || directW ? new H5050DirectElectricReferencePlan(directH,directW,!efh,main,branch) : null;
        if (!generator.HasValue) return new H5050ReferenceEquipmentPlan(actual.Preset,null,clause,directH,directW,null,null,null,null,null,null,null,null,null,null,null,hold??"Unsupported reference technology.") { ZoneId=actual.ZoneId.Value, DirectElectricBenchmark=benchmark };
        bool hp = generator == H5050ReferenceGenerator.AirWaterHeatPump;
        // §8.1 differentiates HP systems, including gas HP, from other generation.
        bool surface = hp || generator == H5050ReferenceGenerator.GasHeatPumpSameTechnology;
        return new H5050ReferenceEquipmentPlan(actual.Preset,generator,clause,directH,directW,
            surface ? 40 : efh ? 55 : 60, surface ? 30 : efh ? 45 : 35,
            surface ? H5056EmitterType.SurfaceHeating : H5056EmitterType.RadiatorOrIndividualHeater,
            surface ? H5056RoomControlType.ElectronicRoomControlWithOptimization : H5056RoomControlType.ZoneRoomThermostatWithTimeControl,
            surface ? H5056DhwStorageType.IndirectHeatPumpPost1994 : H5056DhwStorageType.IndirectPost1994,
            generator == H5050ReferenceGenerator.Pellet ? H5050ReferenceHeatingStorage.LoadBalancing : H5050ReferenceHeatingStorage.None,
            hp ? false : generator is H5050ReferenceGenerator.GasCondensing or H5050ReferenceGenerator.OilCondensing or H5050ReferenceGenerator.Pellet or H5050ReferenceGenerator.ChpSameTechnology ? true : null,
            hp ? .36 : null, clause == "8.3" ? !efh : null,
            main, branch,
            hold ?? "Independent equipment sizing, inherited attributes, pre-balance and source-qualified execution are not yet materialized.") { ZoneId=actual.ZoneId.Value, DirectElectricBenchmark=benchmark };
    }
}
