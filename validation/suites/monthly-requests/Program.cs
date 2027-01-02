using IVANCALC.Eaw.Core.TechnicalSystems;
using T = IVANCALC.Eaw.Core.TechnicalSystems.EawTechnicalService;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using R = IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests;
using S = IVANCALC.Eaw.Orchestration.H505xMonthlyGeneratorRequests.Service;
int passed=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
void Reject(Action a,string name){try{a();}catch(InvalidOperationException){Check(true,name);return;}catch(ArgumentOutOfRangeException){Check(true,name);return;}throw new Exception("Expected rejection: "+name);}
MonthlyValues<EnergyKWh> M(double x)=>new(Enumerable.Range(1,12).Select(m=>m*x));
var state=new R.Scope(H5050ScenarioKind.RealReferenceClimate,"frozen-model-A");
var links=new R.Connection[]{new("R1","Z1","H1",S.SpaceHeating),new("R2","AHU1","H1",S.AirHeating),new("R3","AHU2","H1",S.AirHeating),new("R4","DHW1","H1",S.DomesticHotWater),new("R5","AHU1","C1",S.AirCooling),new("R6","AHU2","C2",S.AirCooling),new("R7","Z2","H2",S.SpaceHeating),new("R8","Z1","C1",S.StaticCooling)};
var ids=new[]{"H1","H2","C1","C2"};
var rows=links.Select((c,i)=>new R.Request(state,c,M(i+1),"receipt-row-"+i,true)).ToArray();
R.Plan Bind(IEnumerable<R.Request> rs)=>R.Bind(state,ids,links,rs);
var p=Bind(rows);
Check(p.Groups.Count==4,"one group per physical generator");
var h=p.Groups.Single(g=>g.GeneratorId=="H1");
Check(h.Requests.Count==4,"same physical boiler receives space, two AHUs and DHW");
Check(h.ByService[S.AirHeating].ToArray().SequenceEqual(M(5).ToArray()),"shared AHU monthly heat summed once");
Check(h.ByService[S.SpaceHeating].ToArray().SequenceEqual(M(1).ToArray())&&h.ByService[S.DomesticHotWater].ToArray().SequenceEqual(M(4).ToArray()),"space heating and DHW remain distinct");
Check(p.Groups.Single(g=>g.GeneratorId=="C1").ByService.Count==2,"shared static and AHU cooling remain distinct");
Check(p.Groups.Single(g=>g.GeneratorId=="C2").ByService[S.AirCooling][11]==72,"independent chiller kept separate");
Check(p.Groups.SelectMany(g=>g.Requests).Select(x=>x.Link.RequestId).Distinct().Count()==rows.Length,"every request consumed once");
Check(p.Groups.Sum(g=>g.ByService.Values.Sum(v=>v.AnnualSum))==rows.Sum(r=>r.GeneratorInlet.AnnualSum),"all vector entries conserved in fixture");
Check(p.SourceInputsClosed&&!p.StatutoryAdmission,"closed inputs do not grant statutory admission");
Check(!Bind(rows.Select((r,i)=>i==0?r with{SourceInputsClosed=false}:r)).SourceInputsClosed,"open source status retained");
Check(p.Groups.SelectMany(g=>g.Requests).SequenceEqual(Bind(rows.Reverse()).Groups.SelectMany(g=>g.Requests)),"deterministic order independent of input order");
foreach(var s in Enum.GetValues<H5050ScenarioKind>()){
    var scope=state with{Scenario=s}; var rr=rows.Select(r=>r with{State=scope});
    Check(R.Bind(scope,ids,links,rr).State==scope,"independent state "+s);
}
Reject(()=>Bind(rows.Skip(1)),"missing request");
Reject(()=>Bind(rows.Append(rows[0])),"extra request");
Reject(()=>Bind(rows.Select((r,i)=>i==1?rows[0]:r)),"duplicate request ID");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{SourceReceiptId=rows[0].SourceReceiptId}:r)),"same source receipt row twice");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{Link=r.Link with{GeneratorId="H2"}}:r)),"generator mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{Link=r.Link with{OwnerId="AHU3"}}:r)),"owner mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{Link=r.Link with{Use=S.SpaceHeating}}:r)),"service mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{State=state with{Scenario=H5050ScenarioKind.RealSiteClimate}}:r)),"climate mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{State=state with{Scenario=H5050ScenarioKind.AllowableReferenceClimate}}:r)),"scenario mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{State=state with{ModelFingerprint="other"}}:r)),"model mismatch");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{GeneratorInlet=M(-1)}:r)),"negative energy");
Reject(()=>Bind(rows.Select((r,i)=>i==1?r with{SourceReceiptId=" "}:r)),"missing receipt provenance");
Reject(()=>R.Bind(state,ids.Append("H1"),links,rows),"duplicate physical generator");
Reject(()=>R.Bind(state,ids.Where(x=>x!="C2"),links,rows),"unresolved physical generator");
Reject(()=>R.Bind(state,ids,links.Append(links[0]),rows),"duplicate expected request ID");
Reject(()=>R.Bind(state,ids,links,rows.Select((r,i)=>i==0?r with{Link=r.Link with{RequestId="UNKNOWN"}}:r)),"unknown incoming request identity");
Reject(()=>R.Bind(state,ids,links,rows.Select((r,i)=>i==0?r with{Link=r.Link with{Use=(S)99}}:r)),"unknown service");
var revLinks=new[]{new R.Connection("Q1","AHU1","REV",S.AirHeating),new R.Connection("Q2","AHU2","REV",S.AirCooling)};
var revRows=revLinks.Select((l,i)=>new R.Request(state,l,M(i+1),"rev-"+i,true));
var rev=R.Bind(state,new[]{"REV"},revLinks,revRows);
Check(rev.Groups.Count==1&&rev.Groups[0].ByService.Count==2,"reversible physical identity keeps hot/cold vectors separate (not dispatch)");
Console.WriteLine($"RESULT {passed}/{passed} PASS");
int startInlets=passed;
// The same arithmetic implementation runs inside shared normative generation
// and the graph-bound orchestration layer. These are input controls, not fixtures
// supplying energy to an actual building.
var contributions=new[]{
    new EawMonthlyGeneratorInlets.Contribution("H1",T.SpaceHeating,"zone-a",M(1)),
    new EawMonthlyGeneratorInlets.Contribution("H1",T.SpaceHeating,"zone-b",M(2)),
    new EawMonthlyGeneratorInlets.Contribution("H1",T.SpaceHeating,"common-network",M(3),"common"),
    new EawMonthlyGeneratorInlets.Contribution("H1",T.DomesticHotWater,"dhw",M(4)),
    new EawMonthlyGeneratorInlets.Contribution("C1",T.AirCooling,"air",M(5)),
    new EawMonthlyGeneratorInlets.Contribution("C1",T.SpaceCooling,"static",M(6))};
