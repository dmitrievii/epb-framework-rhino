using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Orchestration;
using G = IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Stage J.5: source-only connection of the ACTUAL Stage J.2 AHU useful heating
/// to an existing, independently dispatched R13/R14 H5056 generator circuit.
/// It never produces H5050 fuel or a second useful-energy calculation.
/// A shared generator/storage or H5058 cooling/humidifier dispatch cannot be
/// inferred from national monthly totals and remains an explicit HOLD.
/// </summary>
public static class AhuGeneratorCoupling
{
    /// <summary>Frozen Zone Manager exclusive direct circuit identity. Do not
    /// derive it from AHU name, service category, zone area or energy share.</summary>
    public sealed record HeatingCircuitBinding(string AhuId,string HeatingCircuitId,
        string GeneratorId,string FrozenSource);
    public sealed record Result(int ValidatedHours,double UsefulHeatingKwh,
        double CoolingAwaitingH5058Kwh,double SteamAwaitingH5056Kwh,
        double CondensateKg,string Status);

    private static void Need(bool condition,string reason)
    {if(!condition)throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: "+reason);}
    private static bool Near(double a,double b)=>double.IsFinite(a)&&double.IsFinite(b)&&
        Math.Abs(a-b)<=1e-7*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b)));

    /// <summary>Use the existing generator dispatch as the AHU heating-coil
    /// boundary BEFORE ISO 52016 executes. This replaces a second author-supplied
    /// heating-coil kWh input; it does NOT calculate carrier input or heat generation.
    /// A previously nonzero independently supplied coil value must agree exactly.</summary>
    public static IReadOnlyDictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>>
        BindExistingH5056HeatingHours(
            IReadOnlyDictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>> source,
            IReadOnlyList<HeatingCircuitBinding> frozen,
            G.FrozenGraph graph,G.SourceYear nativeYear,
            string climate,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(source);
        Need(source.Count>0 && frozen.Count==source.Count &&
            source.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(frozen.Select(x=>x.AhuId)),
            "AHU/Zone Manager service roster incomplete");
        var provisional=new List<En16798Part51ClosedLoop.ThermalOperation>();
        var byEdge=nativeYear.Transfers.ToDictionary(x=>(x.Hour,x.EdgeId));
        var mapped=new Dictionary<string,IReadOnlyList<En16798Part51ClosedLoop.HourSource>>(StringComparer.Ordinal);
        foreach(var b in frozen)
        {
            var edge=graph.Edges.SingleOrDefault(e=>e.FromId==b.GeneratorId &&
                e.ToId==b.HeatingCircuitId && e.Service==P.Service.Heating);
            Need(edge is not null,"existing generator lacks direct heating connection");
            var hours=source[b.AhuId];
            Need(hours.Count==annualHours,"AHU source hour count incomplete");
            var updated=new En16798Part51ClosedLoop.HourSource[annualHours];
            for(int h=0;h<annualHours;h++)
            {
                var input=hours[h];
                Need(input is not null && input.Hour==h && input.Scenario==climate &&
                    byEdge.TryGetValue((h,edge!.Id),out var transfer),
                    "existing generator or AHU source hour missing: "+b.AhuId+"/"+h);
                var output=byEdge[(h,edge!.Id)].ThermalKwh;
                Need(double.IsFinite(output) && output>=0 &&
                    (input!.HeatingCoilKwh<=1e-10 || Near(input.HeatingCoilKwh,output)),
                    "competing AHU heating input disagrees with native generator");
                updated[h]=input! with {HeatingCoilKwh=output};
                provisional.Add(new(b.AhuId,climate,h,output,0,0,0,0,0,0,0,0,
                    "MODEL:EXISTING_H5056_GENERATOR:"+b.GeneratorId));
            }
            mapped.Add(b.AhuId,updated);
        }
        ReconcileHeating(provisional,frozen,graph,nativeYear,climate,annualHours);
        return mapped;
    }

    /// <summary>Verify one exact heating circuit per AHU against existing
    /// generator-owned R13 hourly transfer. This IS NOT dispatch and never
    /// changes its carrier, fuel, losses or auxiliary energy.</summary>
    public static Result ReconcileHeating(
        IReadOnlyList<En16798Part51ClosedLoop.ThermalOperation> executed,
        IReadOnlyList<HeatingCircuitBinding> frozen,
        G.FrozenGraph graph,G.SourceYear existingGeneration,
        string climate,int annualHours)
    {
        ArgumentNullException.ThrowIfNull(executed);
        ArgumentNullException.ThrowIfNull(frozen);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(existingGeneration);
        Need(annualHours is 8760 or 8784,"the ISO annual axis is required");
        Need(DateTime.IsLeapYear(existingGeneration.Year)==(annualHours==8784),
            "generator year leap status differs from ISO annual axis");
        Need(climate is "SITE" or "REFERENCE","unknown AHU climate");
        Need(existingGeneration.Climate.ToString().Equals(climate=="SITE"?"Site":"Reference",StringComparison.Ordinal),
            "R13 generator climate differs from ISO source climate");
        Need(graph.TopologyEvidence==existingGeneration.TopologyEvidence &&
             !string.IsNullOrWhiteSpace(graph.TopologyEvidence),"generator topology not identical");
        Need(executed.Count>0 && executed.Count%annualHours==0 &&
             executed.All(x=>x.Scenario==climate && x.YearHour>=0 && x.YearHour<annualHours &&
                x.HeatingUsefulKwh>=0 && x.CoolingUsefulKwh>=0 &&
                x.SteamHumidificationUsefulKwh>=0 && x.CoolingCondensateKg>=0 &&
                double.IsFinite(x.HeatingUsefulKwh) && double.IsFinite(x.CoolingUsefulKwh) &&
                double.IsFinite(x.SteamHumidificationUsefulKwh) && double.IsFinite(x.CoolingCondensateKg)),
             "incomplete/nonphysical AHU source hours");
        var roster=executed.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).ToArray();
        Need(roster.Length>0 && executed.Count==roster.Length*annualHours &&
             executed.Select(x=>(x.AhuId,x.YearHour)).Distinct().Count()==executed.Count,
             "AHU source year missing/duplicate hour");
        Need(frozen.Count==roster.Length &&
             frozen.Select(x=>x.AhuId).Distinct(StringComparer.Ordinal).Count()==frozen.Count &&
             frozen.Select(x=>x.HeatingCircuitId).Distinct(StringComparer.Ordinal).Count()==frozen.Count &&
             frozen.Select(x=>x.GeneratorId).Distinct(StringComparer.Ordinal).Count()==frozen.Count &&
             frozen.Select(x=>x.AhuId).ToHashSet(StringComparer.Ordinal).SetEquals(roster) &&
             frozen.All(x=>!string.IsNullOrWhiteSpace(x.HeatingCircuitId) &&
                !string.IsNullOrWhiteSpace(x.GeneratorId) &&
                x.FrozenSource.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal)),
             "a distinct frozen generator/circuit identity is required for every AHU");
        var nodes=graph.Nodes.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var edges=new Dictionary<string,G.Edge>(StringComparer.Ordinal);
        foreach(var b in frozen)
        {
            Need(nodes.TryGetValue(b.GeneratorId,out var generator) && generator.Kind==G.NodeKind.Generator &&
                 nodes.TryGetValue(b.HeatingCircuitId,out var circuit) &&
                 circuit.Kind==G.NodeKind.Circuit && circuit.Service==P.Service.Heating,
                 "frozen H5056 heating generator/circuit not in graph: "+b.AhuId);
            var direct=graph.Edges.Where(e=>e.FromId==b.GeneratorId &&
                 e.ToId==b.HeatingCircuitId && e.Service==P.Service.Heating).ToArray();
            Need(direct.Length==1 && graph.Edges.Count(e=>e.ToId==b.HeatingCircuitId)==1 &&
                 graph.Edges.Count(e=>e.FromId==b.GeneratorId)==1 &&
                 edges.TryAdd(b.AhuId,direct[0]),
                 "exclusive direct AHU heating circuit not proven (shared plant/storage requires separate allocation)");
        }
        var transfers=existingGeneration.Transfers ?? throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: missing source transfers");
        var generators=existingGeneration.Generators ?? throw new InvalidOperationException("STAGEJ5-AHU-GENERATOR-HOLD: missing generator hours");
        Need(transfers.Select(x=>(x.Hour,x.EdgeId)).Distinct().Count()==transfers.Count &&
             generators.Select(x=>(x.Hour,x.GeneratorId)).Distinct().Count()==generators.Count,
             "duplicate native generator source hour");
        var byTransfer=transfers.ToDictionary(x=>(x.Hour,x.EdgeId));
        var byGenerator=generators.ToDictionary(x=>(x.Hour,x.GeneratorId));
        var byOperation=executed.ToDictionary(x=>(x.AhuId,x.YearHour));
        double accepted=0,cooling=0,steam=0,condensate=0;
        foreach(var b in frozen)
        for(int hour=0;hour<annualHours;hour++)
        {
            var op=byOperation[(b.AhuId,hour)];
            byTransfer.TryGetValue((hour,edges[b.AhuId].Id),out var delivered);
            byGenerator.TryGetValue((hour,b.GeneratorId),out var generation);
            Need(delivered is not null && generation is not null,
                 "existing generator has no independent executed receipt: "+b.AhuId+"/"+hour);
            Need(delivered!.SourceEvidence is { Length:>0 } &&
                 generation!.IndependentSourceEvidence is { Length:>0 } &&
                 double.IsFinite(delivered.ThermalKwh) && delivered.ThermalKwh>=0 &&
                 double.IsFinite(generation!.ThermalOutputKwh) && generation!.ThermalOutputKwh>=0 &&
                 Near(delivered.ThermalKwh,generation!.ThermalOutputKwh) &&
                 Near(generation!.CarrierInputKwh+generation!.EnvironmentalInputKwh,
                      generation!.ThermalOutputKwh+generation!.LossKwh+generation!.ElectricalCoproductKwh),
                 "native H5056 generator conservation/source not closed: "+b.AhuId+"/"+hour);
            Need(Near(delivered.ThermalKwh,op.HeatingUsefulKwh),
                 "actual H5056 delivered heat differs from AHU coil at "+b.AhuId+"/"+hour);
            accepted+=op.HeatingUsefulKwh;
            cooling+=op.CoolingUsefulKwh;
            steam+=op.SteamHumidificationUsefulKwh;
            condensate+=op.CoolingCondensateKg;
        }
        return new Result(annualHours,accepted,cooling,steam,condensate,
            "H5056_DIRECT_AHU_HEATING_SOURCE_MATCHED; NO_NEW_GENERATOR_DISPATCH; NO_H5050_CARRIER_POSTING; "+
            "H5058_COOLING_AND_H5056_HUMIDIFICATION_PENDING_WHEN_NONZERO; ISO_LATENT_TEMPERATURE_FEEDBACK_HOLD");
    }
}
