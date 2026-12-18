using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation.Ventilation;
using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF9N: independent building-only allowable demand and reference gas plant sizing.
/// Reuses the existing native H5050 maximum-transmission and demand evaluators.
/// The same RK conductance and equipment design are used for SK. No installed generator
/// power, installed loss values, or HEB are used. This is not a full reference plant execution:
/// local branches, physical heat destinations, auxiliary/runtime and reference service balance
/// are materialized by REF9O with explicit reference pipe fractions; no statutory admission.</summary>
public static class H5050SharedAllowableDesign
{
    // B9 comparison convention for a central stored reference network.
    internal static bool StoredDhwCirculation(BuildingCategory category) =>
        category != BuildingCategory.SingleFamilyHouse;

    public sealed record ZoneDemand(string ZoneId,IReadOnlyList<double> MonthlyHwbKilowattHours);
    public sealed record ClimateDemand(ClimateBasis Climate,IReadOnlyList<double> MonthlyHwbKilowattHours,IReadOnlyList<ZoneDemand> Zones)
    { public double AnnualHwbKilowattHours=>MonthlyHwbKilowattHours.Sum(); }
    public sealed record ReferenceDimensions(double HeatingDistributionMetres,double HeatingRiserMetres,double HeatingBranchMetres,
        double DhwDistributionMetres,double DhwRiserMetres,double DhwBranchMetres,double DhwCirculationDistributionMetres,double DhwCirculationRiserMetres,double StorageLitres);
    public sealed record Receipt(H5050AllowableHwbDiagnostic.DesignBenchmark Benchmark,H5050TransmissionIterationResult Iteration,
        double ReferenceVentilationWattsPerKelvin,double ReferenceAreaSquareMetres,double GrossAreaSquareMetres,
        double HeatingPowerKilowatts,double DhwPowerKilowatts,H5056HeatingGenerationInput Generator,
        ReferenceDimensions Dimensions,double DesignFlowCelsius,double DesignReturnCelsius,
        bool CategoryCirculation,ClimateDemand Reference,ClimateDemand Site,string Source)
    {
        public bool StatutoryAdmission=>false;
        // H5050-1:2025-10-15 Foreword (p.4) and Introduction (p.5): definition
        // and calculation section for Gesamtenergieeffizienzfaktor were removed.
        public bool FgeeApplicable=>false;
        public string FgeeAuthority=>"H5050-1:2025-10-15, pp.4–5: fGEE removed; final/primary energy dual proof retained.";
        public H5050SharedReferenceSettlement.Allocation? ResolvedPipeAllocation {get;init;}
        public H5050SharedReferenceSettlement.Components? ReferenceComponents {get;init;}
        public H5050SharedReferenceSettlement.Components? SiteComponents {get;init;}
        public H5050SharedReferenceSettlement.Result? ReferenceEnergy {get;init;}
        public H5050SharedReferenceSettlement.Result? SiteEnergy {get;init;}
        public string? EnergyHold {get;init;}
        public bool FullReferenceEnergyAvailable=>ReferenceEnergy is not null&&SiteEnergy is not null;
        // The allowable LT iteration is not a real-envelope design rating.
        public double? RealReferenceDesignTransmission {get;init;}
        public bool UsesRealReferenceTransmission=>RealReferenceDesignTransmission.HasValue;
        public double EquipmentDesignTransmission=>RealReferenceDesignTransmission??Iteration.TransmissionConductanceWattsPerKelvin;
    }
    private static void Require(bool ok,string detail){if(!ok)throw new InvalidOperationException("REF9N-HOLD: "+detail);}
    public static bool Supports(AssessmentType assessment)=>assessment is AssessmentType.NewBuilding or AssessmentType.MajorRenovation;
    public static Receipt Calculate(EawOrchestrationResult rk,EawOrchestrationResult sk)
    {
        ArgumentNullException.ThrowIfNull(rk);ArgumentNullException.ThrowIfNull(sk);
        var request=rk.Request;var project=request.Project;
        Require(rk.Exception is null&&sk.Exception is null&&rk.Climate?.Basis==ClimateBasis.Reference&&sk.Climate?.Basis==ClimateBasis.Site&&
            request.ComparisonReferenceVentilation&&sk.Request.ComparisonReferenceVentilation&&request.SharedMonthlyPlan is {CalculateBothActualClimates:true,IncludeReferenceVentilation:true,FuelCarrier:H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass}&&
            ReferenceEquals(project,sk.Request.Project)&&ReferenceEquals(request.SharedMonthlyPlan,sk.Request.SharedMonthlyPlan)&&request.Policies==sk.Request.Policies,
            "paired native RK/SK reference ventilation runs from the same physical request required");
        var thermal=CalculateThermal(rk,sk);
        var plan=request.SharedMonthlyPlan!;
        return Settle(rk,sk,thermal,plan.FuelCarrier!.Value,plan.UseZoneBasedReferenceTopology,plan.ReferencePipeAllocation,false);
    }

    public sealed record ThermalDesign(H5050AllowableHwbDiagnostic.DesignBenchmark Benchmark,H5050TransmissionIterationResult Iteration,
        double ReferenceVentilationWattsPerKelvin,double GrossAreaSquareMetres,ClimateDemand Reference,ClimateDemand Site);
    private sealed record ThermalContext(ThermalDesign Design,MonthlyDemandResult Rd,MonthlyDemandResult Sd,
        TransmissionConductanceResult Transmission,VentilationConductanceResult Rv,VentilationConductanceResult Sv,IUsageProfileService Profiles)
    {
        public IReadOnlyDictionary<H5050ScenarioKind,MonthlyDemandResult>? ReferenceThermal {get;init;}
    }

    // Called only by the independent group execution owner using paired runs of one frozen request.
    internal static (ThermalDesign Thermal,Receipt? Plant,string? Hold) CalculateIndependent(EawOrchestrationResult rk,EawOrchestrationResult sk)
    {
        var groups=rk.Request.IndependentMonthlyPlantGroups;
        Require(groups is not null&&sk.Request.IndependentMonthlyPlantGroups is not null&&rk.IndependentMonthlyPlantSettlement is not null&&sk.IndependentMonthlyPlantSettlement is not null,
            "independent group reference ventilation receipts required");
        var thermal=CalculateThermal(rk,sk);
        if(groups!.HeatPumps is {Count:>0})
            return (thermal.Design,null,"Independent HP/hybrid reference equipment sizing and allocation not yet qualified; thermal design only.");
        var carriers=groups.Groups.Select(g=>g.FuelCarrier!.Value).Distinct().ToArray();
        // No validated rule selects one reference fuel or a multi-plant allocation from mixed installed fuels.
        if(carriers.Length!=1)return (thermal.Design,null,"REF14B6: mixed-carrier independent reference plant authority unavailable; thermal target only.");
        if(rk.Request.Project.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||rk.Request.Project.RegulatoryContext.AssessmentType!=AssessmentType.NewBuilding)
            return (thermal.Design,null,"REF14B6: independent common reference topology is limited to EFH new-building comparisons.");
        // Explicit comparative model: one building-wide reference plant from the existing BF/area
        // topology, independent of the installed group partition and ratings. Not statutory admission.
        try { var plant=Settle(rk,sk,thermal,carriers[0],true,null,true); return (thermal.Design,plant,plant.EnergyHold); }
        catch(InvalidOperationException ex){return (thermal.Design,null,ex.Message);}
        catch(ArgumentException ex){return (thermal.Design,null,ex.Message);}
    }

