using J2 = IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using J=IVANCALC.Eaw.BuildingIntegration.En16798Part51AirNetwork;
using I=IVANCALC.Eaw.BuildingIntegration.En16798Part51Co2Transport;
using H=IVANCALC.Eaw.BuildingIntegration.En16798Part51NativeAhuAuthoring;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using F=IVANCALC.Eaw.BuildingIntegration.En16798Part51StateChain;
using V=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;

var tested=0;
void Check(bool success,string message)
{ if(!success)throw new InvalidOperationException("StageJ TEST FAILED: "+message);tested++; }
void Near(double a,double b,double tolerance,string name) => Check(double.IsFinite(a)&&
    Math.Abs(a-b)<=tolerance*Math.Max(1,Math.Abs(b)),name+" "+a+" vs "+b);
void Reject(Action action,string reason)
{ try{action();}catch(InvalidOperationException e)when(e.Message.Contains("HOLD")){tested++;return;}
  throw new InvalidOperationException("StageJ TEST FAILED: did not HOLD "+reason); }

const string id="AHU-J-01";
const string evidence="MODEL:PARAMETRIC_TWO_ZONE";
var network=new J.FrozenNetwork(id,evidence,
    new J.Node[]{new("O",J.NodeKind.OutsideReference),new("MIX",J.NodeKind.Duct),
        new("SUP",J.NodeKind.Duct),new("Z1N",J.NodeKind.Zone,"Z1"),
        new("Z2N",J.NodeKind.Zone,"Z2"),new("RET",J.NodeKind.Duct),new("EXH",J.NodeKind.Duct)},
    new J.Duct[]{new("OA","O","MIX",J.PathKind.OutsideIntake,4000,1,evidence),
        new("REC","RET","MIX",J.PathKind.Recirculation,2500,.7,evidence),
        new("VAV1","SUP","Z1N",J.PathKind.TerminalVav,6000,1,evidence),
        new("VAV2","SUP","Z2N",J.PathKind.TerminalVav,8000,1,evidence),
        new("RETURN1","Z1N","RET",J.PathKind.Return,5000,1,evidence),
        new("RETURN2","Z2N","RET",J.PathKind.Return,5000,1,evidence),
        new("EXHAUST","EXH","O",J.PathKind.Exhaust,3000,1,evidence)},
    new J.Fan[]{new("SUPF","MIX","SUP",J.FanMode.FanCurve,500,800,800,.70,.20,1,1400,evidence),
        new("EXF","RET","EXH",J.FanMode.FanCurve,300,800,800,.65,.20,1,1400,evidence)},
    "OA","REC","SUPF","EXF",evidence);
J.Validate(network);
Near(J.DuctResistanceFromDesignPoint(100,360),10000,1e-12,
    "source-backed duct design point coefficient");
Check(J.DuctResistanceFromGeometry(10,.15,Math.PI*.15*.15/4,.0001,2,500,1.2,1.81e-5)>0,
    "geometry-resolved duct resistance with sourced air properties");
Reject(()=>J.DuctResistanceFromGeometry(10,.15,Math.PI*.15*.15/4,.0001,2,0,1.2,1.81e-5),
    "geometry without reference flow");
var demand=new J.Demand("SITE",0,1,400,.80,
    new Dictionary<string,double>{{"Z1",100},{"Z2",100}},null,evidence);
var full=J.Solve(network,demand,.5,.5);
Near(full.SupplyM3H,558.971,0.0001,"independent two-zone C# vs scipy full-speed root");
Near(full.ExhaustM3H,367.206,0.0001,"independent exhaust fan flow");
Near(full.RecirculationM3H,191.766,0.0001,"independent recirculation flow");
Check(full.MaximumContinuityResidualM3H<1e-4,"every network node conserved");
Near(full.SupplyM3H,full.Flow("VAV1")+full.Flow("VAV2"),1e-6,"zonal supply continuity");
Near(full.ExtractM3H,full.Flow("RETURN1")+full.Flow("RETURN2"),1e-6,"zonal return continuity");
Near(full.OutdoorIntakeM3H+full.RecirculationM3H,full.SupplyM3H,1e-6,"AHU inlet balance");
Near(full.ExhaustM3H+full.RecirculationM3H,full.ExtractM3H,1e-6,"AHU return balance");
Check(full.TotalFanElectricKwh>0,"physical two-fan electricity positive");
Check(full.OutdoorFraction<.8,"uncontrolled base setting does not magically meet CO2 demand");
var dispatched=J.Dispatch(network,demand);
Check(dispatched.SupplyM3H>=400-1e-3&&dispatched.OutdoorFraction>=.8-1e-6,
    "autodispatch finds feasible fan pressure and outside damper");
