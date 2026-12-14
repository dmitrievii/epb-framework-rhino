using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using G = IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;
using W = IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// R15 source-native shared-storage adapter: executes the existing Stage H / Repair9
/// single-tank or tank-in-tank physical runtime exactly once per hour and maps the
/// resulting DEVICE-OWNED source receipts to R13. This is a research physical gate,
/// NOT a new EN 15316-5 Method A/B engine or a national H5050 posting method.
/// No synthetic DHW draw, split generator fuel, cooling/CHP, parallel tank, bypass,
/// negative loss reclassification, or inferred monthly-to-hourly energy is allowed.
/// </summary>
public static class NativeSharedStorageDispatchBridge
{
    public sealed record DrawHour(int Hour, double PotableDrawLitres,
        double ColdInletCelsius, double RequiredOutletCelsius, string IndependentEvidence);
    public sealed record DrawYear(int Year, ClimateBasis Climate,
        string FrozenTopologyEvidence, IReadOnlyList<DrawHour> Hours);
    public sealed record Result(bool SourceDrivenGraphClosed,
        IReadOnlyDictionary<ClimateBasis,G.SourceYear> SourceYears,
        G.Result? GraphAudit, IReadOnlyList<string> Blockers, string PostingStatus)
    {
        public bool H5050ProductionClosed => false;
    }
    private static void Require([DoesNotReturnIf(false)] bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException("EN15316-STAGE72R15-"+reason);
    }
    private static bool Near(double a, double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static double StoredKwh(EawResolvedHourlyStorage definition,
        double outer, double? potable, double reference)
    {
        return definition.Physical.CapacityKwhPerKelvin*(outer-reference) +
            (potable.HasValue ? definition.TankInTank!.CapacityKwhPerKelvin*(potable.Value-reference) : 0);
    }

    public static Result TryExecute(G.FrozenGraph graph,EawUniversalGenerationPlant plant,
        EawResolvedHourlyStorage storage,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans,
        IReadOnlyDictionary<ClimateBasis,W.ClimateSource> weather,
        IReadOnlyDictionary<ClimateBasis,DrawYear>? potableDraws,
        double thermalEnergyReferenceCelsius)
    {
        try { return Execute(graph,plant,storage,plans,weather,potableDraws,thermalEnergyReferenceCelsius); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return new(false,new Dictionary<ClimateBasis,G.SourceYear>(),null,
                new[]{ex.Message},"HOLD: STORAGE_SOURCE_NOT_CLOSED; H5050_NOT_POSTED");
        }
    }

    public static Result Execute(G.FrozenGraph graph,EawUniversalGenerationPlant plant,
        EawResolvedHourlyStorage storage,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans,
        IReadOnlyDictionary<ClimateBasis,W.ClimateSource> weather,
        IReadOnlyDictionary<ClimateBasis,DrawYear>? potableDraws,
        double thermalEnergyReferenceCelsius)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(weather);
        storage.Validate();
        Require(double.IsFinite(thermalEnergyReferenceCelsius),"ENERGY_REFERENCE_REQUIRED");
        Require(graph.Nodes is {Count:>0} && graph.Edges is {Count:>0} &&
            !string.IsNullOrWhiteSpace(graph.TopologyEvidence) &&
            graph.Nodes.All(n=>n is not null) && graph.Edges.All(e=>e is not null),"FROZEN_GRAPH_REQUIRED");
        var tankNodes=graph.Nodes.Where(n=>n.Kind==G.NodeKind.Storage).ToArray();
        var generators=graph.Nodes.Where(n=>n.Kind==G.NodeKind.Generator).ToArray();
        var circuits=graph.Nodes.Where(n=>n.Kind==G.NodeKind.Circuit).ToArray();
        Require(tankNodes.Length==1 && generators.Length>0 && circuits.Length>0 &&
            graph.Nodes.Count==tankNodes.Length+generators.Length+circuits.Length &&
            graph.Nodes.All(n=>!string.IsNullOrWhiteSpace(n.Id) &&
                !string.IsNullOrWhiteSpace(n.FrozenEvidence)) &&
            graph.Edges.All(e=>!string.IsNullOrWhiteSpace(e.Id) &&
                !string.IsNullOrWhiteSpace(e.FromId) && !string.IsNullOrWhiteSpace(e.ToId)) &&
            graph.Nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count()==graph.Nodes.Count &&
            graph.Edges.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()==graph.Edges.Count &&
            circuits.Count(c=>c.Service==P.Service.Dhw)<=1 &&
            circuits.All(c=>c.Service is P.Service.Heating or P.Service.Dhw),
            "ONE_SHARED_TANK_HEATING_DHW_GRAPH_REQUIRED");
        // A single sensible inventory supplies one common heating temperature. Branches
        // must be independently sourced at the header; the bridge does not infer a
        // hydraulic split or different outlet temperatures from aggregated demand.
        var multiHeating=circuits.Count(c=>c.Service==P.Service.Heating)>1;
        Require(!multiHeating||!string.IsNullOrWhiteSpace(graph.CommonHeatingHeaderEvidence),"COMMON_HEATING_HEADER_AUTHORITY_REQUIRED");
        var tank=tankNodes[0];
        Require(!string.IsNullOrWhiteSpace(storage.PhysicalStorageId) &&
            tank.Id==storage.PhysicalStorageId &&
            tank.StorageCapacityKwh.HasValue && double.IsFinite(tank.StorageCapacityKwh.Value) &&
            tank.StorageCapacityKwh.Value>0,
            "FROZEN_STORAGE_ID_OR_CAPACITY_MISMATCH");
        Require(plant.Generators is {Count:>0} &&
            plant.Generators.All(x=>x is not null && !string.IsNullOrWhiteSpace(x.Id)) &&
            plant.Generators.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==generators.Length &&
            plant.Generators.Select(x=>x.Id).ToHashSet(StringComparer.Ordinal)
                .SetEquals(generators.Select(x=>x.Id)),"FROZEN_GENERATOR_IDS_DIFFER");
        Require(plant.Generators.All(g=>g.Kind is H5056GeneratorKind.Boiler or
            H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.DistrictHeating or
            H5056GeneratorKind.DirectElectric or H5056GeneratorKind.HeatPump or
            H5056GeneratorKind.BivalentHeatPump),"UNSUPPORTED_GENERATOR_SOURCE_PHYSICS");
        var isCombined=storage.TankInTank is not null;
        Require(isCombined || circuits.All(c=>c.Service==P.Service.Heating),
            "POTABLE_DHW_REQUIRES_TANK_IN_TANK");
        Require(isCombined == (storage.Topology==EawResolvedHourlyStorage.TankInTankDirect ||
                               storage.Topology==EawResolvedHourlyStorage.TankInTankIndirect),
            "STORAGE_TOPOLOGY_CONTRADICTION");
        // The R13 capacity is an absolute enthalpy range relative to the
        // explicitly declared reference, NOT just a tank volume or a free
        // number. In tank-in-tank mode the inner-tank maximum is bounded by
        // the outer maximum only under the additional conditions below.
        Require(thermalEnergyReferenceCelsius<=storage.Physical.MinimumTemperatureCelsius &&
            (!isCombined ||
                storage.TankInTank!.InitialTemperatureCelsius<=storage.Physical.MaximumTemperatureCelsius),
            "ENTHALPY_REFERENCE_OR_POTABLE_MAXIMUM_UNSUPPORTED");
        var physicalCapacity=(storage.Physical.CapacityKwhPerKelvin+
            (isCombined?storage.TankInTank!.CapacityKwhPerKelvin:0)) *
            (storage.Physical.MaximumTemperatureCelsius-thermalEnergyReferenceCelsius);
        Require(Near(tank.StorageCapacityKwh!.Value,physicalCapacity),
            "FROZEN_STORAGE_CAPACITY_NOT_PHYSICAL_ENTHALPY_RANGE");
        // No generator-to-circuit bypass, no tank-to-tank cycles or undocumented manifolds.
        Require(graph.Edges.Count==generators.Length+circuits.Length &&
            generators.All(g=>graph.Edges.Count(e=>e.FromId==g.Id && e.ToId==tank.Id &&
                e.Service is null)==1) &&
            circuits.All(c=>graph.Edges.Count(e=>e.FromId==tank.Id && e.ToId==c.Id &&
                e.Service==c.Service)==1) &&
            graph.Edges.All(e=>generators.Any(g=>g.Id==e.FromId && e.ToId==tank.Id) ||
                circuits.Any(c=>c.Id==e.ToId && e.FromId==tank.Id)),
            "SHARED_STORAGE_EDGE_ROSTER_INVALID");
        Require(plans.Count==2 && weather.Count==2 &&
            plans.ContainsKey(ClimateBasis.Site) && plans.ContainsKey(ClimateBasis.Reference) &&
            weather.ContainsKey(ClimateBasis.Site) && weather.ContainsKey(ClimateBasis.Reference),
            "SITE_REFERENCE_REQUIRED");
        Require(!isCombined || (potableDraws is {Count:2} &&
            potableDraws.ContainsKey(ClimateBasis.Site) &&
            potableDraws.ContainsKey(ClimateBasis.Reference)),
            "INDEPENDENT_POTABLE_DRAWS_REQUIRED");
        Require(isCombined || potableDraws is null || potableDraws.Count==0,
            "POTABLE_DRAW_ON_HEATING_ONLY_TANK");

        var sourceYears=new Dictionary<ClimateBasis,G.SourceYear>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var plan=plans[climate]; var conditions=weather[climate];
            Require(plan is not null && conditions is not null &&
                plan.Climate==climate && conditions.Climate==climate && plan.Year==conditions.Year &&
                plan.FrozenTopologyEvidence==graph.TopologyEvidence &&
                conditions.FrozenTopologyEvidence==graph.TopologyEvidence,
                "YEAR_OR_FROZEN_TOPOLOGY_MISMATCH");
            var n=DateTime.IsLeapYear(plan.Year)?8784:8760;
            Require(conditions.Hours is {Count:>0} && conditions.Hours.Count==n &&
                plan.Circuits is {Count:>0} && plan.Circuits.Count==n*circuits.Length &&
                plan.Circuits.All(r=>r is not null && r.HourIndex>=0 && r.HourIndex<n &&
                    circuits.Any(c=>c.Id==r.CircuitId && c.Service==r.Service) &&
                    double.IsFinite(r.SourceThermalKwh) && r.SourceThermalKwh>=0 &&
                    !string.IsNullOrWhiteSpace(r.SourceEvidence)) &&
                plan.Circuits.Select(r=>(r.HourIndex,r.CircuitId)).Distinct().Count()==plan.Circuits.Count,
                "INDEPENDENT_HOURLY_CIRCUIT_YEAR_REQUIRED");
            var byHour=plan.Circuits.ToDictionary(r=>(r.HourIndex,r.CircuitId));
            DrawYear? drawYear=isCombined?potableDraws![climate]:null;
            Require(!isCombined || (drawYear is not null && drawYear.Year==plan.Year &&
                drawYear.Climate==climate &&
                drawYear.FrozenTopologyEvidence==graph.TopologyEvidence &&
                drawYear.Hours is {Count:>0} && drawYear.Hours.Count==n),
                "POTABLE_DRAW_YEAR_INVALID");
            var transfers=new List<G.HourlyTransfer>(n*graph.Edges.Count);
            var generatorHours=new List<G.GeneratorHour>(n*generators.Length);
            var storageHours=new List<G.StorageHour>(n);
            var outerState=new PhysicalStorageRuntime.State(storage.InitialTemperatureCelsius);
            TankInTankRuntime.State? combinedState=isCombined ?
                new(storage.InitialTemperatureCelsius,storage.TankInTank!.InitialTemperatureCelsius):null;
            EawHourlyGenerationState? genState=null;
            for(var h=0;h<n;h++)
            {
                var w=conditions.Hours[h];
                Require(w is not null && w.Hour==h && Near(w.DurationHours,1) &&
                    double.IsFinite(w.OutdoorTemperatureCelsius) &&
                    double.IsFinite(w.HeatingSinkCelsius) &&
                    double.IsFinite(w.DhwSinkCelsius) &&
                    !string.IsNullOrWhiteSpace(w.IndependentClimateEvidence),
                    "INDEPENDENT_WEATHER_HOUR_MISSING");
                double Demand(P.Service service)=>circuits.Where(c=>c.Service==service)
                    .Sum(c=>byHour[(h,c.Id)].SourceThermalKwh);
                var heating=Demand(P.Service.Heating);
                var dhw=Demand(P.Service.Dhw);
                var previous=StoredKwh(storage,
                    isCombined?combinedState!.OuterCelsius:outerState.MeanWaterTemperatureCelsius,
                    isCombined?combinedState!.PotableCelsius:null,thermalEnergyReferenceCelsius);
                EawHourlyGenerationResult generated;
                double deliveredHeating,deliveredDhw,ambient,end;
                if(isCombined)
                {
                    var draw=drawYear!.Hours[h];
                    Require(draw is not null && draw.Hour==h &&
                        !string.IsNullOrWhiteSpace(draw.IndependentEvidence) &&
                        double.IsFinite(draw.PotableDrawLitres) && draw.PotableDrawLitres>=0 &&
                        double.IsFinite(draw.ColdInletCelsius) &&
                        double.IsFinite(draw.RequiredOutletCelsius) &&
                        draw.RequiredOutletCelsius>draw.ColdInletCelsius &&
                        draw.ColdInletCelsius>=thermalEnergyReferenceCelsius &&
                        draw.ColdInletCelsius<=storage.Physical.MaximumTemperatureCelsius,
                        "POTABLE_DRAW_SOURCE_MISSING_OR_INVALID");
                    var hour=TankInTankDispatchRuntime.Step(plant,storage,combinedState!,genState,
                        new TankInTankDispatchRuntime.DemandStep(1,w.OutdoorTemperatureCelsius,
                            heating,w.HeatingSinkCelsius,draw.PotableDrawLitres,
                            draw.ColdInletCelsius,draw.RequiredOutletCelsius));
                    generated=hour.Generator;
                    deliveredHeating=hour.Tank.DeliveredHeatingKwh;
                    deliveredDhw=hour.Tank.DhwDrawEnergyKwh;
                    ambient=hour.Tank.OuterAmbientExchangeKwh;
                    end=StoredKwh(storage,hour.Tank.EndState.OuterCelsius,
                        hour.Tank.EndState.PotableCelsius,thermalEnergyReferenceCelsius);
                    Require(Near(hour.Tank.UnmetHeatingKwh,0) &&
                        Near(hour.Tank.DhwUnmetRequiredEnergyKwh,0) &&
                        Near(hour.Tank.DhwLowGradeEnergyKwh,0) &&
                        Near(hour.Tank.RejectedGeneratorChargeKwh,0),
                        "UNMET_OR_LOW_GRADE_TANK_IN_TANK_SERVICE");
                    combinedState=hour.Tank.EndState;
                }
                else
                {
                    var hour=HourlyStorageProductionRuntime.Step(plant,storage,outerState,
                        genState,1,w.OutdoorTemperatureCelsius,heating,w.HeatingSinkCelsius);
                    generated=hour.Generator;
                    deliveredHeating=hour.Tank.DeliveredUsefulKilowattHours;
                    deliveredDhw=0;
                    ambient=hour.Tank.AmbientExchangeKilowattHours;
                    end=StoredKwh(storage,hour.Tank.EndState.MeanWaterTemperatureCelsius,
                        null,thermalEnergyReferenceCelsius);
                    Require(Near(hour.Tank.UnmetUsefulKilowattHours,0) &&
                        Near(hour.Tank.UnacceptedChargeKilowattHours,0),
                        "UNMET_OR_REJECTED_SINGLE_TANK_SERVICE");
                    outerState=hour.Tank.EndState;
                }
                genState=generated.NextState;
                Require(Near(heating,deliveredHeating) && Near(dhw,deliveredDhw),
                    "SOURCE_CIRCUIT_DEMAND_DIFFERS_FROM_STORAGE_DISCHARGE");
                // R13 presently models nonnegative ambient losses only. Warmer
                // ambient gains need a signed environment edge, not a clipped loss.
                Require(ambient>=0 && previous>=0 && end>=0 &&
                    previous<=tank.StorageCapacityKwh!.Value+1e-7 &&
                    end<=tank.StorageCapacityKwh.Value+1e-7,
                    "STORAGE_AMBIENT_GAIN_OR_ENTHALPY_CAPACITY_UNSUPPORTED");
                var supplied=0.0;
                Require(generated.ByGenerator.Count==generators.Length &&
                    generated.ByGenerator.Select(r=>r.GeneratorId).ToHashSet(StringComparer.Ordinal)
                        .SetEquals(generators.Select(g=>g.Id)),
                    "GENERATOR_OUTPUT_IDENTITY_MISMATCH");
                foreach(var r in generated.ByGenerator)
                {
                    var heat=r.HeatingHeatKilowattHours+r.DhwHeatKilowattHours;
                    supplied+=heat;
                    Require(Near(r.CarrierInputKilowattHours+r.EnvironmentalHeatKilowattHours,
                        heat+r.InputOrConversionLossKilowattHours),"NATIVE_GENERATOR_FIRST_LAW");
                    generatorHours.Add(new(h,r.GeneratorId,r.CarrierInputKilowattHours,
                        r.EnvironmentalHeatKilowattHours,heat,r.InputOrConversionLossKilowattHours,
                        0,"NATIVE:STAGEH_GENERATION_SHARED_STORAGE:"+r.GeneratorId));
                    var e=graph.Edges.Single(e=>e.FromId==r.GeneratorId);
                    transfers.Add(new(h,e.Id,heat,"NATIVE:STAGEH_CHARGE:"+r.GeneratorId));
                }
                Require(Near(previous+supplied,end+deliveredHeating+deliveredDhw+ambient),
                    "GENERATOR_STORAGE_SERVICE_FIRST_LAW");
                storageHours.Add(new(h,tank.Id,previous,end,ambient,
                    "NATIVE:STAGEH_STORAGE:"+tank.Id));
                foreach(var c in circuits)
                {
                    var e=graph.Edges.Single(e=>e.FromId==tank.Id && e.ToId==c.Id);
                    // The preceding full-demand and tank first-law checks are mandatory:
                    // allocate only the independently declared branch duty when ALL branches
                    // are served. Never copy the total tank discharge to each circuit.
                    var q=c.Service==P.Service.Heating?(multiHeating?byHour[(h,c.Id)].SourceThermalKwh:deliveredHeating):deliveredDhw;
                    transfers.Add(new(h,e.Id,q,"NATIVE:STAGEH_STORAGE_DISCHARGE:"+c.Id+
                        (multiHeating&&c.Service==P.Service.Heating?"; REF14B6 common header, independently declared branch demand; "+graph.CommonHeatingHeaderEvidence:"")));
                }
            }
            sourceYears.Add(climate,new G.SourceYear(plan.Year,climate,graph.TopologyEvidence,
                transfers,generatorHours,storageHours));
        }
        var audit=G.Audit(graph,sourceYears,plans);
        Require(audit.PhysicalGraphClosed,"SHARED_STORAGE_GRAPH_AUDIT_FAILED");
        return new(true,sourceYears,audit,Array.Empty<string>(),
            "SOURCE_NATIVE_GENERATOR_AND_STORAGE_FIRST_LAW_PASS; H5050_NOT_POSTED; " +
            "NO_FULL_ISO52016_ITERATION_OR_NORMATIVE_EN15316_5_CERTIFICATION"+
            (multiHeating?"; REF14B6_COMMON_HEATING_HEADER_BRANCH_ALLOCATION":""));
    }
}
