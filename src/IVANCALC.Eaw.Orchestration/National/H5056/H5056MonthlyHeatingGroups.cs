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
        var requests=new List<R.Request>();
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
                requests.Add(new(state,row.Link,resolved.IndirectSupply,b.SourceReceiptId,false));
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
                var local=materialized.LocalInlets.Single(l=>l.Owner.ZoneId==room.Path.ZoneId);
                requests.Add(new(state,room.Link,local.PreparedZoneHeat,local.SourceId,false));
            }
            prepared.Add((materialized,upstream,air.ToArray(),owners,sliding));
        }
        var plan=R.BindGraph(state,graph,new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.AirHeating},requests);
        Need(!plan.SourceInputsClosed&&!plan.StatutoryAdmission,"nonposting source status must propagate");
        // Phase 2: one fuel/auxiliary settlement per physical generator, after exact roster binding.
        foreach(var p in prepared)
        {
            var group=plan.Groups.Single(g=>g.GeneratorId==p.Source.GeneratorId);
            var generation=p.Sliding?.NativeThermalAndAirInputsVerified==true?G.CalculateWithClosedAir(p.Source,p.Air):G.Calculate(p.Source,p.Air);
            var pumpRecovery=V(m=>K.Eq22HeatingPumpRecoveredHeat(generation.LocalAuxiliary[m]));
            for(int m=0;m<12;m++)
            {
                Need(Near(generation.ZoneHeat[m],group.ByService[R.Service.SpaceHeating][m])&&
                    Near(generation.AhuHeat[m],group.ByService[R.Service.AirHeating][m])&&
                    Near(generation.RequiredHeat[m],p.Upstream.Zones.Sum(z=>z.Months[m].PreparedCombined))&&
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

    // Actual R2 handoff to C and Master. The native source check is separate from
    // national recertification and the Master-owned exact calculated Scope gate.
    internal sealed record R2Receipt(Receipt Heating,IReadOnlyList<D.Receipt> Dhw,IReadOnlyList<Steam.Owner> SteamOwners,
        H5056HeatingDhwResult Result,bool NativeInputsVerified)
    {
        public bool SourceInputsClosed=>false;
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
                    true,"AT2025-H5056-MONTHLY-R2",native?new[]{"MASTER_STATE_ADMISSION_PENDING"}:new[]{"TYPED_OPERATOR_FIXTURE_NONPOSTING"},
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
        var result=new H5056HeatingDhwResult(new(dhw.Select(d=>d.PreBalance).ToArray(),[]),zones.AsReadOnly(),[])
            {HeatingPeriods=new(thermal.Select(z=>z.Period).ToArray(),[])};
        return new(heating,dhw,steam,result,native);
    }
}