var aggregate=EawMonthlyGeneratorInlets.Aggregate(new[]{"H1","C1"},contributions);
Check(aggregate.Count==2&&aggregate.Single(g=>g.GeneratorId=="H1").For(T.SpaceHeating).ToArray().SequenceEqual(M(6).ToArray()),"common physical losses added once to local contributions");
Check(aggregate.Single(g=>g.GeneratorId=="H1").For(T.DomesticHotWater).ToArray().SequenceEqual(M(4).ToArray()),"separate DHW preserved");
var cold=aggregate.Single(g=>g.GeneratorId=="C1");
var combinedCold=M(11);
Check(ReferenceEquals(combinedCold,EawMonthlyGeneratorInlets.VerifyCombined(combinedCold,cold.For(T.AirCooling),cold.For(T.SpaceCooling))),"combined cooling total checked but not reposted");
Reject(()=>EawMonthlyGeneratorInlets.VerifyCombined(M(12),cold.For(T.AirCooling),cold.For(T.SpaceCooling)),"inconsistent combined cooling receipt");
Reject(()=>EawMonthlyGeneratorInlets.Aggregate(new[]{"H1","C1"},contributions.Append(contributions[0])),"duplicate physical contribution");
Reject(()=>EawMonthlyGeneratorInlets.Aggregate(new[]{"H1"},contributions),"foreign generator contribution");
Reject(()=>EawMonthlyGeneratorInlets.Aggregate(new[]{"H1","C1"},contributions.Append(new("H1",EawMonthlyGeneratorInlets.CombinedHeating,"eq74",M(7)))),"combined heating cannot compete with separate room heat");
Reject(()=>EawMonthlyGeneratorInlets.Aggregate(new[]{"H1","C1"},contributions.Append(new("C1",EawMonthlyGeneratorInlets.CombinedCooling,"total",M(11)))),"combined cooling cannot be counted twice");
var joint=EawMonthlyGeneratorInlets.Aggregate(new[]{"H1"},new EawMonthlyGeneratorInlets.Contribution[]{
    new("H1",EawMonthlyGeneratorInlets.CombinedHeating,"eq74-a",M(2)),new("H1",EawMonthlyGeneratorInlets.CombinedHeating,"eq74-b",M(3))}).Single();
