using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Orchestration;
using G=IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

int count=0;
void Test(string name,Action run)
{
    try{run();Console.WriteLine("PASS "+name);count++;}
    catch(Exception e){Console.Error.WriteLine("FAIL "+name+": "+e);Environment.ExitCode=1;}
}
void Check(bool condition){if(!condition)throw new Exception("ASSERTION_FAILED");}
void Block(string code,Action action)
{
    try{action();throw new Exception("EXPECTED_BLOCK_"+code);}
    catch(InvalidOperationException e){Check(e.Message.Contains(code,StringComparison.Ordinal));}
}
G.FrozenGraph Graph()=>new("TOPO:1",new G.Node[]{
    new("HP",G.NodeKind.Generator,"FROZEN:HP"),
    new("CHP",G.NodeKind.Generator,"FROZEN:CHP"),
    new("TANK",G.NodeKind.Storage,"FROZEN:TANK",null,10),
    new("HEAT",G.NodeKind.Circuit,"FROZEN:H",P.Service.Heating),
    new("DHW",G.NodeKind.Circuit,"FROZEN:D",P.Service.Dhw)
},new G.Edge[]{
    new("HP_T","HP","TANK"),new("CHP_T","CHP","TANK"),
    new("T_H","TANK","HEAT",P.Service.Heating),
    new("T_D","TANK","DHW",P.Service.Dhw)
});
(IReadOnlyDictionary<ClimateBasis,G.SourceYear>,IReadOnlyDictionary<ClimateBasis,P.Plan>) Make(int year)
{
    int n=DateTime.IsLeapYear(year)?8784:8760;
    var source=new Dictionary<ClimateBasis,G.SourceYear>();
    var plans=new Dictionary<ClimateBasis,P.Plan>();
    foreach(var climate in new[]{ClimateBasis.Site,ClimateBasis.Reference})
    {
        var transfers=new List<G.HourlyTransfer>(n*4);
        var gens=new List<G.GeneratorHour>(n*2);
        var tanks=new List<G.StorageHour>(n);
        var circuits=new List<P.Hour>(n*2);
        for(int h=0;h<n;h++)
        {
            foreach(var e in new[]{"HP_T","CHP_T","T_H","T_D"})
                transfers.Add(new(h,e,1,"EN15316-REAL-SOURCE:"+e));
            gens.Add(new(h,"HP",0.25,0.75,1,0,0,"SOURCE:HP"));
            gens.Add(new(h,"CHP",1.6,0,1,0.4,0.2,"SOURCE:CHP"));
            tanks.Add(new(h,"TANK",5,5,0,"SOURCE:TANK"));
            circuits.Add(new(h,"HEAT",P.Service.Heating,"Z","Z","PUMP-H",1,1,0,0,0,0,0,"SOURCE:H"));
            circuits.Add(new(h,"DHW",P.Service.Dhw,"Z","Z","PUMP-D",1,1,0,0,0,0,0,"SOURCE:D"));
        }
        source[climate]=new(year,climate,"TOPO:1",transfers,gens,tanks);
        plans[climate]=new(year,climate,"TOPO:1",circuits);
    }
    return(source,plans);
}
// Each mutation targets a standalone physical invariant rather than fixture-generated
// national H505x kWh. Nothing is posted to national ledgers.
var g=Graph(); var (years,plans)=Make(2025);
IReadOnlyDictionary<ClimateBasis,G.SourceYear> ChangeSite(G.SourceYear bad)
{
    var replacement=new Dictionary<ClimateBasis,G.SourceYear>(years);
    replacement[ClimateBasis.Site]=bad;
    return replacement;
}

