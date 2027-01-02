using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.TechnicalSystems;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Internal, ephemeral routing of already calculated monthly generator-inlet
/// requests. Not an equipment registry or a normative energy operator. Callers must
/// derive connections from the canonical physical graph and requests from the correct
/// H5056/H5057/H5058 boundary; never from useful demand or hourly aggregation.
/// No generation, capacity, recovery, auxiliary or carrier settlement is performed.
/// </summary>
internal static class H505xMonthlyGeneratorRequests
{
    internal enum Service { SpaceHeating, AirHeating, DomesticHotWater, StaticCooling, AirCooling }
    internal sealed record Scope(H5050ScenarioKind Scenario, string ModelFingerprint)
    {
        // Legacy/operator-level scopes remain valid for nonposting fixtures. The
        // live integration path must bind the actual state-specific climate
        // fingerprint, not the label RK/SK or an arbitrary fixture token.
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        internal string? ClimateSourceFingerprint { get; private init; }

        internal static Scope ForCalculatedState(H5050ScenarioKind scenario, ClimateBasis climate,
            string modelFingerprint, string climateSourceFingerprint)
        {
            Need(Enum.IsDefined(scenario)&&Enum.IsDefined(climate)&&Text(modelFingerprint)&&Text(climateSourceFingerprint),
                "calculated state requires model and climate fingerprints");
            var expected=scenario is H5050ScenarioKind.RealReferenceClimate or
                H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.AllowableReferenceClimate
                ? ClimateBasis.Reference : ClimateBasis.Site;
            Need(climate==expected,"scenario and calculated climate disagree");
            return new Scope(scenario,modelFingerprint){ClimateSourceFingerprint=climateSourceFingerprint};
        }

