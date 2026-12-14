using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>
/// R13 source-verified shared generator/storage graph. Non-posting first-law gate,
/// not a fabricated hourly dispatch. No service allocation of generator fuel;
/// source-specific hourly generator records belong to the physical generator.
/// Cooling-generation/storage physics and unresolved cycles remain HOLD.
/// </summary>
public static class NativeHvacGraph
{
    public enum NodeKind { Generator, Storage, Circuit }
    public sealed record Node(string Id, NodeKind Kind, string FrozenEvidence,
        P.Service? Service = null, double? StorageCapacityKwh = null);
    public sealed record Edge(string Id, string FromId, string ToId,
        P.Service? Service = null);
    public sealed record FrozenGraph(string TopologyEvidence,
        IReadOnlyList<Node> Nodes, IReadOnlyList<Edge> Edges)
    {
        /// <summary>Explicit physical common heating header, with one supply temperature per hour.
        /// Used only by the R15 source-driven shared tank bridge; not a hydraulic proof or H5050 authority.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? CommonHeatingHeaderEvidence {get;init;}
    }
    public sealed record HourlyTransfer(int Hour, string EdgeId, double ThermalKwh,
        string SourceEvidence);
    /// <summary>All values kWh. Carrier input + environmental input = accepted thermal
    /// output + generation losses + electrical coproduct. A positive ambient input
    /// can represent heat pump extraction. This is NOT a cooling chiller model.</summary>
    public sealed record GeneratorHour(int Hour, string GeneratorId,
        double CarrierInputKwh, double EnvironmentalInputKwh,
        double ThermalOutputKwh, double LossKwh, double ElectricalCoproductKwh,
        string IndependentSourceEvidence);
    /// <summary>Actual tank state at end of hour, not an inferred service share.
    /// StartOfYearKwh must be independently fixed for each climate.</summary>
    public sealed record StorageHour(int Hour, string StorageId,
        double StartKwh, double EndKwh, double LossKwh,
        string IndependentSourceEvidence);
    public sealed record SourceYear(int Year, ClimateBasis Climate, string TopologyEvidence,
        IReadOnlyList<HourlyTransfer> Transfers,
        IReadOnlyList<GeneratorHour> Generators,
        IReadOnlyList<StorageHour> Storages);
    public sealed record Result(bool PhysicalGraphClosed, IReadOnlyList<string> Blockers,
        IReadOnlyDictionary<ClimateBasis,double> GeneratedThermalKwh,
        IReadOnlyDictionary<ClimateBasis,double> TankLossKwh,
        string PostingStatus)
    {
        public bool H5050ProductionClosed => false;
    }
    private static void Require(bool condition, string code)
    {
        if(!condition)throw new InvalidOperationException("EN15316-STAGE72R13-"+code);
    }
    private static bool Near(double a,double b) => double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));
    private static void Nonnegative(params double[] xs) => Require(xs.All(x=>double.IsFinite(x)&&x>=0),
        "NONFINITE_OR_NEGATIVE_ENERGY");

    /// <summary>Requires two independently solved source years and two matching
    /// physical circuit plans. Never creates energy from national monthly results.</summary>
    public static Result Audit(FrozenGraph graph,
        IReadOnlyDictionary<ClimateBasis,SourceYear> years,
        IReadOnlyDictionary<ClimateBasis,P.Plan> circuitPlans)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(years);
        ArgumentNullException.ThrowIfNull(circuitPlans);
        Require(!string.IsNullOrWhiteSpace(graph.TopologyEvidence) && graph.Nodes is {Count:>0} &&
            graph.Edges is {Count:>0},"FROZEN_GRAPH_MISSING");
        Require(graph.Nodes.All(n=>n is not null && !string.IsNullOrWhiteSpace(n.Id) &&
            !string.IsNullOrWhiteSpace(n.FrozenEvidence) && Enum.IsDefined(n.Kind)) &&
            graph.Nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count()==graph.Nodes.Count,
            "DUPLICATE_OR_UNPROVEN_NODE");
        var nodes=graph.Nodes.ToDictionary(n=>n.Id,StringComparer.Ordinal);
        Require(graph.Edges.All(e=>e is not null && !string.IsNullOrWhiteSpace(e.Id) &&
            nodes.ContainsKey(e.FromId) && nodes.ContainsKey(e.ToId) && e.FromId!=e.ToId) &&
            graph.Edges.Select(e=>e.Id).Distinct(StringComparer.Ordinal).Count()==graph.Edges.Count,
            "EDGE_IDENTITY_OR_ENDPOINT_INVALID");
        foreach(var n in graph.Nodes)
        {
            if(n.Kind==NodeKind.Circuit) Require(n.Service.HasValue && !n.StorageCapacityKwh.HasValue,
                "CIRCUIT_SERVICE_REQUIRED");
            // A chilled network needs distinct heat rejection/electricity/ambient
            // equations and cannot be represented as hot-generator output.
            else Require(!n.Service.HasValue,"UNSUPPORTED_SOURCE_SERVICE_ALLOCATION");
            Require(n.Service!=P.Service.Cooling,"COOLING_SOURCE_PHYSICS_NOT_ADMITTED");
            if(n.Kind==NodeKind.Storage)Require(n.StorageCapacityKwh is >0 &&
                double.IsFinite(n.StorageCapacityKwh.Value),"STORAGE_CAPACITY_INVALID");
            else Require(!n.StorageCapacityKwh.HasValue,"NONSTORAGE_CAPACITY");
            Require(graph.Edges.Any(e=>e.FromId==n.Id || e.ToId==n.Id),"ORPHAN_DEVICE");
        }
        foreach(var e in graph.Edges)
        {
            var from=nodes[e.FromId]; var to=nodes[e.ToId];
            Require(from.Kind==NodeKind.Generator && (to.Kind==NodeKind.Storage||to.Kind==NodeKind.Circuit) ||
                from.Kind==NodeKind.Storage && to.Kind==NodeKind.Circuit,"UNSUPPORTED_NETWORK_EDGE");
            Require(to.Kind==NodeKind.Circuit ? e.Service==to.Service : e.Service is null,
                "EDGE_SERVICE_MISMATCH");
        }
        Require(years.Count==2 && circuitPlans.Count==2 &&
            years.ContainsKey(ClimateBasis.Site) && years.ContainsKey(ClimateBasis.Reference) &&
            circuitPlans.ContainsKey(ClimateBasis.Site) && circuitPlans.ContainsKey(ClimateBasis.Reference),
            "SITE_REFERENCE_REQUIRED");
        var totals=new Dictionary<ClimateBasis,double>();
        var losses=new Dictionary<ClimateBasis,double>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var y=years[climate] ?? throw new InvalidOperationException("EN15316-STAGE72R13-SOURCE_YEAR_NULL");
            var plan=circuitPlans[climate] ?? throw new InvalidOperationException("EN15316-STAGE72R13-PLAN_NULL");
            Require(y.Climate==climate && plan.Climate==climate &&
                y.Year==plan.Year && y.TopologyEvidence==graph.TopologyEvidence &&
                plan.FrozenTopologyEvidence==graph.TopologyEvidence,"SOURCE_YEAR_TOPOLOGY_MISMATCH");
            int hours=DateTime.IsLeapYear(y.Year)?8784:8760;
            var transferHours=y.Transfers ?? throw new InvalidOperationException("EN15316-STAGE72R13-TRANSFER_HOURS_MISSING");
            var generatorHours=y.Generators ?? throw new InvalidOperationException("EN15316-STAGE72R13-GENERATOR_HOURS_MISSING");
            var storageHours=y.Storages ?? throw new InvalidOperationException("EN15316-STAGE72R13-STORAGE_HOURS_MISSING");
            var planHours=plan.Circuits ?? throw new InvalidOperationException("EN15316-STAGE72R13-CIRCUIT_HOURS_MISSING");
            // Roster and time-index uniqueness must be checked before ToDictionary
            // so a malformed source produces a normative HOLD, not a runtime error.
            Require(transferHours.All(r=>r is not null && r.Hour>=0 && r.Hour<hours &&
                    graph.Edges.Any(e=>e.Id==r.EdgeId)) &&
                transferHours.Select(r=>(r.Hour,r.EdgeId)).Distinct().Count()==transferHours.Count &&
                generatorHours.All(r=>r is not null && r.Hour>=0 && r.Hour<hours &&
                    nodes.TryGetValue(r.GeneratorId,out var gn) && gn.Kind==NodeKind.Generator) &&
                generatorHours.Select(r=>(r.Hour,r.GeneratorId)).Distinct().Count()==generatorHours.Count &&
                storageHours.All(r=>r is not null && r.Hour>=0 && r.Hour<hours &&
                    nodes.TryGetValue(r.StorageId,out var sn) && sn.Kind==NodeKind.Storage) &&
                storageHours.Select(r=>(r.Hour,r.StorageId)).Distinct().Count()==storageHours.Count &&
                planHours.Select(r=>(r.HourIndex,r.CircuitId)).Distinct().Count()==planHours.Count,
                "DUPLICATE_OR_UNOWNED_SOURCE_HOUR");
            Require(transferHours.Count==hours*graph.Edges.Count &&
                generatorHours.Count==hours*nodes.Values.Count(n=>n.Kind==NodeKind.Generator) &&
                storageHours.Count==hours*nodes.Values.Count(n=>n.Kind==NodeKind.Storage),
                "INCOMPLETE_HOURLY_SOURCE");
            Require(transferHours.All(r=>r is not null && r.Hour>=0 && r.Hour<hours &&
                !string.IsNullOrWhiteSpace(r.SourceEvidence) && double.IsFinite(r.ThermalKwh) &&
                r.ThermalKwh>=0 && graph.Edges.Any(e=>e.Id==r.EdgeId)),
                "UNSUPPORTED_OR_INVALID_TRANSFER");
            var transfers=transferHours.ToDictionary(r=>(r.Hour,r.EdgeId));
            Require(transfers.Count==transferHours.Count,"DUPLICATE_TRANSFER_HOUR");
            var generators=generatorHours.ToDictionary(r=>(r.Hour,r.GeneratorId));
            Require(generators.Count==generatorHours.Count,"DUPLICATE_GENERATOR_HOUR");
            var storages=storageHours.ToDictionary(r=>(r.Hour,r.StorageId));
            Require(storages.Count==storageHours.Count,"DUPLICATE_STORAGE_HOUR");
            var circuitRows=planHours.ToDictionary(r=>(r.HourIndex,r.CircuitId));
            Require(circuitRows.Count==planHours.Count &&
                circuitRows.Count==hours*nodes.Values.Count(n=>n.Kind==NodeKind.Circuit),
                "CIRCUIT_SOURCE_HOURS_INCOMPLETE");
            Require(planHours.All(r=>r.HourIndex>=0 && r.HourIndex<hours &&
                nodes.TryGetValue(r.CircuitId,out var c) && c.Kind==NodeKind.Circuit &&
                c.Service==r.Service),"CIRCUIT_PLAN_GRAPH_MISMATCH");
            double generated=0, lost=0;
            foreach(var node in nodes.Values)
            for(int h=0;h<hours;h++)
            {
                double input=graph.Edges.Where(e=>e.ToId==node.Id).Sum(e=>transfers[(h,e.Id)].ThermalKwh);
                double output=graph.Edges.Where(e=>e.FromId==node.Id).Sum(e=>transfers[(h,e.Id)].ThermalKwh);
                if(node.Kind==NodeKind.Generator)
                {
                    generators.TryGetValue((h,node.Id),out var generator);
                    Require(input==0 && generator is not null &&
                        !string.IsNullOrWhiteSpace(generator.IndependentSourceEvidence),
                        "GENERATOR_SOURCE_MISSING");
                    Nonnegative(generator!.CarrierInputKwh,generator.EnvironmentalInputKwh,
                        generator.ThermalOutputKwh,generator.LossKwh,generator.ElectricalCoproductKwh);
                    Require(Near(generator.CarrierInputKwh+generator.EnvironmentalInputKwh,
                        generator.ThermalOutputKwh+generator.LossKwh+generator.ElectricalCoproductKwh) &&
                        Near(generator.ThermalOutputKwh,output),"GENERATOR_FIRST_LAW_OR_DISPATCH");
                    generated+=output;
                }
                else if(node.Kind==NodeKind.Storage)
                {
                    storages.TryGetValue((h,node.Id),out var storage);
                    Require(storage is not null &&
                        !string.IsNullOrWhiteSpace(storage.IndependentSourceEvidence),"STORAGE_SOURCE_MISSING");
                    Nonnegative(storage!.StartKwh,storage.EndKwh,storage.LossKwh);
                    Require(storage.StartKwh<=node.StorageCapacityKwh!.Value+1e-7 &&
                        storage.EndKwh<=node.StorageCapacityKwh.Value+1e-7 &&
                        Near(storage.StartKwh+input,storage.EndKwh+output+storage.LossKwh),
                        "STORAGE_FIRST_LAW_OR_CAPACITY");
                    if(h>0)Require(Near(storages[(h-1,node.Id)].EndKwh,storage.StartKwh),
                        "STORAGE_STATE_DISCONTINUITY");
                    lost+=storage.LossKwh;
                }
                else
                {
                    circuitRows.TryGetValue((h,node.Id),out var circuit);
                    Require(output==0 && circuit is not null &&
                        Near(input,circuit!.SourceThermalKwh),"CIRCUIT_SOURCE_DISPATCH_MISMATCH");
                }
            }
            totals.Add(climate,generated);losses.Add(climate,lost);
        }
        // This graph is independently audited, NOT a secondary EN15316/H505x
        // executable method and never a source of extra H5050 postings.
        return new(true,Array.Empty<string>(),totals,losses,
            "PHYSICAL_GENERATOR_STORAGE_GRAPH_AUDITED; NATIONAL_H5050_POSTING_HOLD");
    }

    public static Result TryAudit(FrozenGraph? graph,
        IReadOnlyDictionary<ClimateBasis,SourceYear>? years,
        IReadOnlyDictionary<ClimateBasis,P.Plan>? circuitPlans)
    {
        try
        {
            if(graph is null || years is null || circuitPlans is null)
                return new(false,new[]{"FROZEN_GRAPH_OR_SOURCE_YEAR_MISSING"},
                    new Dictionary<ClimateBasis,double>(),new Dictionary<ClimateBasis,double>(),"HOLD");
            return Audit(graph,years,circuitPlans);
        }
        catch(InvalidOperationException ex) when(ex.Message.StartsWith("EN15316-STAGE72R13-",StringComparison.Ordinal))
        {
            return new(false,new[]{ex.Message},new Dictionary<ClimateBasis,double>(),
                new Dictionary<ClimateBasis,double>(),"HOLD");
        }
    }
}