Check(joint.ByService.Count==1&&joint.For(EawMonthlyGeneratorInlets.CombinedHeating).ToArray().SequenceEqual(M(5).ToArray()),"one joint heating inlet, no inferred partition");
Reject(()=>joint.For(T.AirHeating),"missing service is not invented as zero");
Console.WriteLine($"GENERATOR INLETS {passed-startInlets}/{passed-startInlets} PASS");

int startGraph=passed;
const string src="alpha45-typed-topology-fixture";
EawEnergyPort Port(string id,string owner,EawEnergyPortDirection direction,T service,EawTransferMedium medium)=>new(id,owner,direction,EawEnergyDomain.Thermal,EawEnergyPortRole.UsefulService,service,medium,SourceId:src);
var gen=new List<EawGeneratorUnit>();var circuits=new List<EawDistributionCircuit>();var emits=new List<EawEmissionSystem>();var assignments=new List<EawZoneEmissionAssignment>();var plants=new List<EawPlant>();var con=new List<EawSystemConnection>();
void Generator(string id,T services){gen.Add(new(id,"TEST.GEN",services,[Port(id+":out",id,EawEnergyPortDirection.Output,services,EawTransferMedium.Water)],[new(services,id+":out",100)],src));}
void Branch(string id,string owner,string generator,T service,params string[] zones){
    var air=service is T.AirHeating or T.AirCooling;var medium=air?EawTransferMedium.Air:EawTransferMedium.Water;
    circuits.Add(new(id,"TEST.CIRCUIT",service,EawTransferMedium.Water,[Port(id+":in",id,EawEnergyPortDirection.Input,service,EawTransferMedium.Water),Port(id+":out",id,EawEnergyPortDirection.Output,service,medium)],null,null,EawThermalQualityClass.Unspecified,null,owner,src));
    con.Add(new("LINK:"+id,generator+":out",id+":in",service,src));
    foreach(var z in zones){var e=id+":"+z;emits.Add(new(e,"TEST.EMISSION",service,air?EawEmissionSupplyMode.AirSystem:EawEmissionSupplyMode.Circuit,[Port(e+":in",e,EawEnergyPortDirection.Input,service,medium)],src));assignments.Add(new(new ZoneId(z),e,service,EawEmissionAllocationMode.FullService,null,null,src));con.Add(new("LINK:"+e,id+":out",e+":in",service,src));}
}
Generator("H1",T.SpaceHeating|T.AirHeating);Generator("H2",T.SpaceHeating|T.AirHeating);Generator("C1",T.SpaceCooling|T.AirCooling);Generator("C2",T.AirCooling);
Branch("room1","Z1","H1",T.SpaceHeating,"Z1");Branch("room2","Z3","H2",T.SpaceHeating,"Z3");Branch("ahu1h","AHU1","H1",T.AirHeating,"Z1","Z2");Branch("ahu2h","AHU2","H2",T.AirHeating,"Z3");Branch("ahu1c","AHU1","C1",T.AirCooling,"Z1","Z2");Branch("ahu2c","AHU2","C2",T.AirCooling,"Z3");Branch("static1","Z1","C1",T.SpaceCooling,"Z1");
foreach(var g in gen)plants.Add(new(g.Id+":plant","TEST.PLANT",g.Services,[g.Id],[],circuits.Where(c=>con.Any(l=>l.FromPortId==g.Id+":out"&&l.ToPortId==c.Id+":in")).Select(c=>c.Id).ToArray(),null,src));
var graph=new EawTechnicalSystemModel("1",emits,assignments,circuits,gen,[],plants,con,[],src);
var resolved=EawTechnicalSystemTopologyResolver.Resolve(graph);if(!resolved.IsTopologicallyResolved)throw new Exception(System.Text.Json.JsonSerializer.Serialize(resolved.Findings));
T[] serviceRoster=[T.SpaceHeating,T.AirHeating,T.SpaceCooling,T.AirCooling];
var graphLinks=R.ResolveGraphConnections(graph,serviceRoster);
Check(graphLinks.Count==9,"canonical typed graph exact branch roster");
Check(graphLinks.Count(x=>x.Link.OwnerId=="AHU1"&&x.Link.GeneratorId=="H1"&&x.Link.Use==S.AirHeating)==2,"shared AHU owner derived from circuit");
Check(graphLinks.Single(x=>x.Link.OwnerId=="AHU2"&&x.Link.Use==S.AirHeating).Link.GeneratorId=="H2","independent heat path");
Check(graphLinks.Single(x=>x.Link.OwnerId=="AHU2"&&x.Link.Use==S.AirCooling).Link.GeneratorId=="C2","independent cooling path");
Check(graphLinks.Select(x=>x.Link).SequenceEqual(R.ResolveGraphConnections(graph with{ZoneEmissionAssignments=assignments.AsEnumerable().Reverse().ToArray()},serviceRoster).Select(x=>x.Link)),"graph roster deterministic");
var graphRows=graphLinks.Select((g,i)=>new R.Request(state,g.Link,M(1),"typed-row-"+i,true)).ToArray();
var gp=R.BindGraph(state,graph,serviceRoster,graphRows);
Check(gp.Groups.Count==4&&gp.Groups.Single(g=>g.GeneratorId=="H1").ByService[S.AirHeating].AnnualSum==M(2).AnnualSum,"graph-bound inlet grouping");
Check(gp.Groups.Sum(g=>g.ByService.Values.Sum(v=>v.AnnualSum))==graphRows.Sum(g=>g.GeneratorInlet.AnnualSum)&&!gp.StatutoryAdmission,"fixture vector conservation without statutory claim");
Reject(()=>R.BindGraph(state,graph,serviceRoster,graphRows.Skip(1)),"graph rejects missing receipt");
Reject(()=>R.BindGraph(state,graph,serviceRoster,graphRows.Select((x,i)=>i==0?x with{Link=x.Link with{GeneratorId="UNKNOWN"}}:x)),"graph rejects invented source");
Reject(()=>R.ResolveGraphConnections(graph,[T.DomesticHotWater]),"DHW direct path requires distinct binding");
Reject(()=>R.ResolveGraphConnections(graph,[]),"empty service roster rejected");
Reject(()=>R.ResolveGraphConnections(graph,[T.AirHeating,T.AirHeating]),"duplicate service roster rejected");
Reject(()=>R.ResolveGraphConnections(graph with{Circuits=circuits.Select(c=>c.Id=="ahu1h"?c with{ScopeReferenceId=null}:c).ToArray()},serviceRoster),"missing explicit AHU owner rejected");
Reject(()=>R.ResolveGraphConnections(graph with{Connections=con.Where(c=>c.Id!="LINK:ahu1h").ToArray()},serviceRoster),"disconnected source rejected");
Check(!R.BindGraph(state,graph,serviceRoster,graphRows.Select((x,i)=>i==0?x with{SourceInputsClosed=false}:x)).SourceInputsClosed,"open source status retained on graph-bound plan");
Console.WriteLine($"GRAPH BINDING {passed-startGraph}/{passed-startGraph} PASS");