Check(dispatched.SupplyFanSpeedFraction<=1&&dispatched.SupplyFanSpeedFraction>=.2,
    "fan operating envelope respected");
Check(dispatched.MaximumContinuityResidualM3H<1e-4,"dispatch retains conservative graph");
var off=J.Solve(network,demand,.5,.5,new Dictionary<string,double>{{"REC",0}});
Near(off.RecirculationM3H,0,1e-9,"fully closed recirculation produces zero flow");
Near(off.OutdoorFraction,1,1e-8,"closed recirculation makes outside AHU");
Reject(()=>J.Dispatch(network,demand with {RequiredTotalSupplyM3H=2000}),"unavailable fan/network design capacity");
Reject(()=>J.Solve(network,demand,.01,.01),"fan speed smaller than frozen speed limit");
Reject(()=>J.Validate(network with {Fans=network.Fans.Select(f=>f with {TotalEfficiency=0}).ToArray()}),
    "missing electrical efficiency must block physical fan energy");
Reject(()=>J.Validate(network with {Ducts=network.Ducts.Select(d=>d with {ResistancePaPerM3sSquared=0}).ToArray()}),
    "missing duct pressure-loss calibration must block network");
Reject(()=>J.Validate(network with {Fans=network.Fans.Select(f=>f with {Id="DUP"}).ToArray()}),
    "source fan IDs cannot collide");
Near(J.NormativeSfpElectricKwh(1000,1000,3000,3000,1),5d/3d,1e-10,
    "independent H5057 fixed SFP branch, not the network fan receipt");
Reject(()=>J.NormativeSfpElectricKwh(100,100,-1,1000,1),"negative SFP");

// One physically solved network hour becomes the source of all AHU zone
// mechanical receipts. The ISO52016 supply-temperature receipt is verified
// against fan heat from that SAME network (no second fan-energy owner).
var plant=new G.Plant(id,evidence,new[]{"Z1","Z2"},1.2,.000279,.68,
    500,300,.7,.65,.8,.30,true);
var frozen=new H.FrozenAhu(plant,H.DemandMode.SensorCo2Hysteresis,1000,800,.8,-3,
    H.FrostStrategy.SourceVerified,"MODEL:CONTROL:STAGEJ");
var zoneInfo=new Dictionary<string,(double T,double X)>
{
    ["Z1"]=(22,.008),["Z2"]=(24,.009)
};
var q1=dispatched.Flow("RETURN1");var q2=dispatched.Flow("RETURN2");
var returnT=(q1*22+q2*24)/(q1+q2);
var returnX=(q1*.008+q2*.009)/(q1+q2);
var mixT=F.MixTemperature(dispatched.OutdoorFraction,returnT,5);
var mixX=F.MixHumidity(dispatched.OutdoorFraction,returnX,.004);
var fanDeltaT=dispatched.SupplyFanKwh*plant.SupplyFanHeatToAirFraction/
             (plant.AirDensityKgM3*plant.AirSpecificHeatKwhKgK*dispatched.SupplyM3H);
