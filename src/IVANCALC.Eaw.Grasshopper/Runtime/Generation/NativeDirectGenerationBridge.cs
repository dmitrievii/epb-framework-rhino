using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using G = IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// R14: execute the EXISTING native Stage H generation algorithm (not a second
/// normative method) for a source-exact direct heating/DHW graph, then emit
/// generator-owned source receipts to the R13 first-law auditor.
/// Never disaggregate monthly energy, allocate shared fuel to a service,
/// synthesize storage states, or write to H5050. CHP, cooling, storage, and
/// unresolved availability or unmet duty are blockers, not approximations.
/// </summary>
public static class NativeDirectGenerationBridge
{
    public sealed record WeatherHour(int Hour, double DurationHours,
        double OutdoorTemperatureCelsius, double HeatingSinkCelsius,
        double DhwSinkCelsius, string IndependentClimateEvidence);
    public sealed record ClimateSource(int Year, ClimateBasis Climate,
        string FrozenTopologyEvidence, IReadOnlyList<WeatherHour> Hours);
    public sealed record Result(bool SourceDrivenGraphClosed,
        IReadOnlyDictionary<ClimateBasis,G.SourceYear> GeneratorSourceYears,
        G.Result? GraphAudit, IReadOnlyList<string> Blockers, string PostingStatus)
    {
        public bool H5050ProductionClosed => false;
    }
    private static void Require(bool condition, string code)
    {
        if (!condition) throw new InvalidOperationException("EN15316-STAGE72R14-"+code);
    }
    private static bool Near(double a,double b) => double.IsFinite(a) && double.IsFinite(b) &&
        Math.Abs(a-b) <= 1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    public static Result TryExecute(G.FrozenGraph graph, EawUniversalGenerationPlant plant,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans,
        IReadOnlyDictionary<ClimateBasis,ClimateSource> weather)
    {
        try { return Execute(graph,plant,plans,weather); }
        catch (InvalidOperationException ex) when (
            ex.Message.StartsWith("EN15316-",StringComparison.Ordinal) ||
            ex.Message.StartsWith("REPAIR5-",StringComparison.Ordinal) ||
            ex.Message.StartsWith("H5056-",StringComparison.Ordinal))
        {
            return new(false,new Dictionary<ClimateBasis,G.SourceYear>(),null,
                new[]{ex.Message},"HOLD: NATIVE_SOURCE_NOT_CLOSED; H5050_NOT_POSTED");
        }
    }