    // Resolve the independent HP technology from physical installed service
    // ownership; a hybrid explicitly comparing against monovalent reference
    // is eligible, but a separate mixed-technology allocation is not guessed.
    internal static bool UsesIndependentHeatPumpReference(H5056IndependentMonthlyPlantGroups groups)
        =>groups.Groups.Count==0&&groups.HeatPumps is {Count:>0}&&groups.HeatPumps.All(h=>
            h.Classification is {GeneratorKind:H5056GeneratorKind.HeatPump,Fuel:H5056EnergyCarrier.Electricity}&&
            (h.Services.EffectiveBackup is null||h.Services.EffectiveBackup.CompareAgainstMonovalentReference));

    internal static (ThermalDesign Thermal,H5050SharedReferenceSettlement.IndependentHeatPumpPair? Reference,
        H5050SharedReferenceSettlement.IndependentHeatPumpPair? Allowable,string? ReferenceHold,string? AllowableHold)
        CalculateIndependentHeatPump(EawOrchestrationResult rk,EawOrchestrationResult sk)
    {
        var groups=rk.Request.IndependentMonthlyPlantGroups??throw new InvalidOperationException("Missing installed plant set.");
        Require(UsesIndependentHeatPumpReference(groups),"independent HP reference technology unresolved");
        var thermal=CalculateThermal(rk,sk);
        string? referenceHold=null,allowableHold=null;
        H5050SharedReferenceSettlement.IndependentHeatPumpPair? reference=null,allowable=null;
        try
        {
            // Real transmission and independently resolved reference ventilation.
            reference=H5050SharedReferenceSettlement.CalculateIndependentHeatPumpPair(rk,sk,
                rk.MonthlyDemand!,sk.MonthlyDemand!,rk.Transmission!,thermal.Rv,thermal.Sv,thermal.Profiles,true);
        }
        catch(InvalidOperationException ex){referenceHold=ex.Message;}
        catch(ArgumentException ex){referenceHold=ex.Message;}
        try
        {
            // A second independent design on the allowable scaled RK envelope.
            allowable=H5050SharedReferenceSettlement.CalculateIndependentHeatPumpPair(rk,sk,
                thermal.Rd,thermal.Sd,thermal.Transmission,thermal.Rv,thermal.Sv,thermal.Profiles,false);
        }
        catch(InvalidOperationException ex){allowableHold=ex.Message;}
        catch(ArgumentException ex){allowableHold=ex.Message;}
        return (thermal.Design,reference,allowable,referenceHold,allowableHold);
    }

    public sealed record ServiceAllocation(string Id,H5050ReferenceGenerator Technology,IReadOnlyList<ZoneId> Zones,string Source);
    public sealed record AllocatedPlant(ServiceAllocation Allocation,Receipt? Boiler,H5050SharedReferenceSettlement.IndependentHeatPumpPair? HeatPump);
    public sealed record AllocatedState(H5050ScenarioResult Scenario,MonthlyValues<EnergyKWh> UsefulHeating);
    public sealed record AllocatedPair(IReadOnlyList<AllocatedPlant> Plants,AllocatedState Reference,AllocatedState Site,string Source)
    {
        public bool StatutoryAdmission=>false;
    }