var actualSupplyT=mixT+fanDeltaT;
G.ZoneHour Zone(string idZone,string supId,string extractId)
{
    var supply=dispatched.Flow(supId);var extract=dispatched.Flow(extractId);
    var receipts=new[]{
        new V.Receipt(supId,V.PathCategory.MechanicalSupply,supply,supply*1.2,evidence),
        new V.Receipt(extractId,V.PathCategory.MechanicalExtract,-extract,-extract*1.2,evidence)};
    var airflow=new V.Result(idZone,"SITE",0,0,0,1,receipts,supply,extract,0,0,
        supply*1.2,extract*1.2,"EN16798-7:STAGE-J_NETWORK");
    var iso=new C.HourBoundary(airflow,actualSupplyT,5,1005,supply*1.2*1005/3600,0,
        supply*1.2*1005/3600,actualSupplyT,"ISO52016:STAGE-J_TEST_CONTRACT");
    return new G.ZoneHour(idZone,iso,zoneInfo[idZone].T,zoneInfo[idZone].X,20,evidence);
}
var zoneHours=new[]{Zone("Z1","VAV1","RETURN1"),Zone("Z2","VAV2","RETURN2")};
var h=new G.PlantHour(id,evidence,"SITE",0,
    dispatched.OutdoorIntakeM3H,dispatched.RecirculationM3H,dispatched.ExhaustM3H,
    5,5,.004,0,0,0,G.HeatRecoveryControl.Uncontrolled,15,5,
    frozen.ControlEvidence,mixT,mixX,mixX,false,0,0,0,
    0,0,0,dispatched.SupplyFanKwh,dispatched.ExtractFanKwh,evidence);
var plantResult=G.Evaluate(plant,h,zoneHours,1,dispatched);
Near(plantResult.TotalFanElectricKwh,dispatched.TotalFanElectricKwh,1e-8,
    "one energy receipt through Stage J/G coupling");
var co2=new I.ZonePassport[]{new("Z1",250,1.2,1100,evidence),new("Z2",190,1.2,900,evidence)};
var input=new I.HourInput(h,zoneHours,new[]{new I.ZoneCo2Source("Z1",.03,evidence),
    new I.ZoneCo2Source("Z2",.01,evidence)},Array.Empty<I.InterzoneTransfer>(),420,1,evidence,dispatched);
var outcome=I.Step(frozen,co2,new Dictionary<string,double>{{"Z1",1100},{"Z2",900}},false,input);
Check(outcome.HighCo2Demand&&outcome.ActualOutdoorFraction>=.8,
    "one causal CO2-controlled network, physical AHU, and zonal transport");
Check(outcome.Zones.All(x=>Math.Abs(x.ResidualKg)<1e-9),"CO2 mass conservation");
Near(outcome.PhysicalAhu.TotalFanElectricKwh,dispatched.TotalFanElectricKwh,1e-8,
    "Stage I/G/J single fan electrical owner");
Reject(()=>I.Step(frozen,co2,new Dictionary<string,double>{{"Z1",1100},{"Z2",900}},false,
    input with { PhysicalNetwork=off}),"claimed flows not equal pressure-network receipts");
// Stage J's live Calculate bridge must replace (not add to) source EN16798-7
// mechanical paths and prove the same mass rates in the executed ISO receipts.
var exterior=new Dictionary<string,IReadOnlyList<V.Input>>(StringComparer.Ordinal);
foreach(var z in new[]{"Z1","Z2"})
{
    var rows=Enumerable.Range(0,8760).Select(step=>new V.Input(z,"SITE",step,
        1.2,293.15,293.15,293.15,1.2,1.2,0,
        new[]{new V.PressurePath("LEAK:"+z,V.PathCategory.Leakage,1,0,100,0.65,evidence)},
        Array.Empty<V.WindowPath>(),Array.Empty<V.MechanicalPath>(),
        -2000,2000,1e-5,1e-12,120)).ToArray();
    exterior.Add(z,rows);
}
var demands=Enumerable.Range(0,8760).Select(hour=>demand with{Hour=hour}).ToArray();
var scheduled=new Dictionary<string,IReadOnlyList<J.Demand>>{{id,demands}};
var bridge=new IVANCALC.Eaw.BuildingIntegration.VentilationHourlyCouplingAdapter(
    new[]{network},scheduled,exterior,new[]{"Z1","Z2"},0,8760);
var sourced=bridge.ResolveHour(0,new Dictionary<string,double>{{"Z1",20},{"Z2",20}},1);
Check(sourced.All(x=>x.Value.PrescribedPaths.Count==2 &&
    x.Value.PrescribedPaths.All(p=>p.Source.StartsWith("MODEL:STAGEJ:NETWORK:",StringComparison.Ordinal))),
    "native mechanical streams originate from dispatched pressure paths only");
