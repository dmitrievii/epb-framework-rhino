using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.Climate;
using HP=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056PhysicalHeatPumpPlant;
using J=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyMaterialization;
using P=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyDhwPreBalance;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Independent, disjoint residential heating+DHW plant groups. One full-building
/// B8110 demand solve, then the existing common-plant operator per group. No independent
/// thermal subprojects, no cross-group recovery, shared circuits, or capacity dispatch.
/// Comparative Actual and independently evaluated reference ventilation; no statutory admission.</summary>
public sealed record H5056IndependentMonthlyPlantGroups(IReadOnlyList<H5056SharedMonthlyPlan> Groups)
{
    // Existing plant-set input is extended by a graph-authenticated numerical
    // provider, not a second Calculate route or a case-selector field.
    public sealed record HeatPumpGroup(string BuildingId,EawTechnicalSystemModel Graph,string GeneratorId,
        H5056PhysicalHeatPumpServices Services,H5056GeneratorClassification Classification,B.CommonPhysical Physical,
        H5056AuxiliaryEnergyInput Auxiliary,IReadOnlyList<H5056SharedMonthlyPlan.ZoneEmission> Emissions,
        IReadOnlyList<double> HeatingPumpHours,string Source)
    {
        public J.HeatingBuffer? Buffer {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? BufferControlCircuitId {get;init;}
        public H5056MultiCircuitNetwork.BufferControl? ResolveBufferControl()
        {
            if(Buffer is null)return null;
            if(string.IsNullOrWhiteSpace(BufferControlCircuitId))throw new InvalidOperationException("Shared upstream buffer requires its physical charge control circuit.");
            return new(Buffer,BufferControlCircuitId);
        }
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? PrimaryHeatingCircuitId {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5056MultiCircuitNetwork.HeatingCircuit>? AdditionalHeatingCircuits {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public H5056MultiCircuitNetwork.SecondaryControl? SecondaryControl {get;init;}
        public IReadOnlyList<H5056MultiCircuitNetwork.HeatingCircuit> ResolveHeatingCircuits()
        {
            if(AdditionalHeatingCircuits is not {Count:>0}||string.IsNullOrWhiteSpace(PrimaryHeatingCircuitId))
                throw new InvalidOperationException("Multi-circuit HP requires an explicit primary circuit and additional circuits.");
            return Array.AsReadOnly(new[]{new H5056MultiCircuitNetwork.HeatingCircuit(PrimaryHeatingCircuitId,Physical.HeatingNetwork,Physical.MainLengthMetres,
                Physical.RiserLengthMetres,Physical.HeatingCircuit,Auxiliary.HasHydronicHeatingDistributionPump,HeatingPumpHours)}
                .Concat(AdditionalHeatingCircuits).ToArray());
        }
        public double? DeclaredQualityFactor {get;init;}
        public HeatPumpGroup Freeze()
        {
            static IReadOnlyList<T> F<T>(IEnumerable<T> rows)=>Array.AsReadOnly(rows.ToArray());
            B.ComponentBoundary Boundary(B.ComponentBoundary b)=>b with{Shares=F(b.Shares)};
            var graph=Graph with{
                Emissions=F(Graph.Emissions.Select(e=>e with{Ports=F(e.Ports)})),ZoneEmissionAssignments=F(Graph.ZoneEmissionAssignments),
                Circuits=F(Graph.Circuits.Select(c=>c with{Ports=F(c.Ports)})),
                GeneratorUnits=F(Graph.GeneratorUnits.Select(g=>g with{Ports=F(g.Ports),Capabilities=F(g.Capabilities)})),
                StorageUnits=F(Graph.StorageUnits.Select(s=>s with{Ports=F(s.Ports)})),
                Plants=F(Graph.Plants.Select(p=>p with{GeneratorUnitIds=F(p.GeneratorUnitIds),StorageUnitIds=F(p.StorageUnitIds),CircuitIds=F(p.CircuitIds)})),
                Connections=F(Graph.Connections),DispatchPolicies=F(Graph.DispatchPolicies.Select(p=>p with{
                    ServicePriorities=F(p.ServicePriorities),GeneratorPriorities=F(p.GeneratorPriorities),Constraints=F(p.Constraints)}))};
            return this with{Graph=graph,Physical=Physical with{HeatingCircuit=Boundary(Physical.HeatingCircuit),
                DhwCircuit=Boundary(Physical.DhwCircuit),DhwStorage=Boundary(Physical.DhwStorage)},Emissions=F(Emissions),
                HeatingPumpHours=F(HeatingPumpHours),Buffer=Buffer is null?null:Buffer with{Boundary=Buffer.Boundary with{Shares=F(Buffer.Boundary.Shares)}},
                AdditionalHeatingCircuits=AdditionalHeatingCircuits is null?null:F(AdditionalHeatingCircuits.Select(c=>c.Freeze()))};
        }
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<HeatPumpGroup>? HeatPumps {get;init;}
    // An explicitly selected engineering allocation, not an OIB statutory
    // rule for selecting a single fuel from heterogeneous installed systems.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseServiceOwnedReferenceAllocation {get;init;}
    internal sealed record PreparedHeatPump(HeatPumpGroup Source,HP.NetworkPreparation? Network,H5056MultiCircuitNetwork.Prepared? Multi=null)
    {
        internal H5056DhwPreBalanceResult PreBalance=>Multi?.PreBalance??Network!.PreBalance;
    }
    public sealed record GroupResult(string PlantId, H5056EnergyCarrier Carrier, B.Result Balance);
    public sealed record Receipt(IReadOnlyList<GroupResult> Groups,H5050ScenarioResult Actual)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<HP.PlantEnergy>? HeatPumpBalances {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<H5056MultiCircuitNetwork.Result>? MultiCircuitBalances {get;init;}
        public bool StatutoryAdmission=>false;
        // Historical serialized name Actual is retained; the scenario enum is the authority.
        [System.Text.Json.Serialization.JsonIgnore]
        public H5050ScenarioResult Energy=>Actual;
    }
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("REF14B5-HOLD: "+message);}
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-7+1e-12*Math.Max(Math.Abs(a),Math.Abs(b));
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    public H5056IndependentMonthlyPlantGroups Freeze()=>new(Array.AsReadOnly(Groups.Select(g=>g.Freeze()).ToArray())){
        HeatPumps=HeatPumps is null?null:Array.AsReadOnly(HeatPumps.Select(h=>h.Freeze()).ToArray()),
        UseServiceOwnedReferenceAllocation=UseServiceOwnedReferenceAllocation};
    public IReadOnlyList<ZoneId> ServedZones()=>Array.AsReadOnly(Groups.SelectMany(g=>g.Emissions.Select(e=>e.Id))
        .Concat((HeatPumps??Array.Empty<HeatPumpGroup>()).SelectMany(h=>h.Emissions.Select(e=>e.Id))).ToArray());
    public string ResolveBuildingId()=>Groups.Select(g=>g.BuildingId).Concat((HeatPumps??Array.Empty<HeatPumpGroup>())
        .Select(h=>h.BuildingId)).Distinct(StringComparer.Ordinal).Single();
    public static EawBuildingOwnershipView ResolveHeatPumpOwnership(HeatPumpGroup h)
        =>h.AdditionalHeatingCircuits is {Count:>0}?
            H5056MultiCircuitNetwork.ResolveDeclaredOwnership(h.Graph,h.BuildingId,h.GeneratorId,h.Services,h.Classification,h.Physical,
                h.ResolveHeatingCircuits(),h.Emissions.Select(e=>e.Id).ToArray(),h.SecondaryControl,h.ResolveBufferControl()):
            HP.ResolveDeclaredOwnership(h.Graph,h.BuildingId,h.GeneratorId,h.Services,h.Classification,h.Physical,
                h.Emissions.Select(e=>e.Id).ToArray(),h.Buffer);
    public EawBuildingOwnershipView ResolveOwnership()
    {
        ValidateTopology(ServedZones());
        var owners=Groups.Select(g=>g.Owner).Concat((HeatPumps??Array.Empty<HeatPumpGroup>()).Select(ResolveHeatPumpOwnership)).ToArray();
        // Keep the historical schema for boiler-only snapshots.
        return new(HeatPumps is {Count:>0}?"PhysicalPlantSet-v1":"REF14B5",
            owners.SelectMany(o=>o.ZoneEmitters).ToArray(),owners.SelectMany(o=>o.BuildingEquipment).ToArray(),
            owners.SelectMany(o=>o.Circuits).ToArray(),owners.SelectMany(o=>o.Findings).ToArray());
    }
    public void ValidateTopology(IEnumerable<ZoneId> zoneRoster)
    {
        var groups=Groups;
        var heatPumps=HeatPumps??Array.Empty<HeatPumpGroup>();
        Require(groups.Count+heatPumps.Count>0&&(heatPumps.Count>0||groups.Count>=2),"nonempty physical plant set required");
        var buildingIds=groups.Select(g=>g.BuildingId).Concat(heatPumps.Select(h=>h.BuildingId)).Distinct(StringComparer.Ordinal).ToArray();
        Require(buildingIds.Length==1&&!string.IsNullOrWhiteSpace(buildingIds[0]),"one physical building required");
        var zones=zoneRoster.ToArray();
        Require(zones.Length>0&&zones.Distinct().Count()==zones.Length,"unique full-building zone roster required");
        var assigned=ServedZones();
        Require(assigned.Count==zones.Length&&assigned.Distinct().Count()==assigned.Count&&assigned.ToHashSet().SetEquals(zones),"each heated zone must belong to exactly one complete heating+DHW group");
        Require(groups.All(g=>g.FuelCarrier is H5056EnergyCarrier.NaturalGas or H5056EnergyCarrier.Biomass),"explicit gas/biomass carrier per boiler required");
        var ids=groups.SelectMany(g=>g.Owner.BuildingEquipment.Select(e=>e.Id).Concat(g.Owner.ZoneEmitters.Select(e=>e.EmissionId)))
            .Concat(heatPumps.SelectMany(h=>h.Graph.Plants.Select(p=>p.Id).Concat(h.Graph.GeneratorUnits.Select(g=>g.Id))
                .Concat(h.Graph.StorageUnits.Select(s=>s.Id)).Concat(h.Graph.Circuits.Select(c=>c.Id)).Concat(h.Graph.Emissions.Select(e=>e.Id)))).ToArray();
        Require(ids.All(s=>!string.IsNullOrWhiteSpace(s))&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length,"duplicate physical asset or emitter across groups");
        foreach(var h in heatPumps)
        {
            var roster=h.Emissions.Select(e=>e.Id).ToHashSet();
            Require(h.Graph.Plants.Count==1&&h.Graph.ZoneEmissionAssignments.Select(a=>a.ZoneId).ToHashSet().SetEquals(roster)&&
                h.Graph.Plants[0].GeneratorUnitIds.ToHashSet().SetEquals(h.Graph.GeneratorUnits.Select(g=>g.Id))&&
                h.Graph.Plants[0].CircuitIds.ToHashSet().SetEquals(h.Graph.Circuits.Select(c=>c.Id))&&
                h.Graph.Plants[0].StorageUnitIds.ToHashSet().SetEquals(h.Graph.StorageUnits.Select(s=>s.Id)),
                "exact HP graph plant/equipment/zone roster required");
            _=ResolveHeatPumpOwnership(h);
        }
        foreach(var g in groups)
        {
            var roster=g.Emissions.Select(e=>e.Id).ToHashSet();
            Require(roster.Count>0&&g.Owner.BuildingEquipment.All(e=>e.BuildingId==g.BuildingId),"each group needs a nonempty served-zone roster and building-owned assets");
            Require(!g.Auxiliary.HasHydronicHeatingDistributionPump||g.HeatingPumpRating is not null,"paired climates require independently rated hydronic heating service");
            Require(!g.CalculateBothActualClimates&&!g.IncludeReferenceVentilation&&g.IncludeAllowableDesign!=true&&!g.UseZoneBasedReferenceTopology&&g.ReferencePipeAllocation is null,"group-level paired/reference generation is not admitted");
            var t=B.ResolveTopology(g.Owner,g.BuildingId,roster.ToArray());
            Require(g.Owner.Circuits.All(c=>c.Id==t.HeatingCircuit.Id||c.Id==t.DhwCircuit.Id)&&g.Owner.Circuits.Select(c=>c.Id).Distinct().Count()==g.Owner.Circuits.Count,"orphan or duplicate circuit view");
            foreach(var c in g.Owner.Circuits)
            {
                var isHeating=c.Id==t.HeatingCircuit.Id;
                Require(c.Services==(isHeating?t.HeatingCircuit.Services:t.DhwCircuit.Services)&&c.ServedZoneIds.Count==roster.Count&&c.ServedZoneIds.ToHashSet().SetEquals(roster.Select(z=>z.Value))&&c.GeneratorIds.SequenceEqual(new[]{t.Generator.Id})&&c.PlantIds.SequenceEqual(new[]{t.Plant.Id})&&c.StorageIds.SequenceEqual(isHeating?Array.Empty<string>():new[]{t.Storage.Id}),"inconsistent circuit ownership mirror");
                if(isHeating)Require(c.DesignSupplyCelsius==g.Physical.HeatingNetwork.DesignFlowTemperatureCelsius&&c.DesignReturnCelsius==g.Physical.HeatingNetwork.DesignReturnTemperatureCelsius,"inconsistent circuit temperature mirror");
            }
            Require(g.Owner.ZoneEmitters.All(e=>roster.Any(z=>z.Value==e.ZoneId)),"foreign emitter");
            foreach(var b in new[]{g.Physical.HeatingCircuit,g.Physical.DhwCircuit,g.Physical.DhwStorage})
                Require(b.Shares.All(s=>roster.Contains(s.ZoneId))&&(b.HeatRecipient is null||roster.Contains(b.HeatRecipient.Value)),"cross-group loss allocation or thermal host requires coupled dispatch");
        }
    }
    internal static H5056SharedMonthlyPlan.PreparedSet Prepare(EawCalculationRequest request,IUsageProfileService profiles,ClimateResult climate)
    {
        var source=request.IndependentMonthlyPlantGroups!.Freeze();
        source.ValidateTopology(request.Project.UseZones.Select(z=>z.Id));
        Require(!request.ApNaturalReferenceVentilation&&!request.CatalogActualServicesOnly&&request.CoupledNightCalendar==H5057NightCalendarMode.Disabled&&!request.EnableApEquivalentRltCoolingComparison&&!request.EnableApEquivalentH5050Settlement&&request.ComparativeReferencePlant is null&&request.ComparativeAllowablePlant is null,"competing comparison authority");
        var groups=source.Groups;
        // Prepare only equipment/usage for each subset, with unchanged full project geometry.
        var boilers=Array.AsReadOnly(groups.Select(g=>H5056SharedMonthlyPlan.Prepare(request with{SharedMonthlyPlan=g,IndependentMonthlyPlantGroups=null},profiles,climate,g.Emissions.Select(e=>e.Id).ToHashSet())).ToArray());
        var heatPumps=Array.AsReadOnly((source.HeatPumps??Array.Empty<HeatPumpGroup>()).Select(h=>{
            var served=request.Project.UseZones.Where(z=>h.Emissions.Any(e=>e.Id==z.Id)).ToArray();
            H5056SharedMonthlyPlan.ValidateCommonScope(request,served.Length,h.Source);
            Require(served.Length>0&&climate.Basis==request.ClimateBasis&&h.Services.SourceAuxiliary is not null,
                "HP usage, climate and explicit source drive required");
            var resolved=served.Select(z=>(Zone:z,Profile:z.ResolveUsageProfile(profiles))).ToArray();
            var first=resolved[0].Profile;
            Require(resolved.All(x=>x.Profile.Group==UsageProfileGroup.Residential&&
                x.Profile.MonthlyUsageDays.ToArray().SequenceEqual(first.MonthlyUsageDays.ToArray())&&
                Near(x.Profile.DailyDhwHeatDemandWhPerSquareMetre,first.DailyDhwHeatDemandWhPerSquareMetre)&&
                Near(x.Profile.DailyHeatingHours,first.DailyHeatingHours)&&Near(x.Profile.HeatingSetpointCelsius,first.HeatingSetpointCelsius)),
                "different HP service calendars or room temperature require a resolved operating contract");
            var zones=resolved.Select(x=>{
                var emission=h.Emissions.Single(e=>e.Id==x.Zone.Id);
                return new HP.ZoneDefinition(new P.ZoneInput(x.Zone.Id,x.Profile.Id,x.Zone.ConditionedGrossFloorAreaSquareMetres,
                    .8*x.Zone.ConditionedGrossFloorAreaSquareMetres),emission.Emission,emission.DhwOutlet);
            }).ToArray();
            if(h.AdditionalHeatingCircuits is {Count:>0})
                return new PreparedHeatPump(h,null,H5056MultiCircuitNetwork.Prepare(h.Graph,h.BuildingId,h.GeneratorId,h.Services,h.Classification,
                    h.Physical,h.Auxiliary,h.ResolveHeatingCircuits(),zones,first.MonthlyUsageDays.ToArray(),first.DailyDhwHeatDemandWhPerSquareMetre,
                    first.DailyHeatingHours,first.HeatingSetpointCelsius,climate,h.SecondaryControl,h.ResolveBufferControl()));
            var network=HP.PrepareNetwork(h.Graph,h.BuildingId,h.GeneratorId,h.Services,h.Physical,h.Auxiliary,zones,
                first.MonthlyUsageDays.ToArray(),first.DailyDhwHeatDemandWhPerSquareMetre,first.DailyHeatingHours,
                first.HeatingSetpointCelsius,climate,h.HeatingPumpHours,h.Buffer);
            return new PreparedHeatPump(h,network);
        }).ToArray());
        return new(boilers,heatPumps);
    }
    public static IReadOnlyList<EawOrchestrationResult> CalculateActualPair(EawCalculationRequest request,CancellationToken token=default,IProgress<EawCalculationProgress>? progress=null)
    {
        Require(request.IndependentMonthlyPlantGroups is not null,"group owner required");
        return new At2025EawCalculationOrchestrator().ExecuteInstalledStateSequence(
            request,false,
            r=>r.IndependentMonthlyPlantSettlement?.Actual.Scenario,"REF14B5-HOLD",token,progress);
    }
    public static H5050SixStateProductionReceipt Report(IEnumerable<Receipt> receipts)
    {
        var energies=receipts.Select(r=>r.Actual).ToDictionary(e=>e.Scenario);
        Require(energies.Count>0&&energies.Values.All(e=>!e.IsComplete&&e.Scenario is H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate),"invalid Actual receipt");
        return H5050SixStateProductionReceipt.FromComparativeStates("IndependentMonthlyGroups",energies,
            (kind,energy)=>energy is null?null:"Independent physical groups",
            (kind,energy)=>energy is null?"Independent state not calculated or not admitted.":"Comparative Actual only; no statutory admission.",
            "Invalid independent Actual state identity or admission.");
    }
    internal static Receipt Complete(H5056SharedMonthlyPlan.PreparedSet plants,EawOrchestrationResult run,IUsageProfileService profiles,ClimateResult? site)
    {
        var period=run.H5056HeatingPeriods!;
        Require(period.ExecutableHeatingPeriodClosed,"full-building heating period required");
        var groups=plants.Boilers;
        var boilerZones=groups.SelectMany(g=>g.PreBalance.Transfer.Zones.Select(z=>z.ZoneId)).ToHashSet();
        var boilerPeriod=plants.HeatPumps.Count==0?period:period with{Zones=Array.AsReadOnly(period.Zones.Where(z=>boilerZones.Contains(z.ZoneId)).ToArray())};
        var balances=groups.Count==0?Array.Empty<B.Result>():H5056SharedMonthlyPlan.CompletePlantSet(groups,boilerPeriod).ToArray();
        var results=balances.Select((balance,i)=>new GroupResult(balance.Boundary.PlantId,groups[i].Plan.FuelCarrier!.Value,balance)).ToArray();
        var heatPumps=plants.HeatPumps.Where(h=>h.Multi is null).Select(h=>HP.CalculatePreparedNetwork(h.Network!,period,h.Source.Classification,
            site??throw new InvalidOperationException("Missing physical HP site climate."),h.Source.DeclaredQualityFactor)).ToArray();
        var multiCircuits=plants.HeatPumps.Where(h=>h.Multi is not null).Select(h=>H5056MultiCircuitNetwork.Calculate(h.Multi!,period,
            site??throw new InvalidOperationException("Missing physical HP site climate."),h.Source.DeclaredQualityFactor)).ToArray();
        var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
        var flows=new List<H5050MonthlyEnergyFlow>();
        foreach(var g in results)
        {
            var h=g.Balance;
            for(int m=0;m<12;m++)Require(new[]{h.HeatingFuel[m],h.DhwFuel[m],h.Auxiliary[m],h.Heb[m]}.All(x=>double.IsFinite(x)&&x>=0)&&Near(h.Heb[m],h.HeatingFuel[m]+h.DhwFuel[m]+h.Auxiliary[m]),"group HEB/carrier closure");
            flows.AddRange(H5050PhysicalBoilerComparisonEnergy.PlantCarrierFlows(h,g.Carrier,g.PlantId));
        }
        foreach(var h in heatPumps)
        {
            var p=h.Boundary.Plant;
            flows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,h.CompressorHeating,p.GeneratorId+"/RH"));
            flows.Add(new(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,h.CompressorDhw,p.GeneratorId+"/TW"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.NetworkElectricity,p.PlantId+"/network"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.SourceDriveHeating,p.GeneratorId+"/source RH"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.SourceDriveDhw,p.GeneratorId+"/source TW"));
            if(p.Services.EffectiveBackup is {} backup)
            {
                flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.SecondaryDrive,backup.GeneratorId+"/drive"));
                var carrier=backup.Carrier==H5056EnergyCarrier.NaturalGas?H5050EnergyCarrier.GaseousFossil:H5050EnergyCarrier.SolidBiogenic;
                flows.Add(new(H5050EnergyUse.SpaceHeating,carrier,carrier==H5050EnergyCarrier.GaseousFossil?h.Gas:h.Biomass,backup.GeneratorId+"/RH"));
            }
            else Require(h.Gas.AnnualSum==0&&h.Biomass.AnnualSum==0&&h.SecondaryDrive.AnnualSum==0,"unowned HP backup energy");
        }
        foreach(var h in multiCircuits)
        {
            var id=h.Dispatch.GeneratorId;
            flows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.Electricity,h.CompressorHeating,id+"/RH"));
            flows.Add(new(H5050EnergyUse.DomesticHotWater,H5050EnergyCarrier.Electricity,h.CompressorDhw,id+"/TW"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.NetworkElectricity,h.Dispatch.PlantId+"/network"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.SourceDriveHeating,id+"/source RH"));
            flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.SourceDriveDhw,id+"/source TW"));
            if(h.Dispatch.SecondaryGeneratorId is {} backup)
            {
                flows.Add(new(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity,h.Dispatch.SecondaryDrive,backup+"/drive"));
                if(h.Dispatch.Gas.AnnualSum>0)flows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.GaseousFossil,h.Dispatch.Gas,backup+"/RH"));
                if(h.Dispatch.Biomass.AnnualSum>0)flows.Add(new(H5050EnergyUse.SpaceHeating,H5050EnergyCarrier.SolidBiogenic,h.Dispatch.Biomass,backup+"/RH"));
            }
        }
        var building=groups.Count>0?groups[0].Plan.BuildingId:plants.HeatPumps[0].Source.BuildingId;
        flows.Add(new(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity,household,building+"/HHSB"));
        var heb=V(m=>results.Sum(g=>g.Balance.Heb[m])+heatPumps.Sum(h=>h.TotalElectricity[m]+h.Gas[m]+h.Biomass[m])+multiCircuits.Sum(h=>h.TotalElectricity[m]+h.Dispatch.Gas[m]+h.Dispatch.Biomass[m]));
        var scenario=run.Request.ComparisonReferenceVentilation
            ? (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
            : (run.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate);
        var s=new H5050ScenarioCalculator().Calculate(new(scenario,new H5050EnergyCarrierLedger(flows),heb,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,run.EffectiveProject.Building.ConditionedGrossFloorAreaSquareMetres,false,run.Request.ComparisonReferenceVentilation?"Independent residential plant groups; reference ventilation; installed plants retained.":"Independent residential plant groups; comparative Actual only.")) with{ExecutionProfileId="REF14B5-IndependentMonthlyGroups-v1"};
        Require(!s.IsComplete,"statutory admission prohibited");
        for(int m=0;m<12;m++)
        {
            Require(Near(s.HeatingEnergyDemand[m],heb[m])&&Near(s.FinalEnergyDemand[m],heb[m]+household[m])&&Near(s.PrimaryEnergyDemand[m],s.PrimaryEnergyNonRenewable[m]+s.PrimaryEnergyRenewable[m]),"whole-building carrier closure");
            Require(Near(s.CarbonDioxideEquivalentKilograms[m],flows.Sum(f=>f.EnergyKilowattHours[m]*H5050ConversionFactorCatalog.Resolve(f.Carrier).CarbonDioxideEquivalentGramsPerKilowattHour)/1000d),"whole-building carbon closure");
        }
        return new(Array.AsReadOnly(results),s){HeatPumpBalances=heatPumps.Length==0?null:Array.AsReadOnly(heatPumps),MultiCircuitBalances=multiCircuits.Length==0?null:Array.AsReadOnly(multiCircuits)};
    }
}