    // Technology follows the existing OIB family mapping, service ownership
    // follows the declared graph. No installed energy fraction or rating is used.
    public static IReadOnlyList<ServiceAllocation> ResolveServiceAllocation(H5056IndependentMonthlyPlantGroups groups)
    {
        groups.ValidateTopology(groups.ServedZones());
        var source="Engineering reference allocation by exclusive installed RH/TW service roster; OIB technology mapping, not statutory allocation authority";
        var rows=groups.Groups.Select(g=>(Technology:g.FuelCarrier==H5056EnergyCarrier.Biomass?
            H5050ReferenceGenerator.Pellet:H5050ReferenceGenerator.GasCondensing,Zones:g.Emissions.Select(z=>z.Id).ToArray()))
            .Concat((groups.HeatPumps??Array.Empty<H5056IndependentMonthlyPlantGroups.HeatPumpGroup>()).Select(h=>{
                Require(h.Services.EffectiveBackup is null||h.Services.EffectiveBackup.CompareAgainstMonovalentReference,
                    "hybrid reference technology requires an independently declared monovalent reference");
                return (Technology:H5050ReferenceGenerator.AirWaterHeatPump,Zones:h.Emissions.Select(z=>z.Id).ToArray());
            })).OrderBy(x=>x.Zones.Select(z=>z.Value).OrderBy(z=>z,StringComparer.Ordinal).First(),StringComparer.Ordinal).ToArray();
        return Array.AsReadOnly(rows.Select((x,i)=>new ServiceAllocation("ReferencePlant-"+(i+1),x.Technology,
            Array.AsReadOnly(x.Zones.OrderBy(z=>z.Value,StringComparer.Ordinal).ToArray()),source)).ToArray());
    }
    internal static (ThermalDesign Thermal,AllocatedPair? Reference,AllocatedPair? Allowable,string? ReferenceHold,string? AllowableHold)
        CalculateAllocated(EawOrchestrationResult rk,EawOrchestrationResult sk)
    {
        var groups=rk.Request.IndependentMonthlyPlantGroups??throw new InvalidOperationException("Missing physical plant set.");
        Require(groups.UseServiceOwnedReferenceAllocation&&rk.Request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse&&
            rk.Request.Project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding,"explicit residential reference allocation policy required");
        var thermal=CalculateThermal(rk,sk);
        AllocatedPair? reference=null,allowable=null;string? rh=null,zh=null;
        try{reference=ExecuteAllocated(rk,sk,thermal with{Rd=rk.MonthlyDemand!,Sd=sk.MonthlyDemand!,Transmission=rk.Transmission!},groups,true);}
        catch(InvalidOperationException ex){rh=ex.Message;}catch(ArgumentException ex){rh=ex.Message;}
        try{allowable=ExecuteAllocated(rk,sk,thermal,groups,false);}
        catch(InvalidOperationException ex){zh=ex.Message;}catch(ArgumentException ex){zh=ex.Message;}
        return (thermal.Design,reference,allowable,rh,zh);
    }
    private static AllocatedPair ExecuteAllocated(EawOrchestrationResult rk,EawOrchestrationResult sk,ThermalContext thermal,
        H5056IndependentMonthlyPlantGroups groups,bool realReference)
    {
        var project=rk.Request.Project;var roster=project.UseZones.Select(z=>z.Id).ToHashSet();
        var allocations=ResolveServiceAllocation(groups);
        Require(allocations.SelectMany(a=>a.Zones).Count()==roster.Count&&
            allocations.SelectMany(a=>a.Zones).ToHashSet().SetEquals(roster),"exact reference service coverage");
        var plants=new List<AllocatedPlant>();
        foreach(var allocation in allocations)
        {
            var scope=allocation.Zones.ToHashSet();
            if(allocation.Technology==H5050ReferenceGenerator.AirWaterHeatPump)
            {
                var hp=H5050SharedReferenceSettlement.CalculateIndependentHeatPumpPair(rk,sk,thermal.Rd,thermal.Sd,
                    thermal.Transmission,thermal.Rv,thermal.Sv,thermal.Profiles,realReference,scope);
                plants.Add(new(allocation,null,hp));
            }
            else
            {
                var carrier=allocation.Technology==H5050ReferenceGenerator.Pellet?H5056EnergyCarrier.Biomass:H5056EnergyCarrier.NaturalGas;
                var boiler=Settle(rk,sk,thermal,carrier,true,null,false,realReference:realReference,scope:scope);
                Require(boiler.FullReferenceEnergyAvailable,allocation.Id+": "+boiler.EnergyHold);
                plants.Add(new(allocation,boiler,null));
            }
        }
        var household=new H5050HouseholdElectricityCalculator().Calculate(project,thermal.Profiles);
        var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
        const string note="Independent service-owned reference plant set; engineering allocation and sizing only; no statutory admission.";
        MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
        AllocatedState Publish(bool site)
        {
            var kind=realReference?(site?H5050ScenarioKind.ReferenceVentilationSiteClimate:H5050ScenarioKind.ReferenceVentilationReferenceClimate):
                (site?H5050ScenarioKind.AllowableSiteClimate:H5050ScenarioKind.AllowableReferenceClimate);
            var service=new H5050MonthlyServiceSettlement();
            var parts=new List<H5050ScenarioResult>();var useful=new List<MonthlyValues<EnergyKWh>>();
            foreach(var plant in plants)
            {
                H5050ScenarioResult energy;
                if(plant.HeatPump is {} hp)
                {
                    var x=site?hp.Site:hp.Reference;energy=x.Scenario;useful.Add(x.UsefulHeating);
                }
                else
                {
                    var x=(site?plant.Boiler!.SiteEnergy:plant.Boiler!.ReferenceEnergy)!;
                    energy=x.Scenario;useful.Add(x.ExecutedReferenceDemand!.HeatingDemand);
                }
                Require(energy.Scenario==kind&&!energy.IsComplete&&energy.HouseholdOrOperationalElectricity.AnnualSum==0,
                    "reference plant state or building electricity ownership mismatch");
                H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(energy);
                parts.Add(energy);
                foreach(var flow in energy.Ledger.Flows.Where(f=>f.Use!=H5050EnergyUse.HouseholdElectricity))
                    service.Post(flow with{SourceId=plant.Allocation.Id+"/"+flow.SourceId});
            }
            service.Post(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,"REFERENCE/HHSB",retainZero:true);
            var ledger=service.Freeze();var heb=V(m=>parts.Sum(p=>p.HeatingEnergyDemand[m]));
            var result=H5050MonthlyServiceSettlement.Calculate(new H5050ScenarioInput(kind,ledger,heb,
                MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,area,false,note))
                with{ExecutionProfileId="IndependentServiceAllocation-v1"};
            Require(Enumerable.Range(0,12).All(m=>Math.Abs(result.FinalEnergyDemand[m]-heb[m]-household[m])<1e-6&&
                Math.Abs(result.FinalEnergyDemand[m]-ledger.Flows.Sum(f=>f.EnergyKilowattHours[m]))<1e-6),
                "allocated reference state carrier closure");
            H5050ScenarioCalculator.VerifyMonthlyCarrierBalance(result);
            return new(result,V(m=>useful.Sum(x=>x[m])));
        }
        return new(plants.AsReadOnly(),Publish(false),Publish(true),note);
    }

    // Existing B9 combined-rating convention and REF9O/P reference network.
    internal static Receipt CalculateOrdinaryDistrict(EawOrchestrationResult rk,EawOrchestrationResult sk,EawOrchestrationResult? actualRk=null,EawOrchestrationResult? actualSk=null)
    {
        Require(rk.Request.OrdinaryDistrictEvidence is {Carrier:H5050EnergyCarrier.DistrictHeatNonRenewable}&&
            sk.Request.OrdinaryDistrictEvidence==rk.Request.OrdinaryDistrictEvidence&&
            (rk.Request.Project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse||H5050OrdinaryDistrictProduction.IsDefaultNwgDx(rk.Request))&&
            rk.Request.Project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding,
            "ordinary district reference requires qualified EFH or symmetric NWG default");
        var nwg=H5050OrdinaryDistrictProduction.IsDefaultNwgDx(rk.Request);
        var thermal=CalculateThermal(rk,sk);
        if(nwg)
        {
            Require(actualRk is not null&&actualSk is not null&&actualRk.Request.Project==rk.Request.Project&&actualSk.Request.Project==sk.Request.Project&&
                !actualRk.Request.ComparisonReferenceVentilation&&!actualSk.Request.ComparisonReferenceVentilation&&actualRk.Climate?.Basis==ClimateBasis.Reference&&actualSk.Climate?.Basis==ClimateBasis.Site&&
                actualRk.OrdinaryDistrictStates is {Count:1}&&actualSk.OrdinaryDistrictStates is {Count:1},"NWG B9 physical gain/installed cooling basis missing");
            return Settle(actualRk!,actualSk!,thermal,H5056EnergyCarrier.DistrictHeat,true,null,false);
        }
        return Settle(rk,sk,thermal,H5056EnergyCarrier.DistrictHeat,true,null,false);
    }

