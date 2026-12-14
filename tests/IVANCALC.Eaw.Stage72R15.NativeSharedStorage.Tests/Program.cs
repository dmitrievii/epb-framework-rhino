using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using B = IVANCALC.Eaw.Grasshopper.Runtime.NativeSharedStorageDispatchBridge;
using W = IVANCALC.Eaw.Grasshopper.Runtime.NativeDirectGenerationBridge;
using G = IVANCALC.Eaw.Orchestration.NativeHvacGraph;
using P = IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger;

int checks=0;
void Test(string title,Action action)
{
    try { action();checks++;Console.WriteLine("PASS "+title); }
    catch(Exception e) { Environment.ExitCode=1;Console.Error.WriteLine("FAIL "+title+": "+e); }
}
void Assert(bool condition) { if(!condition) throw new Exception("ASSERT"); }
void Hold(string code,Action action)
{
    try { action();throw new Exception("EXPECTED_HOLD"); }
    catch(InvalidOperationException e) { Assert(e.Message.Contains(code,StringComparison.Ordinal)); }
}
EawUniversalGenerator Boiler(string id,double power)=>new(id,H5056GeneratorKind.Boiler,
    H5056EnergyCarrier.NaturalGas,power,null,null,null,null,0.9,null,null,null,null,true,true,
    "ZONE_MANAGER:"+id);
EawUniversalGenerator Electric(string id,double power)=>new(id,H5056GeneratorKind.DirectElectric,
    H5056EnergyCarrier.Electricity,power,null,null,null,null,1,null,null,null,null,true,true,
    "ZONE_MANAGER:"+id);
EawUniversalGenerationPlant Plant(bool dual=false)=>new(
    dual?new[]{Boiler("G1",7),Electric("G2",8)}:new[]{Boiler("G1",15)},
    dual?new EawUniversalGenerationControl("Parallel","G1","G2",0,null):
        new EawUniversalGenerationControl("Single","G1",null,null,null),"ZONE_MANAGER:SHARED_PLANT");
