using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>REF9I: one building-owned stored combined gas boiler at the post-local-loss
/// monthly service boundary. The original generation operator executes once for the
/// aggregate inlet. Source-calculated common losses and pump electricity are posted once.
/// No implicit timebase, allocation of recovered heat to thermal zones, or statutory admission.
/// This is an internal calculation handoff, not a Zone Manager energy-input interface.</summary>
public static class H5056SharedMonthlyBoiler
{
    public enum Service { Heating, Dhw }
    public sealed record ZoneLoad(ZoneId ZoneId, MonthlyValues<EnergyKWh> HeatingBeforeCommonLosses,
        MonthlyValues<EnergyKWh> DhwBeforeCommonLosses);
    // Explicit, upstream-calculated allocation of NET heat requirement and auxiliary electricity.
    // Physical room gains have already been handled by the upstream balance; never infer them here.
    public sealed record ZoneComponentAllocation(ZoneId ZoneId, MonthlyValues<EnergyKWh> NetThermalLoss,
        MonthlyValues<EnergyKWh> AuxiliaryElectricity);
    public sealed record CommonComponent(string EquipmentId, string ComponentId, Service Service,
        string SourceId, MonthlyValues<EnergyKWh> NetThermalLoss, MonthlyValues<EnergyKWh> AuxiliaryElectricity,
        IReadOnlyList<ZoneComponentAllocation> Allocations);
    public sealed record Timebase(IReadOnlyList<double> HeatingDays, IReadOnlyList<double> UsageDays,
        double DailyHeatingHours, IReadOnlyList<double> CircuitMeanCelsius,
        IReadOnlyList<double> OutdoorCelsius, IReadOnlyList<double> DhwPipeMeanCelsius,
        double ReferenceAreaSquareMetres, double DailyDhwWhPerSquareMetre,
        double ConditionedTemperatureCelsius, double DhwStorageMeanCelsius, double DhwStorageLitres,
        double HigherToLowerHeatingValueFactor, string SourceId);
    public sealed record ZoneInlet(ZoneId ZoneId, MonthlyValues<EnergyKWh> Heating,
        MonthlyValues<EnergyKWh> Dhw, MonthlyValues<EnergyKWh> AllocatedCommonAuxiliary);
    public sealed record Result(string BuildingId, string PlantId, string GeneratorId, ClimateBasis ClimateBasis,
        IReadOnlyList<ZoneInlet> ZoneInlets, IReadOnlyList<CommonComponent> CommonComponents,
        H5056HeatingGenerationDiagnostics Generation, MonthlyValues<EnergyKWh> HeatingGenerationLoss,
        MonthlyValues<EnergyKWh> DhwGenerationLoss, MonthlyValues<EnergyKWh> CommonAuxiliary,
        MonthlyValues<EnergyKWh> GeneratorAuxiliary)
    {
        // Generator loss is already allocated to services by Eq.27/58; no invented zone
        // fuel or standby allocation, and no national scenario is constructed here.
        public bool StatutoryAdmission => false;
        public MonthlyValues<EnergyKWh> BiomassFeedAuxiliary {get;init;}=MonthlyValues<EnergyKWh>.Zero;
    }

    private static void Require(bool ok, string detail)
    { if (!ok) throw new InvalidOperationException("REF9I-HOLD: " + detail); }
    private static bool Positive(double x) => double.IsFinite(x) && x > 0;
    private static bool Nonnegative(double x) => double.IsFinite(x) && x >= 0;
    private static bool Text(string? x) => !string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8 + 1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> Vector(Func<int,double> f) => new(Enumerable.Range(0,12).Select(f));
    private static bool Energy(MonthlyValues<EnergyKWh> x) => x is not null && x.ToArray().All(Nonnegative);
    private static EawTechnicalService Flag(Service s) => s switch
    { Service.Heating => EawTechnicalService.SpaceHeating, Service.Dhw => EawTechnicalService.DomesticHotWater,
        _ => throw new InvalidOperationException("REF9I-HOLD: unsupported service") };