    /// <summary>Separate mixed-service reference benchmarks. The conventional
    /// combined gas comparator supplies the heating-service boundary only;
    /// the direct-electric DHW comparator is a separately sized air/water HP.
    /// Neither the combined gas DHW nor a source-open HP is a Zul posting.</summary>
    public sealed record CommonMixedBenchmark(Receipt ConventionalHeating,
        H5056DhwLossInput HeatPumpDhwTopology,double HeatPumpHeatingRatingKw,double HeatPumpDhwRatingKw,
        double HeatPumpCombinedRatingKw,H5056DhwLossDiagnostics ReferenceDhw,H5056DhwLossDiagnostics SiteDhw)
    {
        public bool StatutoryAdmission=>false;
        public H5050SharedReferenceSettlement.HeatPumpBenchmark? ReferenceHeatPump {get;init;}
        public H5050SharedReferenceSettlement.HeatPumpBenchmark? SiteHeatPump {get;init;}
        public H5050SharedReferenceSettlement.MixedHeatingSettlement? ReferenceMixedHeating {get;init;}
        public H5050SharedReferenceSettlement.MixedHeatingSettlement? SiteMixedHeating {get;init;}
        public string? HeatPumpHold {get;init;}
        public H5050SharedReferenceSettlement.MixedAllowableSettlement? ReferenceAllowable {get;init;}
        public H5050SharedReferenceSettlement.MixedAllowableSettlement? SiteAllowable {get;init;}
        public string? AllowableAirHold {get;init;}
        public H5050ApEquivalentServiceSettlement.NwgAnnualEq84? AnnualReferenceRequirement {get;init;}
        public H5050SharedReferenceSettlement.ReferenceFanSettlement? ReferenceFan {get;init;}
        public H5050SharedReferenceSettlement.ReferenceFanSettlement? SiteFan {get;init;}
        public string? ReferenceFanHold {get;init;}
        public RealEnvelopeReferencePair? IndependentReference {get;init;}
        public string? IndependentReferenceHold {get;init;}
        public IReadOnlyDictionary<H5050ScenarioKind,MonthlyDemandResult>? ReferenceThermal {get;init;}
        public IReadOnlyList<ExecutionFailure> ExecutionFailures {get;init;}=Array.Empty<ExecutionFailure>();
    }

    public sealed record ExecutionFailure(string Boundary,string Reason);

    public sealed record RealEnvelopeReferencePair(Receipt Conventional,
        H5050SharedReferenceSettlement.HeatPumpBenchmark ReferenceHp,H5050SharedReferenceSettlement.HeatPumpBenchmark SiteHp,
        H5050SharedReferenceSettlement.MixedAllowableSettlement Reference,H5050SharedReferenceSettlement.MixedAllowableSettlement Site)
    {
        public bool StatutoryAdmission=>false;
    }

