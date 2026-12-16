using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using R=IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests;
using U=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingUpstream;
using G=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedHeatingGeneration;
using K=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using S=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedSlidingHeatingUpstream;
using D=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056LocalElectricDhw;
using Steam=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedElectricSteam;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Graph-bound numerical settlement of the existing source-open, heating-only
/// standard gas boiler operator. Each generator is evaluated once, independently of
/// the number of AHUs. Explicit conditioned sliding network optional; separate DHW
/// prebalance is consumed as recovery, never misposted to the heating-only boiler.
/// The legacy AhuOwnerId in G.Source is a real anchor owner, NOT the generator key.
/// </summary>
internal static class H5056MonthlyHeatingGroups
{
    internal sealed record AirBranch(R.Scope State, string SourceReceiptId,
        H5057ZoneResult Result, H5057RltDefinition Definition);
    internal sealed record Input(R.Scope State,U.DeferredSource Installation,
        IReadOnlyList<U.ZoneInput> Thermal,IReadOnlyList<AirBranch> Air)
    {
        public S.Network? SlidingNetwork {get;init;}
        public S.CalculatedBoundary? CalculatedThermal {get;init;}
    }
    internal sealed record GroupReceipt(string GeneratorId,IReadOnlyList<string> AhuOwnerIds,
        U.Receipt Upstream,G.Receipt Generation,MonthlyValues<EnergyKWh> HeatingPumpRecovery)
    {
        public S.Receipt? SlidingNetwork {get;init;}
        public IReadOnlyList<string> CanonicalAhuOwnerKeys=>AhuOwnerIds.Select(CanonicalOwnerKey).ToArray();
    }
    internal sealed record Receipt(R.Plan Inlets,IReadOnlyList<GroupReceipt> Groups)
    {
        public bool SourceInputsClosed=>false;
        public bool StatutoryAdmission=>false;
    }

    private static void Need(bool b,string detail)
    {
        if(!b)throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: "+detail);
    }
    internal static string CanonicalOwnerKey(string rawOwnerId)=>"RLT:AHU:"+Uri.EscapeDataString(rawOwnerId);
    private static bool Text(string? x)=>!string.IsNullOrWhiteSpace(x);
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-8+1e-10*Math.Abs(b);
    private static MonthlyValues<EnergyKWh> V(Func<int,double> f)=>new(Enumerable.Range(0,12).Select(f));
    private static bool Energy(MonthlyValues<EnergyKWh> x)=>x is not null&&x.ToArray().All(v=>double.IsFinite(v)&&v>=0);