int startDispatch=passed;
// Core dispatch is the exact implementation consumed by T59, shared heating,
// H5056 temperature-class scheduling and H5058 Eq20 machine allocation.
var priorityRoster=new EawGeneratorDispatch.Capacity[]{new("primary",60),new("backup",30)};
var priorityDispatch=EawGeneratorDispatch.AllocatePriority(75,priorityRoster);
Check(priorityDispatch.DeliveredTo("primary")==60&&priorityDispatch.DeliveredTo("backup")==15&&priorityDispatch.UnservedEnergy==0,"primary before backup");
var shortageDispatch=EawGeneratorDispatch.AllocatePriority(100,priorityRoster);
Check(shortageDispatch.DeliveredTo("primary")==60&&shortageDispatch.DeliveredTo("backup")==30&&shortageDispatch.UnservedEnergy==10,"capacity shortfall retained");
var idleDispatch=EawGeneratorDispatch.AllocatePriority(0,priorityRoster);
Check(idleDispatch.Deliveries.All(x=>x.Energy==0)&&idleDispatch.UnservedEnergy==0,"zero demand no invented output");
var isolatedDispatch=EawGeneratorDispatch.AllocatePriority(80,new EawGeneratorDispatch.Capacity[]{new("primary",60)});
Check(isolatedDispatch.UnservedEnergy==20,"single installed source no implicit backup");
Check(EawGeneratorDispatch.AllocatePriority(70,priorityRoster.Reverse()).DeliveredTo("backup")==30,"explicit priority order not inferred from technology");
Reject(()=>EawGeneratorDispatch.AllocatePriority(80,priorityRoster.Append(priorityRoster[0])),"duplicate generator availability");
Reject(()=>EawGeneratorDispatch.AllocatePriority(80,new EawGeneratorDispatch.Capacity[]{new("primary",-1)}),"negative available capacity");
Reject(()=>EawGeneratorDispatch.AllocatePriority(double.NaN,priorityRoster),"nonfinite demand");
Check(EawGeneratorDispatch.SecondaryOwnsTemperature(-3,-2,false)&&!EawGeneratorDispatch.SecondaryOwnsTemperature(-1,-2,true),"cold and warm temperature eligibility");
Check(!EawGeneratorDispatch.SecondaryOwnsTemperature(-2,-2,false)&&EawGeneratorDispatch.SecondaryOwnsTemperature(-2,-2,true),"one explicitly selected owner at exact bivalence");
Reject(()=>EawGeneratorDispatch.SecondaryOwnsTemperature(double.NaN,-2,false),"missing temperature authority");
EawGeneratorDispatch.RequireCalendar(24,1e-9,10,12,2);
Check(true,"one generator calendar shared by heat, DHW and standby");
Reject(()=>EawGeneratorDispatch.RequireCalendar(24,1e-9,10,12,3),"shared generator calendar overload");
Reject(()=>EawGeneratorDispatch.RequireCalendar(24,1e-9,10,-1),"invalid negative runtime");
EawGeneratorDispatch.RequireBalance(80,5,1e-8,new[]{60d,15d});
Check(true,"separate delivered and unserved energy conserved");
Reject(()=>EawGeneratorDispatch.RequireBalance(80,0,1e-8,new[]{60d,15d}),"no silent unmet energy");
var proportionalDispatch=EawGeneratorDispatch.AllocateProportional(100,new EawGeneratorDispatch.Share[]{new("chiller-A",0.25),new("chiller-B",0.75)});
Check(proportionalDispatch.DeliveredTo("chiller-A")==25&&proportionalDispatch.DeliveredTo("chiller-B")==75,"explicit normative capacity shares");
Reject(()=>EawGeneratorDispatch.AllocateProportional(100,new EawGeneratorDispatch.Share[]{new("chiller-A",0.4),new("chiller-B",0.4)}),"incomplete share roster rejected");
Reject(()=>EawGeneratorDispatch.AllocateProportional(100,new EawGeneratorDispatch.Share[]{new("chiller-A",0.5),new("chiller-A",0.5)}),"duplicate cooling machine rejected");
Console.WriteLine($"GENERATOR DISPATCH {passed-startDispatch}/{passed-startDispatch} PASS");

