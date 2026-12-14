using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using B=IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge;
using G=IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P=IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

int checks=0;
void Check(string name,Action run) {
    try {run();checks++;Console.WriteLine("PASS "+name);}
    catch(Exception ex){Console.Error.WriteLine("FAIL "+name+": "+ex); Environment.ExitCode=1;}
}
void Assert(bool c) { if(!c)throw new Exception("ASSERT"); }
void Hold(string code,Action run){try{run();throw new Exception("NO_HOLD");}
    catch(InvalidOperationException e){Assert(e.Message.Contains(code,StringComparison.Ordinal));}}
G.FrozenGraph Graph(bool dual=false)=>new("FROZEN:2026",new G.Node[]{
    new("G1",G.NodeKind.Generator,"ZONE_MANAGER:G1"),
    new("HEAT",G.NodeKind.Circuit,"ZONE_MANAGER:H",P.Service.Heating),
    new("DHW",G.NodeKind.Circuit,"ZONE_MANAGER:D",P.Service.Dhw)
}.Concat(dual?new[]{new G.Node("G2",G.NodeKind.Generator,"ZONE_MANAGER:G2")}:Array.Empty<G.Node>()).ToArray(),
new G.Edge[]{new("G1_H","G1","HEAT",P.Service.Heating),new("G1_D","G1","DHW",P.Service.Dhw)}
.Concat(dual?new[]{new G.Edge("G2_H","G2","HEAT",P.Service.Heating),new G.Edge("G2_D","G2","DHW",P.Service.Dhw)}:Array.Empty<G.Edge>()).ToArray());
EawUniversalGenerator Boiler(string id,double power)=>new(id,H5056GeneratorKind.Boiler,H5056EnergyCarrier.NaturalGas,
    power,null,null,null,null,0.9,null,null,null,null,true,true,"ZONE_MANAGER:"+id);
EawUniversalGenerator Electric(string id,double power)=>new(id,H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,
    power,null,null,null,null,1.0,null,null,null,null,true,true,"ZONE_MANAGER:"+id);
EawUniversalGenerationPlant Plant(bool dual=false,double power=15)=>new(
    dual?new[]{Boiler("G1",9),Electric("G2",6)}:new[]{Boiler("G1",power)},
    dual?new EawUniversalGenerationControl("Parallel","G1","G2",0,null):
        new EawUniversalGenerationControl("Single","G1",null,null,null),"ZONE_MANAGER:PLANT");
(Dictionary<ClimateBasis,P.Plan>,Dictionary<ClimateBasis,B.ClimateSource>) Inputs(int year,double heat=8,double dhw=2,double outdoor=-5){
    int n=DateTime.IsLeapYear(year)?8784:8760;
    var plans=new Dictionary<ClimateBasis,P.Plan>();var weather=new Dictionary<ClimateBasis,B.ClimateSource>();
    foreach(var c in new[]{ClimateBasis.Site,ClimateBasis.Reference}){
        var hours=new List<P.Hour>(n*2);var w=new List<B.WeatherHour>(n);
        for(int h=0;h<n;h++){
            hours.Add(new(h,"HEAT",P.Service.Heating,"Z","Z","P",heat,heat,0,0,0,0,0,"NATIVE:EN2_H"));
            hours.Add(new(h,"DHW",P.Service.Dhw,"Z","Z","P",dhw,dhw,0,0,0,0,0,"NATIVE:DHW"));
            w.Add(new(h,1,outdoor,35,55,"CLIMATE:"+c));
        }
        plans[c]=new(year,c,"FROZEN:2026",hours);
        weather[c]=new(year,c,"FROZEN:2026",w);
    }
    return(plans,weather);
}
var (p,w)=Inputs(2025);
Check("8760 actual boiler dispatch and graph closure",()=>{
    var x=B.Execute(Graph(),Plant(),p,w);
    Assert(x.SourceDrivenGraphClosed && x.GraphAudit!.PhysicalGraphClosed && !x.H5050ProductionClosed);
    Assert(x.GeneratorSourceYears[ClimateBasis.Site].Generators.Count==8760);
    Assert(Math.Abs(x.GeneratorSourceYears[ClimateBasis.Site].Generators[0].CarrierInputKwh-10/0.9)<1e-8);
    Assert(Math.Abs(x.GraphAudit!.GeneratedThermalKwh[ClimateBasis.Site]-87600)<1e-8);
});
Check("8784 leap and separate climates",()=>{var (a,b)=Inputs(2024);var r=B.Execute(Graph(),Plant(),a,b);
    Assert(r.GeneratorSourceYears[ClimateBasis.Reference].Generators.Count==8784);
    Assert(r.GraphAudit!.GeneratedThermalKwh[ClimateBasis.Site]==87840);});
Check("shared heating DHW one fuel receipt",()=>{var r=B.Execute(Graph(),Plant(),p,w);
    Assert(r.GeneratorSourceYears[ClimateBasis.Site].Generators[0].CarrierInputKwh==10/0.9 ||
        Math.Abs(r.GeneratorSourceYears[ClimateBasis.Site].Generators[0].CarrierInputKwh-10/0.9)<1e-8);
    Assert(r.GeneratorSourceYears[ClimateBasis.Site].Transfers.Take(2).Sum(x=>x.ThermalKwh)==10);});