    public static Result Execute(G.FrozenGraph graph, EawUniversalGenerationPlant plant,
        IReadOnlyDictionary<ClimateBasis,P.Plan> plans,
        IReadOnlyDictionary<ClimateBasis,ClimateSource> weather)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(plant);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(weather);
        Require(graph.Nodes is {Count:>0} && graph.Edges is {Count:>0} &&
            !string.IsNullOrWhiteSpace(graph.TopologyEvidence),"FROZEN_GRAPH_REQUIRED");
        Require(graph.Nodes.All(n=>n is not null) && graph.Edges.All(e=>e is not null),"GRAPH_NULL_MEMBER");
        // A generator connected to a storage or a cooling/CHP generator must be
        // executed by its OWN source-specific storage/rejection/coproduct solver.
        Require(graph.Nodes.All(n=>n.Kind!=G.NodeKind.Storage) &&
            graph.Nodes.Where(n=>n.Kind==G.NodeKind.Circuit).All(n=>
                n.Service is P.Service.Heating or P.Service.Dhw),
            "UNSUPPORTED_STORAGE_COOLING_OR_INDIRECT_TOPOLOGY");
        var circuits=graph.Nodes.Where(n=>n.Kind==G.NodeKind.Circuit).ToArray();
        var generators=graph.Nodes.Where(n=>n.Kind==G.NodeKind.Generator).ToArray();
        Require(circuits.Length>0 && generators.Length>0 &&
            circuits.GroupBy(c=>c.Service).All(g=>g.Count()==1),
            "MULTIPLE_SAME_SERVICE_CIRCUITS_REQUIRE_SOURCE_EXACT_ROUTING");
        Require(plant.Generators is {Count:>0} &&
            plant.Generators.Select(g=>g.Id).ToHashSet(StringComparer.Ordinal)
                .SetEquals(generators.Select(g=>g.Id)) &&
            plant.Generators.Select(g=>g.Id).Distinct(StringComparer.Ordinal).Count()==generators.Length,
            "FROZEN_GENERATOR_IDS_DIFFER");
        Require(graph.Edges.All(e=>graph.Nodes.Any(n=>n.Id==e.FromId && n.Kind==G.NodeKind.Generator) &&
                graph.Nodes.Any(n=>n.Id==e.ToId && n.Kind==G.NodeKind.Circuit)),
            "UNSUPPORTED_STORAGE_COOLING_OR_INDIRECT_TOPOLOGY");
        Require(plant.Generators.All(g=>g.Kind is H5056GeneratorKind.Boiler or
                H5056GeneratorKind.CondensingBoiler or H5056GeneratorKind.DistrictHeating or
                H5056GeneratorKind.DirectElectric or H5056GeneratorKind.HeatPump or
                H5056GeneratorKind.BivalentHeatPump),
            "GENERATOR_PHYSICS_NOT_SUPPORTED_BY_STAGEH");
        // Complete all-to-service edges are required so all generated heat is
        // physically routable without distributing one generator's fuel.
        foreach(var g in generators)
        foreach(var c in circuits)
            Require(graph.Edges.Count(e=>e.FromId==g.Id && e.ToId==c.Id && e.Service==c.Service)==1,
                "DIRECT_EDGE_ROSTER_INCOMPLETE");
        Require(graph.Edges.Count==generators.Length*circuits.Length,
            "DUPLICATE_OR_NONCANONICAL_EDGE");
        Require(plans.Count==2 && weather.Count==2 &&
            plans.ContainsKey(ClimateBasis.Site) && plans.ContainsKey(ClimateBasis.Reference) &&
            weather.ContainsKey(ClimateBasis.Site) && weather.ContainsKey(ClimateBasis.Reference),
            "SITE_REFERENCE_REQUIRED");
        var resultYears=new Dictionary<ClimateBasis,G.SourceYear>();
        foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
        {
            var p=plans[climate]; var w=weather[climate];
            Require(p is not null && w is not null && p.Climate==climate && w.Climate==climate &&
                p.Year==w.Year && p.FrozenTopologyEvidence==graph.TopologyEvidence &&
                w.FrozenTopologyEvidence==graph.TopologyEvidence,
                "CLIMATE_OR_FROZEN_TOPOLOGY_MISMATCH");
            int count=DateTime.IsLeapYear(p!.Year)?8784:8760;
            Require(w!.Hours is {Count:>0} && w.Hours.Count==count &&
                p.Circuits is {Count:>0} && p.Circuits.Count==count*circuits.Length,
                "INCOMPLETE_SOURCE_YEAR");
            Require(p.Circuits.All(x=>x is not null &&
                    x.HourIndex>=0 && x.HourIndex<count &&
                    circuits.Any(c=>c.Id==x.CircuitId && c.Service==x.Service) &&
                    double.IsFinite(x.SourceThermalKwh) && x.SourceThermalKwh>=0 &&
                    !string.IsNullOrWhiteSpace(x.SourceEvidence)) &&
                p.Circuits.Select(x=>(x.HourIndex,x.CircuitId)).Distinct().Count()==p.Circuits.Count,
                "INDEPENDENT_CIRCUIT_HOURS_INVALID");
            var byCircuit=p.Circuits.ToDictionary(x=>(x.HourIndex,x.CircuitId));
            var transfers=new List<G.HourlyTransfer>(count*graph.Edges.Count);
            var generation=new List<G.GeneratorHour>(count*generators.Length);
            EawHourlyGenerationState? state=null;
            for(int h=0;h<count;h++)
            {
                var conditions=w.Hours[h];
                Require(conditions.Hour==h && Near(conditions.DurationHours,1) &&
                    double.IsFinite(conditions.OutdoorTemperatureCelsius) &&
                    double.IsFinite(conditions.HeatingSinkCelsius) &&
                    double.IsFinite(conditions.DhwSinkCelsius) &&
                    !string.IsNullOrWhiteSpace(conditions.IndependentClimateEvidence),
                    "HOURLY_WEATHER_UNPROVEN_OR_INVALID");
                double heat=circuits.Where(c=>c.Service==P.Service.Heating)
                    .Sum(c=>byCircuit[(h,c.Id)].SourceThermalKwh);
                double dhw=circuits.Where(c=>c.Service==P.Service.Dhw)
                    .Sum(c=>byCircuit[(h,c.Id)].SourceThermalKwh);
                var output=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(plant,
                    new EawHourlyGenerationRequest(1,conditions.OutdoorTemperatureCelsius,
                        heat,conditions.HeatingSinkCelsius,dhw,conditions.DhwSinkCelsius),state);
                state=output.NextState;
                Require(Near(output.UnmetHeatingKilowattHours,0) &&
                    Near(output.UnmetDhwKilowattHours,0),"UNMET_NATIVE_GENERATOR_DEMAND");
                foreach(var row in output.ByGenerator)
                {
                    var supplied=row.HeatingHeatKilowattHours+row.DhwHeatKilowattHours;
                    Require(Near(row.CarrierInputKilowattHours+row.EnvironmentalHeatKilowattHours,
                        supplied+row.InputOrConversionLossKilowattHours),
                        "NATIVE_GENERATOR_FIRST_LAW");
                    generation.Add(new(h,row.GeneratorId,row.CarrierInputKilowattHours,
                        row.EnvironmentalHeatKilowattHours,supplied,
                        row.InputOrConversionLossKilowattHours,0,
                        "NATIVE:STAGEH_HOURLY_GENERATION:"+row.GeneratorId));
                    foreach(var edge in graph.Edges.Where(e=>e.FromId==row.GeneratorId))
                    {
                        var energy=edge.Service==P.Service.Heating ? row.HeatingHeatKilowattHours :
                            row.DhwHeatKilowattHours;
                        transfers.Add(new(h,edge.Id,energy,
                            "NATIVE:STAGEH_HOURLY_GENERATION:"+row.GeneratorId));
                    }
                }
            }
            resultYears.Add(climate,new G.SourceYear(p.Year,climate,graph.TopologyEvidence,
                transfers,generation,Array.Empty<G.StorageHour>()));
        }
        // Cross-check against independent circuit plans, not a generated plan.
        var audit=G.Audit(graph,resultYears,plans);
        Require(audit.PhysicalGraphClosed,"NATIVE_GRAPH_AUDIT_FAILED");
        return new(true,resultYears,audit,Array.Empty<string>(),
            "NATIVE_SOURCE_DISPATCH_AND_R13_FIRST_LAW_PASS; NATIONAL_H5050_POSTING_HOLD");
    }
}