EawResolvedHourlyStorage Tank(bool combined=false)
{
    var physical=new PhysicalStorageRuntime.Definition(1000,1,0.001163,
        0,20,20,80,20,20,"ZONE_MANAGER:PHYSICAL_TANK");
    return new EawResolvedHourlyStorage(physical,55,70,75,
        combined?EawResolvedHourlyStorage.TankInTankDirect:EawResolvedHourlyStorage.IdealDirectSeries,
        "ZONE_MANAGER:CONFIG")
    { PhysicalStorageId="T", TankInTank=combined ? new TankInTankRuntime.InnerTank(
        100,1,0.001163,100,55,"ZONE_MANAGER:POTABLE") : null };
}
G.FrozenGraph Graph(bool combined=false,bool dual=false)
{
    var s=Tank(combined);
    var capacity=80*(s.Physical.CapacityKwhPerKelvin+(combined?s.TankInTank!.CapacityKwhPerKelvin:0));
    return new("FROZEN:R15",new G.Node[] {
        new("G1",G.NodeKind.Generator,"ZONE_MANAGER:G1"),
        new("T",G.NodeKind.Storage,"ZONE_MANAGER:T",null,capacity),
        new("H",G.NodeKind.Circuit,"ZONE_MANAGER:H",P.Service.Heating)
    }.Concat(dual?new[]{new G.Node("G2",G.NodeKind.Generator,"ZONE_MANAGER:G2")}:Array.Empty<G.Node>())
    .Concat(combined?new[]{new G.Node("D",G.NodeKind.Circuit,"ZONE_MANAGER:D",P.Service.Dhw)}:Array.Empty<G.Node>()).ToArray(),
    new G.Edge[]{new("G1_T","G1","T"),new("T_H","T","H",P.Service.Heating)}
    .Concat(dual?new[]{new G.Edge("G2_T","G2","T")}:Array.Empty<G.Edge>())
    .Concat(combined?new[]{new G.Edge("T_D","T","D",P.Service.Dhw)}:Array.Empty<G.Edge>()).ToArray());
}
(Dictionary<ClimateBasis,P.Plan>,Dictionary<ClimateBasis,W.ClimateSource>,Dictionary<ClimateBasis,B.DrawYear>)
    Inputs(int year,bool combined=false,bool dual=false)
{
    var n=DateTime.IsLeapYear(year)?8784:8760;
    var plans=new Dictionary<ClimateBasis,P.Plan>();
    var weather=new Dictionary<ClimateBasis,W.ClimateSource>();
    var draws=new Dictionary<ClimateBasis,B.DrawYear>();
    foreach(var c in new[]{ClimateBasis.Site,ClimateBasis.Reference})
    {
        var circuitRows=new List<P.Hour>(n*(combined?2:1));
        var climateRows=new List<W.WeatherHour>(n);
        var drawRows=new List<B.DrawHour>(n);
        var cfg=Tank(combined);
        var state=combined?new TankInTankRuntime.State(55,55):null;
        EawHourlyGenerationState? controller=null;
        for(var h=0;h<n;h++)
        {
            // Fixture thermal service plans are independent of generator fuel
            // allocation. For combined storage only, DHW enthalpy is evaluated
            // with the same native tank CSTR as a source-parity test, NOT an
            // independent certification of its normative methodology.
            var heating=2.0;
            var dhw=0.0;
            if(combined)
            {
                var output=TankInTankDispatchRuntime.Step(Plant(dual),cfg,state!,controller,
                    new TankInTankDispatchRuntime.DemandStep(1,-5,heating,35,1,10,45));
                dhw=output.Tank.DhwDrawEnergyKwh;
                state=output.Tank.EndState;
                controller=output.Generator.NextState;
                drawRows.Add(new(h,1,10,45,"NATIVE:POTABLE_DRAW"));
            }
            circuitRows.Add(new(h,"H",P.Service.Heating,"Z","Z","P",heating,heating,0,0,0,0,0,"NATIVE:HEATING"));
            if(combined)
                circuitRows.Add(new(h,"D",P.Service.Dhw,"Z","Z","P",dhw,dhw,0,0,0,0,0,"NATIVE:DHW_ENTHALPY"));
            climateRows.Add(new(h,1,-5,35,55,"CLIMATE:"+c));
        }
        plans[c]=new(year,c,"FROZEN:R15",circuitRows);
        weather[c]=new(year,c,"FROZEN:R15",climateRows);
        if(combined) draws[c]=new(year,c,"FROZEN:R15",drawRows);
    }
    return(plans,weather,draws);
}
var (p,w,d)=Inputs(2025);
Test("full year single shared store executes native generator and tank once",()=>{
    var r=B.Execute(Graph(),Plant(),Tank(),p,w,null,0);
    Assert(r.SourceDrivenGraphClosed && r.GraphAudit!.PhysicalGraphClosed && !r.H5050ProductionClosed);
    var year=r.SourceYears[ClimateBasis.Site];
    Assert(year.Storages.Count==8760 && year.Generators.Count==8760 && year.Transfers.Count==17520);
    Assert(year.Generators[0].CarrierInputKwh>0 && year.Storages[0].EndKwh>0);
});
Test("one physical device keeps its own fuel receipts",()=>{
    var (a,b,_)=Inputs(2025,false,true);var r=B.Execute(Graph(false,true),Plant(true),Tank(),a,b,null,0);
    var y=r.SourceYears[ClimateBasis.Reference];
    Assert(y.Generators.Count==17520 && y.Storages.Count==8760);
    Assert(y.Generators[0].GeneratorId!=y.Generators[1].GeneratorId);
});
Test("leap 8784 and independent SITE REFERENCE",()=>{
    var (a,b,_)=Inputs(2024);var r=B.Execute(Graph(),Plant(),Tank(),a,b,null,0);
    Assert(r.SourceYears[ClimateBasis.Site].Storages.Count==8784);
    Assert(r.SourceYears[ClimateBasis.Reference].Storages.Count==8784);
});
Test("required source year missing blocks",()=>{
    var bad=new Dictionary<ClimateBasis,P.Plan>(p);bad.Remove(ClimateBasis.Reference);
    Hold("SITE_REFERENCE_REQUIRED",()=>B.Execute(Graph(),Plant(),Tank(),bad,w,null,0));
});
Test("no tank bypass to heating",()=>{
    var graph=Graph();var edges=graph.Edges.Append(new G.Edge("BYPASS","G1","H",P.Service.Heating)).ToArray();
    Hold("SHARED_STORAGE_EDGE_ROSTER_INVALID",()=>B.Execute(graph with{Edges=edges},Plant(),Tank(),p,w,null,0));
});
Test("frozen physical storage ID mismatch blocks",()=>{
    Hold("FROZEN_STORAGE_ID_OR_CAPACITY_MISMATCH",()=>B.Execute(Graph(),Plant(),Tank() with{PhysicalStorageId="FOREIGN"},p,w,null,0));
});
Test("capacity cannot be an invented energy scalar",()=>{
    var graph=Graph();var nodes=graph.Nodes.Select(n=>n.Id=="T"?n with{StorageCapacityKwh=1}:n).ToArray();
    Hold("FROZEN_STORAGE_CAPACITY_NOT_PHYSICAL",()=>B.Execute(graph with{Nodes=nodes},Plant(),Tank(),p,w,null,0));
});
Test("source exact thermal hour not overwritten",()=>{
    var a=new Dictionary<ClimateBasis,P.Plan>(p);var rows=a[ClimateBasis.Site].Circuits.ToArray();
    rows[0]=rows[0] with{SourceThermalKwh=200};a[ClimateBasis.Site]=a[ClimateBasis.Site] with{Circuits=rows};
    var outcome=B.TryExecute(Graph(),Plant(),Tank(),a,w,null,0);
    Assert(!outcome.SourceDrivenGraphClosed && outcome.Blockers.Count>0);
});
Test("tank-in-tank physical hourly DHW and heating conservation",()=>{
    var (a,b,c)=Inputs(2025,true);
    var r=B.Execute(Graph(true),Plant(),Tank(true),a,b,c,0);
    Assert(r.SourceDrivenGraphClosed && r.GraphAudit!.PhysicalGraphClosed);
    var y=r.SourceYears[ClimateBasis.Site];
    Assert(y.Storages.Count==8760 && y.Transfers.Count==26280);
    Assert(y.Transfers.Any(x=>x.EdgeId=="T_D" && x.ThermalKwh>0));
    Assert(!r.H5050ProductionClosed);
});
Test("tank-in-tank enthalpy plan mismatch is not silently corrected",()=>{
    var (a,b,c)=Inputs(2025,true);
    var rows=a[ClimateBasis.Site].Circuits.ToArray();
    var pos=Array.FindIndex(rows,x=>x.CircuitId=="D");
    rows[pos]=rows[pos] with{SourceThermalKwh=rows[pos].SourceThermalKwh+1};
    a[ClimateBasis.Site]=a[ClimateBasis.Site] with{Circuits=rows};
    var result=B.TryExecute(Graph(true),Plant(),Tank(true),a,b,c,0);
    Assert(!result.SourceDrivenGraphClosed && result.Blockers.Count>0);
});
Test("no independently sourced potable draw creates HOLD",()=>{
    var (a,b,_)=Inputs(2025,true);
    Hold("INDEPENDENT_POTABLE_DRAWS_REQUIRED",()=>B.Execute(Graph(true),Plant(),Tank(true),a,b,null,0));
});
Test("arbitrary enthalpy reference cannot hide capacity",()=>{
    Hold("ENTHALPY_REFERENCE_OR_POTABLE_MAXIMUM_UNSUPPORTED",()=>
        B.Execute(Graph(),Plant(),Tank(),p,w,null,25));
});
Test("CHP and fuel-cell coproduct not invented by boiler method",()=>{
    var source=Plant();var generators=source.Generators.ToArray();
    generators[0]=generators[0] with{Kind=H5056GeneratorKind.FuelCell};
    Hold("UNSUPPORTED_GENERATOR_SOURCE_PHYSICS",()=>
        B.Execute(Graph(),source with{Generators=generators},Tank(),p,w,null,0));
});
Test("no claimed H5050 closure from source-native store",()=>{
    var r=B.TryExecute(Graph(),Plant(),Tank(),p,w,null,0);
    Assert(!r.H5050ProductionClosed && r.PostingStatus.Contains("NOT_POSTED",StringComparison.Ordinal));
});
G.FrozenGraph MultiHeader(bool dual=true)=>Graph(false,dual) with
{
    Nodes=Graph(false,dual).Nodes.Append(new G.Node("H2",G.NodeKind.Circuit,"ZONE_MANAGER:H2",P.Service.Heating)).ToArray(),
    Edges=Graph(false,dual).Edges.Append(new G.Edge("T_H2","T","H2",P.Service.Heating)).ToArray(),
    CommonHeatingHeaderEvidence="REF14B6 synthetic common 35 C heating header; independently declared branch duties"
};
Dictionary<ClimateBasis,P.Plan> Split(double total)
{
    return p.ToDictionary(k=>k.Key,k=>k.Value with{Circuits=k.Value.Circuits.SelectMany(r=>new[]{
        r with{SourceThermalKwh=total*.4,TerminalUsefulKwh=total*.4},
        r with{CircuitId="H2",TerminalZoneId="Z2",DistributionZoneId="Z2",PumpId="P2",SourceThermalKwh=total*.6,TerminalUsefulKwh=total*.6,SourceEvidence="NATIVE:SECOND_BRANCH"}
    }).ToArray()});
}
Test("REF14B6 two heating circuits one common tank and two generators",()=>{
    var result=B.Execute(MultiHeader(),Plant(true),Tank(),Split(10),w,null,0);
    Assert(result.SourceDrivenGraphClosed&&result.GraphAudit!.PhysicalGraphClosed&&!result.H5050ProductionClosed);
    foreach(var y in result.SourceYears.Values)
    {
        Assert(y.Storages.Count==8760&&y.Generators.Count==17520&&y.Transfers.Count==35040);
        Assert(y.Generators.Where(x=>x.GeneratorId=="G1").Sum(x=>x.CarrierInputKwh)>0&&y.Generators.Where(x=>x.GeneratorId=="G2").Sum(x=>x.CarrierInputKwh)>0);
        Assert(y.Transfers.Where(x=>x.EdgeId=="T_H").All(x=>Math.Abs(x.ThermalKwh-4)<1e-8)&&y.Transfers.Where(x=>x.EdgeId=="T_H2").All(x=>Math.Abs(x.ThermalKwh-6)<1e-8));
        Console.WriteLine(FormattableString.Invariant($"REF14B6 COMMON_HEADER {y.Climate} hours={y.Storages.Count}; H1_kWh={y.Transfers.Where(x=>x.EdgeId=="T_H").Sum(x=>x.ThermalKwh):R}; H2_kWh={y.Transfers.Where(x=>x.EdgeId=="T_H2").Sum(x=>x.ThermalKwh):R}; G1_input_kWh={y.Generators.Where(x=>x.GeneratorId=="G1").Sum(x=>x.CarrierInputKwh):R}; G2_input_kWh={y.Generators.Where(x=>x.GeneratorId=="G2").Sum(x=>x.CarrierInputKwh):R}; tank_loss_kWh={y.Storages.Sum(x=>x.LossKwh):R}"));
    }
});
Test("REF14B6 split header equals unsplit tank and generator receipts",()=>{
    var single=B.Execute(Graph(false,true),Plant(true),Tank(),p,w,null,0);
    var split=B.Execute(MultiHeader(),Plant(true),Tank(),Split(2),w,null,0);
    foreach(var c in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var a=single.SourceYears[c];var b=split.SourceYears[c];
        Assert(a.Storages.SequenceEqual(b.Storages)&&a.Generators.SequenceEqual(b.Generators));
    }
});
Test("REF14B6 no inferred common header",()=>Hold("COMMON_HEATING_HEADER_AUTHORITY_REQUIRED",()=>B.Execute(MultiHeader() with{CommonHeatingHeaderEvidence=null},Plant(true),Tank(),Split(2),w,null,0)));
Test("REF14B6 combined capacity shortfall not prorated or posted",()=>{
    var r=B.TryExecute(MultiHeader(),Plant(true),Tank(),Split(200),w,null,0);
    Assert(!r.SourceDrivenGraphClosed&&r.SourceYears.Count==0&&!r.H5050ProductionClosed&&r.Blockers.Count>0);
});
Test("REF14B6 tank-in-tank two heating branches plus independent potable DHW",()=>{
    var (a,b,c)=Inputs(2025,true,true);
    var graph=Graph(true,true);
    var original=B.Execute(graph,Plant(true),Tank(true),a,b,c,0);
    var splitGraph=graph with{Nodes=graph.Nodes.Append(new G.Node("H2",G.NodeKind.Circuit,"ZONE_MANAGER:H2",P.Service.Heating)).ToArray(),Edges=graph.Edges.Append(new G.Edge("T_H2","T","H2",P.Service.Heating)).ToArray(),CommonHeatingHeaderEvidence="REF14B6 synthetic common header, independent branch duties"};
    var split=a.ToDictionary(k=>k.Key,k=>k.Value with{Circuits=k.Value.Circuits.SelectMany(r=>r.Service==P.Service.Dhw?new[]{r}:new[]{r with{SourceThermalKwh=r.SourceThermalKwh*.4,TerminalUsefulKwh=r.TerminalUsefulKwh*.4},r with{CircuitId="H2",TerminalZoneId="Z2",DistributionZoneId="Z2",PumpId="P2",SourceThermalKwh=r.SourceThermalKwh*.6,TerminalUsefulKwh=r.TerminalUsefulKwh*.6}}).ToArray()});
    var result=B.Execute(splitGraph,Plant(true),Tank(true),split,b,c,0);
    Assert(result.SourceDrivenGraphClosed&&!result.H5050ProductionClosed);
    foreach(var climate in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var x=original.SourceYears[climate];var y=result.SourceYears[climate];
        Assert(x.Storages.SequenceEqual(y.Storages)&&x.Generators.SequenceEqual(y.Generators));
        Assert(x.Transfers.Where(t=>t.EdgeId=="T_D").SequenceEqual(y.Transfers.Where(t=>t.EdgeId=="T_D")));
    }
});
Console.WriteLine($"R15_NATIVE_SHARED_STORAGE {checks}/19 "+(Environment.ExitCode==0?"PASS":"FAIL"));