var isoReceipts=sourced.ToDictionary(x=>x.Key,x=>C.SolveHour(x.Value,20,20,20),StringComparer.Ordinal);
bridge.ConfirmHour(0,isoReceipts);
Check(bridge.Completed.Count==1&&bridge.Completed[0].ByAhu[id].MaximumContinuityResidualM3H<1e-4,
    "live ISO receipts confirm same native network solution");
Near(bridge.Completed[0].FanElectricKwh,dispatched.TotalFanElectricKwh,1e-8,
    "native ISO mechanical flow and one read-only fan-energy receipt");
Check(bridge.CompletedAnnualHours==1,"initialisation and annual hours separately counted");
var repeating=bridge.ResolveHour(1,new Dictionary<string,double>{{"Z1",23},{"Z2",24}},1);
bridge.ConfirmHour(1,repeating.ToDictionary(x=>x.Key,x=>C.SolveHour(x.Value,23,20,20),StringComparer.Ordinal));
Check(bridge.Completed.Count==2&&bridge.Completed[1].ByAhu[id].Hour==1,
    "cached hydraulic operating point retains actual causal hour identity");
Reject(()=>bridge.ResolveHour(3,new Dictionary<string,double>{{"Z1",23},{"Z2",24}},1),
    "network driver cannot skip an ISO hour");
Reject(()=>new IVANCALC.Eaw.BuildingIntegration.VentilationHourlyCouplingAdapter(
    new[]{network},scheduled,exterior.ToDictionary(x=>x.Key,x=>(IReadOnlyList<V.Input>)
        (x.Key=="Z1"?x.Value.Select(v=>v with { PrescribedPaths=new[]{
            new V.MechanicalPath("EXT",V.PathCategory.MechanicalSupply,100,evidence)}}).ToArray():x.Value),StringComparer.Ordinal),
    new[]{"Z1","Z2"},0,8760),"externally sourced mechanical ventilation double owner");
Reject(()=>new IVANCALC.Eaw.BuildingIntegration.VentilationHourlyCouplingAdapter(
    new[]{network},scheduled,exterior,new[]{"Z1"},0,8760),
    "cannot leave a third ISO zone unowned by native network");
Console.WriteLine($"Stage J physical graph + H/G/I coupling: {tested}/{tested} PASS");

// Stage J.2: actual live CO2 + humidity feedback, solved supply state,
// SAME delivered mechanical paths and SAME Stage G physical receipt. No H5050 posting.
var sourceYear=Enumerable.Range(0,8760).Select(hour=>new J2.HourSource("SITE",hour,
    420,20,.004,101325,20,.004,0,0,G.HeatRecoveryControl.Uncontrolled,15,20,
    -5,.002,.004,false,3,0,0,0,
    new[]{new I.ZoneCo2Source("Z1",.03,evidence),new I.ZoneCo2Source("Z2",.01,evidence)},
    new Dictionary<string,double>{{"Z1",.002},{"Z2",.001}},
    Array.Empty<I.InterzoneTransfer>(),evidence)).ToArray();
var j2=new J2(new[]{frozen},co2,new Dictionary<string,double>{{"Z1",.008},{"Z2",.009}},
    new Dictionary<string,IReadOnlyList<J2.HourSource>>{{id,sourceYear}},0,8760);
var closedBridge=new IVANCALC.Eaw.BuildingIntegration.VentilationHourlyCouplingAdapter(
    new[]{network},scheduled,exterior,new[]{"Z1","Z2"},0,8760,j2);