        internal bool HasCalculatedClimate=>Text(ClimateSourceFingerprint);
    }
    internal sealed record Connection(string RequestId, string OwnerId, string GeneratorId, Service Use);
    internal sealed record Request(Scope State, Connection Link, MonthlyValues<EnergyKWh> GeneratorInlet,
        string SourceReceiptId, bool SourceInputsClosed);
    /// <summary>One nonnegative Eq74 inlet per zone with exact room and air
    /// graph paths to the same physical generator. Eq188 is diagnostic only.</summary>
    internal sealed record CombinedHeatingRequest(Scope State,ZoneId ZoneId,Connection Room,Connection Air,
        MonthlyValues<EnergyKWh> RequiredHeat,MonthlyValues<EnergyKWh> IndirectAirReference,
        string RoomSourceReceiptId,string AirSourceReceiptId)
    {
        public MonthlyValues<EnergyKWh> SignedRoomBalance=>new(Enumerable.Range(0,12).Select(m=>RequiredHeat[m]-IndirectAirReference[m]));
    }
    internal sealed record Group(string GeneratorId, IReadOnlyList<Request> Requests,
        IReadOnlyDictionary<Service, MonthlyValues<EnergyKWh>> ByService)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public IReadOnlyList<CombinedHeatingRequest>? CombinedHeatingRequests {get;init;}
        public bool SourceInputsClosed => CombinedHeatingRequests is null&&Requests.All(r => r.SourceInputsClosed);
    }
    internal sealed record Plan(Scope State, IReadOnlyList<Group> Groups)
    {
        public bool SourceInputsClosed => Groups.All(g => g.SourceInputsClosed);
        // Request aggregation cannot establish national admission.
        public bool StatutoryAdmission => false;
    }
    private static void Need(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException("HF5-MONTHLY-REQUEST-HOLD: " + reason);
    }
    private static bool Text(string? value) => !string.IsNullOrWhiteSpace(value);
    private static bool Valid(Connection c) => c is not null && Text(c.RequestId) && Text(c.OwnerId)
        && Text(c.GeneratorId) && Enum.IsDefined(c.Use);

    internal sealed record GraphConnection(Connection Link, EawResolvedTechnicalServicePath Path)
    {
        // Ephemeral adapter metadata: retain the existing request receipt wire
        // contract and bind the actual graph policy rather than copying it.
        [System.Text.Json.Serialization.JsonIgnore]
        internal EawCanonicalGeneratorDispatch.Binding? Dispatch {get;init;}
    }
    /// <summary>Adapt resolved service paths to the existing single-machine
    /// request receipt. Multi-machine paths are available through the common
    /// EawCanonicalGeneratorDispatch.BindServices boundary, but must be
    /// explicitly allocated before producing this single-owner receipt.</summary>
    internal static IReadOnlyList<GraphConnection> ResolveGraphConnections(EawTechnicalSystemModel graph,
        IReadOnlyCollection<EawTechnicalService> services)
    {
        var topology=EawTechnicalSystemTopologyResolver.Resolve(graph);
        Need(topology.IsTopologicallyResolved,"unresolved canonical technical system graph");
        Service Map(EawTechnicalService s)=>s switch {
            EawTechnicalService.SpaceHeating=>Service.SpaceHeating,EawTechnicalService.AirHeating=>Service.AirHeating,
            EawTechnicalService.SpaceCooling=>Service.StaticCooling,EawTechnicalService.AirCooling=>Service.AirCooling,
            EawTechnicalService.DomesticHotWater=>Service.DomesticHotWater,
            _=>throw new InvalidOperationException("Unsupported monthly emission-path service: "+s)};
        Need(services.Count>0&&services.Distinct().Count()==services.Count,"explicit distinct service roster required");
        foreach(var service in services)_=Map(service);
        var bindings=EawCanonicalGeneratorDispatch.BindServices(topology,services);
        var rows=bindings.Select(dispatch=>{
            var p=dispatch.Path;
            var generatorId=dispatch.RequireSingleGenerator();
            var owner=p.ZoneId.Value;
            if(p.Service is EawTechnicalService.AirHeating or EawTechnicalService.AirCooling)
            {
                // The physical owner is an explicit scope identity, not a
                // medium classification or a count of transfer components.
                // A water/air coil can be the sole owner-bearing circuit;
                // serial components of the same AHU may repeat that identity.
                var owners=graph.Circuits.Where(c=>p.CircuitIds.Contains(c.Id)&&
                    c.Services.HasFlag(p.Service)&&Text(c.ScopeReferenceId))
                    .Select(c=>c.ScopeReferenceId!).Distinct(StringComparer.Ordinal).ToArray();
                Need(owners.Length==1,"one explicit physical AHU circuit owner required: "+p.EmissionId);
                owner=owners[0];
            }
            var key=Uri.EscapeDataString(p.ZoneId.Value)+":"+p.Service+":"+Uri.EscapeDataString(p.EmissionId);
            return new GraphConnection(new(key,owner,generatorId,Map(p.Service)),p){Dispatch=dispatch};
        }).OrderBy(x=>x.Link.RequestId,StringComparer.Ordinal).ToArray();
        Need(rows.Select(r=>r.Link.RequestId).Distinct(StringComparer.Ordinal).Count()==rows.Length,"ambiguous graph request identity");
        return Array.AsReadOnly(rows);
    }
    internal static Plan BindGraph(Scope state,EawTechnicalSystemModel graph,IReadOnlyCollection<EawTechnicalService> services,IEnumerable<Request> requests)
        =>Bind(state,graph.GeneratorUnits.Select(g=>g.Id),ResolveGraphConnections(graph,services).Select(c=>c.Link),requests);

    // Do not create two numerical service requests from one combined Eq74
    // quantity. Bind both physical paths but settle their one common inlet.
    internal static Plan BindCombinedHeatingGraph(Scope state,EawTechnicalSystemModel graph,
        IEnumerable<CombinedHeatingRequest> requests)
    {
        Need(state.HasCalculatedClimate,"combined heating requires calculated climate identity");
        var expected=ResolveGraphConnections(graph,new[]{EawTechnicalService.SpaceHeating,EawTechnicalService.AirHeating});
        var rows=requests.ToArray();
        Need(rows.Length>0&&expected.Count==2*rows.Length&&rows.Select(x=>x.ZoneId).Distinct().Count()==rows.Length,
            "complete unique paired heating zone roster required");
        var used=new HashSet<string>(StringComparer.Ordinal);
        var sourceIds=new HashSet<string>(StringComparer.Ordinal);
        bool Energy(MonthlyValues<EnergyKWh> v)=>v is not null&&v.ToArray().All(x=>double.IsFinite(x)&&x>=0);
        foreach(var row in rows)
        {
            Need(row.State==state&&row.Room.Use==Service.SpaceHeating&&row.Air.Use==Service.AirHeating&&
                row.Room.GeneratorId==row.Air.GeneratorId&&
                expected.Count(x=>x.Link==row.Room&&x.Path.ZoneId==row.ZoneId)==1&&
                expected.Count(x=>x.Link==row.Air&&x.Path.ZoneId==row.ZoneId)==1&&
                used.Add(row.Room.RequestId)&&used.Add(row.Air.RequestId)&&
                Text(row.RoomSourceReceiptId)&&Text(row.AirSourceReceiptId)&&
                sourceIds.Add(row.RoomSourceReceiptId)&&sourceIds.Add(row.AirSourceReceiptId)&&
                Energy(row.RequiredHeat)&&Energy(row.IndirectAirReference),
                "combined heat requires exact same-generator room/air paths and distinct calculated source receipts");
        }
        Need(used.SetEquals(expected.Select(x=>x.Link.RequestId)),"missing combined heating path");
        var groups=rows.GroupBy(x=>x.Room.GeneratorId,StringComparer.Ordinal).OrderBy(x=>x.Key,StringComparer.Ordinal)
            .Select(x=>new Group(x.Key,Array.Empty<Request>(),
                new System.Collections.ObjectModel.ReadOnlyDictionary<Service,MonthlyValues<EnergyKWh>>(
                    new Dictionary<Service,MonthlyValues<EnergyKWh>>()))
                {CombinedHeatingRequests=Array.AsReadOnly(x.OrderBy(y=>y.ZoneId.Value,StringComparer.Ordinal).ToArray())}).ToArray();
        return new Plan(state,Array.AsReadOnly(groups));
    }

    internal static Plan Bind(Scope state, IEnumerable<string> physicalGeneratorIds,
        IEnumerable<Connection> expectedConnections, IEnumerable<Request> requests)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(physicalGeneratorIds);
        ArgumentNullException.ThrowIfNull(expectedConnections);
        ArgumentNullException.ThrowIfNull(requests);
        Need(Enum.IsDefined(state.Scenario) && Text(state.ModelFingerprint), "invalid state identity");
        var generators = physicalGeneratorIds.ToArray();
        Need(generators.Length > 0 && generators.All(Text) &&
            generators.Distinct(StringComparer.Ordinal).Count() == generators.Length,
            "missing or duplicate physical generator identity");
        var generatorSet = generators.ToHashSet(StringComparer.Ordinal);
        var expected = expectedConnections.ToArray();
        Need(expected.Length > 0 && expected.All(Valid) &&
            expected.Select(x => x.RequestId).Distinct(StringComparer.Ordinal).Count() == expected.Length,
            "missing or duplicate expected request identity");
        Need(expected.All(x => generatorSet.Contains(x.GeneratorId)), "unresolved generator connection");
        var byId = expected.ToDictionary(x => x.RequestId, StringComparer.Ordinal);
        var rows = requests.ToArray();
        Need(rows.Length == expected.Length && rows.All(r => r is not null && Valid(r.Link)) &&
            rows.Select(r => r.Link.RequestId).Distinct(StringComparer.Ordinal).Count() == rows.Length,
            "incomplete or duplicate incoming request roster");
        foreach (var r in rows)
        {
            Need(r.State == state, "mixed scenario, climate or model state");
            Need(byId.TryGetValue(r.Link.RequestId, out var link) && link == r.Link,
                "request does not match canonical connection: " + r.Link.RequestId);
            Need(Text(r.SourceReceiptId) && r.GeneratorInlet is not null &&
                r.GeneratorInlet.ToArray().All(v => double.IsFinite(v) && v >= 0),
                "invalid generator-inlet receipt: " + r.Link.RequestId);
        }
        // A receipt ID may occur once per already-resolved branch only; callers must
        // use distinct receipt row IDs, not the common parent calculation receipt ID.
        Need(rows.Select(r => r.SourceReceiptId).Distinct(StringComparer.Ordinal).Count() == rows.Length,
            "same generator-inlet receipt row supplied twice");
        EawTechnicalService PhysicalService(Service service)=>service switch
        {
            Service.SpaceHeating=>EawTechnicalService.SpaceHeating,Service.AirHeating=>EawTechnicalService.AirHeating,
            Service.DomesticHotWater=>EawTechnicalService.DomesticHotWater,Service.StaticCooling=>EawTechnicalService.SpaceCooling,
            Service.AirCooling=>EawTechnicalService.AirCooling,_=>throw new InvalidOperationException("Unknown generator service.")
        };
        var orderedRows=rows.OrderBy(r=>r.Link.RequestId,StringComparer.Ordinal).ToArray();
        var totals=EawMonthlyGeneratorInlets.Aggregate(generators,orderedRows.Select(r=>new EawMonthlyGeneratorInlets.Contribution(
            r.Link.GeneratorId,PhysicalService(r.Link.Use),r.SourceReceiptId,r.GeneratorInlet)));
        var groups=totals.Select(g=>{
            var ordered=orderedRows.Where(r=>r.Link.GeneratorId==g.GeneratorId).ToArray();
            var byService=ordered.Select(r=>r.Link.Use).Distinct().OrderBy(x=>x).ToDictionary(x=>x,x=>g.For(PhysicalService(x)));
            return new Group(g.GeneratorId,Array.AsReadOnly(ordered),
                new System.Collections.ObjectModel.ReadOnlyDictionary<Service,MonthlyValues<EnergyKWh>>(byService));
        }).ToArray();
        return new Plan(state, Array.AsReadOnly(groups));
    }
}