// Explicit physical controller fixture. Two connected generators belong to
// one plant; a policy never fabricates the missing second connection.
int startCanonicalDispatch=passed;
var basePath=resolved.Paths.Single(x=>x.ZoneId.Value=="Z1"&&x.Service==T.SpaceHeating);
var singleBinding=EawCanonicalGeneratorDispatch.Bind(resolved,basePath);
Check(singleBinding.RequireSingleGenerator()=="H1"&&singleBinding.PolicyId is null,"single resolved physical path needs no invented controller");
Check(singleBinding.AllocatePriority(120,new[]{new EawGeneratorDispatch.Capacity("H1",100)}).UnservedEnergy==20,"single graph source dispatch retains shortage");
Reject(()=>singleBinding.AllocatePriority(120,new[]{new EawGeneratorDispatch.Capacity("H2",100)}),"foreign generator capacity rejected");
singleBinding.VerifySingleRating("H1",100,true);
Check(true,"nameplate agrees with numerical provider");
Reject(()=>singleBinding.VerifySingleRating("H1",101,true),"conflicting provider nameplate rejected");
var dispatchUnits=gen.Where(g=>g.Id is "H1" or "H2").ToArray();
var dispatchCircuit=circuits.Single(c=>c.Id=="room1");
var dispatchEmission=emits.Single(e=>e.Id=="room1:Z1");
var dispatchConnections=con.Where(c=>c.Id is "LINK:room1" or "LINK:room1:Z1").Append(new EawSystemConnection("LINK:backup","H2:out","room1:in",T.SpaceHeating,src)).ToArray();
var dispatchPlant=new EawPlant("plant-control","TEST.PLANT",T.SpaceHeating|T.AirHeating,new[]{"H1","H2"},[],new[]{"room1"},"controller",src);
EawDispatchPolicy Policy(EawDispatchMode mode,double? firstShare=null,double? secondShare=null,IReadOnlyList<EawDispatchConstraint>? constraints=null)
    =>new("controller",mode,[],new[]{new EawGeneratorDispatchPriority("H1",T.SpaceHeating,1,firstShare),new EawGeneratorDispatchPriority("H2",T.SpaceHeating,2,secondShare)},constraints??Array.Empty<EawDispatchConstraint>(),src);