Check("native bivalent two-source ownership",()=>{var r=B.Execute(Graph(true),Plant(true),p,w);
    Assert(r.GeneratorSourceYears[ClimateBasis.Site].Generators.Count==17520);
    Assert(r.GeneratorSourceYears[ClimateBasis.Site].Generators[0].ThermalOutputKwh>0);
    Assert(r.GeneratorSourceYears[ClimateBasis.Site].Generators[1].ThermalOutputKwh>0);});
Check("unmet heating is HOLD",()=>Hold("UNMET_NATIVE_GENERATOR_DEMAND",()=>B.Execute(Graph(),Plant(power:5),p,w)));
Check("source unavailability returns HOLD",()=>{var x=B.TryExecute(Graph(),Plant(power:5),p,w);
    Assert(!x.SourceDrivenGraphClosed && !x.H5050ProductionClosed && x.Blockers.Count>0);});
Check("storage never bypassed",()=>{var graph=Graph();var ns=graph.Nodes.Append(new G.Node("T",G.NodeKind.Storage,"ZONE_MANAGER:T",null,20)).ToArray();
    Hold("UNSUPPORTED_STORAGE",()=>B.Execute(graph with{Nodes=ns},Plant(),p,w));});
Check("cooling never treated as hot generator",()=>{var graph=Graph();var ns=graph.Nodes.Select(n=>n.Id=="DHW"?n with{Service=P.Service.Cooling}:n).ToArray();
    Hold("UNSUPPORTED_STORAGE_COOLING",()=>B.Execute(graph with{Nodes=ns},Plant(),p,w));});
Check("generator id is frozen",()=>{var graph=Graph();var ns=graph.Nodes.Select(n=>n.Id=="G1"?n with{Id="X"}:n).ToArray();
    Hold("FROZEN_GENERATOR_IDS",()=>B.Execute(graph with{Nodes=ns},Plant(),p,w));});
Check("incomplete hourly source blocked",()=>{var a=new Dictionary<ClimateBasis,B.ClimateSource>(w);
    a[ClimateBasis.Site]=w[ClimateBasis.Site] with{Hours=w[ClimateBasis.Site].Hours.Skip(1).ToArray()};
    Hold("INCOMPLETE_SOURCE_YEAR",()=>B.Execute(Graph(),Plant(),p,a));});
Check("inconsistent weather chronology blocked",()=>{var a=new Dictionary<ClimateBasis,B.ClimateSource>(w);
    var hours=w[ClimateBasis.Site].Hours.ToArray();hours[1]=hours[1] with{Hour=0};
    a[ClimateBasis.Site]=w[ClimateBasis.Site] with{Hours=hours};
    Hold("HOURLY_WEATHER",()=>B.Execute(Graph(),Plant(),p,a));});
Check("independent circuit source never overwritten",()=>{var a=new Dictionary<ClimateBasis,P.Plan>(p);
    var hours=p[ClimateBasis.Site].Circuits.ToArray();hours[0]=hours[0] with{SourceThermalKwh=100};
    a[ClimateBasis.Site]=p[ClimateBasis.Site] with{Circuits=hours};
    Hold("UNMET_NATIVE_GENERATOR_DEMAND",()=>B.Execute(Graph(),Plant(),a,w));});
Check("missing climate is HOLD",()=>{var a=new Dictionary<ClimateBasis,B.ClimateSource>(w);
    a.Remove(ClimateBasis.Reference);Hold("SITE_REFERENCE_REQUIRED",()=>B.Execute(Graph(),Plant(),p,a));});
Check("no invented fuel-cell or CHP coproduct",()=>{var source=Plant();var gs=source.Generators.ToArray();gs[0]=gs[0] with{Kind=H5056GeneratorKind.FuelCell};
    Hold("GENERATOR_PHYSICS_NOT_SUPPORTED",()=>B.Execute(Graph(),source with{Generators=gs},p,w));});
Check("no duplicate physical generator dispatch edges",()=>{var graph=Graph();var es=graph.Edges.Append(graph.Edges[0]).ToArray();
    Hold("DIRECT_EDGE_ROSTER_INCOMPLETE",()=>B.Execute(graph with{Edges=es},Plant(),p,w));});
Check("duplicate circuit hour fails closed before indexing",()=>{
    var a=new Dictionary<ClimateBasis,P.Plan>(p);
    var hours=p[ClimateBasis.Site].Circuits.ToArray();hours[1]=hours[0];
    a[ClimateBasis.Site]=p[ClimateBasis.Site] with{Circuits=hours};
    Hold("INDEPENDENT_CIRCUIT_HOURS_INVALID",()=>B.Execute(Graph(),Plant(),a,w));
});
Check("source plan with wrongly owned circuit fails closed",()=>{
    var a=new Dictionary<ClimateBasis,P.Plan>(p);
    var hours=p[ClimateBasis.Site].Circuits.ToArray();hours[1]=hours[1] with{CircuitId="FOREIGN"};
    a[ClimateBasis.Site]=p[ClimateBasis.Site] with{Circuits=hours};
    Hold("INDEPENDENT_CIRCUIT_HOURS_INVALID",()=>B.Execute(Graph(),Plant(),a,w));
});
Console.WriteLine($"R14_NATIVE_SOURCE_BRIDGE {checks}/17 "+(Environment.ExitCode==0?"PASS":"FAIL"));