var lastCo2=j2.PreviousPpm["Z1"];
var lastX=j2.PreviousHumidityRatio["Z1"];
for(var k=0;k<2;k++)
{
    var prevAir=new Dictionary<string,double>{{"Z1",22},{"Z2",24}};
    var paths=closedBridge.ResolveHour(k,prevAir,1);
    var target=closedBridge.PhysicalSupplyTemperatureC(k,"Z1")!.Value;
    Near(target,closedBridge.PhysicalSupplyTemperatureC(k,"Z2")!.Value,1e-12,
        "one common physical AHU supply for two zones");
    var executed=paths.ToDictionary(z=>z.Key,z=>C.SolveHour(z.Value,prevAir[z.Key],20,target),StringComparer.Ordinal);
    closedBridge.ConfirmHour(k,executed,prevAir,1,prevAir);
    Check(j2.Completed.Count==k+1&&j2.Completed[k].MaximumCo2ResidualKg<1e-8&&
        j2.Completed[k].MaximumHumidityResidualKg<1e-8,
        "Stage J2 simultaneous CO2/humidity conservation after executed ISO hour");
    Check(j2.Completed[k].FanElectricityByDeviceKwh.Count==2&&
        Math.Abs(j2.Completed[k].FanElectricityByDeviceKwh.Values.Sum()-j2.Completed[k].FanElectricKwh)<1e-9,
        "two distinct frozen fan devices, exactly one read-only energy receipt each");
    Check(j2.Completed[k].ThermalByAhu.TryGetValue(id,out var thermal) &&
        Math.Abs(thermal.HeatingUsefulKwh-3)<1e-9 &&
        Math.Abs(thermal.CoolingUsefulKwh-j2.Completed[k].CoilCoolingKwh)<1e-9 &&
        thermal.CoolingCondensateKg>0 &&
        thermal.EvaporativeHumidityHeatKwh>0 &&
        thermal.SteamHumidificationUsefulKwh==0,
        "Stage J5 AHU physical useful loads and latent mass are nonadditive");
    Check(j2.Completed[k].ZoneVaporStorageChangeKg.Count==2 &&
        j2.Completed[k].ZoneVaporStorageChangeKg.Values.All(double.IsFinite),
        "ISO zone moisture inventory is retained without false sensible heat posting");
    Check(j2.Completed[k].SupplyByAhu[id].HighCo2Demand,
        "CO2 hysteresis current-hour command based on prior CO2 state");
    Near(j2.Completed[k].FanElectricKwh,closedBridge.Completed[k].FanElectricKwh,1e-8,
        "one physical fan electricity shared between J2 and network");
    Check(j2.PreviousPpm["Z1"]!=lastCo2 && j2.PreviousHumidityRatio["Z1"]!=lastX,
        "next hour receives transported CO2 and humidity, not original baseline");
    lastCo2=j2.PreviousPpm["Z1"];lastX=j2.PreviousHumidityRatio["Z1"];
}
Check(j2.CompletedAnnualHours==2,"reporting hours counted separately");
Reject(()=>closedBridge.ResolveHour(4,new Dictionary<string,double>{{"Z1",22},{"Z2",24}},1),
    "closed-loop hours cannot be skipped");
Reject(()=>new J2(new[]{frozen},co2,new Dictionary<string,double>{{"Z1",.008}},
    new Dictionary<string,IReadOnlyList<J2.HourSource>>{{id,sourceYear}},0,8760),
    "missing initial zone humidity must HOLD");
Reject(()=>new J2(new[]{frozen},co2,new Dictionary<string,double>{{"Z1",.008},{"Z2",.009}},
    new Dictionary<string,IReadOnlyList<J2.HourSource>>{{id,sourceYear.Take(8759).ToArray()}},0,8760),
    "incomplete 8760 AHU source inventory must HOLD");
Console.WriteLine($"Stage J.2 causal source-backed physical loop: {tested}/{tested} PASS");

// Full physical 8760-hour replay using actual native EN7 zone receipts and
// frozen Stage-J fan identities. This is intentionally NOT described as an
// ISO52016 thermal 8760-hour benchmark: zone temperatures are controlled
// analytical boundary inputs, while CO2 and humidity evolve from prior hours.
var annualJ2=new J2(new[]{frozen},co2,new Dictionary<string,double>{{"Z1",.008},{"Z2",.009}},
    new Dictionary<string,IReadOnlyList<J2.HourSource>>{{id,sourceYear}},0,8760);
var annualBridge=new IVANCALC.Eaw.BuildingIntegration.VentilationHourlyCouplingAdapter(
    new[]{network},scheduled,exterior,new[]{"Z1","Z2"},0,8760,annualJ2);