    public static Result Calculate(EawBuildingOwnershipView ownership, string buildingId, string plantId,
        string generatorId, ClimateBasis climateBasis, H5056HeatingGenerationInput generator,
        H5056AuxiliaryEnergyInput auxiliary, Timebase timebase, IReadOnlyList<ZoneLoad> loads,
        IReadOnlyList<CommonComponent> commonComponents)
    {
        ArgumentNullException.ThrowIfNull(ownership); ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(auxiliary); ArgumentNullException.ThrowIfNull(timebase);
        ArgumentNullException.ThrowIfNull(loads); ArgumentNullException.ThrowIfNull(commonComponents);
        Require(!ownership.HasOwnershipConflicts && Text(buildingId) && Text(plantId) && Text(generatorId) && Enum.IsDefined(climateBasis),"invalid building/plant/climate boundary");
        var equipment=ownership.BuildingEquipment.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        Require(equipment.TryGetValue(plantId,out var p) && p.Kind=="Plant" && p.BuildingId==buildingId,"plant owner mismatch");
        Require(equipment.TryGetValue(generatorId,out var g) && g.Kind=="Generator" && g.BuildingId==buildingId && g.PlantIds.Count==1 && g.PlantIds[0]==plantId,"generator owner mismatch");
        Require(equipment.Values.Count(x=>x.Kind=="Generator" && x.PlantIds.Contains(plantId))==1,"one generator only; no bivalent or parallel approximation");
        var zones=loads.Select(x=>x.ZoneId.Value).ToArray();
        Require(zones.Length>0 && zones.All(Text) && zones.Distinct(StringComparer.Ordinal).Count()==zones.Length &&
            zones.ToHashSet(StringComparer.Ordinal).SetEquals(g!.ServedZoneIds) && zones.ToHashSet(StringComparer.Ordinal).SetEquals(p!.ServedZoneIds),"incomplete or duplicated served-zone roster");
        Require(generator.Route==H5056HeatingGenerationRoute.CombinedBoiler && (generator.Fuel is H5056BoilerFuel.Gas or H5056BoilerFuel.Solid) && generator.Modulating && generator.SystemUnitCount==1 && generator.HasDhwStorage && generator.Eq114PrintedStorageTemperatureIsDefined && Positive(generator.NominalPowerPerSystemKilowatts) && new[]{generator.EfficiencyA,generator.EfficiencyB,generator.EfficiencyC,generator.EfficiencyD,generator.StandbyE,generator.StandbyF}.All(double.IsFinite) && Text(generator.Source),"stored single modulating gas or pellet boiler only");
        var pellet=generator.Fuel==H5056BoilerFuel.Solid;
        Require(auxiliary.SystemUnitCount==1 && !auxiliary.HasOilPump && !auxiliary.HasHeatingStorageChargingPump && !auxiliary.HasDhwHeatExchangerChargingPump && Text(auxiliary.Source) &&
            (pellet? auxiliary.BiomassFeedType==H5056AuxiliaryBiomassFeedType.Screw && auxiliary.BurnerFanType==H5056AuxiliaryBurnerFanType.SolidFuel : auxiliary.BiomassFeedType==H5056AuxiliaryBiomassFeedType.None && auxiliary.BurnerFanType is H5056AuxiliaryBurnerFanType.GasOrOil or H5056AuxiliaryBurnerFanType.None),"unsupported auxiliary topology");
        Require(Text(timebase.SourceId) && Positive(timebase.ReferenceAreaSquareMetres) && Nonnegative(timebase.DailyDhwWhPerSquareMetre) && Positive(timebase.DailyHeatingHours) && timebase.DailyHeatingHours<=24 && Positive(timebase.DhwStorageLitres) && Positive(timebase.HigherToLowerHeatingValueFactor) && double.IsFinite(timebase.ConditionedTemperatureCelsius) && double.IsFinite(timebase.DhwStorageMeanCelsius),"missing common monthly timebase");
        // Freeze list-backed state before use. The original H5056 timebase is retained.
        var hDays=timebase.HeatingDays.ToArray(); var uDays=timebase.UsageDays.ToArray();
        var circuit=timebase.CircuitMeanCelsius.ToArray();var outdoor=timebase.OutdoorCelsius.ToArray();var pipe=timebase.DhwPipeMeanCelsius.ToArray();
        Require(new[]{hDays,uDays,circuit,outdoor,pipe}.All(x=>x.Length==12 && x.All(double.IsFinite)) && hDays.All(x=>x>=0&&x<=31) && uDays.All(x=>x>=0&&x<=31),"invalid monthly timebase vectors");
        bool Served(string zone,Service service) => ownership.ZoneEmitters.Any(x=>x.ZoneId==zone && x.Service==Flag(service) && x.PathState==EawResolvedPathState.Complete && x.GeneratorIds.Contains(generatorId) && x.PlantIds.Contains(plantId));
        foreach(var z in loads)
        {
            Require(Energy(z.HeatingBeforeCommonLosses)&&Energy(z.DhwBeforeCommonLosses),"invalid zone inlet");
            Require(z.HeatingBeforeCommonLosses.AnnualSum==0||Served(z.ZoneId.Value,Service.Heating),"heating service not owned");
            Require(z.DhwBeforeCommonLosses.AnnualSum==0||Served(z.ZoneId.Value,Service.Dhw),"DHW service not owned");
        }
        // Component identity is independent of service: a common component must not be
        // replicated in two service rows. A two-pipe component needs a separately qualified joint route.
        Require(commonComponents.Select(x=>x.ComponentId).Distinct(StringComparer.Ordinal).Count()==commonComponents.Count && commonComponents.Select(x=>x.EquipmentId).Distinct(StringComparer.Ordinal).Count()==commonComponents.Count,"duplicate common component posting");
        var ownedCommon=equipment.Values.Where(x=>x.Kind is "DistributionCircuit" or "Storage").Where(x=>x.PlantIds.Contains(plantId)).ToArray();
        Require(ownedCommon.All(x=>x.Services is EawTechnicalService.SpaceHeating or EawTechnicalService.DomesticHotWater) && ownedCommon.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal).SetEquals(commonComponents.Select(x=>x.EquipmentId)),"incomplete common equipment ledger or unsupported shared-service topology");
        Require(ownedCommon.Any(x=>x.Kind=="DistributionCircuit" && x.Services==EawTechnicalService.SpaceHeating) && ownedCommon.Any(x=>x.Kind=="DistributionCircuit" && x.Services==EawTechnicalService.DomesticHotWater) && ownedCommon.Any(x=>x.Kind=="Storage" && x.Services==EawTechnicalService.DomesticHotWater),"stored combined boiler requires heating/DHW circuits and DHW storage");
        var frozen=commonComponents.Select(c=>c with {Allocations=Array.AsReadOnly(c.Allocations.ToArray())}).ToArray();
        foreach(var c in frozen)
        {
            Require(Text(c.ComponentId)&&Text(c.SourceId)&&equipment.TryGetValue(c.EquipmentId,out var e) && e.Kind is "DistributionCircuit" or "Storage" && e.BuildingId==buildingId && e.PlantIds.Count==1 && e.PlantIds[0]==plantId && (e.Services&Flag(c.Service))!=0,"foreign or incompatible common component owner");
            Require(Energy(c.NetThermalLoss)&&Energy(c.AuxiliaryElectricity)&&c.Allocations.Select(a=>a.ZoneId).Distinct().Count()==c.Allocations.Count,"invalid or duplicated common allocation");
            foreach(var a in c.Allocations)
                Require(zones.Contains(a.ZoneId.Value)&&equipment[c.EquipmentId].ServedZoneIds.Contains(a.ZoneId.Value)&&Served(a.ZoneId.Value,c.Service)&&Energy(a.NetThermalLoss)&&Energy(a.AuxiliaryElectricity),"invalid component destination");
            for(int m=0;m<12;m++) Require(Near(c.Allocations.Sum(a=>a.NetThermalLoss[m]),c.NetThermalLoss[m])&&Near(c.Allocations.Sum(a=>a.AuxiliaryElectricity[m]),c.AuxiliaryElectricity[m]),"common component allocation does not conserve source amount");
        }
        var inlets=loads.Select(z=>new ZoneInlet(z.ZoneId,
            Vector(m=>z.HeatingBeforeCommonLosses[m]+frozen.Where(c=>c.Service==Service.Heating).SelectMany(c=>c.Allocations).Where(a=>a.ZoneId==z.ZoneId).Sum(a=>a.NetThermalLoss[m])),
            Vector(m=>z.DhwBeforeCommonLosses[m]+frozen.Where(c=>c.Service==Service.Dhw).SelectMany(c=>c.Allocations).Where(a=>a.ZoneId==z.ZoneId).Sum(a=>a.NetThermalLoss[m])),
            Vector(m=>frozen.SelectMany(c=>c.Allocations).Where(a=>a.ZoneId==z.ZoneId).Sum(a=>a.AuxiliaryElectricity[m])))).ToArray();
        // Sum common source amounts directly, not the zone allocation values. The latter
        // are checked against the former and retained solely for reporting the inlet split.
        var contributions=loads.SelectMany(z=>new[]{
            new EawMonthlyGeneratorInlets.Contribution(generatorId,EawTechnicalService.SpaceHeating,"zone:"+Uri.EscapeDataString(z.ZoneId.Value)+":heat",z.HeatingBeforeCommonLosses),
            new EawMonthlyGeneratorInlets.Contribution(generatorId,EawTechnicalService.DomesticHotWater,"zone:"+Uri.EscapeDataString(z.ZoneId.Value)+":dhw",z.DhwBeforeCommonLosses)})
            .Concat(frozen.Select(c=>new EawMonthlyGeneratorInlets.Contribution(generatorId,Flag(c.Service),"component:"+c.ComponentId,c.NetThermalLoss,"common")));
        var inlet=EawMonthlyGeneratorInlets.Aggregate(new[]{generatorId},contributions).Single();
        var heat=inlet.For(EawTechnicalService.SpaceHeating);
        var dhw=inlet.For(EawTechnicalService.DomesticHotWater);
        var commonAux=Vector(m=>frozen.Sum(c=>c.AuxiliaryElectricity[m]));
        for(int m=0;m<12;m++) Require(Near(inlets.Sum(z=>z.Heating[m]),heat[m])&&Near(inlets.Sum(z=>z.Dhw[m]),dhw[m])&&Near(inlets.Sum(z=>z.AllocatedCommonAuxiliary[m]),commonAux[m]),"building inlet closure");
        var calculated=H5056HeatingGenerationCalculator.Calculate(generator,heat.ToArray(),dhw.ToArray(),heat.ToArray(),hDays,uDays,timebase.DailyHeatingHours,circuit,outdoor,timebase.ReferenceAreaSquareMetres,timebase.DailyDhwWhPerSquareMetre,timebase.ConditionedTemperatureCelsius,timebase.DhwStorageMeanCelsius,pipe,timebase.HigherToLowerHeatingValueFactor,resolvedDhwStorageVolumePerSystemLitres:timebase.DhwStorageLitres,diagnosticStoredCombinedBoilerSharedCycling:true);
        var power=H5056NormativeEquationKernel.Table57HeatingBurnerFanPowerKilowatts(generator.NominalPowerPerSystemKilowatts,(auxiliary.BurnerFanAge??auxiliary.ComponentAge)==H5056AuxiliaryComponentAge.From2004,pellet,auxiliary.BurnerFanType!=H5056AuxiliaryBurnerFanType.None);
        var runtime=Vector(m=>(heat[m]+dhw[m])/generator.NominalPowerPerSystemKilowatts);
        Require(!pellet||Enumerable.Range(0,12).All(m=>Nonnegative(runtime[m])&&runtime[m]<=24*Math.Max(uDays[m],hDays[m])),"pellet combined equivalent runtime exceeds operation window");
        var feedPower=pellet?H5056NormativeEquationKernel.Table57BiomassFeedPowerKilowatts(generator.NominalPowerPerSystemKilowatts,auxiliary.ComponentAge==H5056AuxiliaryComponentAge.From2004,true):0;
        // Existing B8C bounded combined-drive and screw Eq.252 use one common runtime.
        var screw=Vector(m=>pellet?H5056NormativeEquationKernel.Eq252HeatingBiomassScrewAuxiliary(feedPower,runtime[m]):0);
        var generatorAux=Vector(m=>H5056AuxiliaryEnergyCalculator.CombinedBoilerDrive(power,runtime[m],1,true,true,uDays[m],hDays[m])+screw[m]);
        for(int m=0;m<12;m++) Require(Nonnegative(calculated.HeatingGenerationLosses[m])&&Nonnegative(calculated.DhwGenerationLosses[m])&&Nonnegative(generatorAux[m])&&Near(calculated.HeatingGenerationLosses[m]+calculated.DhwGenerationLosses[m],calculated.Diagnostics.Months[m].CombinedGenerationLossBeforeAllocationKilowattHours),"combined generation loss closure");
        return new(buildingId,plantId,generatorId,climateBasis,Array.AsReadOnly(inlets),Array.AsReadOnly(frozen),calculated.Diagnostics,calculated.HeatingGenerationLosses,calculated.DhwGenerationLosses,commonAux,generatorAux){BiomassFeedAuxiliary=screw};
    }
}
