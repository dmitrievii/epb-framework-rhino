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
}