var previousAnnualPpm=annualJ2.PreviousPpm["Z1"];
for(var t=0;t<8760;t++)
{
    var temperatures=new Dictionary<string,double>{{"Z1",22},{"Z2",24}};
    var physical=annualBridge.ResolveHour(t,temperatures,1);
    var plantSupply=annualBridge.PhysicalSupplyTemperatureC(t,"Z1")!.Value;
    var delivered=physical.ToDictionary(k=>k.Key,
        k=>C.SolveHour(k.Value,temperatures[k.Key],20,plantSupply),StringComparer.Ordinal);
    annualBridge.ConfirmHour(t,delivered,temperatures,1,temperatures);
    if(t==0 || t==8759)
    {
        Check(annualJ2.PreviousPpm["Z1"]!=previousAnnualPpm &&
            annualJ2.Completed[t].MaximumCo2ResidualKg<1e-8 &&
            annualJ2.Completed[t].MaximumHumidityResidualKg<1e-8,
            "annual causal CO2/moisture balance at first/last hour");
        previousAnnualPpm=annualJ2.PreviousPpm["Z1"];
    }
}
var annualThermal=annualJ2.ExecutedAnnualThermalOperations();
Check(annualThermal.Count==8760 &&
    Math.Abs(annualThermal.Sum(x=>x.HeatingUsefulKwh)-annualJ2.AnnualHeatingCoilKwh)<1e-6 &&
    Math.Abs(annualThermal.Sum(x=>x.CoolingUsefulKwh)-annualJ2.AnnualCoolingCoilKwh)<1e-6,
    "annual Stage J5 physical AHU loads conserve original J2 coil energy");
Check(annualJ2.CompletedAnnualHours==8760&&annualBridge.CompletedAnnualHours==8760,
    "full source-backed 8760-hour physical network and CO2/humidity calendar completed");
Near(annualJ2.AnnualFanKwh,annualBridge.AnnualFanElectricKwh,1e-9,
    "physical AHU network and CO2/AHU annual energy have exactly one total");
var perPhysical=annualJ2.AnnualFanByPhysicalDeviceKwh();
Check(perPhysical.Count==2,"complete two-fan frozen physical annual roster");
var canonicalMapping=new Dictionary<string,string>{{id+"|SUPF","ZM-VENT-SUPF"},{id+"|EXF","ZM-VENT-EXF"}};
var canonicalFan=annualJ2.ReconcileFrozenFanDevices(canonicalMapping);
Near(canonicalFan.Values.Sum(),annualJ2.AnnualFanKwh,1e-9,
    "unique Zone Manager fan devices reconcile annual physical kWh without posting");
Reject(()=>annualJ2.ReconcileFrozenFanDevices(new Dictionary<string,string>
    {{id+"|SUPF","ZM-VENT-SUPF"}}),"missing real fan device cannot be implicitly allocated");
Reject(()=>annualJ2.ReconcileFrozenFanDevices(new Dictionary<string,string>
    {{id+"|SUPF","DUP"},{id+"|EXF","DUP"}}),"duplicate real fan device cannot own two physical motors");
// Real calendar intervals must be inherited from the actual ISO boundary, never
// averaged into 12 equal month buckets. This fixture uses a valid 365-day axis.
var calendar=Enumerable.Range(0,8760).Select(t=>
    new DateTime(2025,1,1).AddHours(t).Month).ToArray();
var monthlyFan=annualJ2.FanMonthsByCanonicalDevice(canonicalMapping,calendar);
Check(monthlyFan.Count==2,"two native fan components emitted with canonical identity");
Near(monthlyFan.Values.Sum(v=>v.AnnualSum),annualJ2.AnnualFanKwh,1e-9,
    "monthly physically executed kWh equals original annual energy");
Reject(()=>annualJ2.FanMonthsByCanonicalDevice(canonicalMapping,calendar[..8759]),
    "missing one source month is a HOLD");
Reject(()=>annualJ2.FanMonthsByCanonicalDevice(new Dictionary<string,string>
    {{id+"|SUPF","DUP"},{id+"|EXF","DUP"}},calendar),
    "duplicated frozen monthly fan devices are a HOLD");
Console.WriteLine($"Stage J.2 annual two-zone native airflow, CO2, humidity and fan identity: 8760/8760 hours PASS; assertions={tested}");