    internal static Receipt Calculate(R.Scope state,EawTechnicalSystemModel graph,IReadOnlyList<Input> inputs)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(inputs);
        Need(Enum.IsDefined(state.Scenario)&&Text(state.ModelFingerprint),"explicit state identity required");
        var climate=state.Scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate
            or H5050ScenarioKind.AllowableSiteClimate?ClimateBasis.Site:ClimateBasis.Reference;
        var links=R.ResolveGraphConnections(graph,new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.AirHeating});
        var ids=links.Select(x=>x.Link.GeneratorId).ToHashSet(StringComparer.Ordinal);
        Need(inputs.Count==ids.Count&&inputs.All(i=>i.State==state)&&
            inputs.Select(i=>i.Installation.GeneratorId).ToHashSet(StringComparer.Ordinal).SetEquals(ids),
            "exact physical generator roster and common state required");
        var equipment=inputs.SelectMany(i=>i.SlidingNetwork is {} n
            ?n.Branches.Select(b=>b.CircuitId).Append(n.CircuitId).Distinct(StringComparer.Ordinal).Append(n.PumpId)
            :i.Installation.Circuits.SelectMany(c=>new[]{c.CircuitId,c.PumpId})).ToArray();
        Need(equipment.Distinct(StringComparer.Ordinal).Count()==equipment.Length,
            "duplicate physical circuit or pump across groups");
        var allAir=inputs.SelectMany(i=>i.Air).ToArray();
        Need(allAir.All(a=>a.State==state&&Text(a.SourceReceiptId)&&a.Definition.SharedFanOwner is not null),
            "missing or cross-state air receipt");
        // No single AHU is split across distinct generator settlements in this restricted scope.
        Need(links.Where(x=>x.Link.Use==R.Service.AirHeating).GroupBy(x=>x.Link.OwnerId,StringComparer.Ordinal)
            .All(g=>g.Select(x=>x.Link.GeneratorId).Distinct(StringComparer.Ordinal).Count()==1),
            "one physical AHU cannot span multiple heating generators in this scope");
        Need(allAir.GroupBy(a=>a.Definition.SharedFanOwner!.OwnerKey,StringComparer.Ordinal).All(g=>
            g.Select(a=>a.Result.ZoneId.Value).Distinct(StringComparer.Ordinal).Count()==g.Count()&&
            g.All(a=>a.Definition.SharedFanOwner!.ZoneIds.ToHashSet(StringComparer.Ordinal)
                .SetEquals(g.Select(b=>b.Result.ZoneId.Value)))),"incomplete or conflicting physical AHU branch roster");
        var nativeCombined=inputs.All(i=>i.CalculatedThermal is not null);
        Need(nativeCombined||inputs.All(i=>i.CalculatedThermal is null),"mixed native combined and partitioned operator scope");
        Need(!nativeCombined||state.HasCalculatedClimate,"native combined heating requires calculated state identity");
        var requests=new List<R.Request>();
        var combinedRequests=new List<R.CombinedHeatingRequest>();
        var receipts=new List<GroupReceipt>();
        // Phase 1: calculate upstream before binding the exact generator requests.
        var prepared=new List<(G.Source Source,U.Receipt Upstream,G.AirInlet[] Air,string[] Owners,S.Receipt? Sliding)>();
        foreach(var i in inputs.OrderBy(i=>i.Installation.GeneratorId,StringComparer.Ordinal))
        {
            var id=i.Installation.GeneratorId;
            var rows=links.Where(x=>x.Link.GeneratorId==id).ToArray();
            var rooms=rows.Where(x=>x.Link.Use==R.Service.SpaceHeating).ToArray();
            var airs=rows.Where(x=>x.Link.Use==R.Service.AirHeating).ToArray();
            var zones=rooms.Select(x=>x.Path.ZoneId).ToHashSet();
            Need(zones.Count==rooms.Length&&zones.Count==airs.Length&&zones.SetEquals(airs.Select(x=>x.Path.ZoneId))&&
                i.Thermal.Count==zones.Count&&zones.SetEquals(i.Thermal.Select(x=>x.Period.ZoneId))&&
                i.Thermal.All(x=>x.Period.ClimateBasis==climate)&&i.Air.Count==airs.Length&&
                (i.SlidingNetwork is null?i.Installation.Circuits.Count==rooms.Length:i.Installation.Circuits.Count==0&&i.SlidingNetwork.Branches.Count==rooms.Length),"room and air generator paths must have the same unique zone roster and climate");
            Need(i.CalculatedThermal is null||i.SlidingNetwork is not null,"native calculated thermal input requires the physical network");
            if(i.SlidingNetwork is {} shared)
            {
                var generator=graph.GeneratorUnits.Single(x=>x.Id==id);
                Need(!generator.Services.HasFlag(EawTechnicalService.DomesticHotWater),"heating-only boiler cannot own DHW");
                var ratings=generator.Capabilities.Where(c=>c.Services.HasFlag(EawTechnicalService.SpaceHeating)&&c.Services.HasFlag(EawTechnicalService.AirHeating)).ToArray();
                Need(ratings.Length==1&&ratings[0].NominalOutputKilowatts is double kw&&Near(kw,i.Installation.Generator.NominalPowerKilowatts??double.NaN),"canonical generator rating mismatch");
                if(shared.OwnerKind==S.NetworkOwnerKind.Plant)
                {
                    var plants=graph.Plants.Where(p=>p.Id==shared.CircuitId&&p.GeneratorUnitIds.Count==1&&p.GeneratorUnitIds[0]==id&&p.StorageUnitIds.Count==0).ToArray();
                    Need(plants.Length==1&&shared.Branches.Select(b=>b.CircuitId).Distinct(StringComparer.Ordinal).Count()==rooms.Length&&
                        shared.Branches.All(b=>b.Owner.SystemId==plants[0].Id&&plants[0].CircuitIds.Contains(b.CircuitId)),"common pipe physical plant owner/branch roster mismatch");
                }
            }
            var owners=airs.Select(x=>x.Link.OwnerId).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            Need(owners.Contains(i.Installation.AhuOwnerId,StringComparer.Ordinal),"legacy anchor is not a resolved AHU owner");
            foreach(var room in rooms)
            {
                if(i.SlidingNetwork is {} network)
                {
                    var bs=network.Branches.Where(b=>b.Owner.ZoneId==room.Path.ZoneId).ToArray();
                    Need(bs.Length==1&&bs[0].Owner.GeneratorId==id&&room.Path.CircuitIds.ToHashSet(StringComparer.Ordinal)
                        .SetEquals(network.OwnerKind==S.NetworkOwnerKind.Plant?new[]{bs[0].CircuitId}:new[]{network.CircuitId,bs[0].CircuitId}),"common/branch circuit is not the resolved physical path");
                }
                else
                {
                    var cs=i.Installation.Circuits.Where(c=>c.Owner.ZoneId==room.Path.ZoneId).ToArray();
                    Need(cs.Length==1&&cs[0].Owner.GeneratorId==id&&room.Path.CircuitIds.Contains(cs[0].CircuitId),
                        "room circuit is missing or not the resolved physical path");
                }
            }
            var air=new List<G.AirInlet>();
            foreach(var row in airs)
            {
                var bs=i.Air.Where(a=>a.Result.ZoneId==row.Path.ZoneId&&
                    a.Definition.SharedFanOwner!.OwnerKey==CanonicalOwnerKey(row.Link.OwnerId)).ToArray();
                Need(bs.Length==1,"missing or duplicate AHU branch: "+row.Link.RequestId);
                var b=bs[0];
                Need(Energy(b.Result.UsefulHeatingConditioning)&&Energy(b.Result.AirHeatingDemandCorrection),
                    "invalid air thermal receipt");
                var calculated=i.CalculatedThermal is not null;
                if(calculated)Need(b.Result.SourceInputsClosed&&b.Definition.SourceInputsClosed,"actual native AHU source remains open");
                var resolved=calculated?H5056AirHeatingCalculator.Resolve(b.Result,b.Definition):H5056AirHeatingCalculator.ResolveSharedNonPosting(b.Result,b.Definition);
                Need(resolved.SourceClosed==calculated&&Energy(resolved.IndirectSupply)&&Energy(resolved.RecoverableLoss)&&
                    Energy(resolved.TotalLoss),"invalid indirect air heating source boundary");
                air.Add(new(row.Path.ZoneId.Value,resolved));
                if(!nativeCombined)requests.Add(new(state,row.Link,resolved.IndirectSupply,b.SourceReceiptId,false));
            }
            var installation=i.Installation with{AhuOwnerId=CanonicalOwnerKey(i.Installation.AhuOwnerId)};
            S.Receipt? sliding=null;
            U.Receipt upstream;
            G.Source materialized;
            if(i.SlidingNetwork is {} physical)
            {
                sliding=i.CalculatedThermal is {} actual?S.CalculateCalculated(installation,physical,i.Thermal,air,actual):S.Calculate(installation,physical,i.Thermal,air);
                upstream=sliding.Upstream;materialized=sliding.Generation;
            }
            else
            {
                var source=U.Bind(installation,i.Thermal);
                upstream=U.Calculate(source,i.Thermal,air);
                materialized=U.Materialize(source,upstream);
            }
            foreach(var room in rooms)
            {
                if(nativeCombined)
                {
                    Need(sliding?.NativeThermalAndAirInputsVerified==true&&materialized.CombinedInlets is not null,
                        "native combined inlet must come from verified sliding calculation");
                    var local=materialized.CombinedInlets!.Single(l=>l.Owner.ZoneId==room.Path.ZoneId);
                    var airPath=airs.Single(a=>a.Path.ZoneId==room.Path.ZoneId);
                    var airSource=i.Air.Single(a=>a.Result.ZoneId==room.Path.ZoneId);
                    combinedRequests.Add(new(state,room.Path.ZoneId,room.Link,airPath.Link,local.PreparedCombined,
                        local.IndirectAirReference,local.SourceId,airSource.SourceReceiptId));
                }
                else
                {
                    var local=materialized.LocalInlets.Single(l=>l.Owner.ZoneId==room.Path.ZoneId);
                    requests.Add(new(state,room.Link,local.PreparedZoneHeat,local.SourceId,false));
                }
            }
            prepared.Add((materialized,upstream,air.ToArray(),owners,sliding));
        }
        var plan=nativeCombined?R.BindCombinedHeatingGraph(state,graph,combinedRequests):
            R.BindGraph(state,graph,new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.AirHeating},requests);
        Need(!plan.SourceInputsClosed&&!plan.StatutoryAdmission,"nonposting source status must propagate");
        // Phase 2: one fuel/auxiliary settlement per physical generator, after exact roster binding.
        foreach(var p in prepared)
        {
            var group=plan.Groups.Single(g=>g.GeneratorId==p.Source.GeneratorId);
            var generation=p.Sliding?.NativeThermalAndAirInputsVerified==true?G.CalculateWithClosedAir(p.Source,p.Air):G.Calculate(p.Source,p.Air);
            var pumpRecovery=V(m=>K.Eq22HeatingPumpRecoveredHeat(generation.LocalAuxiliary[m]));
            for(int m=0;m<12;m++)
            {
                var bound=nativeCombined
                    ?group.CombinedHeatingRequests is {} pairs&&!generation.HasIndependentServicePartition&&group.Requests.Count==0&&group.ByService.Count==0&&
                        Near(generation.RequiredHeat[m],pairs.Sum(x=>x.RequiredHeat[m]))&&
                        Near(generation.AhuHeat[m],pairs.Sum(x=>x.IndirectAirReference[m]))&&
                        Near(generation.ZoneHeat[m],pairs.Sum(x=>x.SignedRoomBalance[m]))
                    :generation.HasIndependentServicePartition&&
                        Near(generation.ZoneHeat[m],group.ByService[R.Service.SpaceHeating][m])&&
                        Near(generation.AhuHeat[m],group.ByService[R.Service.AirHeating][m]);
                Need(bound&&Near(generation.RequiredHeat[m],p.Upstream.Zones.Sum(z=>z.Months[m].PreparedCombined))&&
                    Near(generation.GasFuel[m],generation.RequiredHeat[m]+generation.GenerationLoss[m])&&
                    Near(generation.LocalAuxiliary[m],p.Upstream.Zones.Sum(z=>z.Months[m].PumpAuxiliary))&&
                    generation.MinimumShortfall[m]<=1e-8,"monthly generator, service or auxiliary balance failed");
            }
            Need(generation.CapacityCompatible&&!generation.SourceInputsClosed&&!generation.StatutoryAdmission,
                "generation did not remain within scoped capacity/nonposting boundary");
            receipts.Add(new(group.GeneratorId,Array.AsReadOnly(p.Owners),p.Upstream,generation,pumpRecovery){SlidingNetwork=p.Sliding});
        }
        return new(plan,receipts.AsReadOnly());
    }

    // Host projects the persisted M declaration without referencing Grasshopper
    // from the numerical assembly. No runtime/energy vector may be authored here.
    internal sealed record HeatingDestination(string ZoneId,string CircuitId,double LocalBranchMetres,
        double MainFraction,double RiserFraction,double PumpRecoveryFraction);
    internal sealed record HeatingNetworkDeclaration(string GeneratorId,string PlantId,string PumpId,double PumpRatedKw,
        double MainMetres,double RiserMetres,IReadOnlyList<HeatingDestination> Destinations,string OperationAuthority,string SourceId);
    internal sealed record DhwDeviceDeclaration(string ZoneId,string GeneratorId,double NominalKw,
        H5056DhwFittingType Fitting,H5056DhwAccountingType Accounting,string SourceId);
    internal sealed record BoundR2Inputs(IReadOnlyList<Input> Heating,IReadOnlyList<D.Input> Dhw);

    /// <summary>Bind the actual host's persisted common-network and local DHW declarations
    /// to the already calculated thermal state. No new energy operator. Boiler availability
    /// is an independent explicit operating authority; the common heating pump uses the
    /// calculated H5056 heating period in the existing sliding-network operator.
    /// The caller owns the exact Scope.ForCalculatedState identity and the final admission.</summary>
    internal static BoundR2Inputs BindR2Inputs(R.Scope state,EawTechnicalSystemModel graph,
        S.CalculatedBoundary actual,HeatingNetworkDeclaration network,
        IReadOnlyList<DhwDeviceDeclaration> devices,S.BoilerOperation boilerAvailability)
    {
        Need(Text(network.SourceId)&&network.OperationAuthority=="CALCULATED_H5056_HEATING_PERIOD"&&
            Text(network.PumpId)&&Text(network.PlantId)&&Text(network.GeneratorId)&&
            double.IsFinite(network.PumpRatedKw)&&network.PumpRatedKw>0&&
            double.IsFinite(network.MainMetres)&&network.MainMetres>0&&double.IsFinite(network.RiserMetres)&&network.RiserMetres>0&&
            !graph.GeneratorUnits.Any(g=>g.Id==network.PumpId)&&!graph.Circuits.Any(c=>c.Id==network.PumpId)&&
            !graph.Plants.Any(p=>p.Id==network.PumpId),"explicit persisted common heating-network/pump identity required");
        Need(Text(boilerAvailability.SourceId)&&boilerAvailability.Days.Count==12&&
            double.IsFinite(boilerAvailability.DailyHours)&&boilerAvailability.DailyHours>0&&boilerAvailability.DailyHours<=24,
            "explicit independent boiler availability authority required");
        var zones=actual.Zones.OrderBy(z=>z.Zone.Id.Value,StringComparer.Ordinal).ToArray();
        var ids=zones.Select(z=>z.Zone.Id.Value).ToHashSet(StringComparer.Ordinal);
        Need(zones.Length>=2&&ids.Count==zones.Length&&network.Destinations.Count==zones.Length&&devices.Count==zones.Length&&
            network.Destinations.Select(d=>d.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(ids)&&
            devices.Select(d=>d.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(ids)&&
            devices.Select(d=>d.GeneratorId).Distinct(StringComparer.Ordinal).Count()==zones.Length&&
            network.Destinations.Select(d=>d.CircuitId).Distinct(StringComparer.Ordinal).Count()==zones.Length,
            "exact persisted room and DHW device rosters required");
        bool Fraction(double v)=>double.IsFinite(v)&&v>=0&&v<=1;
        Need(network.Destinations.All(d=>Fraction(d.MainFraction)&&Fraction(d.RiserFraction)&&Fraction(d.PumpRecoveryFraction)&&
            double.IsFinite(d.LocalBranchMetres)&&d.LocalBranchMetres>=0)&&
            Near(network.Destinations.Sum(d=>d.MainFraction),1)&&Near(network.Destinations.Sum(d=>d.RiserFraction),1)&&
            Near(network.Destinations.Sum(d=>d.PumpRecoveryFraction),1),"persisted physical destination fractions must conserve");
        var plant=graph.Plants.SingleOrDefault(p=>p.Id==network.PlantId);
        Need(plant is not null&&plant.GeneratorUnitIds.SequenceEqual(new[]{network.GeneratorId})&&plant.StorageUnitIds.Count==0&&
            network.Destinations.All(d=>plant.CircuitIds.Contains(d.CircuitId)),"persisted common network does not match canonical plant");
        var links=R.ResolveGraphConnections(graph,new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.AirHeating});
        Need(links.All(l=>l.Link.GeneratorId==network.GeneratorId)&&links.Count==2*zones.Length&&
            links.Where(l=>l.Link.Use==R.Service.SpaceHeating).Select(l=>l.Path.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(ids)&&
            links.Where(l=>l.Link.Use==R.Service.AirHeating).Select(l=>l.Path.ZoneId.Value).ToHashSet(StringComparer.Ordinal).SetEquals(ids),
            "one actual heating-only generator with full room/AHU graph required");
        var thermal=new List<U.ZoneInput>();var branches=new List<S.Branch>();var air=new List<AirBranch>();var water=new List<D.Input>();
        var first=zones[0].Definition;
        var generator=first.GeneratorClassification??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: native generator classification missing");
        var distribution=H5056ResolvedHeatingEquipment.Distribution(first);
        var rated=graph.GeneratorUnits.Single(g=>g.Id==network.GeneratorId);
        Need(!rated.Services.HasFlag(EawTechnicalService.DomesticHotWater)&&generator is
            {GeneratorKind:H5056GeneratorKind.Boiler,Fuel:H5056EnergyCarrier.NaturalGas,IndependentProductionGenerator:true,
                AutomaticNominalPower:false,NominalPowerKilowatts:>0,BoilerInstallation:not null}&&
            rated.Capabilities.Count==1&&Near(rated.Capabilities[0].NominalOutputKilowatts??double.NaN,generator.NominalPowerKilowatts!.Value),
            "actual host must materialize the rated heating-only gas classification and installation before binding");
        foreach(var z in zones)
        {
            var id=z.Zone.Id;var d=z.Definition;var dest=network.Destinations.Single(x=>x.ZoneId==id.Value);
            var device=devices.Single(x=>x.ZoneId==id.Value);var pre=z.PreBalance;
            var owner=d.NativeGeneratorIdentity??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: native heating identity missing");
            owner.Validate();
            Need(owner.ZoneId==id&&owner.GeneratorId==network.GeneratorId&&owner.SystemId==network.PlantId&&owner.ServesHeating&&!owner.ServesDhw&&
                d.ZoneId==id&&d.GeneratorClassification==generator&&pre.ZoneId==id&&z.Period.ZoneId==id&&
                z.Demand.ZoneId==id&&pre.UsageProfileId==z.Profile.Id,"native zone/plant/period mismatch");
            var room=links.Single(l=>l.Link.Use==R.Service.SpaceHeating&&l.Path.ZoneId==id);
            Need(room.Path.CircuitIds.SequenceEqual(new[]{dest.CircuitId})&&
                d.HeatingDistributionAuthoring is {DistributionLengthMetres:double main,RiserLengthMetres:double riser,BranchLengthMetres:double branch}&&
                Near(main,network.MainMetres*dest.MainFraction)&&Near(riser,network.RiserMetres*dest.RiserFraction)&&Near(branch,dest.LocalBranchMetres)&&
                (H5056ResolvedHeatingEquipment.Distribution(d) with{Source=distribution.Source})==distribution,
                "persisted common and local lengths/characteristics disagree with actual authored room circuit");
            var airPath=links.Single(l=>l.Link.Use==R.Service.AirHeating&&l.Path.ZoneId==id);
            var result=z.Rlt??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing actual H5057 zone result");
            var definition=z.RltDefinition??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing actual H5057 definition");
            Need(result.ZoneId==id&&result.VentilationId==definition.VentilationId&&
                definition.SharedFanOwner?.OwnerKey==CanonicalOwnerKey(airPath.Link.OwnerId),"actual H5057 branch is not the graph AHU owner");
            // IDs are derived from actual resolved path and persisted source, not a second registry.
            var source=network.SourceId+":"+Uri.EscapeDataString(dest.CircuitId);
            branches.Add(new(owner,dest.CircuitId,H5056ResolvedHeatingEquipment.Emission(d),dest.LocalBranchMetres,
                dest.MainFraction,dest.RiserFraction,dest.PumpRecoveryFraction,z.TransmissionWattsPerKelvin,z.Ventilation,pre,source));
            thermal.Add(new(z.Period,z.Zone.ConditionedGrossFloorAreaSquareMetres,pre.ReferenceFloorAreaSquareMetres,
                z.Profile.HeatingSetpointCelsius,z.Profile.DailyHeatingHours));
            air.Add(new(state,definition.SourceId+":"+airPath.Link.RequestId,result,definition));
            water.Add(BindR2DhwDevice(graph,z.Zone,z.Profile,d,pre.ReferenceFloorAreaSquareMetres,device));
        }
        var anchor=links.Where(l=>l.Link.Use==R.Service.AirHeating).Select(l=>l.Link.OwnerId).OrderBy(x=>x,StringComparer.Ordinal).First();
        var physical=new S.Network(network.PlantId,network.PumpId,network.SourceId,distribution,network.MainMetres,network.RiserMetres,
            actual.Climate.NormalOutdoorTemperatureCelsius,network.PumpRatedKw,true,branches.AsReadOnly())
            {OwnerKind=S.NetworkOwnerKind.Plant,BoilerAvailability=boilerAvailability};
        var installation=new U.DeferredSource(anchor,network.GeneratorId,generator,[],false,boilerAvailability.SourceId);
        var input=new Input(state,installation,thermal.AsReadOnly(),air.AsReadOnly()){SlidingNetwork=physical,CalculatedThermal=actual};
        return new(new[]{input},water.AsReadOnly());
    }

    internal static D.Input BindR2DhwDevice(EawTechnicalSystemModel graph,EawUseZone zone,ResolvedUsageProfile profile,
        H5056HeatingDhwDefinition definition,double referenceArea,DhwDeviceDeclaration device)
    {
        Need(device.ZoneId==zone.Id.Value&&definition.ZoneId==zone.Id&&Text(device.SourceId)&&Text(device.GeneratorId)&&
            definition.DhwTopology is {GeneratorConnection:H5056DhwGeneratorConnection.IndependentDirectElectric} topology&&
            topology.GeneratorPhysicalId==device.GeneratorId&&topology.LossInput.FittingType==device.Fitting&&
            topology.LossInput.AccountingType==device.Accounting,"persisted local DHW device and actual definition disagree");
        var generator=graph.GeneratorUnits.SingleOrDefault(g=>g.Id==device.GeneratorId);
        Need(generator is not null&&generator.Services==EawTechnicalService.DomesticHotWater&&generator.Capabilities.Count==1&&
            Near(generator.Capabilities[0].NominalOutputKilowatts??double.NaN,device.NominalKw),"persisted DHW rating differs from canonical generator");
        var plants=graph.Plants.Where(p=>p.GeneratorUnitIds.Contains(device.GeneratorId)).ToArray();
        Need(plants.Length==1&&plants[0].CircuitIds.Count==1,"unique local DHW plant/terminal-free boundary required");
        var circuit=graph.Circuits.Single(c=>c.Id==plants[0].CircuitIds[0]);
        Need(circuit.ScopeReferenceId==zone.Id.Value&&circuit.Services==EawTechnicalService.DomesticHotWater,
            "local DHW circuit does not belong to actual zone");
        return new(zone,profile,definition,referenceArea,new(zone.Id,device.GeneratorId,circuit.Id,device.SourceId));
    }

    // Actual R2 handoff to C and Master. The native source check is separate from
    // national recertification and the Master-owned exact calculated Scope gate.
    internal sealed record R2Receipt(Receipt Heating,IReadOnlyList<D.Receipt> Dhw,IReadOnlyList<Steam.Owner> SteamOwners,
        H5056HeatingDhwResult Result,bool NativeInputsVerified)
    {
        // Component source and equation-chain closure are not a claim about
        // H5050 reference equipment, Part-2 or statutory assessment.
        public bool SourceInputsClosed=>NativeInputsVerified&&Result.NormativelyClosed;
        public bool StatutoryAdmission=>false;
    }

    internal static R2Receipt CalculateR2(R.Scope state,EawTechnicalSystemModel graph,IReadOnlyList<Input> inputs,
        IReadOnlyList<D.Input> dhw,H5057RltResult rlt)
    {
        Need(inputs.Count>0&&inputs.All(i=>i.CalculatedThermal is not null&&i.SlidingNetwork is not null),
            "native R2 requires the actual calculated climate, thermal and physical equipment receipt");
        var actual=inputs.SelectMany(i=>i.CalculatedThermal!.Zones).ToArray();
        Need(actual.Length>0&&actual.Select(z=>z.Zone.Id).Distinct().Count()==actual.Length&&
            dhw.Count==actual.Length&&dhw.Select(d=>d.Zone.Id).ToHashSet().SetEquals(actual.Select(z=>z.Zone.Id)),
            "exact native DHW/thermal roster");
        var climate=inputs[0].CalculatedThermal!.Climate;
        Need(inputs.All(i=>i.CalculatedThermal!.Climate==climate),"mixed actual climate receipts");
        foreach(var d in dhw)
        {
            var a=actual.Single(z=>z.Zone.Id==d.Zone.Id);
            Need(d.Zone==a.Zone&&d.Profile==a.Profile&&d.Definition==a.Definition&&
                Near(d.ReferenceArea,a.PreBalance.ReferenceFloorAreaSquareMetres),
                "independent electric device input is not the actual thermal zone/definition");
        }
        var water=D.Calculate(graph,dhw,climate.MonthlyOutdoorTemperatureCelsius.ToArray());
        var air=inputs.SelectMany(i=>i.Air).Select(a=>new Steam.Branch(a.Result,a.Definition)).ToArray();
        foreach(var a in actual)
        {
            var b=air.Single(b=>b.Result.ZoneId==a.Zone.Id);
            Need(a.Rlt==b.Result&&a.RltDefinition==b.Definition,"mixed native H5057 thermal/steam receipt");
        }
        var steam=Steam.Calculate(rlt,air);
        var heating=Calculate(state,graph,inputs);
        Need(heating.Groups.All(g=>g.SlidingNetwork?.NativeThermalAndAirInputsVerified==true)&&
            steam.All(s=>s.SourceInputsClosed),"native component source verification incomplete");
        return BuildR2(heating,water,steam,inputs.SelectMany(i=>i.Thermal).ToArray(),
            actual.ToDictionary(z=>z.Zone.Id,z=>z.Demand.HeatingDemand),true);
    }

    /// <summary>Build the native shared heating input from this calculated state
    /// and the ordinary, frozen physical network. No synthetic thermal vectors
    /// or caller-provided generator inlets. The existing R2 operator calculates
    /// the once-only gas, DHW, steam and heating-period fan component ledger.</summary>
    internal static R2Receipt CalculateR2FromCalculatedState(EawOrchestrationResult state,
        IUsageProfileService profiles,H5050ScenarioKind scenario)
    {
        var request=state.Request;
        var physical=request.CommonMonthlyHeatingSource??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing ordinary common heating source");
        var graph=request.GroupedCanonicalGraph??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing canonical graph");
        var project=state.EffectiveProject;
        var climate=state.Climate??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing calculated climate");
        var demand=state.MonthlyDemand??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing native demand");
        var periods=state.H5056HeatingPeriods??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing calculated heating periods");
        var pre=state.H5056DhwPreBalance??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing DHW prebalance");
        var transmission=state.Transmission??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing transmission");
        var ventilation=state.Ventilation??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing ventilation conductance");
        var air=state.H5057Rlt??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing H5057 result");
        var owners=state.AhuMonthlyHandoff??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing physical air owner handoff");
        var defs=H5057OwnerMonthlyHandoff.DefinitionsForCalculatedState(state);
        Need(state.Exception is null&&state.H5050FinalEnergy is null&&state.H5056HeatingDhw is null&&
            state.H5058Cooling is null&&request.ClimateOverride is null&&request.MonthlyEnergyNeedOverride is null&&
            scenario==(request.ComparisonReferenceVentilation
                ?(climate.Basis==ClimateBasis.Reference?H5050ScenarioKind.ReferenceVentilationReferenceClimate:H5050ScenarioKind.ReferenceVentilationSiteClimate)
                :(climate.Basis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate))&&
            request.ClimateBasis==climate.Basis&&demand.ClimateBasis==climate.Basis&&owners.Climate==climate.Basis&&
            owners.SourceClosed&&owners.Owners.All(o=>o.HeatingGeneratorId==physical.GeneratorId)&&
            periods.ExecutableHeatingPeriodClosed&&pre.IsCalculated&&physical.YearRoundAvailable&&
            physical.OperationAuthority=="CALCULATED_H5056_HEATING_PERIOD"&&Text(physical.SourceId)&&Text(physical.ModelFingerprint),
            "actual native common heating state, source identity and operating authority required");
        var fingerprint=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(climate)));
        var scope=R.Scope.ForCalculatedState(scenario,climate.Basis,physical.ModelFingerprint,fingerprint);
        var ids=project.UseZones.Select(z=>z.Id).ToHashSet();
        Need(ids.Count==project.UseZones.Count&&physical.Destinations.Count==ids.Count&&
            physical.Destinations.Select(d=>d.ZoneId).ToHashSet().SetEquals(ids)&&
            physical.Destinations.Select(d=>d.CircuitId).Distinct(StringComparer.Ordinal).Count()==ids.Count&&
            request.HeatingDhwDefinitions.Count==ids.Count&&request.HeatingDhwDefinitions.Select(d=>d.ZoneId).ToHashSet().SetEquals(ids)&&
            pre.Zones.Count==ids.Count&&pre.Zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids),
            "complete exact common heat/DHW zone roster");
        var rows=project.UseZones.Select(zone=>new H5056NativeNwgUpstream.ZoneInput(zone,zone.ResolveUsageProfile(profiles),
            request.HeatingDhwDefinitions.Single(d=>d.ZoneId==zone.Id),pre.Zones.Single(z=>z.ZoneId==zone.Id),
            demand.Zones.Single(z=>z.ZoneId==zone.Id),periods.Zones.Single(z=>z.ZoneId==zone.Id),
            transmission.Zones.Single(z=>z.ZoneId==zone.Id).TotalTransmissionConductanceHeatingWattsPerKelvin,
            ventilation.Zones.Single(z=>z.ZoneId==zone.Id).TotalConductanceHeating,
            air.Zones.Single(z=>z.ZoneId==zone.Id),defs.Single(d=>d.VentilationId==air.Zones.Single(z=>z.ZoneId==zone.Id).VentilationId))).ToArray();
        var cls=rows[0].Definition.GeneratorClassification??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing physical boiler classification");
        Need(cls.BoilerInstallation is not null&&cls.ConstructionYear.HasValue&&cls.NominalPowerKilowatts is >0&&
            rows.All(z=>z.Definition.GeneratorClassification==cls&&z.Definition.NativeGeneratorIdentity is {} n&&
                n.GeneratorId==physical.GeneratorId&&n.SystemId==physical.PlantId&&n.ZoneId==z.Zone.Id&&n.ServesHeating&&!n.ServesDhw),
            "exact common boiler identity, nameplate and authored installation required");
        _=cls.BoilerInstallation!.Validate(cls);
        var distribution=H5056ResolvedHeatingEquipment.Distribution(rows[0].Definition);
        var network=new S.Network(physical.PlantId,physical.PumpId,physical.SourceId,distribution,
            physical.MainMetres,physical.RiserMetres,climate.NormalOutdoorTemperatureCelsius,physical.PumpRatedKw,true,
            rows.Select(z=>{
                var branch=physical.Destinations.Single(b=>b.ZoneId==z.Zone.Id);
                return new S.Branch(z.Definition.NativeGeneratorIdentity!,branch.CircuitId,
                    H5056ResolvedHeatingEquipment.Emission(z.Definition),branch.LocalMetres,branch.MainFraction,
                    branch.RiserFraction,branch.PumpFraction,z.TransmissionWattsPerKelvin,z.Ventilation,z.PreBalance,
                    physical.SourceId+":"+branch.CircuitId);
            }).ToArray())
        {
            OwnerKind=S.NetworkOwnerKind.Plant,
            BoilerAvailability=new S.BoilerOperation(new double[]{31,28,31,30,31,30,31,31,30,31,30,31},24,physical.SourceId)
        };
        var thermal=rows.Select(z=>new U.ZoneInput(z.Period,z.Zone.ConditionedGrossFloorAreaSquareMetres,
            z.PreBalance.ReferenceFloorAreaSquareMetres,z.Profile.HeatingSetpointCelsius,z.Profile.DailyHeatingHours)).ToArray();
        var airBranches=rows.Select(z=>new AirBranch(scope,"H5057:"+scope.ModelFingerprint+":"+z.Rlt!.VentilationId.Value,
            z.Rlt!,z.RltDefinition!)).ToArray();
        var installation=new U.DeferredSource(owners.Owners.OrderBy(o=>o.AhuId,StringComparer.Ordinal).First().AhuId,
            physical.GeneratorId,cls,Array.Empty<U.CircuitDeclaration>(),physical.YearRoundAvailable,physical.SourceId);
        var local=rows.Select(z=>{
            var id=z.Definition.DhwTopology?.GeneratorPhysicalId??throw new InvalidOperationException("MONTHLY-HEATING-GROUP-HOLD: missing independent DHW device");
            var circuit=graph.Circuits.Single(c=>c.Services==EawTechnicalService.DomesticHotWater&&
                c.ScopeReferenceId==id&&c.DetailedModelId==z.Zone.Id.Value);
            return new D.Input(z.Zone,z.Profile,z.Definition,z.PreBalance.ReferenceFloorAreaSquareMetres,
                new D.Device(z.Zone.Id,id,circuit.Id,z.Definition.DhwTopology!.SourceId));
        }).ToArray();
        var result=CalculateR2(scope,graph,new[]{new Input(scope,installation,thermal,airBranches)
            {SlidingNetwork=network,CalculatedThermal=new S.CalculatedBoundary(climate,rows)}},local,air);
        Need(result.NativeInputsVerified&&result.SourceInputsClosed&&result.Result.NormativelyClosed&&!result.StatutoryAdmission&&
            result.Heating.Inlets.State==scope&&result.Heating.Groups.Count==1&&
            result.Heating.Groups[0].GeneratorId==physical.GeneratorId&&result.Dhw.Count==ids.Count,
            "native grouped heating component receipt incomplete");
        return result;
    }

    // Explicit nonposting operator harness, never accepts a source-closed air
    // result or claims that an authored synthetic thermal vector is native.
    internal static R2Receipt CalculateR2Operator(R.Scope state,EawTechnicalSystemModel graph,IReadOnlyList<Input> inputs,
        IReadOnlyList<D.Input> dhw,IReadOnlyList<double> outdoor,
        IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> useful)
    {
        Need(inputs.Count>0&&inputs.All(i=>i.CalculatedThermal is null&&i.SlidingNetwork is not null),"operator fixture only");
        var water=D.Calculate(graph,dhw,outdoor);
        var steam=Steam.CalculateOperator(inputs.SelectMany(i=>i.Air).Select(a=>new Steam.Branch(a.Result,a.Definition)).ToArray());
        return BuildR2(Calculate(state,graph,inputs),water,steam,inputs.SelectMany(i=>i.Thermal).ToArray(),useful,false);
    }

    // A native heating chain must establish its own scoped authority before
    // H5050 consumes it. Never depend on the downstream six-state result.
    // Reconcile the actual typed upstream rows, Eq74 inlet, Eq188 nonadditive
    // air witness, common pump, boiler, local DHW and steam purchases. These
    // checks are additional to the source validation performed by the native
    // H5056/H5057 operators; a synthetic operator fixture cannot enter here.
    private static void VerifyNativeComponentChain(Receipt heating,IReadOnlyList<D.Receipt> dhw,
        IReadOnlyList<Steam.Owner> steam,IReadOnlyList<U.ZoneInput> thermal,
        IReadOnlyList<H5056ZoneHeatingDhwSystemResult> zones)
    {
        Need(heating.Inlets.State.HasCalculatedClimate&&heating.Groups.Count>0&&
            heating.Groups.All(g=>g.SlidingNetwork is {NativeThermalAndAirInputsVerified:true}&&
                g.Generation is {CombinedInlets:not null,CapacityCompatible:true})&&
            dhw.All(w=>w.SourceInputsClosed&&w.CapacityCompatible)&&
            steam.All(s=>s.SourceInputsClosed),"native component source and capacity evidence incomplete");
        var steamRow=H5056HumidificationCatalog.ResolveTable62(H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance);
        foreach(var group in heating.Groups)
        {
            var network=group.SlidingNetwork!;
            var g=group.Generation;
            var combined=g.CombinedInlets!;
            Need(g.LocalInlets.Count==0&&combined.Count==group.Upstream.Zones.Count&&
                network.Common.Count==12&&g.Generation.Months.Count==12,
                "native combined inlet, generation and pump roster");
            foreach(var u in group.Upstream.Zones)
            {
                var id=new ZoneId(u.ZoneId);
                var z=zones.Single(x=>x.ZoneId==id);
                var b=network.Physical.Branches.Single(x=>x.Owner.ZoneId==id);
                var p=thermal.Single(x=>x.Period.ZoneId==id);
                var w=dhw.Single(x=>x.Physical.ZoneId==id);
                var a=g.AirInlets.Single(x=>x.ZoneId==u.ZoneId).AirHeating;
                var c=combined.Single(x=>x.Owner.ZoneId==id);
                var share=steam.SelectMany(x=>x.Shares).Single(x=>x.ZoneId==id);
                Need(p.Period.ExecutableHeatingPeriodClosed&&a.SourceClosed&&z.Ledger.AirHeatingSourceClosed&&
                    z.Ledger.HumidificationSourceClosed&&w.Losses.SourceClosed&&u.Months.Count==12&&
                    c.Owner==b.Owner&&z.NativeGeneratorIdentity==b.Owner,
                    "native zone thermal/air/DHW identity "+id.Value);
                for(int m=0;m<12;m++)
                {
                    var q=u.Months[m];var period=p.Period.Months[m];
                    var recDhw=w.PreBalance.RecoverableDhwLossesKilowattHours[m];
                    var recovery=K.Eq20RecoverableHeatingLosses(q.EmissionLoss,q.DistributionLoss,0);
                    var eta=K.EvaluateSystemGainUtilization(q.Transfer,q.BaseGains,recovery,recDhw,0,a.RecoverableLoss[m],q.NumericalParameter).Eta;
                    var inlet=K.Eq74RequiredHeatingEnergy(q.Transfer,q.EmissionLoss,q.DistributionLoss,0,0,0,eta,
                        q.BaseGains,recovery,recDhw,0,a.RecoverableLoss[m],a.TotalLoss[m]);
                    var dw=K.Eq38RequiredDhwEnergy(w.PreBalance.UsefulDhwHeatDemandKilowattHours[m],w.Losses.EmissionLosses[m],
                        w.Losses.DistributionLosses[m],w.Losses.StorageLosses[m],0,0,0,0);
                    var dwLoss=K.Eq54DirectElectricDhwGenerationLoss(dw);
                    var ledger=z.Ledger;
                    Need(q.MonthNumber==m+1&&Near(q.HeatingDays,period.HeatingDays!.Value)&&
                        Near(q.HeatingFraction,period.HeatingFraction!.Value)&&
                        Near(q.Transfer,Math.Max(0,period.HeatTransferHeatingKilowattHours*q.HeatingFraction))&&
                        Near(q.BaseGains,Math.Max(0,period.BaseHeatGainsHeatingKilowattHours*q.HeatingFraction))&&
                        Near(q.RecoverableHeating,recovery)&&Near(q.Utilization,eta)&&
                        Near(q.RecoverableAir,a.RecoverableLoss[m])&&Near(q.AirLoss,a.TotalLoss[m])&&
                        Near(q.PreparedCombined,inlet)&&Near(c.PreparedCombined[m],inlet)&&
                        Near(q.AhuPrepared,a.IndirectSupply[m])&&Near(q.ZoneResidual,inlet-a.IndirectSupply[m])&&
                        Near(q.PumpHours,q.HeatingDays*p.DailyHeatingHours)&&
                        Near(q.PumpAuxiliary,network.Common[m].PumpAuxiliary*b.PumpFraction)&&
                        Near(c.LocalAuxiliary[m],q.PumpAuxiliary)&&
                        Near(w.GeneratorInlet[m],dw)&&Near(w.GenerationLoss[m],dwLoss)&&
                        Near(w.Electricity[m],dw+dwLoss)&&Near(w.Auxiliary[m],0)&&
                        Near(w.RuntimeHours[m],dw/w.RatingKw)&&w.RuntimeHours[m]<=w.AvailableHours[m]+1e-8&&
                        Near(z.RecoverableDhwLossesKilowattHours[m],recDhw)&&
                        Near(ledger.HeatingEmissionLosses[m],q.EmissionLoss)&&Near(ledger.HeatingDistributionLosses[m],q.DistributionLoss)&&
                        Near(ledger.GenerationFinalEnergyElectricityDhw[m],w.Electricity[m])&&
                        Near(ledger.VentilationFanAuxiliaryElectricity[m],share.HeatingFan[m])&&
                        Near(ledger.HumidificationFinalEnergyElectricity[m],share.Electricity[m])&&
                        Near(z.HeatingEnergyDemandKilowattHours[m],K.Eq14MonthlyHeatingEnergyDemand(
                            ledger.GenerationFinalEnergyGaseousHeating[m],w.Electricity[m],
                            ledger.AuxiliaryEnergyHeating[m]+ledger.AuxiliaryEnergyDhw[m]))&&
                        Near(z.HeatingTechnologyEnergyDemandKilowattHours[m],K.Eq320MonthlyHeatingTechnologyEnergyDemand(
                            z.HeatingEnergyDemandKilowattHours[m],z.UsefulSpaceHeatingDemandKilowattHours[m],z.UsefulDhwHeatDemandKilowattHours[m],0,0,0)),
                        "native H5056 monthly Eq20/38/54/59–74/188/243/14/320 balance "+id.Value+"/"+(m+1));
                }
            }
            for(int m=0;m<12;m++)
            {
                var common=network.Common[m];var local=zones.Where(z=>z.NativeGeneratorIdentity?.GeneratorId==g.GeneratorId).ToArray();
                var inlet=combined.Sum(x=>x.PreparedCombined[m]);
                Need(Near(common.PumpAuxiliary,K.Eq243HydronicHeatingPumpAuxiliary(network.Physical.PumpRatedKw,common.PumpHours))&&
                    Near(common.PumpRecovery,K.Eq22HeatingPumpRecoveredHeat(common.PumpAuxiliary))&&
                    Near(g.RequiredHeat[m],inlet)&&Near(g.GasFuel[m],inlet+g.GenerationLoss[m])&&
                    Near(g.LocalAuxiliary[m],common.PumpAuxiliary)&&Near(g.MinimumShortfall[m],0)&&
                    Near(local.Sum(z=>z.Ledger.GenerationFinalEnergyGaseousHeating[m]),g.GasFuel[m])&&
                    Near(local.Sum(z=>z.Ledger.AuxiliaryEnergyHeating[m]-z.Ledger.VentilationFanAuxiliaryElectricity[m]),g.LocalAuxiliary[m]+g.BurnerAuxiliary[m]),
                    "native once-only boiler, pump and Eq22 recovery balance "+g.GeneratorId+"/"+(m+1));
            }
        }
        foreach(var owner in steam)
            for(int m=0;m<12;m++)
                Need(Near(owner.Electricity[m],K.SteamHumidificationFinalEnergy(owner.Useful[m],steamRow.EndEnergyFactor))&&
                    Near(owner.Electricity[m],owner.Shares.Sum(x=>x.Electricity[m]))&&
                    Near(owner.HeatingFan[m],owner.Shares.Sum(x=>x.HeatingFan[m])),
                    "native Table62/Eq259 once-only steam/fan balance "+owner.OwnerKey+"/"+(m+1));
    }

    private static R2Receipt BuildR2(Receipt heating,IReadOnlyList<D.Receipt> dhw,IReadOnlyList<Steam.Owner> steam,
        IReadOnlyList<U.ZoneInput> thermal,IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>> useful,bool native)
    {
        var ids=thermal.Select(z=>z.Period.ZoneId).ToHashSet();
        Need(ids.Count>0&&ids.Count==thermal.Count&&ids.SetEquals(dhw.Select(d=>d.Physical.ZoneId))&&
            ids.SetEquals(steam.SelectMany(s=>s.Shares).Select(z=>z.ZoneId))&&ids.SetEquals(useful.Keys)&&useful.Values.All(Energy),
            "R2 ledger thermal, DHW, steam and useful-demand roster mismatch");
        var zones=new List<H5056ZoneHeatingDhwSystemResult>();
        var zero=MonthlyValues<EnergyKWh>.Zero;
        foreach(var group in heating.Groups)
        {
            var g=group.Generation;
            var network=group.SlidingNetwork??throw new InvalidOperationException("R2 common network missing");
            var ownedSteam=steam.Where(s=>group.CanonicalAhuOwnerKeys.Contains(s.OwnerKey,StringComparer.Ordinal)).ToArray();
            Need(ownedSteam.Length==group.CanonicalAhuOwnerKeys.Count&&
                group.CanonicalAhuOwnerKeys.ToHashSet(StringComparer.Ordinal).SetEquals(ownedSteam.Select(s=>s.OwnerKey)),
                "R2 steam owners do not match physical heating AHU owners");
            foreach(var u in group.Upstream.Zones)
            {
                var id=new ZoneId(u.ZoneId);
                var b=network.Physical.Branches.Single(x=>x.Owner.ZoneId==id);
                var z=thermal.Single(x=>x.Period.ZoneId==id);
                var water=dhw.Single(x=>x.Physical.ZoneId==id);
                var air=g.AirInlets.Single(x=>x.ZoneId==u.ZoneId).AirHeating;
                var share=ownedSteam.SelectMany(s=>s.Shares).Single(s=>s.ZoneId==id);
                Need(water.SourceInputsClosed&&water.CapacityCompatible&&Enumerable.Range(0,12).All(m=>
                    Near(water.PreBalance.RecoverableDhwLossesKilowattHours[m],b.DhwPreBalance.RecoverableDhwLossesKilowattHours[m])&&
                    Near(water.PreBalance.UsefulDhwHeatDemandKilowattHours[m],b.DhwPreBalance.UsefulDhwHeatDemandKilowattHours[m])),
                    "DHW generation does not match the prebalance used for heating");
                // Analytical zone shares, not additional generator purchases.
                // In a no-inlet standby month use the declared common physical
                // fractions; do not silently drop standby or multiply it by zone count.
                double Fraction(int m)=>g.RequiredHeat[m]>0?u.Months[m].PreparedCombined/g.RequiredHeat[m]:b.PumpFraction;
                var loss=V(m=>g.GenerationLoss[m]*Fraction(m));
                var gas=V(m=>u.Months[m].PreparedCombined+loss[m]);
                var pump=V(m=>u.Months[m].PumpAuxiliary);
                var burner=V(m=>g.BurnerAuxiliary[m]*Fraction(m));
                var aux=V(m=>pump[m]+burner[m]+share.HeatingFan[m]);
                var ledger=new H5056MonthlySystemLedger(
                    water.Losses.EmissionLosses,water.Losses.DistributionLosses,water.Losses.StorageLosses,water.GenerationLoss,
                    V(m=>u.Months[m].EmissionLoss),V(m=>u.Months[m].DistributionLoss),zero,loss,
                    zero,zero,zero,water.Electricity,gas,zero,zero,zero,zero,zero,aux,water.Auxiliary,zero,null,zero,share.Electricity)
                    {VentilationFanAuxiliaryElectricity=share.HeatingFan,AirHeatingLosses=air.TotalLoss,
                        AirHeatingRecoverableLosses=air.RecoverableLoss,AirHeatingIndirectSupply=air.IndirectSupply,
                        AirHeatingSourceClosed=native&&air.SourceClosed,AirHeatingSourceNote=air.Source,
                        HumidificationFinalEnergyElectricity=share.Electricity,HumidificationSourceClosed=native,
                        HumidificationSourceNote="Table62 electric steam; one owner, allocated once"};
                var qheb=V(m=>K.Eq14MonthlyHeatingEnergyDemand(gas[m],water.Electricity[m],aux[m]+water.Auxiliary[m]));
                var hteb=V(m=>K.Eq320MonthlyHeatingTechnologyEnergyDemand(qheb[m],useful[id][m],water.PreBalance.UsefulDhwHeatDemandKilowattHours[m],0,0,0));
                var readiness=new H5056SourceReadiness(native?H5056ClosureLevel.SourceInputsClosed:H5056ClosureLevel.TypedContractComplete,
                    true,"AT2025-H5056-MONTHLY-R2",native?new[]{"NATIVE_COMPONENT_EQUATION_RECONCILIATION_REQUIRED"}:new[]{"TYPED_OPERATOR_FIXTURE_NONPOSTING"},
                    "Physical component ledger; equation-chain and statutory admission remain independent.");
                zones.Add(new(id,water.PreBalance.Preset,useful[id],water.PreBalance.UsefulDhwHeatDemandKilowattHours,
                    water.PreBalance.RecoverableDhwLossesKilowattHours,qheb,hteb,ledger,true,false,
                    "R2 shared heating-only gas, independent local electric DHW and electric steam")
                    {NativeGeneratorIdentity=b.Owner,GeneratorClassification=network.Generation.Generator,HeatingPeriod=z.Period,
                        RequiredHeatingGeneratorInletKilowattHours=V(m=>u.Months[m].PreparedCombined),AirHeating=air,DhwLosses=water.Losses,
                        Readiness=readiness});
            }
            for(int m=0;m<12;m++)
            {
                var local=zones.Where(z=>z.NativeGeneratorIdentity?.GeneratorId==g.GeneratorId).ToArray();
                Need(Near(local.Sum(z=>z.Ledger.GenerationFinalEnergyGaseousHeating[m]),g.GasFuel[m])&&
                    Near(local.Sum(z=>z.Ledger.HeatingGenerationLosses[m]),g.GenerationLoss[m])&&
                    Near(local.Sum(z=>z.Ledger.AuxiliaryEnergyHeating[m]-z.Ledger.VentilationFanAuxiliaryElectricity[m]),
                        g.LocalAuxiliary[m]+g.BurnerAuxiliary[m])&&
                    Near(local.Sum(z=>z.Ledger.HumidificationFinalEnergyElectricity[m]),ownedSteam.Sum(s=>s.Electricity[m])),
                    "R2 physical gas/auxiliary/steam purchase conservation");
            }
        }
        Need(zones.Count==ids.Count&&zones.Select(z=>z.ZoneId).ToHashSet().SetEquals(ids),"R2 result roster mismatch");
        if(native)
        {
            VerifyNativeComponentChain(heating,dhw,steam,thermal,zones);
            // This scope covers only the exact executed native common gas /
            // local instantaneous electric TW / indirect CAV steam chain.
            // No broader catalogue, historical Part-2 or H5050 claim is made.
            for(int i=0;i<zones.Count;i++)
                zones[i]=zones[i] with{Readiness=new H5056SourceReadiness(
                    H5056ClosureLevel.EquationChainRecertified,true,"AT2025-H5056-NativeCommonGasLocalElectricDhw-v1",
                    Array.Empty<string>(),"Exact physical source receipts and twelve-month applicable H5056 equations reconciled; H5050 and Part-2 admission remain independent.").Validate()};
        }
        var result=new H5056HeatingDhwResult(new(dhw.Select(d=>d.PreBalance).ToArray(),[]),zones.AsReadOnly(),[])
            {HeatingPeriods=new(thermal.Select(z=>z.Period).ToArray(),[])};
        return new(heating,dhw,steam,result,native);
    }
}