Test("8760 SITE/REFERENCE separate graph closure",()=>{
    var a=G.Audit(g,years,plans);Check(a.PhysicalGraphClosed && !a.H5050ProductionClosed);
    Check(a.GeneratedThermalKwh[ClimateBasis.Site]==17520);
    Check(a.TankLossKwh[ClimateBasis.Reference]==0);
});
Test("8784 leap-year both climates",()=>{var (ys,ps)=Make(2024);Check(G.Audit(g,ys,ps).GeneratedThermalKwh[ClimateBasis.Site]==17568);});
Test("generator fuel never allocated to DHW",()=>Check(G.Audit(g,years,plans).PostingStatus.Contains("HOLD")));
Test("generator carrier / coproduct first law",()=>{
    var bad=years[ClimateBasis.Site] with{Generators=years[ClimateBasis.Site].Generators.Select((v,i)=>i==0?v with{CarrierInputKwh=0.1}:v).ToArray()};
    Block("GENERATOR_FIRST_LAW",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("tank continuity",()=>{
    var bad=years[ClimateBasis.Site] with{Storages=years[ClimateBasis.Site].Storages.Select((v,i)=>i==1?v with{StartKwh=4,EndKwh=4}:v).ToArray()};
    Block("STORAGE_STATE_DISCONTINUITY",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("tank energy conservation",()=>{
    var bad=years[ClimateBasis.Site] with{Storages=years[ClimateBasis.Site].Storages.Select((v,i)=>i==0?v with{LossKwh=0.3}:v).ToArray()};
    Block("STORAGE_FIRST_LAW",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("tank capacity",()=>{
    var bad=years[ClimateBasis.Site] with{Storages=years[ClimateBasis.Site].Storages.Select((v,i)=>i==0?v with{EndKwh=11}:v).ToArray()};
    Block("STORAGE_FIRST_LAW",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("mismatched circuit source flow",()=>{
    var changed=plans[ClimateBasis.Site] with{Circuits=plans[ClimateBasis.Site].Circuits.Select((v,i)=>i==0?v with{SourceThermalKwh=0.5}:v).ToArray()};
    var all=new Dictionary<ClimateBasis,P.Plan>(plans);
    all[ClimateBasis.Site]=changed;
    Block("CIRCUIT_SOURCE_DISPATCH",()=>G.Audit(g,years,all));
});
Test("missing source hour HOLD",()=>{
    var bad=years[ClimateBasis.Site] with{Transfers=years[ClimateBasis.Site].Transfers.Skip(1).ToArray()};
    Check(!G.TryAudit(g,ChangeSite(bad),plans).PhysicalGraphClosed);
});
Test("duplicate source hour HOLD",()=>{
    var xs=years[ClimateBasis.Site].Generators.ToArray();xs[1]=xs[0];
    var bad=years[ClimateBasis.Site] with{Generators=xs};
    Block("DUPLICATE_OR_UNOWNED",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("SITE/REFERENCE not interchangeable",()=>{
    var bad=years[ClimateBasis.Site] with{Climate=ClimateBasis.Reference};
    Block("SOURCE_YEAR_TOPOLOGY",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("missing SITE scenario",()=>{
    var ys=new Dictionary<ClimateBasis,G.SourceYear>{{ClimateBasis.Reference,years[ClimateBasis.Reference]}};
    Block("SITE_REFERENCE_REQUIRED",()=>G.Audit(g,ys,plans));
});
Test("topology drift",()=>{
    var bad=years[ClimateBasis.Site] with{TopologyEvidence="OTHER"};
    Block("SOURCE_YEAR_TOPOLOGY",()=>G.Audit(g,ChangeSite(bad),plans));
});
Test("duplicate physical node",()=>{
    var bad=g with{Nodes=g.Nodes.Concat(new[]{g.Nodes[0]}).ToArray()};
    Block("DUPLICATE_OR_UNPROVEN_NODE",()=>G.Audit(bad,years,plans));
});
Test("no arbitrary generator-to-generator transfer",()=>{
    var es=g.Edges.ToArray();es[0]=es[0] with{ToId="CHP"};
    Block("UNSUPPORTED_NETWORK_EDGE",()=>G.Audit(g with{Edges=es},years,plans));
});
Test("cannot mislabel DHW as heating",()=>{
    var es=g.Edges.ToArray();es[3]=es[3] with{Service=P.Service.Heating};
    Block("EDGE_SERVICE_MISMATCH",()=>G.Audit(g with{Edges=es},years,plans));
});
Test("cooling requires independent chiller physics",()=>{
    var ns=g.Nodes.ToArray();ns[3]=ns[3] with{Service=P.Service.Cooling};
    Block("COOLING_SOURCE_PHYSICS_NOT_ADMITTED",()=>G.Audit(g with{Nodes=ns},years,plans));
});
Test("null source is explicit HOLD",()=>Check(!G.TryAudit(null,years,plans).PhysicalGraphClosed));
Test("independent generator source negative energy blocked",()=>{
    var bad=years[ClimateBasis.Site] with{Generators=years[ClimateBasis.Site].Generators.Select((v,i)=>i==0?v with{EnvironmentalInputKwh=-1}:v).ToArray()};
    Block("NONFINITE_OR_NEGATIVE",()=>G.Audit(g,ChangeSite(bad),plans));
});
Console.WriteLine($"R13_NATIVE_GRAPH_TESTS {count}/19 " + (Environment.ExitCode==0?"PASS":"FAIL"));
