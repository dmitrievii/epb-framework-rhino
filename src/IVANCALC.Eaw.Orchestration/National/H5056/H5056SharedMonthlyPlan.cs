using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;
using P=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyDhwPreBalance;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Physical input for the REF9K shared monthly operator. A single whole-building
/// residential, natural-ventilation, gas combined boiler with a separate DHW store.
/// No local distribution branches or local electrical equipment in this initial lane.
/// Explicit common component heat destinations, cost shares and declared pump hours
/// remain required until the ordinary editor can author those quantities.</summary>
public sealed record H5056SharedMonthlyPlan(EawBuildingOwnershipView Owner,string BuildingId,
    B.CommonPhysical Physical,H5056HeatingGenerationInput Generator,H5056AuxiliaryEnergyInput Auxiliary,
    IReadOnlyList<H5056SharedMonthlyPlan.ZoneEmission> Emissions,IReadOnlyList<double> HeatingPumpHours,
    double HigherToLowerHeatingValueFactor,string Source)
{
    public H5056ActualHeatingServiceRating? HeatingPumpRating {get;init;}
    public H5056EnergyCarrier? FuelCarrier {get;init;}
    public bool CalculateBothActualClimates {get;init;}
    public bool IncludeReferenceVentilation {get;init;}
    /// <summary>Null automatically requests a building-only Zul design for paired reference-ventilation
    /// comparisons of supported assessments; false preserves the REF9M four-state view.
    /// This does not admit a reference heating energy or national compliance result.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? IncludeAllowableDesign {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050SharedReferenceSettlement.Allocation? ReferencePipeAllocation {get;init;}
    /// <summary>Opt-in comparative modeled reference network from zone BF and the existing length equations. Not an as-built pipe survey or statutory allocation.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseZoneBasedReferenceTopology {get;init;}
    public bool RequestsAllowableDesign(AssessmentType assessment)=>IncludeAllowableDesign??(CalculateBothActualClimates&&IncludeReferenceVentilation&&H5050SharedAllowableDesign.Supports(assessment));
    public sealed record ZoneEmission(ZoneId Id,H5056HeatingEmissionInput Emission)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public P.Outlet? DhwOutlet {get;init;}
    }
    internal sealed record Prepared(H5056SharedMonthlyPlan Plan,P.Result PreBalance,B.Operation Operation,B.Topology Topology);
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF9L-HOLD: "+detail);}
    private static bool N(double x)=>double.IsFinite(x)&&x>=0;
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    public H5056SharedMonthlyPlan Freeze()
    {
        B.ComponentBoundary Boundary(B.ComponentBoundary b)=>b with{Shares=Array.AsReadOnly(b.Shares.ToArray())};
        var owner=Owner with {
            ZoneEmitters=Array.AsReadOnly(Owner.ZoneEmitters.Select(z=>z with{CircuitIds=Array.AsReadOnly(z.CircuitIds.ToArray()),GeneratorIds=Array.AsReadOnly(z.GeneratorIds.ToArray()),StorageIds=Array.AsReadOnly(z.StorageIds.ToArray()),PlantIds=Array.AsReadOnly(z.PlantIds.ToArray())}).ToArray()),
            BuildingEquipment=Array.AsReadOnly(Owner.BuildingEquipment.Select(e=>e with{PlantIds=Array.AsReadOnly(e.PlantIds.ToArray()),ServedZoneIds=Array.AsReadOnly(e.ServedZoneIds.ToArray())}).ToArray()),
            Circuits=Array.AsReadOnly(Owner.Circuits.Select(c=>c with{ServedZoneIds=Array.AsReadOnly(c.ServedZoneIds.ToArray()),GeneratorIds=Array.AsReadOnly(c.GeneratorIds.ToArray()),StorageIds=Array.AsReadOnly(c.StorageIds.ToArray()),PlantIds=Array.AsReadOnly(c.PlantIds.ToArray())}).ToArray()),
            Findings=Array.AsReadOnly(Owner.Findings.ToArray())};
        foreach(var e in Emissions)e.DhwOutlet?.Validate();
        return this with {ReferencePipeAllocation=ReferencePipeAllocation?.Freeze(),Owner=owner,Physical=Physical with{HeatingCircuit=Boundary(Physical.HeatingCircuit),DhwCircuit=Boundary(Physical.DhwCircuit),DhwStorage=Boundary(Physical.DhwStorage)},Emissions=Array.AsReadOnly(Emissions.ToArray()),HeatingPumpHours=Array.AsReadOnly(HeatingPumpHours.ToArray())};
    }

    /// <summary>Independent runs of the existing native monthly worker. The two allowable states
    /// require separate reference-plant sizing and are deliberately not constructed here.</summary>
    public static IReadOnlyList<EawOrchestrationResult> CalculateClimateStates(EawCalculationRequest basis,CancellationToken token=default,IProgress<EawCalculationProgress>? progress=null)
    {
        var plan=basis.SharedMonthlyPlan??throw new InvalidOperationException("REF9M-HOLD: shared physical source required");
        if(!plan.CalculateBothActualClimates)throw new InvalidOperationException("REF9M-HOLD: paired climate operation not selected");
        return new At2025EawCalculationOrchestrator().ExecuteInstalledStateSequence(basis,plan.IncludeReferenceVentilation,
            r=>r.SharedMonthlyHeb is not null?r.SharedMonthlyComparison?.Scenario:null,
            "REF9M-HOLD",token,progress);
    }

    internal static Prepared Prepare(EawCalculationRequest request,IUsageProfileService profiles,ClimateResult climate,IReadOnlySet<ZoneId>? groupZones=null)
    {
        var plan=request.SharedMonthlyPlan!.Freeze();var project=request.Project;
        var served=groupZones is null?project.UseZones:project.UseZones.Where(z=>groupZones.Contains(z.Id)).ToArray();
        ValidateCommonScope(request,served.Count,plan.Source);
        Require(plan.Owner.BuildingEquipment.All(e=>e.BuildingId==plan.BuildingId)&&plan.Owner.ZoneEmitters.Select(e=>e.ZoneId).ToHashSet().SetEquals(served.Select(z=>z.Id.Value)),"whole-building owner roster mismatch");
        Require(plan.Emissions.Count==served.Count&&plan.Emissions.Select(z=>z.Id).Distinct().Count()==plan.Emissions.Count&&plan.Emissions.Select(z=>z.Id).ToHashSet().SetEquals(served.Select(z=>z.Id)),"missing or duplicated zone emitters");
        var topology=B.ResolveTopology(plan.Owner,plan.BuildingId,plan.Emissions.Select(z=>z.Id).ToArray());
        Require(plan.HeatingPumpRating is null?plan.HeatingPumpHours.Count==12&&plan.HeatingPumpHours.All(N):plan.HeatingPumpHours.Count==0&&plan.HeatingPumpRating.GeneratorPhysicalId==topology.Generator.Id&&double.IsFinite(plan.HeatingPumpRating.Kilowatts)&&plan.HeatingPumpRating.Kilowatts>0&&plan.HeatingPumpRating.Kilowatts<=plan.Generator.NominalPowerPerSystemKilowatts&&plan.Auxiliary.HasHydronicHeatingDistributionPump&&!string.IsNullOrWhiteSpace(plan.HeatingPumpRating.SourceId),"exclusive common pump operation authority required");
        Require(!plan.CalculateBothActualClimates||plan.FuelCarrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass,"paired states require explicit supported fuel carrier");
        Require(!plan.UseZoneBasedReferenceTopology||plan.ReferencePipeAllocation is null,"competing automatic and manual reference pipe topology");
        Require(!plan.UseZoneBasedReferenceTopology||plan.RequestsAllowableDesign(project.RegulatoryContext.AssessmentType),"automatic reference topology requires an allowable design");
        Require(!plan.IncludeReferenceVentilation||plan.CalculateBothActualClimates,"reference ventilation requires paired climate calculation");
        Require(plan.IncludeAllowableDesign!=true||(plan.CalculateBothActualClimates&&plan.IncludeReferenceVentilation&&H5050SharedAllowableDesign.Supports(project.RegulatoryContext.AssessmentType)),"allowable design requires paired reference ventilation and a supported assessment");
        Require(!plan.CalculateBothActualClimates||plan.HeatingPumpRating is not null||!plan.Auxiliary.HasHydronicHeatingDistributionPump,"independent climate operation requires a source-rated heating service or no pump");
        var fuelFactor=plan.FuelCarrier is null?plan.HigherToLowerHeatingValueFactor:H5056NormativeDefaults.HigherToLowerHeatingValueFactor(plan.FuelCarrier.Value);
        Require(N(fuelFactor)&&fuelFactor>0&&(plan.FuelCarrier is null||(plan.FuelCarrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass)&&(plan.HigherToLowerHeatingValueFactor==0||Near(plan.HigherToLowerHeatingValueFactor,fuelFactor))),"explicit fuel conversion or consistent Table 18 source required");
        Require(plan.Generator.Fuel==H5056BoilerFuel.Gas ? plan.FuelCarrier is null or H5056EnergyCarrier.NaturalGas : plan.Generator.Fuel==H5056BoilerFuel.Solid&&plan.FuelCarrier==H5056EnergyCarrier.Biomass,"explicit fuel and generator technology mismatch");
        Require(plan.Generator.Route==H5056HeatingGenerationRoute.CombinedBoiler&&(plan.Generator.Fuel is H5056BoilerFuel.Gas or H5056BoilerFuel.Solid)&&plan.Generator.Modulating&&plan.Generator.SystemUnitCount==1&&plan.Generator.HasDhwStorage&&plan.Generator.Eq114PrintedStorageTemperatureIsDefined,"unsupported generator topology");
        var resolved=served.Select(z=>(Zone:z,Profile:z.ResolveUsageProfile(profiles))).ToArray();var first=resolved[0].Profile;
        Require(resolved.All(x=>x.Profile.Group==UsageProfileGroup.Residential&&x.Profile.MonthlyUsageDays.ToArray().SequenceEqual(first.MonthlyUsageDays.ToArray())&&Near(x.Profile.DailyDhwHeatDemandWhPerSquareMetre,first.DailyDhwHeatDemandWhPerSquareMetre)&&Near(x.Profile.DailyHeatingHours,first.DailyHeatingHours)&&Near(x.Profile.HeatingSetpointCelsius,first.HeatingSetpointCelsius)),"different zone usage/temperature schedules need a qualified common operation contract");
        Require(climate.Basis==request.ClimateBasis,"climate basis mismatch");
        var zoneInputs=resolved.Select(x=>new P.ZoneInput(x.Zone.Id,x.Profile.Id,x.Zone.ConditionedGrossFloorAreaSquareMetres,0.8*x.Zone.ConditionedGrossFloorAreaSquareMetres)).ToArray();
        Require(Near(project.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres),project.Building.ConditionedGrossFloorAreaSquareMetres)&&Near(zoneInputs.Sum(z=>z.GrossArea),served.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres)),"inconsistent building/zone areas");
        var days=Array.AsReadOnly(first.MonthlyUsageDays.ToArray());
        var pre=P.Calculate(plan.Owner,plan.BuildingId,plan.Physical,zoneInputs,days,first.DailyDhwHeatDemandWhPerSquareMetre,first.DailyHeatingHours,first.HeatingSetpointCelsius,climate.MonthlyOutdoorTemperatureCelsius.ToArray(),plan.Emissions.Where(e=>e.DhwOutlet is not null).ToDictionary(e=>e.Id,e=>e.DhwOutlet!));
        var operation=new B.Operation(days,first.DailyHeatingHours,first.DailyHeatingHours,first.DailyDhwHeatDemandWhPerSquareMetre,first.HeatingSetpointCelsius,pre.Common.StorageMeanTemperatureCelsius,Array.AsReadOnly(pre.Common.MeanPipeTemperatureCelsius.ToArray()),plan.HeatingPumpHours,fuelFactor,plan.Source+"; usage profile + common DHW operator"){HeatingPumpRating=plan.HeatingPumpRating};
        return new(plan,pre,operation,topology);
    }

    internal static void ValidateCommonScope(EawCalculationRequest request,int servedCount,string source)
    {
        var project=request.Project;
        Require(!string.IsNullOrWhiteSpace(source)&&request.HeatingDhwDefinitions.Count==0&&request.ActualReferenceMethod is null&&request.ReferenceComparisonMethod is null&&request.MonthlyEnergyNeedOverride is null&&!request.ActivateNativeEn48InNationalCalculate&&request.NativeSolarThermalPostingsByClimate.Count==0&&request.NativeBoilerCandidates.Count==0&&request.NativeHeatPumpCandidates.Count==0&&request.NativeAcceptedHydronicPumpCandidates.Count==0&&request.NativeSharedHeatPumpPlantEvidence.Count==0&&request.NativeEn48HeatingCandidates.Count==0&&request.NativeChpCandidates.Count==0&&request.NativeDistrictEnergyCandidates.Count==0&&request.NativeSharedThermalServicePlansByClimate.Count==0&&request.NativeR13HvacGraph is null&&request.NativeR13HvacSourceYears.Count==0,"competing calculation authority");
        Require(request.ExternalSystemEnergy==new IVANCALC.Eaw.Normative.At2025.H5050_1.H5050ExternalSystemEnergy()&&request.ExternalMonthlyConversionFactors.Count==0&&!request.UseOibReferenceBoilerCoefficientsInAllowableScenarios&&request.DistrictCoolingConversionApproval is null&&request.NativeFrozenPumps.Count==0&&request.NativePumpHourlySources.Count==0&&request.NativeAcceptedLuminaireCandidates.Count==0&&request.NativeWindElectricalCandidates.Count==0&&request.NativeElectricalBusEvidence.Count==0&&request.NativeHourlyElectricalBusEvidence.Count==0&&request.NativeAhuElectricalPostings.Count==0&&request.NativeHourlyCircuitSourceYears.Count==0&&request.NativeR14DirectGenerationStatus is null&&request.NativeR15SharedStorageDispatchStatus is null,"competing native or external energy authority");
        Require(request.NativeHourlyPumpThermalRoutings.Count==0&&request.NativeHourlyPumpOperatingPoints.Count==0&&request.NativePumpHydraulicControls.Count==0&&request.NativeCircuitHydraulicControls.Count==0&&request.NativePumpH5050Bindings.Count==0&&request.NativeElectricDeviceBindings.Count==0&&request.NativeUnifiedStorageEvidenceByClimate.Count==0&&request.NativeUnifiedStorageAtomicBindingsByClimate.Count==0&&request.NativeUnifiedSharedPlantBindingsByClimate.Count==0&&request.UnifiedVentilationPostings.Count==0,"competing native pump, storage or ventilation authorities");
        Require(project.ExternalBalanceTransfers.ZoneTransfers.All(z=>z.RecoverableDomesticHotWaterLosses.ToArray().All(v=>v==0)&&z.LightingHeatGains.ToArray().All(v=>v==0)),"competing project heat gains");
        Require(project.RegulatoryContext.BuildingCategory!=BuildingCategory.NonResidentialBuilding&&project.UseZones.Count>0&&servedCount>0&&project.UseZones.All(z=>z.IsHeated&&!z.IsCooled)&&project.VentilationDefinitions.All(x=>x.Mode==VentilationMode.Natural)&&request.LightingDefinitions.Count==0&&request.RltDefinitions.Count==0&&request.CoolingDefinitions.Count==0&&request.PhotovoltaicDefinitions.Count==0,"residential natural ventilation heating-only scope");
        Require(request.PreBalanceTransfers.ExternalBalanceTransfers.ZoneTransfers.All(z=>z.RecoverableDomesticHotWaterLosses.ToArray().All(v=>v==0)&&z.LightingHeatGains.ToArray().All(v=>v==0))&&request.PreBalanceTransfers.RltAirChangeTransfers.Count==0&&request.PreBalanceTransfers.LightingInputs.Count==0,"competing external pre-balance gains");
    }

    // The physical settlement owner is a set of generator/plant groups, not a
    // separate algorithm for a single shared plant versus independent plants.
    // These are already source-resolved physical owners; no preset or case ID
    // participates in partitioning the building's calculated thermal period.
    internal sealed record PreparedSet(IReadOnlyList<Prepared> Boilers,
        IReadOnlyList<H5056IndependentMonthlyPlantGroups.PreparedHeatPump> HeatPumps)
    {
        internal H5056DhwPreBalanceResult PreBalance=>new(
            Boilers.SelectMany(b=>b.PreBalance.Transfer.Zones).Concat(HeatPumps.SelectMany(h=>h.Network.PreBalance.Zones)).ToArray(),
            Boilers.SelectMany(b=>b.PreBalance.Transfer.Diagnostics).Concat(HeatPumps.SelectMany(h=>h.Network.PreBalance.Diagnostics)).ToArray());
    }
    internal static PreparedSet PreparePlantSet(EawCalculationRequest request,IUsageProfileService profiles,ClimateResult climate)
    {
        Require((request.SharedMonthlyPlan is null)!=(request.IndependentMonthlyPlantGroups is null),"exactly one physical plant-set source required");
        var plants=request.IndependentMonthlyPlantGroups is not null
            ?H5056IndependentMonthlyPlantGroups.Prepare(request,profiles,climate)
            :new PreparedSet(Array.AsReadOnly(new[]{Prepare(request,profiles,climate)}),Array.Empty<H5056IndependentMonthlyPlantGroups.PreparedHeatPump>());
        ValidatePlantRoster(request.Project.UseZones.Select(z=>z.Id.Value),plants.Boilers.Select(Describe)
            .Concat(plants.HeatPumps.Select(h=>(h.Source.GeneratorId,h.Source.Graph.Plants.Single().Id,
                (IReadOnlyList<string>)h.Network.PreBalance.Zones.Select(z=>z.ZoneId.Value).ToArray()))));
        return plants;
    }

    private static (string GeneratorId,string PlantId,IReadOnlyList<string> Zones) Describe(Prepared p)
        =>(p.Topology.Generator.Id,p.Topology.Plant.Id,p.PreBalance.Transfer.Zones.Select(z=>z.ZoneId.Value).ToArray());

    internal static void ValidatePlantRoster(IEnumerable<string> zoneRoster,
        IEnumerable<(string GeneratorId,string PlantId,IReadOnlyList<string> Zones)> groups)
    {
        var zones=zoneRoster.ToArray();var rows=groups.ToArray();
        var assigned=rows.SelectMany(g=>g.Zones).ToArray();
        Require(rows.Length>0&&zones.Length>0&&zones.All(z=>!string.IsNullOrWhiteSpace(z))&&
            zones.Distinct(StringComparer.Ordinal).Count()==zones.Length,"unique full-building physical zone roster required");
        Require(rows.All(g=>!string.IsNullOrWhiteSpace(g.GeneratorId)&&!string.IsNullOrWhiteSpace(g.PlantId)&&g.Zones.Count>0)&&
            rows.Select(g=>g.GeneratorId).Distinct(StringComparer.Ordinal).Count()==rows.Length&&
            rows.Select(g=>g.PlantId).Distinct(StringComparer.Ordinal).Count()==rows.Length,"each physical generator and plant must settle exactly once");
        Require(assigned.Length==zones.Length&&assigned.Distinct(StringComparer.Ordinal).Count()==assigned.Length&&
            assigned.ToHashSet(StringComparer.Ordinal).SetEquals(zones),"missing, duplicate or foreign zone in physical plant set");
    }

    internal static IReadOnlyList<B.Result> CompletePlantSet(IReadOnlyList<Prepared> plants,H5056HeatingPeriodResult period)
    {
        Require(period.ExecutableHeatingPeriodClosed,"complete full-building heating period required");
        ValidatePlantRoster(period.Zones.Select(z=>z.ZoneId.Value),plants.Select(Describe));
        var results=new List<B.Result>(plants.Count);
        foreach(var p in plants)
        {
            var zones=p.Plan.Emissions.Select(z=>z.Id).ToHashSet();
            // The one-group case consumes the original period, not a thermal
            // subproject. Multi-group execution partitions only the period rows.
            var groupPeriod=plants.Count==1?period:period with
                {Zones=Array.AsReadOnly(period.Zones.Where(z=>zones.Contains(z.ZoneId)).ToArray())};
            var result=Complete(p,groupPeriod);
            Require(result.Boundary.GeneratorId==p.Topology.Generator.Id&&result.Boundary.PlantId==p.Topology.Plant.Id,
                "physical owner identity changed during monthly settlement");
            results.Add(result);
        }
        return results.AsReadOnly();
    }

    internal static B.Result Complete(Prepared p,H5056HeatingPeriodResult period)
    {
        Require(period.ExecutableHeatingPeriodClosed&&period.Zones.Count==p.PreBalance.Transfer.Zones.Count,"unresolved monthly heating period");
        var plan=p.Plan;
        var locals=p.PreBalance.Transfer.Zones.Select(z=>{
            var thermal=period.Zones.Single(x=>x.ZoneId==z.ZoneId);
            for(int m=0;m<12;m++)Require(Near(thermal.Months[m].RecoverableDhwLossesKilowattHours,z.RecoverableDhwLossesKilowattHours[m]),"B8110 period did not consume shared DHW recovery");
            var emission=p.PreBalance.LocalEmission[z.ZoneId];var zero=MonthlyValues<EnergyKWh>.Zero;
            return new B.ZoneLocal(thermal,z.GrossFloorAreaSquareMetres,z.ReferenceFloorAreaSquareMetres,plan.Emissions.Single(e=>e.Id==z.ZoneId).Emission,zero,zero,emission,zero,emission,zero,"REF9L local emitters only; all distribution and storage building-owned");
        }).ToArray();
        var result=B.Calculate(plan.Owner,plan.BuildingId,plan.Generator,plan.Auxiliary,plan.Physical,p.Operation,locals,plan.Emissions.Any(e=>e.DhwOutlet is not null));
        P.VerifyFinal(p.PreBalance,result);
        return result;
    }
}