    internal static CommonMixedBenchmark CalculateCommonMixedHeatingBenchmark(EawOrchestrationResult rk,EawOrchestrationResult sk,
        EawOrchestrationResult refRk,EawOrchestrationResult refSk)
    {
        var request=rk.Request;var project=request.Project;
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        Require(request.CommonMonthlyHeatingSource is not null&&sk.Request.CommonMonthlyHeatingSource==request.CommonMonthlyHeatingSource&&
            refRk.Request.CommonMonthlyHeatingSource==request.CommonMonthlyHeatingSource&&refSk.Request.CommonMonthlyHeatingSource==request.CommonMonthlyHeatingSource&&
            ReferenceEquals(project,sk.Request.Project)&&ReferenceEquals(project,refRk.Request.Project)&&ReferenceEquals(project,refSk.Request.Project)&&
            rk.CommonMonthlyActualEnergy?.Scenario==H5050ScenarioKind.RealReferenceClimate&&sk.CommonMonthlyActualEnergy?.Scenario==H5050ScenarioKind.RealSiteClimate&&
            refRk.CommonMonthlyReferenceEnergy?.Scenario==H5050ScenarioKind.ReferenceVentilationReferenceClimate&&
            refSk.CommonMonthlyReferenceEnergy?.Scenario==H5050ScenarioKind.ReferenceVentilationSiteClimate&&
            project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding&&project.UseZones.Count>1&&
            project.UseZones.All(z=>z.ResolveUsageProfile(profiles).Id==new UsageProfileId("OFFICE"))&&
            request.HeatingDhwDefinitions.Count==project.UseZones.Count&&request.HeatingDhwDefinitions.All(d=>
                d.GeneratorClassification is {GeneratorKind:H5056GeneratorKind.Boiler,Fuel:H5056EnergyCarrier.NaturalGas,IndependentProductionGenerator:true}&&
                d.DhwTopology?.GeneratorConnection==H5056DhwGeneratorConnection.IndependentDirectElectric),
            "common mixed gas heating and separate direct-electric OFFICE DHW benchmark scope required");
        var category=project.RegulatoryContext.BuildingCategory;
        foreach(var d in request.HeatingDhwDefinitions)
        {
            var mixed=H5050ReferenceEquipmentPlanner.Resolve(d,category);
            // Resolve the conventional hypothetical reference independently of
            // the actual electric DHW connection. This is a plan projection,
            // not a mutation of the actual graph or a combined Actual boiler.
            var conventional=H5050ReferenceEquipmentPlanner.Resolve(d with{DhwTopology=null},category);
            Require(mixed.DirectElectricBenchmark is {HeatingApplies:false,DhwApplies:true,Circulation:true}&&
                conventional.ReferenceGenerator==H5050ReferenceGenerator.GasCondensing,
                "OIB section 8.2.3 / 8.3 separate service plans required");
        }
        var thermal=CalculateThermal(refRk,refSk,commonMixed:true);
        // Certificate reference HWB is the already executed residential
        // analogue, not the equipment balance with reference DHW recovery.
        // Preserve the exact monthly baseline and the independent height
        // convention used by the retained H5050 reference-demand operator.
        H5050BuildingDemandStateResult CertificateDemand(H5050ScenarioKind kind)
        {
            var baselines=thermal.ReferenceThermal??throw new InvalidOperationException("Missing canonical reference thermal baselines.");
            var d=baselines[kind];
            var allowable=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate;
            var rkBasis=kind is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.ReferenceVentilationReferenceClimate;
            var climate=rkBasis?refRk:refSk;
            var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
            var view=H5050ScenarioMaterializer.ResolveReferenceDemandView(project,profiles);
            Require(view.IsNwgResidentialAnalogue&&d.ClimateBasis==(rkBasis?ClimateBasis.Reference:ClimateBasis.Site)&&
                d.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&
                d.Zones.Count==project.UseZones.Count&&d.CoolingDemand.ToArray().All(v=>v==0),
                "reference certificate heating-only baseline identity");
            var raw=d.AnnualHeatingDemandKilowattHours/area;
            return new(kind,d.HeatingDemand,d.CoolingDemand,raw,raw*view.ComputedReferenceHeatingDemandHeightFactor,0,null,
                allowable?thermal.Design.Iteration.TransmissionConductanceWattsPerKelvin:climate.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin,
                (rkBasis?thermal.Rv:thermal.Sv).TotalConductanceHeating[0],
                view.ReferenceUsageProfileId,view.ComputedReferenceHeatingDemandHeightFactor,view.AllowableBenchmarkHeightFactor,
                true,false,H5050ReferenceDemandConventions.NwgReferenceInterpretationId,
                "H5050 section 7.2.7 building-only residential analogue; same canonical reference thermal baseline; cooling is not evaluated in this heating-only view. Independent physical reference cooling is reported separately.");
        }
        var gas=Settle(rk,sk,thermal,H5056EnergyCarrier.NaturalGas,true,null,false,commonMixed:true);
        var profile=project.UseZones[0].ResolveUsageProfile(profiles);
        var bf=gas.ReferenceAreaSquareMetres;
        var hpPlan=H5050ReferenceEquipmentPlanner.Resolve(request.HeatingDhwDefinitions[0],category).DirectElectricBenchmark!;
        const string hpSource="OIB RL6 section 8.3 direct-electric DHW comparator, one independently sized circulating A/W reference; H5056 Tables 4–17; component-only";
        double W(H5056DhwPipeSection section)=>H5056DhwLossCatalog.DefaultLengthMetres(bf,section,H5056DhwUsageCategory.OfficeRestaurantEducationRetail);
        var hpDhw=new H5056DhwLossInput(H5056DhwFittingType.TwoHandle,H5056DhwAccountingType.Individual,
            H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,
            H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.EqualDiameterPre2025,true,hpPlan.Circulation,
            H5056DhwBranchMaterial.Plastic,H5056DhwUsageCategory.OfficeRestaurantEducationRetail,hpPlan.DhwStorage,
            false,false,true,H5056PipeLocation.Unconditioned,1,null,false,false,hpSource)
        {
            DistributionLengthMetres=W(H5056DhwPipeSection.Distribution),RiserLengthMetres=W(H5056DhwPipeSection.Riser),
            BranchLengthMetres=W(H5056DhwPipeSection.Branch),CirculationDistributionLengthMetres=W(H5056DhwPipeSection.CirculationDistribution),
            CirculationRiserLengthMetres=W(H5056DhwPipeSection.CirculationRiser),
            StorageVolumeLitres=H5056DhwLossCatalog.StorageVolumeLitres(hpPlan.DhwStorage,bf)
        };
        var h=gas.HeatingPowerKilowatts;var w=gas.DhwPowerKilowatts;
        var hpCombined=H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(h,w);
        H5056DhwLossDiagnostics Loss(EawOrchestrationResult run)=>H5056DhwLossCalculator.Calculate(
            H5056HeatingDhwPreset.EfhGroundwaterHeatPump,hpDhw,gas.GrossAreaSquareMetres,bf,profile.MonthlyUsageDays.ToArray(),
            profile.DailyHeatingHours,run.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),profile.HeatingSetpointCelsius);
        var rd=Loss(rk);var sd=Loss(sk);
        Require(rd.SystemUnitCount==1&&sd.SystemUnitCount==1&&rd.StorageVolumePerSystemLitres==sd.StorageVolumePerSystemLitres&&
            rd.ConditionedStorageLosses.AnnualSum==0&&sd.ConditionedStorageLosses.AnnualSum==0&&
            new[]{rd,sd}.All(d=>Enumerable.Range(0,12).All(m=>
                Math.Abs(d.RecoverableLosses[m]-H5056NormativeEquationKernel.Eq21RecoverableDhwLosses(d.EmissionLosses[m],
                    d.ConditionedDistributionLosses[m],0,d.BranchTemperatureChangeLosses[m]))<=1e-8)),
            "independent heat-pump reference DHW recovery does not close");
        var benchmark=new CommonMixedBenchmark(gas,hpDhw,h,w,hpCombined,rd,sd)
            {ReferenceThermal=thermal.ReferenceThermal};
        // These are a dependency graph, not sequential qualification phases.
        // A failure in a climate or in the allowable design must not hide an
        // independently executable real-envelope reference or fan boundary.
        var failures=new List<ExecutionFailure>();
        T? Try<T>(string boundary,Func<T> calculate) where T:class
        {
            try{return calculate();}
            catch(InvalidOperationException ex){failures.Add(new(boundary,ex.Message));return null;}
            catch(ArgumentException ex){failures.Add(new(boundary,ex.Message));return null;}
        }
        void Missing(string boundary,string reason)=>failures.Add(new(boundary,reason));
        if(gas.ReferenceEnergy is null||gas.SiteEnergy is null)Missing("Zul/Conventional",gas.EnergyHold??"Missing conventional reference energy");
        var rkHp=Try("Zul/RK/HP",()=>H5050SharedReferenceSettlement.CalculateHeatPumpBenchmark(gas,rk,thermal.Rd,thermal.Transmission,thermal.Rv,profiles,hpDhw,rd,hpCombined));
        var skHp=Try("Zul/SK/HP",()=>H5050SharedReferenceSettlement.CalculateHeatPumpBenchmark(gas,sk,thermal.Sd,thermal.Transmission,thermal.Sv,profiles,hpDhw,sd,hpCombined));
        var rkMixed=rkHp is not null&&gas.ReferenceEnergy is not null?Try("Zul/RK/Mixed",()=>H5050SharedReferenceSettlement.SelectMixedHeatingServices(gas.ReferenceEnergy,rkHp)):null;
        var skMixed=skHp is not null&&gas.SiteEnergy is not null?Try("Zul/SK/Mixed",()=>H5050SharedReferenceSettlement.SelectMixedHeatingServices(gas.SiteEnergy,skHp)):null;
        var zulR=rkMixed is not null&&rkHp is not null?Try("Zul/RK/Air",()=>H5050SharedReferenceSettlement.CalculateMixedAllowable(rk,rkMixed,rkHp,profiles,CertificateDemand(H5050ScenarioKind.AllowableReferenceClimate))):null;
        var zulS=skMixed is not null&&skHp is not null?Try("Zul/SK/Air",()=>H5050SharedReferenceSettlement.CalculateMixedAllowable(sk,skMixed,skHp,profiles,CertificateDemand(H5050ScenarioKind.AllowableSiteClimate))):null;
        benchmark=benchmark with{ReferenceHeatPump=rkHp,SiteHeatPump=skHp,
            ReferenceMixedHeating=rkMixed,SiteMixedHeating=skMixed,ReferenceAllowable=zulR,SiteAllowable=zulS};
        // Real-envelope reference has its own conductance, gain state, heating
        // design and independent HP receipt. It cannot depend on successful
        // Zul cooling or reuse the allowable HP prebalance for its fan calendar.
        var real=Try("Ref/Envelope",()=>{
            var realT=refRk.Transmission??throw new InvalidOperationException("Missing real reference LT");
            var realR=refRk.MonthlyDemand??throw new InvalidOperationException("Missing real-envelope Ref RK demand");
            var realS=refSk.MonthlyDemand??throw new InvalidOperationException("Missing real-envelope Ref SK demand");
            var realRv=refRk.Ventilation??throw new InvalidOperationException("Missing Ref RK LV");
            var realSv=refSk.Ventilation??throw new InvalidOperationException("Missing Ref SK LV");
            return thermal with{Transmission=realT,Rd=realR,Sd=realS,Rv=realRv,Sv=realSv,
                Design=thermal.Design with{ReferenceVentilationWattsPerKelvin=realRv.TotalConductanceHeating[0]}};
        });
        if(real is not null)
        {
            var realGas=Try("Ref/Conventional",()=>Settle(rk,sk,real,H5056EnergyCarrier.NaturalGas,true,null,false,commonMixed:true,realReference:true));
            if(realGas is not null)
            {
                if(realGas.ReferenceEnergy is null||realGas.SiteEnergy is null)Missing("Ref/Conventional",realGas.EnergyHold??"Missing conventional reference energy");
                var rating=H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(realGas.HeatingPowerKilowatts,realGas.DhwPowerKilowatts);
                var fanR=Try("Actual/RK/RefFan",()=>H5050SharedReferenceSettlement.CalculateReferenceFanSettlement(rk,refRk,realGas,hpDhw,rd,profiles));
                var fanS=Try("Actual/SK/RefFan",()=>H5050SharedReferenceSettlement.CalculateReferenceFanSettlement(sk,refSk,realGas,hpDhw,sd,profiles));
                var hpR=Try("Ref/RK/HP",()=>H5050SharedReferenceSettlement.CalculateHeatPumpBenchmark(realGas,rk,real.Rd,real.Transmission,real.Rv,profiles,hpDhw,rd,rating));
                var hpS=Try("Ref/SK/HP",()=>H5050SharedReferenceSettlement.CalculateHeatPumpBenchmark(realGas,sk,real.Sd,real.Transmission,real.Sv,profiles,hpDhw,sd,rating));
                benchmark=benchmark with{ReferenceFan=fanR,SiteFan=fanS};
                var mixedR=hpR is not null&&realGas.ReferenceEnergy is not null?Try("Ref/RK/Mixed",()=>H5050SharedReferenceSettlement.SelectMixedHeatingServices(realGas.ReferenceEnergy,hpR)):null;
                var mixedS=hpS is not null&&realGas.SiteEnergy is not null?Try("Ref/SK/Mixed",()=>H5050SharedReferenceSettlement.SelectMixedHeatingServices(realGas.SiteEnergy,hpS)):null;
                var airR=mixedR is not null&&hpR is not null?Try("Ref/RK/Air",()=>H5050SharedReferenceSettlement.CalculateMixedAllowable(rk,mixedR,hpR,profiles,CertificateDemand(H5050ScenarioKind.ReferenceVentilationReferenceClimate))):null;
                var airS=mixedS is not null&&hpS is not null?Try("Ref/SK/Air",()=>H5050SharedReferenceSettlement.CalculateMixedAllowable(sk,mixedS,hpS,profiles,CertificateDemand(H5050ScenarioKind.ReferenceVentilationSiteClimate))):null;
                if(hpR is not null&&hpS is not null&&airR is not null&&airS is not null)
                    benchmark=benchmark with{IndependentReference=new(realGas,hpR,hpS,airR,airS)};
            }
        }
        string? Hold(Func<ExecutionFailure,bool> predicate)
        {var messages=failures.Where(predicate).Select(f=>f.Boundary+": "+f.Reason).ToArray();return messages.Length==0?null:string.Join("; ",messages);}
        return benchmark with{ExecutionFailures=Array.AsReadOnly(failures.ToArray()),
            HeatPumpHold=Hold(f=>f.Boundary.StartsWith("Zul/",StringComparison.Ordinal)&&!f.Boundary.EndsWith("/Air",StringComparison.Ordinal)),
            AllowableAirHold=Hold(f=>f.Boundary.StartsWith("Zul/",StringComparison.Ordinal)),
            IndependentReferenceHold=Hold(f=>f.Boundary.StartsWith("Ref/",StringComparison.Ordinal)),
            ReferenceFanHold=Hold(f=>f.Boundary.StartsWith("Actual/",StringComparison.Ordinal)||f.Boundary.StartsWith("Ref/",StringComparison.Ordinal))};
    }

    private static ThermalContext CalculateThermal(EawOrchestrationResult rk,EawOrchestrationResult sk,bool commonMixed=false)
    {
        var request=rk.Request;var project=request.Project;
        Require(rk.Exception is null&&sk.Exception is null&&rk.Climate?.Basis==ClimateBasis.Reference&&sk.Climate?.Basis==ClimateBasis.Site&&
            request.ComparisonReferenceVentilation&&sk.Request.ComparisonReferenceVentilation&&ReferenceEquals(project,sk.Request.Project)&&request.Policies==sk.Request.Policies,
            "paired native RK/SK reference ventilation runs from the same project required");
        var nwg=H5050OrdinaryDistrictProduction.IsDefaultNwgDx(request)||commonMixed;
        Require(project.UseZones.Count>0&&(nwg||project.RegulatoryContext.BuildingCategory is BuildingCategory.SingleFamilyHouse or BuildingCategory.MultiFamilyHouse)&&Supports(project.RegulatoryContext.AssessmentType)&&
            rk.Geometry is not null&&rk.Transmission is not null&&sk.Transmission is not null&&rk.Ventilation is not null&&sk.Ventilation is not null,
            "supported residential building design boundary required");
        var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
        var benchmark=project.RegulatoryContext.AssessmentType==AssessmentType.NewBuilding?H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding:H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation;
        // The REF9B comparison benchmark selection is retained. The existing native H5050
        // building-demand evaluator is used rather than extrapolating the single-zone diagnostic.
        var stripped=(nwg?H5050ScenarioMaterializer.ResolveReferenceDemandView(project,profiles).CalculationProject:project) with{ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
        var prepared=EawProjectPreparationService.Prepare(stripped);
        Require(prepared.IsReadyForCalculation,"reference building preparation failed");
        var rv=H5050ReferenceVentilationCalculator.Resolve(rk.Ventilation!,project,profiles,stripped.RegulatoryContext.BuildingCategory);
        var sv=H5050ReferenceVentilationCalculator.Resolve(sk.Ventilation!,project,profiles,stripped.RegulatoryContext.BuildingCategory);
        var lv=rv.TotalConductanceHeating[0];
        Require(Enumerable.Range(0,12).All(m=>Math.Abs(rv.TotalConductanceHeating[m]-lv)<=1e-9&&Math.Abs(sv.TotalConductanceHeating[m]-lv)<=1e-9),"fixed reference ventilation boundary differs between climates");
        var realLt=rk.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin;
        Require(realLt>0&&Math.Abs(sk.Transmission!.TotalTransmissionConductanceHeatingWattsPerKelvin-realLt)<=1e-9,"transmission basis differs between climates");
        var empty=Array.Empty<ZoneAnnualLightingEnergyInput>();
        var iteration=H5050ScenarioMaterializer.SolveMaximumTransmission(request,project,prepared,rk.Geometry!,rk.Transmission,rv,rk.Climate!,empty,profiles,benchmark==H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding);
        Require(iteration.Converged,"native maximum-transmission iteration: "+iteration.FailureReason);
        var lt=iteration.TransmissionConductanceWattsPerKelvin;
        // Same complete scaled RK transmission structure, rather than a second SK sizing.
        var t=H5050ScenarioMaterializer.ScaleTransmission(rk.Transmission,lt/realLt);
        var rd=H5050ScenarioMaterializer.EvaluateAllowableDemand(request,prepared,t,rv,rk.Climate!,empty,profiles);
        var sd=H5050ScenarioMaterializer.EvaluateAllowableDemand(sk.Request,prepared,t,sv,sk.Climate!,empty,profiles);
        var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
        Require(Math.Abs(rd.AnnualHeatingDemandKilowattHours/area-iteration.TargetAnnualHeatingDemand)<=H5050EquationKernel.ApprovedSpecificHwbAbsoluteTolerance,"replayed RK allowable demand outside iteration tolerance");
        ClimateDemand Demand(ClimateBasis c,MonthlyDemandResult d)=>new(c,Array.AsReadOnly(d.HeatingDemand.ToArray()),Array.AsReadOnly(d.Zones.Select(z=>new ZoneDemand(z.ZoneId.Value,Array.AsReadOnly(z.HeatingDemand.ToArray()))).ToArray()));
        var context=new ThermalContext(new ThermalDesign(benchmark,iteration,lv,area,Demand(ClimateBasis.Reference,rd),Demand(ClimateBasis.Site,sd)),rd,sd,t,rv,sv,profiles);
        if(commonMixed)
        {
            // One Eq10 iteration, one fixed RK LT, and one reference-demand
            // basis. The four thermal baselines and the reference equipment
            // design consume the same canonical object, not different targets.
            var baselines=new Dictionary<H5050ScenarioKind,MonthlyDemandResult>{
                [H5050ScenarioKind.ReferenceVentilationReferenceClimate]=H5050ScenarioMaterializer.EvaluateAllowableDemand(request,prepared,rk.Transmission!,rv,rk.Climate!,empty,profiles),
                [H5050ScenarioKind.ReferenceVentilationSiteClimate]=H5050ScenarioMaterializer.EvaluateAllowableDemand(sk.Request,prepared,sk.Transmission!,sv,sk.Climate!,empty,profiles),
                [H5050ScenarioKind.AllowableReferenceClimate]=rd,
                [H5050ScenarioKind.AllowableSiteClimate]=sd};
            Require(baselines.All(x=>x.Value.Zones.Count==project.UseZones.Count&&
                x.Value.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(project.UseZones.Select(z=>z.Id))&&
                x.Value.ClimateBasis==(x.Key is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.AllowableReferenceClimate?ClimateBasis.Reference:ClimateBasis.Site)),
                "canonical reference thermal roster/climate mismatch");
            context=context with{ReferenceThermal=new System.Collections.ObjectModel.ReadOnlyDictionary<H5050ScenarioKind,MonthlyDemandResult>(baselines)};
        }
        return context;
    }
    private static Receipt Settle(EawOrchestrationResult rk,EawOrchestrationResult sk,ThermalContext thermal,H5056EnergyCarrier carrier,bool autoTopology,H5050SharedReferenceSettlement.Allocation? explicitAllocation,bool independentGroups,bool commonMixed=false,bool realReference=false,IReadOnlySet<ZoneId>? scope=null)
    {
        var project=H5050SharedReferenceSettlement.ScopeProject(rk.Request.Project,scope);var profiles=thermal.Profiles;var design=thermal.Design;
        var benchmark=design.Benchmark;var iteration=design.Iteration;var lv=scope is null?design.ReferenceVentilationWattsPerKelvin:
            thermal.Rv.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalConductanceHeating[0]);
        var area=scope is null?design.GrossAreaSquareMetres:project.UseZones.Sum(z=>z.ConditionedGrossFloorAreaSquareMetres);
        var lt=scope is null?(realReference?thermal.Transmission.TotalTransmissionConductanceHeatingWattsPerKelvin:iteration.TransmissionConductanceWattsPerKelvin):
            thermal.Transmission.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalTransmissionConductanceHeatingWattsPerKelvin);
        Require(!realReference||commonMixed||scope is not null,"real-envelope reference requires independent reference design");
        if(scope is not null)Require(Enumerable.Range(0,12).All(m=>Math.Abs(thermal.Rv.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalConductanceHeating[m])-lv)<1e-8&&
            Math.Abs(thermal.Sv.Zones.Where(z=>scope.Contains(z.ZoneId)).Sum(z=>z.TotalConductanceHeating[m])-lv)<1e-8),"fixed scoped reference ventilation required");
        var p=project.UseZones.First().ResolveUsageProfile(profiles);
        var nwg=H5050OrdinaryDistrictProduction.IsDefaultNwgDx(rk.Request)||commonMixed;
        Require(project.UseZones.All(z=>{var q=z.ResolveUsageProfile(profiles);return (nwg||q.Group==UsageProfileGroup.Residential)&&q.HeatingSetpointCelsius==p.HeatingSetpointCelsius&&q.DailyDhwHeatDemandWhPerSquareMetre==p.DailyDhwHeatDemandWhPerSquareMetre;}),"common profile and design setpoint required");
        // Same BF convention and Eq.43/76/103 sizing as the existing stored reference plant.
        var bf=project.UseZones.Sum(z=>0.8*z.ConditionedGrossFloorAreaSquareMetres);
        var heating=H5056NormativeEquationKernel.Eq76DefaultHeatingBoilerNominalPowerKilowatts(lt,lv,p.HeatingSetpointCelsius,rk.Climate!.NormalOutdoorTemperatureCelsius);
        var dhw=H5056NormativeEquationKernel.Eq43DhwNominalPowerWithStorage(bf,p.DailyDhwHeatDemandWhPerSquareMetre);
        var combined=H5056NormativeEquationKernel.Eq103CombinedNominalPowerStorage(heating,dhw);
        Require(new[]{heating,dhw,combined}.All(x=>double.IsFinite(x)&&x>0),"invalid reference rating");
        var efh=project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse;
        var pellet=carrier==H5056EnergyCarrier.Biomass;
        var source=pellet?"REF9P: native H5050 allowable building design; existing REF7/B9 stored pellet reference coefficients, independent heating buffer and category circulation; comparative only":"REF9N: native H5050 allowable building design; REF7 stored gas reference coefficients and category circulation; Eq43/76/103 + existing H5056 pipe and storage default catalogs; no reference energy posting";
        if(commonMixed)source="OIB section 8.2.3 independent combined gas reference benchmark for RH selection only; separate direct-electric DHW reference required; comparative only";
        if(independentGroups)source+="; REF14B6 common building-wide reference plant; homogeneous installed carrier only, independent of installed groups; comparative only";
        var district=carrier==H5056EnergyCarrier.DistrictHeat;
        if(district)source=nwg?"HF5 NWG B9 residential-analogue reference LT, independent stored circulating network, comparative only":"REF18B HF4: B9/REF7 district combined-rating and stored-service comparison; REF9O/P independently materialized reference network; comparative only";
        var coefficients=district?null:H5056ExactDefaultCatalog.ReferenceBoiler(carrier);
        var generator=district?H5056HeatingGenerationCatalog.Resolve(nwg?H5056HeatingDhwPreset.NwgDistrictHeating60_35:H5056HeatingDhwPreset.EfhDistrictHeating70_55) with {
            NominalPowerPerSystemKilowatts=combined,HasDhwStorage=true,Source=source
        }:new H5056HeatingGenerationInput(H5056HeatingGenerationRoute.CombinedBoiler,1,combined,true,H5056BoilerPlacement.Unconditioned,pellet?H5056BoilerFuel.Solid:H5056BoilerFuel.Gas,
            coefficients!.A,coefficients.B,coefficients.C,coefficients.D,coefficients.E,coefficients.F,0,true,false,H5056CombinedBoilerDhwTemperatureBasis.StorageMeanTemperatureTable16,source+"; "+coefficients.Source);
        double H(H5056PipeSection section)=>H5056HeatingDistributionCatalog.DefaultLengthMetres(bf,1,H5056EmitterType.RadiatorOrIndividualHeater,section,false);
        double W(H5056DhwPipeSection section)=>H5056DhwLossCatalog.DefaultLengthMetres(bf,section,commonMixed?H5056DhwUsageCategory.OfficeRestaurantEducationRetail:H5056DhwUsageCategory.ResidentialHospitalityHospitalCare);
        var circulation=StoredDhwCirculation(project.RegulatoryContext.BuildingCategory);
        var dimensions=new ReferenceDimensions(H(H5056PipeSection.Distribution),H(H5056PipeSection.Riser),H(H5056PipeSection.Branch),
            W(H5056DhwPipeSection.Distribution),W(H5056DhwPipeSection.Riser),W(H5056DhwPipeSection.Branch),circulation?W(H5056DhwPipeSection.CirculationDistribution):0,circulation?W(H5056DhwPipeSection.CirculationRiser):0,H5056DhwLossCatalog.StorageVolumeLitres(H5056DhwStorageType.IndirectPost1994,bf));
        ClimateDemand ScopedDemand(ClimateBasis climate,MonthlyDemandResult demand)
        {
            var zones=demand.Zones.Where(z=>scope!.Contains(z.ZoneId)).ToArray();
            return new(climate,Enumerable.Range(0,12).Select(m=>zones.Sum(z=>z.HeatingDemand[m])).ToArray(),
                zones.Select(z=>new ZoneDemand(z.ZoneId.Value,z.HeatingDemand.ToArray())).ToArray());
        }
        var result=new Receipt(benchmark,iteration,lv,bf,area,heating,dhw,generator,dimensions,efh?55:60,efh?45:35,circulation,
            scope is not null?ScopedDemand(ClimateBasis.Reference,thermal.Rd):realReference?new ClimateDemand(ClimateBasis.Reference,thermal.Rd.HeatingDemand.ToArray(),thermal.Rd.Zones.Select(z=>new ZoneDemand(z.ZoneId.Value,z.HeatingDemand.ToArray())).ToArray()):design.Reference,
            scope is not null?ScopedDemand(ClimateBasis.Site,thermal.Sd):realReference?new ClimateDemand(ClimateBasis.Site,thermal.Sd.HeatingDemand.ToArray(),thermal.Sd.Zones.Select(z=>new ZoneDemand(z.ZoneId.Value,z.HeatingDemand.ToArray())).ToArray()):design.Site,
            realReference?source+"; real LT and Ref LV (not allowable LT)":source)
            {RealReferenceDesignTransmission=realReference?lt:null};
        try {
            var rc=H5050SharedReferenceSettlement.Materialize(result,rk,profiles,commonMixed,scope);var sc=H5050SharedReferenceSettlement.Materialize(result,sk,profiles,commonMixed,scope);
            result=result with{ReferenceComponents=rc,SiteComponents=sc};
            var allocation=autoTopology?H5050SharedReferenceSettlement.MaterializeZoneBasedAllocation(project,result,commonMixed):explicitAllocation;
            if(allocation is null)return result with{EnergyHold="Independent reference pipe location/length fractions not authored."};
            result=result with{ResolvedPipeAllocation=allocation.Freeze()};
            if(commonMixed)
            {
                var errors=new List<string>();
                H5050SharedReferenceSettlement.Result? SettleClimate(EawOrchestrationResult run,MonthlyDemandResult demand,VentilationConductanceResult ventilation,H5050SharedReferenceSettlement.Components components)
                {
                    try{return H5050SharedReferenceSettlement.Calculate(result,run,demand,thermal.Transmission,ventilation,profiles,components,allocation,true);}
                    catch(InvalidOperationException ex){errors.Add(run.Request.ClimateBasis+": "+ex.Message);return null;}
                    catch(ArgumentException ex){errors.Add(run.Request.ClimateBasis+": "+ex.Message);return null;}
                }
                var r=SettleClimate(rk,thermal.Rd,thermal.Rv,rc);
                var s=SettleClimate(sk,thermal.Sd,thermal.Sv,sc);
                return result with{ReferenceEnergy=r,SiteEnergy=s,EnergyHold=errors.Count>0?string.Join("; ",errors):
                    "Combined gas RH benchmark only; do not post gas DHW. Independent HP DHW and air-service settlement remain required."};
            }
            var re=H5050SharedReferenceSettlement.Calculate(result,rk,thermal.Rd,thermal.Transmission,thermal.Rv,profiles,rc,allocation,commonMixed,scope);
            var se=H5050SharedReferenceSettlement.Calculate(result,sk,thermal.Sd,thermal.Transmission,thermal.Sv,profiles,sc,allocation,commonMixed,scope);
            return result with{ReferenceEnergy=re,SiteEnergy=se,EnergyHold=commonMixed?"Combined gas RH benchmark only; do not post gas DHW. Independent HP DHW and air-service settlement remain required.":null};
        } catch(InvalidOperationException ex) {return result with{EnergyHold=ex.Message};}
        catch(ArgumentException ex) {return result with{EnergyHold=ex.Message};}
    }
}