var controlGraph=new EawTechnicalSystemModel("1",new[]{dispatchEmission},assignments.Where(a=>a.EmissionId==dispatchEmission.Id).ToArray(),new[]{dispatchCircuit},dispatchUnits,[],new[]{dispatchPlant},dispatchConnections,new[]{Policy(EawDispatchMode.AlternatePriority)},src);
EawCanonicalGeneratorDispatch.Binding Control(EawTechnicalSystemModel g)
{
    var t=EawTechnicalSystemTopologyResolver.Resolve(g);
    return EawCanonicalGeneratorDispatch.Bind(t,t.Paths.Single());
}
var boundPriority=Control(controlGraph);
var graphAllocation=boundPriority.AllocatePriority(150,new[]{new EawGeneratorDispatch.Capacity("H2",100),new EawGeneratorDispatch.Capacity("H1",100)});
Check(graphAllocation.DeliveredTo("H1")==100&&graphAllocation.DeliveredTo("H2")==50,"authored priority governs connected generator dispatch");
Reject(()=>boundPriority.RequireSingleGenerator(),"multiple connected generators cannot enter a single-source numerical operator");
Reject(()=>boundPriority.AllocatePriority(150,new[]{new EawGeneratorDispatch.Capacity("H1",100)}),"incomplete graph availability roster rejected");
Reject(()=>Control(controlGraph with{Plants=new[]{dispatchPlant with{DispatchPolicyId=null}},DispatchPolicies=[]}),"multiple connected generators without control policy rejected");
var declared=Control(controlGraph with{DispatchPolicies=new[]{Policy(EawDispatchMode.ParallelDeclaredShare,.25,.75)}});
Check(declared.AllocatePrescribedShares(100,new[]{new EawGeneratorDispatch.Share("H1",.25),new EawGeneratorDispatch.Share("H2",.75)}).DeliveredTo("H2")==75,"declared proportional policy");
Reject(()=>declared.AllocatePrescribedShares(100,new[]{new EawGeneratorDispatch.Share("H1",.5),new EawGeneratorDispatch.Share("H2",.5)}),"changed authored shares rejected");
var proportional=Control(controlGraph with{DispatchPolicies=new[]{Policy(EawDispatchMode.ParallelProportionalCapacity)}});
Check(proportional.AllocatePrescribedShares(100,new[]{new EawGeneratorDispatch.Share("H1",.5),new EawGeneratorDispatch.Share("H2",.5)}).DeliveredTo("H1")==50,"capacity shares agree with graph nameplates");
Reject(()=>proportional.AllocatePriority(100,new[]{new EawGeneratorDispatch.Capacity("H1",100),new EawGeneratorDispatch.Capacity("H2",100)}),"proportional accounting not priority dispatch");
var threshold=new[]{new EawDispatchConstraint(EawDispatchConstraintKind.BalancePointTemperature,-2,"degC",src)};
var alternative=Control(controlGraph with{DispatchPolicies=new[]{Policy(EawDispatchMode.BivalentAlternative,constraints:threshold)}});
Check(alternative.EligibleTemperatureClass(-3,false).SequenceEqual(new[]{"H2"})&&alternative.EligibleTemperatureClass(-2,false).SequenceEqual(new[]{"H1"})&&alternative.EligibleTemperatureClass(-2,true).SequenceEqual(new[]{"H2"}),"alternative explicit exact-class ownership");
var parallel=Control(controlGraph with{DispatchPolicies=new[]{Policy(EawDispatchMode.BivalentParallel,constraints:threshold)}});
Check(parallel.EligibleTemperatureClass(-3,false).SequenceEqual(new[]{"H1","H2"})&&parallel.EligibleTemperatureClass(0,false).SequenceEqual(new[]{"H1"}),"parallel temperature eligibility without invented load share");
Reject(()=>parallel.EligibleTemperatureClass(-2,true),"parallel equality cannot create secondary degree-day allocation");
Reject(()=>Control(controlGraph with{DispatchPolicies=new[]{Policy(EawDispatchMode.BivalentAlternative)}}).EligibleTemperatureClass(-3,false),"missing bivalence threshold rejected");
Console.WriteLine($"CANONICAL DISPATCH {passed-startCanonicalDispatch}/{passed-startCanonicalDispatch} PASS");
